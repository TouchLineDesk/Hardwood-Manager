using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

public sealed partial class TeamChoice : ObservableObject
{
    public required Team Team { get; init; }
    public string Name => Team.FullName;
    /// <summary>NABL: conference and division; abroad: the league.</summary>
    public string League { get; init; } = "";
    public string Conference => League.Length > 0 ? League : $"{Team.Conference} · {Team.Division}";
    public double CoreCa { get; init; }
    public double LeagueCoreCa { get; init; }
    /// <summary>A fixed outlook (college programs are ranked nationally); otherwise from the core ability.</summary>
    public string? Outlook { get; init; }
    public string Strength => Outlook ?? (CoreCa - LeagueCoreCa >= 6 ? "Contender" : CoreCa - LeagueCoreCa >= 1.5 ? "Playoff team" : CoreCa - LeagueCoreCa >= -4 ? "Middle of the pack" : "Rebuilding");
    public string Payroll { get; init; } = "";
    /// <summary>The second line under the outlook: the core ability and the payroll (review #11, run 33).</summary>
    public string Detail => $"core {CoreCa:F0} · {Payroll}";
    /// <summary>The best player's name: in full, or with an initial when it's long ("G. Antetokounmpo"), so the column never cuts it off.</summary>
    public string Star { get; init; } = "";
    /// <summary>His position and ability, on the line under his name.</summary>
    public string StarDetail { get; init; } = "";

    // Run 369 (as drawn): the conference filter, prestige of five, and the best player's two numbers.
    public string Group { get; init; } = "";
    public int Prestige { get; init; }
    public string PrestigeTip { get; init; } = "";
    public Player? Best { get; init; }
    public string Ca => Best?.CurrentAbility.ToString() ?? "";
    public string Pa => Best?.PotentialAbility.ToString() ?? "";
    public Avalonia.Media.IBrush CaFg => new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Controls.AbilityBadge.CaColor(Ca));
    public Avalonia.Media.IBrush PaFg => new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Controls.AbilityBadge.PaColor(Pa));
    public IReadOnlyList<Avalonia.Media.IBrush> Pips => Enumerable.Range(1, 5).Select(i => i <= Prestige ? Drawn.Gold : Drawn.PillLine).ToList();
    public Avalonia.Media.IBrush OutlookBg => Strength switch { "National contender" or "Contender" => Drawn.GreenBg, "Tournament team" or "Playoff team" => Drawn.BlueBg, "Rebuilding" => Drawn.B("#3A1E1E"), _ => Drawn.AmberBg };
    public Avalonia.Media.IBrush OutlookFg => Strength switch { "National contender" or "Contender" => Drawn.Green, "Tournament team" or "Playoff team" => Drawn.Blue, "Rebuilding" => Drawn.Red, _ => Drawn.Amber };
    [ObservableProperty, NotifyPropertyChangedFor(nameof(RowBg), nameof(RowEdge))] private bool _picked;
    public Avalonia.Media.IBrush RowBg => Picked ? Drawn.B("#222A38") : Avalonia.Media.Brushes.Transparent;
    public Avalonia.Media.IBrush RowEdge => Picked ? Drawn.Gold : Avalonia.Media.Brushes.Transparent;
    public IRelayCommand? Pick { get; set; }

    public static string ShortName(Player p) => p.Name.Length <= 16 ? p.Name : $"{p.FirstName[0]}. {p.LastName}";
}

/// <summary>A league outside the NABL and whether it runs the full match engine in the new career (decision #40).</summary>
public sealed partial class LeagueChoice : ObservableObject
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    [ObservableProperty] private bool _fullSim;
}

