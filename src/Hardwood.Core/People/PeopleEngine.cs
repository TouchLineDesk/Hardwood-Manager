using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Core.People;

/// <summary>Something a player or team did this week that the human should hear about.</summary>
public sealed record PeopleEvent(Player Player, Team Team, PeopleEventKind Kind, string Text);
/// <summary>A week's reading of a team's mood: chemistry and average morale.</summary>
public sealed record MoodSnapshot(DateOnly Date, double Chemistry, double Morale);

public enum PeopleEventKind { WantsTalk, TradeRequest, PromiseKept, PromiseBroken, Settled, DressingRoom, Escalated, Soured }

/// <summary>A promise the coach made a player (decision #64): more minutes over his next ten games.</summary>
public sealed class Promise
{
    public int PlayerId { get; set; }
    /// <summary>The team that made the promise (a traded player's minutes promise lapses; a trade promise is kept).</summary>
    public int TeamId { get; set; }
    public double TargetMpg { get; set; }
    public int GamesAtStart { get; set; }
    public double MinutesAtStart { get; set; }
    public DateOnly Made { get; set; }
    public int Games { get; set; } = 10;
    /// <summary>"minutes", "trade" (a promise to trade him within 30 days) or <see cref="Move"/>.</summary>
    public string Kind { get; set; } = "minutes";
    /// <summary>K100 (run 558): he can go when a bigger club next bids. Judged by that bid; it lapses after <see cref="Until"/>.</summary>
    public const string Move = "move";
    /// <summary>The last day of a <see cref="Move"/> promise (null for the others and in older saves).</summary>
    public DateOnly? Until { get; set; }
}

/// <summary>
/// Players as people (decision #64). Each week every player's morale drifts toward what his situation warrants:
/// minutes against what his standing on the team leads him to expect, winning, his contract, how well his role suits
/// him, and the team's chemistry, all weighted by personality (ego and ambition care about minutes and money,
/// temperament sets how fast moods swing). Chemistry grows with continuity and happy, team-first players and drops
/// with roster churn, unhappy players and clashing egos. Both feed back into games (EngineConfig.MoraleLogit,
/// ChemistryLogit) and into whether a player re-signs.
/// </summary>
public static class PeopleEngine
{
    /// <summary>The end of a settled request that only reads right while there is a season left (H1037).</summary>
    public const string SeesItOut = " and will see out the season";
    public const double Neutral = 60;
    /// <summary>K9 (run 165): below this morale a player counts as unhappy in the room (the weekly unhappy spell's line too).</summary>
    public const double UnhappyLine = 38;
    /// <summary>K9 (run 165): what each unhappy college player costs the chemistry target.</summary>
    public const double SulkCost = 4;

    /// <summary>K9 (run 165): the team's unhappy players, unhappiest first.</summary>
    public static List<Player> Sulking(Team team) => team.Roster.Where(p => p.Morale < UnhappyLine).OrderBy(p => p.Morale).ThenBy(p => p.Id).ToList();

    /// <summary>Minutes a player expects from where he ranks on the roster by ability.</summary>
    public static double ExpectedMinutes(Player p, Team team)
    {
        int rank = team.Roster.OrderByDescending(x => x.CurrentAbility).ToList().IndexOf(p) + 1;
        double baseMins = rank switch { <= 0 => 0, <= 2 => 34, <= 5 => 29, <= 7 => 22, <= 9 => 15, <= 11 => 8, _ => 3 };
        // Young players on cheap deals accept a smaller role.
        return baseMins;
    }

    /// <summary>
    /// K9 (run 165, the dressing room): how much a college player's class year weighs on his wish for minutes. A freshman
    /// accepts waiting his turn; a senior in his last season doesn't (Fr 0.8, So 1.0, Jr 1.2, Sr 1.4).
    /// </summary>
    public static double ClassWeight(Player p, DateOnly today) =>
        // An incoming freshman (enrolled before July 1) counts in next year, as the program's own count does.
        (College.CollegeWorld.ClassYearOf(p, College.CollegeWorld.SchoolYear(today))
         ?? College.CollegeWorld.ClassYearOf(p, College.CollegeWorld.SchoolYear(today) + 1))?.Year switch { 1 => 0.8, 3 => 1.2, 4 => 1.4, _ => 1.0 };

    /// <summary>
    /// K9 (run 165): how much of the team's winning a college player feels part of (1 = all of it). A player getting well
    /// under the minutes he expects (8+, the top eleven) enjoys the wins less: at a third of them, a third of the lift. The pros keep 1.
    /// </summary>
    public static double Involvement(Player p, Team team, PlayerSeasonStats? stats)
    {
        if (stats is not { Games: >= 3 }) return 1;
        double expected = ExpectedMinutes(p, team);
        return expected >= 8 && stats.Mpg < expected ? Math.Clamp(stats.Mpg / expected, 0.25, 1) : 1;
    }

