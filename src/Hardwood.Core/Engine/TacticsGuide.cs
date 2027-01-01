using Hardwood.Core.Jobs;
using Hardwood.Core.Model;

namespace Hardwood.Core.Engine;

/// <summary>One heading of the Tactics page's guide and its lines.</summary>
public sealed record TacticsGuideSection(string Heading, IReadOnlyList<string> Lines);

/// <summary>
/// Run 279 (Danny's Dec 1 note `-tactics`: "tactics page, need a lot more guidance on how it works"): the Tactics page's
/// plain-words guide. Every sentence is a claim about the engine, so the numbers are computed from the same constants the
/// engine reads (<see cref="EngineConfig"/>, <see cref="Tactics"/>, <see cref="CoachAi"/>, <see cref="Coach.FitMultiplier"/>)
/// and a test pins each claim to its line. Read-only: no RNG, no save change.
/// </summary>
public static class TacticsGuide
{
    /// <summary>The fine-tuning sliders, in the page's order.</summary>
    public enum Slider { Pace, ThreeEmphasis, CrashGlass, Aggression, StarUsage }

    private static double Sigmoid(double x) => 1 / (1 + Math.Exp(-x));

    /// <summary>A shot-logit shift as percentage points on an average (50%) shot, to the nearest half point.</summary>
    public static double Points(double logit) => Math.Round((Sigmoid(logit) - 0.5) * 100 * 2) / 2;

    private static string Pts(double logit) => $"{Points(logit):0.#}";

    /// <summary>The biggest swing a perfect (or hopeless) system fit gives a shot: <see cref="EngineConfig.SystemFitLogit"/> × 0.5.</summary>
    /// <remarks>Run 351: college fits count <see cref="Tactics.CollegeSystemFitScale"/> as much.</remarks>
    public static double SystemFitSwing(EngineConfig? cfg = null, bool college = false) =>
        (cfg ?? EngineConfig.Default).SystemFitLogit * 0.5 * (college ? Tactics.CollegeSystemFitScale : 1);

    /// <summary>The same for a scheme; college fits count <see cref="Tactics.CollegeSchemeFitScale"/> as much.</summary>
    public static double SchemeFitSwing(bool college, EngineConfig? cfg = null) =>
        (cfg ?? EngineConfig.Default).SchemeFitLogit * 0.5 * (college ? Tactics.CollegeSchemeFitScale : 1);

    /// <summary>The largest matchup edge in <see cref="Tactics.Matchup"/> over the schemes this level plays.</summary>
    /// <remarks>D82 B (run 403): as the engine plays it, times <see cref="EngineConfig.MatchupLogit"/> (college: <see cref="EngineConfig.CollegeMatchupLogit"/>).</remarks>
    public static double BestMatchup(bool college, EngineConfig? cfg = null) =>
        (college ? (cfg ?? EngineConfig.Default).CollegeMatchupLogit : (cfg ?? EngineConfig.Default).MatchupLogit)
        * Enum.GetValues<OffensiveSystem>().SelectMany(o => Tactics.Schemes(college).Select(d => Math.Abs(Tactics.Matchup(o, d)))).Max();

    /// <summary>A role's swing between a 5-star and a 1-star fit (<see cref="EngineConfig.RoleFitLogit"/> per star).</summary>
    public static double RoleSwing(EngineConfig? cfg = null) => (cfg ?? EngineConfig.Default).RoleFitLogit * 4;

