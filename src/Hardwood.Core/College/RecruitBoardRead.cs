using Hardwood.Core.Model;

namespace Hardwood.Core.College;

/// <summary>Run 345: a prospect's standing on your board in one cheap read (no draws): your place among the schools he's
/// considering (as <see cref="CollegeWorld.Outlook"/> places you, an offer's lift included when he can't pick you yet), how
/// many are considering him, and his top three schools by appeal (yours among them only when you're in his top three).</summary>
public sealed record BoardStanding(int Place, int Considered, bool CanPick, IReadOnlyList<Team> TopThree);

/// <summary>
/// Run 345 (queue item 4, `danny-recruiting-mockup-dec5`): what the Recruiting page's board and "When he decides" read. All
/// read-only, no random numbers: the board's place uses the outlook's own appeal rule without its 2,000 draws, and the
/// decision date runs <see cref="RecruitingThrough"/>'s weekly commitment chance forward.
/// </summary>
public sealed partial class CollegeWorld
{
    /// <summary>Your interest with each prospect you court, as it stood after Monday's step (the fade and the assistant's
    /// spending), for the board's change arrows. Not saved: after a load the arrows wait for the next week.</summary>
    private readonly Dictionary<int, double> _mondayInterest = new();
    private DateOnly? _mondayInterestWeek;

    /// <summary>Note the interest a new week starts from (run 345 review: at the end of Sunday, so Monday's own calls and
    /// the Monday step's fade count as this week's moves).</summary>
    internal void NoteMondayInterest(Team t, DateOnly monday)
    {
        _mondayInterest.Clear();
        foreach (var (id, r) in Recruits) if (r.CourtedBy == t.Id) _mondayInterest[id] = r.Interest;
        _mondayInterestWeek = MondayOf(monday);
    }

    /// <summary>How far your interest with him has moved since Monday, or null when this week's start wasn't seen
    /// (a career loaded mid-week).</summary>
    public double? InterestSinceMonday(Player p, Recruit r, Team t, DateOnly today)
    {
        if (_mondayInterestWeek != MondayOf(today)) return null;
        return InterestIn(r, t) - _mondayInterest.GetValueOrDefault(p.Id);
    }

    /// <summary>Your place on his list today and his top three (see <see cref="BoardStanding"/>).</summary>
    public BoardStanding Standing(Team me, Player p, Recruit r, ClassBoard? board = null, Dictionary<int, int>? ranks = null)
    {
        board ??= BoardFor(r.ClassOf);
        ranks ??= PrestigeRanks();
        var list = Programs.Where(t => CouldTake(t, r, board, ranks)).Select(t => (t, a: Appeal(t, p, r, board, null, ranks)))
                           .OrderByDescending(x => x.a).ToList();
        int mine = list.FindIndex(x => x.t == me);
        bool canPick = mine >= 0;
        double myAppeal = canPick ? list[mine].a : Appeal(me, p, r, board, null, ranks) + (board.Open[me.Id] > 0 ? OfferLift(r, me) : 0);
        int place = 1 + list.Count(x => x.t != me && x.a > myAppeal);
        return new BoardStanding(place, list.Count, canPick, list.Take(3).Select(x => x.t).ToList());
    }

    /// <summary>The weekly chance he commits on a given Monday (<see cref="RecruitingThrough"/>'s rule).</summary>
    public static double WeeklyCommitChance(Recruit r, DateOnly monday)
    {
        bool spring = monday.Month is >= 3 and <= 4, early = monday.Month == 11 && monday.Day >= 8 && monday.Day <= 21;
        return spring ? 0.22 : (0.01 + 0.008 * r.Stars + (r.Stars >= 4 ? 0.02 : 0)) * (early ? 2.5 : 1);
    }

    /// <summary>
    /// The Monday by which he has more likely than not decided, running the weekly chance forward from today; null when
    /// he's more likely to wait for signing day. (The real step also holds back prospects ranked below the places left,
    /// so a low-ranked one can wait longer.)
    /// </summary>
    public static DateOnly? LikelyDecisionBy(Recruit r, DateOnly today)
    {
        var day = MondayOf(today);
        if (day < today) day = day.AddDays(7);
        var open = CommitmentsOpen(r.ClassOf);
        while (day < open) day = day.AddDays(7);
        double still = 1;
        for (; day < SigningDay(r.ClassOf); day = day.AddDays(7))
        {
            still *= 1 - WeeklyCommitChance(r, day);
            if (still <= 0.5) return day;
        }
        return null;
    }
}
