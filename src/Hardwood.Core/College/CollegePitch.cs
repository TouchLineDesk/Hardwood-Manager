using Hardwood.Core.Model;

namespace Hardwood.Core.College;

/// <summary>
/// K15a (run 146, critic review #18 item 7): the recruiting pitch. The coached program chooses what its calls and visits
/// sell a prospect: early playing time, a big-name program, staying close to home or a winning team (the four things a
/// prospect can care most about, <see cref="RecruitPriority"/>). A pitch that matches what he cares about lands better
/// (each call and visit gains <see cref="PitchMatch"/>× the interest, and the message adds <see cref="PitchMatchAppeal"/>
/// appeal once he has heard it); a pitch that misses lands worse (<see cref="PitchMiss"/>×, <see cref="PitchMissAppeal"/>).
/// No pitch is the old, neutral courting. What he cares about is shown on his card (no scouting since Dec 11, 2026).
/// H465 (run 426): a pitch he cares about lands only as well as it is true for the program (<see cref="PitchTruth"/>):
/// a false one backfires like a wrong pitch, half true lands as usual.
/// Only the coached program pitches, so the computer schools (and March Madness) are unchanged.
/// </summary>
public sealed partial class CollegeWorld
{
    public const double PitchMatch = 1.4, PitchMiss = 0.6, PitchMatchAppeal = 3, PitchMissAppeal = -2;

    /// <summary>The four pitches, in the order the Recruiting tab lists them.</summary>
    public static readonly RecruitPriority[] Pitches = { RecruitPriority.PlayingTime, RecruitPriority.Prestige, RecruitPriority.Home, RecruitPriority.Winning };

    /// <summary>Whether a pitch is what he cares about most (null when there's no pitch).</summary>
    public static bool? PitchMatches(Player p, Recruit r) => r.Pitch is { } k ? k == PriorityOf(p) : null;

    /// <summary>
    /// H465 (Coach Dale, hunt 66; Danny's A, Dec 9): a pitch has to be true. How true a pitch is for this program, 0 to 1:
    /// close to home is true in his own state, half true in his region and not true further away; a big-name program is
    /// true from prestige <see cref="PrestigeTrue"/> and not true at <see cref="PrestigeFalse"/> or below; a winning team is
    /// true when the program is winning (rating <see cref="WinningTrue"/> or more above average) and not true when it is
    /// losing as much; early playing time is true with two or fewer at his position next season (and no pile of
    /// blue-chips) and not true with five.
    /// </summary>
    public double PitchTruth(RecruitPriority k, Team t, Player p, Recruit r, ClassBoard board)
    {
        var (prestige, near, minutes, winning) = AppealParts(t, p, r, board);
        return k switch
        {
            RecruitPriority.Home => near >= 14 ? 1 : near > 0 ? 0.5 : 0,
            RecruitPriority.Prestige => Math.Clamp((prestige - PrestigeFalse) / (PrestigeTrue - PrestigeFalse), 0, 1),
            RecruitPriority.Winning => Math.Clamp(0.5 + winning / (2 * WinningTrue), 0, 1),
            _ => Math.Clamp(1 + minutes / 9.0, 0, 1),
        };
    }

    public const double PrestigeTrue = 70, PrestigeFalse = 45, WinningTrue = 4;

    /// <summary>
    /// How much of a call's or a visit's interest lands under the current pitch: a pitch he doesn't care about lands
    /// <see cref="PitchMiss"/>×; one he cares about lands from <see cref="PitchMatch"/>× when it's true down to
    /// <see cref="PitchMiss"/>× when it isn't (a false promise backfires as badly as a wrong pitch; half true is even).
    /// </summary>
    public double PitchFactor(Team t, Player p, Recruit r, ClassBoard? board = null) => PitchMatches(p, r) switch
    {
        true => PitchMiss + (PitchMatch - PitchMiss) * PitchTruth(r.Pitch!.Value, t, p, r, board ?? BoardFor(r.ClassOf)),
        false => PitchMiss,
        _ => 1,
    };

    /// <summary>He has heard the pitch once you've called or visited him (scouting him is no longer needed: what he cares
    /// about is known).</summary>
    public static bool HeardPitch(Recruit r) => r.Pitch != null && (r.Calls > 0 || r.HomeVisit || (r.OfficialVisit && r.VisitGame == null)); // K75 B review: a booked visit hasn't happened yet

    /// <summary>The pitch's own weight in the coached program's appeal (0 for anyone else, or before he has heard it): from
    /// <see cref="PitchMatchAppeal"/> for a true pitch he cares about to <see cref="PitchMissAppeal"/> for a false one or a
    /// pitch he doesn't care about (H465).</summary>
    public double PitchAppeal(Player p, Recruit r, Team t, ClassBoard board) =>
        r.CourtedBy != t.Id || !HeardPitch(r) ? 0
        : PitchMatches(p, r) == true ? PitchMissAppeal + (PitchMatchAppeal - PitchMissAppeal) * PitchTruth(r.Pitch!.Value, t, p, r, board)
        : PitchMissAppeal;