    /// <summary>The page's "How tactics work" guide. <paramref name="tacticsAttr"/> is your coach's Tactics attribute (null out of work).</summary>
    public static List<TacticsGuideSection> HowItWorks(bool college, int? tacticsAttr)
    {
        var cfg = EngineConfig.Default;
        var sections = new List<TacticsGuideSection>();

        // What tactics change: GameSimulator's shot logit (FitFor × the coach's FitMultiplier, and the role term).
        var change = new List<string>
        {
            "Tactics never change how good your players are. They tilt the odds on every shot, and which shots get taken.",
            $"Fit: a system your players suit is worth up to about {Pts(SystemFitSwing(cfg, college))} points of shooting percentage on every shot; one they don't suit costs as much. "
            + (college
                ? $"Your defensive scheme's fit does the same to their shots (up to about {Pts(SchemeFitSwing(true, cfg))} points). College fits count less than the pros' do."
                : $"Your defensive scheme's fit does the same to their shots (up to about {Pts(SchemeFitSwing(false, cfg))} points)."),
            $"Matchup: some systems beat some schemes, worth up to about {Pts(BestMatchup(college, cfg))} points.",
            $"Roles: a shooter in a role he suits (5 stars) shoots about {Pts(RoleSwing(cfg))} points better than in one he doesn't (1 star).",
        };
        if (tacticsAttr is { } ta)
        {
            double mult = 1 + (ta - 10) / 20.0; // Coach.FitMultiplier
            change.Add($"Your Tactics attribute ({ta}) scales the fit and matchup on your team's possessions by {mult:0.##}× (1.5× at 20; see your Profile). On their possessions, their coach's attribute does the same.");
        }
        sections.Add(new TacticsGuideSection("What tactics change", change));

        // How fit is judged: Systems.Parts / Fit and CoachAi.Rotation.
        sections.Add(new TacticsGuideSection("How fit is judged", new List<string>
        {
            "Each system and scheme needs a few things (a ball handler and a roll man, shooters, a rim protector …). Hover over a choice to see them, and your player who supplies each.",
            college
                ? "The stars compare your nine best healthy players with an average college rotation: 2½ stars is average, 5 is about the best in fifty."
                : "The stars compare your nine best healthy players with an average rotation in your league: 2½ stars is average, 5 is about the best in fifty. Before a game against a stronger league's club they use that league, as the game does.",
            "In a game, fit is measured on the five on the floor, so a bench unit can fit worse than your starters.",
            "Fit measures how good your players are at those things, so a strong roster fits most systems well. Pick the one it fits best.",
            "Balanced and man-to-man are the baseline: no fit bonus or penalty, and no matchup edge either way.",
        }));

        // Matchups and film: Tactics.Matchup and CoachAi.Expected (FilmReadGames).
        sections.Add(new TacticsGuideSection("Matchups and film", new List<string>
        {
            "Switching kills pick-and-roll but gives up post mismatches; the 2-3 zone stops the post and isolation but motion and shooters beat it; drop coverage concedes pull-ups.",
            $"Opponents scout you: run the same system or scheme {CoachAi.FilmReadGames} games running and they read it from film and counter it. Until then they guess from your players.",
            "The line under your system and scheme says when it's good or bad against what they'll probably run.",
        }));

        // The assistant: CoachAi.AssistantSetup, BestSystem/BestScheme, TheirStar, Presses, the halftime read.
        var assistant = new List<string>
        {
            "\"Fill it in for me\" sets his system, scheme and double-team call for the next opponent, the best matchups and everyone's best role. Your pace and other picks stay.",
            "His call weighs fit against tonight's matchup: a clear counter to what they'll run can beat a better fit.",
            "In a game plan he puts your best on-ball defender on their go-to scorer, and doubles him only when he's a star (ability 150+) at least 22 better than anyone else they play.",
        };
        if (college) assistant.Add($"He leans to man-to-man, as most programs do, and turns the full-court press on only when your rotation suits it {StarWords(CoachAi.PressFitToPress)} (off otherwise).");
        assistant.Add("\"My assistant\" lets him set the system, scheme and star matchup before each game; \"Adjust at halftime\" lets him switch to the counter at half. Watching live, the halftime card can undo it, and a system or scheme you changed yourself stands.");
        sections.Add(new TacticsGuideSection("What your assistant does", assistant));

        // The late-game preset: GameSimulator.SetTactics.
        sections.Add(new TacticsGuideSection("Late games", new List<string>
        {
            "Save a plan in step 5, then pick it under \"Close game, late?\": it takes over in the last 5 minutes of the last period (and overtime) when the score is within 6.",
        }));
        return sections;
    }

