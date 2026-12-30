using Hardwood.Core.College;

namespace Hardwood.Core.Season;

/// <summary>Run 392 (I1, `danny-invitationals-dec10`): the coached program's invitational bids, replies and fields.</summary>
public sealed partial class GameSession
{
    /// <summary>The college world when the coach runs a program (null otherwise).</summary>
    public CollegeWorld? InvitationalWorld => Employed && InCollege ? World.College : null;

    public int InvitationalSeasonNow => CollegeWorld.InvitationalSeason(Today);

    /// <summary>Sends a bid (see <see cref="CollegeWorld.PlaceBid"/>). Null when sent, else why not.</summary>
    public string? PlaceInvitationalBid(string key, BidOffer offer, bool replaceMain)
    {
        if (InvitationalWorld is not { } c) return "Only a college coach bids for invitationals.";
        return c.PlaceBid(HumanTeam, key, offer, replaceMain, Today, (int)Math.Round(Coach.Reputation));
    }

    /// <summary>I3: saves the event builder's spec (see <see cref="CollegeWorld.SaveHosted"/>). Null when saved, else why not.</summary>
    public string? SaveHostedEvent(HostedEvent spec) =>
        InvitationalWorld is { } c ? c.SaveHosted(HumanTeam.Id, spec, Today) : "Only a college coach hosts an invitational.";

    /// <summary>I3: the host accepts or turns down a bid for its own event.</summary>
    public string? AnswerHostedBid(int programId, bool accept) =>
        InvitationalWorld is { } c ? c.AnswerOwnBid(programId, accept, Today) : "Only a college coach hosts an invitational.";

    public string? WithdrawInvitationalBid(string key) =>
        InvitationalWorld is { } c ? c.WithdrawBid(HumanTeam, key, Today) : "Only a college coach bids for invitationals.";

    /// <summary>Each day (and over the summer's jump): the bidding-open note on Apr 16, the replies that fall due, and the
    /// fields on Aug 15. Each message posts once (the plan keeps what was told), so a reload can't repeat one.</summary>
    private void InvitationalDays(DateOnly from, DateOnly to)
    {
        if (InvitationalWorld is not { } c) return;
        int me = HumanTeam.Id;
        foreach (int season in new[] { from.Year, to.Year }.Distinct())
        {
            var open = CollegeWorld.BidsOpen(season);
            if (open < from || open > to) continue;
            c.Program(me)!.Money.Program.Schedule ??= new NonConferencePlan();
            var plan = c.PlanOf(me)!;
            if (plan.BidsOpenTold >= season) continue;
            plan.BidsOpenTold = season;
            c.SnapshotPrestige(season); // review: the organisers read this spring's prestige all summer
            Post("Invitational season is open",
                $"\"Bids are open until {CollegeWorld.BidsClose(season):MMM d}. One bracket event and one showcase game, plus a backup bracket bid. "
                + $"I'd like a trip that sells tickets, inside the {CollegeWorld.Money(c.TravelBudget(me))} travel budget.\" Fields are set on {CollegeWorld.FieldsSetOn(season):MMM d}. "
                + "See the Invitationals page.", "Board", open);
        }
        foreach (var (bid, e, on) in c.AnswerBids(me, to))
            Post(ReplyTitle(bid, e), ReplyBody(c, bid, e), "Board", on);
        foreach (int season in new[] { from.Year, to.Year }.Distinct())
        {
            var day = CollegeWorld.FieldsSetOn(season);
            if (day < from || day > to || c.PlanOf(me) is not { } plan || plan.FieldsTold >= season) continue;
            plan.FieldsTold = season;
            foreach (var (bid, e) in c.SettleWaitlist(me, season)) Post(ReplyTitle(bid, e), ReplyBody(c, bid, e), "Board", day);
            var mine = c.MyBids(me, season).Where(b => b.Status == BidStatus.Accepted).Select(b => CollegeWorld.EventOf(b.Event)!.Name).ToList();
            // Run 393: a kind you didn't bid for can put you in by the draw.
            var drawn = CollegeWorld.Catalog.Where(e => c.Field(e, season, day).Any(r => r.Mine && r.Status == BidStatus.Drawn)).Select(e => e.Name).ToList();
            var own = c.OwnEvent(season);
            if (own != null) mine.Insert(0, $"your own {own.Name}");
            // H1003 (run 586): an event that invites its field by name (the Crown Jewel Classic) took no bid and no draw, and the letter said "in no invitational".
            foreach (var e in CollegeWorld.Catalog.Where(e => e != own && !mine.Contains(e.Name) && !drawn.Contains(e.Name) && c.Field(e, season, day).Any(r => r is { Mine: true, Status: BidStatus.Accepted or BidStatus.Host })))
                mine.Add(e.Name);
            Post("The holiday fields are set",
                (mine.Count > 0 ? $"You're in: {string.Join(" and ", mine)}. " : "")
                + (drawn.Count > 0 ? $"The conference office's draw put you in the {string.Join(" and the ", drawn)}. " : "")
                + (mine.Count + drawn.Count == 0 ? "You're in no invitational this season, so your holiday dates are filled with non-conference games. " : "")
                + "Open places in every field went to the conference office's draw. The brackets and dates are on each event's page.", "Board", day);
        }
    }

