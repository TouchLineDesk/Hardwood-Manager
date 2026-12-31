using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.College;

/// <summary>What a high-school prospect weighs most when he picks a college (C3, decision #174).</summary>
public enum RecruitPriority { PlayingTime, Prestige, Home, Winning }

/// <summary>
/// The recruiting trail, part 1 (college slice C3, decisions #173-#178): the coached program courts high-school prospects
/// with a weekly budget of coach hours (scouting, calls, a home visit, an official visit, a scholarship offer). Courting
/// raises the prospect's <see cref="Recruit.Interest"/>, which adds to the program's appeal against every computer school;
/// he can only commit to the coached program once it has offered. The computer schools compete through
/// <see cref="CollegeWorld.Appeal"/> as before, and the board shows who he's leaning toward.
/// </summary>
public sealed partial class CollegeWorld
{
    /// <summary>Coach hours a week for recruiting (the head coach and his assistants on the road).</summary>
    public const int WeeklyHours = 24;
    public const int CallHours = 1, HomeVisitHours = 4, OfficialVisitHours = 8, OfferHours = 2;

    /// <summary>Hours left this week (saved; refilled each Monday by <see cref="NewTrailWeek"/>).</summary>
    public int TrailHours { get; set; }
    /// <summary>CS7 part 2c (run 175): hours a week the coaches spend on study hall (not saved; the session sets it from the
    /// program's books on load and whenever study hall changes).</summary>
    public int HoursHeld { get; set; }
    /// <summary>The Monday the hours were last refilled (null: never, so the first access fills them).</summary>
    public DateOnly? TrailWeek { get; set; }

    /// <summary>Messages for the coached program (its commitments and losses); the session posts and clears them.</summary>
    public List<(string Title, string Body)> CoachNews { get; } = new();

    public static DateOnly MondayOf(DateOnly d) => d.AddDays(-(((int)d.DayOfWeek + 6) % 7));

    /// <summary>Hours left this week for a program's coach (refilled lazily the first time in a new week).</summary>
    public int HoursLeft(DateOnly today)
    {
        var monday = MondayOf(today);
        if (TrailWeek != monday) { TrailWeek = monday; TrailHours = Math.Max(0, WeeklyHours - HoursHeld); }
        return TrailHours;
    }

    /// <summary>Run 345 review: the hours left this week without refilling them (pages read this; a read on a Monday
    /// before the weekly step used to refill the hours early, so the step skipped the fade and the assistant's spending).</summary>
    public int HoursShown(DateOnly today) => TrailWeek == MondayOf(today) ? TrailHours : Math.Max(0, WeeklyHours - HoursHeld);

    /// <summary>The prospect's record of a program's courting, reset when another program (a new job) starts on him.</summary>
    public static Recruit Courting(Recruit r, Team t)
    {
        if (r.CourtedBy != t.Id)
        {
            r.CourtedBy = t.Id; r.Interest = 0; r.OnBoard = false; r.Scouted = false; r.Calls = 0; r.CalledWeek = null;
            r.HomeVisit = false; r.OfficialVisit = false; r.Offered = false; r.Pitch = null; r.PitchChosen = false; r.Promised = false; r.FlipOffer = false; r.OfferPulled = false;
            r.VisitGame = null; r.VisitNote = null; // K75 B (run 439)
        }
        return r;
    }

    /// <summary>Your interest with him, or 0 if you haven't courted him (or the courting was another job's).</summary>
    public static double InterestIn(Recruit r, Team t) => r.CourtedBy == t.Id ? r.Interest : 0;

    /// <summary>The best prospects hear from everyone: each contact moves a 5-star 60% as much, a 4-star 80%.</summary>
    public static double ContactScale(Recruit r) => r.Stars >= 5 ? 0.6 : r.Stars == 4 ? 0.8 : 1.0;

    /// <summary>Offers still open to uncommitted prospects in a class.</summary>
    public int OffersOut(Team t, int classOf) =>
        Recruits.Values.Count(r => r.ClassOf == classOf && r.CourtedBy == t.Id && r.Offered
            && (r.CommittedTo == null
                // K15b review: an offer made to a verbal commit elsewhere holds a place until he signs (no unlimited flip offers).
                || (r.FlipOffer && r.CommittedTo != t.Id && !Signed(r, RecruitingDay ?? DateOnly.MinValue))));

    /// <summary>A program can have this many offers out in a class: its open scholarships plus 3 (coaches over-offer; not everyone says yes).</summary>
    public int OfferLimit(Team t, int classOf) => OpenScholarships(t, classOf) is var open and > 0 ? open + 3 : 0;

