namespace Hardwood.Core.Model;

public enum Conference { East, West }

public sealed class Team
{
    public int Id { get; init; }
    /// <summary>City, nickname and abbreviation: settable so a name pack can rename the club (Names.NamePack).</summary>
    public required string City { get; set; }
    public required string Name { get; set; }
    /// <summary>Run 217 (K5): a real club abroad reads as it's written ("FC Barcelona", "Zalgiris Kaunas"), not "Barcelona Barça".</summary>
    public string FullName => World.RealClubs.FullOf(City, Name) ?? (Name.Length == 0 ? City : $"{City} {Name}"); // N1b (run 325): a national side has no nickname
    /// <summary>
    /// H80 (run 105): the name in a sentence. "the Boston Celtics", but "Providence City" and "Charlotte FC": club-style names
    /// (the pyramid's United, City, BC, Athletic, Basketball Club, FC) take no article. H1023 (run B4): Long Beach State, whose nickname is
    /// "The Beach", is "Long Beach State", not "the Long Beach State The Beach".
    /// </summary>
    public string TheFullName => World.RealClubs.FullOf(City, Name) is { } own ? own : Name.StartsWith("The ", StringComparison.Ordinal) ? City : TakesArticle(Name) && !City.StartsWith("The ", StringComparison.Ordinal) ? $"the {City} {Name}" : $"{City} {Name}";
    /// <summary>The same at the start of a sentence: "The Boston Celtics", "Providence City".</summary>
    public string TheFullNameCap => World.RealClubs.FullOf(City, Name) is { } own ? own : Name.StartsWith("The ", StringComparison.Ordinal) ? City : TakesArticle(Name) && !City.StartsWith("The ", StringComparison.Ordinal) ? $"The {City} {Name}" : $"{City} {Name}";   // H995: not "the The Citadel Bulldogs"
    /// <summary>H995 (run B2): where you play a game away from home, in a sentence: "in Boston", but "away" at a club whose first word is no place
    /// ("You lost to the Valley Suns 103-86 in Valley", "in Raptors").</summary>
    public string InTheirCity => (City, Name) is ("Raptors", "905") or ("Valley", "Suns") ? "away" : $"in {Town}";
    /// <summary>H1038 (bug run B8): the town they play in, for "in ...": Golden State isn't a place.</summary>
    public string Town => City == "Golden State" ? "San Francisco" : City;
    private static readonly HashSet<string> ClubStyleNames = new(World.UsaPyramid.ClubStyles, StringComparer.OrdinalIgnoreCase) { "Basket" };
    public static bool TakesArticle(string nickname) => !ClubStyleNames.Contains(nickname.Trim());
    public required string Abbreviation { get; set; }
    public Conference Conference { get; set; }
    public required string Division { get; set; }
    public int ArenaCapacity { get; set; } = 18000;
    /// <summary>Brand colours as #RRGGBB and a logo style index (0 shield, 1 circle, 2 hexagon, 3 diamond, 4 banner).</summary>
    public string PrimaryColor { get; set; } = "#1D3FA3";
    public string SecondaryColor { get; set; } = "#F0A33A";
    public int LogoStyle { get; set; }

    public List<Player> Roster { get; } = new();

    /// <summary>Run 488 (L6 loans): the club's part of the wages of its players away on loan (the borrower's part is on their
    /// contracts at the borrower). Counted in <see cref="Season.ContractMarket.Payroll"/>; not saved (rebuilt from the loans).</summary>
    public long LoanedOutWages { get; set; }

    /// <summary>Team tactics used by the engine.</summary>
    public Tactic Tactic { get; set; } = new();
    /// <summary>Run 350: set on the team the human coaches, so its plans are his assistant's (Coaching rating decides how
    /// often he misreads). Not saved; the session sets it.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Engine.CoachAi.AssistantEye? Eye { get; set; }

    /// <summary>Career ties step 6: the system and scheme this bench's head coach learned from you (your coaching tree, or a
    /// former player of yours), which his plans lean to (<see cref="Engine.CoachAi.TreeLean"/>). Not saved; the session sets it.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Engine.CoachLean? Lean { get; set; }

    /// <summary>H517 (run 410): the mean rotation CA of this club's league outside the NBA, so its system and scheme fits
    /// are measured against its own league's rotations (<see cref="FitLevel"/>). Null for the NBA, college and national
    /// teams. A game between leagues is read on the stronger one (<see cref="FitLevel.Between"/>). Not saved: the world sets it from the league's profile (<see cref="World.GameWorld.SyncFitLevels"/>).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double? FitLeague { get; set; }

