using Hardwood.Core.Model;

namespace Hardwood.Core.College;

/// <summary>
/// Run 535 (broadcast package item 6, Danny's canvas board "National Signing Day", `danny-broadcast-graphics-dec22`): the
/// April signing day as HSN calls it, one commitment at a time, the best prospect last, with the class rankings moving as each
/// one signs. On the board: the best of the seniors who sign that day (those who decided that day, and those who committed
/// after the November period and make it binding now), and every one of them who signs with the coached program or turned
/// down its offer. Everything is read from <see cref="Recruit"/>; nothing random is drawn.
/// </summary>
public sealed record SigningDayShow(int ClassOf, DateOnly Day, IReadOnlyList<SigningDayShow.Card> Cards, int SignedEarly, int FiveStarsEarly,
                                    int SigningToday, int Unsigned, int? Mine, IReadOnlyDictionary<int, SigningDayShow.Haul> Rest)
{
    /// <summary>The best signers of the day the board always shows, the best of those who choose that very day, and how many of those who turned the coached program down it adds.</summary>
    public const int National = 12, LostShown = 4, DecidedShown = 3;
    /// <summary>Programs in the rankings beside the card.</summary>
    public const int Ranked = 8;
    /// <summary>Days after signing day that an unseen board still opens before its first card; later it opens on them all.</summary>
    public const int FreshDays = 7;

    /// <summary>One announcement. <see cref="Decided"/>: he chose that day (else he committed on <see cref="CommittedOn"/> and signs now).
    /// <see cref="Others"/>: the schools next in line when he chose. <see cref="Lost"/>: the coached program had offered him.</summary>
    public sealed record Card(Player Player, Recruit Recruit, Team To, Team? FlippedFrom, IReadOnlyList<Team> Others, bool Decided, DateOnly CommittedOn, bool Mine, bool Lost);

    /// <summary>A program's class: who signed and what they are worth (<see cref="CollegeWorld.ClassPoints"/>).</summary>
    public readonly record struct Haul(int Points, int Signed)
    {
        public Haul With(Recruit r) => new(Points + CollegeWorld.ClassPoints(r), Signed + 1);
    }

    /// <summary>A line of the rankings: the move is against the rankings before the last announcement (0: none; null: new to them).</summary>
    public sealed record Line(int Rank, int Team, Haul Haul, int? Move, bool Mine, bool Fresh);

    /// <summary>The show for the class that has just signed, until it enrols in the summer (null: before signing day, or no such model).</summary>
    public static SigningDayShow? Build(CollegeWorld c, int? mine)
    {
        if (!Ready(c)) return null;
        int cls = c.SeniorClass;
        var day = CollegeWorld.SigningDay(cls);
        var early = CollegeWorld.EarlySigningEnd(cls);
        var all = c.ClassOf(cls).Select(p => (P: p, R: c.Recruits[p.Id])).OrderBy(x => x.R.Rank).ThenBy(x => x.P.Id).ToList();
        var signed = all.Where(x => x.R.CommittedTo is { } to && c.Program(to) != null).ToList();
        // No date (a very old save) counts as before the early period, as CollegeWorld.Signed has it.
        var today = signed.Where(x => x.R.CommittedOn > early).ToList();
        if (today.Count == 0) return null;
        bool Ours((Player P, Recruit R) x) => mine is { } me && x.R.CommittedTo == me;
        bool Lost((Player P, Recruit R) x) => mine is { } me && x.R.CommittedTo != me && x.R.CourtedBy == me && x.R.Offered;
        var on = today.Take(National).Concat(today.Where(x => x.R.CommittedOn >= day).Take(DecidedShown)).Concat(today.Where(Ours)).Concat(today.Where(Lost).Take(LostShown)).Select(x => x.P.Id).ToHashSet();
        var cards = today.Where(x => on.Contains(x.P.Id)).Reverse().Select(x => new Card(x.P, x.R, c.Program(x.R.CommittedTo!.Value)!,
            x.R.FlippedFrom is { } f ? c.Program(f) : null, (x.R.RunnersUp ?? new()).Select(c.Program).OfType<Team>().ToList(),
            x.R.CommittedOn >= day, x.R.CommittedOn!.Value, Ours(x), Lost(x))).ToList();
        var rest = new Dictionary<int, Haul>();
        foreach (var x in signed.Where(x => !on.Contains(x.P.Id)))
            rest[x.R.CommittedTo!.Value] = rest.GetValueOrDefault(x.R.CommittedTo!.Value).With(x.R);
        return new SigningDayShow(cls, day, cards, signed.Count - today.Count, signed.Count(x => x.R.Stars == 5 && !(x.R.CommittedOn > early)),
            today.Count, all.Count - signed.Count, mine, rest);
    }

    /// <summary>Signing day has come for the seniors and they are still in high school.</summary>
    public static bool Ready(CollegeWorld? c) => c is { Recruiting: true, Prospects.Count: > 0 } && c.RecruitingDay >= CollegeWorld.SigningDay(c.SeniorClass);

    /// <summary>The coached program's message of that day, whose link opens the board.</summary>
    public static bool IsStory(Season.GameSession s, Season.InboxMessage m) =>
        m.Title.StartsWith("National Signing Day", StringComparison.Ordinal) && Ready(s.World.College) && m.Date == CollegeWorld.SigningDay(s.World.College!.SeniorClass);

    /// <summary>Every program's place with the first <paramref name="shown"/> cards announced; the cards still to come aren't counted
    /// yet, everyone else in the class is. With all of them out it is <see cref="CollegeWorld.ClassRanking"/>.</summary>
    public List<(int Team, Haul Haul)> Standings(int shown)
    {
        var by = new Dictionary<int, Haul>(Rest);
        foreach (var x in Cards.Take(shown)) by[x.To.Id] = by.GetValueOrDefault(x.To.Id).With(x.Recruit);
        return by.OrderByDescending(x => x.Value.Points).ThenBy(x => x.Key).Select(x => (x.Key, x.Value)).ToList();
    }

    /// <summary>The top <see cref="Ranked"/> after <paramref name="shown"/> announcements (the coached program takes the last line when it
    /// is lower), with each program's move since <paramref name="from"/> were out.</summary>
    public IReadOnlyList<Line> Rankings(int shown, int from)
    {
        var now = Standings(shown);
        var was = Standings(Math.Min(from, shown)).Select((x, i) => (x.Team, i)).ToDictionary(x => x.Team, x => x.i);
        var fresh = Cards.Skip(from).Take(shown - from).Select(x => x.To.Id).ToHashSet();
        var lines = now.Select((x, i) => new Line(i + 1, x.Team, x.Haul, was.TryGetValue(x.Team, out var b) ? b - i : null, x.Team == Mine, fresh.Contains(x.Team))).ToList();
        var top = lines.Take(Ranked).ToList();
        if (Mine != null && !top.Any(x => x.Mine) && lines.FirstOrDefault(x => x.Mine) is { } me) top[^1] = me;
        return top;
    }
}