    /// <summary>The class board a contact's pitch is judged against, built once per contact and only when the pitch is one
    /// he cares about (review: <see cref="BoardFor"/> walks every roster).</summary>
    private ClassBoard? PitchBoard(Player p, Recruit r) => PitchMatches(p, r) == true ? BoardFor(r.ClassOf) : null;

    /// <summary>"true", "half true" or "not true", for a truth from <see cref="PitchTruth"/>.</summary>
    public static string TruthWord(double truth) => truth >= 0.75 ? "true" : truth > 0.25 ? "half true" : "not true";

    /// <summary>Why the pitch is (or isn't) true for this program, in a few words: "Iowa is a long way from Georgia".</summary>
    public string TruthReason(RecruitPriority k, Team t, Player p, Recruit r, ClassBoard board)
    {
        var (prestige, near, minutes, winning) = AppealParts(t, p, r, board);
        string home = HomeState(t);
        int crowd = board.AtPosition.GetValueOrDefault((t.Id, p.PrimaryPosition));
        return k switch
        {
            RecruitPriority.Home => near >= 14 ? p.Nationality == "USA" ? $"you're in his home state, {StateName(r.State)}" : $"you're in the state where he goes to school, {StateName(r.State)}"
                : near > 0 ? $"{StateName(home)} is in his region" : $"{StateName(home)} is a long way from {StateName(r.State)}",
            RecruitPriority.Prestige => $"your prestige is {prestige:0}; a big name is {PrestigeTrue:0}+",
            // H585 (run 438): the truth reads the program's rating (its results over recent seasons), not this season's record,
            // so say that: "you're losing" told a 10-9 team something its record denies.
            RecruitPriority.Winning => PitchTruth(k, t, p, r, board) is var w && w >= 0.75 ? "the program has been a winner lately"
                : w <= 0.25 ? "the program hasn't been a winner lately" : "the program's recent results are about average",
            _ => $"{crowd} at his position next season" + (minutes < -3 * Math.Max(0, crowd - 2) ? ", and a pile of blue-chips" : ""),
        };
    }

    /// <summary>The pitch as the Recruiting tab names it.</summary>
    public static string PitchName(RecruitPriority? k) => k switch
    {
        RecruitPriority.PlayingTime => "Early playing time",
        RecruitPriority.Prestige => "A big-name program",
        RecruitPriority.Home => "Close to home",
        RecruitPriority.Winning => "A winning team",
        _ => "No pitch",
    };

    /// <summary>What he cares about, in two words for a card ("playing time").</summary>
    public static string PriorityShort(RecruitPriority k) => k switch
    {
        RecruitPriority.PlayingTime => "playing time",
        RecruitPriority.Prestige => "a big name",
        RecruitPriority.Home => "home",
        _ => "winning",
    };

    /// <summary>Choose what your calls and visits sell him (free; it can be changed at any time).</summary>
    public string SetPitch(Team t, Player p, Recruit r, RecruitPriority? pitch, DateOnly today)
    {
        if (Closed(p, r, today) is { } c) return c;
        Courting(r, t);
        if (r.Pitch == pitch) { r.PitchChosen = true; return pitch == null ? $"You have no pitch for {p.Name}." : $"You're already selling {p.Name} on {PriorityText(pitch.Value)}."; }
        r.Pitch = pitch; r.PitchChosen = true; r.OnBoard = true;
        if (pitch == null) return $"No pitch for {p.Name}: your calls and visits sell nothing in particular.";
        string what = $"Your calls and visits now sell {p.Name} on {PriorityText(pitch.Value)}.";
        if (pitch != PriorityOf(p))
            return what + $" He cares most about {PriorityText(PriorityOf(p))}: each call and visit lands {(1 - PitchMiss) * 100:0}% worse.";
        var board = BoardFor(r.ClassOf);
        double truth = PitchTruth(pitch.Value, t, p, r, board), f = PitchFactor(t, p, r, board);
        string why = TruthReason(pitch.Value, t, p, r, board);
        return what + (truth >= 0.75 ? $" That is what he cares about most, and it's true ({why}): each call and visit lands {(f - 1) * 100:0}% better."
            : truth > 0.25 ? $" That is what he cares about most, but it's only half true ({why}): each call and visit lands {FactorWords(f)}."
            : $" That is what he cares about most, but it isn't true ({why}): it will ring false, each call and visit lands {(1 - f) * 100:0}% worse.");
    }

    /// <summary>"12% better", "8% worse" or "as usual" for a contact's factor.</summary>
    public static string FactorWords(double f) => f >= 1.005 ? $"{(f - 1) * 100:0}% better" : f <= 0.995 ? $"{(1 - f) * 100:0}% worse" : "as usual";

