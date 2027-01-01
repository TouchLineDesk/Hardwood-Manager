using Hardwood.Core.Model;

namespace Hardwood.Core.College;

/// <summary>One school on a prospect's list, as he sees it today (run 282).</summary>
/// <param name="Program">The school.</param>
/// <param name="Appeal">Its appeal to him without the luck (<see cref="CollegeWorld.Appeal"/>).</param>
/// <param name="Chance">The share of times he'd pick it if he chose today, 0-1 (see <see cref="CollegeWorld.Outlook"/>).</param>
/// <param name="CanPick">False only for your own row when he can't pick you yet (no offer, or no scholarship left): its
/// place and chance are what you'd have if he could.</param>
public sealed record SchoolOutlook(Team Program, double Appeal, double Chance, bool CanPick);

/// <summary>A prospect's list of schools for his recruiting screen: the best <see cref="CollegeWorld.OutlookRows"/> he's
/// considering, your place among them (even when he can't pick you yet) and the chance he'd pick you today.</summary>
public sealed record RecruitOutlook(List<SchoolOutlook> Schools, SchoolOutlook Mine, int MyPlace, int Considered, double OthersChance);

/// <summary>
/// Run 282 (Danny's Dec 1 note `-recruiting`: "your interest is 8. 8 of what … where does that rank me in his top 5
/// schools"): the numbers behind a prospect's own recruiting screen. Read-only: it never touches the shared random stream.
/// </summary>
public sealed partial class CollegeWorld
{
    /// <summary>The luck in a prospect's pick: <see cref="Choose"/> adds a normal draw of this spread to every school's appeal.</summary>
    public const double ChoiceNoise = 14;
    /// <summary>His "top 5": the schools above the screen's cutoff line.</summary>
    public const int TopSchools = 5;
    /// <summary>Rows on the screen's school list (the top 5, then the next few under the cutoff).</summary>
    public const int OutlookRows = 8;
    /// <summary>Draws behind each chance (a private stream, so the result is the same every time the screen opens).</summary>
    public const int OutlookDraws = 2000;

    /// <summary>
    /// The schools he's considering, best first, with the chance he'd pick each if he chose today: the share of
    /// <see cref="OutlookDraws"/> draws of <see cref="Choose"/>'s own rule (appeal plus a normal draw of
    /// <see cref="ChoiceNoise"/>, the best wins) that each school wins. Your row is always there: when he can't pick you
    /// yet (no offer, or no scholarship) its place and chance are what you'd have with an offer (its lift included; with no
    /// scholarship left, at today's appeal), and the other schools' chances are without you. A private <see cref="Rng"/> seeded from his id and the day, so the shared stream is untouched.
    /// </summary>
    public RecruitOutlook Outlook(Team me, Player p, Recruit r, DateOnly today, ClassBoard? board = null)
    {
        board ??= BoardFor(r.ClassOf);
        var list = Considering(p, r, board);
        int mine = list.FindIndex(x => x.Program == me);
        bool canPick = mine >= 0;
        // Run 282 review: "with an offer" includes the offer's own lift (Offer's Gain of 8 × ContactScale, none after a
        // pulled offer), which counts through CourtingEdge at WeightOf per point. No lift when no scholarship is left.
        double myAppeal = canPick ? list[mine].Appeal : Appeal(me, p, r, board, null, PrestigeRanks()) + (board.Open[me.Id] > 0 ? OfferLift(r, me) : 0);
        var field = list.Select(x => (x.Program, x.Appeal)).ToList();
        if (!canPick) field.Add((me, myAppeal));
        ulong seed = (ulong)(uint)p.Id * 0x9E3779B97F4A7C15UL ^ (ulong)today.DayNumber;
        // The real field (you only if he can pick you), then, when he can't yet, the field with you in it for your own row.
        var wins = Shares(list.Select(x => x.Appeal).ToList(), new Rng(seed));
        double myChance = canPick ? wins[mine] : Shares(field.Select(x => x.Appeal).ToList(), new Rng(seed))[^1];
        int place = 1 + list.Count(x => x.Program != me && x.Appeal > myAppeal);
        var rows = list.Select((x, i) => new SchoolOutlook(x.Program, x.Appeal, wins[i], true)).Take(OutlookRows).ToList();
        var myRow = canPick ? rows.FirstOrDefault(x => x.Program == me) ?? new SchoolOutlook(me, myAppeal, myChance, true)
                            : new SchoolOutlook(me, myAppeal, myChance, false);
        double shown = rows.Sum(x => x.Chance);
        return new RecruitOutlook(rows, myRow, place, list.Count, Math.Max(0, wins.Sum() - shown));
    }

    /// <summary>The appeal an offer would add today: its interest gain (<see cref="Offer"/>: 8 × <see cref="ContactScale"/>,
    /// capped at 100, nothing after a pulled offer) at <see cref="WeightOf"/> a point. 0 once he holds your offer.</summary>
    public static double OfferLift(Recruit r, Team me)
    {
        bool mine = r.CourtedBy == me.Id;
        if (mine && (r.Offered || r.OfferPulled)) return 0;
        double i = InterestIn(r, me);
        return (Math.Min(100, i + 8 * ContactScale(r)) - i) * WeightOf(r);
    }

    /// <summary>The share of draws each appeal wins with <see cref="ChoiceNoise"/> added (empty field: no shares).</summary>
    private static double[] Shares(List<double> appeal, Rng rng)
    {
        var won = new double[appeal.Count];
        if (appeal.Count == 0) return won;
        for (int d = 0; d < OutlookDraws; d++)
        {
            int best = 0; double top = double.MinValue;
            for (int i = 0; i < appeal.Count; i++)
            {
                double a = appeal[i] + rng.NextGaussian(0, ChoiceNoise);
                if (a > top) { top = a; best = i; }
            }
            won[best]++;
        }
        // H1086 (bug run B15): the better liked school can't have the smaller chance, but two close ones can trade places in the draws ("2nd 3%, 3rd 4%"):
        // the shares are handed out in the order of the appeals.
        var byAppeal = Enumerable.Range(0, won.Length).OrderByDescending(i => appeal[i]).ToArray();
        var byShare = won.OrderByDescending(x => x).ToArray();
        for (int k = 0; k < won.Length; k++) won[byAppeal[k]] = byShare[k] / OutlookDraws;
        return won;
    }

    /// <summary>How his priority weighs in <see cref="Appeal"/>, in words: "it counts double", read from the same rule.</summary>
    public static string PriorityWeight(RecruitPriority k) => k switch
    {
        RecruitPriority.Prestige => "a program's prestige above the average counts half again",
        RecruitPriority.Home => "being close to home counts half again",
        RecruitPriority.PlayingTime => "the minutes waiting at his position count double",
        _ => "how a program is winning counts double",
    };

    /// <summary>His place among the schools in national, state and position terms: (state rank, position rank) in his class.</summary>
    public (int State, int Position) ClassPlaces(Player p, Recruit r)
    {
        var cls = ClassOf(r.ClassOf).Select(x => (x, rec: Recruits[x.Id])).ToList();
        int state = 1 + cls.Count(x => x.rec.State == r.State && x.rec.Rank < r.Rank);
        int pos = 1 + cls.Count(x => x.x.PrimaryPosition == p.PrimaryPosition && x.rec.Rank < r.Rank);
        return (state, pos);
    }
}