    /// <summary>
    /// Danny, #320 (D34 A): college coaches recruit high-school seniors only, the coached program and the computer schools
    /// alike (the computer schools only ever took commitments from seniors). The class being recruited is this year's
    /// seniors until their signing day, then next year's (rising seniors can be courted from the spring; they commit from
    /// September 1). Juniors and younger stay in the world but can't be courted yet.
    /// </summary>
    public int RecruitingClass(DateOnly today) => today >= SigningDay(SeniorClass) ? SeniorClass + 1 : SeniorClass;

    public bool Recruitable(Recruit r, DateOnly today) => r.ClassOf == RecruitingClass(today);

    /// <summary>Why he can't be recruited yet (too young), or null.</summary>
    public string? NotASenior(Player p, Recruit r, DateOnly today) =>
        r.ClassOf <= RecruitingClass(today) ? null
        : $"You recruit high-school seniors only: {p.Name} is in the Class of {r.ClassOf}, so you can recruit him from {SigningDay(r.ClassOf - 1):MMMM d, yyyy}.";

    /// <summary>Why he can't be courted right now, or null.</summary>
    private string? Closed(Player p, Recruit r, DateOnly today)
    {
        // K15b (run 147): a commitment binds once he signs (the November early period, or signing day); before that it is
        // verbal, and he can still be courted (and flipped).
        if (r.CommittedTo is { } to && Signed(r, today)) return $"{p.Name} has signed with {Program(to)?.FullName ?? "another school"}.";
        if (today >= SigningDay(r.ClassOf)) return $"Signing day has passed for the Class of {r.ClassOf}.";
        return NotASenior(p, r, today);
    }

    private string? Spend(int hours, DateOnly today)
    {
        int left = HoursLeft(today);
        if (left < hours) return $"That takes {hours} coach hour{(hours == 1 ? "" : "s")}; you have {left} left this week.";
        TrailHours -= hours;
        return null;
    }

    private string Gain(Recruit r, double amount, Player? pitched = null, Team? by = null, ClassBoard? board = null)
    {
        double before = r.Interest;
        if (pitched != null && by != null) amount *= PitchFactor(by, pitched, r, board);
        r.Interest = Math.Min(100, r.Interest + amount);
        return $"Interest {before:0} → {r.Interest:0}.";
    }

    /// <summary>Put him on (or take him off) your board. Free.</summary>
    public string ToggleBoard(Team t, Player p, Recruit r, DateOnly today)
    {
        if (NotASenior(p, r, today) is { } junior && !(r.CourtedBy == t.Id && r.OnBoard)) return junior; // taking an old pick off stays possible
        Courting(r, t);
        // Danny's Dec 1 play-test (run 275): "remove a player from my recruiting board does nothing". My board lists everyone
        // you've offered as well as everyone on it, so taking an offered prospect off left him there as "Offered". Off the
        // board now means off it: an open offer is pulled (his interest stays, as with WithdrawLostCauses; a later offer
        // brings no new lift). A commitment to you stands (he's in your class), and so does a starting-role promise, which
        // can't be taken back (K15b): he keeps your offer and his place on the board.
        if (r.CommittedTo == t.Id)
            return $"{p.Name} has committed to you, so he stays on your board: he's part of your class.";
        if (r.OnBoard || r.Offered)
        {
            if (r.Promised && r.Offered)
                return $"You promised {p.Name} a starting role, and a promise can't be taken back: he keeps your offer and stays on your board.";
            bool hadOffer = r.Offered;
            r.OnBoard = false; r.Offered = false; r.FlipOffer = false;
            if (hadOffer) r.OfferPulled = true;
            return hadOffer ? $"{p.Name} is off your board, and your scholarship offer to him is withdrawn." : $"{p.Name} is off your board.";
        }
        r.OnBoard = true;
        return $"{p.Name} is on your board.";
    }

    /// <summary>What he will be at 22: his true ceiling (no scouting fog since Dec 11, 2026; the services' <see cref="Recruit.Projection"/>
    /// is still their public guess).</summary>
    public int Ceiling(Player p) => Destined.GetValueOrDefault(p.Id, p.PotentialAbility);