    /// <summary>H616 (run 464): the day this club plays a regular-season game with the top of its league sewn up (a pace of
    /// <see cref="Engine.EngineConfig.CoastPace"/>+ late in the season), so a computer coach rests his best men more that
    /// night (<see cref="Engine.Lineups.Sits"/>). Not saved: the season's day loop marks it from the standings before the
    /// night's games (<see cref="Engine.Lineups.MarkCoasting"/>), and only that date counts, so a playoff night never coasts.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public DateOnly? CoastOn { get; set; }

    /// <summary>H940 (run 572): on a projection's copy of a side, whose games run with no date: the dressed men who play hurt
    /// (<see cref="Engine.Lineups.MakesUpNumbers"/>). Null on every real club. Not saved.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public HashSet<int>? PlayingHurt { get; set; }

    /// <summary>Human-set rotation. When null or empty the engine picks starters and minutes itself.</summary>
    public DepthChart? DepthChart { get; set; }

    /// <summary>Player ids whose numbers hang in the rafters.</summary>
    public List<int> RetiredNumbers { get; } = new();

    /// <summary>The human coach while he runs this team (null for computer-run teams: neutral coaching).</summary>
    public Jobs.Coach? Coach { get; set; }
    /// <summary>The club's owner: how patient and how ambitious (decision #71).</summary>
    public Jobs.Owner Owner { get; set; } = new();
    /// <summary>Revenue, budgets, balance and fan base (decision #88).</summary>
    public ClubFinance Money { get; set; } = new();
    /// <summary>Name of the computer head coach (for news, vacancies and the coaching carousel).</summary>
    public string CoachName { get; set; } = "";

    /// <summary>Team chemistry 0-100 (60 = normal): how well this group plays together. See People.PeopleEngine.</summary>
    public double Chemistry { get; set; } = 60;
    /// <summary>Weeks each current player has been on the team (continuity feeds chemistry).</summary>
    public Dictionary<int, int> WeeksTogether { get; set; } = new();
    /// <summary>Run 196: this season's captains (college; filled from <c>CollegeWorld.Captains</c>, not saved on the team).</summary>
    public HashSet<int> CaptainIds { get; } = new();
    /// <summary>Run 196 (review): players who lost the captaincy, until the day it stops weighing on them.</summary>
    public Dictionary<int, DateOnly> StrippedUntil { get; } = new();
    /// <summary>Run 196 (review): seniors honoured on Senior Night this season.</summary>
    public HashSet<int> HonouredIds { get; } = new();

    /// <summary>SA1 (run 579): the assistant runs this club's games, the lineup too. A coach who sets a rotation of his own has taken
    /// everything but the plan back (the Rotation page calls <see cref="Engine.CoachAi.TakeBackGames"/>).</summary>
    public bool AssistantRunsGames => Tactic.AssistantRuns && DepthChart == null;

    public List<Staff> Staff { get; } = new();
    public TrainingPlan Training { get; set; } = new();

    /// <summary>Players fit to play for this team on a given day (run 471: not away with a national team).</summary>
    public IEnumerable<Player> Available(DateOnly on) => Roster.Where(p => p.PlaysFor(this, on));

    public override string ToString() => FullName;
}

/// <summary>A coach's rotation sheet: who starts and how many minutes each player should get.</summary>
public sealed class DepthChart
{
    /// <summary>Player ids of the five starters, in position order PG..C.</summary>
    public List<int> Starters { get; set; } = new();
    /// <summary>Target minutes per player id. Players missing from the dictionary get 0 (deep bench).</summary>
    public Dictionary<int, double> MinutesTargets { get; set; } = new();
}

/// <summary>
/// A team's tactics: an offensive system and a defensive scheme (decisions #58-59), fine-tuned by the sliders; player
/// roles (#60); who guards the other team's best scorer and whether to double him (#59); saved presets and a late-game
/// switch (#61). Players without an assigned role play their best natural one.
/// </summary>
public sealed class Tactic
{
    /// <summary>True for teams run by the computer: the coach picks system, scheme and matchups before each game.</summary>
    public bool Auto { get; set; } = true;
    public OffensiveSystem System { get; set; } = OffensiveSystem.Balanced;
    public DefensiveScheme Scheme { get; set; } = DefensiveScheme.Man;
    /// <summary>Role per player id. Missing = the player's best natural role (<see cref="Roles.Best"/>).</summary>
    public Dictionary<int, Role> Roles { get; set; } = new();
    /// <summary>Player id who guards the other team's best scorer when both are on the floor (null = normal matchups).</summary>
    public int? StarStopperId { get; set; }
    /// <summary>Send a second defender at the other team's best scorer: he shoots less and worse, his teammates get open looks.</summary>
    public bool DoubleStar { get; set; }
    /// <summary>Run 194 (college): press full court after made baskets and dead balls. More turnovers and a faster game,
    /// but a broken press gives up layups, and the pressers tire faster and foul more. <see cref="Engine.Tactics"/> has the numbers.</summary>
    public bool FullCourtPress { get; set; }
    public List<TacticPreset> Presets { get; set; } = new();
    /// <summary>Preset used in the last five minutes of the fourth quarter and overtime when the score is within six (null = keep the current tactics).</summary>
    public string? LateGamePreset { get; set; }

