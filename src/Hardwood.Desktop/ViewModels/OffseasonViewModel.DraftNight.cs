using System.Runtime.CompilerServices;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>An envelope on the lottery's big screen: sealed until its pick is revealed, then the club's crest.</summary>
public sealed record EnvelopeRow(int Pick, Team? Team, bool Open, bool Now, bool Mine)
{
    public string PickText => Pick.ToString();
    public bool Sealed => !Open;
}

/// <summary>A row of the side board: a club and its odds (or its pick, once revealed), or a pick made.</summary>
public sealed record NightBoardRow(string Left, string Right, bool Lit, bool Mine);

/// <summary>A row of the lottery reveal board (run 515) as drawn: the pick, the club's colour chip and name once open.</summary>
public sealed record RevealRowView(LotteryRevealRow Row, string Name)
{
    public string PickText => Row.Pick.ToString();
    public string TeamText => Row.Open ? Name : "·  ·  ·";
    public string OddsText => Row.Open ? Row.Odds : "";
    public string MoveText => Row.MoveText;
    public bool Open => Row.Open;
    public bool Now => Row.Now;
    public bool Mine => Row.Mine;
    /// <summary>Review (run 515): your own row also carries the YOU badge, so its name gets less room.</summary>
    public double NameMax => Row.Mine ? 156 : 202;
    public Avalonia.Media.IBrush Chip => Brush(Row.Team?.PrimaryColor, "#2A3243");
    public Avalonia.Media.IBrush NameInk => Brush(Row.Open ? "#FFFFFF" : "#4A556E", "#FFFFFF");
    public Avalonia.Media.IBrush Edge => Brush(Row.Now ? "#F2B632" : Row.Mine && Row.Open ? "#8A6A1C" : "#1A2030", "#1A2030");
    /// <summary>Up green, down red, level grey: the arrow says it too.</summary>
    public Avalonia.Media.IBrush MoveInk => Brush(Row.Move is > 0 ? "#34D399" : Row.Move is < 0 ? "#FF7B72" : "#AEB7C6", "#AEB7C6");
    public Avalonia.Media.FontWeight Weight => Row.Mine ? Avalonia.Media.FontWeight.Black : Avalonia.Media.FontWeight.Bold;
    private static Avalonia.Media.IBrush Brush(string? hex, string fallback) =>
        new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Avalonia.Media.Color.TryParse(hex, out var c) ? c : Avalonia.Media.Color.Parse(fallback));
}

/// <summary>A lectern's crest card on the empty stage (picks 1–4; run 510): sealed until that pick is revealed, then the
/// club's flat colour, its crest medallion and its abbreviation.</summary>
public sealed record RepCard(int Pick, Team? Team)
{
    public bool HasTeam => Team != null;
    public string Label => Team == null ? "?" : $"#{Pick}";
    public string Kicker => $"PICK {Pick}";
}

/// <summary>
/// Draft night (B3, run 142) on the Offseason page: the lottery show, then the draft broadcast, on the HSN stage. The
/// beats come from <see cref="DraftNight"/>; this keeps the place in each show per summer while the game is open and
/// drives Next / Autorun / Skip to the end. It never changes the draft: the order and the picks are the summer's own.
/// </summary>
public sealed partial class OffseasonViewModel
{
    public const int DraftNightTab = 5;
    private static readonly ConditionalWeakTable<Offseason, StrongBox<int>> LotteryAt = new(), DraftAt = new();
    private List<DraftBeat> _lottery = new(), _draftBeats = new();
    private Offseason? _nightFor;
    private DispatcherTimer? _nightTimer;