    /// <summary>The season a date belongs to (a season runs from July to June, as contracts' <see cref="Contract.StartSeason"/>).</summary>
    public static int SeasonYear(DateOnly d) => d.Month >= 7 ? d.Year : d.Year - 1;

    /// <summary>H707 (run 524): a deal a player doesn't grumble about however far below his market it is: his rookie scale
    /// (a first-round pick in his first four seasons, or any drafted player on a team-option deal) or a deal that began
    /// this season (he signed it; the grievance can come next season).</summary>
    public static bool AcceptedDeal(Player p, Contract c, DateOnly today)
    {
        int season = SeasonYear(today);
        if (c.StartSeason >= season) return true;
        if (p.Draft is { } d && season - d.Year <= 3 && (d.Round == 1 || c.TeamOption)) return true;
        return false;
    }

    /// <summary>H775 (runs 602, L7): an injury of two weeks or more, while he is out. His minutes say nothing about his mood, good or bad, until he
    /// is back; he raises no new complaint; and nobody promises him minutes.</summary>
    public static bool LongHurt(Player p, DateOnly today) => p.IsHurt(today) && p.Injury!.ReturnDate.DayNumber - p.Injury.Occurred.DayNumber >= 14;
    public const string MissesPlaying = "Misses playing while he's hurt";

    /// <summary>What's driving a player's mood this week, each with its effect on his target morale.</summary>
    /// <param name="college">K9 (run 165): a college player weighs minutes by his class year, and winning lifts him only as
    /// far as he's part of it (<see cref="ClassWeight"/>, <see cref="Involvement"/>).</param>
    public static List<(string reason, double effect)> Factors(Player p, Team team, double winPct, PlayerSeasonStats? stats, Finance finance, DateOnly today,
                                                               double salaryScale = 1, bool college = false)
    {
        var f = new List<(string, double)>();
        var h = p.Hidden;
        bool sidelined = LongHurt(p, today);
        double involvement = college && !sidelined ? Involvement(p, team, stats) : 1;
        if (!sidelined && stats is { Games: >= 3 })
        {
            double expected = ExpectedMinutes(p, team);
            double gap = stats.Mpg - expected;
            double cw = college ? ClassWeight(p, today) : 1;
            double weight = (0.6 + (h.Ego + h.Ambition) / 40.0) * (gap < 0 ? cw : 1);
            double e = Math.Clamp(gap * 1.7, -32, 4) * weight;
            if (Math.Abs(e) >= 2)
                f.Add((gap < 0
                    ? cw >= 1.4 ? $"A senior who wants his turn ({stats.Mpg:0} a game; expects about {expected:0})" : $"Wants more minutes ({stats.Mpg:0} a game; expects about {expected:0})"
                    : $"Happy with his minutes ({stats.Mpg:0} a game)", e));
        }
        if (stats is { Games: >= 5 } || winPct > 0)
        {
            double e = (winPct - 0.5) * 44 * (0.5 + h.Ambition / 20.0);
            if (e > 0) e *= involvement;
            if (Math.Abs(e) >= 2) f.Add((winPct >= 0.5 ? (involvement < 0.6 ? "Winning, but he isn't part of it" : "Enjoying winning") : "Frustrated by losing", e));
        }
        if (p.Contract is { } c && c.Salary > 0)
        {
            double market = ContractMarket.MarketSalary(p.CurrentAbility, p.Age(today), finance) * salaryScale;
            double ratio = c.Salary / Math.Max(1.0, market);
            // H707 (run 524): a rookie-scale deal, or one that began this season, isn't a grievance yet.
            if (ratio < 0.65 && !AcceptedDeal(p, c, today)) f.Add(("Feels underpaid", -8 * (0.5 + h.Ambition / 20.0)));
            else if (ratio > 1.3) f.Add(("Well paid", 3));
        }
        // H204 (run 203): in college the fit is judged against his own best role, not the absolute star scale.
        int suits = Roles.Suitability(p, team.Tactic.RoleOf(p), college);
        if (suits > 0) f.Add(($"Suits his role ({Roles.Info(team.Tactic.RoleOf(p)).Name})", 3));
        else if (suits < 0) f.Add(($"Doesn't suit his role ({Roles.Info(team.Tactic.RoleOf(p)).Name})", -6));
        double chem = (team.Chemistry - Neutral) * 0.15;
        if (Math.Abs(chem) >= 2) f.Add((team.Chemistry >= Neutral ? "Likes the team spirit" : "Unsettled in the locker room", chem));
        if (p.IsHurt(today)) f.Add((sidelined ? MissesPlaying : "Frustrated by his injury", -3));
        if (p.IsIneligible(today)) f.Add(("Ineligible: his grades", -4)); // CS7 part 2c (run 175)
        if (p.TradeRequested) f.Add(("Wants out", -8));
        if (team.Coach is { MoraleBonus: var mb } && Math.Abs(mb) >= 1) f.Add((mb > 0 ? "Plays for his coach" : "Not inspired by the coach", mb));
        // Run 288 (S3, #1371): a week of practice you set with hard days (three loaded sessions) costs a little; days off win
        // some back. Your club only (team.Coach is you), and only a week you set: a ready week (the slider) costs nothing.
        if (team.Coach != null && PracticeWeek.MoraleFactor(team.Training) is { } practice) f.Add(practice);
        if (p.BoostUntil is { } until && until > today && p.MoodBoost != 0) f.Add((p.BoostReason ?? "Settled", p.MoodBoost));
        if (p.ForSaleMood != 0) f.Add((p.ForSaleMood > 0 ? "You're finding him a club" : "You've put him up for sale", p.ForSaleMood));   // K78 (run 612)
        // I5 (run 213): his summer with his country, its own line (run 196's lesson: a Boost would be swallowed by a bigger one).
        if (p.International is { } intl && today >= intl.From && today < intl.Until) f.Add((intl.Reason, intl.Effect));
        if (college) // run 196: captains, a lost captaincy and Senior Night, each its own line
        {
            if (team.CaptainIds.Contains(p.Id)) f.Add((College.Captaincy.CaptainReason, College.Captaincy.CaptainMorale));
            else if (team.StrippedUntil.TryGetValue(p.Id, out var su) && su > today) f.Add((College.Captaincy.LostReason, College.Captaincy.LostCaptaincy));
            if (team.HonouredIds.Contains(p.Id)) f.Add((College.Captaincy.HonouredReason, College.Captaincy.SeniorNightLift));
        }
        return f;
    }

