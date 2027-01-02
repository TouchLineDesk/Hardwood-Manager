using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// K100 (run 558, critic #43): "He wants to go." You refuse, and he wants a word. Refusing (or ignoring) a bigger club's bid for a
/// star who wants to go opens one locker-room moment, at most one a window: promise he can go in the next window, give him a raise,
/// or say no. A "no" weighs on him until the next window is over, and lifts if the club goes up. A promise is judged by the next such
/// bid: sell and the room notices, refuse and he's furious. It uses the people system's own parts (<see cref="PendingDecision"/>,
/// <see cref="Promise"/>, a player's mood) and draws no random number.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>The moment's topic, and what each answer is (an answer that isn't possible isn't shown).</summary>
    public const string DeniedTopic = "denied-move";
    private const string AnswerPromise = "promise", AnswerRaise = "raise", AnswerNo = "no";

    /// <summary>The raise he's offered: half as much again, or what the wage budget has room for; under 15% isn't a raise.</summary>
    public const double RaiseShare = 1.5, SmallestRaise = 1.15;
    /// <summary>What the raise and a promise do for his mood, and what a promise kept does for the room.</summary>
    private const double RaiseLift = 10, PromiseLift = 6, WordKeptSpirit = 3;

    /// <summary>The last day of the window after this one: the summer's for a January bid, January's for a summer bid.</summary>
    private DateOnly NextWindowEnds(DateOnly bidDay) => bidDay.Month == 1 ? new DateOnly(bidDay.Year, 9, 30) : new DateOnly(bidDay.Year + 1, 1, 31);

    /// <summary>The promise you made a player that he can go when a bigger club next bids, or null.</summary>
    public Promise? MovePromise(Player p) => Promises.FirstOrDefault(x => x.PlayerId == p.Id && x.TeamId == HumanTeam.Id && x.Kind == Promise.Move);

    /// <summary>Whether the window you promised him is the one open now (review: a January promise is for the summer, so another bid
    /// that same January doesn't test it).</summary>
    private bool MovePromiseDue(Player p) => MovePromise(p)?.Until is { } until
        && (until.Month == 1 ? Today.Year == until.Year && Today.Month <= 2 : Phase == SessionPhase.Offseason);

    /// <summary>The wage a raise would put him on, or null when the wage budget has no room for one.</summary>
    public long? RaiseFor(Player p, long wageThere)
    {
        if (p.Contract is not { Salary: > 0 } c) return null;
        long wanted = Math.Min(wageThere, (long)(c.Salary * RaiseShare));
        long wage = Math.Min(wanted, c.Salary + Math.Max(0, Budgets.Room(HumanTeam))) / 1_000 * 1_000;
        return wage >= c.Salary * SmallestRaise ? wage : null;
    }

    /// <summary>How hard a "no" lands (5 to 14): more on an ambitious man, less on a loyal one.</summary>
    private double DeniedDip(Player p) => Math.Round(Math.Clamp(8 + (p.Hidden.Ambition - p.Hidden.Loyalty) / 2.5, 5, 14) * Coach.TalkMultiplier(false));

    /// <summary>Whether refusing a star's bid opens his moment (none left this window, or the club is going up and he with it).</summary>
    private bool DeniedMoveCounts => BiggerClubsCall && MyPromotion() == null && Fresh(DeniedTopic);

    /// <summary>The line a star bid's message ends his wish with: what your answer means to him.</summary>
    private string WantsToGoLine(Player p) => "He wants to go."
        + (MovePromiseDue(p) ? " You promised him he could." : DeniedMoveCounts ? " Turn it down and he'll want a word with you." : "");

    /// <summary>A bid that he wanted is off the table and he's still here. Returns what it led to, for the page, or null.</summary>
    private string? MoveDenied(IncomingBid bid, bool ignored)
    {
        if (!bid.WantsToGo || !Employed || HumanTeam.Roster.FirstOrDefault(x => x.Id == bid.PlayerId) is not { } p || FindTeam(bid.FromTeamId) is not { } club) return null;
        // Run 612: a man open to offers can have several such bids. While another one is on the table, he hasn't been denied anything.
        if (IncomingBids.Any(b => b != bid && b.PlayerId == p.Id && b.WantsToGo && b.Expires >= Today)) return null;
        if (MovePromise(p) is { } promise)
        {
            if (!MovePromiseDue(p)) return null;   // he has your word for the next window
            Promises.Remove(promise);
            p.Morale = Math.Max(0, p.Morale - 25);
            p.DistrustUntil = Today.AddDays(90);
            WeighOn(p, DeniedDip(p));
            Post($"Promise broken: {p.Name}", $"You promised {p.Name} he could go when a bigger club came for him. {Jobs.Board.Upper(club.TheFullName)} came, and you {(ignored ? "let the bid lapse" : "said no")}. "
                + "He's furious, and won't believe your promises for a while.", "Squad");
            return $"You broke your promise to {p.LastName}: he's furious.";
        }
        if (!DeniedMoveCounts) return null;

        bool january = Today.Month is 1 or 2;   // a January bid left alone lapses on February 1
        long wage = p.Contract?.Salary ?? 0;
        string next = january ? "in the summer" : "in January";
        var options = new List<DecisionOption>();
        // A deal that ends this summer needs no promise: he can leave then anyway. Nor does a man who no longer believes you.
        // Nor can a new promise take the place of one he is still waiting on (review).
        if (!(january && EndsThisSummer(p, HumanTeam)) && !(p.DistrustUntil is { } until && until > Today) && Promises.All(x => x.PlayerId != p.Id))
            options.Add(new() { Key = AnswerPromise, Label = $"Promise he can go {next}", Hint = $"His mood lifts. Refuse the next bigger club that bids for him {next} and he'll be furious" });
        long raise = RaiseFor(p, bid.WageThere) ?? 0;
        if (raise > 0)
            options.Add(new() { Key = AnswerRaise, Label = $"Give him a raise to {Budgets.Money(raise)}", Hint = $"His mood lifts. It costs {Budgets.Money(raise - wage)} a year more until his deal ends" });
        double dip = DeniedDip(p);
        options.Add(new() { Key = AnswerNo, Label = "\"We need you here\"", Hint = $"His mood drops by {dip:0} and stays down {(january ? "into the summer" : "until February")}{(HumanLeague is { } hl && UsaPyramid.IsPyramid(hl.Key) ? ", unless we go up" : "")}" });

        long more = Math.Max(0, bid.WageThere - wage);
        string text = Worded(DeniedTopic,
            $"{p.Name} is at your door. {Jobs.Board.Upper(club.TheFullName)} would have paid him {Budgets.Money(bid.WageThere)} a year. \"You cost me {Budgets.Money(more)} a year, coach. Why?\"",
            $"{p.Name} waited for everyone else to leave. \"{Jobs.Board.Upper(club.TheFullName)} wanted me, at {Budgets.Money(bid.WageThere)} a year. That's {Budgets.Money(more)} more than I make here. What do I get for staying?\"",
            $"{p.Name} heard it from his agent, not from you. \"{Budgets.Money(bid.WageThere)} a year from {club.TheFullName}, and you {(ignored ? "never even answered them" : "said no")}. Talk to me.\"");
        var d = Locker(DeniedTopic, $"{p.LastName} wants a word", text, options.Count - 1, options);
        d.PlayerIds.Add(p.Id);
        d.Amount = raise;
        Open(d);
        Media.LastLocker = Today;   // the weekly moment waits its turn
        if (Delegated.Media && HumanTeam.Staff.FirstOrDefault(x => x.Role == StaffRole.AssistantCoach) is { } asst)
        {
            // Your assistant never sells a man or spends the club's money for you: his answer is the last one.
            Resolve(d, d.SafeOption, auto: true, who: $"{asst.Name} answered");
            Delegated.LastMedia = $"{Today:MMM d}: {d.Title}: {Quoted(d.Options[d.Chosen!.Value].Label)}";
        }
        Post(d.Title, d.Open ? $"{d.Text}\nAnswer below, or let your assistant." : $"{d.Text}\n{d.Outcome}", "Squad");
        d.MessageId = Inbox[0].Id;
        return d.Open ? $"{p.LastName} wants a word: it's in your Inbox." : d.Outcome;
    }

    /// <summary>Why an answer can't be given any more (the room for the raise has gone since), or null.</summary>
    private string? DeniedAnswerBlocked(PendingDecision d, int option) =>
        d.Topic == DeniedTopic && d.Options[option].Key == AnswerRaise && HumanTeam.Roster.FirstOrDefault(x => x.Id == d.PlayerIds[0]) is { Contract: { } c }
        && d.Amount - c.Salary > Budgets.Room(HumanTeam) ? "The wage budget no longer has room for that raise. Pick another answer." : null;

    /// <summary>What an answer does (from <see cref="Resolve"/>). Returns the line for the outcome.</summary>
    private string AnswerDenied(PendingDecision d, int option, Player p)
    {
        switch (d.Options[option].Key)
        {
            case AnswerPromise:
                AirCleared(p);
                Promises.Add(new Promise { PlayerId = p.Id, TeamId = HumanTeam.Id, Made = Today, Kind = Promise.Move, Until = NextWindowEnds(DeniedDay(d)) });
                p.Morale = Math.Min(100, p.Morale + PromiseLift);
                return $"{p.LastName} nods. \"I'll hold you to that.\"";
            case AnswerRaise:
                AirCleared(p);
                p.Contract!.Salary = Math.Max(p.Contract.Salary, d.Amount);
                p.Morale = Math.Min(100, p.Morale + RaiseLift);
                PeopleEngine.Boost(p, RaiseLift, NextWindowEnds(DeniedDay(d)), "You gave him a raise to stay", Today);
                return $"{p.LastName} is on {Budgets.Money(p.Contract.Salary)} a year now, and he's happy to stay.";
            default:
                double dip = DeniedDip(p);
                p.Morale = Math.Max(0, p.Morale - dip);
                WeighOn(p, dip);
                if (p.Hidden.Ego >= 15) HumanTeam.Chemistry = Math.Max(0, HumanTeam.Chemistry - 3);
                return $"{p.LastName} walks out without a word." + (p.Hidden.Ego >= 15 ? " The locker room noticed." : "");
        }
    }

    /// <summary>The window the bid belonged to: the answer may come a week later, in February.</summary>
    private static DateOnly DeniedDay(PendingDecision d) => d.Created.Month == 2 ? new DateOnly(d.Created.Year, 1, 31) : d.Created;

    /// <summary>The refusal stays on his mind until the next window is over.</summary>
    private void WeighOn(Player p, double dip)
    {
        if (p.BoostReason == PeopleEngine.SouredReason && p.BoostUntil > Today) return;
        p.MoodBoost = -dip;
        p.BoostUntil = NextWindowEnds(Today.Month == 2 ? new DateOnly(Today.Year, 1, 31) : Today);
        p.BoostReason = PeopleEngine.DeniedReason;
    }

    /// <summary>An earlier refusal is off his mind (a raise, a promise, or the club going up).</summary>
    private static void AirCleared(Player p)
    {
        if (p.BoostReason != PeopleEngine.DeniedReason) return;
        p.MoodBoost = 0; p.BoostReason = null; p.BoostUntil = null;
    }

    /// <summary>Bids nobody answered: one he wanted is a "no" to him too.</summary>
    private void StarBidsLapsed(Func<IncomingBid, bool> lapsed)
    {
        var gone = IncomingBids.Where(lapsed).ToList();
        foreach (var b in gone) IncomingBids.Remove(b);
        // Run 612: one "no" a man, for the best of the bids he wanted, when several lapse on one day.
        foreach (var his in gone.GroupBy(b => b.PlayerId)) MoveDenied(his.OrderByDescending(b => b.WantsToGo).ThenByDescending(b => b.WageThere).First(), ignored: true);
    }

    /// <summary>Each day, and each step of the summer: a question about a man who has left lapses, one a week old gets your assistant's
    /// answer, and a club that has gone up has proved its point to the men it kept.</summary>
    private void DeniedMovesDay()
    {
        if (!Employed) return;
        bool up = MyPromotion() != null;
        foreach (var d in OpenDecisions.Where(d => d.Topic == DeniedTopic).ToList())
        {
            if (HumanTeam.Roster.All(p => p.Id != d.PlayerIds[0])) Lapse(d, "He isn't with the club any more, so there's nothing to answer.");
            else if (up) Lapse(d, "The club is going up, and he's going with it. Nothing more to say.");
            else if (d.Expires <= Today) { Resolve(d, d.SafeOption, auto: true); Media.AutoAnswered++; }
        }
        if (!up) return;
        foreach (var b in IncomingBids) b.WantsToGo = false;   // review: he's going up with the club; a bid left open all summer isn't a move denied
        var kept = HumanTeam.Roster.Where(p => p.BoostReason == PeopleEngine.DeniedReason || MovePromise(p) != null).OrderBy(p => p.Id).ToList();
        foreach (var p in kept)
        {
            if (MovePromise(p) is { } promise) Promises.Remove(promise);
            AirCleared(p);
            PeopleEngine.Boost(p, 6, new DateOnly(Today.Year, 12, 1), "You kept him, and you went up", Today);
            Post($"{p.Name}: \"You were right\"", $"You kept {p.Name} when a bigger club came for him, and now he's going up with you. He's glad he stayed.", "Squad");
        }

        static void Lapse(PendingDecision d, string why) { d.Chosen = d.SafeOption; d.Auto = true; d.Outcome = why; }
    }

    /// <summary>He's sold: a promise to let him go is kept, and the others saw it. Returns whether there was one.</summary>
    private bool MoveKept(Player p)
    {
        if (MovePromise(p) is not { } promise) return false;
        Promises.Remove(promise);
        Media.Spirit.Add(new SpiritEffect { TeamId = HumanTeam.Id, Amount = WordKeptSpirit, Until = Today.AddDays(28), Reason = $"You kept your word to {p.LastName}" });
        return true;
    }
}