/// <summary>One coaching attribute on the coach-creation panel, adjusted with − and + inside the points budget.</summary>
public sealed partial class CoachAttrRow : ObservableObject
{
    public required Hardwood.Core.Jobs.CoachAttr Attr { get; init; }
    public required StartViewModel Owner { get; init; }
    public string Label => Hardwood.Core.Jobs.Coach.Label(Attr);
    public string Tip => Hardwood.Core.Jobs.Coach.Describe(Attr);
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Fill), nameof(Ink), nameof(Chip), nameof(BarBrush))] private int _value = 10;
    public string What => Hardwood.Core.Jobs.Coach.Describe(Attr).TrimEnd('.');
    public double Fill => Value * 5;
    public Avalonia.Media.IBrush Ink => Drawn.B(Controls.RatingTiers.Ink(Value));
    public Avalonia.Media.IBrush Chip => Drawn.B(Controls.RatingTiers.Fill(Value));
    public Avalonia.Media.IBrush BarBrush => Drawn.B(Controls.RatingTiers.Bar(Value));
    public bool CanUp => Value < Hardwood.Core.Jobs.Coach.MaxAttr && Owner.PointsLeft > 0;
    public bool CanDown => Value > Hardwood.Core.Jobs.Coach.MinAttr;
    public string UpWhy => Value >= Hardwood.Core.Jobs.Coach.MaxAttr ? "Greyed out: 20 is the most" : "Greyed out: no points left. Lower another rating first";
    public string DownWhy => "Greyed out: 5 is the least";
    [RelayCommand(CanExecute = nameof(CanUp))] private void Up() { if (CanUp) { Value++; Owner.RatingMoved(); } }
    [RelayCommand(CanExecute = nameof(CanDown))] private void Down() { if (CanDown) { Value--; Owner.RatingMoved(); } }
    public void Recheck() { UpCommand.NotifyCanExecuteChanged(); DownCommand.NotifyCanExecuteChanged(); OnPropertyChanged(nameof(UpWhy)); }
}

public sealed partial class StartViewModel : ViewModelBase
{
    private readonly MainViewModel _shell;
    /// <summary>Run 582 (Danny, Dec 29: "yes on please tactics bore me"): a new career starts with "My assistant runs the games" on.</summary>
    public const bool AssistantRunsNewCareers = true;
    /// <summary>What a start screen opens with. The tests turn it off for the many careers that need the coach's own bench (TestLogSetup).</summary>
    public static bool AssistantRunsAtFirst { get; set; } = AssistantRunsNewCareers;
    public bool AssistantRuns { get; set; } = AssistantRunsAtFirst;
    [ObservableProperty] private string _seedText = "2026";
    [ObservableProperty] private string _savePath = DefaultSavePath();
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private TeamChoice? _selectedTeam;
    [ObservableProperty] private string _loadPath = DefaultSavePath();

    private readonly ObservableCollection<TeamChoice> _teams = new();
    /// <summary>The clubs of <see cref="PlayLeague"/>. Run 369: the world behind them is built the first time they're asked for, so the
    /// start screen opens at once.</summary>
    public ObservableCollection<TeamChoice> Teams { get { EnsurePreview(); return _teams; } }

    // Your coach (decision #70)
    private const int DefaultAge = 32;
    [ObservableProperty] private string _coachFirst = "Alex";
    [ObservableProperty] private string _coachLast = "Morgan";
    [ObservableProperty] private string _coachNationality = "USA";
    [ObservableProperty] private decimal? _coachAge = DefaultAge;   // run 603: 42 before; a first head-coaching job. It only shows on his profile
    public List<string> Nationalities { get; } = new() { "USA", "Canada", "Spain", "France", "Serbia", "Greece", "Lithuania", "Turkey", "Australia", "Italy", "Germany", "Argentina", "Brazil", "Nigeria", "China", "Slovenia" };
    public List<Hardwood.Core.Jobs.CoachBackground> Backgrounds { get; } = Enum.GetValues<Hardwood.Core.Jobs.CoachBackground>().ToList();
    public List<Hardwood.Core.Jobs.CoachLicence> Licences { get; } = Enum.GetValues<Hardwood.Core.Jobs.CoachLicence>().ToList();
    [ObservableProperty] private Hardwood.Core.Jobs.CoachBackground _coachBackground = Hardwood.Core.Jobs.CoachBackground.None;
    [ObservableProperty] private Hardwood.Core.Jobs.CoachLicence _coachLicence = Hardwood.Core.Jobs.CoachLicence.B;
    partial void OnCoachBackgroundChanged(Hardwood.Core.Jobs.CoachBackground value) { ShareOut(); CoachChanged(); }
    partial void OnCoachLicenceChanged(Hardwood.Core.Jobs.CoachLicence value) { ShareOut(); CoachChanged(); }
    public ObservableCollection<CoachAttrRow> CoachAttrs { get; } = new();
    public int PointsLeft => Hardwood.Core.Jobs.Coach.Budget(CoachBackground, CoachLicence) - CoachAttrs.Sum(r => r.Value);
    /// <summary>Run 598: until you change a rating yourself the points are spent for you, evenly: "Start career" was greyed out on the last
    /// step for four points nobody had mentioned.</summary>
    private bool _ratingsMine, _sharing;
    private void ShareOut()
    {
        if (_ratingsMine || _sharing || CoachAttrs.Count == 0) return;
        _sharing = true;
        try { Spread(_focus); } finally { _sharing = false; }
    }
    public void CoachChanged()
    {
        foreach (var r in CoachAttrs) r.Recheck();
        CoachDrawn();
    }