    /// <summary>
    /// The systems and schemes this team ran in its last few games, newest last (run 21, #267). Other coaches scout it:
    /// a team that has run the same thing three games running is expected to run it again.
    /// </summary>
    public List<OffensiveSystem> RecentSystems { get; set; } = new();
    /// <summary>
    /// Manual coaches only (run 21, #268): at halftime the assistant reads what the other bench is actually running and
    /// switches to the counter for the second half. Your saved tactics don't change. K65 (run 354): in a game you watch too,
    /// unless you changed the system or scheme yourself on the live screen.
    /// </summary>
    public bool HalftimeAdjust { get; set; } = true;
    /// <summary>
    /// Manual coaches only (#268): before every game the assistant sets the system, scheme and star matchup from his
    /// scouting report, as an auto coach would. Your roles, sliders and presets stay yours.
    /// </summary>
    public bool AssistantPlans { get; set; }
    /// <summary>SA1 (run 579, Danny's "my assistant runs the games"): on top of the plan (<see cref="AssistantPlans"/>, always on with
    /// it) the assistant has the roles, the press, halftime and the lineup. Set and cleared by <see cref="Engine.CoachAi.HandOverGames"/>
    /// and <see cref="Engine.CoachAi.TakeBackGames"/>. False when off, and then not written.</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool AssistantRuns { get; set; }
    /// <summary>SA1: the bench picks the roles and the press itself: a computer coach, or an assistant who runs the games.</summary>
    [global::System.Text.Json.Serialization.JsonIgnore]
    public bool BenchCalls => Auto || AssistantRuns;
    public List<DefensiveScheme> RecentSchemes { get; set; } = new();

    /// <summary>K52 (run 463): how familiar the side is with each offensive system (by the enum's value, 0–1), grown by
    /// running it (<see cref="Engine.Familiarity"/>). Null until the side's first game (then every option reads the
    /// league's usual), and then not written, so an older save reads as before.</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double[]? SystemFamiliarity { get; set; }
    /// <summary>K52 (run 463): the same for each defensive scheme.</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double[]? SchemeFamiliarity { get; set; }
    /// <summary>K52 (run 463): "keep my system, adjust per opponent". A manual coach keeps his own system and scheme all
    /// game (no halftime switch), and before every game his assistant sets the star matchup and the double for that
    /// opponent (<see cref="Engine.CoachAi.Prepare"/>). False when off, and then not written.</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool KeepSystem { get; set; }
    /// <summary>N1 (run 577): the coach has answered "Keep my system?" himself, so picking a system no longer turns it on.
    /// False until then, and then not written.</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool KeepSystemAnswered { get; set; }
    /// <summary>N1 (run 577): a side with no memory between events (every national team but yours): it learns no plan, so it
    /// plays at the usual familiarity. Set when the side is built, never saved.</summary>
    [global::System.Text.Json.Serialization.JsonIgnore]
    public bool OneEventOnly { get; set; }

    /// <summary>N1 (run 577, Danny's answer 6 in `usa-depth-plan`): the coach picked a system or scheme himself. He keeps it
    /// from then on, unless he has said otherwise. True when this turned "Keep my system" on.</summary>
    public bool ChoseOwnPlan()
    {
        if (Auto || AssistantPlans || KeepSystem || KeepSystemAnswered) return false;
        OwnMatchups = !AssistantsMatchups && (StarStopperId != null || DoubleStar || Matchups is { Count: > 0 });
        return KeepSystem = true;
    }

    /// <summary>N1 (run 577 review): while he keeps his system the coach set the star's defender, the double or a matchup
    /// himself, so the assistant leaves them alone. False when not, and then not written.</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool OwnMatchups { get; set; }
    /// <summary>Run 578 (577's review): the stopper, the double and the matchups now set are the assistant's, from a plan he filled in or
    /// played, so a coach who then picks a system hasn't chosen them. False when not known, and then not written.</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool AssistantsMatchups { get; set; }
    /// <summary>The assistant sets the star matchup and the double before each game, inside the system the coach keeps.</summary>
    [global::System.Text.Json.Serialization.JsonIgnore]
    public bool AssistantMatches => KeepSystem && !OwnMatchups;