    /// <summary>Give a player a lasting lift (replaces a smaller one).</summary>
    public static void Boost(Player p, double amount, DateOnly until, string reason, DateOnly today)
    {
        bool active = p.BoostUntil is { } u && u > today;
        // K37 A (review, run 442): a player who has soured stays soured until the summer; a talk or a kept promise
        // can't turn his season-long drag into a season-long lift (their own morale change still lands).
        if (active && p.BoostReason == SouredReason) return;
        // K100 (run 558): nor does a kind word lift a refused move off his mind; making his peace with it (below) does.
        if (active && p.BoostReason == DeniedReason && reason is not ("Has accepted his situation" or "Withdrew his request to leave")) return;
        if (active && p.MoodBoost >= amount && p.BoostUntil >= until) return;
        p.MoodBoost = active ? Math.Max(amount, p.MoodBoost) : amount;
        p.BoostUntil = active && p.BoostUntil > until ? p.BoostUntil : until;
        p.BoostReason = reason;
    }

    /// <summary>Weeks of unhappiness before a player either asks out or makes his peace (critic review #3: the same players were unhappy all season).</summary>
    public const int DecideWeeks = 4;
    /// <summary>H775 (run L7): the most unhappy weeks that still count when a man comes back from a long injury.</summary>
    public const int WaitingWeeks = DecideWeeks - 2;
    /// <summary>Weeks a trade request can stand before it resolves one way or the other.</summary>
    public const int RequestWeeks = 8;

    // ---- K37 A (run 442, danny-choices-dec14-evening): a college complaint escalates once, then settles or sours ----
    /// <summary>Weeks between the escalation and his decision.</summary>
    public const int ResolveWeeks = 3;
    /// <summary>What taking it to the dressing room costs the team's chemistry, at once.</summary>
    public const double EscalationChemistry = 4;
    /// <summary>A soured player's lasting drag on his mood until the summer (he plays below himself).</summary>
    public const double SourDrag = -10;
    /// <summary>What his souring costs the team's chemistry, at once.</summary>
    public const double SourChemistry = 6;
    /// <summary>The mood line a soured player carries (it also ends the spell: no more complaints this season).</summary>
    public const string SouredReason = "Has soured on you";
    /// <summary>K100 (run 558): the mood line of a man whose move you refused.</summary>
    public const string DeniedReason = "You blocked his move";

    /// <summary>
    /// K37 A: three weeks after he took it to the dressing room, does he settle? Yes if his mood has come back up to
    /// <see cref="UnhappyLine"/> less 8 (30), if you or a team leader spoke with him since and he isn't in despair (12+),
    /// or if he's a true professional (15+). Otherwise he sours.
    /// </summary>
    public static bool SettlesAfterEscalation(Player p, DateOnly since) =>
        p.Morale >= UnhappyLine - 8
        || (p.LastTalk >= since || p.LastLeaderTalk >= since) && p.Morale >= 12
        || p.Hidden.Professionalism >= 15;

