using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Presentation;

/// <summary>
/// M5 of the 2D match engine (run 152): the commentary's bigger calls across a game, read from what the engine already
/// recorded: scoring runs, lead changes late, players' milestones (20, 30 and 40 points, a double-double or a
/// triple-double) and foul trouble. Pure and read-only: it never touches the engine or its random stream. The live view
/// feeds it each possession's plays and box score and says the calls as the next possession starts.
/// </summary>
public sealed class GameCalls
{
    /// <summary>The most calls said at once (the bar shows one line at a time, 2 s each).</summary>
    public const int MaxPerPossession = 2;
    /// <summary>A run is called at 8 unanswered points, then every 4 more.</summary>
    public const int FirstRun = 8, RunStep = 4;

    private readonly HashSet<(Player, string)> _said = new();
    private int _runSide, _runPoints, _runCalled;
    private int _leader, _leadChanges;

    /// <summary>The unanswered points of the side on a run (+ home, − away), for tests.</summary>
    public int Run => _runSide * _runPoints;

    /// <summary>Run 454 (milestones on the night): the big career steps in reach tonight (<see cref="Season.CareerWatch"/>);
    /// when a player passes one in the game, it is the possession's first call.</summary>
    public IReadOnlyList<Season.CareerMark> Watch { get; set; } = Array.Empty<Season.CareerMark>();
    public int LeadChanges => _leadChanges;

    /// <summary>The calls for one possession just played, most important first, at most <see cref="MaxPerPossession"/>.</summary>
    /// <param name="events">The possession's plays.</param>
    /// <param name="home">The home box score after the possession.</param>
    /// <param name="away">The away box score after it.</param>
    /// <param name="startHome">The home score before the possession.</param>
    /// <param name="startAway">The away score before it.</param>
    /// <param name="periods">Regulation periods (2 in college, 4 in the pros).</param>
    /// <param name="foulOut">Fouls to foul out (5 in college and FIBA, 6 in the NBA).</param>
    public List<string> For(IReadOnlyList<PlayEvent> events, TeamBox home, TeamBox away, int startHome, int startAway,
        string homeName, string awayName, int periods, int foulOut)
    {
        var big = new List<string>();     // foul-outs, runs and lead changes
        var small = new List<string>();   // milestones and foul trouble
        int hs = startHome, aw = startAway;
        int period = 0;
        foreach (var e in events)
        {
            period = Math.Max(period, e.Period);
            int dh = e.HomeScore - hs, da = e.AwayScore - aw;
            if (dh <= 0 && da <= 0) continue;
            hs = e.HomeScore; aw = e.AwayScore;
            int side = dh > 0 ? 1 : -1, pts = dh > 0 ? dh : da;
            if (side == _runSide) _runPoints += pts;
            else { _runSide = side; _runPoints = pts; _runCalled = 0; }
            int lead = Math.Sign(hs - aw);
            if (lead != 0 && _leader != 0 && lead != _leader)
            {
                _leadChanges++;
                if (period >= periods)
                    big.Add($"Lead change, the {Ordinal(_leadChanges)} of the game: {(lead > 0 ? homeName : awayName)} in front, {Math.Max(hs, aw)}-{Math.Min(hs, aw)}");
            }
            if (lead != 0) _leader = lead;
        }
        int step = _runPoints < FirstRun ? 0 : FirstRun + (_runPoints - FirstRun) / RunStep * RunStep;
        if (step > _runCalled)
        {
            _runCalled = step;
            big.Insert(0, $"That's {Article(_runPoints)} {_runPoints}-0 run for {(_runSide > 0 ? homeName : awayName)}");
        }

        // Milestones and fouls, for the players in this possession's plays (the others haven't changed).
        var involved = new HashSet<Player>();
        foreach (var e in events) { if (e.Actor != null) involved.Add(e.Actor); if (e.Other != null) involved.Add(e.Other); }
        var shared = SharedSurnames(home.Lines.Concat(away.Lines).Select(l => l.Player));
        foreach (var line in home.Lines.Concat(away.Lines))
        {
            if (!involved.Contains(line.Player)) continue;
            string who = CallName(line.Player, shared);
            foreach (var m in Watch)
            {
                if (m.PlayerId != line.Player.Id || m.Stat == "games") continue;
                int tonight = m.Stat switch { "points" => line.Points, "rebounds" => line.Rebounds, _ => line.Assists };
                if (tonight >= m.Need && Say(line.Player, $"career-{m.Stat}")) big.Insert(0, Season.CareerWatch.Call(m, home.Lines.Contains(line)));
            }
            if (line.FouledOut && Say(line.Player, "out")) big.Insert(0, $"{who} has fouled out with {line.Points} points");
            else if (line.Fouls == foulOut - 1 && foulOut > 1 && Say(line.Player, "trouble"))
                small.Add($"{who} picks up his {Ordinal(line.Fouls)} foul: one more and he's done");
            foreach (int m in new[] { 40, 30, 20 })
                if (line.Points >= m && Say(line.Player, $"pts{m}")) { small.Insert(0, $"{who} has {line.Points} points"); for (int k = m - 10; k >= 20; k -= 10) Say(line.Player, $"pts{k}"); break; }
            int tens = (line.Points >= 10 ? 1 : 0) + (line.Rebounds >= 10 ? 1 : 0) + (line.Assists >= 10 ? 1 : 0) + (line.Blocks >= 10 ? 1 : 0) + (line.Steals >= 10 ? 1 : 0);
            if (tens >= 3 && Say(line.Player, "triple")) { Say(line.Player, "double"); small.Insert(0, $"Triple-double for {who}: {Statline(line)}"); }
            else if (tens == 2 && Say(line.Player, "double")) small.Add($"A double-double for {who}: {Statline(line)}");
        }
        return big.Concat(small).Take(MaxPerPossession).ToList();
    }