    private static string StarWords(double fit) => $"{fit * 5:0.#} stars or better";

    /// <summary>
    /// What a fine-tuning slider does at <paramref name="value"/>, from the engine lines that read it: pace in
    /// <c>GameSimulator</c>'s possession clock, three-point emphasis in <c>PickZone</c>, the glass in <c>Rebound</c> (its price there and in
    /// <c>ResolveShot</c>), aggression in <c>TryTurnover</c> (its price in <c>AggressionFoulScale</c>), star usage in <c>PickShooter</c>.
    /// </summary>
    /// <param name="college">College games play with <see cref="Rules.College"/>'s talent scale, which multiplies
    /// <see cref="EngineConfig.TurnoverSkillBeta"/> (review of PR #350).</param>
    public static string SliderLine(Slider s, double value, OffensiveSystem system = OffensiveSystem.Balanced, bool college = false, bool press = false, double paceNormal = Paces.Nba)
    {
        var cfg = college ? EngineConfig.Default.For(Rules.College) : EngineConfig.Default;
        switch (s)
        {
            case Slider.Pace:
            {
                double shift = Tactics.PaceShift(system);
                return $"Pace ({value:0}): possessions per 48 minutes ({paceNormal:0} is normal in your league). The game is played at the average of both benches' pace"
                       + (shift != 0 ? $", {shift:+0.#;-0.#} for {Systems.Name(system).ToLower()}" : "")
                       + (press ? $", {Tactics.PressPace:+0.#} on their possessions while you press" : "")
                       + ". More possessions favour the better team; fewer give the weaker team a better chance of an upset.";
            }
            case Slider.ThreeEmphasis:
                return $"Three-point emphasis ({value:0}): three-point looks weigh {value / 50.0:0.##}× what they do at the middle (50) when a shooter picks his shot. "
                       + "Each player's own three-point habit still decides most of it; at 0 almost nobody shoots threes, and mid-range shots rise as threes fall.";
            case Slider.CrashGlass:
            {
                double pts = (value - 50) / 50.0 * 0.05 * 100;
                // #1350 (run 405): the price, from Rebound and ResolveShot.
                double runOut = Math.Clamp(cfg.RunOutShare + cfg.GlassRunOut * (value - 50) / 50.0, 0.04, 0.5) * 100;
                string price = Math.Abs(value - 50) < 5
                    ? $"They run out on about {runOut:0}% of the misses they rebound."
                    : value > 50
                        ? $"The price: they run out on about {runOut:0}% of the misses they rebound (about {cfg.RunOutShare * 100:0}% at 50), and their first shot after one of your misses is more open."
                        : $"The gain: they run out on about {runOut:0}% of the misses they rebound (about {cfg.RunOutShare * 100:0}% at 50), and their first shot after one of your misses is better guarded.";
                return $"Offensive glass ({value:0}): {(Math.Abs(pts) < 0.5 ? "the usual chance" : $"about {pts:+0.#;-0.#} offensive rebounds per 100 of your misses")}. "
                       + price + " Your players' own crashing habit and size matter more.";
            }
            case Slider.Aggression:
            {
                double tov = (value - 50) / 25.0 * cfg.TurnoverSkillBeta * 100;
                // #1350 (run 405): the price, from AggressionFoulScale.
                double fouls = (Math.Max(0.2, 1 + cfg.AggressionFouls * (value - 50) / 50.0) - 1) * 100;
                string price = Math.Abs(fouls) < 1 ? "Your usual fouls."
                    : fouls > 0 ? $"The price: about {fouls:0}% more fouls, so more free throws for them." : $"The gain: about {-fouls:0}% fewer fouls.";
                return $"Defensive aggression ({value:0}): {(Math.Abs(tov) < 0.1 ? "the usual pressure on the ball" : $"about {tov:+0.#;-0.#} turnovers forced per 100 possessions")}. "
                       + price + " Your defenders' steals and perimeter defence matter more.";
            }
            default:
                return $"Star usage ({value:0}): {(value > 55 ? "more" : value < 45 ? "fewer" : "the usual share of")} shots for your best scorers, "
                       + "and the cap on any one player's share moves with it. It pays when your go-to scorer is clearly the best shooter; "
                       + "isolation sharpens it and motion spreads it.";
        }
    }

    /// <summary>What a system beats and struggles against, from <see cref="Tactics.Matchup"/> over this level's schemes.</summary>
    public static string MatchupLine(OffensiveSystem o, bool college)
    {
        if (o == OffensiveSystem.Balanced) return "No edge either way against any scheme.";
        var good = Tactics.Schemes(college).Where(d => Tactics.Matchup(o, d) >= 0.02).Select(d => Systems.Name(d).ToLower()).ToList();
        var bad = Tactics.Schemes(college).Where(d => Tactics.Matchup(o, d) <= -0.02).Select(d => Systems.Name(d).ToLower()).ToList();
        return Join("Beats", good) + Join("Struggles against", bad, good.Count > 0);
    }

    /// <summary>What a scheme stops and what beats it (the matchup seen from the defence).</summary>
    public static string MatchupLine(DefensiveScheme d)
    {
        if (d == DefensiveScheme.Man) return "No edge either way against any system.";
        var good = Enum.GetValues<OffensiveSystem>().Where(o => Tactics.Matchup(o, d) <= -0.02).Select(o => Systems.Name(o).ToLower()).ToList();
        var bad = Enum.GetValues<OffensiveSystem>().Where(o => Tactics.Matchup(o, d) >= 0.02).Select(o => Systems.Name(o).ToLower()).ToList();
        return Join("Stops", good) + Join("Beaten by", bad, good.Count > 0);
    }

    private static string Join(string label, List<string> names, bool space = false) =>
        names.Count == 0 ? "" : (space ? " " : "") + $"{label}: {string.Join(", ", names)}.";

    /// <summary>The best fit for this rotation (what "Assistant: set up for me" would set; H426, run 374: not the assistant's plan for a game, which follows the opponent and his Coaching) and the reason that weighs most.</summary>
    /// <param name="ownLeague">H1077 (run L5): the next game is read on a stronger league's scale, so the line says that it speaks of league games.</param>
    public static string AssistantPick(IReadOnlyCollection<Player> rot, FitLevel level, bool ownLeague = false)
    {
        if (rot.Count == 0) return "";
        var s = CoachAi.BestSystem(rot, null, level); var d = CoachAi.BestScheme(rot, null, level);
        // "Ball handler: a real strength (best is X, 19.7)" reads as "(ball handler: a real strength, best is X, 19.7)".
        // Only a strength is a reason to pick it (Reasons sorts by size, so the first can be a weakness: review of PR #350).
        static string Why(IEnumerable<Systems.FitReason> rs, string none) => rs.FirstOrDefault(r => r.Effect > 0) is { } r
            ? $" ({char.ToLowerInvariant(r.Text[0])}{r.Text[1..].Replace(" (", ", ").TrimEnd(')')})" : none;
        string noScheme = level.College ? " (he leans to man-to-man, as most programs do)" : " (no scheme suits it better than the baseline)";
        return $"{(ownLeague ? "For league games" : "On paper")} this roster suits {Systems.Name(s).ToLower()}{Why(Systems.Reasons(s, rot, level), s == OffensiveSystem.Balanced ? " (no system suits it better than the baseline)" : " (it fits least badly)")} "
               + $"and {Systems.Name(d).ToLower()}{Why(Systems.Reasons(d, rot, level), d == DefensiveScheme.Man ? noScheme : " (it fits least badly)")}.";
    }
}
