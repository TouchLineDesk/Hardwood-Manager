using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

public abstract class ViewModelBase : ObservableObject { }

/// <summary>A page inside the shell. Refresh() is called after every simulated day.</summary>
public abstract class PageViewModel : ViewModelBase
{
    public MainViewModel Shell { get; }
    public GameSession Session => Shell.Session!;
    public abstract string Title { get; }
    protected PageViewModel(MainViewModel shell) => Shell = shell;
    public abstract void Refresh();
}

public sealed partial class NavItem : ObservableObject
{
    public required string Name { get; init; }
    public required Func<PageViewModel> Factory { get; init; }
    /// <summary>Lucide icon name (see Controls.IconData).</summary>
    public string Icon { get; init; } = "";
    public IRelayCommand? Command { get; set; }
    [ObservableProperty] private bool _isActive;
    [ObservableProperty] private string _badge = "";
    /// <summary>Hidden when the page doesn't apply (a college coach has no transfers or pro offseason, C2).</summary>
    [ObservableProperty] private bool _isVisible = true;
}

public sealed partial class MainViewModel : ViewModelBase
{
    [ObservableProperty] private GameSession? _session;
    [ObservableProperty] private ViewModelBase? _currentPage;
    /// <summary>Run 241: a studio voice never carries on past its show.</summary>
    partial void OnCurrentPageChanged(ViewModelBase? oldValue, ViewModelBase? newValue)
    {
        // Review (run 241): a show left with Autorun on must not carry on speaking on the next page.
        if (oldValue is StudioShowViewModel show && !ReferenceEquals(oldValue, newValue)) show.Reel.Leave();
        if (oldValue is LiveGameViewModel live && !ReferenceEquals(oldValue, newValue)) live.HalftimeReel?.Leave();
        Hardwood.Desktop.Audio.StudioSpeech.StopAll();
        MatchDay = newValue is PreGameViewModel;
        if (newValue is TransactionsViewModel { Stale: true } market) market.Refresh();
        // Run 342: the profile card belongs to the page it was opened on.
        if (!ReferenceEquals(oldValue, newValue)) PlayerCard = null;
    }
    [ObservableProperty] private string _dateText = "";
    /// <summary>H332/H278 (run 318): the top bar's short forms at big text: the date without its weekday, the board's mood
    /// word alone and Continue without "(1 day)". The long forms stay in the tooltips.</summary>
    [ObservableProperty] private string _dateShort = "";
    [ObservableProperty] private string _jobShort = "";
    /// <summary>Run 318's review: the mood button's tooltip names whose confidence it is (the AD's in college), since at big
    /// text the button shows the mood word alone.</summary>
    [ObservableProperty] private string _jobTip = "Board approval rating: open the Board page";
    [ObservableProperty] private string _continueShort = "Continue";
    /// <summary>H396 (run 404): the board's mood in one word for the top bar at big text ("Under pressure" → "Pressure").</summary>
    public static string ShortMood(string mood) => mood == "Under pressure" ? "Pressure" : mood;
    partial void OnContinueTextChanged(string value)
    {
        ContinueShort = value == "Continue (1 day)" ? "Continue" : value;
        // H654 (run B4): the pages are filled before the header, so the two lines that name the button follow it.
        Guide?.SayNoTasks();
        if (_pages.GetValueOrDefault("Home") is HomeViewModel home) home.SayClear();
    }
    /// <summary>When the career was last saved (D74 B, #635): the game saves every 7 days, at phase changes and on quit.</summary>
    [ObservableProperty] private string _savedText = "";
    [ObservableProperty] private string _savedTip = "";
    [ObservableProperty] private string _teamText = "";
    [ObservableProperty] private string _recordText = "";
    [ObservableProperty] private string _phaseText = "";
    /// <summary>H396 (run 422): the stage line at big text (a league abroad by its short name).</summary>
    [ObservableProperty] private string _phaseShort = "";
    [ObservableProperty] private string _continueText = "Continue";
    /// <summary>H654 (run B4): "Press Continue when you're ready", by the words on the button ("Play Sep 5", "Skip to the summer").</summary>
    public string PlayOnLine => ContinueText.StartsWith("Continue", StringComparison.Ordinal) ? "Press Continue when you're ready."
        : ContinueText.EndsWith(" first", StringComparison.Ordinal) ? "" : $"Press \"{ContinueText}\" when you're ready.";
    /// <summary>What the button waits for when it can't play on: "The game waits for you: answer 1 first."</summary>
    public string HeldLine => $"The game waits for you: {char.ToLowerInvariant(ContinueText[0])}{ContinueText[1..]}.";
    [ObservableProperty] private string _nextGameText = "";
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _hasSession;
    [ObservableProperty] private bool _inSeason;
    /// <summary>Watch the human team's games live instead of simming them instantly.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(SimWeekTip)), NotifyPropertyChangedFor(nameof(NextGameTip))] private bool _liveGames = true;
    /// <summary>Run 600: the box decides what a game day's Continue does, so its words follow at once.</summary>
    partial void OnLiveGamesChanged(bool value) { if (Session != null && !InLiveGame && !IsBusy) RefreshHeader(); }
    /// <summary>Run 600: you play today and the game hasn't been played.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(SimWeekTip)), NotifyPropertyChangedFor(nameof(NextGameTip))] private bool _gameToday;
    /// <summary>Run 600: Continue's words on the day of a game you watch (the assistant's game-day step has the same button).</summary>
    public const string OpenGameText = "Open the game";
    /// <summary>N3b (run 327): the Watch games box shows in the season and while your nation's summer tournament holds the summer.</summary>
    [ObservableProperty] private bool _showWatch;
    [ObservableProperty] private bool _inLiveGame;
    /// <summary>Progress of the automatic portrait drawing (empty when up to date).</summary>
    [ObservableProperty] private string _portraitStatus = "";
    /// <summary>Run 353: the Pre-game page is up. It is full width, and its own buttons start the game, so the sidebar, Sim week,
    /// Next game and Continue step aside (Back leaves the page).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowSimButtons), nameof(ShowNextGameButton), nameof(ShowContinue))] private bool _matchDay;
    public bool ShowContinue => !InLiveGame && !MatchDay;
    public bool ShowSimButtons => InSeason && !InLiveGame && !InCollegeSpring && !MatchDay;
    /// <summary>H77 (run 107): a college coach's spring with no games left. Sim week and Next game go; Continue becomes
    /// "Skip to the summer" and plays every day up to the offseason in one press.</summary>
    [ObservableProperty] private bool _inCollegeSpring;
    partial void OnInCollegeSpringChanged(bool value) { OnPropertyChanged(nameof(ShowSimButtons)); OnPropertyChanged(nameof(ShowNextGameButton)); }
    public const string SkipToSummerText = "Skip to the summer";
    /// <summary>H766 (run 540): the button while National Signing Day is still ahead: the first press stops there.</summary>
    public const string ToSigningDayText = "Continue to signing day";

    /// <summary>H766 (run 540): the April signing day a college coach's spring still has ahead of it, or null. One press used to
    /// run past it, and the Signing Day board with it.</summary>
    public static DateOnly? SigningDayAhead(GameSession s) =>
        s.TrailOpen && CollegeSpring(s) && !Hardwood.Core.College.SigningDayShow.Ready(s.World.College)
        && Hardwood.Core.College.CollegeWorld.SigningDay(s.World.College!.SeniorClass) is var day && day >= s.Today ? day : null;

    /// <summary>H77: a college coach whose season is over (champion crowned, or May) and who has no game left to play.</summary>
    public static bool CollegeSpring(GameSession s) =>
        s.Employed && s.InCollege && s.Phase is SessionPhase.RegularSeason or SessionPhase.Postseason && s.Today.Month is >= 3 and <= 7
        && (s.World.College?.Season.ChampionId != null || s.Today.Month >= 5) && s.NextMyGame == null;
    /// <summary>
    /// Run 474 (H661): any club's season over before the summer opens (the summer waits for the NBA Finals, run 469): a college
    /// spring as before, and now a pro club out of the playoffs or a lower-tier or overseas club past its last game. Continue
    /// becomes "Skip to the summer" for all of them.
    /// </summary>
    public static bool WaitingForSummer(GameSession s) =>
        CollegeSpring(s) || (s.Employed && !s.InCollege && s.Phase is SessionPhase.RegularSeason or SessionPhase.Postseason && !s.InSummerTournament && s.MySeasonDone);

    /// <summary>Run 474 (H661): when the summer opens, in words ("when the NBA Finals end, in mid-June").</summary>
    public static string SummerOpensWords => $"when the {Hardwood.Core.Names.Brand.TopShort} Finals end, in mid-June";

    /// <summary>Next game needs a club (bug hunt H15): out of work, Sim week and Continue still move time on.</summary>
    [ObservableProperty] private bool _employed = true;
    /// <summary>H20 (run 72): out of the postseason there's no next game to sim to, so Next game goes too.</summary>
    [ObservableProperty] private bool _seasonOver;
    public bool ShowNextGameButton => ShowSimButtons && Employed && !SeasonOver;
    partial void OnEmployedChanged(bool value) => OnPropertyChanged(nameof(ShowNextGameButton));
    partial void OnSeasonOverChanged(bool value) => OnPropertyChanged(nameof(ShowNextGameButton));
    partial void OnInSeasonChanged(bool value) { OnPropertyChanged(nameof(ShowSimButtons)); OnPropertyChanged(nameof(ShowNextGameButton)); }
    partial void OnInLiveGameChanged(bool value) { OnPropertyChanged(nameof(ShowSimButtons)); OnPropertyChanged(nameof(ShowNextGameButton)); OnPropertyChanged(nameof(ShowContinue)); Guide?.LiveGame(value, UiScale.Current); }

    public ObservableCollection<NavItem> Nav { get; } = new();
    /// <summary>The assistant panel (decisions #115-118).</summary>
    public GuideViewModel Guide { get; }
    private readonly Dictionary<string, PageViewModel> _pages = new();

    public MainViewModel()
    {
        Guide = new GuideViewModel(this);
        CurrentPage = new StartViewModel(this);
        Portraits.PortraitService.Busy = () => IsBusy;
        Portraits.PortraitService.Instance.StatusChanged += () => PortraitStatus = Portraits.PortraitService.Instance.Status;
    }

