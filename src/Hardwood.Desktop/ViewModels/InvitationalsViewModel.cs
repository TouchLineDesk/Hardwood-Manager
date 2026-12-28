using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 392: a tile across the top of the hub and the event page.</summary>
public sealed record InvTile(string Label, string Value, string Sub, IBrush SubFg, IBrush Edge);

/// <summary>Run 392: an entry rule line (MET / SHORT / INFO / WAIT).</summary>
public sealed record InvRule(string Text, string Tag)
{
    public IBrush Bg => InvitationalsViewModel.TagBg(Tag);
    public IBrush Fg => InvitationalsViewModel.TagFg(Tag);
}

/// <summary>Run 392: a filter or view tab ("All · 10").</summary>
public sealed record InvTab(string Label, bool On, bool Enabled, string Tip, IRelayCommand Go)
{
    public IBrush Edge => On ? InvitationalsViewModel.Gold : Brushes.Transparent;
    public IBrush Fg => On ? InvitationalsViewModel.Ink : InvitationalsViewModel.Muted;
    public IBrush ChipBg => On ? InvitationalsViewModel.GoldDim : InvitationalsViewModel.Chip;
    public IBrush ChipFg => On ? InvitationalsViewModel.GoldInk : InvitationalsViewModel.Soft;
    public IBrush ChipLine => On ? InvitationalsViewModel.Gold : InvitationalsViewModel.Line;
}

/// <summary>Run 392: an event card on the hub.</summary>
public sealed record InvCard(InvitationalEvent Event, string When, IReadOnlyList<string> Entry, IReadOnlyList<InvRule> Rules, string SpotsText, string BidsText,
                             double Fill, string Status, IBrush StatusFg, IBrush Border, bool CanBid, double Fade, IRelayCommand Details, IRelayCommand Bid)
{
    public string Name => Event.Name;
    public string Kind => Event.KindText;
    public IBrush KindBg => Event.IsBracket ? InvitationalsViewModel.B("#1C2A40") : InvitationalsViewModel.B("#2A2140");
    public IBrush KindFg => Event.IsBracket ? InvitationalsViewModel.B("#9CC3FF") : InvitationalsViewModel.B("#CDB8FF");
}

/// <summary>Run 392: a slot of "Your slate".</summary>
public sealed record InvSlate(string Slot, string Name, string State, IBrush Fg);

/// <summary>Run 392: a step of "How bidding works".</summary>
public sealed record InvStep(string N, string T, string D, bool First)
{
    public IBrush Bg => First ? InvitationalsViewModel.Gold : InvitationalsViewModel.Line;
    public IBrush Fg => First ? InvitationalsViewModel.GoldInk : InvitationalsViewModel.Ink;
}

/// <summary>Run 392: a row of an event's Field &amp; bids table.</summary>
public sealed record InvFieldRow(Team Team, string Name, string Conf, string Prestige, string Region, string Status, IBrush SBg, IBrush SFg, string Why,
                                 IBrush Edge, IBrush RowBg, bool Mine)
{
    /// <summary>I3: on your own event's page, a bid waiting for your answer (Accept / Turn down).</summary>
    public bool CanAnswer { get; init; }
    public IRelayCommand? Accept { get; init; }
    public IRelayCommand? Decline { get; init; }
}

/// <summary>Run 393 (I2): a round of an event's bracket (or a showcase's card), with its games.</summary>
public sealed record InvRound(string Title, string When, IReadOnlyList<InvGame> Games);

/// <summary>Run 393: one game on the Bracket &amp; schedule tab (top = the home side as booked; a winner in bold).</summary>
public sealed record InvGame(string Top, string TopScore, string Bottom, string BottomScore, bool TopWon, bool BottomWon, bool Mine)
{
    public FontWeight TopWeight => TopWon ? FontWeight.ExtraBold : FontWeight.Normal;
    public FontWeight BottomWeight => BottomWon ? FontWeight.ExtraBold : FontWeight.Normal;
    public IBrush TopFg => BottomWon ? InvitationalsViewModel.Muted : InvitationalsViewModel.Ink;
    public IBrush BottomFg => TopWon ? InvitationalsViewModel.Muted : InvitationalsViewModel.Ink;
    public IBrush Edge => Mine ? InvitationalsViewModel.Gold : InvitationalsViewModel.Line;
}

/// <summary>Run 393: a season on the Past champions tab.</summary>
public sealed record InvPast(string Season, string Champion, string Line, bool Mine)
{
    public IBrush Edge => Mine ? InvitationalsViewModel.Gold : Brushes.Transparent;
    public IBrush RowBg => Mine ? InvitationalsViewModel.B("#1D1F20") : Brushes.Transparent;
}

/// <summary>Run 393: a line of the Rules tab.</summary>
public sealed record InvRuleRow(string Label, string Text);

/// <summary>Run 392: a choice in the bid dialog (slot or offer).</summary>
public sealed record InvChoice(string T, string D, string Cost, bool On, IRelayCommand Go)
{
    public IBrush Border => On ? InvitationalsViewModel.Gold : InvitationalsViewModel.Line;
    public IBrush Bg => On ? InvitationalsViewModel.GoldDim : InvitationalsViewModel.Chip;
    public IBrush Dot => On ? InvitationalsViewModel.Gold : Brushes.Transparent;
    public IBrush Ring => On ? InvitationalsViewModel.Gold : InvitationalsViewModel.B("#5B6476");
}

/// <summary>
/// Run 392 (I1, `danny-invitationals-dec10`; Danny's approved mock-up https://claude.ai/artifact/BakmzxzYvqDkNWtEHne48f, 'Invitationals',
/// 'Event' and 'Bid'): a college coach's invitationals, as drawn, on real data. The hub (tiles, filters, the ten event cards, your
/// slate, the AD, how bidding works, the host-your-own unlock), an event's page (Field &amp; bids; the bracket, past champions and
/// rules come when the events are played, I2) and the bid dialog (entry rules, the bracket slot, the offer, chances and the AD).
/// </summary>
public sealed partial class InvitationalsViewModel : PageViewModel
{
    public InvitationalsViewModel(MainViewModel shell) : base(shell) { Controls.InvitationalCrest.LogoFolder = LogoFolder; }
    public override string Title => "Invitationals";