    private bool Say(Player p, string what) => _said.Add((p, what));

    /// <summary>K25's leftover (run 183): the names for this game's players (either side's box score); K76 (run 467):
    /// the full name when two share a surname and an initial.</summary>
    public static CallNames SharedSurnames(IEnumerable<Player> players) => CallNames.For(players);

    /// <summary>K25's leftover (run 183): a milestone or foul call says "J. Smith" when two players in the game are Smiths,
    /// as the possession's lines already do (run 174), and "Jalen Williams" beside "Jaylin Williams" (K76).</summary>
    public static string CallName(Player p, CallNames names) => names.Of(p);

    /// <summary>K25 (run 174): a name as a broadcaster says it: "Miami (FL)" is "Miami", unless the other side would then
    /// sound the same ("Miami (OH)" against "Miami (FL)").</summary>
    public static string BroadcastName(string name, string other)
    {
        static string Strip(string n) { int k = n.IndexOf(" ("); return k > 0 && n.EndsWith(')') ? n[..k] : n; }
        string s = Strip(name);
        return s != name && s == Strip(other) ? name : s;
    }

    /// <summary>K25 (run 174): what the game meant, for the result call.</summary>
    /// <param name="Stage">March: the round just won ("Round of 64" … "Championship"); null otherwise.</param>
    /// <param name="NextStage">March: the round the winner goes on to ("Sweet 16"); null after the final.</param>
    /// <param name="WinnerSeed">March seeds (0 when not seeded).</param>
    /// <param name="WinnerRank">Top 25 ranks at tip-off (null: unranked).</param>
    /// <param name="Rivalry">The rivalry's name, if the two are rivals.</param>
    public sealed record Occasion(string? Stage = null, string? NextStage = null, int WinnerSeed = 0, int LoserSeed = 0,
        int? WinnerRank = null, int? LoserRank = null, string? Rivalry = null, string? Cup = null, string? Crown = null, string? Table = null, string? Meeting = null);