    /// <summary>A phone call (1 hour, once a week): a little goodwill, less each time.</summary>
    public string Call(Team t, Player p, Recruit r, DateOnly today)
    {
        if (Closed(p, r, today) is { } c) return c;
        Courting(r, t);
        if (r.CalledWeek == MondayOf(today)) return $"You've already called {p.Name} this week.";
        if (Spend(CallHours, today) is { } no) return no;
        r.CalledWeek = MondayOf(today); r.OnBoard = true;
        double gain = 5 / (1 + r.Calls * 0.25) * ContactScale(r);
        r.Calls++;
        var pb = PitchBoard(p, r);
        return $"You called {p.Name}{PitchedText(p, r)}. " + Gain(r, gain, p, t, pb) + PitchHint(t, p, r, pb);
    }

    /// <summary>A home visit (4 hours, once): sitting down with the family.</summary>
    public string VisitHome(Team t, Player p, Recruit r, DateOnly today)
    {
        if (Closed(p, r, today) is { } c) return c;
        Courting(r, t);
        if (r.HomeVisit) return $"You've already been to {p.Name}'s home.";
        if (Spend(HomeVisitHours, today) is { } no) return no;
        r.HomeVisit = true; r.OnBoard = true;
        var pb = PitchBoard(p, r);
        return $"You visited {p.Name}{(p.Nationality == "USA" ? " and his family" : " at his school")} in {StateName(r.State)}{PitchedText(p, r)}. " + Gain(r, 12 * ContactScale(r), p, t, pb) + PitchHint(t, p, r, pb);
    }

    /// <summary>An official visit (8 hours, once, seniors only from September 1): a weekend on campus.</summary>
    public string OfficialVisit(Team t, Player p, Recruit r, DateOnly today)
    {
        if (Closed(p, r, today) is { } c) return c;
        Courting(r, t);
        if (r.VisitGame is { } booked) return $"{p.Name} is already coming to your game on {booked:ddd, MMM d} for his official visit."; // K75 B (run 439)
        if (r.OfficialVisit) return $"{p.Name} has already taken his official visit to you.";
        if (today < CommitmentsOpen(r.ClassOf)) return $"Official visits open for the Class of {r.ClassOf} on {CommitmentsOpen(r.ClassOf):MMM d, yyyy}.";
        if (Spend(OfficialVisitHours, today) is { } no) return no;
        r.OfficialVisit = true; r.OnBoard = true;
        var pb = PitchBoard(p, r);
        return $"{p.Name} spent a weekend on campus at {t.FullName}{PitchedText(p, r)}. " + Gain(r, 18 * ContactScale(r), p, t, pb) + PitchHint(t, p, r, pb);
    }

    /// <summary>A scholarship offer (2 hours): needed before he can commit to you, and a boost on its own.</summary>
    public string Offer(Team t, Player p, Recruit r, DateOnly today)
    {
        if (Closed(p, r, today) is { } c) return c;
        Courting(r, t);
        if (r.Offered) return $"{p.Name} already has your offer.";
        int limit = OfferLimit(t, r.ClassOf), outNow = OffersOut(t, r.ClassOf);
        if (limit == 0)
            return $"You have no scholarships left in the Class of {r.ClassOf}: every place is taken by returning players and commitments.";
        if (outNow >= limit)
            return $"You have {outNow} offers out to the Class of {r.ClassOf} and {OpenScholarships(t, r.ClassOf)} scholarships open: you can have at most {limit} out. Take a man off your board to pull his offer.";
        if (Spend(OfferHours, today) is { } no) return no;
        r.Offered = true; r.OnBoard = true;
        r.FlipOffer = r.CommittedTo is { } elsewhere && elsewhere != t.Id;
        // Run 275 review: an offer you pulled once brings no new lift when it's made again.
        return $"You offered {p.Name} a scholarship. " + (r.OfferPulled ? $"You pulled your offer once, so this one brings no new lift (interest {r.Interest:0})." : Gain(r, 8 * ContactScale(r)))
            + (r.CommittedTo is { } other && other != t.Id
                ? $" He is committed to {Program(other)?.FullName}, but only verbally: lead them clearly and he may flip to you before he signs."
                : " He can now commit to you.");
    }

    /// <summary>The schools he's considering, best first, as he sees them today (no luck): only those that can take him
    /// (a scholarship left, and for the coached program an offer).</summary>
    public List<(Team Program, double Appeal)> Considering(Player p, Recruit r, ClassBoard? board = null)
    {
        board ??= BoardFor(r.ClassOf);
        var ranks = PrestigeRanks();
        return Programs.Where(t => CouldTake(t, r, board, ranks))
                       .Select(t => (t, Appeal(t, p, r, board, null, ranks)))
                       .OrderByDescending(x => x.Item2).ToList();
    }