    /// <summary>A − or a + was pressed: the ratings are yours from here.</summary>
    public void RatingMoved() { _ratingsMine = true; CoachChanged(); }

    /// <summary>A career never starts over the points budget: the highest ratings come down first (the button is greyed before that).</summary>
    private void TrimCoach()
    {
        while (PointsLeft < 0 && CoachAttrs.MaxBy(r => r.Value) is { } top && top.Value > Hardwood.Core.Jobs.Coach.MinAttr) top.Value--;
    }

    public Hardwood.Core.Jobs.Coach BuildCoach() => new()
    {
        FirstName = string.IsNullOrWhiteSpace(CoachFirst) ? "Alex" : CoachFirst.Trim(),
        LastName = string.IsNullOrWhiteSpace(CoachLast) ? "Morgan" : CoachLast.Trim(),
        Nationality = CoachNationality,
        BirthDate = new DateOnly(2026 - (int)(CoachAge ?? DefaultAge), 6, 1),
        Background = CoachBackground,
        Licence = CoachLicence,
        Attributes = CoachAttrs.ToDictionary(r => r.Attr, r => r.Value),
        Reputation = Hardwood.Core.Jobs.Coach.StartingReputation(CoachBackground, CoachLicence),
    };
    /// <summary>Leagues that can run the full match engine; the rest give quick results.</summary>
    public ObservableCollection<LeagueChoice> Leagues => _leagues ??= new(   // built when asked for, so the leagues have their real names
        Hardwood.Core.World.Competitions.Current.Where(c => c.Kind != Hardwood.Core.World.CompetitionKind.GuestPool)
            .Select(c => new LeagueChoice { Key = c.Key, Name = c.Name, FullSim = GameSession.DefaultFullSim.Contains(c.Key) }));
    private ObservableCollection<LeagueChoice>? _leagues;
    private League? _preview;
    private Hardwood.Core.World.GameWorld? _previewWorld;

    /// <summary>Where you can start (stage 3): the top league (the NBA or the NABL), any league abroad, or a college program (C2, #168).</summary>
    public List<string> PlayLeagues => !EnsurePreview() ? new() : new[] { Hardwood.Core.Names.Brand.Top }.Concat(Hardwood.Core.World.Competitions.Current
        .Where(c => c.Kind == Hardwood.Core.World.CompetitionKind.Domestic).Select(c => c.Name)).Append(CollegeChoice).ToList();
    public const string CollegeChoice = "College basketball";
    [ObservableProperty] private string _playLeague = "";
    partial void OnPlayLeagueChanged(string value) { Group = AllGroups; Query = ""; _teamPicked = false; if (EnsurePreview()) FillTeams(); }
    public StartViewModel(MainViewModel shell)
    {
        foreach (var at in Enum.GetValues<Hardwood.Core.Jobs.CoachAttr>()) CoachAttrs.Add(new CoachAttrRow { Attr = at, Owner = this });
        _shell = shell;
        Hardwood.Core.Names.Brand.Real = true;   // every career is the real world; the preview used to set this as it was built
        Controls.CollegeRank.Of = null;   // the last career's poll doesn't rank the clubs on this screen
        RefreshCareers();
        ShareOut();
        CoachChanged();
    }

