using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using System.Linq;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 345: a tile on the Recruiting page's top row (the value has its own colour, as drawn).</summary>
public sealed record RecruitTile(string Key, string Value, IBrush ValueBrush, string Sub, IBrush Edge, string Tip)
{
    /// <summary>H810 (run 544): a long word ("Commitments") takes a smaller size, so the narrowest tile never breaks it.</summary>
    public double ValueSize => Value.Split(' ').Max(w => w.Length) > 9 ? 14 : 18;
}

/// <summary>Run 345: a filter pill over the board.</summary>
public sealed record RecruitFilter(string Label, bool Active, IBrush Bg, IBrush Fg, IBrush Border, IRelayCommand Go);

/// <summary>Run 345: one of a prospect's top three schools on his board row (yours ringed gold).</summary>
public sealed record RecruitCrest(Team Team, IBrush Ring, string Tip);

/// <summary>Run 345: a prospect on the Recruiting page's board (left column).</summary>
public sealed record RecruitBoardRow(Player Player, string Pos, string StarsOn, string StarsOff, IBrush StarBrush,
    double Interest, IBrush InterestBrush, string Delta, IBrush DeltaBrush, string RankText, string Chip, IBrush ChipBg, IBrush ChipFg,
    IReadOnlyList<RecruitCrest> TopThree, bool Selected, IRelayCommand Pick, string Tip)
{
    public string Name => Player.Name;
    public string InterestText => $"{Interest:0}";
    public IBrush RowBg => Selected ? RecruitingViewModel.SelectedBg : Brushes.Transparent;
    public IBrush Edge => Selected ? SquadHeaderModel.Gold : Brushes.Transparent;
}

/// <summary>Run 345: a school on his list, with the chance he'd pick it today.</summary>
public sealed record RecruitSchoolLine(int Place, Team Team, string Name, string Pct, double Bar, IBrush BarBrush, IBrush PctBrush,
    FontWeight Weight, IBrush Bg, bool CutAfter, string Tip, string Note = "")
{
    /// <summary>H842 (run 550): a school that isn't on his list (no offer, or no place left) has no place number: yours read "1"
    /// beside another "1".</summary>
    public string PlaceText => Note.Length > 0 ? "–" : Place.ToString();
    public bool HasNote => Note.Length > 0;
}

/// <summary>Run 345: you against the leader on one of his factors.</summary>
public sealed record RecruitWeighLine(string Factor, string Line, string Tag, IBrush TagBg, IBrush TagFg, FontWeight Weight, string Tip);

/// <summary>Run 345: an action button on "Recruit him": greyed with the reason in its own words when it can't be used.</summary>
public sealed record RecruitActionButton(string Label, string Effect, IBrush EffectBrush, string Cost, bool Enabled, string Reason, string Tip, IRelayCommand Go)
{
    public double Faded => Enabled ? 1 : 0.45;
}

/// <summary>
/// Run 345 (queue item 4 of `danny-build-the-mockups-first-dec5`; the Recruiting mock-up `danny-recruiting-mockup-dec5`,
/// https://claude.ai/artifact/A6X5mtN5BQv5LM4M9eY7tc 'Recruiting'): the college coach's Recruiting page, its own sidebar
/// entry. The board on the left (filter pills; each prospect with his stars, your interest and its move since Monday, his
/// national rank, your standing as a chip and his top three schools); the picked prospect on the right without leaving the
/// page (his header and your standing, his schools with the chance he'd pick each today and the top-5 line, what he weighs
/// against the leader, when he decides on the year's line, and the actions, greyed with the reason when they can't be used).
/// Every number is the game's own: <see cref="CollegeWorld.Outlook"/>, <see cref="CollegeWorld.AppealBreakdown"/>,
/// <see cref="CollegeWorld.Standing"/>, the trail's costs and gains and <see cref="CollegeWorld.LikelyDecisionBy"/>.
/// The pitch, the starting-role promise, the road calendar and the full table stay on College hoops › Recruiting.
/// </summary>
public sealed partial class RecruitingViewModel : PageViewModel
{
    public RecruitingViewModel(MainViewModel shell) : base(shell) { }
    public override string Title => "Recruiting";