    private static string PitchedText(Player p, Recruit r) => r.Pitch is { } k ? $", selling him on {PriorityText(k)}" : "";

    /// <summary>After a contact, a word on how the pitch landed (H465: a pitch he cares about must also be true).</summary>
    private string PitchHint(Team t, Player p, Recruit r, ClassBoard? board = null)
    {
        if (r.Pitch is not { } k) return "";
        if (PitchMatches(p, r) != true) return $" The pitch fell flat: he cares most about {PriorityText(PriorityOf(p))}.";
        board ??= BoardFor(r.ClassOf);
        double truth = PitchTruth(k, t, p, r, board);
        string why = TruthReason(k, t, p, r, board);
        return truth >= 0.75 ? $" The pitch landed: it's what he cares about, and it's true ({why})."
            : truth > 0.25 ? $" The pitch half landed: it's what he cares about, but {why}."
            : $" The pitch rang false and won you less than usual: he cares about it, but {why}.";
    }

    /// <summary>
    /// A program's appeal to a prospect in named parts, adding up to <see cref="Appeal"/> without the luck: prestige,
    /// home, playing time and winning (the one he cares about most with its extra weight), and for the coached program
    /// its courting (interest against what the rivals put in, and its reach), its pros and its pitch.
    /// </summary>
    public List<(string Factor, double Value)> AppealBreakdown(Team t, Player p, Recruit r, ClassBoard board, Dictionary<int, int>? ranks = null, double? scale = null)
    {
        var (prestige, near, minutes, winning) = AppealParts(t, p, r, board);
        var k = PriorityOf(p);
        var parts = new List<(string, double)>
        {
            ("prestige", prestige + (k == RecruitPriority.Prestige ? (prestige - 50) * 0.5 : 0)),
            ("home", near * (k == RecruitPriority.Home ? 1 + HomeExtra : 1)),
            ("playing time", minutes * (k == RecruitPriority.PlayingTime ? 2 : 1)),
            ("winning", winning * (k == RecruitPriority.Winning ? 2 : 1)),
        };
        if (t.Id == ManagedProgramId)
        {
            parts.Add(("courting", CourtingEdge(r, t.Id, InterestIn(r, t)) + ReachCredit(t, r, ranks, scale)));
            parts.Add(("pros", PitchFor(r)));
            parts.Add(("pitch", PitchAppeal(p, r, t, board)));
            parts.Add(("promise", PromiseAppealOf(r, t)));
            parts.Add(("your word", WordPenalty));
            parts.Add(("coached him", CoachedEdge(p.Id))); // N4 (run 495): a youth twelve you coached
        }
        return parts;
    }

    /// <summary>
    /// Why the coached program trails (or leads) for him, factor by factor against the best rival who can take him:
    /// "Syracuse leads you by 12: prestige +18, winning +4. You lead on home (+8)." Empty once he has committed or when
    /// no rival is recruiting him.
    /// </summary>
    public string WhyTrails(Team me, Player p, Recruit r, ClassBoard? board = null)
    {
        if (r.CommittedTo != null) return "";
        board ??= BoardFor(r.ClassOf);
        var ranks = PrestigeRanks();
        var rival = Considering(p, r, board).Select(x => x.Program).FirstOrDefault(x => x != me);
        if (rival == null) return "";
        var mine = AppealBreakdown(me, p, r, board, ranks);
        var theirs = AppealBreakdown(rival, p, r, board, ranks);
        double gap = theirs.Sum(x => x.Value) - mine.Sum(x => x.Value);
        // Rivals court every prospect in their reach as a matter of course (the baseline); yours is the difference.
        var diffs = mine.Select((m, i) => (m.Factor, Lead: (i < theirs.Count ? theirs[i].Value : 0) - m.Value))
                        .Where(x => Math.Abs(x.Lead) >= 0.5).ToList();
        var theyLead = diffs.Where(x => x.Lead > 0).OrderByDescending(x => x.Lead).Take(3).ToList();
        var youLead = diffs.Where(x => x.Lead < 0).OrderBy(x => x.Lead).Take(3).ToList();
        string Fmt(IEnumerable<(string Factor, double Lead)> xs) => string.Join(", ", xs.Select(x => $"{x.Factor} {Math.Abs(x.Lead):+0;+0}"));
        string care = $" He cares most about {PriorityText(PriorityOf(p))}.";
        string known = care; // what he cares about is known (no scouting fog since Dec 11, 2026)
        if (gap > 0)
            return $"{rival.City} leads you by {gap:0}" + (theyLead.Count > 0 ? $": {Fmt(theyLead)}." : ".")
                   + (youLead.Count > 0 ? $" You lead on {Fmt(youLead)}." : "") + known;
        return $"You lead {rival.City} by {-gap:0}" + (youLead.Count > 0 ? $": {Fmt(youLead)}." : ".")
               + (theyLead.Count > 0 ? $" They lead on {Fmt(theyLead)}." : "") + known;
    }
}
