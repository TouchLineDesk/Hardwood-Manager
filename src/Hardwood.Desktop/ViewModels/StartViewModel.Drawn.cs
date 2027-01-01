using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.Season;
using Hardwood.Core.World;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 369: one saved career on the start screen. <paramref name="Card"/> is null when the file can't be read.</summary>
public sealed record SavedCareer(string Path, DateTime Saved, SaveCard? Card, Team? Club, IReadOnlyList<SaveBackups.Offer> Offers, IRelayCommand Load)
{
    public string File => System.IO.Path.GetFileName(Path);
    /// <summary>A save cut short (its journal is still beside it) can't be read here, but loading it puts the last whole save back.</summary>
    public bool Interrupted => Card == null && System.IO.File.Exists(Path + "-journal");
    public bool Damaged => Card == null && !Interrupted;
    public string Title => Club?.FullName ?? System.IO.Path.GetFileNameWithoutExtension(Path);
    public string Coach => Card?.Coach ?? "";
    private string SeasonText => Card is { SeasonNo: > 0 } c ? $"{Drawn.Ord(c.SeasonNo)} season" : "";
    private string LeagueText => Card == null ? "" : !Card.Employed ? "Out of work" : Card.League;
    private static string Join(params string[] parts) => string.Join(" · ", parts.Where(p => p.Length > 0));
    /// <summary>"Danny Garrett · ACC · 5th season".</summary>
    public string Line => Join(Coach, LeagueText, SeasonText);
    public string Sub => Damaged ? "This save can't be read" : Interrupted ? "The last save was cut short" : Join(Card!.IsCollege ? "College" : "", LeagueText, SeasonText) is { Length: > 0 } t ? t : File;
    public string Date => Card != null ? Card.Today.ToString("MMM d, yyyy") : "";
    public bool HasDate => Date.Length > 0;
    public string LongDate => Card != null ? Card.Today.ToString("ddd, MMM d, yyyy") : "";
    public string Ago => StartViewModel.Ago(Saved, DateTime.Now);
    public string SavedLine => $"Saved {char.ToLowerInvariant(Ago[0])}{Ago[1..]} · {File}";
    public string Backups => Damaged ? Offers.Count > 0 ? $"Damaged · backup from {Offers[0].Day:MMM d, yyyy}" : "Damaged · no backup" : Offers.Count > 0 ? Drawn.Plural(Offers.Count, "backup") : "";
    public bool HasBackups => Backups.Length > 0;
    public string Button => Damaged && Offers.Count > 0 ? "Load the backup" : "Load";
    public bool CanLoad => !Damaged || Offers.Count > 0;
    public string Why => "Greyed out: the file can't be read and it has no backup";
    public IBrush ButtonFg => Damaged ? Drawn.Amber : Drawn.Ink;
    public IBrush ButtonEdge => Damaged ? Drawn.GoldLine : Drawn.PillLine;
    public string Record => Card is { Employed: true } ? Card.Record : "";
    public string Place => Card?.Place ?? "";
    public string NextText => Card is { Next.Length: > 0 } c ? $"Next: {c.Next}" : "";
    public string WaitingText => Card is { Waiting: > 0 } c ? $"{Drawn.Plural(c.Waiting, "question")} waiting in your Inbox" : "";
    public bool HasNext => NextText.Length > 0;
    public bool HasWaiting => WaitingText.Length > 0;
    public IBrush Banner => Drawn.Banner(Club);
    public IBrush Edge => Drawn.Accent(Club);
}

/// <summary>Run 369: a step in the new career's header.</summary>
public sealed record StartStep(int Number, string Label, bool On, bool Done, IRelayCommand Go)
{
    public string Mark => Done ? "✓" : Number.ToString();
    public IBrush Bg => On ? Drawn.GoldBg : Brushes.Transparent;
    public IBrush Edge => On ? Drawn.Gold : Drawn.PillLine;
    public IBrush Fg => On ? Drawn.Gold : Done ? Drawn.Grey : Drawn.Muted;
    public IBrush DotBg => On ? Drawn.Gold : Done ? Drawn.GreenBg : Drawn.Track;
    public IBrush DotFg => On ? Drawn.DarkInk : Done ? Drawn.Green : Drawn.Muted;
}