    /// <summary>K37 A: he gives up on it for the season: a lasting drag on his mood (replacing any lift) and a hit to the room.</summary>
    public static void Sour(Player p, Team team, DateOnly seasonEnd)
    {
        p.MoodBoost = SourDrag; p.BoostUntil = seasonEnd; p.BoostReason = SouredReason;
        p.UnhappyWeeks = 0; p.ComplaintStage = 0; p.ComplaintDate = null;
        team.Chemistry = Math.Max(10, team.Chemistry - SourChemistry);
    }

    /// <summary>K37 A: the escalation's message (once a spell).</summary>
    public static string EscalationText(Player p, string? reason, double chemistry) =>
        $"{p.Name} has taken his complaint to his teammates{(reason != null ? $": {char.ToLowerInvariant(reason[0])}{reason[1..]}" : "")}. "
        + $"The room feels it: chemistry {(-EscalationChemistry):0}, now {chemistry:0}. He'll make up his mind in about {ResolveWeeks} weeks: "
        + "talk to him, ask a team leader to have a word, or fix the cause (minutes, role). If nothing changes, he sours for the rest of the season.";

    /// <summary>A boost that lifts his target to about "content" (48), whatever is still bothering him.</summary>
    private static double SettleBoost(Player p, Team team, double wp, PlayerSeasonStats? st, Finance finance, DateOnly today, double salaryScale, bool college = false)
    {
        var without = Factors(p, team, wp, st, finance, today, salaryScale, college).Where(x => x.reason != p.BoostReason || p.BoostUntil is not { } u || u <= today);
        return Math.Clamp(50 - Target(without) + (p.TradeRequested ? 8 : 0), 10, 34);
    }

    public static double Target(IEnumerable<(string reason, double effect)> factors) => Math.Clamp(Neutral + factors.Sum(x => x.effect), 5, 98);

    /// <summary>Run 188: the morale number shown beside <see cref="Mood"/>, rounded down so it never crosses a word's line
    /// (49.6 read "50/100" beside "Unhappy").</summary>
    public static int MoraleShown(double morale) => (int)Math.Floor(morale);

    public static string Mood(double morale) => morale switch
    {
        >= 82 => "Delighted",
        >= 68 => "Happy",
        >= 50 => "Content",
        >= 35 => "Unhappy",
        _ => "Very unhappy",
    };

    /// <summary>
    /// Chemistry target for a team: continuity of the rotation, average morale, leaders and team-first players, and
    /// big egos (several egos together clash).
    /// </summary>
    /// <param name="college">K9 (run 165): in college, every unhappy player (morale under <see cref="UnhappyLine"/>) costs the
    /// locker room <see cref="SulkCost"/>, named, up to four: nobody can leave, so the mood stays in the room.</param>
    public static List<(string reason, double effect)> ChemistryFactors(Team team, bool college = false)
    {
        var rot = team.Roster.OrderByDescending(p => p.CurrentAbility).Take(9).ToList();
        var f = new List<(string, double)>();
        if (rot.Count == 0) return f;
        double weeks = rot.Average(p => Math.Min(52, team.WeeksTogether.GetValueOrDefault(p.Id)));
        f.Add((weeks >= 30 ? "A settled group that knows each other" : weeks >= 12 ? "Still getting used to each other" : "Lots of new faces", (weeks - 28) * 0.45));
        double morale = rot.Average(p => p.Morale);
        if (Math.Abs(morale - Neutral) >= 3) f.Add((morale >= Neutral ? "Happy players" : "Unhappy players", (morale - Neutral) * 0.5));
        // Run 196: in college, the captains lead the room (good or bad); the pros (and a college summer) keep the strongest leader.
        if (college && College.Captaincy.ChemistryLine(team) is { } caps)
        {
            f.Add(caps);
            if (team.Roster.Where(p => team.CaptainIds.Contains(p.Id)).FirstOrDefault(p => p.Morale < UnhappyLine) is { } sour)
                f.Add(($"Captain {sour.Name} is unhappy", -College.Captaincy.UnhappyCaptainCost));
        }
        else
        {
            double leaders = rot.Max(p => p.Attributes[Attr.Leadership]);
            if (leaders >= 15) f.Add(("A strong leader in the locker room", (leaders - 14) * 1.5));
        }
        double team1 = rot.Average(p => p.Attributes[Attr.Teamwork]);
        f.Add((team1 >= 11 ? "Team-first players" : "Too many individuals", (team1 - 11) * 2));
        int egos = rot.Count(p => p.Hidden.Ego >= 15);
        if (egos >= 2) f.Add(($"{egos} big egos competing for shots", -(egos - 1) * 4));
        if (team.Coach is { ChemistryBonus: var cb } && Math.Abs(cb) >= 1) f.Add((cb > 0 ? "A disciplined locker room" : "A loose locker room", cb));
        int requests = team.Roster.Count(p => p.TradeRequested);
        if (requests > 0) f.Add(("A player wants out", -5 * requests));
        if (college && Sulking(team) is { Count: > 0 } sulk)
            f.Add((sulk.Count == 1 ? $"{sulk[0].Name} is sulking" : $"{sulk.Count} players sulking (mood under {UnhappyLine:0})", -SulkCost * Math.Min(4, sulk.Count)));
        return f;
    }