    private static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));
    internal static readonly IBrush SelectedBg = B("#222A38"), ChipGreenBg = B("#1E3A2A"), ChipRedBg = B("#3A1F1F"), ChipGreyBg = B("#262C38"),
        ChipAmberBg = B("#2A2414"), PillBg = B("#1D222C"), PillLine = B("#2C3340"), BarGrey = B("#9AA3B2"), BarDim = B("#4A5060"), Grey = B("#C8CDD6"),
        GoldInk = B("#14110A"), StandRed = B("#7A3030"), StandAmber = B("#5A4520"), StandGreen = B("#3F8F5F");

    public static readonly string[] Views = { "Best fits", "My board", "Leaning to you", "Committed", "5-star", "4-star" };
    /// <summary>The most board rows shown (each reads every school's appeal for him).</summary>
    public const int MaxRows = 60;

    [ObservableProperty] private string _view = "My board";
    [ObservableProperty] private string _heading = "Recruiting";
    [ObservableProperty] private string _headline = "";
    [ObservableProperty] private IBrush _headlineBrush = SquadHeaderModel.Muted;
    [ObservableProperty] private bool _assistantRecruits;
    [ObservableProperty] private string _closedText = "";
    [ObservableProperty] private string _emptyText = "";
    [ObservableProperty] private string _reply = "";
    public bool IsOpen => ClosedText.Length == 0;
    public bool HasEmpty => EmptyText.Length > 0;
    /// <summary>Run 599: the line over the buttons: what he answered, and until you do something what an offer and a call are for.</summary>
    public string Answer => Reply.Length > 0 ? Reply : Hint;
    public bool HasAnswer => Answer.Length > 0;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Answer)), NotifyPropertyChangedFor(nameof(HasAnswer))] private string _hint = "";
    partial void OnClosedTextChanged(string value) => OnPropertyChanged(nameof(IsOpen));
    partial void OnEmptyTextChanged(string value) => OnPropertyChanged(nameof(HasEmpty));
    partial void OnReplyChanged(string value) { OnPropertyChanged(nameof(Answer)); OnPropertyChanged(nameof(HasAnswer)); }
    /// <summary>H955 (run 576): the list is settled for this visit: a visit opens on your board, or on "Best fits" while it is empty. A list you
    /// picked yourself stays until the next class.</summary>
    private bool _viewSettled, _viewPicked;
    private int _viewYear;
    /// <summary>The page is opened again.</summary>
    public void NewVisit() { Reply = ""; if (!_viewPicked) _viewSettled = false; }
    partial void OnViewChanged(string value) { if (!_loading) _viewSettled = _viewPicked = true; if (!_loading) { Reply = ""; Fill(); } }
    partial void OnAssistantRecruitsChanged(bool value)
    {
        if (_loading) return;
        Session.Delegated.Recruiting = value; Session.SaveNow(); Fill();
    }
    public string AssistantText => AssistantRecruits ? "✓ Assistant uses my leftover hours" : "Assistant uses my leftover hours";
    public IBrush AssistantBrush => AssistantRecruits ? SquadHeaderModel.SoftAmber : Grey;
    public IBrush AssistantBorder => AssistantRecruits ? SquadHeaderModel.Gold : PillLine;
    public IBrush AssistantBg => AssistantRecruits ? ChipAmberBg : PillBg;
    public string AssistantTip => "On: each Monday your assistant spends the hours you left unused last week (offers, visits and calls to the seniors who fill a need). He doesn't call men who have committed to you: until they sign, those calls are yours. "
        + "Off: unspent hours are lost when they refill on Monday.";
    [RelayCommand] private void ToggleAssistant() { AssistantRecruits = !AssistantRecruits; OnPropertyChanged(nameof(AssistantText)); OnPropertyChanged(nameof(AssistantBrush)); OnPropertyChanged(nameof(AssistantBorder)); OnPropertyChanged(nameof(AssistantBg)); }

    [ObservableProperty] private IReadOnlyList<RecruitTile> _tiles = Array.Empty<RecruitTile>();
    [ObservableProperty] private IReadOnlyList<RecruitFilter> _filters = Array.Empty<RecruitFilter>();
    public ObservableCollection<RecruitBoardRow> Board { get; } = new();
    [ObservableProperty] private string _boardNote = "";
    /// <summary>H276 (run 560): what the order of "Best fits" means, above the list.</summary>
    [ObservableProperty] private string _fitsNote = "";

    // The prospect on the right.
    [ObservableProperty] private Player? _picked;
    public bool HasPicked => Picked != null;
    partial void OnPickedChanged(Player? value) => OnPropertyChanged(nameof(HasPicked));
    /// <summary>The man on the right, for his picture.</summary>
    [ObservableProperty] private Player? _curPlayer;
    [ObservableProperty] private string _curStarsOn = "";
    [ObservableProperty] private string _curStarsOff = "";
    [ObservableProperty] private IBrush _curStarBrush = SquadHeaderModel.Muted;
    [ObservableProperty] private string _curRanks = "";
    [ObservableProperty] private string _curBio = "";
    /// <summary>Run 431 (youth pipeline part 2): his youth events ("USA U18 gold · 2 events · the services' rating +5"), or "".</summary>
    [ObservableProperty] private string _curYouth = "";
    [ObservableProperty] private string _curYouthTip = "";
    [ObservableProperty] private string _curProjection = "";
    [ObservableProperty] private IBrush _curProjectionBrush = SquadHeaderModel.Muted;
    [ObservableProperty] private string _curPlace = "";
    [ObservableProperty] private IBrush _curPlaceBrush = SquadHeaderModel.Ink;
    [ObservableProperty] private IBrush _curStandBorder = PillLine;
    [ObservableProperty] private string _curChance = "";
    [ObservableProperty] private IReadOnlyList<RecruitSchoolLine> _schools = Array.Empty<RecruitSchoolLine>();
    [ObservableProperty] private string _schoolsNote = "";
    [ObservableProperty] private string _weighsHeader = "";
    [ObservableProperty] private IReadOnlyList<RecruitWeighLine> _weighs = Array.Empty<RecruitWeighLine>();
    [ObservableProperty] private string _weighsEmpty = "";
    // When he decides: the year's line from September 1 to signing day (fractions 0-1).
    [ObservableProperty] private double _lineToday;
    [ObservableProperty] private double _lineEarlyStart;
    [ObservableProperty] private double _lineEarlyEnd;
    [ObservableProperty] private string _lineStartText = "";
    [ObservableProperty] private string _lineEarlyText = "";
    [ObservableProperty] private string _lineEndText = "";
    [ObservableProperty] private string _when = "";
    [ObservableProperty] private IBrush _whenBrush = Grey;
    [ObservableProperty] private string _hoursText = "";
    [ObservableProperty] private IBrush _hoursBrush = SquadHeaderModel.SoftGreen;
    [ObservableProperty] private IBrush _actionsBorder = SquadHeaderModel.Gold;
    [ObservableProperty] private IReadOnlyList<RecruitActionButton> _actions = Array.Empty<RecruitActionButton>();
    [ObservableProperty] private IReadOnlyList<string> _log = Array.Empty<string>();
    public bool HasSchools => Schools.Count > 0;
    public bool HasWeighs => Weighs.Count > 0;
    public bool HasWeighsEmpty => WeighsEmpty.Length > 0;
    public bool HasLog => Log.Count > 0;
    partial void OnSchoolsChanged(IReadOnlyList<RecruitSchoolLine> value) => OnPropertyChanged(nameof(HasSchools));
    partial void OnWeighsChanged(IReadOnlyList<RecruitWeighLine> value) => OnPropertyChanged(nameof(HasWeighs));
    partial void OnWeighsEmptyChanged(string value) => OnPropertyChanged(nameof(HasWeighsEmpty));
    partial void OnLogChanged(IReadOnlyList<string> value) => OnPropertyChanged(nameof(HasLog));

    /// <summary>What you did with each prospect this session, newest first (the page's action log).</summary>
    private readonly Dictionary<int, List<string>> _logs = new();
    private bool _loading;
    /// <summary>Who the line over the buttons was about, and the day.</summary>
    private Player? _replyTo;
    private DateOnly _replyOn;

    public override void Refresh() => Fill();

    /// <summary>Pick a prospect on the board: he shows on the right, the page stays.</summary>
    public void Pick(Player p) { Picked = p; Reply = ""; Fill(); PickOpened?.Invoke(); }
    /// <summary>Run 599: the view brings the man just picked into sight (on a narrow page he is under the list).</summary>
    public event Action? PickOpened;

    [RelayCommand] private void OpenProfile() { if (Picked is { } p) Shell.ShowPlayerCard(p); }
    [RelayCommand] private void OpenCollegeRecruiting() => Shell.Navigate("College");

    private int Year { get; set; }

    private void Fill()
    {
        _loading = true;
        try { FillAll(); }
        finally { _loading = false; }
    }

    private void FillAll()
    {
        var s = Session;
        if (_replyTo != Picked || _replyOn != s.Today) Reply = "";   // what was said to another man, or last week, is over
        Board.Clear();
        if (s.TrailOpen && s.TrailWorld is { } trail && trail.RecruitingClass(s.Today) is var cls && (!_viewSettled || _viewYear != cls))
        {
            var mine = s.HumanTeam.Id;
            if (_viewYear != cls && _viewYear != 0) _viewPicked = false;
            _viewSettled = true; _viewYear = cls;   // once a visit: the first call you make from "Best fits" doesn't turn the page
            string opens = _viewPicked ? View : trail.ClassOf(cls).Select(p => trail.Recruits[p.Id]).Any(r => r.CourtedBy == mine && (r.OnBoard || r.Offered) || r.CommittedTo == mine)
                ? "My board" : "Best fits";
            if (opens != View) { View = opens; Picked = null; }   // the man looked at on the other list isn't on this one
        }
        Filters = Views.Select(v => new RecruitFilter(v, v == View, v == View ? SquadHeaderModel.Gold : PillBg, v == View ? GoldInk : Grey,
            v == View ? SquadHeaderModel.Gold : PillLine, new RelayCommand(() => View = v))).ToList();
        if (!s.TrailOpen || s.TrailWorld is not { } c)
        {
            ClosedText = s.InCollege && s.Employed ? "This career's college world predates high-school recruiting." : "Only a college coach recruits high-schoolers.";
            Tiles = Array.Empty<RecruitTile>(); Picked = null; Headline = ""; ClearCurrent();
            return;
        }
        ClosedText = "";
        AssistantRecruits = s.Delegated.Recruiting;
        OnPropertyChanged(nameof(AssistantText)); OnPropertyChanged(nameof(AssistantBrush)); OnPropertyChanged(nameof(AssistantBorder)); OnPropertyChanged(nameof(AssistantBg));
        var me = s.HumanTeam;
        var today = s.Today;
        Year = c.RecruitingClass(today);
        Heading = $"Recruiting · Class of {Year}";
        var board = c.BoardFor(Year);
        var ranks = c.PrestigeRanks();

        var fits = View == "Best fits" ? c.BestFits(me, Year, board, MaxRows) : default;
        IEnumerable<(Player p, Recruit r)> rows = View == "Best fits" ? fits.Rows
            : c.ClassOf(Year).Select(p => (p, r: c.Recruits[p.Id])).Where(x => View switch
            {
                "My board" => x.r.CourtedBy == me.Id && (x.r.OnBoard || x.r.Offered) || x.r.CommittedTo == me.Id,
                "Leaning to you" => x.r.CourtedBy == me.Id && x.r.CommittedTo == null && (x.r.OnBoard || x.r.Offered) && c.LeaningTo(x.p, x.r, board) == me,
                "Committed" => x.r.CommittedTo == me.Id,
                "5-star" => x.r.Stars == 5,
                "4-star" => x.r.Stars == 4,
                _ => true,
            }).OrderBy(x => x.r.CommittedTo == null ? 0 : 1).ThenBy(x => x.r.Rank);
        var list = rows.Take(MaxRows).ToList();
        if (Picked != null && c.RecruitOf(Picked) is { } pr && pr.ClassOf == Year && !list.Any(x => x.p == Picked) && View == "My board")
            list.Add((Picked, pr));   // a prospect you just took off your board stays on screen until you pick another
        if (Picked == null || c.RecruitOf(Picked) is not { } keep || keep.ClassOf != Year) { Picked = list.FirstOrDefault().p; Reply = ""; }
        foreach (var (p, r) in list) Board.Add(Row(c, me, p, r, board, ranks, today));
        EmptyText = Board.Count > 0 ? "" : View switch
        {
            "My board" => $"Your board for the Class of {Year} is empty. Open \"Best fits\" and call or offer the prospects you want.",
            "Leaning to you" => "Nobody on your board leans to you yet: calls, visits and an offer move them.",
            "Committed" => $"Nobody in the Class of {Year} has committed to you yet. A prospect can only commit once you've offered.",
            _ => $"No prospects in \"{View}\" for the Class of {Year}.",
        };
        FitsNote = View == "Best fits" ? CollegeWorld.BestFitsLine(fits.Willing, Board.Count) : "";   // H276 (run 560)
        BoardNote = View != "Best fits" && Board.Count >= MaxRows ? $"The first {MaxRows} by rank." : "";

        FillTiles(c, me, board, today);
        FillHeadline(c, me, board, ranks, today);
        FillCurrent(c, me, board, ranks, today);
    }

    private RecruitBoardRow Row(CollegeWorld c, Team me, Player p, Recruit r, CollegeWorld.ClassBoard board, Dictionary<int, int> ranks, DateOnly today)
    {
        bool ours = r.CourtedBy == me.Id;
        double interest = CollegeWorld.InterestIn(r, me);
        double? moved = ours ? c.InterestSinceMonday(p, r, me, today) : null;
        string delta = moved is { } d && Math.Abs(d) >= 0.5 ? (d > 0 ? $"▲{d:0}" : $"▼{-d:0}") : "";
        var st = c.Standing(me, p, r, board, ranks);
        var (chip, bg, fg) = ChipFor(c, me, p, r, st, board, today);
        var crests = r.CommittedTo is { } to && c.Program(to) is { } at
            ? new List<RecruitCrest> { new(at, at == me ? SquadHeaderModel.Gold : Brushes.Transparent, $"Committed to {at.FullName}") }
            : st.TopThree.Select((t, i) => new RecruitCrest(t, t == me ? SquadHeaderModel.Gold : Brushes.Transparent, $"{i + 1}. {t.FullName}{(t == me ? " (you)" : "")}")).ToList();
        string tip = $"{p.Name}: your interest {interest:0} of 100"
            + (moved is { } m ? $" ({(m >= 0 ? "+" : "−")}{Math.Abs(m):0} since Monday)" : ours ? " (the move since Monday shows from the next full week after a load)" : "")
            + $". No. {r.Rank} in the Class of {r.ClassOf}. Top three schools by appeal today.";
        return new RecruitBoardRow(p, p.PrimaryPosition.ToString(), CollegeCards.On(r.Stars), CollegeCards.Off(r.Stars), CollegeCards.StarEdge(r.Stars),
            interest, InterestBar(interest), delta, moved > 0 ? SquadHeaderModel.SoftGreen : SquadHeaderModel.SoftRed, $"No. {r.Rank}",
            chip, bg, fg, crests, p == Picked, new RelayCommand(() => Pick(p)), tip);
    }

    /// <summary>H667 (run 492): the OFFERS OUT tile's value once the class is full ("1 held").</summary>
    public static string OffersHeld(int offersOut) => $"{offersOut} held";

    /// <summary>H667 (run 492): a held offer's place on the card once the class is full ("1st on his list · no place left").</summary>
    public static string HeldPlace(int place) => $"{RecruitingText.Ordinal(place)} on his list · no place left";

    /// <summary>The board row's chip: committed, no offer yet, leaning to you, or your place.</summary>
    private static (string Text, IBrush Bg, IBrush Fg) ChipFor(CollegeWorld c, Team me, Player p, Recruit r, BoardStanding st, CollegeWorld.ClassBoard board, DateOnly today)
    {
        if (r.CommittedTo is { } to)
        {
            bool signed = CollegeWorld.Signed(r, today);
            return to == me.Id ? (signed ? "SIGNED WITH YOU" : "COMMITTED TO YOU", ChipGreenBg, SquadHeaderModel.SoftGreen)
                : ($"{(signed ? "SIGNED" : "TO")} {c.Program(to)?.City.ToUpperInvariant()}", ChipRedBg, SquadHeaderModel.SoftRed);
        }
        bool offered = r.CourtedBy == me.Id && r.Offered;
        if (offered && !st.CanPick) return ("OFFERED · NO PLACE LEFT", ChipAmberBg, SquadHeaderModel.SoftAmber);   // review: your class filled after the offer
        if (!offered)
            return board.Open[me.Id] <= 0 ? ("NO OFFER · NO PLACE LEFT", ChipAmberBg, SquadHeaderModel.SoftAmber)
                : ($"NO OFFER · COULD BE {RecruitingText.Ordinal(st.Place).ToUpperInvariant()}", ChipAmberBg, SquadHeaderModel.SoftAmber);
        if (st.Place == 1) return ("LEANING TO YOU", ChipGreenBg, SquadHeaderModel.SoftGreen);
        return st.Place <= CollegeWorld.TopSchools ? ($"YOU: {RecruitingText.Ordinal(st.Place).ToUpperInvariant()} · TOP {CollegeWorld.TopSchools}", ChipGreyBg, Grey)
            : ($"YOU: {RecruitingText.Ordinal(st.Place).ToUpperInvariant()}", ChipGreyBg, SquadHeaderModel.SoftRed);
    }

    /// <summary>The mock-up's interest bar: green 60+, grey 35–59, amber under 35.</summary>
    public static IBrush InterestBar(double i) => i >= 60 ? SquadHeaderModel.Green : i >= 35 ? BarGrey : SquadHeaderModel.Amber;

    private void FillTiles(CollegeWorld c, Team me, CollegeWorld.ClassBoard board, DateOnly today)
    {
        var s = Session;
        int hours = s.TrailHoursLeft, open = c.OpenScholarships(me, Year), outNow = c.OffersOut(me, Year), limit = c.OfferLimit(me, Year);
        int roster = me.Roster.Count, seniors = me.Roster.Count(p => PlayerViewModel.ShownClass(s, p)?.Short == "Sr");
        var commits = c.ClassOf(Year).Where(p => c.Recruits[p.Id].CommittedTo == me.Id).OrderBy(p => c.Recruits[p.Id].Rank).ToList();
        var ranking = c.ClassRanking(Year);
        int our = ranking.FindIndex(x => x.Program == me);
        var (leaning, _) = CollegeViewModel.OffersLeaning(c, me, Year, board);
        var events = new List<(DateOnly Day, string Name, string Sub)>
        {
            (CollegeWorld.CommitmentsOpen(Year), "Commitments open", "Seniors can commit and take official visits"),
            (CollegeWorld.EarlySigningStart(Year), "Early period", $"{CollegeWorld.EarlySigningStart(Year):MMM d}–{CollegeWorld.EarlySigningEnd(Year):MMM d} · the best decide"),
            (CollegeWorld.EarlySigningEnd(Year).AddDays(1), "Early period ends", "Verbal commits signed then are binding"),
            (new DateOnly(Year, 3, 1), "Spring rush", "Everyone left decides faster in March and April"),
            (CollegeWorld.SigningDay(Year), "Signing day", $"{CollegeWorld.SigningDay(Year):MMM d} · any school with a place can sign the rest"),
        };
        var next = events.Where(e => e.Day >= today).OrderBy(e => e.Day).FirstOrDefault();
        int days = next.Name == null ? 0 : next.Day.DayNumber - today.DayNumber;
        Tiles = new List<RecruitTile>
        {
            new("COACH HOURS", $"{hours} / {CollegeWorld.WeeklyHours}", hours > 8 ? SquadHeaderModel.SoftGreen : hours > 0 ? SquadHeaderModel.SoftAmber : SquadHeaderModel.SoftRed,
                s.Delegated.Recruiting ? "Your assistant spends what you leave" : "Unspent hours are lost on Monday",
                hours > 8 ? SquadHeaderModel.Green : hours > 0 ? SquadHeaderModel.Amber : SquadHeaderModel.Red,
                $"Hours for calls, visits and offers this week; they refill to {CollegeWorld.WeeklyHours} each Monday (study hall holds some back)."),
            new("SCHOLARSHIPS", $"{open} open", open == 0 ? SquadHeaderModel.SoftAmber : Grey, // H566 (bug run B11): the limit the number comes from ("3 open · 15 on the roster · 4 seniors leave" didn't add up).
                open == 0 ? $"All {CollegeWorld.Scholarships} are taken" : $"of {CollegeWorld.Scholarships} · {seniors} senior{(seniors == 1 ? "" : "s")} leave",
                open == 0 ? SquadHeaderModel.Amber : SquadHeaderModel.Line, $"Places left in the Class of {Year}: {CollegeWorld.Scholarships} scholarships, less the players who stay on one and the commitments. Walk-ons don't count. {roster} on the roster today."),
            // H667 (run 492): with no place left the offers out are held, not live ("1 of 0 · 1 leaning elsewhere" sat beside a
            // card reading "leaning to you"): the tile says so, as the trail's chip does (H83).
            open <= 0 && outNow > 0
                ? new RecruitTile("OFFERS OUT", OffersHeld(outNow), SquadHeaderModel.SoftAmber, "No place left in the class", SquadHeaderModel.Amber,
                    "Your class is full, so the offers still out are held: those prospects can't commit to you unless a place opens.")
                // H1056 (bug run B10): the limit can fall under the offers already out, as open places go: "5 of 4" needs its reason.
                : outNow > limit ? new RecruitTile("OFFERS OUT", $"{outNow} out", SquadHeaderModel.SoftAmber, $"{outNow - limit} over the limit of {limit}: no new offers yet", SquadHeaderModel.Amber,
                    "You can have up to your open scholarships plus 3 offers out. You have fewer open places now than when you made these; they still stand.")
                : new RecruitTile("OFFERS OUT", $"{outNow} of {limit}", outNow >= limit && limit > 0 ? SquadHeaderModel.SoftAmber : Grey,
                leaning > 0 ? $"{leaning} leaning elsewhere" : "Up to open scholarships + 3", leaning > 0 ? SquadHeaderModel.Amber : SquadHeaderModel.Line,
                "You can have up to your open scholarships plus 3 offers out: not everyone says yes."),
            new("COMMITTED", commits.Count.ToString(), commits.Count > 0 ? SquadHeaderModel.SoftGreen : Grey,
                commits.Count == 0 ? "Nobody yet" : string.Join(", ", commits.Take(2).Select(p => $"{p.Name} ({p.PrimaryPosition}, {c.Recruits[p.Id].Stars}★)")) + (commits.Count > 2 ? $" +{commits.Count - 2}" : ""),
                commits.Count > 0 ? SquadHeaderModel.Green : SquadHeaderModel.Line, "Verbal commitments and signatures in the class you're recruiting. Until a man signs another school can still turn him: call him yourself, your assistant doesn't."),
            new("CLASS RANK", our >= 0 ? $"No. {our + 1}" : "–", our is >= 0 and < 25 ? SquadHeaderModel.SoftGreen : our >= 0 ? SquadHeaderModel.SoftAmber : Grey,
                our >= 0 ? $"{ranking[our].Points} pts · of {ranking.Count}" + (c.RaceMove(me.Id, Year, our + 1, today) is { Length: > 0 } mv ? $" · {mv}" : "") : "No commitments yet", our is >= 0 and < 25 ? SquadHeaderModel.Green : SquadHeaderModel.Amber,
                "The class rankings: points for each commitment by stars."),
            new("NEXT ON THE TRAIL", next.Name ?? "Next class", days <= 14 && next.Name != null ? SquadHeaderModel.SoftAmber : Grey,
                next.Name == null ? $"The Class of {Year + 1} opens after signing day" : $"{next.Sub} · {(days == 0 ? "today" : days == 1 ? "1 day" : $"{days} days")}",
                days <= 14 && next.Name != null ? SquadHeaderModel.Amber : SquadHeaderModel.Line, "The recruiting year's calendar."),
        };
    }

    private void FillHeadline(CollegeWorld c, Team me, CollegeWorld.ClassBoard board, Dictionary<int, int> ranks, DateOnly today)
    {
        // The most urgent target: on your board, uncommitted, the soonest likely decision (then the best ranked).
        var mine = c.ClassOf(Year).Select(p => (p, r: c.Recruits[p.Id]))
            .Where(x => x.r.CourtedBy == me.Id && (x.r.OnBoard || x.r.Offered) && x.r.CommittedTo == null)
            .Select(x => (x.p, x.r, by: CollegeWorld.LikelyDecisionBy(x.r, today)))
            .OrderBy(x => x.by ?? DateOnly.MaxValue).ThenBy(x => x.r.Rank).FirstOrDefault();
        if (mine.p == null)
        {
            Headline = c.Commits(me, Year) > 0 ? "Everyone on your board has decided. Open Best fits for more." : View == "Best fits" && Board.Count == 0 ? $"No scholarship is open for the Class of {Year}: nobody to call yet."
                : View == "Best fits" ? "Your board is empty: start with a call to one of these." : "Your board is empty: open Best fits and start with a call.";
            HeadlineBrush = SquadHeaderModel.Muted; return;
        }
        var st = c.Standing(me, mine.p, mine.r, board, ranks);
        string when = mine.by is { } by ? $"may decide by {by:MMM d}" : "likely waits for signing day";
        if (mine.r.Offered && !st.CanPick)
        {
            Headline = $"{mine.p.Name} {when}: your class is full, so he can't commit to you.";
            HeadlineBrush = SquadHeaderModel.SoftAmber; return;
        }
        if (mine.r.Offered && st.Place == 1)
        {
            Headline = $"{mine.p.Name} leans your way; he {when}.";   // H914 (run 564): "hold him to Mar 8" read like a deadline, and moved every week
            HeadlineBrush = SquadHeaderModel.SoftGreen;
        }
        else
        {
            // H673 (run 503): no nudge to offer when no scholarship is left in his class; say what an offer would take.
            Headline = mine.r.Offered ? $"{mine.p.Name} {when}: you are {RecruitingText.Ordinal(st.Place)}."
                : c.OpenScholarships(me, mine.r.ClassOf) <= 0 ? $"{mine.p.Name} {when}: no scholarship left in his class (one of yours would have to go)."
                : $"{mine.p.Name} {when}: no offer from you yet.";
            HeadlineBrush = SquadHeaderModel.SoftAmber;
        }
    }

    private void ClearCurrent()
    {
        CurPlayer = null; CurStarsOn = CurStarsOff = CurRanks = CurBio = CurYouth = CurYouthTip = CurProjection = CurPlace = CurChance = SchoolsNote = WeighsHeader = WeighsEmpty = When = HoursText = Hint = "";
        Schools = Array.Empty<RecruitSchoolLine>(); Weighs = Array.Empty<RecruitWeighLine>(); Actions = Array.Empty<RecruitActionButton>(); Log = Array.Empty<string>();
    }

    private void FillCurrent(CollegeWorld c, Team me, CollegeWorld.ClassBoard board, Dictionary<int, int> ranks, DateOnly today)
    {
        if (Picked is not { } p || c.RecruitOf(p) is not { } r) { ClearCurrent(); return; }
        bool ours = r.CourtedBy == me.Id;
        var (stateRank, posRank) = c.ClassPlaces(p, r);
        CurPlayer = p;
        CurStarsOn = CollegeCards.On(r.Stars); CurStarsOff = CollegeCards.Off(r.Stars); CurStarBrush = CollegeCards.StarEdge(r.Stars);
        CurRanks = $"No. {r.Rank} nationally · No. {stateRank} in {CollegeWorld.StateName(r.State)} · No. {posRank} at {p.PrimaryPosition}";
        CurBio = $"{PlayerRow.FormatHeight(p.HeightCm)} · {r.HighSchool}, {CollegeWorld.StateName(r.State)} · Class of {r.ClassOf}";
        var youth = Hardwood.Core.International.YouthHonours.Of(Session.World.International, p.Id);
        double coached = c.CoachedEdge(p.Id); // N4 (run 495): he played for you on a youth twelve
        CurYouth = youth.Count == 0 ? "" : Hardwood.Core.International.YouthHonours.CardText(youth) + (r.Buzz > 0 ? $" · the services' rating +{r.Buzz}" : "")
            + (coached > 0 ? $" · played for you (+{coached:0} appeal)" : "");
        CurYouthTip = youth.Count == 0 ? "" : string.Join("\n", youth.Select(x => x.Line))
            + $"\n\nYouth events add a little to how the recruiting services rate him (up to +{Hardwood.Core.International.YouthHonours.MaxBuzz} on their projection)."
            + (c.CoachedYouth.TryGetValue(p.Id, out var tie)
                ? $"\n\nHe played for you on {tie.Line}" + (tie.Events > 1 ? $" and {tie.Events - 1} other youth event{(tie.Events == 2 ? "" : "s")}" : "")
                  + $". He knows you: your program's appeal with him is {coached:0} higher (up to +{CollegeWorld.MaxCoachedEdge:0}: {CollegeWorld.CoachedFirst:0} for a youth event, 1 for each more, 1 for a medal together)."
                : "");
        var k = CollegeWorld.PriorityOf(p);
        CurProjection = $"Potential {c.Ceiling(p)} by 22 (trust this one; the recruiting services guess {r.Projection}) · cares most about {CollegeWorld.PriorityShort(k)} (★)";
        CurProjectionBrush = SquadHeaderModel.Muted;

        // Your standing and his schools (the outlook's own 2,000 draws).
        var o = c.Outlook(me, p, r, today, board);
        int open = c.OpenScholarships(me, r.ClassOf);
        bool offered = ours && r.Offered;
        bool done = r.CommittedTo != null;
        if (r.CommittedTo is { } to)
        {
            bool signed = CollegeWorld.Signed(r, today);
            var at = c.Program(to);
            CurPlace = to == me.Id ? (signed ? "Signed with you" : "Committed to you") : $"{(signed ? "Signed with" : "Committed to")} {at?.City}";
            CurPlaceBrush = to == me.Id ? SquadHeaderModel.SoftGreen : SquadHeaderModel.SoftRed;
            CurStandBorder = PillLine;
            CurChance = c.CommitmentText(r, today, me);
        }
        else
        {
            CurPlace = o.MyPlace == 1 ? "1st · leaning to you" : o.MyPlace <= CollegeWorld.TopSchools ? $"{RecruitingText.Ordinal(o.MyPlace)} · in his top {CollegeWorld.TopSchools}"
                : $"{RecruitingText.Ordinal(o.MyPlace)} · outside his top {CollegeWorld.TopSchools}";
            // H673 (run 503): with no place left in his class an offer can't put you on his list, so no green "Could be 1st".
            if (!offered) CurPlace = open <= 0 ? "No place left to offer" : $"Could be {RecruitingText.Ordinal(o.MyPlace)}";
            // H667 (run 492): a held offer with no place left can't become a commitment, so the card doesn't say "leaning to you".
            else if (open <= 0) CurPlace = HeldPlace(o.MyPlace);
            CurPlaceBrush = open <= 0 ? SquadHeaderModel.SoftAmber : o.MyPlace == 1 ? SquadHeaderModel.SoftGreen : o.MyPlace <= CollegeWorld.TopSchools ? SquadHeaderModel.SoftAmber : SquadHeaderModel.SoftRed;
            CurStandBorder = open <= 0 ? StandAmber : o.MyPlace == 1 ? StandGreen : o.MyPlace <= CollegeWorld.TopSchools ? StandAmber : StandRed;
            double interest = CollegeWorld.InterestIn(r, me);
            CurChance = open <= 0 ? $"No scholarship left in his class: {(offered ? "he holds your offer but can't commit to you" : "no offer can put you on his list")}. At today's appeal you'd be {RecruitingText.Pct(o.Mine.Chance)}."
                : !offered ? $"No offer, no commitment: offer him to be on his list. With one you'd be {RecruitingText.Pct(o.Mine.Chance)} today."
                : $"He'd pick you about {RecruitingText.Pct(o.Mine.Chance)} of the time if he chose today ({o.Considered} schools can take him). Your interest: {interest:0} of 100 (each point is worth {CollegeWorld.WeightOf(r):0.##} with a {r.Stars}-star).";
        }
        var lines = new List<RecruitSchoolLine>();
        if (!done)
        {
            int n = 0;
            foreach (var x in o.Schools)
            {
                n++;
                bool you = x.Program == me;
                lines.Add(SchoolLine(n, x.Program, you ? x.Program.FullName : x.Program.FullName, x.Chance, you, n == 1, n == CollegeWorld.TopSchools && o.Schools.Count > CollegeWorld.TopSchools));
            }
            if (!o.Schools.Any(x => x.Program == me))
                lines.Add(SchoolLine(o.MyPlace, me, me.FullName, o.Mine.Chance, true, false, false, open <= 0 ? "No place left" : "No offer yet"));   // H842 (run 550): the long names cut it
        }
        Schools = lines;
        SchoolsNote = done ? "" : "The line marks his top 5. He picks the school he likes most, with a little luck."
            + (offered || open <= 0 ? "" : " The other schools' chances are without your offer.")   // review of run B15: they are drawn without you, so one can read higher than yours
            + (o.OthersChance >= 0.005 ? $" The other {o.Considered - o.Schools.Count} schools: {RecruitingText.Pct(o.OthersChance)} between them." : "");

        // What he weighs: you against the leader (or the best school after you).
        var rival = o.Schools.Select(x => x.Program).FirstOrDefault(x => x != me);
        var weighs = new List<RecruitWeighLine>();
        if (rival != null && !done)
        {
            var mine = c.AppealBreakdown(me, p, r, board, ranks);
            var theirs = c.AppealBreakdown(rival, p, r, board, ranks);
            string star = FactorOf(k);
            foreach (var (factor, you) in mine)
            {
                double them = theirs.FirstOrDefault(x => x.Factor == factor).Value;
                if (Math.Abs(you) < 0.05 && Math.Abs(them) < 0.05) continue;
                double d = you - them;
                bool cares = factor == star;
                var (tag, tbg, tfg) = Math.Abs(d) < 0.5 ? ("Even", ChipGreyBg, Grey) : d > 0 ? ("You lead", ChipGreenBg, SquadHeaderModel.SoftGreen) : ("Behind", ChipRedBg, SquadHeaderModel.SoftRed);
                weighs.Add(new RecruitWeighLine(RecruitingText.Cap(factor) + (cares ? " ★" : ""), $"You {RecruitingText.Num(you)} · {rival.City} {RecruitingText.Num(them)}",
                    tag, tbg, tfg, cares ? FontWeight.Bold : FontWeight.SemiBold,
                    $"{RecruitingText.Cap(factor)}: what it adds to each school's appeal with him today" + (cares ? " (he cares most about it, so it weighs more)" : "")));
            }
            WeighsHeader = $"WHAT HE WEIGHS · YOU AGAINST {rival.City.ToUpperInvariant()}";
        }
        else WeighsHeader = "WHAT HE WEIGHS";
        Weighs = weighs;
        WeighsEmpty = weighs.Count > 0 ? "" : done ? "His decision is made." : "No other school is recruiting him yet.";

        // When he decides: Sep 1 → the early period → signing day, today marked.
        var start = CollegeWorld.CommitmentsOpen(r.ClassOf);
        var end = CollegeWorld.SigningDay(r.ClassOf);
        double span = end.DayNumber - start.DayNumber;
        double F(DateOnly d) => Math.Clamp((d.DayNumber - start.DayNumber) / span, 0, 1);
        LineToday = F(today); LineEarlyStart = F(CollegeWorld.EarlySigningStart(r.ClassOf)); LineEarlyEnd = F(CollegeWorld.EarlySigningEnd(r.ClassOf));
        LineStartText = $"{start:MMM d}";
        LineEarlyText = $"Early period {CollegeWorld.EarlySigningStart(r.ClassOf):MMM d}-{CollegeWorld.EarlySigningEnd(r.ClassOf):%d}";
        LineEndText = $"Signing day {end:MMM d}";
        var by = CollegeWorld.LikelyDecisionBy(r, today);
        int left = by is { } b ? b.DayNumber - today.DayNumber : int.MaxValue;
        When = done ? "Decided." : by is { } dby
            ? $"Likely decides by {dby:MMM d}{(InEarly(dby, r.ClassOf) ? " (the early period)" : dby.Month is 3 or 4 ? " (the spring rush)" : "")}." + (left <= 14 ? $" {left} day{(left == 1 ? "" : "s")} to make your move." : "")
            : $"Likely waits for signing day ({end:MMM d}).";
        WhenBrush = !done && left <= 14 ? SquadHeaderModel.SoftAmber : Grey;

        // Recruit him: each action with its cost and effect, greyed with the reason.
        int hours = Session.TrailHoursLeft;
        HoursText = $"{hours} of {CollegeWorld.WeeklyHours} coach hours left this week";
        HoursBrush = hours > 8 ? SquadHeaderModel.SoftGreen : hours > 0 ? SquadHeaderModel.SoftAmber : SquadHeaderModel.SoftRed;
        ActionsBorder = done && r.CommittedTo == me.Id ? PillLine : SquadHeaderModel.Gold;
        string? closed = Closed(c, p, r, today);
        double pitch = ours ? c.PitchFactor(me, p, r) : 1;
        double scale = CollegeWorld.ContactScale(r);
        double have = CollegeWorld.InterestIn(r, me);
        double Capped(double g) => Math.Min(100, have + g) - have;   // review: the core's Gain caps at 100
        int calls = ours ? r.Calls : 0;
        int outNow = c.OffersOut(me, r.ClassOf), limit = c.OfferLimit(me, r.ClassOf);
        var acts = new List<RecruitActionButton>
        {
            Act("Offer a scholarship", "Offered ✓", offered, CollegeWorld.OfferHours,
                r.OfferPulled && ours ? "No new lift (you pulled an offer once)" : $"{Gain(Math.Min(100, CollegeWorld.InterestIn(r, me) + 8 * scale) - CollegeWorld.InterestIn(r, me))} · puts you on his list",
                $" · uses an offer ({Math.Max(0, limit - outNow)} of {limit} left)",
                offered ? "He has your offer" : closed ?? (limit == 0 ? "No scholarships left in his class" : outNow >= limit ? "No offers left: take a man off your board to pull his" : null),
                hours, () => Session.OfferProspect(p), "Offer"),
            Act("Call him", "Called this week ✓", ours && r.CalledWeek == CollegeWorld.MondayOf(today), CollegeWorld.CallHours,
                $"{Gain(Capped(5 / (1 + calls * 0.25) * scale * pitch))} · less each call", " · once a week",
                ours && r.CalledWeek == CollegeWorld.MondayOf(today) ? "Once a week" : closed, hours, () => Session.CallProspect(p), "Call"),
            Act("Home visit", "Home visit done ✓", ours && r.HomeVisit, CollegeWorld.HomeVisitHours, Gain(Capped(12 * scale * pitch)), " · once",
                ours && r.HomeVisit ? "Done this season" : closed, hours, () => Session.HomeVisitProspect(p), "Home visit"),
            Act("Official visit", ours && r.VisitGame is { } vg ? $"Visit booked: {vg:MMM d} ✓" : "Official visit done ✓", ours && r.OfficialVisit, CollegeWorld.OfficialVisitHours,
                ours && r.VisitGame is { } vg2 ? $"At your game on {vg2:ddd, MMM d}" : Gain(Capped(18 * scale * pitch)), " · a weekend on campus · once, from Sep 1",
                ours && r.OfficialVisit ? "Done" : closed ?? (today < CollegeWorld.CommitmentsOpen(r.ClassOf) ? $"Opens {CollegeWorld.CommitmentsOpen(r.ClassOf):MMM d}" : null),
                hours, () => Session.OfficialVisitProspect(p), "Official visit"),
        };
        // K75 B (run 439): or host his official visit at one of your next home games: the result and the crowd count.
        if (!(ours && r.OfficialVisit) && closed == null && today >= CollegeWorld.CommitmentsOpen(r.ClassOf))
            foreach (var g in c.VisitGames(me, r, today).Take(CollegeWorld.VisitGamesShown))
            {
                var day = g.Date;
                var (fill, count) = c.CrowdAt(g);
                string opp = c.Program(g.AwayId)?.City ?? "?";
                string lo = Gain(Capped(18 * scale * pitch * CollegeWorld.VisitResultLift(-6) * CollegeWorld.VisitCrowdLift(fill))),
                       hi = Gain(Capped(18 * scale * pitch * CollegeWorld.VisitResultLift(10) * CollegeWorld.VisitCrowdLift(fill)));
                acts.Add(Act($"Visit at {day:MMM d} v {opp}", "Booked ✓", false, CollegeWorld.OfficialVisitHours,
                    $"{lo.Replace(" interest", "")} to {hi} · {CollegeWorld.CrowdWord(fill)} (~{count:N0})", " · the result and crowd count",
                    null, hours, () => Session.BookVisitProspect(p, day), "Visit booked"));
            }
        Actions = acts;
        Hint = closed != null || open <= 0 || done || !acts.Any(a => a.Enabled) ? ""
            : offered ? "He has your offer. Calls and visits raise his interest until he decides."
            : "He can only choose you once he has your offer. Calls and visits raise his interest.";
        Log = _logs.TryGetValue(p.Id, out var lg) ? lg.ToList() : Array.Empty<string>();
    }

    private static bool InEarly(DateOnly d, int cls) => d >= CollegeWorld.EarlySigningStart(cls) && d <= CollegeWorld.EarlySigningEnd(cls);

    /// <summary>Why nobody can court him right now (signed, signing day passed, not a senior), as the trail says it in short.</summary>
    private static string? Closed(CollegeWorld c, Player p, Recruit r, DateOnly today)
    {
        if (r.CommittedTo is { } to && CollegeWorld.Signed(r, today)) return $"Signed with {c.Program(to)?.City}";
        if (today >= CollegeWorld.SigningDay(r.ClassOf)) return "Signing day has passed";
        if (c.NotASenior(p, r, today) != null) return "Seniors only";
        return null;
    }

    private static string Gain(double g) => g < 0.5 ? "+0 interest" : $"+{g:0} interest";

    /// <summary>One action button: the done label when done, greyed with <paramref name="block"/> (or "Not enough hours").</summary>
    private RecruitActionButton Act(string label, string doneLabel, bool isDone, int cost, string effect, string costExtra, string? block, int hours, Func<string> run, string verb)
    {
        string? why = block ?? (hours < cost ? "Not enough hours" : null);
        bool ok = why == null;
        string costText = $"{cost} hour{(cost == 1 ? "" : "s")}{costExtra}";
        return new RecruitActionButton(isDone ? doneLabel : label, ok || isDone ? effect : why!, ok ? SquadHeaderModel.SoftGreen : SquadHeaderModel.Muted, costText, ok,
            why ?? "", ok ? $"{label}: {costText}. {effect}." : why!, new RelayCommand(() => Do(run, verb), () => ok));
    }

    private void Do(Func<string> run, string verb)
    {
        if (Picked is not { } p || Session.TrailWorld?.RecruitOf(p) is not { } r) return;
        double before = CollegeWorld.InterestIn(r, Session.HumanTeam);
        string reply = run();
        double after = CollegeWorld.InterestIn(r, Session.HumanTeam);
        Reply = reply; _replyTo = p; _replyOn = Session.Today;
        if (!_logs.TryGetValue(p.Id, out var lg)) _logs[p.Id] = lg = new List<string>();
        lg.Insert(0, Math.Abs(after - before) >= 0.5 || verb is not ("Scout" or "Visit booked") ? $"{Session.Today:MMM d} · {verb}: interest {before:0} → {after:0}" : $"{Session.Today:MMM d} · {verb}: {reply}");
        if (lg.Count > 5) lg.RemoveAt(lg.Count - 1);
        Session.SaveNow();
        Fill();
        Shell.RefreshHeader();
        Shell.Guide.Refresh();   // run 598: an offer or a call may be the step the assistant was waiting for
    }

    private RecruitSchoolLine SchoolLine(int n, Team t, string name, double chance, bool you, bool leader, bool cut, string note = "") =>
        new(n, t, name, chance is > 0 and < 0.01 ? "<1%" : RecruitingText.Pct(chance), Math.Min(1, chance * 1.6) * 100, you ? SquadHeaderModel.Gold : leader ? BarGrey : BarDim,
            you ? SquadHeaderModel.SoftAmber : Grey, you ? FontWeight.ExtraBold : FontWeight.SemiBold, you ? ChipAmberBg : Brushes.Transparent, cut,
            $"{t.FullName}: he'd pick them {RecruitingText.Pct(chance)} of the time if he chose today", note);

    private static string FactorOf(RecruitPriority k) => k switch
    {
        RecruitPriority.Prestige => "prestige",
        RecruitPriority.Home => "home",
        RecruitPriority.PlayingTime => "playing time",
        _ => "winning",
    };

}

/// <summary>Run 345: small wording helpers shared by the Recruiting page.</summary>
public static class RecruitingText
{
    public static string Ordinal(int n) => CollegeViewModel.Ordinal(n);
    public static string Pct(double x) => x <= 0 ? "0%" : x < 0.01 ? "under 1%" : $"{x * 100:0}%";
    public static string Num(double x) => Math.Abs(x) < 0.05 ? "0" : x < 0 ? $"−{-x:0.#}" : $"{x:0.#}";
    public static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