    /// <summary>Where the coached program would stand among the schools he's considering (1 = top), were it able to take him.</summary>
    public int StandingOf(Team t, Player p, Recruit r, ClassBoard? board = null)
    {
        board ??= BoardFor(r.ClassOf);
        double mine = Appeal(t, p, r, board);
        return 1 + Considering(p, r, board).Count(x => x.Program != t && x.Appeal > mine);
    }

    /// <summary>"Leaning: X" (the school he'd pick today among those who can take him).</summary>
    public Team? LeaningTo(Player p, Recruit r, ClassBoard? board = null)
    {
        if (r.CommittedTo is { } to) return Program(to);
        board ??= BoardFor(r.ClassOf);
        var ranks = PrestigeRanks();
        Team? best = null; double top = double.MinValue;
        foreach (var t in Programs)
        {
            if (!CouldTake(t, r, board, ranks)) continue;
            double a = Appeal(t, p, r, board, null, ranks);
            if (a > top) { top = a; best = t; }
        }
        return best;
    }

    /// <summary>
    /// Each Monday: your effort fades a little (1% a week), and if your assistant recruits for you (delegation), he spends
    /// the hours you left unused last week before they refill. Returns what he did, for the Staff page.
    /// </summary>
    public string? NewTrailWeek(Team t, DateOnly today, bool delegated)
    {
        string? did = null;
        if (TrailWeek is { } last && last < MondayOf(today))
        {
            foreach (var r in Recruits.Values)
                if (r.CourtedBy == t.Id && r.CommittedTo == null) r.Interest *= 0.99;
            if (delegated && TrailHours > 0) did = AutoRecruit(t, last);
        }
        HoursLeft(today);
        return did;
    }

    /// <summary>
    /// The assistant's recruiting (delegation, and the critic bot): offer the seniors he can land who fill a need, bring
    /// them on official visits, then home visits and calls. Seniors only (#320): spare hours are left unspent.
    /// <paramref name="week"/> is the Monday whose hours he spends.
    /// </summary>
    public string? AutoRecruit(Team t, DateOnly week)
    {
        var day = week.AddDays(6); // spend them as of Sunday of that week
        int senior = RecruitingClass(day);
        var names = new List<string>(); var courted = new List<string>(); string needs = "";
        foreach (int cls in new[] { senior })
        {
            if (day >= SigningDay(cls)) continue;
            var board = BoardFor(cls);
            int open = Math.Max(0, board.Open[t.Id]);
            if (cls == senior && open == 0) continue;
            // H152 (run 136): in March and April a real staff stops waiting on lost causes. An offer to a prospect who has
            // leaned elsewhere by a clear margin is withdrawn, so the offer goes to someone who would say yes; and the
            // targets are those who already lean his way (or nearly), not the best names he can only hope for.
            bool spring = day.Month is >= 3 and <= 4;
            var withdrew = spring ? WithdrawLostCauses(t, cls, board) : new List<string>();
            if (withdrew.Count > 0) names.Add($"withdrew {(withdrew.Count == 1 ? "an offer" : $"{withdrew.Count} offers")} that won't be accepted ({string.Join("; ", withdrew)})");
            // Who he could realistically land: his appeal with a solid effort (60 interest) at least matches the best rival's.
            var targets = FitsByNeed(t, cls, board, cls == senior ? open * 2 + 2 : 4, spring ? SpringEdge : -4, keepPlaces: day < new DateOnly(cls, 3, 15), out string why);
            needs = why;
            foreach (var (p, r) in targets)
            {
                if (TrailHours <= 0) break;
                if (r.CourtedBy == t.Id && r.OfferPulled && !r.OnBoard) continue; // run 275: you took him off; he stays off
                bool any = false;
                foreach (var act in new Func<string>[]
                {
                    () => cls == senior ? Offer(t, p, r, day) : "",
                    // K15a (run 146): he sells each target what he cares about (known since scouting was removed),
                    // H465: but only when it's at least half true here; a false pitch backfires, so he sells nothing.
                    () => {
                        if (r.CourtedBy != t.Id || r.PitchChosen) return ""; // the coach's own pitch (or "None") stands
                        // review: re-checked every week, so a pitch he set earlier (or an older save's false one) is dropped once it isn't true
                        r.Pitch = PitchTruth(PriorityOf(p), t, p, r, board) >= 0.5 ? PriorityOf(p) : null; return "";
                    },
                    () => cls == senior && day >= CommitmentsOpen(cls) ? OfficialVisit(t, p, r, day) : "",
                    () => VisitHome(t, p, r, day),
                    () => Call(t, p, r, day),
                })
                {
                    int before = TrailHours;
                    act();
                    any |= TrailHours < before;
                }
                if (any) courted.Add(p.Name);
            }
        }
        if (courted.Count == 0 && names.Count == 0) return null;
        string text = $"{week:MMM d}: your assistant ";
        if (courted.Count > 0) text += $"courted {string.Join(", ", courted.Take(6))}{(courted.Count > 6 ? $" and {courted.Count - 6} more" : "")}";
        if (names.Count > 0) text += (courted.Count > 0 ? "; he " : "") + names[0];
        return text + "." + (courted.Count > 0 ? needs : "");
    }

