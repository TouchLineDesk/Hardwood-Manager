using System.Globalization;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>One bar under the choice: what it is now, and what the picked side would make it. From and To are shares of the bar (0 to 1).</summary>
public sealed record ChoiceMeter(string Name, string Value, double From, double To, string Change, int Tone, string Tip)
{
    private static readonly IBrush Good = new ImmutableSolidColorBrush(Color.Parse("#34D399")), Bad = new ImmutableSolidColorBrush(Color.Parse("#F87171"));
    /// <summary>White while nothing moves, green when the change is good for you, red when it isn't.</summary>
    public IBrush Ink => Tone > 0 ? Good : Tone < 0 ? Bad : Brushes.White;
    public string Said => $"{Name}: {Value}{(Change.Length > 0 ? $", {Change}" : "")}";
}

/// <summary>Another bid or request that waits, as a small button over the choice.</summary>
public sealed record ChoiceChip(string Text, IRelayCommand Open);

/// <summary>Run 614 (`danny-inbox-decisions-jan2`, step 1): a bid for your player, or a request to borrow him, as one choice: KEEP on your
/// side, SELL or LOAN on theirs. Picking a side only shows what it would do; the gold button answers, by the session's own methods.</summary>
public sealed partial class ChoiceStory : ObservableObject
{
    public const string Keep = "keep", Go = "go";

    private readonly GameSession _s;
    private readonly SaleEffect? _sale;
    private readonly LoanEffect? _lent;
    private readonly bool _others;

    public IncomingBid? Bid { get; }
    public LoanOffer? Loan { get; }
    public Player Player { get; }
    public Team Mine { get; }
    public Team Theirs { get; }
    /// <summary>The club in one word ("Clippers"), or its whole name outside the top league where another club has the same one ("San Francisco United").</summary>
    public string Club { get; }
    public int? MessageId { get; }
    /// <summary>The day it was drawn: an answered choice is put away when the day moves on.</summary>
    public DateOnly Day { get; }

    public string GoWord => Loan == null ? "SELL" : "LOAN";
    public string KeepLine { get; }
    public string GoLine { get; }
    public string KeepTip { get; }
    public string GoTip { get; }
    public bool WantsAway { get; }
    /// <summary>Why the man can't go now, said before anything is pressed ("" when he can).</summary>
    public string Blocked { get; }
    public bool IsBlocked => Blocked.Length > 0 && !Answered;