    /// <summary>
    /// Run 393 (I2): the day the coached program plays its first game at an invitational, the event pays its appearance fee into
    /// the program fund (none for the host, or with the fee given up in the bid); travel and any donation came out of the travel
    /// budget. Posted once per event and season (the plan keeps what was paid, so a reload can't pay twice).
    /// </summary>
    private void InvitationalPayouts(CollegeWorld c)
    {
        if (InvitationalWorld == null || c.Program(HumanTeam.Id) is not { } prog) return;
        int me = HumanTeam.Id;
        var s = c.Season;
        // I3: the hosted event's books and standing, the day its last game is played.
        if (c.SettleHosted(s.Year) is { } settled && c.OwnEvent(s.Year) is { } own)
        {
            var (moved, m, fieldPart, crowdPart) = settled;
            var last = s.Games.Where(g => g.Event == own.Name).Max(g => g.Date);
            Post($"{own.Name}: the books",
                $"Gate {CollegeWorld.Money(m.Gate)} ({m.Crowd:N0} a night of {m.Seats:N0}), TV {CollegeWorld.Money(m.Tv)}"
                + (m.BuyIns > 0 ? $", buy-ins {CollegeWorld.Money(m.BuyIns)}" : "")
                + $"; fees {CollegeWorld.Money(m.Fees)} and the venue {CollegeWorld.Money(m.Venue)}. "
                + $"{(m.Net >= 0 ? $"{CollegeWorld.Money(m.Net)} into the program fund." : $"{CollegeWorld.Money(-m.Net)} out of the program fund.")} "
                + CollegeWorld.StandingWhy(moved, fieldPart, crowdPart), "Board", last);
        }
        foreach (var e in CollegeWorld.Catalog)
        {
            var first = s.Games.Where(g => g.Event == e.Name && (g.HomeId == me || g.AwayId == me)).OrderBy(g => g.Date).FirstOrDefault();
            if (first is not { Played: true }) continue;
            prog.Money.Program.Schedule ??= new NonConferencePlan();
            var plan = prog.Money.Program.Schedule;
            string tag = $"{s.Year}:{e.Key}";
            if (plan.Paid.Contains(tag)) continue;
            plan.Paid.Add(tag);
            var (fee, travel, donation) = c.PayoutOf(e, me, s.Year);
            ProgramBuilding.Ensure(prog, c.Prestige.GetValueOrDefault(me, 50));   // H923 (run 568): set up later, the books would lose the fee
            prog.Money.Program.Fund += fee;
            string body = c.HostOf(e) == me
                ? $"You host the {e.Name}: the gate is the athletic department's, and there's no appearance fee or travel."
                : $"{(fee > 0 ? $"The {e.Name} paid its {CollegeWorld.Money(fee)} appearance fee into the program fund." : "No appearance fee: you gave it up in your bid.")}"
                  + (travel > 0 ? $" The trip to {e.Where.Split(',')[0]} cost {CollegeWorld.Money(travel)} of the travel budget."
                     : e.Travel > 0 ? " The draw placed you, so the event covered the trip." : " The event paid travel and the hotel.")
                  + (donation > 0 ? $" {CollegeWorld.Money(donation)} went to the cause." : "");
            Post($"{e.Name}: the payout", body, "Board", first.Date);
        }
    }

    private static string ReplyTitle(InvitationalBid b, InvitationalEvent e) => b.Status switch
    {
        BidStatus.Accepted => $"{e.Name}: you're in the field",
        BidStatus.Waitlist => $"{e.Name}: you're on the waitlist",
        _ => $"{e.Name}: not this year",
    };

    private string ReplyBody(CollegeWorld c, InvitationalBid b, InvitationalEvent e)
    {
        string head = b.Status switch
        {
            BidStatus.Accepted => $"\"We'd love to have the {HumanTeam.Name} in {e.Where} ({e.When}).\"",
            BidStatus.Waitlist => $"\"You're on our list for {e.Where}. If places stay open, we'll call on {CollegeWorld.FieldsSetOn(b.Season):MMM d}.\"",
            _ => "\"Thanks for the bid. Not this year.\"",
        };
        string why = $" Why: {b.Reason}.";
        string next = b.Status switch
        {
            BidStatus.Accepted when e.IsBracket && c.MyBids(HumanTeam.Id, b.Season).Any(x => x.Backup && x.Status == BidStatus.Withdrawn && x.Reason.StartsWith("Not needed"))
                => " Your backup bracket bid has been withdrawn.",
            BidStatus.TurnedDown when e.IsBracket && c.MyBids(HumanTeam.Id, b.Season).FirstOrDefault(x => x.Status == BidStatus.Pending && x.Event != b.Event && CollegeWorld.EventOf(x.Event)!.IsBracket) is { } q
                => $" Your backup bid to the {CollegeWorld.EventOf(q.Event)!.Name} has gone out; a reply is due {q.ReplyOn:MMM d}.",
            BidStatus.TurnedDown => $" Your {(e.IsBracket ? "bracket" : "showcase")} slot is open again; {CollegeWorld.Money(CostOf(e, b))} stays in the travel budget.",
            _ => "",
        };
        return head + why + next;

        static long CostOf(InvitationalEvent e, InvitationalBid b) => CollegeWorld.CostOf(e, b.Offer);
    }
}
