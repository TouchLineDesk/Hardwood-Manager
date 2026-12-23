namespace Hardwood.Core.College;

/// <summary>
/// Run 522 (broadcast package item 6, Danny's canvas board "March Madness live bracket", `danny-broadcast-graphics-dec22`):
/// one region of the tournament as the results come in. Five columns (the Round of 64's sixteen, then the winners of each
/// round up to the region's champion, who goes to the Final Four), filled one result at a time in the order the games were
/// played. The result just in is marked (an upset flashes red), double-digit seeds that reach the Sweet 16 are Cinderellas,
/// and two counters run beside the title: the region's upsets and how many of a 10-million-entry national bracket pool are still perfect.
/// Everything is read from the season's games; nothing is saved and nothing random is drawn.
/// </summary>
public sealed record LiveBracket(int Region, int Shown, int Total, int TodayFrom, IReadOnlyList<LiveBracket.Column> Columns,
                                 int Upsets, long Perfect, LiveBracket.Result? Last, string Round)
{
    /// <summary>Entries in the imaginary national bracket pool the counter is a share of.</summary>
    public const long Pool = 10_000_000;

    /// <summary>A place on the board: a team (or an empty slot not yet reached).</summary>
    public sealed record Slot(int? Team, int Seed, bool Fresh, bool Upset, bool Cinderella, bool Out, bool Mine)
    {
        public static readonly Slot Empty = new(null, 0, false, false, false, false, false);
    }

    public sealed record Column(string Title, IReadOnlyList<Slot> Slots);

    /// <summary>One played game, in the order it was played: its round (1-4), the winner and loser with their seeds and the score.</summary>
    public sealed record Result(int Round, int Slot, DateOnly Date, int Winner, int WinnerSeed, int Loser, int LoserSeed, int WinnerPts, int LoserPts, int Overtimes)
    {
        /// <summary>The game's own rule (<see cref="BracketBox.Upset"/>): a seed at least four lines worse winning.</summary>
        public bool Upset => WinnerSeed - LoserSeed >= 4;
        public string Score => $"{WinnerPts}-{LoserPts}{(Overtimes == 1 ? " (OT)" : Overtimes > 1 ? $" ({Overtimes}OT)" : "")}";
    }

    public bool HasTeams => Columns.Count > 0 && Columns[0].Slots.Any(s => s.Team != null);
    public bool AllShown => Shown >= Total;
    /// <summary>The region's champion, once the Elite Eight game is in and shown.</summary>
    public int? Champion => Columns.Count == 5 ? Columns[4].Slots[0].Team : null;

    public static readonly string[] Titles = { "ROUND OF 64", "ROUND OF 32", "SWEET 16", "ELITE EIGHT", "FINAL FOUR" };

    /// <summary>The region's played games (rounds 1-4), in the order they were played: by day, then round, then bracket slot.</summary>
    public static List<Result> Results(CollegeSeason s, int region)
    {
        var list = new List<Result>();
        if (!s.Selected || s.Bracket.Count < 64 || region is < 0 or > 3) return list;
        foreach (var g in s.Games.Where(g => g.Event == CollegeWorld.Madness && g.Played && g.Round is >= 1 and <= 4 && g.Slot / (8 >> (g.Round - 1)) == region)
                                 .OrderBy(g => g.Date).ThenBy(g => g.Round).ThenBy(g => g.Slot))
        {
            int w = g.WinnerId!.Value, l = w == g.HomeId ? g.AwayId : g.HomeId;
            int wp = Math.Max(g.HomePts!.Value, g.AwayPts!.Value), lp = Math.Min(g.HomePts!.Value, g.AwayPts!.Value);
            list.Add(new Result(g.Round, g.Slot, g.Date, w, s.Seeds.GetValueOrDefault(w), l, s.Seeds.GetValueOrDefault(l), wp, lp, g.Overtimes));
        }
        return list;
    }

    /// <summary>
    /// Where the board opens: the start of the region's last day of games, so that day's results are there to bring in one by
    /// one; every earlier result is already on the board.
    /// </summary>
    public static int Opening(IReadOnlyList<Result> results)
    {
        if (results.Count == 0) return 0;
        var last = results[^1].Date;
        return results.Count(r => r.Date < last);
    }

    /// <summary>
    /// The share of a pool's entries still perfect after these results: each entry picks the better seed with a likelihood that
    /// grows with the gap between the seeds (about 99% for a 1 over a 16, 81% for a 5 over a 12, 60% for an 8 over a 9, a coin
    /// toss between equal seeds), the way the public fills in brackets. Deterministic: no draw.
    /// </summary>
    public static double PickShare(int winnerSeed, int loserSeed)
    {
        int gap = Math.Abs(winnerSeed - loserSeed);
        double fav = 0.5 + 0.49 * Math.Pow(Math.Min(gap, 15) / 15.0, 0.6);
        return winnerSeed == loserSeed ? 0.5 : winnerSeed < loserSeed ? fav : 1 - fav;
    }

    /// <summary>The board with the first <paramref name="shown"/> results in (clamped to what has been played).</summary>
    public static LiveBracket Build(CollegeSeason s, int region, int shown, int? mine = null)
    {
        var results = Results(s, region);
        shown = Math.Clamp(shown, 0, results.Count);
        var cols = new List<Column>();
        if (!s.Selected || s.Bracket.Count < 64 || region is < 0 or > 3)
            return new LiveBracket(region, 0, 0, 0, cols, 0, Pool, null, "THE BRACKET");
        var done = results.Take(shown).ToList();
        var last = shown > 0 ? done[^1] : null;
        int Seed(int? id) => id is { } x ? s.Seeds.GetValueOrDefault(x) : 0;

        // The Round of 64's sixteen: the bracket, or the First Four's winner on its line once that game is in.
        var playIns = s.Games.Where(g => g.Event == CollegeWorld.Madness && g.Round == 0).ToList();
        var first = new int?[16];
        for (int i = 0; i < 16; i++)
        {
            int slot = region * 16 + i;
            int? id = s.Bracket[slot] > 0 ? s.Bracket[slot] : playIns.FirstOrDefault(g => g.Slot == slot && g.Played)?.WinnerId;
            // A Round of 64 game already played names both sides, whatever the bracket list holds.
            var r1 = s.Games.FirstOrDefault(g => g.Event == CollegeWorld.Madness && g.Round == 1 && g.Slot == slot / 2);
            if (id == null && r1 != null) id = i % 2 == 0 ? r1.HomeId : r1.AwayId;
            first[i] = id;
        }
        var losers = done.Select(r => r.Loser).ToHashSet();
        Slot Make(int? id, int column)
        {
            if (id is not { } t) return Slot.Empty;
            int seed = Seed(t);
            bool fresh = last != null && last.Round == column && last.Winner == t;
            // Out: knocked out by a result shown so far (every place it holds on the board fades).
            bool lost = losers.Contains(t);
            return new Slot(t, seed, fresh, fresh && last!.Upset, seed >= 10 && column >= 2, lost, mine == t);
        }
        cols.Add(new Column(Titles[0], first.Select(id => Make(id, 0)).ToList()));
        for (int round = 1; round <= 4; round++)
        {
            int n = 16 >> round, baseSlot = region * n;
            var slots = new List<Slot>();
            for (int k = 0; k < n; k++)
            {
                var r = done.FirstOrDefault(x => x.Round == round && x.Slot == baseSlot + k);
                slots.Add(r == null ? Slot.Empty : Make(r.Winner, round));
            }
            cols.Add(new Column(Titles[round], slots));
        }
        // The pool is national: every game of the field on the days before the one being brought in (the next result's day,
        // or the last result's once all are in), and this region's results shown on that day (the other regions' games that
        // day come in on their own boards). Run 522 review: keyed to that day, so the count doesn't jump when a day turns.
        double share = 1;
        if (results.Count > 0)
        {
            var day = shown < results.Count ? results[shown].Date : results[^1].Date;
            foreach (var g in s.Games.Where(g => g.Event == CollegeWorld.Madness && g.Played && g.Round >= 1 && g.Date < day))
            {
                int w = g.WinnerId!.Value, l = w == g.HomeId ? g.AwayId : g.HomeId;
                share *= PickShare(Seed(w), Seed(l));
            }
            foreach (var r in done.Where(r => r.Date == day)) share *= PickShare(r.WinnerSeed, r.LoserSeed);
        }
        long perfect = (long)Math.Round(Pool * share);
        string roundNow = last == null ? "THE BRACKET" : last.Round == 4 ? "TO THE FINAL FOUR" : CollegeWorld.RoundName(last.Round).ToUpperInvariant();
        return new LiveBracket(region, shown, results.Count, Opening(results), cols, done.Count(r => r.Upset), perfect, last, roundNow);
    }

    /// <summary>"10,000,000", "412,000", "3,180", "0": rounded to three significant figures past ten thousand.</summary>
    public static string Count(long n)
    {
        if (n < 10_000) return n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        double mag = Math.Pow(10, Math.Floor(Math.Log10(n)) - 2);
        return ((long)(Math.Round(n / mag) * mag)).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
    }
}