    internal static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));
    internal static readonly IBrush Gold = B("#C9A24A"), GoldDim = B("#2A2414"), GoldInk = B("#F0C56A"), Ink = B("#E8EBF0"), Muted = B("#9AA3B2"),
        Soft = B("#C8CDD6"), Chip = B("#1D222C"), Line = B("#2C3340"), Good = B("#7FDCA0"), Warn = B("#F0C56A"), Bad = B("#F3A0A0"), Blue = B("#9CC3FF"),
        Purple = B("#CDB8FF"), Card = B("#262C38"), Dim = B("#6B7383");

    internal static IBrush TagBg(string tag) => tag switch { "MET" => B("#1E3A2A"), "SHORT" => B("#3A1F1F"), "WAIT" => B("#3A2E14"), _ => B("#1C2A40") };
    internal static IBrush TagFg(string tag) => tag switch { "MET" => Good, "SHORT" => Bad, "WAIT" => Warn, _ => Blue };

    [ObservableProperty] private bool _isOpen;
    [ObservableProperty] private string _closedText = "";
    [ObservableProperty] private string _statusLine = "";
    [ObservableProperty] private IReadOnlyList<InvTile> _tiles = Array.Empty<InvTile>();
    [ObservableProperty] private IReadOnlyList<InvTab> _filters = Array.Empty<InvTab>();
    [ObservableProperty] private IReadOnlyList<InvCard> _cards = Array.Empty<InvCard>();
    [ObservableProperty] private IReadOnlyList<InvSlate> _slate = Array.Empty<InvSlate>();
    [ObservableProperty] private string _adLine = "";
    [ObservableProperty] private string _cardsEmpty = "";
    [ObservableProperty] private string _message = "";
    /// <summary>Review (run 393): set only for a season begun on an older build (its old holiday events are played).</summary>
    [ObservableProperty] private string _playNote = "";
    [ObservableProperty] private string _hostPrestige = "";
    [ObservableProperty] private string _hostFund = "";
    [ObservableProperty] private double _hostPrestigeFill;
    [ObservableProperty] private double _hostFundFill;
    public IReadOnlyList<InvStep> Steps { get; } = new[]
    {
        new InvStep("1", "Bid", "Meet an event's entry rules and send a bid.", true),
        new InvStep("2", "Wait 7–14 days", "Other programs bid too. The event picks its field.", false),
        new InvStep("3", "Hear back", "Accepted, waitlisted or turned down, in your inbox.", false),
        new InvStep("4", "Aug 15", "Open places go to the conference office's draw.", false),
    };

    private string _filter = "All";

    // The event page.
    [ObservableProperty] private bool _showEvent;
    public bool ShowHub => !ShowEvent;
    partial void OnShowEventChanged(bool value) => OnPropertyChanged(nameof(ShowHub));
    [ObservableProperty] private InvitationalEvent? _event;
    [ObservableProperty] private string _eventKicker = "";
    [ObservableProperty] private string _eventLine = "";
    [ObservableProperty] private string _myBidText = "";
    [ObservableProperty] private IBrush _myBidBg = Brushes.Transparent;
    [ObservableProperty] private IBrush _myBidFg = Brushes.Transparent;
    [ObservableProperty] private bool _canChangeBid;
    [ObservableProperty] private string _changeBidText = "";
    [ObservableProperty] private IReadOnlyList<InvTile> _eventTiles = Array.Empty<InvTile>();
    [ObservableProperty] private IReadOnlyList<InvTab> _eventTabs = Array.Empty<InvTab>();
    [ObservableProperty] private IReadOnlyList<InvTab> _fieldChips = Array.Empty<InvTab>();
    [ObservableProperty] private IReadOnlyList<InvFieldRow> _fieldRows = Array.Empty<InvFieldRow>();
    [ObservableProperty] private string _fieldEmpty = "";
    private string _fieldFilter = "All";
    // Run 393 (I2): the event page's other tabs.
    private string _eventTab = "Field & bids";
    [ObservableProperty] private bool _showFieldTab = true;
    [ObservableProperty] private bool _showBracketTab;
    [ObservableProperty] private bool _showPastTab;
    [ObservableProperty] private bool _showRulesTab;
    [ObservableProperty] private string _bracketNote = "";
    [ObservableProperty] private IReadOnlyList<InvRound> _rounds = Array.Empty<InvRound>();
    [ObservableProperty] private string _pastHeader = "CHAMPION";
    [ObservableProperty] private IReadOnlyList<InvPast> _pastRows = Array.Empty<InvPast>();
    [ObservableProperty] private string _pastEmpty = "";
    [ObservableProperty] private IReadOnlyList<InvRuleRow> _ruleRows = Array.Empty<InvRuleRow>();

    /// <summary>Run 393: shows one of the event page's tabs (tests press the tab's button or call this).</summary>
    public void ShowTab(string name) { _eventTab = name; if (Event != null) BuildEvent(Event); }

    // The bid dialog.
    [ObservableProperty] private bool _showBid;
    [ObservableProperty] private InvitationalEvent? _bidEvent;
    [ObservableProperty] private string _bidKicker = "";
    [ObservableProperty] private IReadOnlyList<InvRule> _bidRules = Array.Empty<InvRule>();
    [ObservableProperty] private bool _hasSlotChoice;
    [ObservableProperty] private string _slotLine = "";
    [ObservableProperty] private IReadOnlyList<InvChoice> _slots = Array.Empty<InvChoice>();
    [ObservableProperty] private IReadOnlyList<InvChoice> _offers = Array.Empty<InvChoice>();
    [ObservableProperty] private int _chancePct;
    [ObservableProperty] private string _chanceWord = "";
    [ObservableProperty] private IBrush _chanceFg = Brushes.Transparent;
    [ObservableProperty] private string _chanceLine = "";
    [ObservableProperty] private string _bidAdLine = "";
    [ObservableProperty] private string _budgetLine = "";
    [ObservableProperty] private IBrush _budgetFg = Brushes.Transparent;
    [ObservableProperty] private string _sendText = "Send bid";
    [ObservableProperty] private bool _canSend;
    [ObservableProperty] private string _sendTip = "";
    private BidOffer _offer = BidOffer.Standard;
    private bool _replace;

    private CollegeWorld? C => Session.InvitationalWorld;
    private int Me => Session.HumanTeam.Id;
    private int Season => Session.InvitationalSeasonNow;
    private int Rep => (int)Math.Round(Session.Coach.Reputation);

    public override void Refresh()
    {
        IsOpen = C != null;
        ClosedText = IsOpen ? "" : "Invitationals are for a college coach with a program.";
        if (C is not { } c) { Cards = Array.Empty<InvCard>(); ShowEvent = false; ShowBid = false; return; }
        var today = Session.Today;
        int season = Season;
        bool open = CollegeWorld.BiddingOpen(today);
        bool set = today >= CollegeWorld.FieldsSetOn(season);
        StatusLine = open ? $"{season}-{(season + 1) % 100:00} · bidding open · closes {CollegeWorld.BidsClose(season):MMM d} · fields set {CollegeWorld.FieldsSetOn(season):MMM d}"
            : set ? $"{season}-{(season + 1) % 100:00} · fields set {CollegeWorld.FieldsSetOn(season):MMM d} · bidding for {season + 1}-{(season + 2) % 100:00} opens {CollegeWorld.BidsOpen(season + 1):MMM d}"
            : $"{season}-{(season + 1) % 100:00} · bidding closed {CollegeWorld.BidsClose(season):MMM d} · fields set {CollegeWorld.FieldsSetOn(season):MMM d}";
        PlayNote = c.PlayedOldEvents(season) ? $"{season}-{(season + 1) % 100:00} was drawn by an older version of the game, with its own holiday events: these fields are played from {season + 1}-{(season + 2) % 100:00}." : "";
        var mine = c.MyBids(Me, season);
        long budget = c.TravelBudget(Me), committed = c.TravelCommitted(Me, season), left = budget - committed;
        double prestige = c.InvPrestige(Me);
        var events = c.EventsOf(season);
        var fields = events.ToDictionary(e => e.Key, e => c.Field(e, season, today));
        int wantMore = CollegeWorld.Catalog.Count(e => e.MinPrestige > prestige && !e.CarolinasOrPrestige || e.CarolinasOrPrestige && c.EntryBlock(e, Me) != null);
        var pending = mine.Where(b => b.Status == BidStatus.Pending).OrderBy(b => b.ReplyOn).ToList();
        var bracket = mine.Where(b => CollegeWorld.EventOf(b.Event)!.IsBracket && !b.Backup && b.Status is not BidStatus.TurnedDown).LastOrDefault()
                      ?? mine.Where(b => CollegeWorld.EventOf(b.Event)!.IsBracket && b.Status is BidStatus.Accepted or BidStatus.Pending).LastOrDefault();
        var backup = mine.FirstOrDefault(b => b.Backup && b.Status == BidStatus.Queued);
        var showcase = mine.Where(b => !CollegeWorld.EventOf(b.Event)!.IsBracket && b.Status is not BidStatus.TurnedDown).LastOrDefault();
        // H540 (run 400): a slot filled without a bid (you host, you're invited, the draw placed you) isn't "Open", and once
        // bidding has closed an empty slot is closed too, not open.
        var bracketTaken = bracket == null ? c.SlotTakenBy(Me, InvitationalKind.Bracket, season, fields) : null;
        var showcaseTaken = showcase == null ? c.SlotTakenBy(Me, InvitationalKind.Showcase, season, fields) : null;
        _takenKinds = new HashSet<InvitationalKind>();
        if (bracketTaken != null) _takenKinds.Add(InvitationalKind.Bracket);
        if (showcaseTaken != null) _takenKinds.Add(InvitationalKind.Showcase);
        string nextOpens = $"bidding opens {CollegeWorld.BidsOpen(season + 1):MMM d}", nextShort = $"Bidding opens {CollegeWorld.BidsOpen(season + 1):MMM d}";   // H554: the tile's two lines keep the date
        string EmptyValue() => open ? "Open" : "None";
        string EmptySub(string kind) => open ? $"No {kind} bid" : set ? nextShort : $"No {kind} bid · fields set {CollegeWorld.FieldsSetOn(season):MMM d}";
        Tiles = new[]
        {
            new InvTile("PRESTIGE", $"{prestige:0}", $"{CollegeWorld.PrestigeLetter(prestige)} · {(wantMore == 0 ? "every event's door is open" : $"{wantMore} event{(wantMore == 1 ? "" : "s")} want more")}", Muted, Muted),
            new InvTile("TRAVEL BUDGET", CollegeWorld.Money(budget), committed == 0 ? "Nothing spent on bids yet" : $"{CollegeWorld.Money(left)} left after your bids", committed == 0 ? Muted : Warn, Warn),
            new InvTile("BIDS OUT", pending.Count.ToString(), pending.Count == 0 ? (open ? "Nothing waiting" : "Bidding closed") : $"Next reply in {Days(pending[0].ReplyOn)}", pending.Count == 0 ? Muted : Warn, Gold),
            new InvTile("BRACKET SLOT", bracket != null ? SlotValue(bracket) : bracketTaken != null ? "In" : EmptyValue(),
                bracket != null ? Short(bracket) + (backup != null ? $", backup {CollegeWorld.EventOf(backup.Event)!.Name}" : "") : bracketTaken is { } bt ? $"{bt.Name} · {bt.How}" : EmptySub("bracket"), Blue, Blue),
            new InvTile("SHOWCASE SLOT", showcase != null ? SlotValue(showcase) : showcaseTaken != null ? "In" : EmptyValue(),
                showcase != null ? Short(showcase) : showcaseTaken is { } st ? $"{st.Name} · {st.How}" : EmptySub("showcase"), Purple, Purple),
        };
        string Short(InvitationalBid b) => CollegeWorld.EventOf(b.Event)!.Name.Replace(" Classic", "").Replace(" Invitational", "");

        var all = events.OrderByDescending(e => e.IsOwn).Select(e => CardOf(c, e, fields[e.Key], mine, left, open)).ToList();
        bool Keep(InvCard k, string f) => f switch
        {
            "Brackets" => k.Event.IsBracket, "Showcases" => !k.Event.IsBracket, "Can bid" => k.CanBid,
            "My bids" => mine.Any(b => b.Event == k.Event.Key), _ => true,
        };
        Filters = new[] { "All", "Brackets", "Showcases", "Can bid", "My bids" }
            .Select(f => new InvTab($"{f} · {all.Count(k => Keep(k, f))}", f == _filter, true, "", new RelayCommand(() => { _filter = f; Refresh(); }))).ToList();
        Cards = all.Where(k => Keep(k, _filter)).ToList();
        CardsEmpty = Cards.Count > 0 ? "" : _filter switch
        {
            "My bids" => open ? "No bids from you yet this season. Pick an event and press Place bid." : "No bids from you this season.",
            "Can bid" => open ? "Nothing you can bid for right now: see each card for why." : $"Bidding opens {CollegeWorld.BidsOpen(today < CollegeWorld.BidsOpen(today.Year) ? today.Year : today.Year + 1):MMM d}.",
            _ => "No events here.",
        };

        Slate = new[]
        {
            new InvSlate("BRACKET EVENT", bracket is { } br ? CollegeWorld.EventOf(br.Event)!.Name : bracketTaken is { } bt2 ? bt2.Name : EmptyValue(),
                bracket is { } b1 ? StateOf(b1) : bracketTaken is { } bt3 ? Cap(bt3.How) : open ? "Bid for one, or the draw places you" : set ? $"No bracket event this season · {nextOpens}" : $"The conference office's draw, {CollegeWorld.FieldsSetOn(season):MMM d}",
                bracket is { } b2 ? StateFg(b2) : bracketTaken != null ? Good : Muted),
            new InvSlate("BACKUP BRACKET", backup is { } bk ? CollegeWorld.EventOf(bk.Event)!.Name : "None", backup != null ? $"Goes out only if {CollegeWorld.EventOf(bracket?.Event ?? "")?.Name ?? "the first"} says no" : "Bid for a second bracket to add one", backup != null ? Blue : Muted),
            new InvSlate("SHOWCASE GAME", showcase is { } sh ? CollegeWorld.EventOf(sh.Event)!.Name : showcaseTaken is { } stk ? stk.Name : EmptyValue(),
                showcase is { } s1 ? StateOf(s1) : showcaseTaken is { } stk2 ? Cap(stk2.How) : open ? "One showcase bid at a time" : set ? $"No showcase this season · {nextOpens}" : "No showcase bid",
                showcase is { } s2 ? StateFg(s2) : showcaseTaken != null ? Good : Muted),
        };
        var pendingNames = mine.Where(b => b.Status is BidStatus.Pending or BidStatus.Accepted).Select(b => CollegeWorld.EventOf(b.Event)!).ToList();
        var dear = pendingNames.Where(e => e.Travel > 0).OrderByDescending(e => e.Travel).FirstOrDefault();
        AdLine = pendingNames.Count == 0
            ? (open ? $"\"Pick us a holiday trip that sells tickets, inside the {CollegeWorld.Money(budget)} travel budget.\"" : "\"The holiday trips are settled for this season.\"")
            : $"\"{string.Join(" and ", pendingNames.Select(e => e.Name.Replace(" Classic", "")))} suit us.{(dear != null ? $" {dear.Where.Split(',')[0]} takes {CollegeWorld.Money(dear.Travel)} of the {CollegeWorld.Money(budget)} travel budget." : "")}\"";
        var fund = ProgramBuilding.FundOf(c.Program(Me)!, c.Prestige.GetValueOrDefault(Me, 50));   // H923
        HostPrestige = $"{prestige:0} now";
        HostPrestigeFill = Math.Clamp(prestige / 70.0, 0, 1);
        HostFund = $"{CollegeWorld.Money(fund)} in the fund";
        HostFundFill = Math.Clamp(fund / 750_000.0, 0, 1);
        RefreshHostPanel(c);

        if (ShowEvent && Event != null) BuildEvent(Event);
        if (ShowBid && BidEvent != null) BuildBid(BidEvent);
        if (ShowBuilder) BuildBuilder();
    }

    private string Days(DateOnly d) { int n = d.DayNumber - Session.Today.DayNumber; return n <= 0 ? "today" : n == 1 ? "1 day" : $"{n} days"; }

    private HashSet<InvitationalKind> _takenKinds = new();
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    private static string SlotValue(InvitationalBid? b) => b == null ? "Open" : b.Status switch
    {
        BidStatus.Accepted => "In", BidStatus.Waitlist => "Waitlist", BidStatus.Pending => "Pending", BidStatus.Queued => "Queued", _ => "Open",
    };

    private string StateOf(InvitationalBid b) => b.Status switch
    {
        BidStatus.Pending => $"Bid sent {b.Sent:MMM d} · reply in {Days(b.ReplyOn)}",
        BidStatus.Accepted => $"In the field · {b.Reason}",
        BidStatus.Waitlist => $"Waitlisted · decided {CollegeWorld.FieldsSetOn(b.Season):MMM d}",
        BidStatus.TurnedDown => $"Turned down · {b.Reason}",
        BidStatus.Queued => "Goes out only if the first says no",
        _ => b.Reason,
    };

    private static IBrush StateFg(InvitationalBid b) => b.Status switch
    {
        BidStatus.Accepted => Good, BidStatus.TurnedDown => Bad, BidStatus.Queued or BidStatus.Waitlist => Blue, _ => Warn,
    };

    private InvCard CardOf(CollegeWorld c, InvitationalEvent e, List<FieldRow> field, List<InvitationalBid> mine, long left, bool open)
    {
        var my = mine.FirstOrDefault(b => b.Event == e.Key);
        var rules = c.EntryLines(e, Me, Rep, left + (my != null ? CollegeWorld.CostOf(e, my.Offer) : 0)).Take(3).Select(l => new InvRule(l.Text, l.Tag)).ToList();
        int placed = field.Count(r => r.Status is BidStatus.Accepted or BidStatus.Host or BidStatus.Drawn);
        int bids = field.Count(r => r.Status is not (BidStatus.Host or BidStatus.Drawn));
        string block = c.EntryBlock(e, Me, Rep, left) ?? "";
        bool sameKindBusy = mine.Any(b => CollegeWorld.EventOf(b.Event)!.Kind == e.Kind && b.Status == BidStatus.Accepted)
                            || !e.IsBracket && mine.Any(b => !CollegeWorld.EventOf(b.Event)!.IsBracket && b.Status is BidStatus.Pending or BidStatus.Waitlist);
        bool host = c.HostOf(e) == Me;
        sameKindBusy |= !host && !e.IsOwn && _takenKinds.Contains(e.Kind);   // H540: hosting or a draw fills the slot as a bid would
        int waiting = e.IsOwn ? field.Count(r => r.Status == BidStatus.Pending && r.Why == "Waiting for your answer") : 0;
        var (status, fg, border) = e.IsOwn ? (waiting > 0 ? $"Your event · {waiting} bid{(waiting == 1 ? "" : "s")} to answer" : "Your event", waiting > 0 ? Warn : Good, Gold)
            : my != null
            ? (my.Status switch
            {
                BidStatus.Pending => $"Bid sent · reply in {Days(my.ReplyOn)}",
                BidStatus.Queued => $"Backup bid · sent if the first says no",
                BidStatus.Accepted => "You're in the field",
                BidStatus.Waitlist => $"Waitlisted · decided {CollegeWorld.FieldsSetOn(my.Season):MMM d}",
                _ => $"Turned down · {my.Reason}",
            }, StateFg(my), my.Status == BidStatus.Queued ? B("#2C4466") : my.Status == BidStatus.TurnedDown ? Card : B("#6B5A2A"))
            : host ? ("You're the host: you're in", Good, B("#6B5A2A"))
            : e.InviteOnly ? (c.InvitedFour().Contains(Me) ? "Invited: you're in" : "Invite only · no bids", c.InvitedFour().Contains(Me) ? Good : Muted, Card)
            : !open ? ("Bidding closed", Muted, Card)
            : block.Length > 0 ? ("Not eligible yet", Bad, Card)
            : placed >= e.Size ? ("Field full", Muted, Card)
            : sameKindBusy ? (e.IsBracket ? "Bracket slot filled" : _takenKinds.Contains(e.Kind) ? "Showcase slot filled" : "Showcase bid already out", Muted, Card)
            : ("You can bid", Good, Card);
        bool canBid = my == null && !host && !e.InviteOnly && open && block.Length == 0 && placed < e.Size && !sameKindBusy;
        return new InvCard(e, $"{e.When} · {e.Where}", e.Entry, rules,
            e.InviteOnly ? $"{e.Size} invited" : $"{Math.Max(0, e.Size - placed)} of {e.Size} places open", e.InviteOnly ? "No bidding" : $"{bids} bid{(bids == 1 ? "" : "s")} in",
            Math.Clamp(placed / (double)e.Size, 0, 1), status, fg, border, canBid, e.InviteOnly && !c.InvitedFour().Contains(Me) ? 0.6 : 1,
            new RelayCommand(() => OpenEvent(e)), new RelayCommand(() => OpenBid(e)));
    }

    // ------------------------------------------------------------------------------------------
    // The event page.

    public void OpenEvent(InvitationalEvent e) { Event = e; _fieldFilter = "All"; _eventTab = "Field & bids"; ShowEvent = true; ShowBid = false; Message = ""; BuildEvent(e); }
    [RelayCommand] private void BackToHub() { ShowEvent = false; Event = null; Refresh(); }

    private void BuildEvent(InvitationalEvent e)
    {
        if (C is not { } c) return;
        var today = Session.Today;
        int season = Season;
        var field = c.Field(e, season, today);
        EventKicker = $"{e.When.ToUpperInvariant()} · {(e.IsBracket ? "BRACKET EVENT" : "SHOWCASE")}";
        EventLine = $"{e.Where} · {e.Size} teams · {(e.IsRoundRobin ? "everyone meets everyone, 3 games" : e.IsBracket ? (e.Size == 8 ? "3 games in 4 days" : "2 games") : "one game, a doubleheader card")}";
        var my = c.MyBids(Me, season).FirstOrDefault(b => b.Event == e.Key);
        (MyBidText, MyBidBg, MyBidFg) = my == null
            ? (c.HostOf(e) == Me ? ("You're the host", TagBg("MET"), Good) : ("No bid from you", Chip, Muted))
            : my.Status switch
            {
                BidStatus.Pending => ($"Your bid: pending · reply in {Days(my.ReplyOn)}", TagBg("WAIT"), Warn),
                BidStatus.Queued => ("Your backup bid: waiting on the first", TagBg("INFO"), Blue),
                BidStatus.Accepted => ("Your bid: accepted", TagBg("MET"), Good),
                BidStatus.Waitlist => ("Your bid: waitlisted", TagBg("INFO"), Blue),
                _ => ("Your bid: turned down", TagBg("SHORT"), Bad),
            };
        CanChangeBid = my is { Status: BidStatus.Pending or BidStatus.Queued or BidStatus.Waitlist } || my == null && Cards.Concat(AllCards()).Any(k => k.Event.Key == e.Key && k.CanBid);
        ChangeBidText = my == null ? "Place a bid" : "Withdraw bid";
        if (e.IsOwn) { (MyBidText, MyBidBg, MyBidFg) = ("Your event: you're the host", TagBg("MET"), Good); CanChangeBid = true; ChangeBidText = "Edit event"; }

        int placed = field.Count(r => r.Status is BidStatus.Accepted or BidStatus.Host or BidStatus.Drawn);
        int pend = field.Count(r => r.Status == BidStatus.Pending), wait = field.Count(r => r.Status == BidStatus.Waitlist), down = field.Count(r => r.Status == BidStatus.TurnedDown);
        int bids = field.Count(r => r.Status is not (BidStatus.Host or BidStatus.Drawn));
        // Run 393: once the field is set there's nothing to bid for: you're in it or you aren't.
        bool set = today >= CollegeWorld.FieldsSetOn(season);
        bool inField = field.Any(r => r.ProgramId == Me && r.Status is BidStatus.Accepted or BidStatus.Host or BidStatus.Drawn);
        int chance = set || e.IsOwn || my is { Status: not BidStatus.Pending } ? -1 : c.ChanceOf(e, Me, my?.Offer ?? BidOffer.Standard, season, today, Rep);
        string chanceWord = set ? (inField ? "In" : "Out")
            : my?.Status switch { BidStatus.Accepted => "In", BidStatus.TurnedDown => "Out", BidStatus.Waitlist => "Waitlist", _ => CollegeWorld.ChanceWord(chance) };
        string chanceSub = set ? (field.FirstOrDefault(r => r.ProgramId == Me) is { } mine ? mine.Why : $"The field was set {CollegeWorld.FieldsSetOn(season):MMM d}")
            : my == null ? (c.EntryBlock(e, Me, Rep) is { } why ? why : "If you bid today") : my.Reason.Length > 0 ? my.Reason : "Your bid is in";
        var decision = field.Where(r => r.Mine && r.Status == BidStatus.Pending).Select(r => (DateOnly?)r.ReplyOn).FirstOrDefault() ?? CollegeWorld.FieldsSetOn(season);
        EventTiles = new[]
        {
            new InvTile("FIELD", $"{placed} of {e.Size}", e.Size - placed > 0 ? $"{e.Size - placed} place{(e.Size - placed == 1 ? "" : "s")} open" : "Full", e.Size - placed > 0 ? Good : Muted, Good),
            new InvTile("BIDS", bids.ToString(), $"{pend} pending, {wait} waitlist, {down} out", Muted, Muted),
            e.IsOwn ? new InvTile("YOU", "Host", "Always in your own field", Good, Gold) : new InvTile(set ? "YOU" : "YOUR CHANCES", chanceWord, chanceSub, Good, Gold),
            e.IsOwn ? new InvTile("YOU PAY", CollegeWorld.Money(e.Fee), "Each visitor's appearance fee", Muted, Muted) : new InvTile("PAYOUT", CollegeWorld.Money(e.Fee), e.Travel > 0 ? $"You pay {CollegeWorld.Money(e.Travel)} travel" : e.Donation > 0 ? $"{CollegeWorld.Money(e.Donation)} to the cause" : "Travel and hotel paid", Muted, Muted),
            new InvTile(set ? "FIELD SET" : "DECISION DAY", $"{decision:MMM d}", set ? "Bids for next season open " + $"{CollegeWorld.BidsOpen(season + 1):MMM d}" : e.IsOwn ? "You answer each bid; your AD fills the rest" : "Replies 7–14 days after a bid", Warn, Warn),
        };
        EventTabs = new[] { "Field & bids", "Bracket & schedule", e.IsBracket ? "Past champions" : "Past results", "Rules" }
            .Select((t, i) => new InvTab(t, i == TabIndex(), true, "", new RelayCommand(() => ShowTab(i switch { 0 => "Field & bids", 1 => "Bracket & schedule", 2 => "Past champions", _ => "Rules" }))))
            .ToList();
        ShowFieldTab = _eventTab == "Field & bids";
        ShowBracketTab = _eventTab == "Bracket & schedule";
        ShowPastTab = _eventTab == "Past champions";
        ShowRulesTab = _eventTab == "Rules";
        BuildBracket(c, e, season, field);
        BuildPast(c, e);
        BuildRules(c, e, season);
        string Label(BidStatus s) => s switch
        {
            BidStatus.Accepted or BidStatus.Host or BidStatus.Drawn => "Accepted", BidStatus.Pending => "Pending", BidStatus.Waitlist => "Waitlist", _ => "Turned down",
        };
        var counts = new[] { "All", "Accepted", "Pending", "Waitlist", "Turned down" };
        FieldChips = counts.Select(f => new InvTab($"{f} · {(f == "All" ? field.Count : field.Count(r => Label(r.Status) == f))}", f == _fieldFilter, true, "",
            new RelayCommand(() => { _fieldFilter = f; BuildEvent(e); }))).ToList();
        FieldRows = field.Where(r => _fieldFilter == "All" || Label(r.Status) == _fieldFilter)
            .OrderBy(r => Label(r.Status) switch { "Accepted" => 0, "Pending" => 1, "Waitlist" => 2, _ => 3 }).ThenByDescending(r => c.InvPrestige(r.ProgramId))
            .Select(r =>
            {
                var t = c.Program(r.ProgramId)!;
                string label = r.Status switch { BidStatus.Host => "Host", BidStatus.Drawn => "Drawn", _ => Label(r.Status) };
                string tag = Label(r.Status) switch { "Accepted" => "MET", "Pending" => "WAIT", "Waitlist" => "INFO", _ => "SHORT" };
                int pid = r.ProgramId;
                return new InvFieldRow(t, r.Mine ? $"{t.City} (you)" : t.City, CollegeWorld.ConferenceShortName(c.ConferenceOf[r.ProgramId]), $"{c.InvPrestige(r.ProgramId):0}",
                    CollegeWorld.RegionOf(CollegeWorld.HomeState(t)), label, TagBg(tag), TagFg(tag), r.Why, r.Mine ? Gold : Brushes.Transparent, r.Mine ? B("#1D1F20") : Brushes.Transparent, r.Mine)
                {
                    CanAnswer = e.IsOwn && !set && r.Status is BidStatus.Pending or BidStatus.TurnedDown or BidStatus.Accepted && r.Why is "Waiting for your answer" or "You accepted the bid" or "You turned the bid down",
                    Accept = new RelayCommand(() => Answer(pid, true)), Decline = new RelayCommand(() => Answer(pid, false)),
                };
            }).ToList();
        FieldEmpty = FieldRows.Count == 0 ? (_fieldFilter == "All" ? "No bids yet." : $"No {_fieldFilter.ToLowerInvariant()} bids.") : "";
    }

    private int TabIndex() => _eventTab switch { "Bracket & schedule" => 1, "Past champions" => 2, "Rules" => 3, _ => 0 };

    private static string SeasonText(int y) => $"{y}-{(y + 1) % 100:00}";

    /// <summary>Run 393: the rounds with their dates and games (played scores, the next round's pairings once drawn, else who meets whom).</summary>
    private void BuildBracket(CollegeWorld c, InvitationalEvent e, int season, List<FieldRow> field)
    {
        var dates = CollegeWorld.EventDates(e, season);
        var games = c.EventGames(e, season);
        string Name(int id) => id == Me ? $"{c.ShortName(id)} (you)" : c.ShortName(id);
        string[] titles = e.IsRoundRobin ? new[] { "Night 1", "Night 2", "Night 3" } : !e.IsBracket ? new[] { "The card" } : e.Size == 8 ? new[] { "Quarterfinals", "Semifinals", "Final" } : new[] { "Semifinals", "Final" };
        var rounds = new List<InvRound>();
        for (int r = 0; r < titles.Length; r++)
        {
            var these = games.Where(g => g.Round == r).OrderBy(g => g.Slot).ToList();
            int count = e.IsBracket && !e.IsRoundRobin ? e.Size >> (r + 1) : e.Size / 2;
            var rows = these.Select(g => new InvGame(Name(g.HomeId), g.Played ? $"{g.HomePts}" : "", Name(g.AwayId), g.Played ? $"{g.AwayPts}" : "",
                g.Played && g.WinnerId == g.HomeId, g.Played && g.WinnerId == g.AwayId, g.HomeId == Me || g.AwayId == Me)).ToList();
            for (int k = rows.Count; k < count; k++)
                rows.Add(r == 0 || e.IsRoundRobin ? new InvGame("To be drawn", "", "To be drawn", "", false, false, false)
                    : new InvGame($"Winner of {titles[r - 1].TrimEnd('s').ToLowerInvariant()} {2 * k + 1}", "", $"Winner of {titles[r - 1].TrimEnd('s').ToLowerInvariant()} {2 * k + 2}", "", false, false, false));
            string when = r < dates.Count ? dates[r].ToString("ddd, MMM d") : "";
            rounds.Add(new InvRound(titles[r].ToUpperInvariant(), $"{when} · {e.Where}", rows));
        }
        Rounds = rounds;
        bool drawn = games.Count > 0;
        if (c.PlayedOldEvents(season))
        {
            // Review (run 393): a season begun on an older build plays its old holiday events; these start next season.
            Rounds = Array.Empty<InvRound>();
            BracketNote = $"{SeasonText(season)} was drawn by an older version of the game, with its own holiday events (see Schedule & Results). The {e.Name} is played from {SeasonText(season + 1)}.";
            return;
        }
        int inField = field.Count(r => r.Status is BidStatus.Accepted or BidStatus.Host or BidStatus.Drawn);
        BracketNote = drawn
            ? (e.IsBracket ? $"{SeasonText(season)} · a neutral floor · seeded by rating (the best against the last) · lose and you're out, no consolation games."
                           : $"{SeasonText(season)} · one night, a doubleheader: the best-rated against the fourth, the second against the third.")
            : Session.Today < CollegeWorld.FieldsSetOn(season)
                ? $"{SeasonText(season)} · the field is set {CollegeWorld.FieldsSetOn(season):MMM d} ({inField} of {e.Size} places filled so far), then seeded by rating when the season's schedule is made. The dates are fixed."
                : $"{SeasonText(season)} · the field is set; it's seeded by rating when the season's schedule is made.";
    }

    /// <summary>Run 393: past champions (a bracket) or results (a showcase), newest first, from this save.</summary>
    private void BuildPast(CollegeWorld c, InvitationalEvent e)
    {
        var past = c.PastChampions(e);
        PastHeader = e.IsBracket ? "CHAMPION · FINAL" : "RESULTS";
        PastRows = past.Select(p => new InvPast(SeasonText(p.Year),
            p.Result.ChampionId is { } w ? (w == Me ? $"{c.ShortName(w)} (you)" : c.ShortName(w)) : "",
            e.IsBracket ? $"Final: {p.Result.Line}" : p.Result.Line,
            p.Result.Played(Me))).ToList();
        PastEmpty = PastRows.Count > 0 ? "" : $"No {e.Name} played in this save yet: each season's {(e.IsBracket ? "champion" : "results")} are kept here once it's played.";
    }

    /// <summary>Run 393: the event's rules, read from the event and the calendar.</summary>
    private void BuildRules(CollegeWorld c, InvitationalEvent e, int season)
    {
        var dates = CollegeWorld.EventDates(e, season);
        string entry = e.InviteOnly ? "Invite only: the four programs of highest prestige when bidding opens. No bids."
            : string.Join(" · ", c.EntryLines(e, Me, Rep).Where(l => l.Tag != "INFO" || l.Text.StartsWith("Host")).Select(l => l.Text));
        var rows = new List<InvRuleRow>
        {
            new("FORMAT", e.IsRoundRobin ? $"A round robin of four in {e.Where}: everyone plays everyone, two games a night over three nights. The best record wins (then the game between two tied, then the margin)."
                : e.IsOwn && e.IsBracket ? $"{e.Size} teams in {e.Where}, single elimination: seeded by rating, the best against the last.{(e.Where.EndsWith("home arena") ? " You're at home in every game you play." : "")}"
                : e.IsBracket
                ? $"{e.Size} teams on a neutral floor in {e.Where}, single elimination: {(e.Size == 8 ? "3" : "2")} games for the champion, 1 for a first-round loser. Seeded by rating, the best against the last."
                : $"A one-night doubleheader in {e.Where}: four programs, two games (the best-rated against the fourth, the second against the third). One game each."),
            new("DATES", $"{SeasonText(season)}: {string.Join(", ", dates.Select(d => d.ToString("ddd, MMM d")))} ({e.When})."),
            new("ENTRY", entry.Length > 0 ? entry : "Open to any program."),
            e.IsOwn ? new("BIDS", $"Bids from {CollegeWorld.BidsOpen(season):MMM d} to {CollegeWorld.BidsClose(season):MMM d}: you answer each one on the Field & bids tab. Invitations are answered in 7 days. On {CollegeWorld.FieldsSetOn(season):MMM d} your AD fills places still open with the best bids left, then the conference office's draw.")
            : new("BIDS", $"Bids from {CollegeWorld.BidsOpen(season):MMM d} to {CollegeWorld.BidsClose(season):MMM d}; a reply 7–14 days after each bid. The field is set {CollegeWorld.FieldsSetOn(season):MMM d}: the waitlist first, then the conference office's draw fills open places."),
            e.IsOwn ? new("MONEY", "The gate, TV and buy-ins come in; the appearance fees and the venue go out. The net goes into the program fund after the last game, and a strong field and a full arena build the event's standing (and your prestige with it).")
            : new("MONEY", $"An appearance fee of {CollegeWorld.Money(e.Fee)} to each visiting program, paid into the program fund the day it plays (none if the bid gives it up; none for the host)."
                + (e.Travel > 0 ? $" The program pays its own travel, {CollegeWorld.Money(e.Travel)}, from the travel budget." : " The event pays travel and the hotel.")
                + (e.Donation > 0 ? $" {CollegeWorld.Money(e.Donation)} to the cause." : "")),
            new("SCHEDULE", e.IsBracket ? "A bracket program books two fewer non-conference games to make room." : "An extra game on top of the season's schedule."),
            new("THE AD", CollegeWorld.IsBigEvent(e) ? "A big field: the AD allows one win on the season's target." : "The AD's win target doesn't change for it."),
        };
        RuleRows = rows;
    }

    private IEnumerable<InvCard> AllCards()
    {
        if (C is not { } c) return Array.Empty<InvCard>();
        var mine = c.MyBids(Me, Season);
        long left = c.TravelBudget(Me) - c.TravelCommitted(Me, Season);
        return c.EventsOf(Season).Select(e => CardOf(c, e, c.Field(e, Season, Session.Today), mine, left, CollegeWorld.BiddingOpen(Session.Today)));
    }

    [RelayCommand]
    private void ChangeBid()
    {
        if (Event is not { } e || C is not { } c) return;
        if (e.IsOwn) { OpenBuilder(); return; }
        var my = c.MyBids(Me, Season).FirstOrDefault(b => b.Event == e.Key);
        if (my == null) { OpenBid(e); return; }
        Message = Session.WithdrawInvitationalBid(e.Key) ?? $"Bid to the {e.Name} withdrawn.";
        Refresh();
    }

    // ------------------------------------------------------------------------------------------
    // The bid dialog.

    public void OpenBid(InvitationalEvent e) { BidEvent = e; _offer = BidOffer.Standard; _replace = false; ShowBid = true; Message = ""; BuildBid(e); }
    [RelayCommand] private void CancelBid() { ShowBid = false; BidEvent = null; }

    private void BuildBid(InvitationalEvent e)
    {
        if (C is not { } c) return;
        int season = Season;
        PlayNote = c.PlayedOldEvents(season) ? $"{season}-{(season + 1) % 100:00} was drawn by an older version of the game, with its own holiday events: these fields are played from {season + 1}-{(season + 2) % 100:00}." : "";
        var mine = c.MyBids(Me, season);
        long budget = c.TravelBudget(Me);
        var main = e.IsBracket ? mine.FirstOrDefault(b => !b.Backup && CollegeWorld.EventOf(b.Event)!.IsBracket && b.Status is BidStatus.Pending or BidStatus.Waitlist) : null;
        var queued = mine.FirstOrDefault(b => b.Backup && b.Status == BidStatus.Queued);
        long committed = c.TravelCommitted(Me, season, _replace && main != null ? main.Event : null);
        if (e.IsBracket && queued != null) committed -= CollegeWorld.CostOf(CollegeWorld.EventOf(queued.Event)!, queued.Offer); // a new bracket bid replaces the queued backup
        long leftBefore = budget - committed;
        BidKicker = $"{e.When.ToUpperInvariant()} · {(e.IsBracket ? "BRACKET EVENT" : "SHOWCASE")} · {e.Where.Split(',')[0].ToUpperInvariant()}";
        BidRules = c.EntryLines(e, Me, Rep, leftBefore).Select(l => new InvRule(l.Text, l.Tag)).ToList();
        HasSlotChoice = main != null;
        if (main is { Status: BidStatus.Waitlist }) _replace = true; // a waitlisted bid can't have a backup: only a switch
        if (main != null)
        {
            var mn = CollegeWorld.EventOf(main.Event)!.Name;
            SlotLine = $"{mn} is already {(main.Status == BidStatus.Waitlist ? "waitlisted" : "pending")} there.";
            Slots = (main.Status == BidStatus.Waitlist ? new InvChoice[0] : new[]
            {
                new InvChoice("Make it my backup", $"{(queued != null ? $"Replaces {CollegeWorld.EventOf(queued.Event)!.Name}. " : "")}Sent only if {mn} says no.", "", !_replace, new RelayCommand(() => { _replace = false; BuildBid(e); })),
            }).Append(new InvChoice($"Withdraw from {mn}, bid here", $"{mn} drops your bid today, at no cost.", "", _replace, new RelayCommand(() => { _replace = true; BuildBid(e); }))).ToList();
        }
        else { SlotLine = ""; Slots = Array.Empty<InvChoice>(); _replace = false; }
        string returnLine = c.HostOf(e) is { } h && c.Program(h) is { } host ? $"{host.City} plays at your place next season. Hosts like this." : "The organisers get a return game for a team of theirs. They like this.";
        Offers = new[]
        {
            new InvChoice("Standard bid", e.Travel > 0 ? "Pay your own travel, as every visitor does." : "The event pays travel and hotel.", CollegeWorld.Money(CollegeWorld.CostOf(e, BidOffer.Standard)), _offer == BidOffer.Standard, new RelayCommand(() => { _offer = BidOffer.Standard; BuildBid(e); })),
            new InvChoice("Standard bid plus a return game", returnLine, CollegeWorld.Money(CollegeWorld.CostOf(e, BidOffer.ReturnGame)), _offer == BidOffer.ReturnGame, new RelayCommand(() => { _offer = BidOffer.ReturnGame; BuildBid(e); })),
            new InvChoice("Waive the appearance fee", $"Give up the {CollegeWorld.Money(e.Fee)} the event pays each visitor.", CollegeWorld.Money(CollegeWorld.CostOf(e, BidOffer.WaiveFee)), _offer == BidOffer.WaiveFee, new RelayCommand(() => { _offer = BidOffer.WaiveFee; BuildBid(e); })),
        };
        int pct = c.ChanceOf(e, Me, _offer, season, Session.Today, Rep);
        if (main != null && !_replace) pct = Math.Max(5, pct - 12); // a backup goes out later, when the field has filled more
        ChancePct = pct;
        ChanceWord = CollegeWorld.ChanceWord(pct);
        ChanceFg = pct >= 70 ? Good : pct >= 40 ? Warn : Bad;
        var field = c.Field(e, season, Session.Today);
        int open = Math.Max(0, e.Size - field.Count(r => r.Status is BidStatus.Accepted or BidStatus.Host or BidStatus.Drawn));
        ChanceLine = $"{open} place{(open == 1 ? "" : "s")} open · {field.Count(r => r.Status is not (BidStatus.Host or BidStatus.Drawn))} bids in · reply in 7–14 days";
        long cost = CollegeWorld.CostOf(e, _offer);
        long after = leftBefore - cost;
        string where = e.Where.Split(',')[0];
        BidAdLine = after < 0 ? "\"That's more than the travel budget. I can't sign off on it.\""
            : cost == 0 ? $"\"{where} pays our way. Go for it.\""
            : after < 40_000 ? $"\"Fine, but {where} leaves almost nothing for recruiting trips.\""
            : $"\"{e.When} in {where} sells season tickets. Go for it.\"";
        BudgetLine = after < 0 ? $"Over budget by {CollegeWorld.Money(-after)}" : $"Travel budget after this: {CollegeWorld.Money(after)} of {CollegeWorld.Money(budget)}";
        BudgetFg = after < 0 ? Bad : after < 40_000 ? Warn : Good;
        string? block = c.EntryBlock(e, Me, Rep, leftBefore - (_offer == BidOffer.WaiveFee ? e.Fee : 0));
        CanSend = block == null && after >= 0;
        SendTip = block ?? (after < 0 ? "Over the travel budget" : "");
        SendText = main == null ? "Send bid" : _replace ? $"Withdraw from {CollegeWorld.EventOf(main.Event)!.Name.Replace(" Classic", "")} and send bid" : "Send as backup bid";
    }

    [RelayCommand]
    private void SendBid()
    {
        if (BidEvent is not { } e) return;
        var why = Session.PlaceInvitationalBid(e.Key, _offer, _replace);
        if (why != null) { Message = why; return; }
        var b = C!.MyBids(Me, Season).First(x => x.Event == e.Key);
        Message = b.Status == BidStatus.Queued ? $"Backup bid to the {e.Name} ready: it goes out if the first says no." : $"Bid sent to the {e.Name}. A reply is due {b.ReplyOn:MMM d}.";
        ShowBid = false; BidEvent = null;
        Refresh();
        Shell.RefreshHeader();
    }
}