    public Role RoleOf(Player p) => Roles.TryGetValue(p.Id, out var r) ? r : Hardwood.Core.Model.Roles.Best(p);

    /// <summary>Target pace, possessions per 48 minutes.</summary>
    public double Pace { get; set; } = 99;
    /// <summary>0 = never shoot threes, 100 = three-point heavy. Shifts the shot mix.</summary>
    public int ThreePointEmphasis { get; set; } = 50;
    /// <summary>0 = send everyone back, 100 = crash the offensive glass hard.</summary>
    public int CrashGlass { get; set; } = 50;
    /// <summary>0 = conservative contain, 100 = gamble for steals.</summary>
    public int DefensiveAggression { get; set; } = 50;
    /// <summary>0 = spread touches, 100 = run everything through the stars.</summary>
    public int StarUsage { get; set; } = 50;

    /// <summary>TX1 (run 329): the tactics redo's location, possession and pick &amp; roll levers. Null = every lever
    /// Normal (#TX-a), and then nothing is written, so an untouched team's saved tactic is what it was.</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TacticLevers? Levers { get; set; }
    /// <summary>TX1 (run 329; TX4 plays it): each defender's assignment, by player id. Missing = the head coach decides;
    /// null when none is set (not written).</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, DefAssignment>? Assignments { get; set; }
    /// <summary>Run 349 (Tactics part 2b, the mock-up's MATCHUPS): who guards whom, as their player's id → your defender's
    /// id, set by swapping pairs on the Defence tab or "Suggest matchups". The engine's defender pick reads it right after
    /// the star stopper (<c>GameSimulator.PickDefender</c>). Entries for players not on the floor are simply not read, so a
    /// repeat opponent finds his matchups kept. Null when none is set (not written), and then nothing changes (#TX-a).</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, int>? Matchups { get; set; }

    /// <summary>Run 347 (danny-assistant-decides-dec5): the head coach's own set-up, kept from the moment he hands the plan
    /// to his assistant ("Assistant decides") until he takes control back ("go back to mine" restores it). Null otherwise,
    /// and then not written.</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public OwnSetup? Own { get; set; }

    /// <summary>TX1: one lever's step (0 when none is set).</summary>
    public int Lever(LocationLever l) => Levers?.Get(l) ?? 0;
    public int Lever(PossessionLever p) => Levers?.Get(p) ?? 0;
    [global::System.Text.Json.Serialization.JsonIgnore]
    public int PickAndRollStep => Levers?.PickAndRoll ?? 0;   // review: a get-only property is still written without this

    /// <summary>TX1: set a lever; back to null when every lever is Normal again.</summary>
    public void SetLever(LocationLever l, int step) { var v = Levers ?? new TacticLevers(); v.Set(l, step); Levers = v.IsNormal ? null : v; }
    public void SetLever(PossessionLever p, int step) { var v = Levers ?? new TacticLevers(); v.Set(p, step); Levers = v.IsNormal ? null : v; }
    public void SetPickAndRoll(int step) { var v = Levers ?? new TacticLevers(); v.PickAndRoll = LeverSteps.Clamp(step); Levers = v.IsNormal ? null : v; }

    /// <summary>TX1: a defender's assignment (<see cref="DefAssignment.HeadCoach"/> when none is set).</summary>
    public DefAssignment AssignmentOf(int playerId) => Assignments != null && Assignments.TryGetValue(playerId, out var a) ? a : DefAssignment.HeadCoach;
    public void SetAssignment(int playerId, DefAssignment a)
    {
        if (a == DefAssignment.HeadCoach) { Assignments?.Remove(playerId); if (Assignments is { Count: 0 }) Assignments = null; return; }
        (Assignments ??= new())[playerId] = a;
    }
}

/// <summary>Run 347: what the head coach had set before the assistant took over: the plan's controls the assistant
/// writes (system, scheme, pace, pressure, the plays, the star matchup and the assignments). Roles and the press stay his.</summary>
public sealed class OwnSetup
{
    public OffensiveSystem System { get; set; }
    public DefensiveScheme Scheme { get; set; }
    public double Pace { get; set; } = 99;
    public int DefensiveAggression { get; set; } = 50;
    public int? StarStopperId { get; set; }
    public bool DoubleStar { get; set; }
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TacticLevers? Levers { get; set; }
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, DefAssignment>? Assignments { get; set; }
    /// <summary>Run 349: his matchups (their player → your defender).</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, int>? Matchups { get; set; }