public sealed partial class CollegeWorld
{
    /// <summary>What a recruit is worth in the class rankings: five-stars count most.</summary>
    public static int ClassPoints(Recruit r) => r.Stars switch { 5 => 100, 4 => 40, 3 => 15, _ => 5 };

    /// <summary>Run 535: the schools at the top of a prospect's list as he chooses (no draw of its own).</summary>
    public sealed class Finalists
    {
        public const int Kept = 8;
        private readonly List<(int Id, double Appeal)> _top = new(Kept + 1);
        public void Add(int id, double appeal)
        {
            if (_top.Count == Kept && appeal <= _top[^1].Appeal) return;
            int at = _top.FindIndex(x => appeal > x.Appeal);
            _top.Insert(at < 0 ? _top.Count : at, (id, appeal));
            if (_top.Count > Kept) _top.RemoveAt(Kept);
        }
        /// <summary>The best <paramref name="n"/> other than the school he took that <paramref name="fits"/> lets through.</summary>
        public List<int> Except(int? chosen, Func<int, bool> fits, int n = 3) => _top.Where(x => x.Id != chosen && fits(x.Id)).Take(n).Select(x => x.Id).ToList();
    }

    /// <summary>Prospects ranked this high keep the schools they turned down (and any the coached program offered), so the save stays small.</summary>
    public const int RunnersUpKept = 200;

    /// <summary>A school this far below his choice in prestige isn't listed: late in the spring few have places left, and a small school
    /// that happened to be open would read as a rival of the one he took. The coached program always is.</summary>
    public const double RunnerUpGap = 30;

    private void KeepRunnersUp(Recruit r, Finalists final)
    {
        double line = Prestige.GetValueOrDefault(r.CommittedTo ?? 0) - RunnerUpGap;
        r.RunnersUp = r.Rank <= RunnersUpKept || r.Offered ? final.Except(r.CommittedTo, id => id == ManagedProgramId || Prestige.GetValueOrDefault(id) >= line) : null;
    }
}