    [ObservableProperty] private bool _showDraftNight;
    /// <summary>True for the draft broadcast, false for the lottery show.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(NightOnLottery), nameof(NextText))] private bool _nightOnDraft;
    [ObservableProperty] private bool _canWatchDraft;
    public bool NightOnLottery => !NightOnDraft;
    [ObservableProperty] private string _nightTitle = "";
    [ObservableProperty] private string _nightSubtitle = "";
    [ObservableProperty] private bool _nightShowsTitle;
    [ObservableProperty] private bool _nightShowsEnvelopes;
    [ObservableProperty] private bool _nightShowsCard;
    [ObservableProperty] private List<EnvelopeRow> _envelopes = new();
    [ObservableProperty] private int _envelopeColumns = 6;
    [ObservableProperty] private string _boardTitle = "";
    [ObservableProperty] private List<NightBoardRow> _nightBoard = new();
    [ObservableProperty] private int _boardColumns = 1;
    [ObservableProperty] private List<RepCard> _repCards = new();
    // The pick card.
    [ObservableProperty] private string _cardPick = "";
    [ObservableProperty] private Team? _cardTeam;
    [ObservableProperty] private Player? _cardPlayer;
    [ObservableProperty] private string _cardAnnounce = "";
    [ObservableProperty] private string _cardName = "";
    [ObservableProperty] private string _cardLine = "";
    [ObservableProperty] private string _cardRange = "";
    [ObservableProperty] private bool _cardHasPlayer;
    [ObservableProperty] private bool _cardMine;
    // The line on the name plate (run 510: no one stands on the stage, so every line hangs off a lower third).
    [ObservableProperty] private string _nightSpeaker = "";
    /// <summary>The name plate: "DRAFT OFFICIAL · WALTER BRANDT" at the podium, "HSN DESK · NAME · HOST" at the desk.</summary>
    [ObservableProperty] private string _nightPlate = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(StagePlate))] private string _nightLine = "";
    /// <summary>The stage's lower third: the draft only (run 515: the lottery's line sits on the reveal board's own plate).</summary>
    public bool StagePlate => NightOnDraft && NightLine.Length > 0;
    partial void OnNightOnDraftChanged(bool value) => OnPropertyChanged(nameof(StagePlate));
    /// <summary>True when the line is the podium's (the official), false for the HSN desk.</summary>
    [ObservableProperty] private bool _nightAtPodium = true;
    // The on-the-clock board (run 510): who picks next, and at which pick. The countdown itself is the view's.
    [ObservableProperty] private bool _nightShowsClock;
    [ObservableProperty] private Team? _clockTeam;
    [ObservableProperty] private string _clockKick = "";
    /// <summary>True on a pick's reveal: the view runs the gold "THE PICK IS IN" wipe.</summary>
    [ObservableProperty] private bool _nightPickIn;
    /// <summary>Bumped when a new beat is shown (not on a plain refresh of the same beat), so the view replays its
    /// snap-in even when two beats read alike.</summary>
    [ObservableProperty] private int _nightStep;
    /// <summary>False on your own clock: the show's clock holds, since nothing picks for you when it runs out.</summary>
    [ObservableProperty] private bool _clockRuns;
    private (Offseason?, bool, int, int) _shownKey;
    /// <summary>The show's clock per pick (the HSN draft's own rule: four minutes a pick).</summary>
    public const int SecondsPerPick = 240;
    // The lottery reveal board (run 515, graphics only): the order in two columns and a big card for the pick on screen.
    [ObservableProperty] private List<RevealRowView> _revealLeft = new();
    [ObservableProperty] private List<RevealRowView> _revealRight = new();
    [ObservableProperty] private string _revealKicker = "";
    [ObservableProperty] private string _revealCount = "";
    [ObservableProperty] private double _revealFill;
    [ObservableProperty] private string _bigKicker = "";
    [ObservableProperty] private string _bigPick = "";
    [ObservableProperty] private string _bigTeam = "";
    [ObservableProperty] private string _bigLine = "";
    [ObservableProperty] private Team? _bigCrest;
    [ObservableProperty] private string _bigFill = "#1A2030";
    [ObservableProperty] private bool _bigMine;
    [ObservableProperty] private string _nightProgress = "";
    [ObservableProperty] private bool _canNightNext;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(NightAutorunText))] private bool _nightAutorunning;
    public string NightAutorunText => NightAutorunning ? "Stop" : "Autorun";
    public string NextText => NightOnDraft ? "Next pick" : "Open the next envelope";
    public bool NightAtDesk => !NightAtPodium;
    partial void OnNightAtPodiumChanged(bool value) => OnPropertyChanged(nameof(NightAtDesk));

    /// <summary>The Draft night tab takes the page's full width; the side panels step aside.</summary>
    public int TabSpan => Tab == DraftNightTab ? 2 : 1;
    public bool ShowCollegePanel => CollegeSummer && Tab != DraftNightTab;
    partial void OnTabChanged(int value)
    {
        OnPropertyChanged(nameof(TabSpan)); OnPropertyChanged(nameof(ShowCollegePanel)); DrawTabs(); TalkOnTab(changed: true); TabFlags(); OnPropertyChanged(nameof(CanGoToSeasonHold));
        if (value != DraftNightTab) StopNightAutorun();
    }
    partial void OnCollegeSummerChanged(bool value) => OnPropertyChanged(nameof(ShowCollegePanel));

    /// <summary>This summer's graduates of the coached program (college careers only).</summary>
    private HashSet<int>? MyGraduates(GameSession s, Offseason o) =>
        s.InCollege && s.World.College is { } c
            ? c.Alumni.Where(kv => kv.Value.ProgramId == s.HumanTeam.Id && kv.Value.Year == o.Season + 1).Select(kv => kv.Key).ToHashSet()
            : null;

    private string SchoolOf(GameSession s, Player p) =>
        s.World.College is { } c && c.Alumni.TryGetValue(p.Id, out var a) && c.Program(a.ProgramId) is { } prog ? prog.City : "college";

    private Scouting.Range RangeOf(GameSession s, Team viewer, Player p) =>
        s.InCollege ? s.CollegePotentialOf(p) ?? Scouting.CollegePotential(p, Scouting.Knowledge(viewer, p)) : Scouting.Potential(p, Scouting.Knowledge(viewer, p));

    /// <summary>Builds both shows for this summer and shows the current beat. Called from <see cref="Refresh"/>.</summary>
    private void FillDraftNight(GameSession s, Offseason o, Team team)
    {
        var grads = MyGraduates(s, o);
        int? mine = s.InCollege ? null : team.Id;
        _lottery = DraftNight.Lottery(o, mine, grads);
        List<Player>? myClass = null; int? classSize = null;
        if (grads != null && s.World.College is { } cw)
        {
            var ids = grads.ToHashSet();
            myClass = s.League.AllActivePlayers.Concat(s.League.FreeAgents).Concat(s.World.Players).Concat(o.Prospects)
                .Where(p => ids.Contains(p.Id)).DistinctBy(p => p.Id).ToList();
            classSize = cw.Alumni.Count(kv => kv.Value.Year == o.Season + 1);
        }
        _draftBeats = DraftNight.Draft(o, mine, p => SchoolOf(s, p), p => RangeOf(s, team, p), grads, myClass, classSize);
        bool fresh = !ReferenceEquals(_nightFor, o), had = CanWatchDraft && !fresh;
        _nightFor = o;
        ShowDraftNight = _lottery.Count > 0;
        CanWatchDraft = _draftBeats.Count > 0;
        // The draft broadcast as soon as there is one (its picks are made); the lottery before.
        if (fresh || !CanWatchDraft || !had)
        {
            if (NightOnDraft != CanWatchDraft) StopNightAutorun();   // review: autorun doesn't carry into the other show
            NightOnDraft = CanWatchDraft;
        }
        ShowNightBeat();
    }

    private string Abbr(int id, string name) =>
        (_nightFor?.PickOwners.FirstOrDefault(t => t.Id == id) ?? _nightFor?.DraftOrder.FirstOrDefault(t => t.Id == id))?.Abbreviation ?? name;

    private StrongBox<int> Pos(Offseason o, bool draft) => (draft ? DraftAt : LotteryAt).GetValue(o, _ => new StrongBox<int>(1));

    private void ShowNightBeat()
    {
        var o = _nightFor;
        var beats = NightOnDraft ? _draftBeats : _lottery;
        if (o == null || beats.Count == 0) { CanNightNext = false; return; }
        var box = Pos(o, NightOnDraft);
        // A draft still going gains picks between visits; the position stays where the viewer left it.
        int at = Math.Clamp(box.Value, 1, beats.Count);
        var beat = beats[at - 1];
        NightProgress = $"{at} of {beats.Count}";
        CanNightNext = at < beats.Count;
        NightSpeaker = $"{beat.Speaker.Name} · {beat.Speaker.Role.ToLowerInvariant()}" + (beat.Speaker == DraftNight.Official ? "" : " · HSN");
        NightLine = beat.Line;
        NightAtPodium = beat.Speaker == DraftNight.Official;
        NightPlate = NightAtPodium ? $"{beat.Speaker.Role} · {beat.Speaker.Name}".ToUpperInvariant()
            : $"HSN desk · {beat.Speaker.Name} · {beat.Speaker.Role}".ToUpperInvariant();
        NightPickIn = NightOnDraft && beat.Kind == DraftNight.PickIn;
        // Who is on the clock: the first pick's club as the draft opens, the next club after each pick, your club on
        // your own clock; nobody once the round is done or during the lottery.
        Team? clock = null; int clockPick = 0;
        if (NightOnDraft)
        {
            var owners = o.PickOwners;
            if (beat.Kind == DraftNight.DraftOpen && owners.Count > 0) (clock, clockPick) = (owners[0], 1);
            else if (beat.Kind == DraftNight.Clock) (clock, clockPick) = (beat.Team, beat.Pick);
            else if (beat.Kind == DraftNight.PickIn && beat.Pick < owners.Count && at < beats.Count) (clock, clockPick) = (owners[beat.Pick], beat.Pick + 1);
        }
        ClockTeam = clock;
        ClockRuns = clock != null && !(beat.Kind == DraftNight.Clock && beat.MyClub);
        NightShowsClock = clock != null;
        ClockKick = clock == null ? "" : $"ON THE CLOCK · PICK {clockPick} · {clock.Abbreviation}";
        if (!NightOnDraft)
        {
            NightShowsTitle = beat.Kind == DraftNight.LotteryOpen;
            NightShowsEnvelopes = !NightShowsTitle;
            NightShowsCard = false;
            NightTitle = beat.Announce;
            NightSubtitle = $"{DraftNight.Odds(o)} for every club in the draw · one round";
            var shown = beats.Take(at).Where(b => b.Kind == DraftNight.Envelope).ToDictionary(b => b.Pick);
            int n = (o.DraftOrder.Count > 0 ? o.DraftOrder : o.PickOwners).Count;
            Envelopes = Enumerable.Range(1, n).Select(k => shown.TryGetValue(k, out var b)
                ? new EnvelopeRow(k, b.Team, true, b == beat, b.MyClub) : new EnvelopeRow(k, null, false, false, false)).ToList();
            EnvelopeColumns = n <= 12 ? 6 : n <= 21 ? 7 : 8;
            BoardTitle = "THE ODDS";
            // Up to 33 clubs: two columns of short names.
            var clubs = DraftNight.Board(o, beats, at, Session.InCollege ? null : Session.HumanTeam.Id);
            BoardColumns = clubs.Count > 16 ? 2 : 1;
            NightBoard = clubs.Select(c => new NightBoardRow(BoardColumns == 2 ? Abbr(c.TeamId, c.Name) : c.Name,
                c.Pick is { } k ? $"#{k}" : BoardColumns == 2 ? c.Odds.Replace("1 in ", "1/").Replace(" + last", "+") : c.Odds, c.Pick != null, c.Mine)).ToList();
            RepCards = Enumerable.Range(1, DraftNight.OnStage).Select(k => new RepCard(k, shown.TryGetValue(k, out var b) ? b.Team : null)).ToList();
            FillReveal(o, beats, at, beat);
        }
        else
        {
            NightShowsTitle = beat.Kind is DraftNight.DraftOpen or DraftNight.DraftClose;
            NightShowsCard = !NightShowsTitle;
            NightShowsEnvelopes = false;
            NightTitle = beat.Announce;
            NightSubtitle = beat.Kind == DraftNight.DraftOpen ? $"One round · {o.PickOwners.Count} picks" : $"{beats.Count(b => b.IsPick)} picks made";
            CardPick = beat.Pick > 0 ? $"PICK {beat.Pick}" : "";
            CardTeam = beat.Team;
            CardPlayer = beat.Player;
            CardHasPlayer = beat.Player != null;
            CardAnnounce = beat.Kind == DraftNight.Clock ? $"{beat.Team?.FullName} are on the clock" : beat.Announce;
            CardName = beat.Player?.Name ?? "";
            CardLine = beat.Player is { } p ? $"{p.PrimaryPosition} · {beat.School}" : "";
            CardRange = beat.Player == null ? "" : $"Potential {beat.Range}";
            CardMine = beat.MyGraduate || beat.MyClub;
            BoardTitle = "THE PICKS";
            BoardColumns = 1;
            NightBoard = beats.Take(at).Where(b => b.IsPick).TakeLast(14)
                .Select(b => new NightBoardRow($"{b.Pick}. {b.Team!.Abbreviation}", b.Player!.Name, b == beat, b.MyGraduate || b.MyClub)).ToList();
            var order = o.PickOwners;
            RepCards = Enumerable.Range(1, Math.Min(DraftNight.OnStage, order.Count)).Select(k => new RepCard(k, order[k - 1])).ToList();
        }
        // Review (run 510): a refresh of the page re-shows the same beat; only a new one replays the motion and the clock.
        var key = (o, NightOnDraft, at, beats.Count);
        if (key != _shownKey) { _shownKey = key; NightStep++; }
    }

    /// <summary>
    /// Run 515: the lottery reveal board (Danny's broadcast package, item 5: the picks from the last to the first, every club's
    /// odds, how far the draw moved it from its record, a big card per pick). It reads the same beats as the stage.
    /// </summary>
    private void FillReveal(Offseason o, List<DraftBeat> beats, int at, DraftBeat beat)
    {
        int? mine = Session.InCollege ? null : Session.HumanTeam.Id;
        var rows = DraftNight.RevealRows(o, beats, at, mine).Select(r => new RevealRowView(r, r.Team?.FullName ?? "")).ToList();
        int half = (rows.Count + 1) / 2;
        RevealLeft = rows.Take(half).ToList();
        RevealRight = rows.Skip(half).ToList();
        int open = rows.Count(r => r.Open);
        RevealKicker = $"HSN · {o.Season + 1} DRAFT LOTTERY";
        RevealCount = $"EQUAL ODDS · {DraftNight.Odds(o).ToUpperInvariant()} · {open} OF {rows.Count} REVEALED";
        RevealFill = rows.Count == 0 ? 0 : (double)open / rows.Count;
        // The big card: the pick on screen; before the first envelope, what's to come; at the close, the No. 1 pick.
        var big = beat.Kind == DraftNight.Envelope ? rows.FirstOrDefault(r => r.Row.Pick == beat.Pick)
            : beat.Kind == DraftNight.LotteryClose ? rows.FirstOrDefault(r => r.Row.Pick == 1 && r.Open) : null;
        if (big?.Row.Team is { } t)
        {
            BigKicker = beat.Kind == DraftNight.LotteryClose ? "THE ORDER IS SET · NO. 1"
                : big.Row.Pick == 1 ? "THE NO. 1 PICK GOES TO" : big.Row.Extra ? $"PICK {big.Row.Pick} · THE EXTRA PICK" : $"PICK {big.Row.Pick}";
            if (big.Mine) BigKicker += " · YOU";
            BigPick = big.Row.Pick.ToString();
            BigTeam = t.FullName.ToUpperInvariant();
            BigLine = DraftNight.RevealLine(o, big.Row);
            BigCrest = t;
            BigFill = t.PrimaryColor;
            BigMine = big.Mine;
        }
        else
        {
            BigKicker = "TONIGHT";
            BigPick = rows.Count.ToString();
            BigTeam = "PICKS TO GO";
            BigLine = $"Every club in the draw has the same chance at the first pick: {DraftNight.Odds(o)}. The envelopes open from the last pick to the first.";
            BigCrest = null;
            BigFill = "#1A2030";
            BigMine = false;
        }
    }

    [RelayCommand]
    private void NightNext()
    {
        if (_nightFor is not { } o) return;
        var beats = NightOnDraft ? _draftBeats : _lottery;
        var box = Pos(o, NightOnDraft);
        if (box.Value >= beats.Count) { StopNightAutorun(); return; }
        box.Value++;
        ShowNightBeat();
        if (box.Value >= beats.Count) StopNightAutorun();
    }

    /// <summary>Skip to the end: the whole order (or every pick) at once.</summary>
    [RelayCommand]
    private void NightSkip()
    {
        StopNightAutorun();
        if (_nightFor is not { } o) return;
        Pos(o, NightOnDraft).Value = (NightOnDraft ? _draftBeats : _lottery).Count;
        ShowNightBeat();
    }

    [RelayCommand]
    private void NightLotteryShow() { StopNightAutorun(); NightOnDraft = false; ShowNightBeat(); }

    [RelayCommand]
    private void NightDraftShow() { if (!CanWatchDraft) return; StopNightAutorun(); NightOnDraft = true; ShowNightBeat(); }

    [RelayCommand]
    private void NightAutorun()
    {
        if (NightAutorunning) { StopNightAutorun(); return; }
        if (!CanNightNext) return;
        _nightTimer ??= new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2200) };
        _nightTimer.Tick -= NightTick;
        _nightTimer.Tick += NightTick;
        _nightTimer.Start();
        NightAutorunning = true;
    }

    private void NightTick(object? sender, EventArgs e)
    {
        // As the Selection Show (run 139's review): never tick off this page, while the game is busy, after a load, or
        // once the summer has moved on.
        if (!CanNightNext || Shell.IsBusy || !ReferenceEquals(Shell.CurrentPage, this) || Shell.Session == null
            || !ReferenceEquals(Session.Offseason, _nightFor) || Tab != DraftNightTab || !ShowDraftNight) { StopNightAutorun(); return; }
        NightNext();
    }

    private void StopNightAutorun()
    {
        _nightTimer?.Stop();
        NightAutorunning = false;
    }
}