    /// <summary>H989 (run 586): the assistant looks first where fewer than this many men are left next season,</summary>
    public const int ThinPosition = 2;
    /// <summary>and offers nobody at a position that would then have more than this many (men staying, signed, committed, and offers still out).</summary>
    public const int FullPosition = 4;

    /// <summary>
    /// H989 (run 586): <see cref="Fits"/> as the assistant uses them, by need. He signed three centres for a team with four coming back
    /// (Michigan State, seed 127), because only the prospect's own hopes of playing told one position from another. Now: thin positions
    /// first, then those with fewer than three men, then the rest; nobody new where four would be there already. A man who already has the
    /// offer (his or yours) keeps being courted. <paramref name="keepPlaces"/>: hold a scholarship for each position with nobody left. <paramref name="why"/> says it for the Staff page, or is empty.
    /// </summary>
    internal List<(Player p, Recruit r)> FitsByNeed(Team t, int cls, ClassBoard board, int want, double minEdge, bool keepPlaces, out string why)
    {
        why = "";
        var all = Enum.GetValues<Position>();
        var have = all.ToDictionary(x => x, x => board.AtPosition.GetValueOrDefault((t.Id, x)));
        bool Offered(Recruit r) => r.CourtedBy == t.Id && r.Offered && r.CommittedTo == null;
        var hoped = have.ToDictionary(x => x.Key, x => x.Value);   // with every offer still out
        foreach (var p in ClassOf(cls)) if (Offered(Recruits[p.Id])) hoped[p.PrimaryPosition]++;
        // Review: a man you took off the board is never courted again, so he fills no need either.
        bool Room(Player p, Recruit r) => !(r.CourtedBy == t.Id && r.OfferPulled && !r.OnBoard) && (Offered(r) || hoped[p.PrimaryPosition] < FullPosition);
        var thin = all.Where(x => have[x] < ThinPosition).ToHashSet();
        // The likely men at the thin positions, however far down the class they are, then the likely men anywhere there is room.
        var pool = new List<(Player p, Recruit r)>();
        foreach (var x in all.Where(thin.Contains)) pool.AddRange(Fits(t, cls, board, FullPosition, minEdge, (p, r) => p.PrimaryPosition == x && Room(p, r)));   // each on its own: one could take the whole list
        pool.AddRange(Fits(t, cls, board, want, minEdge, Room));
        pool = pool.DistinctBy(x => x.p.Id).OrderBy(x => x.r.Rank).ToList();

        int empty = all.Count(x => have[x] == 0 && pool.Any(y => y.p.PrimaryPosition == x));
        int elsewhere = ClassOf(cls).Count(p => Offered(Recruits[p.Id]) && board.AtPosition.GetValueOrDefault((t.Id, p.PrimaryPosition)) > 0);
        var picked = new List<(Player p, Recruit r)>();
        int Need(Position x) => have[x] < ThinPosition ? 0 : have[x] < FullPosition - 1 ? 1 : 2;
        while (picked.Count < want && pool.Count > 0)
        {
            var next = pool.MinBy(x => Need(x.p.PrimaryPosition));   // the first of the least: the best ranked
            pool.Remove(next);
            var at = next.p.PrimaryPosition;
            if (!Offered(next.r))
            {
                if (hoped[at] >= FullPosition) continue;
                // Until mid-March a place is kept for each position that would have nobody: the others say yes sooner and took them all.
                bool filled = board.AtPosition.GetValueOrDefault((t.Id, at)) > 0;
                if (keepPlaces && filled && empty > 0 && elsewhere >= Math.Max(0, board.Open[t.Id] - empty)) continue;
                hoped[at]++;
                if (filled) elsewhere++;
            }
            have[at]++;
            picked.Add(next);
        }

        var full = all.Where(x => board.AtPosition.GetValueOrDefault((t.Id, x)) >= FullPosition).ToList();
        string Men(Position x) => board.AtPosition.GetValueOrDefault((t.Id, x)) is var n && n == 0 ? $"{x} (nobody next season)" : $"{x} ({n} next season)";
        var first = all.Where(x => thin.Contains(x) && picked.Any(y => y.p.PrimaryPosition == x)).ToList();
        if (first.Count > 0) why += $" He looks first for {Joined(first.Select(x => Men(x) is var m && keepPlaces && empty <= board.Open[t.Id] && m.EndsWith("(nobody next season)", StringComparison.Ordinal) ? $"{x} (nobody next season, so a place is kept)" : m).ToList())}.";
        if (full.Count > 0) why += $" He makes no new offers at {Joined(full.Select(Men).ToList())}.";
        return picked;

        static string Joined(IReadOnlyList<string> items) => items.Count <= 1 ? string.Join("", items) : string.Join(", ", items.Take(items.Count - 1)) + " and " + items[^1];
    }

