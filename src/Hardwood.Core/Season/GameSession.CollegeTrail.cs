using Hardwood.Core.College;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>The recruiting trail for a college coach (slice C3, decisions #173-#178): see <see cref="CollegeWorld"/>'s CollegeTrail.cs.</summary>
public sealed partial class GameSession
{
    /// <summary>You coach a program in the recruiting model, so you recruit high-schoolers yourself.</summary>
    public bool TrailOpen => Employed && InCollege && World.College is { Recruiting: true };

    public int TrailHoursLeft => TrailWorld is { } c ? c.HoursShown(Today) : 0;   // run 345 review: read-only

    /// <summary>The college world, with your program marked as the coached one (the mark isn't saved; it decides who can take whom).</summary>
    public CollegeWorld? TrailWorld
    {
        get
        {
            if (World.College is { } c) c.ManagedProgramId = Employed && InCollege ? HumanTeam.Id : null;
            return World.College;
        }
    }

    private string Trail(Player p, Func<CollegeWorld, Recruit, string> act)
    {
        if (!TrailOpen) return InCollege ? "This career's college world predates high-school recruiting." : "Only a college coach recruits high-schoolers.";
        var c = TrailWorld!;
        if (c.RecruitOf(p) is not { } r) return $"{p.Name} isn't a high-school prospect.";
        var reply = act(c, r);
        return reply;
    }

    public string BoardProspect(Player p) => Trail(p, (c, r) => c.ToggleBoard(HumanTeam, p, r, Today));
    public string CallProspect(Player p) => Trail(p, (c, r) => c.Call(HumanTeam, p, r, Today));
    public string HomeVisitProspect(Player p) => Trail(p, (c, r) => c.VisitHome(HumanTeam, p, r, Today));
    public string OfficialVisitProspect(Player p) => Trail(p, (c, r) => c.OfficialVisit(HumanTeam, p, r, Today));
    public string OfferProspect(Player p) => Trail(p, (c, r) => c.Offer(HumanTeam, p, r, Today));
    /// <summary>K75 B (run 439): book his official visit for one of your coming home games.</summary>
    public string BookVisitProspect(Player p, DateOnly gameDay) => Trail(p, (c, r) => c.BookVisit(HumanTeam, p, r, Today, gameDay));

    /// <summary>K75 B (run 439): after the day's games, the visits booked for today's home game land.</summary>
    private void VisitsDay()
    {
        if (!TrailOpen) return;
        TrailWorld!.SettleVisits(HumanTeam, Today);
    }

    /// <summary>The results message's Official visits section ("" with none waiting); the notes are then marked told.</summary>
    private string VisitSection()
    {
        if (!TrailOpen) return "";
        var notes = TrailWorld!.TakeVisitNotes(HumanTeam);
        return notes.Count == 0 ? "" : "Official visits:\n" + string.Join("\n", notes.Select(n => $"• {n}"));
    }
    /// <summary>K15a (run 146): what your calls and visits sell him (null: no pitch).</summary>
    public string PitchProspect(Player p, RecruitPriority? pitch) => Trail(p, (c, r) => c.SetPitch(HumanTeam, p, r, pitch, Today));

    /// <summary>K15b (run 147): promise him a starting role as a freshman.</summary>
    public string PromiseProspect(Player p) => Trail(p, (c, r) => c.Promise(HumanTeam, p, r, Today));

    /// <summary>
    /// K15b (run 147): from mid-January of a freshman's first season, the starting-role promise his recruiters made is
    /// judged on his own numbers: at least half his games started, or <see cref="CollegeWorld.PromiseMpg"/> minutes a game.
    /// Kept, he trusts you; broken, he feels lied to and the trail hears (<see cref="CollegeWorld.BrokenWordUntil"/>). A
    /// freshman who was hurt for nearly all of it doesn't hold it against you. Pledges to a program you no longer coach lapse.
    /// H990 (run 584): every game he was fit for counts, played or not. A man left on the bench all year let you off as if he'd been injured.
    /// </summary>
    internal void WeeklyPromises()
    {
        if (!InCollege || !Employed || World.College is not { Recruiting: true } c) return;
        var due = new DateOnly(c.Season.Year + 1, 1, 15);
        if (Today < due) return;
        foreach (var pl in c.Pledges.Where(x => x.Status == "pending" && x.Season <= c.Season.Year).ToList())
        {
            var p = HumanTeam.Roster.FirstOrDefault(x => x.Id == pl.PlayerId);
            if (pl.ProgramId != HumanTeam.Id || p == null || pl.Season < c.Season.Year) { pl.Status = "lapsed"; continue; }
            var (fit, g, starts, mpg, held) = PromiseSoFar(p);
            if (fit < 6)
            {
                if (Today < due.AddDays(31)) continue;
                pl.Status = "lapsed";
                Post($"Promise on hold: {p.Name}", $"{p.Name} has been fit for only {fit} game{(fit == 1 ? "" : "s")} this season, so he doesn't hold your promise of a starting role against you.", "Squad");
                continue;
            }
            if (held)
            {
                pl.Status = "kept";
                p.Morale = Math.Min(100, p.Morale + 8);
                People.PeopleEngine.Boost(p, 10, Today.AddDays(56), "Trusts you after a kept promise", Today);
                Post($"Promise kept: {p.Name}", $"You promised {p.Name} a starting role as a freshman, and he has it: {starts} start{(starts == 1 ? "" : "s")} in the {fit} games he was fit for, {mpg:0} minutes a game. He trusts you.", "Squad");
            }
            else
            {
                pl.Status = "broken";
                p.Morale = Math.Max(0, p.Morale - 20); p.DistrustUntil = Today.AddDays(90);
                c.BrokenWordUntil = Today.AddDays(365);
                Post($"Promise broken: {p.Name}", $"You promised {p.Name} a starting role as a freshman. He was fit for {fit} games, played in {g} and started {starts}{(g == 0 ? "" : $", {mpg:0} minutes a game over all of them")}, and he feels lied to. "
                    + $"The recruiting trail has heard too: until {c.BrokenWordUntil:MMMM d, yyyy} your appeal is {CollegeWorld.BrokenWordPenalty:0} lower with every prospect, and your promises won't sway anyone.", "Squad");
            }
        }
    }

    /// <summary>H990 (run 584): how a promised freshman's season stands: the games he was fit for, those he played and started, his minutes a game over all of them,
    /// and whether that is the starting role he was promised (half of them started, or <see cref="CollegeWorld.PromiseMpg"/> minutes over all of them).</summary>
    internal (int Fit, int Played, int Starts, double Mpg, bool Held) PromiseSoFar(Player p)
    {
        MyStats.TryGetValue(p.Id, out var st);
        // The day he was hurt he was there; until he is back he wasn't. An injury since the last game costs him none of these.
        bool Out(DateOnly d) => p.InjuryHistory.Any(x => x.Occurred < d && d < x.ReturnDate) || p.IsIneligible(d);
        int played = st?.Games ?? 0, starts = st?.Starts ?? 0;
        int fit = Math.Max(played, MyGames().Count(x => x.Played && !Out(x.Date)));
        // Review: a save from before v0.135.0 has no college starts for the games before it; judge on minutes alone then.
        bool startsKnown = HumanTeam.Roster.Any(x => MyStats.TryGetValue(x.Id, out var y) && y.Starts > 0);
        double mpg = fit == 0 ? 0 : (st?.Minutes ?? 0) / fit;
        return (fit, played, starts, mpg, fit > 0 && (startsKnown && starts * 2 >= fit || mpg >= CollegeWorld.PromiseMpg));
    }

    /// <summary>H990 (run 584): the freshmen promised a starting role who aren't getting it, from December until they are judged in January.</summary>
    internal List<Player> PromisesSlipping()
    {
        if (!TrailOpen || World.College is not { } c || Today < new DateOnly(c.Season.Year, 12, 1) || Today >= new DateOnly(c.Season.Year + 1, 3, 1)) return new();
        return c.Pledges.Where(x => x.Status == "pending" && x.Season == c.Season.Year && x.ProgramId == HumanTeam.Id)
            .Select(x => HumanTeam.Roster.FirstOrDefault(p => p.Id == x.PlayerId)).OfType<Player>()
            .Where(p => p.IsAvailable(Today) && PromiseSoFar(p) is { Fit: >= 4, Held: false }).ToList();
    }

    /// <summary>Monday: fade your effort, let the assistant spend last week's spare hours if he recruits for you, refill the hours.</summary>
    internal void WeeklyTrail()
    {
        if (!TrailOpen) return;
        if (TrailWorld!.NewTrailWeek(HumanTeam, Today, Delegated.Recruiting) is { } did) Delegated.LastRecruiting = did;
    }

    /// <summary>CS1 (run 125): a new college coach starts with the class's computer-made commitments back in the pool.</summary>
    internal void HandBackOnHire()
    {
        if (!TrailOpen) return;
        TrailWorld!.HandBackCommitments(HumanTeam, Today);
        PostCoachNews();
    }

    /// <summary>K75 B (run 439, the news budget): National Signing Day carries the waiting recruiting losses and the world's
    /// headlines, as a results message would, so the day's story replaces the digest that would follow it.</summary>
    private string SigningDayWithDigest(string body)
    {
        // The next class's road calendar, which used to be a message of its own the next morning.
        if (TrailOpen) body += $"\n\nNext: the Class of {TrailWorld!.RecruitingClass(Today.AddDays(1))}.\n" + RoadCalendarText(TrailWorld!.RecruitingClass(Today.AddDays(1)));
        if (WeekRecruiting.Count > 0) body += "\n\n" + RecruitingLines();
        if (WorldDigest.Count > 0)
            body += $"\n\nAround the world ({WorldDigest.Count} {(WorldDigest.Count == 1 ? "story" : "stories")}):\n"
                + string.Join("\n", DigestInOrder().Select(d => $"• {d.Title}" + (d.Line.Length > 0 ? $": {d.Line}" : "")));
        WeekRecruiting.Clear();
        WorldDigest.Clear();
        LastDigest = Today;
        return body;
    }

    /// <summary>Commitments the coached program cares about become messages (to you, or a target going elsewhere).</summary>
    internal void PostCoachNews()
    {
        if (World.College is not { } c || c.CoachNews.Count == 0) return;
        // Recruiting news needs the trail; Selection Sunday (C4 part 1) comes to any college coach.
        // CS4 (run 129): targets who chose another school wait for Monday: they ride in the weekly results message, or
        // arrive together as one "Recruiting" message when there are no results that week (one message each was 15-20
        // messages per three seasons).
        foreach (var (title, body) in c.CoachNews)
        {
            // H888 (run 560): a waiting "he chose another school" goes once the same man has decided again: he flipped to you in the same
            // week, and Monday still told you he was lost.
            foreach (string decided in new[] { " flips to you", " commits to you", " picks ", " decommits" })
                if (title.IndexOf(decided, StringComparison.Ordinal) is > 0 and var at)
                {
                    WeekRecruiting.RemoveAll(k => k.Contains($" {title[..at]} (No. ", StringComparison.Ordinal));
                    // The world's digest may still hold his first choice too.
                    if (decided == " flips to you") WorldDigest.RemoveAll(d => d.Title.Contains($"-star {title[..at]} commits to ", StringComparison.Ordinal) && !d.Title.EndsWith($" commits to {HumanTeam.FullName}", StringComparison.Ordinal));
                    break;
                }
            if (title.StartsWith("Selection Sunday")) { if (Employed && InCollege) Post(title, body, "League"); }
            else if (!TrailOpen) { }
            else if (title.Contains(" picks ")) WeekRecruiting.Add(body);
            else if (title.StartsWith("National Signing Day")) Post(title, SigningDayWithDigest(body), "Roster");
            else Post(title, body, "Roster");
        }
        c.CoachNews.Clear();
    }
}