/// <summary>Draft night's brushes (static: the stage redraws on every beat).</summary>
public static class DraftNightConverters
{
    private static readonly Avalonia.Media.IBrush Sealed = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Avalonia.Media.Color.Parse("#3B2F7A"));
    private static readonly Avalonia.Media.IBrush Opened = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Avalonia.Media.Color.Parse("#F4F6FA"));
    private static readonly Avalonia.Media.IBrush Gold = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Avalonia.Media.Color.Parse("#F0A33A"));
    private static readonly Avalonia.Media.IBrush Quiet = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Avalonia.Media.Color.Parse("#2A3344"));
    private static readonly Avalonia.Media.IBrush Dark = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Avalonia.Media.Color.Parse("#101318"));
    private static readonly Avalonia.Media.IBrush Lilac = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Avalonia.Media.Color.Parse("#C9B8FF"));
    private static readonly Avalonia.Media.IBrush Soft = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Avalonia.Media.Color.Parse("#C9D1D9"));

    public static readonly Avalonia.Data.Converters.IValueConverter EnvelopeFill = new Avalonia.Data.Converters.FuncValueConverter<bool, Avalonia.Media.IBrush>(open => open ? Opened : Sealed);
    public static readonly Avalonia.Data.Converters.IValueConverter PickInk = new Avalonia.Data.Converters.FuncValueConverter<bool, Avalonia.Media.IBrush>(open => open ? Dark : Lilac);
    public static readonly Avalonia.Data.Converters.IValueConverter NowEdge = new Avalonia.Data.Converters.FuncValueConverter<bool, Avalonia.Media.IBrush>(now => now ? Gold : Quiet);
    public static readonly Avalonia.Data.Converters.IValueConverter MineEdge = new Avalonia.Data.Converters.FuncValueConverter<bool, Avalonia.Media.IBrush>(mine => mine ? Gold : Quiet);
    public static readonly Avalonia.Data.Converters.IValueConverter MineInk = new Avalonia.Data.Converters.FuncValueConverter<bool, Avalonia.Media.IBrush>(mine => mine ? Gold : Soft);
    /// <summary>The side board: revealed clubs and the pick on screen are lit; the rest sit back.</summary>
    public static readonly Avalonia.Data.Converters.IValueConverter LitFade = new Avalonia.Data.Converters.FuncValueConverter<bool, double>(lit => lit ? 1.0 : 0.62);
}