    /// <summary>A chemistry reason inside a sentence: "unhappy players", but a player's or a captain's name keeps its capital.</summary>
    internal static string LowerReason(string reason, Team team) =>
        reason.Length == 0 || reason.StartsWith("Captain", StringComparison.Ordinal) || team.Roster.Any(p => reason.StartsWith(p.Name, StringComparison.Ordinal))
            ? reason : char.ToLowerInvariant(reason[0]) + reason[1..];

    /// <summary>
    /// The weekly update for every team in a league: chemistry, then each player's morale, trade requests and
    /// promises. Events concern the human team only (AI teams just live with it).
    /// </summary>
    public static List<PeopleEvent> Weekly(League league, DateOnly today, Func<Team, double> winPct,
        IReadOnlyDictionary<int, PlayerSeasonStats> stats, int? humanTeamId, List<Promise>? promises = null) =>
        Weekly(league.Teams, league.Finance, 1, id => league.Teams.FirstOrDefault(t => t.Id == id), today, winPct, stats, humanTeamId, promises);

    /// <summary>The weekly update for any set of clubs (a club abroad judges wages by its league's market: <paramref name="salaryScale"/>).</summary>
    public static List<PeopleEvent> Weekly(IEnumerable<Team> teams, Finance finance, double salaryScale, Func<int, Team?> teamById, DateOnly today,
        Func<Team, double> winPct, IReadOnlyDictionary<int, PlayerSeasonStats> stats, int? humanTeamId, List<Promise>? promises = null,
        bool allowRequests = true, bool college = false)
    {
        var events = new List<PeopleEvent>();
        var teamList = teams.ToList();
        foreach (var team in teamList)
        {
            // Continuity: count the weeks each player has been here.
            var ids = team.Roster.Select(p => p.Id).ToHashSet();
            foreach (var gone in team.WeeksTogether.Keys.Where(k => !ids.Contains(k)).ToList()) team.WeeksTogether.Remove(gone);
            foreach (var p in team.Roster)
            {
                int w = team.WeeksTogether.GetValueOrDefault(p.Id) + 1;
                team.WeeksTogether[p.Id] = w;
                if (w == 1 && team.WeeksTogether.Count > 1 && team.WeeksTogether.Values.Any(x => x > 1)) Joined(p); // a new arrival
            }

            double chemTarget = Math.Clamp(Neutral + ChemistryFactors(team, college).Sum(x => x.effect), 10, 98);
            team.Chemistry += (chemTarget - team.Chemistry) * 0.25;

            double wp = winPct(team);
            bool human = team.Id == humanTeamId;
            foreach (var p in team.Roster)
            {
                stats.TryGetValue(p.Id, out var st);
                if (st != null && st.TeamId != team.Id) st = null; // stats from another team don't count here
                double target = Target(Factors(p, team, wp, st, finance, today, salaryScale, college));
                double rate = 0.2 + (21 - p.Hidden.Temperament) / 100.0;
                p.Morale = Math.Clamp(p.Morale + (target - p.Morale) * rate, 0, 100);

                bool settled = p.BoostUntil is { } bu && bu > today && p.BoostReason is "Has accepted his situation" or "Withdrew his request to leave" or "Withdrew his trade request" or SouredReason;
                // H775 (run L7): while he is out for weeks a complaint waits: he says nothing new, the count holds (at WaitingWeeks at most, so he
                // has a little time on the floor before he decides), and so does the time he gave you. Once somebody has talked to him the date stays,
                // or the talk would no longer count. A request to leave that he made before still runs its course.
                bool waits = LongHurt(p, today) && !p.TradeRequested;
                p.UnhappyWeeks = !p.TradeRequested && (p.Morale >= 38 || settled) ? 0 : waits ? Math.Min(p.UnhappyWeeks, WaitingWeeks) : p.UnhappyWeeks + 1;
                if (waits && p.ComplaintDate is { } raised && !(p.LastTalk >= raised) && !(p.LastLeaderTalk >= raised)) p.ComplaintDate = raised.AddDays(7);
                // K37 A (run 442): a spell that ends (the cause fixed, or it resolved) closes its complaint.
                // In college an escalation stands until he settles, sours or the summer comes (review: a good week then a bad
                // one must not start a second escalation); his next unhappy month goes straight to the decision.
                if (p.UnhappyWeeks == 0 && !p.TradeRequested && (allowRequests || p.ComplaintStage < 2)) { p.ComplaintStage = 0; p.ComplaintDate = null; }
                var season = new DateOnly(today.Month >= 8 ? today.Year + 1 : today.Year, 6, 30); // the boost lasts the season
                // Every unhappy spell of a man who can play resolves (critic review #3): after about a month he either asks out (egos, ambition,
                // or real misery) or makes his peace with it; a trade request stands about two months before it resolves.
                // Danny, Nov 22 (danny-no-college-transfers-nov22): a college player plays where he starts. With requests off
                // (college), nobody asks out. K37 A (run 442, danny-choices-dec14-evening): instead of nagging all season, his
                // complaint escalates once (he takes it to the dressing room: chemistry pays), and about three weeks later he
                // settles or sours for the rest of the season.
                if (!allowRequests && p.TradeRequested) { p.TradeRequested = false; }
                if (waits) continue;
                bool wantsOut = !p.TradeRequested && p.UnhappyWeeks >= DecideWeeks + Personalities.ExtraPatienceWeeks(p) && (p.Hidden.Ego + p.Hidden.Ambition >= 22 || p.Morale < 26);
                if (wantsOut && !allowRequests)
                {
                    if (p.ComplaintStage < 2)
                    {
                        p.ComplaintStage = 2; p.ComplaintDate = today;
                        team.Chemistry = Math.Max(10, team.Chemistry - EscalationChemistry);
                        if (human)
                        {
                            var worst = Factors(p, team, wp, st, finance, today, salaryScale, college).OrderBy(x => x.effect).FirstOrDefault();
                            events.Add(new(p, team, PeopleEventKind.Escalated, EscalationText(p, worst.effect < 0 ? worst.reason : null, team.Chemistry)));
                        }
                    }
                    else if (p.ComplaintDate is { } since && today.DayNumber - since.DayNumber >= ResolveWeeks * 7)
                    {
                        if (SettlesAfterEscalation(p, since))
                        {
                            Boost(p, SettleBoost(p, team, wp, st, finance, today, salaryScale, college), season, "Has accepted his situation", today);
                            p.UnhappyWeeks = 0; p.Morale = Math.Max(p.Morale, 40); p.ComplaintStage = 0; p.ComplaintDate = null;
                            if (human) events.Add(new(p, team, PeopleEventKind.Settled,
                                $"{p.Name} has made his peace with it and will keep working. It still matters: fix the cause (minutes, role) and he'll be happier still."));
                        }
                        else
                        {
                            Sour(p, team, season);
                            if (human) events.Add(new(p, team, PeopleEventKind.Soured,
                                $"Nothing changed, so {p.Name} has given up on it. He'll play out the season unhappy ({SourDrag:0} to his mood until the summer, "
                                + $"so he plays below himself), and the room feels it: chemistry {(-SourChemistry):0}, now {team.Chemistry:0}. He won't raise it again this season."));
                        }
                    }
                }
                else if (wantsOut)
                {
                    p.TradeRequested = true; p.ComplaintStage = 2; p.ComplaintDate = today;
                    if (human) events.Add(new(p, team, PeopleEventKind.TradeRequest,
                        $"{p.Name} has asked to leave. Talk to him on the Squad page (promise to move him, refuse, or convince him to stay), "
                        + $"or sell him on the Transactions page. If nothing changes he'll decide within about {RequestWeeks} weeks whether to knuckle down."));
                }
                else if (!p.TradeRequested && p.UnhappyWeeks >= DecideWeeks)
                {
                    Boost(p, SettleBoost(p, team, wp, st, finance, today, salaryScale, college), season, "Has accepted his situation", today);
                    p.UnhappyWeeks = 0; p.Morale = Math.Max(p.Morale, 40); p.ComplaintStage = 0; p.ComplaintDate = null;
                    if (human) events.Add(new(p, team, PeopleEventKind.Settled,
                        $"{p.Name} has accepted his situation for now and will keep working. It still matters: fix the cause (minutes, role, contract) and he'll be happier still."));
                }
                else if (p.TradeRequested && p.UnhappyWeeks >= DecideWeeks + RequestWeeks && !(promises?.Any(x => x.PlayerId == p.Id && x.Kind == "trade") ?? false))
                {
                    p.TradeRequested = false; p.UnhappyWeeks = 0; p.Morale = Math.Max(p.Morale, 40); p.ComplaintStage = 0; p.ComplaintDate = null;
                    Boost(p, SettleBoost(p, team, wp, st, finance, today, salaryScale, college), season, "Withdrew his request to leave", today);
                    if (human) events.Add(new(p, team, PeopleEventKind.Settled,
                        $"{p.Name} has withdrawn his request to leave{SeesItOut}. He hasn't forgotten; expect the question again in the summer."));
                }
                // K37 A (run 442): he raises it with you once a spell (it was every fortnight); the next step is the escalation.
                else if (human && p.Morale < 38 && !p.TradeRequested && p.ComplaintStage == 0 && !settled
                         && (p.LastTalk == null || today.DayNumber - p.LastTalk.Value.DayNumber >= 21) && today.DayNumber % 14 < 7 /* not every week */)
                {
                    p.ComplaintStage = 1; p.ComplaintDate = today;
                    var worst = Factors(p, team, wp, st, finance, today, salaryScale, college).OrderBy(x => x.effect).FirstOrDefault();
                    events.Add(new(p, team, PeopleEventKind.WantsTalk, $"{p.Name} is unhappy and wants to talk. {(worst.reason != null ? worst.reason + "." : "")}"));
                }
            }
            // K9 (run 165): in college the mood stays in the room, so a restless dressing room is news (about once in four weeks).
            if (human && college && today.DayNumber % 28 < 7
                && DressingRoomNote(team, wp, pl => stats.TryGetValue(pl.Id, out var x) && x.TeamId == team.Id ? x : null, finance, today, salaryScale) is { } note)
                events.Add(new(note.first, team, PeopleEventKind.DressingRoom, note.text));
        }
        if (promises != null) events.AddRange(CheckPromises(teamList.SelectMany(t => t.Roster), teamById, today, stats, promises));
        return events;
    }