    /// <summary>SA1 (run 579): what else he had set when the assistant took over the games. Null when only the plan was handed over,
    /// and then not written.</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public OwnGames? Games { get; set; }

    /// <summary>A deep copy, exactly what a reload would give.</summary>
    public OwnSetup Copy() => Persistence.SaveFile.FromJson<OwnSetup>(Persistence.SaveFile.ToJson(this))!;

    public static OwnSetup Of(Tactic t) => new()
    {
        System = t.System, Scheme = t.Scheme, Pace = t.Pace, DefensiveAggression = t.DefensiveAggression,
        StarStopperId = t.StarStopperId, DoubleStar = t.DoubleStar, Levers = t.Levers?.Clone(),
        Assignments = t.Assignments is { } a ? new Dictionary<int, DefAssignment>(a) : null,
        Matchups = t.Matchups is { } m ? new Dictionary<int, int>(m) : null,
    };

    public void ApplyTo(Tactic t)
    {
        t.System = System; t.Scheme = Scheme; t.Pace = Pace; t.DefensiveAggression = DefensiveAggression;
        t.StarStopperId = StarStopperId; t.DoubleStar = DoubleStar; t.Levers = Levers?.Clone();
        t.Assignments = Assignments is { Count: > 0 } a ? new Dictionary<int, DefAssignment>(a) : null;
        t.Matchups = Matchups is { Count: > 0 } m ? new Dictionary<int, int>(m) : null;
    }
}

/// <summary>SA1 (run 579): what a coach had set beyond the plan when his assistant took over the games: the rotation, the roles, the
/// press, halftime, the late-game plan and the three dials the assistant leaves at Normal.</summary>
public sealed class OwnGames
{
    /// <summary>His rotation (null: it was automatic), and who was on the roster then, so men who came since can be told from men he left out.</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DepthChart? Depth { get; set; }
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<int>? Roster { get; set; }
    /// <summary>The plan was the assistant's already, so taking the games back leaves it with him.</summary>
    public bool HePlanned { get; set; }
    public Dictionary<int, Role> Roles { get; set; } = new();
    public bool FullCourtPress { get; set; }
    public bool HalftimeAdjust { get; set; } = true;
    public string? LateGamePreset { get; set; }
    public int ThreePointEmphasis { get; set; } = 50;
    public int CrashGlass { get; set; } = 50;
    public int StarUsage { get; set; } = 50;

    public static OwnGames Of(Tactic t) => new()
    {
        Roles = new(t.Roles), FullCourtPress = t.FullCourtPress, HalftimeAdjust = t.HalftimeAdjust, LateGamePreset = t.LateGamePreset,
        ThreePointEmphasis = t.ThreePointEmphasis, CrashGlass = t.CrashGlass, StarUsage = t.StarUsage,
    };

    /// <summary>Everything but the rotation, back on the tactic.</summary>
    public void ApplyTo(Tactic t)
    {
        t.Roles = new(Roles); t.FullCourtPress = FullCourtPress; t.HalftimeAdjust = HalftimeAdjust; t.LateGamePreset = LateGamePreset;
        t.ThreePointEmphasis = ThreePointEmphasis; t.CrashGlass = CrashGlass; t.StarUsage = StarUsage;
    }
}