    /// <summary>How far ahead of the best rival (appeal points, with a solid effort) a spring target must be: he leans our way or nearly.</summary>
    public const double SpringEdge = -1;

    /// <summary>An offered prospect this far behind the best rival who can take him, in March or April, is a lost cause.</summary>
    public const double LostCauseGap = 8;

    /// <summary>
    /// H152 (run 136): the assistant's spring clean-up. Before, his offers went to the best prospects he could hope for in
    /// the autumn and stayed there: by March every offer the limit allowed sat with prospects leaning to Kentucky or UConn,
    /// so he could offer no one else, and on signing day they went elsewhere (Miami, seed 2026: 4 places open, 7 offers out
    /// all spring, 2 signed; hunt 19: Notre Dame 1 of 19, Providence 1 of 27). Now, from March 1, an offer to a prospect
    /// whose best rival is <see cref="LostCauseGap"/> or more ahead of you is withdrawn (his interest stays). Returns
    /// "Name, leaning Kentucky" for each, for the Staff page.
    /// </summary>
    public List<string> WithdrawLostCauses(Team t, int cls, ClassBoard board)
    {
        var said = new List<string>();
        var ranks = PrestigeRanks();
        foreach (var p in ClassOf(cls).OrderByDescending(p => Recruits[p.Id].Rank))
        {
            var r = Recruits[p.Id];
            if (r.CommittedTo != null || r.CourtedBy != t.Id || !r.Offered) continue;
            // With the same solid effort Fits assumes (60 interest, or more if he has it), so a withdrawn prospect is never a target again.
            double interest = InterestIn(r, t);
            double mine = Appeal(t, p, r, board, null, ranks) - CourtingEdge(r, t.Id, interest) + CourtingEdge(r, t.Id, Math.Max(60, interest));
            Team? best = null; double top = double.MinValue;
            foreach (var o in Programs)
            {
                if (o == t || !CouldTake(o, r, board, ranks)) continue;
                double a = Appeal(o, p, r, board, null, ranks);
                if (a > top) { top = a; best = o; }
            }
            if (best == null || top - mine < LostCauseGap) continue;
            r.Offered = false;
            said.Add($"{p.Name}, leaning {best.FullName}");
        }
        return said;
    }

    /// <summary>
    /// Uncommitted prospects in a class a program could realistically land, best first: with a solid effort (60 interest,
    /// or more if it already has it) its appeal comes within 4 of the best rival's. Assumes it is the coached program.
    /// </summary>
    public List<(Player p, Recruit r)> Fits(Team t, int cls, ClassBoard? board = null, int want = 40, double minEdge = -4,
        Func<Player, Recruit, bool>? only = null)
    {
        board ??= BoardFor(cls);
        var targets = new List<(Player p, Recruit r)>();
        if (board.Open[t.Id] <= 0) return targets; // nothing to offer: no one is a realistic target
        var ranks = PrestigeRanks();
        double scale = ReachScale;
        var rivals = Programs.Where(o => o != t && board.Open[o.Id] > 0).ToList();
        foreach (var p in ClassOf(cls).OrderBy(p => Recruits[p.Id].Rank))
        {
            var r = Recruits[p.Id];
            if (r.CommittedTo != null || only?.Invoke(p, r) == false) continue;
            double mine = InterestIn(r, t);
            double ours = Appeal(t, p, r, board, null, ranks) - CourtingEdge(r, t.Id, mine) + CourtingEdge(r, t.Id, Math.Max(60, mine));
            // H465 (run 426): the pitch he'd hear, if it's at least half true here (the assistant sells nothing false).
            if (!(r.CourtedBy == t.Id && (HeardPitch(r) || r.PitchChosen)) && PitchTruth(PriorityOf(p), t, p, r, board) is var truth && truth >= 0.5)
                ours += PitchMissAppeal + (PitchMatchAppeal - PitchMissAppeal) * truth;
            // Only the schools recruiting him are rivals (#184: a blue blood isn't chasing the No. 400 prospect in the autumn).
            var chasing = rivals.Where(o => InReach(o, r, ranks, scale)).ToList();
            double rival = chasing.Count == 0 ? double.MinValue : chasing.Max(o => Appeal(o, p, r, board));
            if (ours - rival > minEdge) targets.Add((p, r));
            if (targets.Count >= want) break;
        }
        return targets;
    }