    /// <summary>
    /// K9 (run 165): the dressing room's word when two or more of the rotation (the nine best) are unhappy: who, why, and
    /// what it costs (chemistry, and unhappy players play below themselves). Null when the room is calm.
    /// </summary>
    public static (Player first, string text)? DressingRoomNote(Team team, double winPct, Func<Player, PlayerSeasonStats?> statsOf, Finance finance, DateOnly today, double salaryScale = 1)
    {
        var rotation = team.Roster.OrderByDescending(x => x.CurrentAbility).ThenBy(x => x.Id).Take(9).ToHashSet();
        var sulk = Sulking(team).Where(p => rotation.Contains(p) && !LongHurt(p, today)).ToList();   // H775 (run L7): "change the rotation" can't help him
        if (sulk.Count < 2) return null;
        string Why(Player p)
        {
            var worst = Factors(p, team, winPct, statsOf(p), finance, today, salaryScale, college: true).OrderBy(x => x.effect).FirstOrDefault();
            if (worst.reason == null || worst.effect >= 0) return "";
            string r = worst.reason.Split(" (")[0]; // "A senior who wants his turn (6 a game; ...)" -> "a senior who wants his turn"
            return $" ({char.ToLowerInvariant(r[0])}{r[1..]})";
        }
        var named = sulk.Take(3).Select(p => p.Name + Why(p)).ToList();
        string who = named.Count == 2 ? $"{named[0]} and {named[1]}" : $"{named[0]}, {named[1]} and {named[2]}";
        string record = winPct >= 0.6 ? "Winning hasn't fixed it. " : "";
        // H1089 (bug run B15): the count is Home's, Squad's and the assistant's (a mood under 50), not the sulkers among the nine best: "4 unhappy players" stood beside "12 more are unhappy".
        int unhappy = team.Roster.Count(x => MoraleShown(x.Morale) < 50);
        return (sulk[0], $"The dressing room is restless: {who} {(unhappy <= named.Count ? "are unhappy" : $"are among {unhappy} unhappy players")}. {record}"
            + $"It costs the team: chemistry is {team.Chemistry:0} and the unhappiest pull it down, and an unhappy player plays below himself on the floor. "
            + "Talk to them on the Squad page, or change the rotation.");
    }