public sealed class League
{
    public required string Name { get; init; }
    /// <summary>The year the current season starts (2026 for 2026-27).</summary>
    public int Season { get; set; }
    public List<Team> Teams { get; } = new();
    public Rules Rules { get; init; } = Rules.Nba;
    public Finance Finance { get; set; } = Finance.HardCapDefault;
    /// <summary>Players without a team (free agents, undrafted), still in the world.</summary>
    public List<Player> FreeAgents { get; } = new();
    /// <summary>College exists in this world (decision #98): its graduates replace the generated graduate class.</summary>
    public bool CollegeActive { get; set; }
    /// <summary>Retired players, kept for history.</summary>
    public List<Player> Retired { get; } = new();
    public List<SeasonSummary> History { get; } = new();
    public int NextPlayerId { get; set; } = 1;
    /// <summary>Every future draft pick in the world (both rounds, several years ahead).</summary>
    public List<DraftPickAsset> Picks { get; } = new();
    public Dictionary<int, Season.CareerTotals> Careers { get; } = new();
    /// <summary>Staff without a team, available to hire.</summary>
    public List<Staff> FreeStaff { get; } = new();
    public int NextStaffId { get; set; } = 1;
    public List<Season.HallOfFamer> HallOfFame { get; } = new();
    /// <summary>Single-game records and career milestones (roadmap 4, the living history). Empty for saves made before it.</summary>
    public Season.RecordBook Records { get; set; } = new();
    /// <summary>What the manager has handed to his staff (roadmap 12). Saved as JSON in meta; older saves delegate nothing.</summary>
    public Season.Delegation Delegation { get; set; } = new();
    /// <summary>Press conferences, locker-room moments and the team spirit they leave (people part 2). Saved as JSON in meta.</summary>
    public People.MediaDesk Media { get; set; } = new();
    /// <summary>The in-season cup (run 223): this season's groups and knockouts, and past winners. Saved as JSON in meta.</summary>
    public Season.CupBook Cup { get; set; } = new();
    /// <summary>L11 (run 496): the National Cup, every US club's knockout cup. Saved as optional JSON in meta (`national_cup`).</summary>
    public Season.NationalCupBook NationalCup { get; set; } = new();
    /// <summary>W3 (run 231): sons of retired players found in new classes. Saved as JSON in meta; older saves have none.</summary>
    public People.LineageBook Lineage { get; set; } = new();
    /// <summary>W4 (run 243): retired players and the jobs they took after playing. Saved as optional meta <c>second_careers</c>.</summary>
    public People.SecondCareerBook SecondCareers { get; set; } = new();
    /// <summary>W5 (run 246): your club's rivalries and how hot they are. Saved as optional meta <c>rivalry_heat</c>.</summary>
    public Season.RivalryBook RivalryHeat { get; set; } = new();
    /// <summary>Run 367: each finished season's ability (season → player id → ability), read before the summer changes it: the
    /// NBA's players and your own. The Player page's "Ability by season". Saved as optional meta <c>ability_log</c>.</summary>
    public Dictionary<int, Dictionary<int, int>> AbilityLog { get; set; } = new();
    /// <summary>Staff F2 (run 310): the staff you starred on Staff search, by staff id. Saved as optional meta
    /// <c>staff_shortlist</c>; older saves have none. Ids of men hired since stay until hired by you (then removed).</summary>
    public List<int> StaffShortlist { get; set; } = new();
    /// <summary>Run 459: staff who ended contract talks with you this season (they won't talk again until the next). Saved as
    /// optional meta <c>staff_talks_off</c>; older saves have none.</summary>
    public Season.StaffTalksOff StaffTalksOff { get; set; } = new();
    /// <summary>H244 (run 240): retired players who have the Hall of Fame score but are still waiting out the real rule
    /// (four full seasons retired). Player id → the class they join. Saved as optional meta <c>hall_pending</c>.</summary>
    public Dictionary<int, int> HallPending { get; set; } = new();
    /// <summary>Run 453 (honours at the arena): the Hall's induction nights, jersey nights and statues. Saved as optional
    /// meta <c>honour_nights</c>; older saves have none.</summary>
    public Season.HonourBook Honours { get; set; } = new();
    public int NextPickId { get; set; } = 1;
    public const int PickYearsAhead = 7;

    public IEnumerable<DraftPickAsset> PicksOwnedBy(int teamId) => Picks.Where(p => p.OwnerTeamId == teamId).OrderBy(p => p.Year).ThenBy(p => p.Round);

    /// <summary>Make sure each team has own picks for every year through Season + PickYearsAhead.</summary>
    public void EnsurePicks()
    {
        for (int year = Season + 1; year <= Season + PickYearsAhead; year++)
        foreach (var t in Teams)
        for (int round = 1; round <= 2; round++)
            if (!Picks.Any(p => p.Year == year && p.Round == round && p.OriginalTeamId == t.Id))
                Picks.Add(new DraftPickAsset { Id = NextPickId++, Year = year, Round = round, OriginalTeamId = t.Id, OwnerTeamId = t.Id });
    }

    public Team TeamById(int id) => Teams.First(t => t.Id == id);
    public IEnumerable<Player> AllActivePlayers => Teams.SelectMany(t => t.Roster);
}