    public static string DefaultSavePath()
    {
        var dir = FolderOverride ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Hardwood Manager");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "career.hwsave");
    }

    partial void OnSeedTextChanged(string value)
    {
        _previewTried = false;
        Status = "";
        SeedTyped = value;
        if (Screen == NewScreen) EnsurePreview();
        ReadyDrawn();
    }

    [RelayCommand]
    public void RandomSeed() => SeedText = Random.Shared.Next(1, 999_999).ToString();

    private bool _previewTried;
    /// <summary>The world of the typed seed, built when it's first needed. False when the seed isn't a number and no world was built yet.</summary>
    private bool EnsurePreview()
    {
        if (_previewTried) return _preview != null;
        _previewTried = true;
        if (!ulong.TryParse(SeedText, out _)) { Status = "Seed must be a number."; return _preview != null; }
#pragma warning disable MVVMTK0034 // set before the list is filled, without filling it twice
        if (_playLeague.Length == 0) _playLeague = Hardwood.Core.Names.Brand.Top;
#pragma warning restore MVVMTK0034
        Preview();
        return true;
    }

    private void Preview()
    {
        if (!ulong.TryParse(SeedText, out var seed)) return;
        _names = NamesNow(); _choices.Clear();
        // The world is built from the same seed as the career's, so club ids match.
        (_preview, _previewWorld) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        // Run 369: the owners and athletic directors, as a new career draws them (the goal on the team step).
        Hardwood.Core.Jobs.Board.EnsureOwnersAndCoaches(_preview, _previewWorld, seed);
        // The picker shows the clubs as the career will: with the name pack's names if there is one.
        Hardwood.Desktop.Graphics.NamePackService.Current(out _)?.ApplyToClubs(_preview, _previewWorld);
        FillTeams();
    }

    private IEnumerable<(string league, IEnumerable<Team> teams)> PreviewLeagues()
    {
        if (!EnsurePreview() || _preview == null) yield break;
        yield return (Hardwood.Core.Names.Brand.Top, _preview.Teams);
        if (_previewWorld != null)
            foreach (var c in _previewWorld.Competitions.Where(c => c.Profile.Kind != Hardwood.Core.World.CompetitionKind.Continental))
                yield return (c.Profile.Name, c.Clubs);
        if (_previewWorld?.College is { } cw) yield return (CollegeChoice, cw.Programs);
    }

    private bool _teamPicked;
    private static double Core(Team t) => t.Roster.OrderByDescending(p => p.CurrentAbility).Take(8).Select(p => (double)p.CurrentAbility).DefaultIfEmpty(0).Average();

    private void FillTeams()
    {
        if (_preview == null) return;
        // Run 369: a team you picked yourself stays picked when the seed changes (its players don't).
        int? keep = _teamPicked || IsNew ? SelectedTeam?.Team.Id : null;
        _teams.Clear();
        foreach (var c in ChoicesOf(PlayLeague)) _teams.Add(c);
        foreach (var c in _teams) c.Pick = new RelayCommand(() => PickTeam(c));
        SelectedTeam = _teams.FirstOrDefault(t => t.Team.Id == keep) ?? _teams.FirstOrDefault();
        TeamsDrawn();
    }

    /// <summary>Every team of a league you can start in, as the pickers show it.</summary>
    private List<TeamChoice> ChoicesOf(string league) => league == CollegeChoice ? Programs() : Clubs(league);