    private static IEnumerable<PeopleEvent> CheckPromises(IEnumerable<Player> players, Func<int, Team?> teamById, DateOnly today, IReadOnlyDictionary<int, PlayerSeasonStats> stats, List<Promise> promises)
    {
        var byId = players.ToDictionary(p => p.Id);
        foreach (var pr in promises.ToList())
        {
            var p = byId.GetValueOrDefault(pr.PlayerId);
            var team = p?.TeamId is { } tid ? teamById(tid) : null;
            if (p == null || team == null) { promises.Remove(pr); continue; }
            if (team.Id != pr.TeamId)
            {
                promises.Remove(pr); // he's moved on: a trade promise is kept, a minutes promise lapses
                continue;
            }
            if (pr.Kind == Promise.Move)
            {
                if (pr.Until is { } last && today <= last.AddDays(1)) continue;   // the morning after: a bid ignored to the last day is judged first
                promises.Remove(pr);   // no bigger club came: nobody's fault
                yield return new(p, team, PeopleEventKind.Settled, $"No bigger club came for {p.Name} before the window shut. He knows you'd have let him go, and he's getting on with it.");
                continue;
            }
            if (pr.Kind == "trade")
            {
                if (today.DayNumber - pr.Made.DayNumber < 30) continue;
                promises.Remove(pr);
                p.Morale = Math.Max(0, p.Morale - 25); p.DistrustUntil = today.AddDays(90);
                yield return new(p, team, PeopleEventKind.PromiseBroken, $"You promised to sell {p.Name} and didn't. He's furious, and won't believe your promises for a while.");
                continue;
            }
            stats.TryGetValue(p.Id, out var st);
            int games = (st?.Games ?? 0) - pr.GamesAtStart;
            if (games < pr.Games) continue;
            promises.Remove(pr);
            double mpg = ((st?.Minutes ?? 0) - pr.MinutesAtStart) / Math.Max(1, games);
            if (mpg >= pr.TargetMpg - 3)
            {
                p.Morale = Math.Min(100, p.Morale + 8);
                Boost(p, 10, today.AddDays(56), "Trusts you after a kept promise", today);
                yield return new(p, team, PeopleEventKind.PromiseKept, $"You kept your word to {p.Name}: {mpg:0} minutes a game over his last {games}. He appreciates it.");
            }
            else
            {
                p.Morale = Math.Max(0, p.Morale - 20); p.DistrustUntil = today.AddDays(90);
                yield return new(p, team, PeopleEventKind.PromiseBroken, $"You promised {p.Name} about {pr.TargetMpg:0} minutes; he got {mpg:0}. He feels lied to.");
            }
        }
    }

