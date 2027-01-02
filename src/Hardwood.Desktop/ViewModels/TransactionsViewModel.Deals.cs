using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>One of a deal's three steps: the fee, his contract, he signs.</summary>
public sealed record DealStep(string Label, IBrush Bar, IBrush Fg)
{
    public static DealStep Done(string l) => new(l, Drawn.GreenBar, Drawn.Green);
    public static DealStep Now(string l) => new(l, Drawn.Gold, Drawn.Gold);
    public static DealStep Next(string l) => new(l, Drawn.Track, Drawn.Muted);
    public static DealStep No(string l) => new(l, Drawn.RedBar, Drawn.Red);
}

/// <summary>A check on the deal desk: tone 2 fine, 1 careful, 0 no.</summary>
public sealed record DealCheck(int Tone, string Head, string Text)
{
    public string Mark => Tone switch { 2 => "✓", 1 => "!", _ => "×" };
    public IBrush DotBg => Tone switch { 2 => Drawn.GreenBg, 1 => Drawn.AmberBg, _ => TargetRow.RedBg };
    public IBrush DotFg => Tone switch { 2 => Drawn.Green, 1 => Drawn.Amber, _ => Drawn.Red };
}

/// <summary>The deal desk for the picked player.</summary>
public sealed record DealDesk(TargetRow Row, string Sub, IReadOnlyList<DealStep> Steps, IReadOnlyList<DealCheck> Checks, bool HasBid, string ActText, string? Blocked, string Hint, bool Listed)
{
    public Player Player => Row.Player;
    public Team? Club => Row.Club;
    public bool CanAct => Blocked == null;
    public IBrush Edge => Blocked == null ? Drawn.Gold : Drawn.B("#5A2A2A");
    public string Why => Blocked ?? Hint;
    public IBrush WhyFg => Blocked == null ? Drawn.Muted : Drawn.Red;
    public string ListText => Listed ? "On your shortlist · remove" : "Add to shortlist";
}

/// <summary>One of your bids as a card (D54; as drawn since run 364).</summary>
public sealed class MyBidCard
{
    public required MyBid Bid { get; init; }
    public Player? Player { get; init; }
    public Team? Club { get; init; }
    public string Name => Bid.Player;
    public string Sub { get; init; } = "";
    public string Tag { get; init; } = "";
    public IBrush TagBg { get; init; } = Drawn.Track;
    public IBrush TagFg { get; init; } = Drawn.Grey;
    public IBrush Edge => Bid.Status == MyBidStatus.Signed ? Drawn.GreenBar : Bid.Open ? Drawn.GoldLine : Drawn.Line;
    public IReadOnlyList<DealStep> Steps { get; init; } = Array.Empty<DealStep>();
    public string Text { get; init; } = "";
    public string ActText { get; init; } = "";
    public bool HasAct => ActText.Length > 0;
    public string? Blocked { get; init; }
    public bool CanAct => Blocked == null;
    public required IRelayCommand Act { get; init; }
    public bool CanWalk { get; init; }
    public required IRelayCommand Walk { get; init; }
}

/// <summary>A bid for one of your players as a card.</summary>
public sealed class IncomingCard
{
    /// <summary>The bid, or null for a loan card (run 488).</summary>
    public IncomingBid? Bid { get; init; }
    /// <summary>Run 488 (L6): a loan offer or request shown on the same tab.</summary>
    public LoanOffer? Loan { get; init; }
    public required Player Player { get; init; }
    public required Team From { get; init; }
    public string Head => FromText + " " + Player.Name;
    public string FromText => Loan == null ? $"{From.FullName} bid {Budgets.Money(Bid!.Fee)} for"
        : Loan.ForYourPlayer ? $"Loan request: {From.FullName} ask to borrow" : $"Loan offer: {From.FullName} will lend you";
    public string Lapses => $"LAPSES {(Bid?.Expires ?? Loan!.Expires).ToString("MMM d").ToUpperInvariant()}";
    public IReadOnlyList<DrawnFact> Facts { get; init; } = Array.Empty<DrawnFact>();
    public string Advice { get; init; } = "";
    public string Foot { get; init; } = "";
    public string AcceptText => Loan == null ? $"Accept {Budgets.Money(Bid!.Fee)}" : Loan.ForYourPlayer ? "Lend him" : "Take him on loan";
    public required IRelayCommand Accept { get; init; }
    public required IRelayCommand Reject { get; init; }
}