/// <summary>
/// League money rules. Since Nov 9 2026 (decision #52) the NABL uses an NBA-style soft cap: <see cref="HardCap"/> is the
/// salary cap (the name is kept for save compatibility). Signing another team's free agent needs cap room, the
/// mid-level exception, or a minimum deal; a team may re-sign its own players over the cap (Bird rights); nobody may
/// pass the apron. The tax line, apron and exception are derived from the cap with the NBA's 2025-26 ratios.
/// </summary>
public sealed record Finance(long HardCap, long MinSalary, int RosterMax, int RosterMin, long RookieScaleFirstPick)
{
    /// <summary>
    /// The open market (decision #80, from Nov 9 2026): no cap, no draft, no Bird rights. Every club spends within the
    /// wage budget its owner sets from its revenue. The cap fields below are kept only for old code paths and saves.
    /// </summary>
    public bool OpenMarket { get; init; } = true;
    /// <summary>Soft cap with Bird rights (true) or a strict hard cap (false).</summary>
    public bool SoftCap { get; init; } = true;
    /// <summary>The salary cap: room under it is what lets a team sign other teams' free agents.</summary>
    public long SalaryCap => HardCap;
    /// <summary>Luxury tax line (NBA: 1.215 × cap). AI teams stay under it unless contending.</summary>
    public long TaxLine => Round(HardCap * 1.215);
    /// <summary>Absolute payroll ceiling (NBA second apron: 1.344 × cap). With a hard cap, the cap itself.</summary>
    public long Apron => SoftCap ? Round(HardCap * 1.344) : HardCap;
    /// <summary>Mid-level exception: once per offseason, a team over the cap may sign one free agent up to this (NBA: 0.091 × cap).</summary>
    public long MidLevel => Round(HardCap * 0.091);
    /// <summary>Tax owed per dollar over the tax line (shown to the player; AI teams avoid it).</summary>
    public double TaxRate => 1.5;
    public long TaxBill(long payroll) => payroll > TaxLine ? (long)((payroll - TaxLine) * TaxRate) : 0;

    /// <summary>One line for the UI: payroll against the cap, tax line and apron.</summary>
    public string Describe(long payroll)
    {
        static string M(long v) => $"${v / 1e6:F1}M";
        if (OpenMarket) return $"wages {M(payroll)}";
        if (!SoftCap) return $"payroll {M(payroll)} · hard cap {M(HardCap)} · room {M(HardCap - payroll)}";
        string vsCap = payroll <= SalaryCap ? $"cap room {M(SalaryCap - payroll)}" : $"{M(payroll - SalaryCap)} over the cap";
        string tax = payroll > TaxLine ? $" · luxury tax {M(TaxBill(payroll))}" : "";
        return $"payroll {M(payroll)} · {vsCap} · cap {M(SalaryCap)} · tax line {M(TaxLine)} · apron {M(Apron)}{tax}";
    }
    private static long Round(double v) => (long)Math.Round(v / 100_000) * 100_000;

    public static readonly Finance HardCapDefault = new(
        HardCap: 165_000_000,
        MinSalary: 1_200_000,
        RosterMax: 15,
        RosterMin: 13,
        RookieScaleFirstPick: 11_000_000);
}

/// <summary>One finished season, kept in league history.</summary>
public sealed class SeasonSummary
{
    public int Season { get; init; }
    public int ChampionTeamId { get; init; }
    public int RunnerUpTeamId { get; init; }
    public List<(int teamId, int wins, int losses)> Records { get; init; } = new();
    public int? MvpPlayerId { get; init; }
    public int? ScoringLeaderPlayerId { get; init; }
    public int? FinalsMvpPlayerId { get; set; }
    public Season.SeasonAwards? Awards { get; set; }
}