    /// <summary>Summer: moods settle back toward neutral and trade requests are wiped (new season, new start).</summary>
    public static void Summer(League league)
    {
        foreach (var p in league.AllActivePlayers.Concat(league.FreeAgents))
        {
            p.Morale += (Neutral - p.Morale) * 0.5;
            p.UnhappyWeeks = 0; p.ComplaintStage = 0; p.ComplaintDate = null;
            p.TradeRequested = false;
            p.MoodBoost = 0; p.BoostUntil = null; p.BoostReason = null;
        }
    }

    /// <summary>H683 (run 520): the weeks a squad that played together last season counts on a new career's first day (a
    /// settled group, at the line of <see cref="ChemistryFactors"/>).</summary>
    public const int DayOneWeeks = 30;

    /// <summary>
    /// H683 (run 520): a new career's first day. Every player used to start at morale 60 and every club with "Lots of new
    /// faces" (no weeks together), so a squad that played together last season read as strangers. Here the men already on
    /// the club count a season together (<see cref="DayOneWeeks"/>); this season's rookies (a college club's freshmen) are
    /// the new faces. Chemistry starts at what that room warrants, and each player's morale at his own situation (role,
    /// wage, coach, the room), not a flat 60. A club already seeded (any weeks counted) is left alone.
    /// </summary>
    public static void SeedDayOne(Team team, Finance finance, DateOnly today, int season, double salaryScale = 1, bool college = false)
    {
        if (team.WeeksTogether.Count > 0 || team.Roster.Count == 0) return;
        foreach (var p in team.Roster)
            team.WeeksTogether[p.Id] = IsNewFace(p, today, season, college) ? 1 : DayOneWeeks; // 1, not 0: the first weekly update isn't his arrival (Joined) again (review)
        team.Chemistry = Math.Clamp(Neutral + ChemistryFactors(team, college).Sum(x => x.effect), 10, 98);
        foreach (var p in team.Roster)
            p.Morale = Target(Factors(p, team, 0, null, finance, today, salaryScale, college));
    }

    /// <summary>H683: new to the club on day one: a rookie of this season, or a college freshman.</summary>
    public static bool IsNewFace(Player p, DateOnly today, int season, bool college) =>
        college ? College.CollegeWorld.ClassYearOf(p, College.CollegeWorld.SchoolYear(today))?.Year == 1
                : p.RookieSeason is { } r && r >= season;

    /// <summary>A player joining a new team gets a fresh start.</summary>
    public static void Joined(Player p) { p.Morale = Math.Max(p.Morale, 58); p.TradeRequested = false; p.UnhappyWeeks = 0; p.ComplaintStage = 0; p.ComplaintDate = null; p.MoodBoost = 0; p.BoostUntil = null; p.BoostReason = null; p.ForSaleMood = 0; }
}