    private List<TeamChoice> Clubs(string league)
    {
        var list = new List<TeamChoice>();
        bool nabl = league == Hardwood.Core.Names.Brand.Top;
        var comp = nabl ? null : _previewWorld?.Competitions.FirstOrDefault(c => c.Profile.Name == league);
        bool conferences = nabl || comp != null && Hardwood.Core.World.UsaPyramid.IsPyramid(comp.Key);
        var clubs = nabl ? _preview!.Teams.OrderBy(t => t.Conference).ThenBy(t => t.Division).ThenBy(t => t.City).ToList()
            : comp?.Clubs.OrderBy(t => t.City).ToList() ?? new List<Team>();
        if (clubs.Count == 0) return list;
        double leagueCore = clubs.Average(Core);
        var ctx = comp == null ? Hardwood.Core.Jobs.LeagueContext.Nabl(_preview!) : Hardwood.Core.Jobs.LeagueContext.Of(comp);
        var order = clubs.OrderByDescending(t => Hardwood.Core.Jobs.Board.Prestige(ctx, t)).ToList();
        foreach (var t in clubs)
        {
            var star = t.Roster.OrderByDescending(p => p.CurrentAbility).First();
            long pay = ContractMarket.Payroll(t);
            int place = order.IndexOf(t);
            list.Add(new TeamChoice
            {
                Team = t, CoreCa = Core(t), LeagueCoreCa = leagueCore, League = nabl ? "" : league, Group = conferences ? t.Conference.ToString() : "",
                Prestige = 5 - place * 5 / clubs.Count, PrestigeTip = $"How hard the job is to get: {Drawn.Ord(place + 1)} of {clubs.Count} in the league, by the squad",
                Payroll = pay >= 10_000_000 ? $"${pay / 1e6:F0}M" : $"${pay / 1e6:F1}M", Best = star,
                Star = TeamChoice.ShortName(star), StarDetail = $"{star.PrimaryPosition} · ability {star.CurrentAbility}",
            });
        }
        return list;
    }

    /// <summary>College programs, best first: their conference, a national outlook, and no payroll (the classic era, #161).</summary>
    private List<TeamChoice> Programs()
    {
        var list = new List<TeamChoice>();
        if (_previewWorld?.College is not { } cw) return list;
        var ranked = cw.Programs.OrderByDescending(Core).ToList();
        double national = ranked.Average(Core);
        var ranks = cw.PrestigeRanks();
        for (int i = 0; i < ranked.Count; i++)
        {
            var t = ranked[i];
            var conf = Hardwood.Core.College.CollegeWorld.Conferences.First(c => c.Key == cw.ConferenceOf[t.Id]);
            var star = t.Roster.OrderByDescending(p => p.CurrentAbility).First();
            int rank = ranks.GetValueOrDefault(t.Id, ranked.Count);
            list.Add(new TeamChoice
            {
                Team = t, CoreCa = Core(t), LeagueCoreCa = national, League = $"{conf.Short} · {(conf.Power ? "power" : "mid-major")}", Group = conf.Short,
                Outlook = i < 8 ? "National contender" : i < 30 ? "Tournament team" : i < 60 ? "On the bubble" : "Rebuilding",
                Prestige = rank <= 16 ? 5 : rank <= 45 ? 4 : rank <= 100 ? 3 : rank <= 200 ? 2 : 1, PrestigeTip = $"The program's prestige: {Drawn.Ord(rank)} of {ranked.Count}",
                Payroll = "No wages", Best = star,
                Star = TeamChoice.ShortName(star), StarDetail = $"{star.PrimaryPosition} · ability {star.CurrentAbility}",
            });
        }
        return list;
    }