/// <summary>Run 369: one of the three places a career can start.</summary>
public sealed record StartWorldCard(string Title, string Text, IReadOnlyList<string> Chips, Hardwood.Core.Presentation.CompetitionBrand? Brand, IBrush Bg, bool On, IRelayCommand Go)
{
    public IBrush Edge => On ? Drawn.Gold : Drawn.Line;
}

/// <summary>Run 369: a playing background or a licence, and what it gives.</summary>
public sealed record CoachOption(string Label, string Gain, bool On, IRelayCommand Go)
{
    public IBrush Bg => On ? Drawn.GoldBg : Drawn.Row;
    public IBrush Edge => On ? Drawn.Gold : Drawn.PillLine;
}

/// <summary>
/// Run 369 (queue item 17, `danny-start-settings-mockup-dec5`): the start screen as drawn (continue, all careers, new career,
/// settings) and the new career's four steps. Step 4 is in
/// StartViewModel.World.cs.
/// </summary>
public sealed partial class StartViewModel
{
    public const int HomeScreen = 0, NewScreen = 1, SettingsScreen = 2;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsHome), nameof(IsNew), nameof(IsSettings))] private int _screen;
    public bool IsHome => Screen == HomeScreen;
    public bool IsNew => Screen == NewScreen;
    public bool IsSettings => Screen == SettingsScreen;

    // ---- The start screen --------------------------------------------------------------------------
    /// <summary>Where the start screen looks for careers (a test points it elsewhere).</summary>
    public static string? FolderOverride { get; set; }
    public static string CareersFolder => FolderOverride ?? Path.GetDirectoryName(DefaultSavePath())!;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasCareers), nameof(NoCareers))] private IReadOnlyList<SavedCareer> _careers = Array.Empty<SavedCareer>();
    /// <summary>The newest career that can be read.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasNewest))] private SavedCareer? _newest;
    public bool HasCareers => Careers.Count > 0;
    public bool NoCareers => !HasCareers;
    public bool HasNewest => Newest != null;
    [ObservableProperty] private bool _fileOpen;
    [RelayCommand] private void ToggleFile() => FileOpen = !FileOpen;

    public void RefreshCareers()
    {
        try
        {
            Careers = SaveCard.Careers(CareersFolder).Select(f =>
            {
                var card = SaveCard.Read(f.Path);
                var offers = SaveBackups.Offers(f.Path);
                // A save that can't be read shows its backup's club.
                var shown = card ?? (offers.Count > 0 ? SaveCard.Read(offers[0].Path) : null);
                Team? club = null;
                try { club = shown?.Club(); _ = club?.FullName; _ = club != null ? ThemeService.AccentFor(club) : default; }
                catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("StartViewModel.Club", e); club = null; }   // one odd card never hides the others
                return new SavedCareer(f.Path, f.Saved, card, club, offers, new RelayCommand(() => Open(f.Path, card == null && !System.IO.File.Exists(f.Path + "-journal"))));
            }).ToList();
        }
        catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("StartViewModel.RefreshCareers", e); Careers = Array.Empty<SavedCareer>(); }
        Newest = Careers.FirstOrDefault(c => c.Card != null);
    }

    /// <summary>Load. A file that couldn't be read here is tried once more first (another program may have held it); only when that
    /// fails does its newest backup take its place, as the button says.</summary>
    private void Open(string path, bool damaged)
    {
        LoadPath = path;
        Backups.Clear(); OnPropertyChanged(nameof(HasBackups));   // another career's buttons
        if (damaged)
        {
            // In use, or not on this PC yet (OneDrive): that isn't damage, so nothing is replaced.
            try { using var probe = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); probe.ReadByte(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Status = $"{System.IO.Path.GetFileName(path)} can't be opened right now: another program may be using it, or it isn't on this PC yet. Try again in a moment.";
                return;
            }
        }
        LoadGame();
        if (damaged && _shell.Session == null && Backups.Count > 0) Backups[0].LoadCommand.Execute(null);
        if (_shell.Session == null) RefreshCareers();
    }

    /// <summary>"Just now", "12 minutes ago", "Yesterday", "Nov 3, 2026".</summary>
    public static string Ago(DateTime then, DateTime now)
    {
        var d = now - then;
        if (d < TimeSpan.FromMinutes(1)) return "Just now";
        if (d < TimeSpan.FromHours(1)) return Drawn.Plural((int)d.TotalMinutes, "minute") + " ago";
        int days = (now.Date - then.Date).Days;
        if (days == 0) return Drawn.Plural((int)d.TotalHours, "hour") + " ago";
        return days == 1 ? "Yesterday" : days < 14 ? $"{days} days ago" : "On " + then.ToString("MMM d, yyyy");
    }

    // ---- S2 (run 607): the last time the game stopped on an error -----------------------------------
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasCrash), nameof(CrashLine), nameof(CrashTip))] private FileInfo? _crash = CrashReport.Unread();
    public bool HasCrash => Crash != null;
    public string CrashLine => Crash is { } f ? $"{Ago(CrashReport.When(f), DateTime.Now)}. Your careers are as they were last saved." : "";
    public string CrashTip => Crash?.FullName ?? "";
    /// <summary>Opens a file with the program this PC uses for it (a test looks at what would open).</summary>
    public static Action<string> OpenFile { get; set; } = path => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });

    /// <summary>Opened: it stays here until you leave this screen, and the next start doesn't offer it again.</summary>
    [RelayCommand]
    private void OpenCrash()
    {
        if (Crash is not { } f) return;
        try { OpenFile(f.FullName); CrashReport.Seen(f); Status = ""; }
        catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("StartViewModel.OpenCrash", e); Status = $"The report couldn't be opened. It is here: {f.FullName}"; }
    }

    [RelayCommand]
    private void DismissCrash()
    {
        if (Crash is { } f) CrashReport.Seen(f);
        Crash = null;
    }

    public string VersionText => "v" + VersionNumber;
    public static string VersionNumber
    {
        get
        {
            var v = System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(StartViewModel).Assembly)?.InformationalVersion ?? "";
            return v.Split('+')[0];
        }
    }

    /// <summary>The packs on this PC: a tick for each one in use.</summary>
    public IReadOnlyList<DrawnFact> Packs
    {
        get
        {
            static DrawnFact P(string name, bool on) => new("", on ? $"✓ {name}" : $"— {name} not installed", on ? Drawn.Green : Drawn.Muted);
            return new[]
            {
                P("Logo pack", Graphics.LogoPackService.Pack.FileCount > 0 || !Graphics.GraphicsPackService.Pack.IsEmpty),
                P("Face pack", Hardwood.Core.Portraits.FaceLibrary.LooksLikePack(AppSettings.Current.FaceFolder)),
                P("Voice pack", VoiceReady),
            };
        }
    }

    /// <summary>The voice pack is there and, once it has been checked, works.</summary>
    public static bool VoiceReady => Audio.StudioSpeech.StatusIfReady != null ? Audio.StudioSpeech.Installed : Directory.Exists(Audio.StudioSpeech.PackFolder);

    /// <summary>The name pack the preview's clubs were named from; another one means building it again.</summary>
    private string? _names;
    private static string NamesNow() => $"{AppSettings.Current.NamePackFile}|{Graphics.NamePackService.File()}";

    [ObservableProperty] private SettingsViewModel? _settings;
    [RelayCommand]
    private void OpenSettings()
    {
        Settings = new SettingsViewModel(_shell, PreviewLeagues, GoHome);
        Screen = SettingsScreen;
    }

    [RelayCommand]
    public void GoHome()
    {
        Screen = HomeScreen; Settings = null; Status = ""; CloseDialogs();
        RefreshCareers(); OnPropertyChanged(nameof(Packs));
    }

    /// <summary>Closes the game's window.</summary>
    [RelayCommand]
    private void Quit()
    {
        if (Avalonia.Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime app) app.MainWindow?.Close();
    }

    // ---- New career: the steps ------------------------------------------------------------------------
    [ObservableProperty] private int _step = 1;
    [ObservableProperty] private IReadOnlyList<StartStep> _steps = Array.Empty<StartStep>();
    private static readonly string[] StepNames = { "Where you start", "Your team", "Your coach", "Your world" };
    public bool Step1 => Step == 1;
    public bool Step2 => Step == 2;
    public bool Step3 => Step == 3;
    public bool Step4 => Step == 4;
    public string NextLabel => Step < 4 ? $"Next: {StepNames[Step].ToLowerInvariant()}" : "";
    public bool HasNextStep => Step < 4;

    partial void OnStepChanged(int value) => StepDrawn();
    private void StepDrawn()
    {
        Steps = StepNames.Select((n, i) => new StartStep(i + 1, n, Step == i + 1, Step > i + 1, new RelayCommand(() => Step = i + 1))).ToList();
        foreach (var p in new[] { nameof(Step1), nameof(Step2), nameof(Step3), nameof(Step4), nameof(NextLabel), nameof(HasNextStep) }) OnPropertyChanged(p);
        CloseDialogs(); ReadyDrawn(); WorldDrawn();
    }

    /// <summary>New career: college first (Danny's first play-through, and the mock-up's first card).</summary>
    [RelayCommand]
    public void OpenNew()
    {
        Status = ""; Step = 1;
        if (_preview != null && _names != NamesNow()) { _previewTried = false; _startChosen = false; }   // its leagues may have new names
        Screen = NewScreen;
        if (PlayLeague is "" || !_startChosen) { PlayLeague = CollegeChoice; _startChosen = true; }
        EnsurePreview();
        WorldsDrawn(); StepDrawn(); CoachDrawn();
    }
    private bool _startChosen;

    [RelayCommand] private void NextStep() { if (Step < 4) Step++; }
    [RelayCommand] private void PrevStep() { if (Step > 1) Step--; else GoHome(); }

    // ---- Step 1: where you start -------------------------------------------------------------------
    [ObservableProperty] private IReadOnlyList<StartWorldCard> _worlds = Array.Empty<StartWorldCard>();
    [ObservableProperty] private IReadOnlyList<DrawnPill> _leaguePills = Array.Empty<DrawnPill>();
    public bool HasLeaguePills => LeaguePills.Count > 0;
    public string LeaguePillsHead => InUsa ? "LEAGUE · THE NBA, OR START BELOW IT AND CLIMB" : "LEAGUE";

    private static IEnumerable<CompetitionProfile> Domestic => Competitions.Current.Where(c => c.Kind == CompetitionKind.Domestic);
    private CompetitionProfile? PlayProfile => Domestic.FirstOrDefault(c => c.Name == PlayLeague);
    private bool InCollege => PlayLeague == CollegeChoice;
    private bool InUsa => PlayLeague == Hardwood.Core.Names.Brand.Top || PlayProfile is { } p && UsaPyramid.IsPyramid(p.Key);

    private void WorldsDrawn()
    {
        string top = Hardwood.Core.Names.Brand.Top;
        var abroad = Domestic.Where(c => !UsaPyramid.IsPyramid(c.Key)).ToList();
        static IBrush Fade(string hex) => new LinearGradientBrush
        {
            StartPoint = new(0, 0, Avalonia.RelativeUnit.Relative), EndPoint = new(1, 1, Avalonia.RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse(hex), 0), new GradientStop(Color.Parse("#171B23"), 0.7) },
        };
        IRelayCommand To(string league) => new RelayCommand(() => PlayLeague = league);
        Worlds = new[]
        {
            new StartWorldCard("College basketball", "All 365 Division I programs. Recruit high-school players, four years each, March Madness.",
                new[] { "365 programs", "Recruiting", "March Madness" }, Hardwood.Core.Presentation.CompetitionBrand.Ncaa(), Fade("#3A1F0C"), InCollege, To(CollegeChoice)),
            new StartWorldCard("The NBA", "The real league: teams, players, contracts and history. Promotion and relegation with the leagues below.",
                new[] { $"{_preview?.Teams.Count ?? 32} franchises", "Transfers", "The draft" }, Hardwood.Core.Presentation.CompetitionBrand.League(top, Hardwood.Core.Names.Brand.TopShort, true), Fade("#14243F"), InUsa, To(top)),
            new StartWorldCard("A league abroad", "From Spain and Turkey to Japan and Brazil, with the EuroLeague on top for Europe's best.",
                new[] { $"{abroad.Count} leagues", "Continental cups", "Buyouts" }, Hardwood.Core.Presentation.CompetitionBrand.National("FIBA"), Fade("#251F3A"), !InCollege && !InUsa,
                To(abroad.FirstOrDefault(c => c.Key == Competitions.Spain)?.Name ?? abroad[0].Name)),
        };
        DrawnPill Pill(string label, string league) => new(label, PlayLeague == league, To(league));
        LeaguePills = InCollege ? Array.Empty<DrawnPill>()
            : InUsa ? Domestic.Where(c => UsaPyramid.IsPyramid(c.Key)).OrderBy(c => UsaPyramid.Level(c.Key)).Select(c => Pill(c.Name, c.Name)).Prepend(Pill(top, top)).ToList()
            : abroad.Select(c => Pill(c.Country.Length > 0 && !c.Name.Contains(c.Country) ? $"{c.Name} · {c.Country}" : c.Name, c.Name)).ToList();
        OnPropertyChanged(nameof(HasLeaguePills)); OnPropertyChanged(nameof(LeaguePillsHead));
    }

    // ---- Step 2: your team --------------------------------------------------------------------------
    private const string AllGroups = "All";
    [ObservableProperty] private string _query = "";
    [ObservableProperty] private string _group = AllGroups;
    [ObservableProperty] private bool _moreGroups;
    [ObservableProperty] private IReadOnlyList<TeamChoice> _shownTeams = Array.Empty<TeamChoice>();
    [ObservableProperty] private IReadOnlyList<DrawnPill> _groupPills = Array.Empty<DrawnPill>();
    partial void OnQueryChanged(string value) => ShowTeams();
    partial void OnGroupChanged(string value) { ShowTeams(); GroupsDrawn(); }
    partial void OnMoreGroupsChanged(bool value) => GroupsDrawn();

    private string Noun => InCollege ? "program" : PlayLeague == Hardwood.Core.Names.Brand.Top ? "franchise" : "club";
    public string TeamTitle => $"Choose your {Noun}";
    public string TeamSub => $"{PlayLeague} · {Drawn.Plural(_teams.Count, Noun)}";
    public string SearchHint => $"Search {Drawn.Plural(_teams.Count, Noun)}";
    public string TeamHead => Noun.ToUpperInvariant();
    public string NoTeams => ShownTeams.Count == 0 ? "No team matches. Clear the search or press All." : "";

    private void TeamsDrawn()
    {
        ShowTeams(); GroupsDrawn();
        foreach (var p in new[] { nameof(TeamTitle), nameof(TeamSub), nameof(SearchHint), nameof(TeamHead) }) OnPropertyChanged(p);
        if (Screen == NewScreen) WorldsDrawn();
    }

    private void ShowTeams()
    {
        string q = Query.Trim();
        ShownTeams = _teams.Where(t => (Group == AllGroups || t.Group == Group) && (q.Length == 0 || Matches(t.Name, q) || t.Team.Abbreviation.Equals(q, StringComparison.OrdinalIgnoreCase))).ToList();
        OnPropertyChanged(nameof(NoTeams));
    }

    private void GroupsDrawn()
    {
        var groups = _teams.Select(t => t.Group).Where(g => g.Length > 0).Distinct().ToList();
        if (groups.Count == 0) { GroupPills = Array.Empty<DrawnPill>(); return; }
        var power = InCollege ? Hardwood.Core.College.CollegeWorld.Conferences.Where(c => c.Power).Select(c => c.Short).ToHashSet() : groups.ToHashSet();
        var shown = groups.Where(g => power.Contains(g) || MoreGroups || g == Group).OrderBy(g => power.Contains(g) ? 0 : 1).ThenBy(g => g);
        DrawnPill Pill(string g) => new(g, Group == g, new RelayCommand(() => Group = g));
        var pills = shown.Select(Pill).Prepend(Pill(AllGroups)).ToList();
        if (groups.Count > power.Count) pills.Add(new DrawnPill(MoreGroups ? "Fewer conferences" : "More conferences…", false, new RelayCommand(() => MoreGroups = !MoreGroups)));
        GroupPills = pills;
    }

    private void PickTeam(TeamChoice c) { _teamPicked = true; OutOfWork = false; SelectedTeam = c; }   // run 460 (review): a team picked anywhere is the team you coach

    /// <summary>A random team from the ones shown.</summary>
    [RelayCommand]
    private void RandomTeam()
    {
        var pool = ShownTeams.Where(t => t != SelectedTeam).ToList();
        if (pool.Count > 0) PickTeam(pool[Random.Shared.Next(pool.Count)]);
    }

    partial void OnSelectedTeamChanged(TeamChoice? oldValue, TeamChoice? newValue)
    {
        if (oldValue != null) oldValue.Picked = false;
        if (newValue != null) newValue.Picked = true;
        TeamDrawn();
    }

    [ObservableProperty] private IBrush _teamBanner = Drawn.Card;
    [ObservableProperty] private IBrush _teamEdge = Drawn.Line;
    [ObservableProperty] private string _teamPlace = "";
    [ObservableProperty] private string _teamGoal = "";
    public string BossHead => InCollege ? "THE AD ASKS" : "THE OWNER ASKS";
    [ObservableProperty] private IReadOnlyList<DrawnFact> _teamFacts = Array.Empty<DrawnFact>();

    /// <summary>The picked team's arena by name, when the game knows it.</summary>
    private static string? ArenaOf(Team t, bool college) => college ? Hardwood.Core.RealWorld.RealColleges.ArenaOf(t.City)
        : Hardwood.Core.RealWorld.RealWorldData.Teams.Concat(Hardwood.Core.RealWorld.RealWorldData.Expansion).FirstOrDefault(r => r.City == t.City && r.Name == t.Name)?.Arena ?? RealClubs.ArenaOf(t);

    private void TeamDrawn()
    {
        if (SelectedTeam is not { } c || _preview == null || _previewWorld == null) { TeamFacts = Array.Empty<DrawnFact>(); return; }
        var t = c.Team;
        TeamBanner = Drawn.Banner(t); TeamEdge = Drawn.Accent(t);
        TeamPlace = string.Join(" · ", new[] { c.Group.Length > 0 ? InCollege ? c.Group : $"{t.Conference} · {t.Division}" : PlayLeague, ArenaOf(t, InCollege) ?? $"{t.ArenaCapacity:N0} seats" });
        var (goal, text) = GameSession.FirstGoal(_preview, _previewWorld, t);
        TeamGoal = $"{char.ToUpperInvariant(text[0])}{text[1..]}. Around {goal.TargetWins} {(InCollege ? "regular-season " : "")}wins.";
        var facts = new List<DrawnFact>
        {
            new("Outlook", c.Strength, c.OutlookFg),
            new("Prestige", $"{c.Prestige} of 5", Drawn.Ink, c.PrestigeTip),
            new("Top eight's ability", $"{c.CoreCa:F0}", new SolidColorBrush(Controls.AbilityBadge.CaColor($"{c.CoreCa:F0}"))),
        };
        if (!InCollege) facts.Add(new("Payroll", c.Payroll, Drawn.Ink));
        facts.Add(new(InCollege ? "Athletic director" : "Owner", $"{t.Owner.Name} · {t.Owner.Style.ToLowerInvariant()}", Drawn.Ink));
        TeamFacts = facts;
        OnPropertyChanged(nameof(BossHead));
        SuggestName(); ReadyDrawn(); WorldDrawn();
    }

    // ---- Step 3: your coach -------------------------------------------------------------------------
    [ObservableProperty] private IReadOnlyList<CoachOption> _backgroundCards = Array.Empty<CoachOption>();
    [ObservableProperty] private IReadOnlyList<CoachOption> _licenceCards = Array.Empty<CoachOption>();
    public IReadOnlyList<DrawnPill> Presets => _presets ??= new (string, CoachAttr[])[]
    {
        ("Balanced", Array.Empty<CoachAttr>()), ("Tactician", new[] { CoachAttr.Tactics, CoachAttr.Offence, CoachAttr.Defence }),
        ("Developer", new[] { CoachAttr.Development, CoachAttr.ManManagement, CoachAttr.Motivation }), ("Motivator", new[] { CoachAttr.Motivation, CoachAttr.ManManagement, CoachAttr.Discipline }),
    }.Select(p => new DrawnPill(p.Item1, false, new RelayCommand(() => { _ratingsMine = false; _focus = p.Item2; Spread(p.Item2); }))).ToList();
    private IReadOnlyList<DrawnPill>? _presets;

    public int PointsBudget => Coach.Budget(CoachBackground, CoachLicence);
    public string PointsText => PointsLeft == 0 ? $"All {PointsBudget} points used" : PointsLeft > 0 ? $"{PointsLeft} of {PointsBudget} points left" : $"{Drawn.Plural(-PointsLeft, "point")} over: lower something";
    public IBrush PointsFg => PointsLeft == 0 ? Drawn.Green : PointsLeft > 0 ? Drawn.Amber : Drawn.Red;
    public double StartReputation => Coach.StartingReputation(CoachBackground, CoachLicence);
    public string ReputationText => $"{StartReputation:0}";
    public string ReputationWord => ProfileViewModel.ReputationWord(StartReputation);
    public static string BackgroundName(CoachBackground b) => b switch { CoachBackground.CollegeStar => "College star", CoachBackground.ExPro => "Ex-pro", CoachBackground.ExAllStar => "Ex-All-Star", _ => "None" };
    public static string LicenceName(CoachLicence l) => l == CoachLicence.Pro ? "Pro licence" : $"Licence {l}";

    private CoachAttr[] _focus = Array.Empty<CoachAttr>();
    /// <summary>A quick start: the focus ratings first (up to 11 over the least each), the rest shared out evenly.</summary>
    private void Spread(CoachAttr[] focus)
    {
        int left = PointsBudget - CoachAttrs.Count * Coach.MinAttr;
        foreach (var r in CoachAttrs) r.Value = Coach.MinAttr;
        foreach (var a in focus) { int add = Math.Min(11, left); CoachAttrs.First(r => r.Attr == a).Value += add; left -= add; }
        while (left > 0 && CoachAttrs.Where(r => r.Value < Coach.MaxAttr).MinBy(r => r.Value) is { } low) { low.Value++; left--; }
        CoachChanged();
    }

    private void CoachDrawn()
    {
        string Gain(CoachBackground b, CoachLicence l) =>
            $"+{Coach.Budget(b, l) - Coach.Budget(CoachBackground.None, CoachLicence.C)} points · +{Coach.StartingReputation(b, l) - Coach.StartingReputation(CoachBackground.None, CoachLicence.C):0} reputation";
        BackgroundCards = Backgrounds.Select(b => new CoachOption(BackgroundName(b), Gain(b, CoachLicence.C), b == CoachBackground, new RelayCommand(() => CoachBackground = b))).ToList();
        LicenceCards = Licences.Select(l => new CoachOption(LicenceName(l), Gain(CoachBackground.None, l), l == CoachLicence, new RelayCommand(() => CoachLicence = l))).ToList();
        foreach (var p in new[] { nameof(PointsLeft), nameof(PointsBudget), nameof(PointsText), nameof(PointsFg), nameof(StartReputation), nameof(ReputationText), nameof(ReputationWord) }) OnPropertyChanged(p);
        ReadyDrawn();
    }

    partial void OnCoachFirstChanged(string value) { SuggestName(); ReadyDrawn(); }
    partial void OnCoachLastChanged(string value) { SuggestName(); ReadyDrawn(); }

    // ---- Step 4: your world --------------------------------------------------------------------------
    [ObservableProperty] private bool _starting;
    partial void OnStartingChanged(bool value) => ReadyDrawn();
    public string CoachFullName => $"{(string.IsNullOrWhiteSpace(CoachFirst) ? "Alex" : CoachFirst.Trim())} {(string.IsNullOrWhiteSpace(CoachLast) ? "Morgan" : CoachLast.Trim())}";

    private bool _nameTyped;
    /// <summary>Each career gets its own file, named after the team and the coach, until you type a name yourself.</summary>
    private void SuggestName()
    {
        if (Screen != NewScreen || SelectedTeam == null || _nameTyped) return;
        string stem = Slug($"{(OutOfWork ? "free agent" : SelectedTeam.Team.City)} {CoachFullName.Split(' ')[^1]}");   // run 460 (review)
        string path = Path.Combine(CareersFolder, stem + ".hwsave");
        for (int n = 2; Taken(path); n++) path = Path.Combine(CareersFolder, $"{stem}-{n}.hwsave");
        SavePath = path; _saveName = Path.GetFileName(path);
        OnPropertyChanged(nameof(SaveName));
    }
    private static bool Taken(string path) => System.IO.File.Exists(path) || SaveBackups.Offers(path).Count > 0;
    private static string Slug(string text)
    {
        var flat = new string(Hardwood.Core.Names.Written.Plain(text).Where(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '-').ToArray()).ToLowerInvariant();
        var slug = string.Join("-", flat.Split(new[] { ' ', '-' }, StringSplitOptions.RemoveEmptyEntries));
        return slug.Length > 0 ? slug : "career";
    }

    private string _saveName = "";
    /// <summary>The save's file name as typed (in the careers folder; ".hwsave" is added when it's left off).</summary>
    public string SaveName
    {
        get => _saveName;
        set
        {
            if (value == null || value == _saveName) return;
            _saveName = value; _nameTyped = true;
            if (NameProblem(value).Length == 0)
            {
                var name = value.Trim();
                SavePath = Path.Combine(CareersFolder, name.EndsWith(".hwsave", StringComparison.OrdinalIgnoreCase) ? name : name + ".hwsave");
            }
            ReadyDrawn();
        }
    }

    private static readonly HashSet<string> Devices = new(StringComparer.OrdinalIgnoreCase) { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" };
    /// <summary>What's wrong with a typed file name ("" when it can be one, on Windows too).</summary>
    public static string NameProblem(string typed)
    {
        var name = typed.Trim();
        var stem = name.EndsWith(".hwsave", StringComparison.OrdinalIgnoreCase) ? name[..^7] : name;
        if (stem.Trim('.', ' ').Length == 0) return "Greyed out: give the save file a name.";
        if (name.Any(c => c < ' ' || "/\\<>:\"|?*".Contains(c)) || Devices.Contains(stem.Split('.')[0].Trim())) return "Greyed out: that can't be a file name. Use letters, numbers, spaces and dashes.";
        if (stem.EndsWith(".bak1", StringComparison.OrdinalIgnoreCase) || stem.EndsWith(".bak2", StringComparison.OrdinalIgnoreCase) || stem.EndsWith(".damaged", StringComparison.OrdinalIgnoreCase)) return "Greyed out: that name is kept for backups. Choose another.";
        return "";
    }

    /// <summary>The seed as typed; the world is built from it when the box is left, on Enter, or at the start.</summary>
    [ObservableProperty] private string _seedTyped = "2026";
    partial void OnSeedTypedChanged(string value) => ReadyDrawn();
    public void CommitSeed() { if (SeedTyped != SeedText && ulong.TryParse(SeedTyped, out _)) SeedText = SeedTyped; }

    /// <summary>Why the career can't start yet ("" when it can).</summary>
    public string NotReady
    {
        get
        {
            if (Starting) return "Building the world…";
            if (!ulong.TryParse(SeedTyped, out _)) return "Greyed out: the world seed must be a number.";
            if (SelectedTeam == null) return "Greyed out: pick a team first (step 2).";
            if (PointsLeft > 0) return $"Greyed out: spend your {Drawn.Plural(PointsLeft, "coaching point")} first (step 3).";
            if (PointsLeft < 0) return $"Greyed out: you are {Drawn.Plural(-PointsLeft, "point")} over (step 3).";
            if (NameProblem(SaveName) is { Length: > 0 } name) return name;
            if (Taken(SavePath)) return "Greyed out: another career has that file name. Choose another.";
            return "";
        }
    }
    public bool CanStart => NotReady.Length == 0;
    public string ReadyText => CanStart ? "Ready." : NotReady;
    public IBrush ReadyFg => CanStart || Starting ? Drawn.Green : Drawn.Red;
    public string StartLabel => Starting ? "Starting…" : "✓ Start career";

    private void ReadyDrawn()
    {
        if (Screen != NewScreen) return;
        foreach (var p in new[] { nameof(CoachFullName), nameof(HeadCoach), nameof(SaveName), nameof(NotReady), nameof(ReadyText), nameof(ReadyFg), nameof(StartLabel) }) OnPropertyChanged(p);
        OnPropertyChanged(nameof(CanStart)); StartCareerCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Start career: shows "Starting…" first, then builds the world.</summary>
    [RelayCommand(CanExecute = nameof(CanStart))]
    private void StartCareer()
    {
        if (!CanStart) return;
        Starting = true;
        Avalonia.Threading.Dispatcher.UIThread.Post(() => { CommitSeed(); NewGame(); Starting = false; }, Avalonia.Threading.DispatcherPriority.Background);
    }
}