    /// <summary>Bring player card portraits up to date (cheap when nothing changed). Skipped while a sim runs on another thread.</summary>
    public void RequestPortraits()
    {
        if (IsBusy) return;
        Portraits.PortraitService.Instance.Request(Session);
    }

    public void AttachSession(GameSession session)
    {
        Session = session;
        HasSession = true;
        // The top bar's last-save line follows every save, whichever page or thread made it (D74 B).
        session.Saved += () => Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (Session == session) (SavedText, SavedTip) = SaveLine(session); });
        Controls.PlayerCard.BackSource = pl => Hardwood.Core.Season.CollectorCard.BackOf(session, pl);
        Controls.PlayerCard.Today = () => session.Today;
        Controls.PlayerCard.ClassYear = p => PlayerViewModel.ShownClass(session, p)?.Short; // CS3 (run 127); H187 (run 184)
        Controls.PlayerCard.CollegePotential = session.CollegePotentialOf; // run 275: the card's PA badge reads the Roster table's number
        // The college Top 25 rank travels with the team (#528): logos and team links read it from the live poll.
        Controls.CollegeRank.Of = t => session.World.College is { } cw && t.Id >= Hardwood.Core.College.CollegeWorld.FirstId ? cw.Rank(t.Id) : null;
        Controls.Portraits.UseSave(session.Save?.Path);
        Graphics.LogoPackService.UseTeams(session.League.Teams.Concat(session.World.Clubs).Concat(session.World.College?.Programs ?? new List<Team>()));
        Portraits.PortraitService.Instance.Request(session);
        _pages.Clear();
        _pagesFor = session.HumanTeam;
        Nav.Clear();
        foreach (var (name, icon, factory) in new (string, string, Func<PageViewModel>)[]
        {
            ("Home", "LayoutDashboard", () => new HomeViewModel(this)),
            ("Inbox", "Inbox", () => new InboxViewModel(this)),
            ("Roster", "Users", () => new RosterViewModel(this)),
            ("Rotation", "Repeat", () => new RotationViewModel(this)),
            ("Tactics", "ClipboardList", () => new TacticsViewModel(this)),
            ("Recruiting", "Handshake", () => new RecruitingViewModel(this)),   // run 345: a college coach's own entry
            ("Invitationals", "Trophy", () => new InvitationalsViewModel(this)),   // run 392 (I1): a college coach's holiday events
            ("Squad", "HeartHandshake", () => new SquadViewModel(this)),
            ("Board", "Shield", () => new BoardViewModel(this)),
            ("Program", "GraduationCap", () => new ProgramViewModel(this)),   // run 345: the Board's place for a college coach
            (CampusPage, "GraduationCap", () => new CampusViewModel(this)),   // visual run V12: the Program page's second view
            (BlockPage, "Shield", () => new BlockViewModel(this)),   // visual run V14: the Board page's second view, for a pro coach
            ("Profile", "Trophy", () => new ProfileViewModel(this)), // run 278 (Danny's `-coach-profile` note)
            ("Staff & Training", "Dumbbell", () => new StaffViewModel(this)),
            ("Schedule & Results", "CalendarDays", () => new ScheduleViewModel(this)),
            (YearPage, "CalendarDays", () => new YearViewModel(this)),   // run 346: the Schedule page's "The year" view (college)
            ("Standings", "ListOrdered", () => new StandingsViewModel(this)),
            (CollegeStandingsPage, "ListOrdered", () => new CollegeStandingsViewModel(this)),   // run 346: a college coach's Standings
            ("Leagues", "Globe", () => new WorldViewModel(this)),
            ("College", "GraduationCap", () => new CollegeViewModel(this)),
            ("International", "Flag", () => new InternationalViewModel(this)),
            ("League Leaders", "ChartColumnIncreasing", () => new LeadersViewModel(this)),
            (AwardsRacePage, "Award", () => new AwardsRaceViewModel(this)),   // run 363: Standings' third tab
            (PlayoffRacePage, "ListOrdered", () => new PlayoffRaceViewModel(this)),   // run 517: Standings' fourth tab (the HSN race board)
            (PowerRankingsPage, "ListOrdered", () => new PowerRankingsViewModel(this)),   // run 531: a Standings tab (the HSN power rankings)
            (SeasonPreviewPage, "ListOrdered", () => new SeasonPreviewViewModel(this)),   // run 534: a Standings tab until the season is a week old (the HSN preview)
            (FinalsPage, "Trophy", () => new FinalsViewModel(this)),   // run 525: Standings' fifth tab, in June (the HSN Finals board)
            (BubbleWatchPage, "ListOrdered", () => new BubbleWatchViewModel(this)),   // run 518: a college coach's Standings tab (the HSN bubble board)
            ("Transactions", "ArrowLeftRight", () => new TransactionsViewModel(this)),
            ("Offseason", "Sun", () => new OffseasonViewModel(this)),
            ("Awards", "Award", () => new AwardsViewModel(this)),
            ("History", "History", () => new HistoryViewModel(this)),
            ("Settings", "Settings", () => new SettingsViewModel(this)),
        })
        {
            var item = new NavItem { Name = name, Icon = icon, Factory = factory };
            // Run 344 (Danny's Squad merge): one sidebar entry opens the Squad page on its Players tab (the national twelve with the
            // nation on); Roster and Rotation are its tabs and leave the sidebar.
            item.Command = item.Name == "Squad" ? new RelayCommand(() => Navigate(NationActive ? "Squad" : "Roster")) : new RelayCommand(() => Navigate(SidebarTarget(item.Name)));
            if (SquadTabs.Contains(item.Name) && item.Name != "Squad") item.IsVisible = false;
            if (item.Name is CampusPage or BlockPage or YearPage or CollegeStandingsPage or LeadersPage or AwardsRacePage or PlayoffRacePage or PowerRankingsPage or SeasonPreviewPage or FinalsPage or BubbleWatchPage) item.IsVisible = false;
            Nav.Add(item);
        }
        ThemeService.Apply(session.HumanTeam);
        Guide.NewSession();
        Navigate("Home");
        RefreshHeader();
    }

    public PageViewModel Page(string name)
    {
        if (!_pages.TryGetValue(name, out var page))
        {
            page = Nav.First(n => n.Name == name).Factory();
            _pages[name] = page;
            page.Refresh();
        }
        return page;
    }

    /// <summary>
    /// Bug hunt H52 (run 84): the pages that change your own club. Out of work they're hidden from the menu, and a link,
    /// a Home button or Back that leads to one opens the Board page (the open jobs) instead, so nothing you touch there
    /// can change the club you left (its rotation, game plan or training).
    /// H15b (run 93): Squad and Offseason too: out of work Squad's talks only answered "He isn't one of your players" and
    /// Offseason showed three blank tabs under "You aren't coaching a club".
    /// </summary>
    public static readonly IReadOnlySet<string> ClosedOutOfWork = new HashSet<string> { "Transactions", "Rotation", "Tactics", "Staff & Training", "Squad", "Offseason", "Recruiting", "Program", CampusPage, BlockPage };

    /// <summary>Run 344: the Squad page's three tabs (Players, Rotation, Morale), each its own page; the sidebar's "Squad" lights for all three.</summary>
    public static readonly IReadOnlySet<string> SquadTabs = new HashSet<string> { "Roster", "Rotation", "Squad" };
    /// <summary>The sidebar entry a page lights.</summary>
    public static string NavGroup(string page) => SquadTabs.Contains(page) ? "Squad" : page == YearPage ? "Schedule & Results" : page == CampusPage ? "Program" : page == BlockPage ? "Board" : page is CollegeStandingsPage or LeadersPage or AwardsRacePage or PlayoffRacePage or PowerRankingsPage or SeasonPreviewPage or FinalsPage or BubbleWatchPage ? "Standings" : page;
    /// <summary>Run 529: the History page on its Milestones tab (a link target, not a page of its own).</summary>
    public const string MilestonesPage = "Milestone chase";
    /// <summary>Run 530: the Profile page on its Year in review tab (a link target too).</summary>
    public const string YearReviewPage = "Year in review";
    /// <summary>Run 533: not a page of its own: the Awards page on the season in progress, which opens on the starters' reveal.</summary>
    public const string AllStarPage = "All-Star starters";
    /// <summary>Run 535: the College page on its Signing Day tab, up from signing day until the class enrols (a link target too).</summary>
    public const string SigningDayPage = "National Signing Day";
    /// <summary>Run 537: a retired number's banner on its club's Team page (a link target with the club and the man in it).</summary>
    public static string JerseyLink(Team club, int playerId) => $"{JerseyPrefix}{club.Id}:{playerId}";
    private const string JerseyPrefix = "jersey:";

    /// <summary>Run 538: a tournament's medal ceremony on the International page (a link target with the tournament in it).</summary>
    public static string MedalLink(Core.International.WorldCupRecord rec) => MedalPrefix + rec.Title;
    private const string MedalPrefix = "medals:";

    private void OpenJersey(string link)
    {
        var ids = link[JerseyPrefix.Length..].Split(':').Select(int.Parse).ToArray();
        if (Session is not { } s || (s.FindTeam(ids[0]) ?? s.World.College?.Programs.FirstOrDefault(t => t.Id == ids[0])) is not { } club) return;
        var page = new TeamViewModel(this, club);
        Open(page);
        page.ShowJersey(ids[1]);
    }
    /// <summary>Run 363 (`danny-pro-leaders-mockup-dec5`): the Standings page's other tabs.</summary>
    public const string LeadersPage = "League Leaders", AwardsRacePage = "Awards race", PlayoffRacePage = "Playoff race", PowerRankingsPage = "Power rankings", SeasonPreviewPage = "Season preview", FinalsPage = "The Finals", BubbleWatchPage = "Bubble watch";

    /// <summary>Visual run V12: the campus, the Program page's second view.</summary>
    public const string CampusPage = "Campus";
    /// <summary>Visual run V14: a pro club's block, the Board page's second view.</summary>
    public const string BlockPage = "The block";
    /// <summary>Run 346 (queue item 5): "The year", the Schedule page's first view for a college coach, and his Standings page
    /// (conference and Top 25, as drawn). Both are reached from the sidebar; links to "Schedule &amp; Results" and "Standings"
    /// still open those pages, which carry a switch back.</summary>
    public const string YearPage = "The year", CollegeStandingsPage = "College standings";

    /// <summary>The page a sidebar entry opens: for a college coach, Schedule opens on the year and Standings on his conference.</summary>
    public string SidebarTarget(string name) => Session is { Employed: true, InCollege: true } && Session.World.College != null
        ? name switch { "Schedule & Results" => YearPage, "Standings" => CollegeStandingsPage, _ => name }
        : name;

    /// <summary>True when this page is one of <see cref="ClosedOutOfWork"/> and you have no club.</summary>
    public bool IsClosed(string name) => Session is { Employed: false } && ClosedOutOfWork.Contains(name)
        && !(NationActive && FollowSwitch.Contains(name) && !ReferenceEquals(ActiveTeam, Session.HumanTeam));   // H389 (run 374): your nation's pages stay open

    [RelayCommand]
    public void Navigate(string name)
    {
        if (InLiveGame) return; // finish the game first
        if (name == MilestonesPage) { Navigate("History"); if (CurrentPage is HistoryViewModel h) h.Tab = HistoryViewModel.MilestonesTab; return; }   // run 529
        if (name == YearReviewPage) { Navigate("Profile"); if (CurrentPage is ProfileViewModel { HasYear: true } pf) pf.View = ProfileViewModel.YearTab; return; }   // run 530
        if (name == AllStarPage) { Navigate("Awards"); if (CurrentPage is AwardsViewModel aw) aw.OpenStars(); return; }   // run 533
        if (name == SigningDayPage) { Navigate("College"); if (CurrentPage is CollegeViewModel { HasSigning: true } cv) cv.Tab = CollegeViewModel.SigningTab; return; }   // run 535
        if (name.StartsWith(JerseyPrefix, StringComparison.Ordinal)) { OpenJersey(name); return; }   // run 537
        if (name.StartsWith(MedalPrefix, StringComparison.Ordinal)) { Navigate("International"); if (CurrentPage is InternationalViewModel iv) iv.OpenCeremonyOf(name[MedalPrefix.Length..]); return; }   // run 538
        if (IsClosed(name)) name = "Board";
        // N1b (run 325): the nation stays on only for the pages that follow the switch. Going anywhere else is going back to the
        // club, so the flag goes dark there and pressing it always shows something (run 324's finder: on Inbox or Schedule a lit
        // flag pressed "back to the club" changed nothing it could see).
        if (NationActive && !FollowSwitch.Contains(name)) DropNation();
        Controls.Portraits.Reload(); // pick up portraits rebuilt on disk
        RequestPortraits();
        var page = Page(name);
        if (page is RotationViewModel rv && !ReferenceEquals(CurrentPage, page)) rv.NewVisit();   // run 344: a new Reset point
        if (page is InboxViewModel ib && !ReferenceEquals(CurrentPage, page)) ib.NewVisit();   // K77 (run 501): opens on the newest worth reading
        if (page is RecruitingViewModel rec && !ReferenceEquals(CurrentPage, page)) rec.NewVisit();   // H955 (run 576)
        if (page is OffseasonViewModel so && !ReferenceEquals(CurrentPage, page)) so.NewVisit();   // H925 (run 568)
        page.Refresh();
        _back.Clear();
        CurrentPage = page;
        // Run 345: a college coach's Board page lights its sidebar entry, Program.
        string group = name == "Board" && Session is { Employed: true, InCollege: true } ? "Program" : NavGroup(name);
        foreach (var n in Nav) n.IsActive = n.Name == group;
        Guide.OnPage(name);
    }

    /// <summary>The Squad page's Morale tab with this man picked: his reasons and the talks.</summary>
    public void OpenTalk(Player p)
    {
        if (NationActive && Session?.HumanTeam.Roster.Contains(p) == true) DropNation();   // with the switch on your nation, Squad shows its twelve
        Navigate("Squad");
        if (CurrentPage is SquadViewModel sq && sq.Players.FirstOrDefault(r => r.Player == p) is { } row) { sq.Pick(row); sq.AskTalk(); }
    }

    // Pages opened from a link (player, team, box score) remember where you came from, so Back returns there.
    private readonly Stack<ViewModelBase> _back = new();

    private void Open(PageViewModel vm)
    {
        // Run 355 review (High): a page opened over a live game dropped the game, with no way back to it. Finish it first.
        if (InLiveGame) return;
        if (CurrentPage != null) _back.Push(CurrentPage);
        if (_back.Count > 30) { var keep = _back.Take(30).Reverse().ToList(); _back.Clear(); foreach (var k in keep) _back.Push(k); }
        vm.Refresh();
        CurrentPage = vm;
        foreach (var n in Nav) n.IsActive = false;
    }

    /// <summary>Back to the page before the last link you followed (Home if there's none).</summary>
    public void GoBack()
    {
        if (_back.Count == 0) { Navigate("Home"); return; }
        var prev = _back.Pop();
        if (prev is PreGameViewModel { Current: false }) { GoBack(); return; }   // run 353: that game has been played
        if (prev is PageViewModel closed && IsClosed(closed.Title)) { Navigate("Board"); return; }   // H52 (run 84)
        if (prev is PageViewModel p) p.Refresh();
        CurrentPage = prev;
        foreach (var n in Nav) n.IsActive = prev is PageViewModel pv && _pages.Any(kv => kv.Value == pv && NavGroup(kv.Key) == n.Name);
        Guide.Refresh();   // run 598: a card that spoke of the page just left
    }

    public void ShowPlayer(Player player) => Open(new PlayerViewModel(this, player));

    /// <summary>Run 342 (queue item 1, `danny-player-names-open-profile-dec5`): the profile card open over the page, or null.
    /// Every player name (<see cref="Controls.PlayerLink"/>) opens it; "Open his full profile" goes on to the Player page.</summary>
    [ObservableProperty] private PlayerCardViewModel? _playerCard;
    public bool HasPlayerCard => PlayerCard != null;
    partial void OnPlayerCardChanged(PlayerCardViewModel? value) => OnPropertyChanged(nameof(HasPlayerCard));

    /// <summary>Open a player's profile card over the current page (your place on the page is kept).</summary>
    public void ShowPlayerCard(Player player)
    {
        if (Session == null) return;
        if (CurrentPage is LiveGameViewModel { Running: true } live) live.PlayPause();   // run 355: the game waits while you read
        PlayerCard = new PlayerCardViewModel(this, player);
        PlayerCardOpenedAt = DateTime.UtcNow;
    }

    /// <summary>When the card last opened: the second press of a double-click on a name lands on the dimmed page, and must
    /// not close the card it just opened (review, run 342).</summary>
    public DateTime PlayerCardOpenedAt { get; private set; }

    public void ClosePlayerCard() => PlayerCard = null;

    /// <summary>The pre-game show for your next game, opened from Home ahead of the day (#446).</summary>
    public void ShowStudio()
    {
        if (Session?.NextClubGame is not { } next) return;   // H1094 (bug run B16): a playoff game too, as Home's card has it
        var (home, away) = next.Home ? (Session.HumanTeam, next.Opponent) : (next.Opponent, Session.HumanTeam);
        Open(new StudioShowViewModel(this, null, new(), Session.BuildStudioShow(home, away, next.Date)));
    }

    /// <summary>Any team's page: NABL, a club abroad, or a college program.</summary>
    public void ShowTeam(Team team) => Open(new TeamViewModel(this, team));
    /// <summary>Visual run V13: look round a college program's campus; your own is the Program page's Campus view.</summary>
    public void ShowCampus(Team program) { if (Session is { HasProgramBuilding: true } s && s.HumanTeam == program) Navigate(CampusPage); else Open(new CampusViewModel(this, program)); }

    /// <summary>Visual run V14: look round another pro club's block; your own is the Board page's second view.</summary>
    public void ShowBlock(Team club) { if (Session is { HasFacilities: true } s && s.HumanTeam == club) Navigate(BlockPage); else Open(new BlockViewModel(this, club)); }

    public void ShowBoxScore(Core.Engine.GameResult result, Core.Presentation.CompetitionBrand? brand = null)
    {
        InLiveGame = false;
        // K69 (run 332): the game is over, so the assistant leaves its live mode whichever way the game was opened (a live
        // page opened without the shell's flag never flipped it, and kept "This game against …" and the in-game empty text).
        Guide?.LiveGame(false, UiScale.Current);
        var box = new BoxScoreViewModel(this, result);
        if (brand != null) box.Brand = brand;   // run 357: a national game's tournament is known only to the live page
        Open(box);
    }

    private static bool TournamentSummer(int y) =>
        Core.International.FibaCalendar.IsWorldCupYear(y) || Core.International.FibaCalendar.IsOlympicYear(y) || Core.International.FibaCalendar.IsContinentalYear(y);

    /// <summary>
    /// Run 343 (Danny's Inbox rule, Dec 5): a message that asks you something holds the game until you answer it. Continue,
    /// Sim week and Next game open the Inbox on the first question instead of moving on (the button reads "Answer N first").
    /// </summary>
    public bool HoldForQuestions()
    {
        if (Session == null || InLiveGame || IsBusy) return false;
        var q = InboxRules.Questions(Session).FirstOrDefault();
        if (q == null) return false;
        OpenQuestion(q.MessageId);
        return true;
    }

    /// <summary>
    /// Run 344 (Danny's Squad mock-up): a player out for the next game but still in your rotation holds the game like a question:
    /// Continue reads "Fix rotation first", and Continue, Sim week and Next game open Squad › Rotation instead of moving on.
    /// </summary>
    public bool HoldForRotation()
    {
        if (Session == null || InLiveGame || IsBusy) return false;
        var p = SquadRules.InjuredInRotation(Session);
        if (p == null) return false;
        if (NationActive) DropNation();   // review (run 344): the hold is about the club's rotation, so show the club's
        Navigate("Rotation");
        if (CurrentPage is RotationViewModel rot) rot.Status = $"{p.Name} is out for the next game ({p.OutShort(Session.Today)}) but still in your rotation. Drag a fit player onto his spot, or Suggest rotation.";
        return true;
    }

    /// <summary>Run 366 (`danny-international-mockup-approved-dec5`): your nation's twelve is due and isn't confirmed, or a confirmed
    /// pick can't play: the game waits on the call-up page (the summer stop's style).</summary>
    public bool HoldForCallUp()
    {
        if (Session == null || InLiveGame || IsBusy || !Session.CallUpStopDue) return false;
        Session.ReopenCallUp();
        Navigate("International");
        if (CurrentPage is InternationalViewModel page) page.OpenPicker();
        return true;
    }

    /// <summary>Run 343: the Inbox, on the message that carries a question (Home's Needs you "Answer").</summary>
    public void OpenQuestion(int messageId)
    {
        Navigate("Inbox");
        if (CurrentPage is InboxViewModel inbox) inbox.ShowMessage(messageId);
    }

    /// <summary>Run 614: the Inbox, on the first bid (or loan request) that waits for an answer (Home's and the assistant's "Decide").</summary>
    public void OpenChoice(bool loan = false)
    {
        Navigate("Inbox");
        if (CurrentPage is InboxViewModel inbox) inbox.OpenChoice(loan);
    }

    /// <summary>Run 343: questions holding the game (0: none). The top bar's Sim week and Next game say so in their tooltips.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(SimWeekTip)), NotifyPropertyChangedFor(nameof(NextGameTip))] private int _questionsWaiting;
    public string SimWeekTip => QuestionsWaiting > 0 ? $"Answer {QuestionsWaiting} question{(QuestionsWaiting == 1 ? "" : "s")} in the Inbox first" : RotationFix.Length > 0 ? RotationFix : CallUpFix.Length > 0 ? CallUpFix : !LiveGames ? "Sim a week" : GameToday ? OpenTip : "Sim a week, or as far as the day of your next game";
    public string NextGameTip => QuestionsWaiting > 0 ? $"Answer {QuestionsWaiting} question{(QuestionsWaiting == 1 ? "" : "s")} in the Inbox first" : RotationFix.Length > 0 ? RotationFix : CallUpFix.Length > 0 ? CallUpFix : !LiveGames ? "Sim through your next game" : GameToday ? OpenTip : "Go to the day of your next game";
    private const string OpenTip = "You play today: open the game";
    /// <summary>Run 344: why the rotation holds the game ("" when it doesn't).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(SimWeekTip)), NotifyPropertyChangedFor(nameof(NextGameTip))] private string _rotationFix = "";
    /// <summary>Run 366: the call-up that holds the game ("" when it doesn't).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(SimWeekTip)), NotifyPropertyChangedFor(nameof(NextGameTip))] private string _callUpFix = "";

    [RelayCommand]
    public async Task Continue()
    {
        if (Session == null || IsBusy) return;
        if (HoldForQuestions() || HoldForRotation() || HoldForCallUp()) return;
        IsBusy = true;
        try
        {
            if (InCollegeSpring && Session.Phase != SessionPhase.Offseason)
            {
                // H77 (run 107): nothing to coach until the summer, so play the days through in one go.
                var s = Session;
                bool toSigningDay = SigningDayAhead(s) != null;
                await Task.Run(() =>
                {
                    // Review (run 474): a job offer (a club's or a nation's) stops the run too, so it isn't declined unseen.
                    int Offers() => s.LiveVacancies.Count(v => v.Status == "offered") + s.NationalJobState.Offers.Count;
                    int offers = Offers();
                    for (int i = 0; i < 200 && s.Phase != SessionPhase.Offseason && WaitingForSummer(s) && InboxRules.Waiting(s) == 0 && !s.CallUpStopDue; i++)
                    {
                        if (i > 0 && OfferLastDay(s)) break;
                        s.AdvanceDay();
                        if (Offers() > offers) break;
                        if (toSigningDay && SigningDayAhead(s) == null) break;   // H766 (run 540)
                    }
                });   // review (run 343): a question stops the run
                if (s.Phase == SessionPhase.Offseason) Navigate("Offseason");
                else if (toSigningDay && Hardwood.Core.College.SigningDayShow.Ready(s.World.College) && InboxRules.Waiting(s) == 0) Navigate(SigningDayPage);
            }
            else if (Session.Phase == SessionPhase.Offseason && Session.SummerStopDue)
            {
                // H323 (run 341, Danny's summer stop): Continue would let every undecided deal walk, so it stops on the list.
                Navigate("Offseason");
                if (Page("Offseason") is OffseasonViewModel off) off.OpenSummerStop();
            }
            else if (Session.Phase == SessionPhase.Offseason && Session.SeasonStartHold() is { } hold)
            {
                // K46 (run 229): the season doesn't start with a short roster unless the signings are delegated; say why.
                Session.PostSeasonStartHold(hold);
                Navigate("Offseason");
                if (Page("Offseason") is OffseasonViewModel off) { off.Refresh(); off.HeldAgain(); }   // H976 (run 578)
            }
            // N2 part 2 (run 587): your nation's tournament game opens on its Pre-game page first, as a club's match day does.
            else if (Session.Phase == SessionPhase.Offseason && CanOpenPreGame && CurrentPage is not PreGameViewModel)
            {
                OpenPreGame();
                return;
            }
            else if (Session.Phase == SessionPhase.Offseason && LiveGames && Session.SummerNextGameDay != null && BeginTournament()) return;
            else if (Session.Phase == SessionPhase.Offseason)
            {
                Session.StopToWatch = LiveGames;   // W1 (run 583): once before the jump, when there's a World Cup or Olympics to watch
                Session.AdvanceOffseason();
                if (Session.StoppedToWatch) { Navigate("International"); AfterTick(); return; }
                // N3a (run 326): a summer tournament's step is a game result (or the opener): it's in the Inbox.
                Navigate(Session.Phase == SessionPhase.Offseason && !Session.InSummerTournament ? "Offseason" : "Inbox");
            }
            else if (LiveGames && Session.HumanPlaysToday)
            {
                // Run 353 (Danny's match-night mock-up): a match day opens on the Pre-game page, before anything is played.
                if (CurrentPage is not PreGameViewModel && CanOpenPreGame)
                {
                    OpenPreGame();
                    return;
                }
                if (await BeginMatch(CurrentPage is PreGameViewModel { ShowFirst: true })) return;
            }
            else if (Session.WatchAsked != null)
            {
                if (await BeginWatchDay()) return;   // W1 (run 583)
            }
            else
            {
                await Task.Run(() => Session.AdvanceDay());
                if (Session.Phase == SessionPhase.Offseason) Navigate("Offseason");
            }
            AfterTick();
        }
        finally { IsBusy = false; RequestPortraits(); }
    }

    /// <summary>N3b (run 327): your nation's tournament game, live on the 2D court (Watch games off: the assistant's). On the UI thread, as the summer's
    /// steps (one replay at a time). False when there is none.</summary>
    private bool BeginTournament()
    {
        if (Session!.BeginTournamentGame() is not { } tour) return false;
        InLiveGame = true;
        RefreshHeader(); // the calendar has moved to the game's day
        CurrentPage = new LiveGameViewModel(this, tour, new List<Core.Engine.GameResult>());
        foreach (var n in Nav) n.IsActive = false;
        return true;
    }

    /// <summary>Starts today's live game and opens it (the studio show first when asked; never for a national game). False
    /// when there was no game to watch: the day is then closed.</summary>
    private async Task<bool> BeginMatch(bool show)
    {
        var s = Session!;
        var (live, played) = await Task.Run(() => s.BeginLiveDay());
        if (live == null) { if (OpenWatch(null, played)) return true; s.FinishLiveDay(null, played); return false; }
        InLiveGame = true;
        if (show && s.LiveNational == null) CurrentPage = new StudioShowViewModel(this, live, played);
        else
        {
            // The national panel's picks stay on the record (the postgame show grades them) though the show wasn't watched.
            if (AppSettings.Current.StudioShow && s.LiveNational == null && s.NationalDeskOn(live.Result.Home.Team, live.Result.Away.Team, s.Today)) s.LockStudioPicks(s.BuildStudioShow(live.Result.Home.Team, live.Result.Away.Team));
            CurrentPage = new LiveGameViewModel(this, live, played);
        }
        foreach (var n in Nav) n.IsActive = false;
        return true;
    }

    // ---------------------------------------------------------------- W1 (run 583): watching somebody else's game
    /// <summary>Watch one of tonight's NBA games. On a night you don't play it starts now; else it is marked, and comes after yours.
    /// Asked for again, the mark goes.</summary>
    public async Task WatchTonight(Core.Season.GameSession.WatchGame game)
    {
        if (Session is not { } s || IsBusy || InLiveGame) return;
        if (s.WatchAsked is { } on && on.Home == game.Home && on.Away == game.Away) { s.AskToWatch(null); AfterTick(); return; }
        if (s.HumanPlaysToday) { s.AskToWatch(game); AfterTick(); return; }
        if (HoldForQuestions() || HoldForRotation() || HoldForCallUp()) return;
        s.AskToWatch(game);
        IsBusy = true;
        try { if (!await BeginWatchDay()) AfterTick(); }
        finally { IsBusy = false; RequestPortraits(); }
    }

    /// <summary>The day begins with only the asked game held back to watch. False when it wasn't there after all: the day is then closed.</summary>
    private async Task<bool> BeginWatchDay()
    {
        var s = Session!;
        var played = await Task.Run(() => s.BeginWatchDay());
        if (OpenWatch(null, played)) return true;
        s.FinishLiveDay(null, played);
        return false;
    }

    /// <summary>The game you asked for goes on screen, after your own (<paramref name="own"/>) if you had one. False when there is none waiting.</summary>
    public bool OpenWatch(Core.Engine.GameSimulator.LiveGame? own, List<Core.Engine.GameResult> played, Core.Presentation.CompetitionBrand? ownBrand = null)
    {
        if (Session is not { WatchedGame: { } game } s) return false;
        s.EnterWatch();
        OpenWatched(game, played, own, ownBrand);
        return true;
    }

    /// <summary>Watch a game of the summer's World Cup or Olympics.</summary>
    public void WatchSummer(Core.Season.GameSession.SummerGame game)
    {
        if (Session is not { } s || IsBusy || InLiveGame) return;
        if (s.WatchSummerGame(game) is { } live) OpenWatched(live, new(), null);
    }

    private void OpenWatched(Core.Engine.GameSimulator.LiveGame game, List<Core.Engine.GameResult> played, Core.Engine.GameSimulator.LiveGame? own, Core.Presentation.CompetitionBrand? ownBrand = null)
    {
        InLiveGame = true;
        CurrentPage = new LiveGameViewModel(this, game, played, watch: true, own, ownBrand);
        foreach (var n in Nav) n.IsActive = false;
    }

    /// <summary>A watched game has been left: the box score of your own game that day if you had one, else of the one you watched.</summary>
    public void AfterWatch(Core.Engine.GameResult watched, Core.Engine.GameResult? own, Core.Presentation.CompetitionBrand? brand)
    {
        AfterTick();
        InLiveGame = false;
        Navigate(watched.Home.Team.Division == "FIBA" ? "International" : "Schedule & Results");   // Back from the box score is where the next game is
        ShowBoxScore(own ?? watched, brand);
    }

    /// <summary>Run 353: the Pre-game page's Watch live (and Watch the pre-game show).</summary>
    public async Task StartMatch(bool show)
    {
        if (Session == null || IsBusy || InLiveGame) return;
        if (HoldForQuestions() || HoldForRotation() || HoldForCallUp()) return;
        IsBusy = true;
        try { if (Session.Phase == SessionPhase.Offseason ? !BeginTournament() : !await BeginMatch(show)) AfterTick(); }
        finally { IsBusy = false; RequestPortraits(); }
    }

    /// <summary>Run 353: the Pre-game page's Simulate: the day played as Continue plays it with Watch games off, then the box score.</summary>
    public async Task SimulateMatch()
    {
        if (Session == null || IsBusy || InLiveGame) return;
        if (HoldForQuestions() || HoldForRotation() || HoldForCallUp()) return;
        IsBusy = true;
        try
        {
            var s = Session; var us = s.HumanTeam; var day = s.Today;
            // N2 part 2 (run 587): your nation's game, by your assistant: the summer's next step, or today with the club's game (if any) his too.
            if (CurrentPage is PreGameViewModel { ForNation: true })
            {
                var before = s.LastNationalResult?.Result;
                if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason();
                else if (s.WatchAsked != null) { if (!await BeginWatchDay()) AfterTick(); return; }
                else await Task.Run(() => s.AdvanceDay());
                AfterTick();
                if (s.LastNationalResult is { } nat && !ReferenceEquals(nat.Result, before)) ShowBoxScore(nat.Result, nat.Brand);
                return;
            }
            if (s.WatchAsked != null) { if (!await BeginWatchDay()) AfterTick(); return; }   // W1 (run 583): yours simulated, then the other one to watch
            var played = await Task.Run(() => s.AdvanceDay());
            var mine = played.FirstOrDefault(r => r.Home.Team == us || r.Away.Team == us) ?? s.MyGames().LastOrDefault(g => g.Played && g.Date == day)?.Result;
            AfterTick();
            if (mine != null) ShowBoxScore(mine);
            else if (s.Phase == SessionPhase.Offseason) Navigate("Offseason");
        }
        finally { IsBusy = false; RequestPortraits(); }
    }

    /// <summary>Plays on to your next game. With Watch games on it stops on that morning, with nothing of the game played (run 600:
    /// it used to play it unseen); on the day itself it opens the game, as Continue does. With it off, the game is played too.</summary>
    [RelayCommand]
    public async Task SimToNextGame()
    {
        if (Session is not { } s || IsBusy || InLiveGame || s.Phase == SessionPhase.Offseason) return;
        if (LiveGames) { await (StopsToday(s) ? Continue() : SimToGameDay()); return; }
        // Review (run 343): day by day, so a question that opens on the way stops the sim (Danny's rule) instead of
        // lapsing to the assistant's answer on a second Monday inside one long jump.
        await PlayDays(40, null, day => day.Any(r => r.Home.Team == s.HumanTeam || r.Away.Team == s.HumanTeam));
    }

    /// <summary>A week, or less: with Watch games on it stops on the morning of your game (run 600), and on that morning it opens the game.</summary>
    [RelayCommand]
    public async Task SimWeek()
    {
        if (Session is not { } s || IsBusy || InLiveGame || s.Phase == SessionPhase.Offseason) return;
        if (LiveGames && StopsToday(s)) { await Continue(); return; }
        await PlayDays(7, () => LiveGames && StopsToday(s), null);
    }

    /// <summary>The morning of a job offer's last day: once it is played, the offer is gone.</summary>
    private static bool OfferLastDay(GameSession s) => s.LiveVacancies.Any(v => v.Status == "offered" && v.DecideOn <= s.Today);

    /// <summary>
    /// Up to <paramref name="most"/> days, each as Continue plays it with Watch games off. A question, a call-up that is due or the summer
    /// always stops it; so does <paramref name="before"/> in the morning, and <paramref name="after"/> once a day's games are in.
    /// Run 600: Next game stopped for no visible reason on the day the NBA's season opened. It goes on now, but it still stops when the NBA
    /// playoffs begin for an NBA club, when your own season ends and when you lose your job (there is no next game to go to).
    /// </summary>
    private async Task PlayDays(int most, Func<bool>? before, Func<List<Core.Engine.GameResult>, bool>? after, bool toGame = false)
    {
        if (Session is not { } s) return;
        if (HoldForQuestions() || HoldForRotation() || HoldForCallUp()) return;
        IsBusy = true;
        try
        {
            await Task.Run(() =>
            {
                bool game = toGame || after != null, post = s.Phase == SessionPhase.Postseason, employed = s.Employed, over = WaitingForSummer(s);
                // H1117 (bug run B18): a job offer is gone in seven days, so the run stops when one comes and on the morning of its last day.
                var offers = s.LiveVacancies.Where(v => v.Status == "offered").Select(v => v.TeamId).ToHashSet();
                bool NewOffer() => s.LiveVacancies.Any(v => v.Status == "offered" && !offers.Contains(v.TeamId));
                for (int i = 0; i < most && s.Phase != SessionPhase.Offseason && InboxRules.Waiting(s) == 0 && !s.CallUpStopDue && before?.Invoke() != true; i++)
                {
                    if (i > 0 && OfferLastDay(s)) break;
                    var day = s.AdvanceDay();
                    if (after?.Invoke(day) == true) break;
                    if (NewOffer()) break;
                    if (game && (s.InNabl && !post && s.Phase == SessionPhase.Postseason || employed && !s.Employed || !over && WaitingForSummer(s))) break;
                }
            });
            if (s.Phase == SessionPhase.Offseason) Navigate("Offseason");
            AfterTick();
        }
        finally { IsBusy = false; RequestPortraits(); }
    }

    /// <summary>The club the cached pages were built for (H274, run 264).</summary>
    private Team? _pagesFor;

    /// <summary>
    /// H274 (run 264): a page is built once and kept, and some keep the club they were built for (the Roster's team and
    /// its Team box of that league's clubs). After a new job the Roster opened on the old club ("Dallas Mavericks" on the
    /// first day at Indiana). So when your club changes, the kept pages are dropped and built again for the new club.
    /// The page you're on is rebuilt in place, except the Board, which is kept so its "You have a new job." line stays.
    /// A player or team page you opened from a link stays open; Back from it goes Home (the old pages are gone).
    /// </summary>
    private void RebuildPagesForNewClub()
    {
        if (Session == null || ReferenceEquals(Session.HumanTeam, _pagesFor)) return;
        _pagesFor = Session.HumanTeam;
        string? here = CurrentPage is PageViewModel cp ? _pages.FirstOrDefault(kv => kv.Value == cp).Key : null;
        var board = here == "Board" ? _pages["Board"] : null;
        _pages.Clear();
        _back.Clear();
        if (board != null) _pages["Board"] = board;
        else if (here != null && !InLiveGame) Navigate(here);
    }

    public void AfterTick()
    {
        Controls.CollegeRank.RaiseChanged();
        RebuildPagesForNewClub();
        // H52 (run 84): a page closed out of work isn't refreshed (Rotation's refresh wrote a chart to the old club), and
        // if you were on one when the sack came, you go to the Board page and its open jobs.
        // Run 364 (review): a Transactions page you aren't on waits (it reads about 7,000 players); it refreshes when you open it.
        foreach (var (name, p) in _pages) if (!IsClosed(name)) { if (p is TransactionsViewModel tx && !ReferenceEquals(p, CurrentPage)) tx.Stale = true; else if (p is not (InternationalViewModel or BubbleWatchViewModel or SeasonPreviewViewModel) || ReferenceEquals(p, CurrentPage)) p.Refresh(); }   // run 366: so does International (opening it refreshes it); run 518 review: and the bubble board; run 534: and the season preview (a thousand seasons)
        if (CurrentPage is PageViewModel cp && !_pages.ContainsValue(cp)) cp.Refresh();
        if (CurrentPage is PageViewModel open && IsClosed(open.Title) && !InLiveGame) Navigate("Board");
        if (CurrentPage is PreGameViewModel { Current: false } && !InLiveGame) Navigate("Home");   // run 353: the day went by
        RefreshHeader();
        RequestPortraits();
        Guide.OnTick();
    }

    // N1 (run 323): the club/nation switch. Shown only while you hold a national job (#N-a); with the nation on, the
    // Tactics and Rotation pages show and edit your national team (Session.NationalSide), every other page stays on the club.
    [ObservableProperty] private bool _hasNation;
    [ObservableProperty] private bool _nationActive;
    [ObservableProperty] private string _nationCode = "";
    [ObservableProperty] private string _clubCode = "";
    [ObservableProperty] private string _nationTip = "";
    /// <summary>Run 421: the pill beside a following page's title: the nation's code, with "U23" for the U23 side.</summary>
    public string SidePill(Team side) => side.Id == Hardwood.Core.Season.GameSession.U23SideId ? $"{side.Abbreviation} U23" : side.Abbreviation;

    /// <summary>N1: the pages that follow the switch.</summary>
    public static readonly IReadOnlySet<string> FollowSwitch = new HashSet<string> { "Squad", "Tactics", "Rotation" };

    /// <summary>N1: the team the switch shows: your national team when the nation is on, otherwise your club.</summary>
    public Team ActiveTeam => U23Active && NationActive ? Session?.U23Side ?? Session!.HumanTeam   // review: never the senior plan under "U23"
        : NationActive && Session?.NationalSide is { } side ? side : Session!.HumanTeam;

    // Run 421 (`danny-pick-every-squad-dec12` part 2): the third side, your U23 team, with its own tactic, rotation and captains.
    // Its button shows only in a U23 summer or while a U23 call-up is open (Session.U23SwitchOpen); with it on, NationActive is on too.
    [ObservableProperty] private bool _hasU23;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(SeniorActive))] private bool _u23Active;
    /// <summary>Run 421: the senior national team is the side shown (the flag lights; with the U23s on, the U23 button does).</summary>
    public bool SeniorActive => NationActive && !U23Active;
    partial void OnNationActiveChanged(bool value) => OnPropertyChanged(nameof(SeniorActive));

    [RelayCommand] private void ShowClub() => SetNationActive(false);
    [RelayCommand] private void ShowNation() => SetSide(1);
    [RelayCommand] private void ShowU23() => SetSide(2);
    /// <summary>N1: the flag button flips between the two (at big text it is the whole switch).</summary>
    [RelayCommand] private void ToggleNation() => SetSide(U23Active ? 0 : SeniorActive ? (HasU23 ? 2 : 0) : 1);   // run 421: club, nation, U23
    /// <summary>Run 421: the U23 button flips the U23 side on, or back to the club.</summary>
    [RelayCommand] private void ToggleU23() => SetSide(U23Active ? 0 : 2);

    /// <summary>N1: flip the switch; the pages that follow it are built again for the team now shown.</summary>
    public void SetNationActive(bool on) => SetSide(on ? 1 : 0);

    /// <summary>Run 421: show the club (0), the national team (1) or the U23 side (2).</summary>
    public void SetSide(int which)
    {
        if (which == 2 && !HasU23) which = HasNation ? 1 : 0;
        if (which == 1 && !HasNation) which = 0;
        if (which == (U23Active && NationActive ? 2 : NationActive ? 1 : 0)) return;
        bool on = which > 0;
        // Run 357 review: not during a live game, where the plan holds this game's shouts and switches (nothing on those pages can be edited then).
        if (!InLiveGame) Session?.SaveNow(); // the side being left keeps its edits
        U23Active = which == 2;
        NationActive = on;
        foreach (var name in FollowSwitch) _pages.Remove(name);
        if (CurrentPage is PageViewModel cp && FollowSwitch.Contains(cp.Title) && !InLiveGame) Navigate(cp.Title);
        // The finder (run 323): on any other page the flag lit and nothing else moved; turning the nation on now opens
        // its Tactics, so the press always shows what it did.
        else if (on && !InLiveGame) Navigate("Tactics");
        RefreshHeader();
    }

    /// <summary>Run 587: the switch on the nation for the page about to open (the nation's Pre-game links): no page change and no save of its own.</summary>
    public void TurnToNation()
    {
        if (!HasNation || NationActive && !U23Active) return;
        U23Active = false; NationActive = true;
        foreach (var name in FollowSwitch) _pages.Remove(name);
        RefreshHeader();
    }

    /// <summary>N1b: back to the club without a page change (the page being opened is the club's).</summary>
    private void DropNation()
    {
        Session?.SaveNow(); // the national side keeps its edits
        NationActive = false;
        U23Active = false;
        foreach (var n in FollowSwitch) _pages.Remove(n);
        if (Session != null) RefreshHeader();
    }

    [ObservableProperty] private string _jobText = "";
    /// <summary>Your club for the top bar's logo: follows a new job (review #14: it kept the old club's logo).</summary>
    [ObservableProperty] private Team? _headerTeam;
    [ObservableProperty] private Avalonia.Media.IBrush _jobBrush = Avalonia.Media.Brushes.Gray;

    /// <summary>Run 360: whether today's game can open on its Pre-game page (the March page's button reads it, as Continue does).</summary>
    public bool CanOpenPreGame => Session is { } s && LiveGames && !InLiveGame && GameToOpen(s);
    /// <summary>Run 600: today has a game you would coach (your club's, or your nation's with two full squads).</summary>
    private static bool GameToOpen(Core.Season.GameSession s) => PreGameViewModel.NationReady(s) || s.HumanPlaysToday && PreGameViewModel.Ready(s);
    /// <summary>Run 600: the morning Next game and Sim week stop on. A day without a game to open goes by, but never your club's.</summary>
    private static bool StopsToday(Core.Season.GameSession s) => GameToOpen(s) || s.ClubPlaysToday;

    /// <summary>Opens today's Pre-game page (Continue on a match day, and the March page's button).</summary>
    public void OpenPreGame()
    {
        if (!CanOpenPreGame) return;
        bool nation = PreGameViewModel.NationReady(Session!);
        if (NationActive && !nation) DropNation();   // the page is the club's
        if (Session!.Phase != SessionPhase.Offseason) Session.OpenMatchDay();
        Open(new PreGameViewModel(this, nation));
        Guide.Refresh();   // run 598: the game-day step says what to press here
    }

    [RelayCommand] private void GoBoard() => Navigate(Session is { Employed: true, InCollege: true } ? "Program" : "Board");

    /// <summary>The same at big text: "Promotion playoff", then "Promotion playoff · 1-0".</summary>
    public static string PromotionShort(Hardwood.Core.World.SeriesState ps, GameSession s) =>
        "Promotion playoff" + (ps.HighWins + ps.LowWins == 0 ? "" : ps.HighId == s.HumanTeam.Id ? $" · {ps.HighWins}-{ps.LowWins}" : $" · {ps.LowWins}-{ps.HighWins}");

    /// <summary>The top bar's phase line during the promotion playoff (H90): "Promotion playoff · v Seattle Highlanders (best of 3, 1-0)".</summary>
    public static string PromotionLine(Hardwood.Core.World.SeriesState ps, GameSession s)
    {
        bool high = ps.HighId == s.HumanTeam.Id;
        var opp = s.FindTeam(high ? ps.LowId : ps.HighId);
        int us = high ? ps.HighWins : ps.LowWins, them = high ? ps.LowWins : ps.HighWins;
        return $"Promotion playoff · v {opp?.FullName ?? "?"} (best of {ps.BestOf}" + (us + them > 0 ? $", {us}-{them})" : ")");
    }

    public void RefreshHeader()
    {
        if (Session == null) return;
        var s = Session;
        InSeason = s.Phase != SessionPhase.Offseason;
        GameToday = InSeason && GameToOpen(s);
        // N3b (run 327): Watch games also decides how your nation's summer tournament games are played.
        ShowWatch = InSeason || (s.InSummerTournament && s.SummerNextGameDay != null);
        if (s.Phase == SessionPhase.Offseason && s.LiveNational == null) InLiveGame = false;
        DateText = s.Today.ToString("ddd, MMM d yyyy");
        DateShort = s.Today.ToString("MMM d yyyy");
        (SavedText, SavedTip) = SaveLine(s);
        Employed = s.Employed;
        HasNation = s.NationalJobState.Code != null;   // H389 (run 374): a sacking ends the club job only
        if (!HasNation && NationActive) { NationActive = false; U23Active = false; foreach (var name in FollowSwitch) _pages.Remove(name); }
        HasU23 = HasNation && s.U23SwitchOpen && s.U23Side != null;   // run 421: a U23 summer or an open U23 call-up (with a side to show)
        if (!HasU23 && U23Active) { U23Active = false; foreach (var name in FollowSwitch) _pages.Remove(name); if (CurrentPage is PageViewModel up && FollowSwitch.Contains(up.Title) && !InLiveGame) Navigate(up.Title); }
        NationCode = s.NationalJobState.Code ?? "";
        ClubCode = s.Employed ? s.HumanTeam.Abbreviation : "Club";
        NationTip = !HasNation ? "" : NationActive
            ? $"{s.NationalJobState.Name}: Squad, Tactics and Rotation show your national team. Press (or open any other page) to go back{(s.Employed ? $" to {s.HumanTeam.Abbreviation}" : "")}"
            : $"{s.NationalJobState.Name}: press to manage your national team (its squad, tactic and rotation)";
        // Run 421: in a U23 summer the flag steps club, nation, U23.
        if (HasU23)
            NationTip = U23Active
                ? $"{s.NationalJobState.Name} U23: Squad, Tactics and Rotation show your U23 side (its own tactic, rotation and captains). Press to go back{(s.Employed ? $" to {s.HumanTeam.Abbreviation}" : "")}"
                : NationActive ? NationTip.Replace(". Press (or open any other page) to go back", ". Press for your U23 side (its own plan, for the U23 Nations Cup); open any other page to go back")
                : NationTip + ". Press again for your U23 side (the U23 Nations Cup)";
        // H383 (run 332): who the window won't have.
        if (HasNation && s.MyNationHeld is { Count: > 0 } held)
            NationTip += $". Next window: {string.Join(", ", held.Select(x => x.Player.LastName))} kept by {(held.Count == 1 ? "his NBA club" : "their NBA clubs")}";
        // Bug hunt H15 (run 71): out of work, the top bar shows no club, record or next game.
        HeaderTeam = s.Employed ? s.HumanTeam : null;
        TeamText = s.Employed ? s.HumanTeam.FullName : $"{s.Coach.Name} · out of work";
        var (jobLabel, jobColour) = s.Employed ? BoardViewModel.MoodNow(s) : ("Looking for work", "#8B96A5");
        JobText = s.Employed ? $"{(s.InCollege ? "AD" : "Board")}: {jobLabel}" : jobLabel;
        // H396 (run 404): at big text "Under pressure" with "Answer 1 first" pushed the bar's right half to 584 of 957 (Wake
        // Forest at 1280/130%) and dropped the date and buttons to a second row: the short form is one word; the tooltip keeps it whole.
        JobShort = ShortMood(jobLabel);
        JobTip = !s.Employed ? "Looking for work: open the Board page for openings" : s.InCollege ? $"AD approval rating: {jobLabel}. Open the Program page" : $"Board approval rating: {jobLabel}. Open the Board page";
        JobBrush = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(jobColour));
        var rec = s.MyRecord;
        RecordText = !s.Employed ? "" : rec.Games > 0 ? $"{rec.Wins}-{rec.Losses}" : "0-0";
        // H1051 (bug run B10): during your nation's summer tournament the bar's record is the nation's: "World Cup 2027 · USA 41-41" was the club's.
        var summer = s.InSummerTournament ? s.MySummerGames() : Array.Empty<MyGame>();
        if (s.InSummerTournament) RecordText = $"{summer.Count(g => g.Played && g.Won)}-{summer.Count(g => g.Played && !g.Won)}";
        var outText = SeasonOverText(s);
        SeasonOver = outText != null;
        InCollegeSpring = WaitingForSummer(s);   // run 474 (H661): every club whose season is over, not only college
        // N3a (run 326): your nation's summer tournament holds the summer (college and pro alike).
        PhaseText = s.Phase == SessionPhase.Offseason && s.InSummerTournament ? $"{s.SummerTournamentTitle ?? "Summer"} · {s.NationalJobState.Code}"
            : s.InCollege && s.Employed && s.World.College is { } cw && cw.Season.Year == s.League.Season
            ? $"{s.MyConference!.Short} · {(cw.Season.ChampionId != null ? "season over" : CollegeStageWords(cw.StageTextFor(s.HumanTeam.Id)))}"
            // H691 (run 512): a tier-2 division winner in the promotion playoff gets the NBA side's line, not its own league's stage
            // ("G League · conference semi-finals" on the eve of the playoff v the Aces).
            : s.Employed && !s.InNabl && s.Phase != SessionPhase.Offseason && Hardwood.Core.World.UsaPyramid.PromotionSeriesOf(s.World, s.HumanTeam.Id) is { Complete: false } gps
            ? PromotionLine(gps, s)
            : s.Abroad && s.Phase != SessionPhase.Offseason && s.HumanLeague is { } hl
            // Run 485: when the line would run long ("out in the third-place quarter-finals") the league goes by its short name (the top bar cut
            // "Premier Basketball League · out in the third-place quarte..." at 1280).
            ? $"{(outText != null && !hl.Season.IsComplete && hl.Profile.Name.Length + outText.Length > 48 ? Hardwood.Core.World.WorldLeagues.ShortAlone(hl.Profile) : hl.Profile.Name)} · {(hl.Season.IsComplete ? "season over" : outText ?? ThirdPlaceLeagueLine(s, hl.Season) ?? LeagueOpensLine(s, hl.Season) ?? hl.Season.Stage.ToLower())}"
            : s.Phase switch
        {
                        // H96 (run 109): on opening night itself the season isn't still to open.
            SessionPhase.Preseason => s.Today >= s.OpeningNight ? $"Opening night · {s.OpeningNight:MMM d}" : $"Preseason · opens {s.OpeningNight:MMM d}",
            SessionPhase.RegularSeason => $"Regular season {s.League.Season}-{(s.League.Season + 1) % 100:00}",
            // H90 (run 106): a top-league club in the promotion playoff isn't in the playoffs' first round.
            SessionPhase.Postseason when s.Employed && s.InNabl && Hardwood.Core.World.UsaPyramid.PromotionSeriesOf(s.World, s.HumanTeam.Id) is { Complete: false } ps
                => PromotionLine(ps, s),
            // H269 (run 263): a third-placed club is in the third-place tournament, not the playoffs.
            SessionPhase.Postseason when ThirdPlaceLine(s) is { } third => third,
            SessionPhase.Postseason => outText != null ? $"Playoffs · {outText}" : $"Playoffs · {s.Postseason?.Stage}",
            SessionPhase.Offseason => "Summer" + s.Offseason?.Phase switch   // run 365: words, not the step's code name ("ReSigning")
            {
                OffseasonPhase.ReSigning when s.Employed && s.InNabl => " · contract decisions", OffseasonPhase.Draft => " · draft night", OffseasonPhase.FreeAgency => " · free agency", _ => "",
            },
            _ => "",
        };
        // H396 (run 422): at big text the league's short name ("LEBL · regular season"), so a long name doesn't push the bar's
        // buttons onto a second row; the tooltip keeps the whole line.
        PhaseShort = s.Abroad && s.Phase != SessionPhase.Offseason && s.HumanLeague is { } shl && !s.InCollege && PhaseText.StartsWith(shl.Profile.Name + " · ")
            ? Hardwood.Core.World.WorldLeagues.ShortAlone(shl.Profile) + PhaseText[shl.Profile.Name.Length..]
            // H1075 (bug run B13): "Promotion playoff · v Las Vegas Aces (best of 3)" took the bar's buttons to a second row; "Next: vs LVA" stands beside it.
            : s.Employed && Hardwood.Core.World.UsaPyramid.PromotionSeriesOf(s.World, s.HumanTeam.Id) is { Complete: false } tie && PhaseText == PromotionLine(tie, s) ? PromotionShort(tie, s) : PhaseText;
        ContinueText = s.Phase == SessionPhase.Offseason
            ? s.Offseason?.Phase switch
            {
                // H15b (run 93): out of work there's no draft or free agency of yours to continue to.
                OffseasonPhase.ReSigning or OffseasonPhase.Draft when !s.Employed => "Continue the summer",
                // H431 (run 365): nor has a club outside the NBA with no pick a draft to go to.
                OffseasonPhase.ReSigning when !s.InCollege && !s.InNabl && !s.Offseason!.PickOwners.Contains(s.HumanTeam) => "Continue the summer",
                OffseasonPhase.ReSigning => s.League.Finance.OpenMarket && s.Offseason?.CollegeDraftOn != true ? "Continue to free agency"
                    : s.InCollege ? "Continue to draft night" : "Continue to the draft",   // B3 (run 142): your seniors' draft night
                OffseasonPhase.Draft when !s.InCollege && s.Offseason is { CollegeDraftOn: true } d && d.OnTheClock == s.HumanTeam => "Continue · scouts pick",   // run 365, as drawn
                OffseasonPhase.Draft when s.Employed && !s.InCollege && s.Offseason is { CollegeDraftOn: true } q && q.PickOwners.Skip(q.NextPickIndex).Contains(s.HumanTeam) => "Continue to your pick",
                OffseasonPhase.Draft => "Continue to free agency",
                // N3a (run 326): with a national job in a tournament summer, the next step may be your nation's tournament.
                OffseasonPhase.FreeAgency when s.NationalJobState.Code != null && TournamentSummer((s.NationalJobState.SummerHeldOn ?? s.Today).Year) => "Close the summer",
                OffseasonPhase.FreeAgency when LiveGames && s.TournamentThisSummer is { } tour => $"On to the {tour}",   // W1 (run 583)
                OffseasonPhase.FreeAgency => "Start new season",
                OffseasonPhase.Complete when s.SummerNextGameDay is { } day => $"Play {day:MMM d}",
                OffseasonPhase.Complete => "Start new season",
                _ => "Continue",
            } ?? "Continue"
            : InCollegeSpring ? SigningDayAhead(s) != null ? ToSigningDayText : SkipToSummerText
            : LiveGames && GameToday ? OpenGameText   // run 600: the day of a game you watch (not CanOpenPreGame: this runs before a live game is closed)
            : "Continue (1 day)";
        // Run 343: a question holds the game (Danny's Inbox rule).
        if (InboxRules.Waiting(s) is > 0 and var waiting) ContinueText = $"Answer {waiting} first";
        QuestionsWaiting = InboxRules.Waiting(s);
        // Run 344: a hurt player left in your rotation holds the game too (after the questions).
        var hurtIn = SquadRules.InjuredInRotation(s);
        RotationFix = hurtIn == null ? "" : $"Fix your rotation first: {hurtIn.Name} is out for the next game";
        if (hurtIn != null && QuestionsWaiting == 0) ContinueText = "Fix rotation first";
        // Run 366: so does a call-up that's due.
        CallUpFix = s.CallUpStopDue ? $"Confirm {s.NationalJobState.Name}'s twelve first" : "";
        if (CallUpFix != "" && QuestionsWaiting == 0 && hurtIn == null) ContinueText = "Pick twelve first";
        // H654 (run B4): a roster that isn't legal holds the summer: "The season is held: sign 1 more" sat under "On to the World Cup".
        if (QuestionsWaiting == 0 && hurtIn == null && CallUpFix == "" && s.Phase == SessionPhase.Offseason && !s.SummerStopDue && s.SeasonStartHold() != null)
            ContinueText = s.OverRosterMax is int over and > 0 ? $"Release {over} first" : $"Sign {s.MyRosterShort} first";
        if (Nav.FirstOrDefault(n => n.Name == "International") is { } intl) intl.Badge = s.MyCallUp is { Final: false, Confirmed: false } || s.NationalJobState.Offers.Count > 0 ? "1" : "";
        var next = s.NextMyGame;
        NextGameText = s.InSummerTournament ? summer.FirstOrDefault(g => !g.Played) is { } sg ? $"Next: v {sg.Opponent.Abbreviation}, {sg.Date:MMM d}" : ""
            : !s.Employed ? "" : s.InNabl && s.Phase == SessionPhase.Postseason && s.HumanSeries is { Complete: false } hs
            ? $"Series vs {(hs.Higher == s.HumanTeam ? hs.Lower : hs.Higher).Abbreviation}: {hs.ScoreFor(s.HumanTeam)}"
            : next != null ? next.Date == s.Today ? $"Today: {next.Versus(next.Opponent.Abbreviation)}" : $"Next: {next.Versus(next.Opponent.Abbreviation)}, {next.Date:MMM d}"
            : "";
        var inbox = Nav.FirstOrDefault(n => n.Name == "Inbox");
        // K77 (run 501): the badge counts what Home's assistant counts (questions + mail worth reading), not world news.
        if (inbox != null) { int count = InboxRules.BadgeCount(s); inbox.Badge = count > 0 ? count.ToString() : ""; }
        // Run 364: what waits on the Transactions page (fees agreed, counters, bids for your players).
        if (Nav.FirstOrDefault(n => n.Name == "Transactions") is { } tx) { int open = TransactionsViewModel.Waiting(s); tx.Badge = open > 0 ? open.ToString() : ""; }
        bool college = s.Employed && s.InCollege;
        foreach (var item in Nav.Where(n => n.Name is "Transactions" or "Offseason")) item.IsVisible = !college;
        // Run 345 (`danny-recruiting-mockup-dec5`): Recruiting is its own sidebar entry for a college coach who recruits.
        foreach (var item in Nav.Where(n => n.Name is "Recruiting")) item.IsVisible = s.TrailOpen;
        // Run 345 (`danny-program-mockup-dec5`): a college coach's Board is his Program page (jobs and the schedule plan are one link away).
        foreach (var item in Nav.Where(n => n.Name is "Program")) item.IsVisible = college;
        foreach (var item in Nav.Where(n => n.Name is "Invitationals")) item.IsVisible = college;   // run 392 (I1)
        foreach (var item in Nav.Where(n => n.Name is "Board")) item.IsVisible = !college;
        // H43 (run 81): out of work there is no roster of yours to sign for, waive from or trade.
        // H52 (run 84): nor a rotation, a game plan or a training programme: those pages wrote to the old club.
        if (!s.Employed) foreach (var item in Nav.Where(n => ClosedOutOfWork.Contains(n.Name))) item.IsVisible = !IsClosed(item.Name);   // H389: the nation's Tactics while the flag is on
        else foreach (var item in Nav.Where(n => n.Name is "Tactics" or "Staff & Training" or "Squad")) item.IsVisible = true;
        // Run 344: Squad stays in the sidebar out of work (its Players tab shows any club's roster); Roster and Rotation are its tabs.
        foreach (var item in Nav.Where(n => n.Name is "Squad")) item.IsVisible = true;
        foreach (var item in Nav.Where(n => n.Name is "Roster" or "Rotation")) item.IsVisible = false;
        var off = Nav.FirstOrDefault(n => n.Name == "Offseason");
        if (off != null) off.Badge = s.Phase == SessionPhase.Offseason ? "!" : "";
    }

    /// <summary>H269 (run 263): the top bar for a club in the top league's third-place tournament (D33): "Third-place
    /// tournament · quarter-finals", "… · out in the semi-finals", "… · through to the final", "… · winners". Null for
    /// any club whose latest series isn't a third-place round.</summary>
    public static string? ThirdPlaceLine(GameSession s)
    {
        if (!s.Employed || s.InCollege || !s.InNabl || s.Phase != SessionPhase.Postseason) return null;
        if (s.HumanSeries is not { } last || !Hardwood.Core.Season.Postseason.IsThirdPlace(last.Round)) return null;
        string name = Hardwood.Core.Season.Postseason.ThirdPlaceName, round = ThirdPlaceRound(last.Round);
        if (!last.Complete) return $"{name} · {round}";
        if (last.Loser == s.HumanTeam) return $"{name} · out in the {round}";
        return last.Round == Hardwood.Core.Season.Postseason.ThirdFinal ? $"{name} · winners"
            : $"{name} · through to the {(last.Round == Hardwood.Core.Season.Postseason.ThirdQuarters ? "semi-finals" : "final")}";
    }

    /// <summary>H524 (run 383): before a league's first game the top bar says when it opens ("ABA League · opens Sep 28"), as the
    /// NBA's does ("Preseason · opens Oct 21"), not "regular season".</summary>
    internal static string? LeagueOpensLine(GameSession s, Hardwood.Core.World.CompetitionSeason season)
    {
        if (season.Stage != Hardwood.Core.World.CompetitionSeason.RegularSeason || season.Fixtures.Count == 0 || season.Fixtures.Any(f => f.Played)) return null;
        var first = season.Fixtures.Min(f => f.Date);
        return s.Today >= first ? "opening night" : $"opens {first:MMM d}";   // no longer than "regular season" (Run318: the bar stays one row)
    }

    /// <summary>H269 (run 263): the same for a club in a lower tier's (or abroad's) third-place tournament, after the
    /// league's name: "third-place quarter-finals", "through to the third-place final", "third-place winners". The
    /// season's stage there is the title bracket's round.</summary>
    public static string? ThirdPlaceLeagueLine(GameSession s, Hardwood.Core.World.CompetitionSeason cs)
    {
        if (!s.Employed || s.InCollege) return null;
        int me = s.HumanTeam.Id;
        var last = cs.Series.LastOrDefault(x => x.HighId == me || x.LowId == me);
        if (last == null || !Hardwood.Core.Season.Postseason.IsThirdPlace(last.Round)) return null;
        if (!last.Complete) return last.Round.ToLower();
        if (last.LoserId == me) return $"out in the {last.Round.ToLower()}";
        return last.Round == Hardwood.Core.Season.Postseason.ThirdFinal ? "third-place winners"
            : $"through to the third-place {(last.Round == Hardwood.Core.Season.Postseason.ThirdQuarters ? "semi-finals" : "final")}";
    }

    /// <summary>"Third-place semi-finals" → "semi-finals".</summary>
    public static string ThirdPlaceRound(string round) =>
        round.StartsWith("Third-place ", StringComparison.Ordinal) ? round["Third-place ".Length..] : round.ToLower();

    /// <summary>
    /// Bug hunt H10 (run 71): in the postseason the top bar showed the league's stage ("conference finals") for a club that
    /// was no longer playing. This is your own line once you're out: "your season is over" (you didn't make it) or
    /// "out in the first round" (you lost a series and have nothing left to play); null while you're still in it.
    /// A pro club only (college has its own line); a series you won with the next round not yet drawn counts as still in.
    /// </summary>
    public static string? SeasonOverText(GameSession s)
    {
        if (!s.Employed || s.InCollege) return null;
        var me = s.HumanTeam;
        if (s.InNabl)
        {
            if (s.Phase != SessionPhase.Postseason || s.Postseason == null) return null;
            if (s.NextMyGame != null) return null;
            var last = s.Postseason.Series.LastOrDefault(x => x.Higher == me || x.Lower == me);
            if (last == null) return "your season is over";
            if (!last.Complete || last.Loser != me) return null;
            // Losing the 7/8 play-in game still leaves the 8th-seed game.
            if (last.Round.Contains("Play-In 7/8")) return null;
            return $"out in the {RoundName(last.Round)}";
        }
        if (s.Phase == SessionPhase.Offseason || s.HumanLeague is not { } hl) return null;
        var cs = hl.Season;
        if (cs.Stage == Hardwood.Core.World.CompetitionSeason.RegularSeason || cs.IsComplete) return null;
        // Still in a continental cup (code review): not over yet.
        if (!s.HumanSeasonOver) return null;
        if (cs.Fixtures.Any(f => !f.Played && (f.HomeId == me.Id || f.AwayId == me.Id))) return null;
        if (cs.Series.Any(x => !x.Complete && (x.HighId == me.Id || x.LowId == me.Id))) return null;
        var mine = cs.Series.Where(x => x.HighId == me.Id || x.LowId == me.Id).ToList();
        if (mine.Count == 0) return "your season is over";
        var lastSeries = mine[^1];
        // Run 423: a club whose last series was a win with nothing left to play (a tier-2 club that kept its place in the
        // promotion playoff) had no line at all while the league played on.
        return lastSeries.LoserId == me.Id ? $"out in the {RoundName(lastSeries.Round)}"
            : lastSeries.Round == Hardwood.Core.Season.Postseason.ThirdFinal ? "third-place winners" : "your season is over";   // H1061 (bug run B9): said only a month later, once the league was done
    }

    /// <summary>K33 (run 186): the college stage under the program's name: "March Madness · First Four" in title case (the
    /// event's name), every other stage in lower case as before ("conference tournament").</summary>
    public static string CollegeStageWords(string stage) =>
        stage.StartsWith(Hardwood.Core.College.CollegeWorld.Madness, StringComparison.Ordinal) ? stage.Replace(": ", " · ")
        : stage.StartsWith(Hardwood.Core.College.CollegeWorld.Nit, StringComparison.Ordinal) ? stage : stage.ToLower();   // H479 (run 371): "nit"

    private static string RoundName(string round)
    {
        var r = round.StartsWith("East ") || round.StartsWith("West ") ? round[5..] : round;
        // H874 (run 558): "West Finals" lost its conference here, so a club beaten in them was "out in the finals".
        return r == "Finals" && r != round ? "conference finals" : r.ToLower();
    }

    /// <summary>The top bar's last-save line and its hover text (D74 B).</summary>
    public static (string text, string tip) SaveLine(GameSession s)
    {
        if (s.Save == null || s.LastSaved == default) return ("Not saved", "This career has no save file.");
        string text = s.LastSaved == s.Today ? "Saved today" : $"Saved {s.LastSaved:MMM d}";
        return (text, $"The game saves every {GameSession.SaveEveryDays} days, when the season moves on (preseason, season, playoffs, each summer step), after your decisions, and when you go to the main menu or close the window. Leave in the middle of your own game and it starts again from the tip-off. Settings has Save now.");
    }

    /// <summary>Save before leaving the career (main menu or closing the window, D74 B). Not while a day is being played:
    /// the career is then at most a week behind, as after a crash.</summary>
    public bool SaveOnLeave()
    {
        if (Session == null || IsBusy) return false;
        if (CurrentPage is LiveGameViewModel { Watching: true } other) other.LeaveWatch();   // W1 (run 583): the day is closed, your own game in it
        // D75 A (run 69): leaving mid-game, a halftime read you applied was for the second half only: save your own plan.
        if (CurrentPage is LiveGameViewModel live) { live.RestoreRead(); live.ClearShouts(); live.LeaveFinished(); }   // M3 review (run 150): shouts are for one game; H997 (run 584)
        try { Session.SaveNow(); return true; }
        catch (Exception e) { Console.Error.WriteLine($"Save on leave failed: {e.Message}"); return false; }
    }

    [RelayCommand]
    public void BackToStart()
    {
        SaveOnLeave();
        Session = null;
        HasSession = false;
        ThemeService.Apply(null);
        Nav.Clear();
        CurrentPage = new StartViewModel(this);
    }
}