    [RelayCommand]
    public void NewGame()
    {
        EnsurePreview();
        if (_preview == null || SelectedTeam == null || !ulong.TryParse(SeedText, out var seed)) return;
        TrimCoach();
        try
        {
            if (Hardwood.Core.Persistence.SaveBackups.IsBackup(SavePath)) { Status = "That name is kept for a career's backups (.bak1, .bak2): choose another save file name."; return; }
            // Run 356: the last career's pooled connection kept its file open, so a new career under the same name couldn't start.
            using (var old = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={SavePath}")) Microsoft.Data.Sqlite.SqliteConnection.ClearPool(old);
            if (File.Exists(SavePath)) File.Delete(SavePath);
            Hardwood.Core.Persistence.SaveBackups.DeleteFor(SavePath); // P1b: an old career's backups go with it
            Status = "";
            var session = GameSession.NewGame(seed, SelectedTeam.Team.Id, SavePath, fullSim: FullDetail(), coach: BuildCoach(),
                names: Hardwood.Desktop.Graphics.NamePackService.Current(out _), outOfWork: OutOfWork, leftOut: LeftOutKeys(), assistantRuns: AssistantRuns);
            Hardwood.Desktop.Graphics.LogoPackService.Reload();
            _shell.AttachSession(session);
        }
        catch (Exception ex) { Status = ex.Message; }
    }

    /// <summary>P1b (run 258): the rolling backups offered when the save in <see cref="LoadPath"/> won't load, bak1 first.
    /// Empty otherwise.</summary>
    public ObservableCollection<BackupChoice> Backups { get; } = new();
    public bool HasBackups => Backups.Count > 0;

    [RelayCommand]
    public void LoadGame()
    {
        Backups.Clear(); OnPropertyChanged(nameof(HasBackups));
        try
        {
            if (Hardwood.Core.Persistence.SaveBackups.IsBackup(LoadPath))
            {
                Status = "That file is one of a career's backups. Load the career's own save (without .bak1 or .bak2): if it won't load, the game offers its backups.";
                return;
            }
            if (!File.Exists(LoadPath)) { Status = $"No save at {LoadPath}"; OfferBackups(); return; }
            var session = GameSession.Load(LoadPath);
            _shell.AttachSession(session);
        }
        catch (Exception ex)
        {
            Status = ex.Message;
            // A save this build refuses on purpose (the made-up world; a newer college format) isn't damaged: its
            // message already says what to do, and the backups would be refused the same way.
            if (IsRefusal(ex)) return;
            Hardwood.Core.Diagnostics.Log.Caught("StartViewModel.LoadGame", ex);
            OfferBackups();
        }
    }

    /// <summary>A save this build refuses on purpose: the made-up world, a newer college format, a headless simulator file.</summary>
    public static bool IsRefusal(Exception ex) =>
        ex.Message == Hardwood.Core.RealWorld.RealWorldData.MadeUpSaveMessage || ex.Message.Contains("saved by a newer version")
        || ex.Message.Contains("made by the headless simulator");

    private void OfferBackups()
    {
        var path = LoadPath;
        foreach (var o in Hardwood.Core.Persistence.SaveBackups.Offers(path))
            Backups.Add(new BackupChoice(o.Label, () => LoadBackup(path, o)));
        if (Backups.Count == 0) return;
        Status += $"\nThe game keeps your two previous saves: you can load one below. Your file is first kept as "
                  + $"{Path.GetFileNameWithoutExtension(path)}.damaged{Path.GetExtension(path)}, so nothing is lost.";
        OnPropertyChanged(nameof(HasBackups));
    }

    /// <summary>The player chose a backup: keep the damaged file aside, put the backup in its place and load it.</summary>
    public void LoadBackup(string path, Hardwood.Core.Persistence.SaveBackups.Offer offer)
    {
        try { Hardwood.Core.Persistence.SaveBackups.Restore(path, offer); }
        catch (Exception ex)
        {
            Hardwood.Core.Diagnostics.Log.Caught("StartViewModel.LoadBackup", ex);
            Status = $"The backup couldn't be put in place, and nothing was lost: {ex.Message}";
            return;
        }
        try
        {
            var session = GameSession.Load(path);
            Backups.Clear(); OnPropertyChanged(nameof(HasBackups));
            Status = "";
            session.Post("Loaded from a backup", $"Your save couldn't be loaded, so this career was loaded from its backup of {offer.Day:MMM d, yyyy}. "
                + $"The file that wouldn't load was kept as {Path.GetFileNameWithoutExtension(path)}.damaged{Path.GetExtension(path)}.", "Board");
            _shell.AttachSession(session);
        }
        catch (Exception ex)
        {
            Hardwood.Core.Diagnostics.Log.Caught("StartViewModel.LoadBackup", ex);
            Hardwood.Core.Persistence.SaveBackups.PutBack(path); // the damaged file goes back, so the other backup can be tried
            Status = $"The backup from {offer.Day:MMM d, yyyy} couldn't be loaded either: {ex.Message}";
        }
    }
}

/// <summary>P1b (run 258): one rolling backup on the load screen ("Load the backup from Mar 3, 2027").</summary>
public sealed class BackupChoice
{
    public BackupChoice(string label, Action load) { Label = label; LoadCommand = new RelayCommand(load); }
    public string Label { get; }
    public IRelayCommand LoadCommand { get; }
}