    /// <summary>K25 (run 174): the call at the final horn, then up to two lines of context (a comeback, overtime, a March
    /// result or an upset, a rivalry). Read from the plays only; the engine and its random stream are never touched.</summary>
    /// <param name="plays">The whole game's plays, for the biggest deficit the winner came back from.</param>
    public static List<string> Final(IReadOnlyList<PlayEvent> plays, string homeName, string awayName, int homeScore, int awayScore,
        int periods, Occasion? occasion = null)
    {
        var lines = new List<string>();
        if (homeScore == awayScore) return lines;
        bool homeWon = homeScore > awayScore;
        string w = homeWon ? homeName : awayName, l = homeWon ? awayName : homeName;
        int ws = Math.Max(homeScore, awayScore), ls = Math.Min(homeScore, awayScore), margin = ws - ls;
        int down = 0, downLate = 0, led = 0;   // the most the winner trailed by (in all, and after halftime), and led by after halftime
        int half = Math.Max(1, periods / 2);
        foreach (var e in plays)
        {
            int behind = homeWon ? e.AwayScore - e.HomeScore : e.HomeScore - e.AwayScore;
            down = Math.Max(down, behind);
            if (e.Period > half) { downLate = Math.Max(downLate, behind); led = Math.Max(led, -behind); }
        }
        // K43 (run 220): a comeback is a 10-point hole after halftime (or 15 at any time); an early 12-point deficit
        // erased by the second quarter isn't one. A winner whose 15-point second-half lead shrank to 6 or less held off a rally.
        bool comeback = downLate >= 10 || down >= 15;
        bool heldOff = !comeback && led >= 15 && margin <= 6;
        // Review (run 174): a winner who wasn't ahead before the last score (a walk-off) didn't "hold on".
        int lastScore = -1;
        for (int k = plays.Count - 1; k >= 0 && lastScore < 0; k--)
            if (k == 0 ? plays[k].HomeScore + plays[k].AwayScore > 0 : plays[k].HomeScore != plays[k - 1].HomeScore || plays[k].AwayScore != plays[k - 1].AwayScore) lastScore = k;
        bool walkOff = lastScore > 0 && (homeWon ? plays[lastScore - 1].HomeScore <= plays[lastScore - 1].AwayScore : plays[lastScore - 1].AwayScore <= plays[lastScore - 1].HomeScore)
            && plays[lastScore].Period >= periods && plays[lastScore].Clock <= 30;
        int ots = plays.Count == 0 ? 0 : Math.Max(0, plays.Max(e => e.Period) - periods);
        var o = occasion ?? new Occasion();
        bool champion = o.Stage == "Championship";
        // N5a (run 337): a national final's winner "win gold".
        string verb = o.Crown != null ? o.Crown
            : champion ? "are national champions"
            : comeback ? "complete the comeback"
            : walkOff ? "steal it at the death"
            : heldOff ? "hold off the rally"
            : margin <= 3 ? "hold on"
            : margin >= 20 ? "roll"
            : margin >= 10 ? "win"   // K62 (run 539): "WIN IT!" is for a game that was in doubt (79-65)
            : o.Cup != null ? "win"   // H415 (run 374): a group night isn't the trophy ("GREECE WIN IT!" on a World Cup opener)
            : "win it";
        lines.Add($"{w.ToUpperInvariant()} {verb.ToUpperInvariant()}! Final: {w} {ws}, {l} {ls}{(ots == 1 ? " in overtime" : ots > 1 ? $" in {ots} overtimes" : "")}");

        var context = new List<string>();
        if (comeback && !champion) context.Add($"{w} were down {down} and came all the way back");
        else if (comeback) context.Add($"From {down} down: {w} came all the way back to win it all");
        else if (heldOff) context.Add($"{w} led by {led} and held off a late {l} rally");
        if (o.Stage != null && !champion && o.NextStage != null) context.Add($"{w} advance to the {o.NextStage}");
        if (o.WinnerSeed > 0 && o.LoserSeed > 0 && o.WinnerSeed - o.LoserSeed >= 4)
            context.Add($"An upset: the {o.WinnerSeed}-seed knocks out the {o.LoserSeed}-seed. Their season is over");
        else if (o.Stage != null && !champion && o.LoserSeed > 0) context.Add($"{l}'s season is over");
        else if (o.Stage == null && o.LoserRank is int lr && (o.WinnerRank == null || o.WinnerRank - lr >= 10))
            context.Add(o.WinnerRank == null ? $"An upset: unranked {w} take down No. {lr} {l}" : $"No. {o.WinnerRank} {w} take down No. {lr} {l}");
        if (o.Rivalry != null) context.Add($"{o.Rivalry}: this one goes to {w}");
        // L10 (run 494): a lower league's night says what it did to the table.
        // Review (run 494): it goes second at most, so a comeback and a rivalry line can't push it out.
        if (o.Table != null) context.Insert(Math.Min(1, context.Count), o.Table);
        // K48 (run 250): a cup group night says what the result meant for the group.
        if (o.Cup != null) context.Insert(Math.Min(1, context.Count), o.Cup);
        // N2 (run 585): what it did to two nations' record, after everything else.
        if (o.Meeting != null) { context = context.Take(2).ToList(); context.Add(o.Meeting); }
        lines.AddRange(context.Take(o.Meeting != null ? 3 : 2));
        return lines;
    }

    private static string Statline(PlayerLine l)
    {
        var parts = new List<string> { $"{l.Points} points" };
        if (l.Rebounds >= 10) parts.Add($"{l.Rebounds} rebounds");
        if (l.Assists >= 10) parts.Add($"{l.Assists} assists");
        if (l.Blocks >= 10) parts.Add($"{l.Blocks} blocks");
        if (l.Steals >= 10) parts.Add($"{l.Steals} steals");
        return string.Join(", ", parts);
    }

    /// <summary>"an" before a number said with a vowel sound (8, 11, 18, 80–89), else "a".</summary>
    public static string Article(int n) => n is 8 or 11 or 18 or (>= 80 and <= 89) ? "an" : "a";

    /// <summary>H553: "1 pt", "12 pts".</summary>
    public static string Pts(int n) => n == 1 ? "1 pt" : $"{n} pts";

    public static string Ordinal(int n) => n + (n % 100 is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });
}