/// <summary>Rules set, selectable per competition.</summary>
public sealed record Rules(
    string Name,
    int Periods,
    int MinutesPerPeriod,
    int ShotClockSeconds,
    int FoulsToFoulOut,
    int TeamFoulBonusThreshold,
    double ThreePointDistanceM,
    double PaceScale = 1.0,
    double TalentScale = 1.0,
    bool NeutralSite = false,
    double HomeScale = 1.0,
    double ShotLogitShift = 0,
    double FoulScale = 1.0,
    double OffRebShift = 0,
    double TurnoverShift = 0,
    double ThreeRateScale = 1.0,
    double ThreeLogitShift = 0,
    double CommonFoulScale = 1.0,
    int DoubleBonusFouls = 0,
    bool FoulsCarryIntoOvertime = false,
    double TeamFormSd = 0)
{
    /// <summary>K21 (run 163): a whole team's shooting night, drawn once per side per game (sd in shot logits; 0 = none, and
    /// then no random number is drawn, so every other competition plays exactly as before). Used for March Madness only:
    /// a single elimination game on a strange court is where a team runs hot or cold together.</summary>
    public bool HasTeamForm => TeamFormSd > 0;

    /// <summary>K11 (run 134): the bonus is a one-and-one from <see cref="TeamFoulBonusThreshold"/> team fouls in a half and two
    /// shots from <see cref="DoubleBonusFouls"/> (college). 0 = two shots from the threshold (the pros, FIBA).</summary>
    public bool OneAndOne => DoubleBonusFouls > TeamFoulBonusThreshold;

    /// <summary>The free throws a common foul gives once the defence has <paramref name="teamFouls"/> team fouls (this one
    /// counted): 0 before the bonus, 1 for a one-and-one (a second shot only if the first goes in), 2 for two shots.</summary>
    public int BonusShots(int teamFouls) =>
        teamFouls < TeamFoulBonusThreshold ? 0 : OneAndOne && teamFouls < DoubleBonusFouls ? 1 : 2;

    /// <summary>The home side's edge in points, as the quick sim and the pregame line see it (2.5 in the pros; C5 part 2: a college arena's own).</summary>
    public double HomePoints => NeutralSite ? 0 : 2.5 * HomeScale;

    public int GameMinutes => Periods * MinutesPerPeriod;

    public static readonly Rules Nba = new("NBA-style", 4, 12, 24, 6, 5, 7.24);
    public static readonly Rules Fiba = new("FIBA", 4, 10, 24, 5, 5, 6.75);
    /// <summary>H219 (run 212): national-team games (the World Cup, the Olympics, their qualifiers and the continentals) on a
    /// neutral court. FIBA tournaments play slower and score less than club games full of NBA players: tuned to real
    /// tournaments: slower (pace 0.9), more physical (shots a little harder, more whistles and turnovers). Tuned with
    /// `Run212FibaProbe` on seeds 31 and 2026 (352 sides each, the 32 best national twelves): 79-80 points a side (was 91-93),
    /// 78 possessions, FG 43%, 3P 33-34%, 18 free throws and 12 turnovers, as at the 2019 and 2023 World Cups.</summary>
    public static readonly Rules FibaNational = Fiba with { NeutralSite = true, PaceScale = 0.9, TurnoverShift = 0.02, ShotLogitShift = -0.08, FoulScale = 1.2 };
    /// <summary>
    /// College: two 20-minute halves, a 30-second clock, five fouls (decision #95). C4 step 0 (#185): the 30-second clock
    /// slows the game to about 68 possessions (pace scale), and talent gaps count for more than in the pros, so the
    /// favourite wins more often (talent scale; see <see cref="EngineConfig.ForTalentScale"/>).
    /// </summary>
    /// K11 (run 134, critic review #18): the college box score, not the NBA's. More offensive rebounds, turnovers and
    /// whistles, more threes at a lower make rate, the one-and-one from the 7th team foul in a half and two shots from the
    /// 10th (fouls carry into overtime). Tuned with `hardwood collegebox` against D-I norms: ORB% ≈ 29-30, TOV% ≈ 17-18,
    /// FTA/FGA ≈ 32, 3PA rate ≈ 39-40, about 72 points a side. K28 (run 177): late-game fouling added about 1.5 free throws
    /// a side, so the common-foul scale went 1.6 → 1.45 to keep FTA/FGA where it was (33.6 on 1,500 games of seed 77).
    public static readonly Rules College = new("College", 2, 20, 30, 5, 7, 6.75, PaceScale: 0.9, TalentScale: 1.9,
        FoulScale: 1.2, OffRebShift: 0.10, TurnoverShift: 0.035, ThreeRateScale: 1.55, ThreeLogitShift: -0.12,
        CommonFoulScale: 1.45, DoubleBonusFouls: 10, FoulsCarryIntoOvertime: true);
    /// <summary>College events (invitationals, showcases, conference tournaments, March Madness) are on neutral courts: no home edge.</summary>
    public static readonly Rules CollegeNeutral = College with { NeutralSite = true };
    /// <summary>K21 (run 163): March Madness, a neutral court, a team-wide shooting night (see <see cref="TeamFormSd"/>) and
    /// talent gaps that count a little less than in the season (1.6, not 1.9: nerves, a strange arena, a week to prepare).
    /// Neither lever alone reached real March: the night on its own barely moved the 1-seeds, and a lower talent scale on
    /// its own cut 1 v 16 before 5 v 12. Tuned with `hardwood madness` (150 tournaments) on seeds 31, 77 and 2026: 1-seed
    /// titles 59-62% (was 73-75%), 5 v 12 66-71% (72-75%), 1 v 16 97-98%, and a 5-seed-or-worse champion in every 150.</summary>
    public static readonly Rules CollegeMadness = CollegeNeutral with { TeamFormSd = MadnessTeamFormSd, TalentScale = MadnessTalentScale };
    /// <remarks>Run 169 (K21 re-check): after timeouts (run 168) 1.6 gave 1-seed titles 71% and 66% on seeds 31 and 77 (150
    /// tournaments each), above the 45-65% band, so 1.55.</remarks>
    public const double MadnessTalentScale = 1.55;
    public const double MadnessTeamFormSd = 0.20;
}