    /// <summary>
    /// H276 (run 560): <see cref="Fits"/> for the coach's own screens: the men who'd pick you today (or would with an offer) first, best ranked
    /// first, then the long shots he could still win. "Best fits" opened on five men in six who had said no.
    /// </summary>
    public (List<(Player p, Recruit r)> Rows, int Willing) BestFits(Team me, int cls, ClassBoard board, int want)
    {
        var ranks = PrestigeRanks();
        // The board's own place ("NO OFFER · COULD BE 1ST"); among the first, the men who lean to you before any offer lead.
        int Order(Player p, Recruit r) => Standing(me, p, r, board, ranks).Place != 1 ? 2
            : SaysNo(me, p, r, board, LeaningTo(p, r, board), ranks).StartsWith("Says no", StringComparison.Ordinal) ? 1 : 0;
        var all = Fits(me, cls, board, want * 2).Select(x => (x.p, x.r, order: Order(x.p, x.r))).ToList();
        return (all.OrderBy(x => x.order).Take(want).Select(x => (x.p, x.r)).ToList(), Math.Min(want, all.Count(x => x.order < 2)));
    }

    /// <summary>What the order of "Best fits" means today, for the line above the list.</summary>
    public static string BestFitsLine(int willing, int shown) => shown == 0 ? ""
        : willing == 0 ? "Long shots only: nobody here would pick you today. Calls and visits move them."
        : willing >= shown ? "Everyone here would pick you today, once he has your offer."
        : $"The first {(willing == 1 ? "man" : willing)} would pick you today, once {(willing == 1 ? "he has" : "they have")} your offer. The rest are long shots.";

    /// <summary>Interest a handed-back commitment keeps with you: he had picked your program, so he still leans your way.</summary>
    public const double HandedBackInterest = 40;

    /// <summary>
    /// CS1 (run 125): when you take over a program (a new career or a new college job), the commitments the computer
    /// made in its name for the class you're recruiting are handed back to the pool, so your first season has scholarships
    /// to chase. Before, Clemson's Recruiting tab read "0 scholarships open" from the first day until April 15. Each
    /// prospect keeps his liking for the program (interest <see cref="HandedBackInterest"/>, on your board, no offer yet):
    /// offer him and he'll usually come back. Commitments you won yourself (offered by you) are kept. Returns how many.
    /// </summary>
    public int HandBackCommitments(Team t, DateOnly today)
    {
        int cls = RecruitingClass(today);
        if (today >= SigningDay(cls)) return 0;
        var back = new List<(Player p, Recruit r)>();
        foreach (var p in ClassOf(cls))
        {
            var r = Recruits[p.Id];
            if (r.CommittedTo != t.Id || (r.CourtedBy == t.Id && r.Offered)) continue;
            r.CommittedTo = null; r.CommittedOn = null;
            Courting(r, t);
            r.Interest = Math.Max(r.Interest, HandedBackInterest);
            r.OnBoard = true;
            back.Add((p, r));
        }
        if (back.Count > 0)
        {
            var names = back.OrderBy(x => x.r.Rank).Select(x => $"{StarText(x.r.Stars)} {x.p.Name} (No. {x.r.Rank})").ToList();
            CoachNews.Add(($"{back.Count} recruit{(back.Count == 1 ? " has" : "s have")} reopened {(back.Count == 1 ? "his" : "their")} recruitment",
                $"With a new head coach, {string.Join(", ", names)} {(back.Count == 1 ? "is" : "are")} no longer committed to {t.FullName}. "
                + $"{(back.Count == 1 ? "He still likes" : "They still like")} the program and {(back.Count == 1 ? "is" : "are")} on your board: offer a scholarship on the Recruiting tab to win {(back.Count == 1 ? "him" : "them")} back before other schools do. "
                + $"You have {OpenScholarships(t, cls)} scholarships open in the Class of {cls}; signing day is {SigningDay(cls):MMMM d}."));
        }
        return back.Count;
    }

