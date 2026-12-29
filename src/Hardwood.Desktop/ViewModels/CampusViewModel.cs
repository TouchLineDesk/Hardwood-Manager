using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Visual run V12: a number under the campus picture.</summary>
public sealed record CampusNumber(string Value, string Label, string Tip);

/// <summary>Visual run V12: a cloth in the row of banners.</summary>
public sealed record CampusCloth(string Count, string What, string Tip, IBrush Bg, IBrush Fg);

/// <summary>Visual run V12: a button that picks a building, lit while it is picked.</summary>
public sealed record CampusPlace(string Label, bool Active, IRelayCommand Go)
{
    public IBrush Bg => Active ? SquadHeaderModel.Gold : RecruitingViewModel.PillBg;
    public IBrush Fg => Active ? RecruitingViewModel.GoldInk : RecruitingViewModel.Grey;
    public IBrush Border => Active ? SquadHeaderModel.Gold : RecruitingViewModel.PillLine;
}

/// <summary>
/// Visual run V12 (`danny-campus-dec24`, slice 1; the mock-up's 'Watch it grow'): the college coach's campus, the Program page's second tab. One picture of the program as it stands (<see cref="CampusRead"/>), a card for the building picked with its
/// level and the Program page's own Build, game night on or off, and the banners. It decides nothing: building goes through <see cref="Hardwood.Core.Season.GameSession.BuildProgramFacility"/>, as on the Program page.
/// </summary>
public sealed partial class CampusViewModel : PageViewModel
{
    /// <param name="visit">Another program to look round (visual run V13), or null for your own.</param>
    public CampusViewModel(MainViewModel shell, Team? visit = null) : base(shell) { _visit = visit; }
    public override string Title => _visit == null ? MainViewModel.CampusPage : "Campus visit";