/// <summary>Run 364: the deal desk, My bids and Bids for your players.</summary>
public sealed partial class TransactionsViewModel
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasDesk))] private DealDesk? _desk;
    public bool HasDesk => Desk != null;
    /// <summary>His contract is being talked about: the talks take the place of the checks.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowDeal))] private bool _talksOpen;
    public bool ShowDeal => !TalksOpen;
    [ObservableProperty] private string _dealReply = "";

    /// <summary>Your bid in $M.</summary>
    [ObservableProperty] private decimal? _bidFee;
    partial void OnBidFeeChanged(decimal? value) { if (!_starting) BuildDesk(); }
    private bool _starting;
    private long BidMoney => (long)Math.Round((BidFee ?? 0) * 100m) * 10_000;
    [ObservableProperty] private string _readText = "";
    [ObservableProperty] private IBrush _readFg = Drawn.Muted;
    // The range bar: the scouts' range and your bid, 0-1 along it.
    [ObservableProperty] private double _rangeLow, _rangeHigh, _bidMark;

    private void StartBid(TargetRow? r)
    {
        _starting = true;
        // A release clause is a price: start on it. Otherwise the bottom of the scouts' range.
        BidFee = r is { Free: false } ? r.OpeningBid / 1_000_000m : null;
        _starting = false;
    }

    /// <summary>The bid's step: smaller for small fees.</summary>
    public static decimal BidStep(decimal bid) => bid >= 20 ? 1m : bid >= 4 ? 0.5m : bid >= 1 ? 0.1m : bid >= 0.2m ? 0.05m : 0.01m;
    [RelayCommand] private void BidUp() { var v = BidFee ?? 0; var st = BidStep(v); BidFee = Math.Floor(v / st) * st + st; }
    [RelayCommand] private void BidDown() { var v = BidFee ?? 0; if (v <= 0) return; var st = BidStep(v - 0.001m); BidFee = Math.Max(0, Math.Ceiling(v / st) * st - st); }

    private void BuildDesk()
    {
        if (_selected is not { } r) { Desk = null; return; }
        var s = Session; var p = r.Player; var m = s.HumanTeam.Money;
        bool mine = p.TeamId == s.HumanTeam.Id;
        bool agreed = s.AgreedFees.TryGetValue(p.Id, out long fee);
        string club = r.Club?.Abbreviation ?? "";
        var checks = new List<DealCheck>();
        IReadOnlyList<DealStep> steps;
        string act, hint; string? blocked = null;
        bool listed = s.TransferTargets.Contains(p.Id);
        string sub = $"{r.Pos} · {r.Age} · {(mine ? s.HumanTeam.FullName : r.Club?.FullName ?? "Free agent")}"
            + (p.Contract is { } c ? $" · {Budgets.Money(c.Salary)} a year, {Drawn.Plural(Math.Max(1, c.Years), "year")} left" : "");
        if (mine)
        {
            DealReply = "";
            Desk = new(r, sub, new[] { DealStep.Done(r.Free ? "1 · NO FEE" : "1 · FEE ✓"), DealStep.Done("2 · CONTRACT ✓"), DealStep.Done("3 · SIGNED ✓") }, checks, false, "", "He's yours.", "", false);
            return;
        }
        long budget = s.TransferBudgetLeft(p);
        var w = s.WageFit(p);
        // H715 (run 528): the room the owner's rule uses for him: yours, plus a contender's one-off push while there is one.
        // The push is one pot for the fee and the wage (review): what this bid would take past the fee budget comes off it.
        long after = s.RoomAfterFee(p, r.Free || agreed ? 0 : BidMoney), push = after - w.Room, room = Math.Max(0, after);
        bool afterFee = w.Ask <= w.Room + push || w.FillsRoster;
        string roomTip = push > 0 ? $"{Budgets.Money(Math.Max(0, w.Room))} of wage room of your own; the owner stretches for one contender's upgrade a season. " : "";
        string? wages = s.WagesWontFit(p);
        string keeps = s.PresentDealNote(p) is { } held ? $" {held}" : "";   // H1043 (run L2)
        if (!r.Free && !agreed)
            checks.Add(new(r.AtClause || r.Stance!.Stance != TransferStance.WontSell ? 2 : 1, $"Their club: {r.StanceText}", r.StanceTip));
        if (!agreed) checks.Add(new(r.WontCome == null ? 2 : 0, $"Would he come? {r.Come}", r.ComeTip.TrimEnd('.') + "."));
        if (!r.Free && !agreed)
            checks.Add(BidMoney > budget ? new(0, "Fee over your transfer budget", $"You have {Budgets.Money(budget)} left for fees. The owner won't fund more.")
                : new(2, $"Fee fits: {Money2(BidMoney)} of your {Budgets.Money(budget)}", "Fees come from the owner's transfer budget."));
        checks.Add(wages != null ? new(0, $"Wages won't fit: he asks {Budgets.Money(w.Ask)} a year", (push > 0 ? $"The most the owner allows for him is {Budgets.Money(room)}, a contender's push included." : $"Your wage room is {Budgets.Money(room)}.") + " Sell or release someone first." + keeps)
            : w.FillsRoster && w.Fits && w.Ask > w.Room + push ? new(2, $"Wages fit: he asks {Budgets.Money(w.Ask)} a year", "Your roster is short: the owner covers a minimum deal that fills it.")
            : !afterFee && (w.Fits || w.Least > w.Room + push) ? new(w.Least <= w.Room + push ? 1 : 0, $"Wages won't fit after this fee: he asks {Budgets.Money(w.Ask)} a year", $"The owner's push pays for the fee and the wage together: this bid leaves {Budgets.Money(room)} for him.")
            : w.Fits ? new(2, $"Wages fit: he asks {Budgets.Money(w.Ask)} of {(push > 0 ? $"the {Budgets.Money(room)} the owner allows" : $"your {Budgets.Money(room)} room")}", roomTip + (r.Free ? "A free agent needs wage room only." : "His ask of your club, checked before you pay a fee.") + keeps)
            : new(1, $"Wages are tight: he asks {Budgets.Money(w.Ask)} a year", $"{(push > 0 ? "The owner allows" : "Your room is")} {Budgets.Money(room)}. Talks could bring him down to {Budgets.Money(w.Least)}." + keeps));
        checks.Add(new(r.Fit.Improves ? 2 : 1, $"Fits you? {r.Fit.Text}", "By ability against your squad as it is today."));

        if (agreed || r.Free)
        {
            steps = new[] { DealStep.Done(agreed ? $"1 · FEE {Budgets.Money(fee)} ✓" : "1 · NO FEE"), DealStep.Now("2 · HIS CONTRACT"), DealStep.Next("3 · SIGNS") };
            act = agreed ? "Fee agreed · open contract talks" : "Offer a contract";
            blocked = s.CannotTalk(p) ?? wages;
            hint = agreed ? (s.Phase == SessionPhase.Offseason ? "Agree his contract before the summer ends, or the deal falls through and no fee is paid." : "Agree his contract by Jan 31, or the deal falls through and no fee is paid.")
                : "You set the wage and years; he answers at once.";
        }
        else
        {
            steps = new[] { DealStep.Now($"1 · FEE WITH {club}"), DealStep.Next("2 · HIS CONTRACT"), DealStep.Next("3 · SIGNS") };
            act = $"Submit bid of {Money2(BidMoney)}";
            blocked = !s.WindowOpen ? s.WindowText
                : r.WontCome ?? (m.Embargo ? "The club is under a transfer embargo: free agents only." : null)
                ?? (BidMoney <= 0 ? "Enter a bid first." : BidMoney > budget ? "The fee is over your transfer budget." : wages);
            hint = "If they accept, you then offer him a contract." + (s.RosterFull ? " Your roster is full: you'll need to release or sell someone before he can sign." : "");
            var (text, tone) = TransferMarket.ScoutsRead(r.Fee, r.Clause, r.Stance!.Stance, BidMoney);
            ReadText = text; ReadFg = tone switch { 2 => Drawn.Green, 1 => Drawn.Amber, _ => Drawn.Red };
            double lo = r.Fee.Low * 0.5, hi = Math.Max(r.Fee.High * 1.4, lo + 1);
            double At(double v) => Math.Clamp((v - lo) / (hi - lo), 0, 1);
            RangeLow = At(r.Fee.Low); RangeHigh = At(r.Fee.High); BidMark = At(BidMoney);
        }
        Desk = new(r, sub, steps, checks, !r.Free && !agreed, act, blocked, hint, listed);
    }

    /// <summary>A bid to the $10K it's made in: "$3.25M", "$350K".</summary>
    internal static string Money2(long v) => v < 1_000_000 ? $"${v / 1e3:0}K" : $"${v / 1e6:0.00}M";

    [RelayCommand]
    private void Act()
    {
        if (_selected is not { } r || Desk is not { CanAct: true } d) return;
        if (d.HasBid) PlaceBid(); else OpenTalks(r.Player);
    }

    public void OpenTalks(Player p)
    {
        if (Session.CannotTalk(p) != null) return;
        Talk.Show(p);
        TalksOpen = true;
    }
    [RelayCommand] private void CloseTalks() { TalksOpen = false; _held = false; Talk.Show(null); Find(); }

    [RelayCommand]
    private void ToggleTarget()
    {
        if (_selected is not { } r) return;
        Session.ToggleTarget(r.Player);
        if (Filter == Shortlist) Find(); else BuildDesk();
    }

    private void PlaceBid()
    {
        if (_selected is not { } r) return;
        var p = r.Player;
        var reply = Session.Bid(p, BidMoney);
        _held = true;   // whatever he costs now, the answer is about him
        Update();
        DealReply = reply.Text;
        // H309 (run 381, review): a counter the owner won't fund isn't typed into the fee box for you.
        if (reply.Answer == BidAnswer.Countered && reply.Fee <= Session.TransferBudgetLeft(p)) BidFee = Math.Round((decimal)(reply.Fee / 1e6), 2);
        if (reply.Answer == BidAnswer.Accepted) OpenTalks(p);
        _held = true;
    }

    // ---- My bids ----
    public ObservableCollection<MyBidCard> MyBids { get; } = new();
    [ObservableProperty] private string _myBidsText = "";
    [ObservableProperty] private string _myBidsHead = "MY BIDS";
    public bool NoMyBids => MyBids.Count == 0;

    private void FillMyBids()
    {
        var s = Session;
        MyBids.Clear();
        var shown = s.BidsToShow();
        string by = s.Phase == SessionPhase.Offseason ? "before the summer ends" : "by Jan 31";
        foreach (var b in shown)
        {
            var bid = b; var p = s.BidPlayer(b); bool live = s.WindowOpen;
            string offer = Money2(b.Fee), counter = Money2(b.Counter), text, act = ""; string? blocked = null;
            var contract = DealStep.Next("2 · HIS CONTRACT"); var signs = DealStep.Next("3 · SIGNS");
            (string tag, IBrush bg, IBrush fg, DealStep[] steps) look;
            switch (b.Status)
            {
                case MyBidStatus.FeeAgreed:
                    look = ("FEE AGREED · NOW HIS CONTRACT", Drawn.AmberBg, Drawn.Amber, new[] { DealStep.Done($"1 · FEE {offer} ✓"), DealStep.Now("2 · HIS CONTRACT"), signs });
                    text = $"{b.Club} accepted." + (p != null ? $" He asks {Budgets.Money(s.PeekDemand(p).Wage)} a year; your wage room is {Budgets.Money(Math.Max(0, s.MyWageRoom))}." : "") + $" If he hasn't signed {by}, the deal falls through and no fee is paid.";
                    if (live) { act = "Open contract talks"; blocked = p == null ? "He has left the game world." : s.CannotTalk(p) ?? s.WagesWontFit(p); }
                    break;
                case MyBidStatus.Countered:
                    look = ($"COUNTERED: THEY WANT {counter}", Drawn.AmberBg, Drawn.Amber, new[] { DealStep.Now("1 · FEE"), contract, signs });
                    text = $"\"{b.Reaction}.\" {b.Club} would sell for {counter}.";
                    if (live)
                    {
                        act = $"Raise to {counter}";
                        long budget = s.TransferBudgetLeft(p);
                        blocked = b.Counter > budget ? $"You have {Budgets.Money(budget)} left for fees." : p == null ? "He has left the game world." : s.WontCome(p) ?? s.WagesWontFit(p);
                    }
                    break;
                case MyBidStatus.Signed:
                    look = ("✓ SIGNED", Drawn.GreenBg, Drawn.Green, new[] { DealStep.Done($"1 · FEE {offer} ✓"), DealStep.Done("2 · CONTRACT ✓"), DealStep.Done("3 · SIGNED ✓") });
                    text = $"{Budgets.Money(b.Wage)} a year for {Drawn.Plural(Math.Max(1, b.Years), "year")}.";
                    break;
                case MyBidStatus.Rejected:
                    look = ("REJECTED", TargetRow.RedBg, Drawn.Red, new[] { DealStep.No("1 · FEE ×"), contract, signs });
                    text = $"\"{b.Reaction}.\"";
                    if (live && p != null) act = "Bid again";
                    break;
                case MyBidStatus.TermsFailed:
                    look = ("FELL THROUGH: HIS CONTRACT", Drawn.Track, Drawn.Grey, new[] { DealStep.Done($"1 · FEE {offer} ✓"), DealStep.No("2 · CONTRACT ×"), signs });
                    text = b.Note + " No fee is paid.";
                    break;
                case MyBidStatus.Withdrawn:
                    look = ("YOU WALKED AWAY", Drawn.Track, Drawn.Grey, new[] { DealStep.No("1 · FEE ×"), contract, signs });
                    text = live ? $"You can bid again {by}." : "Nothing was agreed.";
                    if (live && p != null) act = "Bid again";
                    break;
                default:
                    look = ("FELL THROUGH", Drawn.Track, Drawn.Grey, new[] { DealStep.No("1 · FEE"), contract, signs });
                    text = b.Note;
                    break;
            }
            if (act.Length > 0 && blocked != null) text += $" Greyed out: {blocked}";
            MyBids.Add(new MyBidCard
            {
                Bid = b, Player = p, Club = s.FindTeam(b.ClubId), Sub = $"{b.Club} · {(b.Bids > 1 ? $"bid {b.Bids}: " : "bid ")}{offer} on {b.Answered:MMM d}",
                Tag = look.tag, TagBg = look.bg, TagFg = look.fg, Steps = look.steps, Text = text, ActText = act, Blocked = blocked,
                Act = new RelayCommand(() => ActOnBid(bid)), CanWalk = live && b.Status == MyBidStatus.Countered,
                Walk = new RelayCommand(() => { Session.WithdrawBid(bid); DealReply = ""; Update(); }),
            });
        }
        OnPropertyChanged(nameof(NoMyBids));
        int dropped = s.WindowBids().Count - shown.Count;
        MyBidsHead = shown.Count > 0 ? $"MY BIDS · {shown[0].Window.ToUpperInvariant()} WINDOW" : "MY BIDS";
        MyBidsText = shown.Count > 0 ? ""
            : dropped > 0 ? $"Your {Drawn.Plural(dropped, "settled bid")} this window dropped off a week after the answer."
            : s.WindowOpen ? "You haven't bid for anyone this window. Pick a player under Find players." : s.WindowText;
    }

    private void ActOnBid(MyBid bid)
    {
        var s = Session;
        if (s.BidPlayer(bid) is not { } p || _all.FirstOrDefault(r => r.Player == p) is not { } row) return;
        Tab = FindTab;
        Select(row);
        _held = true;
        if (bid.Status == MyBidStatus.FeeAgreed) OpenTalks(p);
        else if (bid.Status == MyBidStatus.Countered) { BidFee = Math.Round((decimal)(bid.Counter / 1e6), 2); if (Desk is { CanAct: true }) PlaceBid(); }
        PickedByYou?.Invoke();
    }

    // ---- Bids for your players ----
    public ObservableCollection<IncomingCard> Incoming { get; } = new();
    public bool NoIncoming => Incoming.Count == 0;
    [ObservableProperty] private string _incomingReply = "";
    [ObservableProperty] private string _incomingEmpty = "";

    private void FillIncoming()
    {
        var s = Session; var squad = Squad();
        Incoming.Clear();
        foreach (var b in s.OpenBids.ToList())
        {
            var p = s.HumanTeam.Roster.FirstOrDefault(x => x.Id == b.PlayerId);
            var from = s.FindTeam(b.FromTeamId);
            if (p == null || from == null) continue;
            var bid = b;
            long value = s.ValueOf(p, s.MySalaryScale);
            Incoming.Add(new IncomingCard
            {
                Bid = b, Player = p, From = from,
                Facts = new[]
                {
                    new DrawnFact("THEIR BID", Budgets.Money(b.Fee), b.Fee >= value ? Drawn.Green : Drawn.Amber), new DrawnFact("YOUR VALUE ON HIM", Budgets.Money(value), Drawn.Ink),
                    new DrawnFact("WAGES IT FREES", $"{Budgets.Money(p.Contract?.Salary ?? 0)} a year", Drawn.Green),
                },
                Advice = AdviceOn(s, b, squad),
                Foot = $"If you accept, he talks terms with {from.TheFullName}; if they can't agree, he stays. Leave it and it lapses on {b.Expires:MMM d}.",
                // H592 (run 456): greyed while the sale would leave the roster short; the advice line says why.
                Accept = new RelayCommand(() => { IncomingReply = Session.AcceptBid(bid); Update(); }, () => Session.SaleBlocked() == null),
                Reject = new RelayCommand(() => { var after = Session.RejectBid(bid); IncomingReply = $"You turned down {from.TheFullName}'s bid for {p.Name}.{(after == null ? "" : " " + after)}"; Update(); Shell.RefreshHeader(); }),
            });
        }
        FillLoans(squad);
        OnPropertyChanged(nameof(NoIncoming));
        IncomingEmpty = s.WindowOpen ? "No bids for your players right now. They come to your Inbox too." : s.WindowText;
    }

    /// <summary>Run 488 (L6): loan offers to you and requests for your players, as cards beside the bids.</summary>
    private void FillLoans(TransferFit squad)
    {
        var s = Session;
        foreach (var o in s.LoanOffers.ToList())
        {
            var parent = s.FindTeam(o.ParentId); var borrower = s.FindTeam(o.BorrowerId);
            var p = parent?.Roster.FirstOrDefault(x => x.Id == o.PlayerId);
            if (p == null || parent == null || borrower == null) continue;
            var offer = o;
            long wage = p.Contract?.Salary ?? 0;
            bool starts = o.ForYourPlayer && Enum.GetValues<Position>().Any(x => squad.StarterAt(x) == p);
            Incoming.Add(new IncomingCard
            {
                Loan = o, Player = p, From = o.ForYourPlayer ? borrower : parent,
                Facts = o.ForYourPlayer
                    ? new[] { new DrawnFact("THEY PAY", $"{Budgets.Money(o.BorrowerPays)} a year", Drawn.Green), new DrawnFact("HIS WAGE", Budgets.Money(wage), Drawn.Ink),
                              new DrawnFact("HE COMES BACK", "When the season ends", Drawn.Ink) }
                    : new[] { new DrawnFact("YOU PAY", $"{Budgets.Money(o.BorrowerPays)} a year · {Budgets.Money(s.LoanPaidNow(o))} now", Drawn.Amber), new DrawnFact("HIS WAGE", Budgets.Money(wage), Drawn.Ink),
                              new DrawnFact("ABILITY", $"CA {p.CurrentAbility} · {p.Age(s.Today)}", Drawn.Ink) },
                Advice = s.LoanBlocked(o) is { } blocked ? blocked
                    : o.ForYourPlayer ? starts ? "Think about it. He starts for you, and you'd be a man short for the run-in." : "Lend him. He doesn't start for you, and he'll play there."
                    : "Take him if he starts for you. He costs no fee, and he goes back when the season ends.",
                Foot = o.ForYourPlayer ? $"If you lend him, he plays for {borrower.TheFullName} until their season or yours is over; he can't be sold while he's away."
                    : $"If you take him, he plays for you until the season ends; you can't sell or release him. Leave it and it lapses on {o.Expires:MMM d}.",
                Accept = new RelayCommand(() => { IncomingReply = Session.AcceptLoan(offer); Update(); }, () => Session.LoanBlocked(offer) == null),
                Reject = new RelayCommand(() => { Session.DeclineLoan(offer); IncomingReply = offer.ForYourPlayer ? $"{p.Name} stays with you." : $"You turned down the loan of {p.Name}."; Update(); }),
            });
        }
    }

    /// <summary>The staff's advice on an open bid, here and on the Inbox's choice (run 614).</summary>
    public static string AdviceOn(GameSession s, IncomingBid b, TransferFit? squad = null)
    {
        if (s.SaleBlocked() is { } blocked) return "Reject. " + blocked;
        if (s.HumanTeam.Roster.FirstOrDefault(x => x.Id == b.PlayerId) is not { } p) return "";
        squad ??= TransferFit.Of(s);
        bool starts = Enum.GetValues<Position>().Any(x => squad.StarterAt(x) == p), atMinimum = s.HumanTeam.Roster.Count <= s.MyRosterMin;
        return s.UpForSale(p) ? SaleAdvice(b.Fee, s.OpenBids.Where(x => x.PlayerId == p.Id).Max(x => x.Fee), starts, s.NextAnswer(p) != null, atMinimum) : Advice(b.Fee, s.ValueOf(p, s.MySalaryScale), starts, atMinimum);
    }

    /// <summary>K78 (run 612): on a bid for a man you put up yourself. You've decided to sell, and every such bid is under his value.</summary>
    public static string SaleAdvice(long fee, long best, bool starts, bool moreToCome, bool atMinimum) =>
        fee < best ? "Take the better bid on the table, or keep him."
        : (starts ? "Your call. He starts for you, so have a man ready for his place." : "Accept. You put him up, and he doesn't start for you.") + (moreToCome ? " Another club may still come, but this bid can lapse first." : " No other club is expected.")
        + (atMinimum ? " Sign somebody too: you'd be below the league's minimum roster without him." : "");

    /// <summary>The staff's advice on a bid, from what it's worth and what he is to you.</summary>
    public static string Advice(long fee, long value, bool starts, bool atMinimum) =>
        atMinimum ? "Reject. You'd be below the league's minimum roster without him."
        : starts ? fee >= value * 1.5 ? "Think about it. It's far above his value, but he starts for you." : "Reject. He starts for you, and the fee doesn't buy another like him."
        : fee >= value ? "Accept. It's his value or better, and he doesn't start for you."
        : fee >= value * 0.9 ? "Your call. It's about his value, and he doesn't start for you." : "Reject. It's below his value.";
}