    /// <summary>Slice 9 (run 200): who beat you for a recruit, when it's a rival's or a conference mate's coach (" Rick Ashby,
    /// Kentucky's head coach and a recruiter, closed: ...").</summary>
    private string RivalCloser(int me, Team to)
    {
        bool rival = RivalryOf(me, to.Id) != null;
        if (!rival && ConferenceOf.GetValueOrDefault(to.Id) != ConferenceOf.GetValueOrDefault(me)) return "";
        if (BenchOf(to.Id) is not { } c) return "";
        return $" {c.Name}, {(rival ? "your rival's" : "a conference rival's")} head coach and {RivalCoaches.StyleText(c.Style)}, beat you to him: {RivalCoaches.RecruitLine(c)}";
    }

    /// <summary>H466 (run 373): the commitment that fills the class says so, and who can't choose you any more.</summary>
    private string LastPlace(Team me, Player p, int cls)
    {
        if (OpenScholarships(me, cls) > 0) return "";
        int waiting = ClassOf(cls).Count(x => x.Id != p.Id && Recruits[x.Id] is { CommittedTo: null, Offered: true } r && r.CourtedBy == me.Id);
        return $" That was your last scholarship in the Class of {cls}: your class is full"
            + (waiting == 0 ? "." : waiting == 1 ? ", and the other prospect you've offered can't choose you now." : $", and the {waiting} others you've offered can't choose you now.");
    }

    /// <summary>Tell the coached program about a commitment it cares about: to it, or a prospect it was courting going elsewhere.</summary>
    private void TellCoach(Player p, Recruit r, Team to, bool signingDay = false, Team? flippedFrom = null)
    {
        if (ManagedProgramId is not { } me) return;
        // K75 B (run 439): on National Signing Day the coached program's signings and losses go into the day's one story.
        if (signingDay && _signingDay != null)
        {
            if (to.Id == me || (r.CourtedBy == me && r.Offered)) _signingDay.Add((p, r, to));
            return;
        }
        string who = $"{StarText(r.Stars)} {p.PrimaryPosition} {p.Name} (No. {r.Rank}, {r.HighSchool}, {StateName(r.State)})";
        // K15b (run 147): a flip, to you or away from you.
        if (flippedFrom?.Id == me)
            CoachNews.Add(($"{p.Name} decommits", $"{who} has backed out of his commitment to you and committed to {to.FullName} instead. "
                + $"Interest in you was {r.Interest:0}. A verbal commitment holds only until he signs. Keep calling the ones you have: your assistant leaves committed men to you."));
        else if (flippedFrom != null && to.Id == me)
            CoachNews.Add(($"{p.Name} flips to you", $"{who} has backed out of his commitment to {flippedFrom.FullName} and committed to you. He enrolls in the summer of {r.ClassOf}." + CoachedNote(p.Id, true) + LastPlace(to, p, r.ClassOf)));
        else if (to.Id == me)
            CoachNews.Add(($"{p.Name} commits to you", $"{who} {(signingDay ? "signed with you on signing day" : "has committed to you")}. He enrolls in the summer of {r.ClassOf}." + CoachedNote(p.Id, true) + LastPlace(to, p, r.ClassOf)));
        // Only a prospect you'd offered gets a message when he goes elsewhere (critic review #8: a college coach's inbox had
        // about 100 of these in three seasons, most for prospects the assistant had only put on the board).
        else if (r.CourtedBy == me && r.Offered)
            CoachNews.Add(($"{p.Name} picks {to.FullName}", $"{who}, whom you were recruiting{(r.Offered ? " with a scholarship offer" : "")}, {(signingDay ? "signed with" : "has committed to")} {to.FullName}. Interest in you was {r.Interest:0}." + CoachedNote(p.Id, false)
                + (Program(me) is { } mine && OpenScholarships(mine, r.ClassOf) <= 0 ? " Your class was already full, so he couldn't choose you." : RivalCloser(me, to))));   // H466 (run 373)
    }
}