    private static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));
    private static readonly IBrush Track = B("#1D222C");

    [ObservableProperty] private bool _isOpen;
    [ObservableProperty] private string _headline = "";
    [ObservableProperty] private IReadOnlyList<ViewTab> _tabs = Array.Empty<ViewTab>();
    [ObservableProperty] private CampusRead? _read;
    [ObservableProperty] private bool _night;
    [ObservableProperty] private CampusSpot? _picked;
    [ObservableProperty] private IReadOnlyList<CampusPlace> _places = Array.Empty<CampusPlace>();
    [ObservableProperty] private IReadOnlyList<CampusNumber> _numbers = Array.Empty<CampusNumber>();
    [ObservableProperty] private IReadOnlyList<CampusCloth> _banners = Array.Empty<CampusCloth>();
    [ObservableProperty] private string _nextLine = "";
    [ObservableProperty] private string _reply = "";
    // The picked building's card.
    [ObservableProperty] private string _cardName = "";
    [ObservableProperty] private string _cardLevel = "";
    [ObservableProperty] private string _cardText = "";
    [ObservableProperty] private string _cardReason = "";
    [ObservableProperty] private string _buildLabel = "";
    [ObservableProperty] private bool _canBuild;
    [ObservableProperty] private bool _hasBuild;
    [ObservableProperty] private IReadOnlyList<IBrush> _pips = Array.Empty<IBrush>();
    [ObservableProperty] private IBrush _buildBg = Track;
    [ObservableProperty] private IBrush _buildFg = RecruitingViewModel.Grey;

    public bool HasCard => Picked != null && IsOpen;
    public bool HasReply => Reply.Length > 0;
    public bool HasReason => CardReason.Length > 0;
    public bool HasBanners => Banners.Count > 0;
    public string NightLabel => Night ? "Show the day" : "Show game night";
    partial void OnReplyChanged(string value) => OnPropertyChanged(nameof(HasReply));
    partial void OnCardReasonChanged(string value) => OnPropertyChanged(nameof(HasReason));
    partial void OnBannersChanged(IReadOnlyList<CampusCloth> value) => OnPropertyChanged(nameof(HasBanners));
    partial void OnNightChanged(bool value) => OnPropertyChanged(nameof(NightLabel));
    partial void OnPickedChanged(CampusSpot? value) { if (value != null) { Playing = false; Customizing = false; } Reply = ""; Card(); }
    [RelayCommand] private void ToggleNight() => Night = !Night;
    [RelayCommand] private void CloseCard() => Picked = null;

    public static string NameOf(CampusSpot s) => s switch { CampusSpot.Arena => "Arena", CampusSpot.Practice => "Practice gym", CampusSpot.Street => "Main Street", CampusSpot.Hall => "Hall of Fame", CampusSpot.Walk => "Plaque walk", _ => "Academic center" };

    /// <summary>The Program page's two views.</summary>
    public static IReadOnlyList<ViewTab> TabsFor(MainViewModel shell, bool campus) => new[]
    {
        new ViewTab("Overview", !campus, new RelayCommand(() => shell.Navigate("Program"))),
        new ViewTab("Campus", campus, new RelayCommand(() => shell.Navigate(MainViewModel.CampusPage))),
    };

    private DateOnly _day; private int _team;
    public override void Refresh()
    {
        var s = Session;
        Playing = false; if (_visit != null) { RefreshVisit(s, _visit); return; }
        IsOpen = s.HasProgramBuilding; Tabs = TabsFor(Shell, true);
        if (!IsOpen) { Headline = "Only a college coach has a campus."; Read = null; SetFrames(null); Card(); return; }
        _ = s.MyProgramBooks;   // as the Program page: the books are set up before anything is bought
        var t = s.HumanTeam; var line = CampusTimeline.Of(s); var r = line.Frames[^1].Read; SetFrames(line);
        // A new day opens on its own hour: game night when there is a home game.
        if (_day != s.Today || _team != t.Id) { Night = r.Tonight; ArenaNote = ""; if (_team != t.Id) { Picked = null; Customizing = false; } Reply = ""; (_day, _team) = (s.Today, t.Id); }
        Show(r, t);
    }

    /// <summary>The page as it stands today: the picture, the headline, the numbers, the next home game and the banners.</summary>
    private void Show(CampusRead r, Team t)
    {
        var s = Session; Read = r;
        Headline = _visit != null ? r.Fading ? "The program is sliding, and the campus shows it." : "" : r.Pending is { } k ? $"{ProgramBuilding.Name(k)} level {LevelOf(r, k) + 1} is going up. It opens next summer." : SiteLine(r) is { Length: > 0 } rising ? rising : r.Fading ? "The program is sliding, and the campus shows it." : "";
        string rank = r.Rank is { } n ? $"No. {n}" : "Unranked";
        Numbers = new CampusNumber[]
        {
            new($"{r.Record.W}-{r.Record.L}", "Record", "This season"),
            new(rank, "Top 25", $"No. {r.PrestigeRank} in the country by prestige"),
            new($"{r.Seats:N0}", "Seats", r.ArenaName),
            new($"{r.Fill * 100:0}%", "Full, usual night", "An ordinary home game now. Winning, a Top 25 place and tradition fill it; a rival or a ranked visitor adds more."),
        };
        NextLine = r.Next is not { } g ? "No more home games this season." + LifeLine(r) : $"{(r.Tonight ? "Tonight" : $"Next at home, {g.Date:MMM d}")}: {s.World.College!.Program(g.AwayId)?.City ?? "a visitor"}, about {r.NextCrowd:N0} expected ({r.NextFill * 100:0}% full)."
            + (r.Camping ? " Students are camping out." : "") + LifeLine(r);
        Hang(r, t);
        Card();
    }

    private void Hang(CampusRead r, Team t) => Banners = r.Banners.Select(b => new CampusCloth(b.Count, b.What, b.Years, b.Best ? SquadHeaderModel.Gold : Cloth(t), b.Best ? RecruitingViewModel.GoldInk : ClothInk(t))).ToList();

    private static int LevelOf(CampusRead r, FacilityKind k) => k == FacilityKind.Arena ? r.Arena : r.Gym;
    private static IBrush Cloth(Team t) => B(t.PrimaryColor);
    private static IBrush ClothInk(Team t) => B(Hardwood.Core.Graphics.ClubIdentity.Luma(t.PrimaryColor) > .55 ? "#15181E" : "#FFFFFF");

    private void Card()
    {
        Places = new[] { CampusSpot.Arena, CampusSpot.Practice, CampusSpot.Center, CampusSpot.Street, CampusSpot.Hall, CampusSpot.Walk }.Concat(Read is { NewArena: > 0 } ? new[] { CampusSpot.Site } : Array.Empty<CampusSpot>()).Select(p => new CampusPlace(p == CampusSpot.Site ? SiteName(Read!) : NameOf(p), Picked == p, new RelayCommand(() => Picked = Picked == p ? null : p))).ToList();
        OnPropertyChanged(nameof(HasCard));
        if (Picked is not { } spot || Read is not { } r) return;
        Members = Array.Empty<CampusMember>(); MembersMore = ""; ShowAll = false;
        if (spot == CampusSpot.Street) { StreetCard(r); return; }
        if (spot == CampusSpot.Site) { if (r.NewArena > 0) SiteCard(r); else Picked = null; return; }   // (a day before it was begun has no site)
        if (spot == CampusSpot.Hall) { HallCard(r); return; } if (spot == CampusSpot.Walk) { WalkCard(r); return; }
        if (_visit != null || Past) { LookOnly(spot, r); return; }
        var s = Session; var t = s.HumanTeam; var books = s.MyProgramBooks; bool now = s.ProgramBuildsNow;
        FacilityKind? kind = spot switch { CampusSpot.Arena => FacilityKind.Arena, CampusSpot.Practice => FacilityKind.Practice, _ => null };
        int level = spot switch { CampusSpot.Arena => r.Arena, CampusSpot.Practice => r.Gym, _ => r.Center }, max = kind == null ? Academics.MaxCenter : 5; bool top = level >= max, pending = kind != null && books.Pending == kind;
        string? why = kind is { } k ? ProgramBuilding.Blocked(t, k) : Academics.CenterBlocked(books); long cost = kind is { } f ? ProgramBuilding.Cost(f, level) : Academics.CenterCost(level);
        CardName = Called(spot, r);
        CardLevel = level == 0 ? "Not built yet" : $"Level {level} of {max}" + (pending ? $", level {level + 1} going up" : "");
        CardText = spot switch
        {
            CampusSpot.Arena => $"{r.Seats:N0} seats. {CourtLine(r)}Each level you build: +{ProgramBuilding.ArenaAppeal:0} recruiting appeal.",
            CampusSpot.Practice => $"Each level you build: players grow faster (+{ProgramBuilding.GymEdge:0} training edge), +{ProgramBuilding.GymAppeal:0} recruiting appeal.",
            _ => $"Each level: every player's grades +{Academics.CenterLift:0.00}.",
        };
        Pips = Enumerable.Range(0, max).Select(i => i < level ? SquadHeaderModel.Gold : Track).ToList();
        HasBuild = !top; CanBuild = why == null; BuildLabel = $"Build level {level + 1} · {ProgramBuilding.Money(cost)}";
        CardReason = top ? spot == CampusSpot.Arena && r.NewArena == 0 ? "Nothing more to build here. A brand-new arena is planned on the Overview tab." : "Nothing more to build." : why ?? $"{(kind == null || now ? "Opens at once" : "Opens next summer")}. The booster fund has {ProgramBuilding.Money(books.Fund)}.";
        BuildBg = CanBuild ? SquadHeaderModel.Gold : Track; BuildFg = CanBuild ? RecruitingViewModel.GoldInk : RecruitingViewModel.Grey; BuildCommand.NotifyCanExecuteChanged();
    }

    private static string Called(CampusSpot spot, CampusRead r) => spot == CampusSpot.Arena ? r.ArenaName : spot == CampusSpot.Practice ? CollegeWorld.GivenGym(r.Program) ?? NameOf(spot) : NameOf(spot);
    private static string CourtLine(CampusRead r) => CollegeWorld.GivenCourt(r.Program) is { } court ? $"They play on {court}. " : "";

    private bool MayBuild() => CanBuild;
    [RelayCommand(CanExecute = nameof(MayBuild))]
    private void Build()
    {
        if (Picked is not { } spot || !CanBuild) return;
        string line = spot switch { CampusSpot.Arena => Session.BuildProgramFacility(FacilityKind.Arena), CampusSpot.Practice => Session.BuildProgramFacility(FacilityKind.Practice), _ => Session.BuildAcademicCenter() };
        Refresh(); Reply = line; Shell.RefreshHeader();
    }
}