    /// <summary>"Clippers bid for Hauser", and after the answer what came of it.</summary>
    [ObservableProperty] private string _head = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(LeftGap))] private string _left = "";
    public string LeftGap => Left.Length > 0 ? "   " : "";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsKeep)), NotifyPropertyChangedFor(nameof(IsGo)), NotifyPropertyChangedFor(nameof(KeepBrush)), NotifyPropertyChangedFor(nameof(GoBrush)),
     NotifyPropertyChangedFor(nameof(Label)), NotifyPropertyChangedFor(nameof(CanAct)), NotifyPropertyChangedFor(nameof(ActTip)), NotifyCanExecuteChangedFor(nameof(ActCommand))]
    private string _side = "";
    public bool IsKeep => Side == Keep;
    public bool IsGo => Side == Go;

    /// <summary>"SOLD", "KEPT" ...: only once the session has answered. A sale can still fail.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Answered)), NotifyPropertyChangedFor(nameof(IsBlocked)), NotifyPropertyChangedFor(nameof(Label)), NotifyPropertyChangedFor(nameof(CanAct)), NotifyPropertyChangedFor(nameof(ActTip)),
     NotifyCanExecuteChangedFor(nameof(ActCommand)), NotifyCanExecuteChangedFor(nameof(PickKeepCommand)), NotifyCanExecuteChangedFor(nameof(PickGoCommand))]
    private string _stamp = "";
    public bool Answered => Stamp.Length > 0;
    private bool Waiting => !Answered;

    [ObservableProperty] private IReadOnlyList<ChoiceMeter> _meters = Array.Empty<ChoiceMeter>();
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasChips))] private IReadOnlyList<ChoiceChip> _chips = Array.Empty<ChoiceChip>();

    public bool HasChips => Chips.Count > 0;

    private readonly IBrush _keepHot, _keepDim, _goHot, _goDim;
    public IBrush KeepBrush => Side == Go ? _keepDim : _keepHot;
    public IBrush GoBrush => Side == Keep ? _goDim : _goHot;
    public Color KeepColour { get; }
    public Color GoColour { get; }

    /// <summary>Set by the page: what the button does once it is answered ("Next", or back to the list).</summary>
    public Action? OnNext { get; set; }
    public Action? OnAnswered { get; set; }
    public Action? OnBack { get; set; }
    [RelayCommand] private void Back() => OnBack?.Invoke();
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Label))] private bool _more;

    public string Label => Answered ? More ? "Next" : "Back to Inbox" : Side switch
    {
        Keep => _others ? $"Turn down {Club}" : $"Keep {Player.LastName}",
        Go => Loan == null ? $"Sell {Player.LastName}" : $"Loan {Player.LastName}",
        _ => "Pick a side",
    };
    public bool CanAct => Answered || IsKeep || IsGo && Blocked.Length == 0;
    public string ActTip => Answered ? "" : Side.Length == 0 ? "Pick a side first: nothing happens until you press this button"
        : IsGo && Blocked.Length > 0 ? Blocked : IsGo && Loan == null ? "He talks terms with them next. If they can't agree, he stays." : "This is your answer";

    public ChoiceStory(GameSession s, IncomingBid bid) : this(s, bid.PlayerId, bid.FromTeamId)
    {
        Bid = bid;
        MessageId = s.LetterOf(bid)?.Id;
        _sale = s.IfSold(bid);
        _others = s.BidsToAnswer().Any(b => b != bid && b.PlayerId == bid.PlayerId);
        Head = $"{Club} bid for {Player.LastName}";
        Left = DaysLeft(bid.Expires.DayNumber - s.Today.DayNumber);
        WantsAway = bid.WantsToGo || Player.TradeRequested;
        Blocked = s.SaleBlocked() ?? "";
        var st = s.MyStats.GetValueOrDefault(Player.Id);
        int place = GameSession.PlaceIn(Mine, Player), years = Player.Contract?.Years ?? 0;
        KeepLine = st is { Games: > 0 } ? string.Create(CultureInfo.InvariantCulture, $"{st.Ppg:0.0} points, {st.Mpg:0} minutes") : $"Ability {Player.CurrentAbility}";
        GoLine = $"{Budgets.Money(bid.Fee)} offered";
        KeepTip = $"{Player.Name}, your {Loans.Best(place)} player by ability ({Player.CurrentAbility}). {Budgets.Wage(Player.Contract?.Salary ?? 0)} a year, {years} {(years == 1 ? "year" : "years")} left."
            + (WantsAway ? " He wants to go." : "") + (_others ? " Other clubs have bid for him too: this answers this one." : "");
        GoTip = $"{Theirs.FullName} offer {Budgets.Wage(bid.Fee)}. Your front office values him at about {Budgets.Wage(s.ValueOf(Player, s.MySalaryScale))}."
            + (bid.WageThere > 0 ? $" They'd pay him about {Budgets.Money(bid.WageThere)} a year." : "") + $"\nYour staff: {TransactionsViewModel.AdviceOn(s, bid)}";
        Measure();
    }

    public ChoiceStory(GameSession s, LoanOffer o) : this(s, o.PlayerId, o.BorrowerId)
    {
        Loan = o;
        MessageId = s.LetterOf(o)?.Id;
        _lent = s.IfLent(o);
        Head = $"{Club} want {Player.LastName} on loan";
        Left = DaysLeft(o.Expires.DayNumber - s.Today.DayNumber);
        WantsAway = Player.TradeRequested;
        Blocked = s.LoanBlocked(o) ?? "";
        var st = s.MyStats.GetValueOrDefault(Player.Id);
        int here = _lent?.PlaceHere ?? 1, there = _lent?.PlaceThere ?? 1;
        KeepLine = $"{Ordinal(here)} man" + (st is { Games: > 0 } ? string.Create(CultureInfo.InvariantCulture, $", {st.Mpg:0} minutes") : ", no minutes yet");
        GoLine = $"{Ordinal(there)} man there, he plays";
        KeepTip = $"{Player.Name}, ability {Player.CurrentAbility}, can reach {Player.PotentialAbility}. {Budgets.Wage(Player.Contract?.Salary ?? 0)} a year, all of it yours to pay.";
        GoTip = $"{Theirs.FullName} pay {Budgets.Wage(o.BorrowerPays)} a year of his wage for the games left. He comes back when the season ends, or sooner if you recall him, from {s.Today.AddDays(Loans.RecallAfterDays).ToString("MMM d", CultureInfo.InvariantCulture)}.";
        Measure();
    }

    private ChoiceStory(GameSession s, int player, int club)
    {
        _s = s; Day = s.Today; Mine = s.HumanTeam;
        Player = Mine.Roster.First(p => p.Id == player);
        Theirs = s.FindTeam(club)!;
        Club = ShortName(s, Theirs);
        KeepLine = GoLine = KeepTip = GoTip = Blocked = "";
        (KeepColour, GoColour) = Sides(Mine.PrimaryColor, Mine.SecondaryColor, Theirs.PrimaryColor, Theirs.SecondaryColor);
        _keepHot = new ImmutableSolidColorBrush(KeepColour); _keepDim = new ImmutableSolidColorBrush(Dim(KeepColour, GoColour));
        _goHot = new ImmutableSolidColorBrush(GoColour); _goDim = new ImmutableSolidColorBrush(Dim(GoColour, KeepColour));
    }

    public static string ShortName(GameSession s, Team t) => s.League.Teams.Contains(t) ? t.Name : t.Name.Length == 0 || s.League.Teams.Concat(s.World.Clubs).Any(x => x != t && x.Name == t.Name) ? t.FullName : t.Name;
    private static string DaysLeft(int days) => days <= 0 ? "Last\u00a0day" : days == 1 ? "1\u00a0day\u00a0left" : $"{days}\u00a0days\u00a0left";
    private static string Ordinal(int n) => n % 100 is 11 or 12 or 13 ? $"{n}th" : (n % 10) switch { 1 => $"{n}st", 2 => $"{n}nd", 3 => $"{n}rd", _ => $"{n}th" };

    // ---- the two sides

    private static readonly Color Dark = Color.Parse("#0B0D12");
    private static Color Mix(Color a, Color b, double t) => Color.FromRgb((byte)Math.Round(a.R + (b.R - a.R) * t), (byte)Math.Round(a.G + (b.G - a.G) * t), (byte)Math.Round(a.B + (b.B - a.B) * t));
    /// <summary>The colour, darkened until white words read on it (4.5 to 1).</summary>
    private static Color Deep(Color c) { for (double t = 0; t < 1; t += 0.05) if (Mix(c, Dark, t) is var d && ThemeService.Contrast(Colors.White, d) >= 4.5) return d; return Dark; }
    /// <summary>The side that isn't picked, in shade: still told apart from the one that is.</summary>
    public static Color Dim(Color c, Color other) => Apart(Mix(c, Dark, 0.5), other) >= 30 ? Mix(c, Dark, 0.5) : Mix(c, Dark, 0.15) is var less && Apart(less, other) >= 30 ? less : Mix(c, Dark, 0.9);
    private static Color Parsed(string hex) => Color.TryParse(hex, out var c) ? Color.FromRgb(c.R, c.G, c.B) : Color.Parse("#1D3FA3");
    public static double Apart(Color a, Color b) => Math.Sqrt(Math.Pow(a.R - b.R, 2) + Math.Pow(a.G - b.G, 2) + Math.Pow(a.B - b.B, 2));
    /// <summary>How far apart two sides' colours have to be to be told apart.</summary>
    public const double LeastApart = 60;

    /// <summary>Your colour and theirs, white readable on both. Two clubs of one colour: theirs is its second colour, or else a darker or lighter shade.</summary>
    public static (Color Keep, Color Go) Sides(string mine, string mine2, string theirs, string theirs2)
    {
        var keep = Deep(Parsed(mine));
        var first = Deep(Parsed(theirs));
        foreach (var go in new[] { first, Deep(Parsed(theirs2)), Mix(first, Dark, 0.55), Mix(first, Colors.White, 0.25) })
            if (Apart(keep, go) >= LeastApart && ThemeService.Contrast(Colors.White, go) >= 4.5) return (keep, go);
        return (keep, Color.Parse("#4A5366"));
    }

    // ---- the bars

    partial void OnSideChanged(string value) => Measure();

    private void Measure()
    {
        bool go = IsGo;
        if (_sale is { } e)
        {
            Meters = new[]
            {
                Money("YOUR BANK", e.BankNow, go ? e.BankThen : e.BankNow, e.BankThen, "The club's bank balance. The fee is paid in full the day he leaves."),
                Money("WAGE ROOM", e.RoomNow, go ? e.RoomThen : e.RoomNow, e.RoomThen, "What is left of the wage budget for new deals, as on Transactions."),
                Best(e.BestNow, go ? e.BestThen : e.BestNow),
            };
        }
        else if (_lent is { } l)
        {
            long pays = go ? l.PaysThen : l.PaysNow; double top = Math.Max(1, l.PaysNow * 1.25);
            int place = go ? l.PlaceThere : l.PlaceHere, up = l.PlaceHere - l.PlaceThere;
            double At(int n) => Math.Clamp((16 - n) / 15.0, 0.04, 1);
            Meters = new[]
            {
                new ChoiceMeter("HIS WAGE YOU PAY", Budgets.Money(pays), l.PaysNow / top, pays / top, pays == l.PaysNow ? "" : $"{Budgets.Money(l.PaysNow - pays)} a year less", pays == l.PaysNow ? 0 : 1,
                    "Your part of his yearly wage. They pay theirs for the games left this season."),
                new ChoiceMeter("HIS PLACE IN THE TEAM", Ordinal(place), At(l.PlaceHere), At(place), !go ? "" : up == 0 ? $"the same at {Club}" : $"{Math.Abs(up)} {(Math.Abs(up) == 1 ? "place" : "places")} {(up > 0 ? "higher" : "lower")} at {Club}",
                    !go || up == 0 ? 0 : up > 0 ? 1 : -1, "By ability, 1st is the best man in the squad. A man high in the order plays more, and grows more."),
            };
        }
    }

    private static ChoiceMeter Money(string name, long now, long then, long sold, string tip)
    {
        double low = Math.Min(0, Math.Min(now, sold)), top = Math.Max(low + 1, Math.Max(now, sold) + 0.2 * Math.Max(Math.Abs(now), Math.Abs(sold)));   // one scale for both sides, and room for a debt
        double At(long x) => Math.Clamp((x - low) / (top - low), 0, 1);
        long by = then - now;
        return new(name, Budgets.Money(then), At(now), At(then), by == 0 ? "" : (by > 0 ? "+" : "−") + Budgets.Money(Math.Abs(by)), Math.Sign(by), tip);
    }

    private static ChoiceMeter Best(double now, double then)
    {
        // The bar covers 30 points of ability round where you stand, so one man's weight can be seen; the numbers are the real ones.
        double low = Math.Max(0, now - 20);
        double At(double x) => Math.Clamp((x - low) / 30, 0, 1);
        int a = (int)Math.Round(now, MidpointRounding.AwayFromZero), b = (int)Math.Round(then, MidpointRounding.AwayFromZero);
        double by = then - now;
        string change = Math.Abs(by) < 0.05 ? "" : (by > 0 ? "+" : "−") + (a == b ? Math.Abs(by).ToString("0.0", CultureInfo.InvariantCulture) : Math.Abs(b - a).ToString(CultureInfo.InvariantCulture)) + " ability";
        return new("YOUR BEST EIGHT", b.ToString(CultureInfo.InvariantCulture), At(now), At(then), change, change.Length == 0 ? 0 : Math.Sign(by), $"The average ability of your {GameSession.BestMen} best men. The bar shows 30 points of it.");
    }

    // ---- the answer

    [RelayCommand(CanExecute = nameof(Waiting))] private void PickKeep() => Side = Keep;
    [RelayCommand(CanExecute = nameof(Waiting))] private void PickGo() => Side = Go;

    private long _answeredAt;

    [RelayCommand(CanExecute = nameof(CanAct))]
    private void Act()
    {
        // The second half of a double click must not skip what came of it.
        if (Answered) { if (!Views.ChoiceView.Motion || Environment.TickCount64 - _answeredAt > 400) OnNext?.Invoke(); return; }
        string says, stamp;
        if (IsKeep)
        {
            string? after = null;
            if (Bid != null) after = _s.RejectBid(Bid); else _s.DeclineLoan(Loan!);
            says = after ?? (_others ? $"You turned down {Club}. Another bid for {Player.LastName} still stands." : $"{Player.LastName} stays with you.");
            stamp = _others ? "TURNED DOWN" : "KEPT";
        }
        else
        {
            says = Bid != null ? _s.AcceptBid(Bid) : _s.AcceptLoan(Loan!);
            bool left = !_s.HumanTeam.Roster.Contains(Player);
            // The stamp is what came back: he may not agree terms with them, and then he's still yours.
            stamp = left ? Bid != null ? "SOLD" : "ON LOAN" : "HE STAYS";
            if (!left) Side = Keep;
        }
        Head = says; Left = ""; Stamp = stamp;
        OnAnswered?.Invoke();
        _answeredAt = Environment.TickCount64;   // after the save, which the second click waits behind
    }
}
