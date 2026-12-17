using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Core.World;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 370: one line of a nation's "how deep" menu. Only the depth the game builds is on; the rest say why not.</summary>
public sealed record WorldDepth(string Label, string Note, bool On)
{
    public IBrush Bg => On ? Drawn.GoldBg : Brushes.Transparent;
    public IBrush Fg => On ? Drawn.Gold : Drawn.Muted;
}

/// <summary>Run 370: a league on a nation's card.</summary>
public sealed record WorldLeague(string Name, string Note);

/// <summary>Run 370: a switch the world setup draws but the game can't do yet (or always does), with the reason.</summary>
public sealed record WorldOption(string Label, string Text, string Why);

/// <summary>Run 370: a nation (or a continental cup) of the new career's world. The row stays while its switch moves, so the list keeps its place.</summary>
public sealed partial class WorldRow : ObservableObject
{
    private readonly StartViewModel _owner;
    private readonly string[] _keys;
    public WorldRow(StartViewModel owner, string id, params string[] keys) { _owner = owner; Id = id; _keys = keys; }
    public string Id { get; }
    public required string Name { get; init; }
    public required string Kicker { get; init; }
    public required string Depth { get; init; }
    public string? Nation { get; init; }
    public bool ShowMark => Nation == null;
    public required CompetitionBrand Brand { get; init; }
    public required IReadOnlyList<WorldDepth> Depths { get; init; }
    public required IReadOnlyList<WorldLeague> Leagues { get; init; }
    public int PlayerCount { get; init; }
    public string Players => PlayerCount > 0 && !IsOut ? PlayerCount.ToString("N0") : "—";
    public bool Mine { get; init; }
    public string Feeds { get; init; } = "";
    public bool IsUsa => Id == StartViewModel.UsaRow;
    public bool IsCollege => Id == StartViewModel.CollegeRow;
    public bool IsCup { get; init; }

    public string CardKicker => Mine ? IsCup ? "YOUR CUP" : "YOUR NATION" : Kicker;
    public IBrush CardEdge => Mine ? Drawn.GreenBar : Drawn.Line;
    public string Why => IsOut ? "Left out" : Mine ? IsCup ? "✓ Your team plays in it" : "✓ Your team plays here" : IsUsa || IsCollege ? "★ Major nation" : Feeds.Length > 0 ? "★ " + Feeds : "Loaded";
    public IBrush WhyFg => IsOut ? Drawn.Muted : Mine ? Drawn.Green : IsUsa || IsCollege || Feeds.Length > 0 ? Drawn.Gold : Drawn.Muted;

    // ---- Run 461: leaving a league out. Only a league abroad that sends no club to a cup (GameWorld.CanLeaveOut), and never the picked team's.
    /// <summary>Whether this nation can be left out of the world (or put back).</summary>
    public bool Removable { get; init; }
    public bool IsOut => _owner.IsLeftOut(Id);
    public double RowOpacity => IsOut ? 0.5 : 1;
    public string RemoveGlyph => IsOut ? "+" : "−";
    public string RemoveName => IsOut ? "Put this nation back" : "Leave this nation out";
    public string RemoveTip => !Removable ? "" : IsOut ? $"Put {Name} back: its clubs and players are built with the world"
        : $"Leave {Name} out: its clubs and players aren't built, so national teams pick only from players who play elsewhere. "
          + (_owner.NationsLostWithout(new[] { Id }) is { Count: > 0 } lost
              ? $"Left with fewer than {Hardwood.Core.International.NationalTeams.MinPool} players, {Drawn.Plural(lost.Count, "national team")} would drop out of FIBA events: {string.Join(", ", lost)}"
              : "Every national team keeps enough players");
    public string RemoveWhy => Removable ? "" : _owner.AnchorIn(_keys) ? (_owner.OutOfWork ? "Greyed out: the team you picked plays here, and the world is built around it" : IsCup ? "Greyed out: your team plays in it" : "Greyed out: your team plays here")
        : IsUsa ? "Greyed out: the NBA and the leagues below it are always loaded: clubs go up and down between them"
        : IsCollege ? "Greyed out: college is always loaded: it is where the pros come from"
        : IsCup ? "Greyed out: a cup stays while the leagues that send clubs to it are loaded"
        : Feeds.Length > 0 ? $"Greyed out: its clubs play in the {Feeds[10..]}, so it stays" : "Greyed out: this league stays";
    [RelayCommand(CanExecute = nameof(Removable))]
    private void ToggleOut()
    {
        _owner.SetLeftOut(Id, !IsOut);
        OnPropertyChanged(string.Empty);
        FullCommand.NotifyCanExecuteChanged(); QuickCommand.NotifyCanExecuteChanged();
    }

    // Full detail or quick results. The USA's switch is for the leagues below the NBA: the NBA always plays in full.
    public bool IsFull => !IsCollege && !IsOut && _keys.All(_owner.InFull);
    private bool Locked => _keys.All(_owner.PlaysIn);
    public string FullLabel => IsUsa ? "All in full" : "Full detail";
    public string QuickLabel => !IsUsa ? "Quick results" : _keys.Any(_owner.PlaysIn) ? "NBA + yours" : "NBA in full";
    public string FullTip => IsUsa ? "Every game in the NBA and the four leagues below it plays on the match engine. Set for the whole career" : "Every game plays on the match engine. Set for the whole career";
    public string FullWhy => "Greyed out: not in the game yet for 365 programs. Your own games and March Madness always play in full";
    public string QuickTip => IsCollege ? "Your own games and March Madness play in full; the rest get quick results"
        : IsUsa ? $"The NBA{(_keys.Any(_owner.PlaysIn) ? " and your first league play" : " plays")} in full; the other leagues get quick results" : "A score and player stats for each game, without playing it out";
    public string QuickWhy => IsCup ? "Greyed out: your first team plays in it, so every game plays in full" : "Greyed out: your first team plays here, so every game plays in full. A later club's league keeps the detail you set now";
    public IBrush FullBg => IsFull ? Drawn.GoldBg : Drawn.Row;
    public IBrush FullFg => IsFull ? Drawn.Gold : Drawn.Grey;
    public IBrush FullEdge => IsFull ? Drawn.Gold : Drawn.PillLine;
    public IBrush QuickBg => IsFull ? Drawn.Row : Drawn.GoldBg;
    public IBrush QuickFg => IsFull ? Drawn.Grey : Drawn.Gold;
    public IBrush QuickEdge => IsFull ? Drawn.PillLine : Drawn.Gold;
    private bool CanFull => !IsCollege && !IsOut;
    private bool CanQuick => (IsCollege || !Locked) && !IsOut;
    [RelayCommand(CanExecute = nameof(CanFull))] private void Full() => Set(true);
    [RelayCommand(CanExecute = nameof(CanQuick))] private void Quick() => Set(false);
    private void Set(bool full)
    {
        if (IsCollege) return;
        _owner.SetDetail(_keys, full);
        OnPropertyChanged(string.Empty);
    }
}

/// <summary>Run 370: a team's card in the picker.</summary>
public sealed record PickCard(TeamChoice Choice, string Line, bool On, IRelayCommand Go)
{
    public Team Team => Choice.Team;
    public string Name => Choice.Name;
    public IBrush Bg => On ? Drawn.GoldBg : Drawn.Row;
    public IBrush Edge => On ? Drawn.Gold : Drawn.Line;
}

/// <summary>
/// Run 370 (queue item 17, part 2, `danny-world-setup-fm-dec5`): the new career's last step, set out like Football Manager's: your
/// team, the active nations and leagues with their detail, the advanced options, the game's size and speed. What a world can't do yet
/// (leaving leagues out, league depth, a summer start) is drawn greyed, with the reason. Run 460: starting out of work and a saved
/// setup work. Run 461: a league abroad that sends no club to a cup can be left out (<see cref="GameWorld.CanLeaveOut"/>).
/// </summary>
public sealed partial class StartViewModel
{
    public const string UsaRow = "usa", CollegeRow = "college";
    private const string Later = "Comes later", NotYet = "Not in the game yet";

    /// <summary>The competitions the picked team starts in play in full. The detail is set when the world is built: a later club's league keeps what was chosen here.</summary>
    private HashSet<string> _mine = new();
    public bool PlaysIn(string key) => _mine.Contains(key);

    /// <summary>Run 461: the leagues abroad left out of the new world (<see cref="GameWorld.LeaveOut"/>).</summary>
    private readonly HashSet<string> _leftOut = new();
    public bool IsLeftOut(string key) => _leftOut.Contains(key);
    public void SetLeftOut(string key, bool on) { if (on) _leftOut.Add(key); else _leftOut.Remove(key); SizeDrawn(); }
    /// <summary>The competitions of the team picked, even for an out-of-work start (its league is where the world is built from).</summary>
    private HashSet<string> _anchor = new();
    public bool AnchorIn(string[] keys) => keys.Length > 0 && keys.Any(_anchor.Contains);
    /// <summary>Run 461 (review): the national teams that would have fewer than <see cref="Hardwood.Core.International.NationalTeams.MinPool"/>
    /// players (and so drop out of FIBA events) with these leagues left out, by name. Read from the preview world, the way a
    /// national team picks (<see cref="Hardwood.Core.International.NationalTeams.Build(IEnumerable{ValueTuple{Player, Team?, bool}}, DateOnly, IReadOnlyDictionary{string, IReadOnlyCollection{int}}?, IReadOnlyCollection{int}?, int)"/>).</summary>
    public IReadOnlyList<string> NationsLostWithout(IEnumerable<string> keys)
    {
        if (_preview == null || _previewWorld is not { } w) return Array.Empty<string>();
        var drop = keys.ToHashSet();
        if (drop.Count == 0) return Array.Empty<string>();
        if (!ReferenceEquals(_nationsFor, w)) { _nationsFor = w; _lostCache.Clear(); _nationsAll = null; }
        string cacheKey = string.Join("|", drop.OrderBy(k => k));
        if (_lostCache.TryGetValue(cacheKey, out var hit)) return hit;
        var day = GameSession.OpeningNightOf(_preview.Season);
        IEnumerable<(Player, Team?, bool)> Pool(Func<WorldCompetition, bool> keep) =>
            _preview.Teams.SelectMany(t => t.Roster.Select(p => (p, (Team?)t, false)))
                .Concat(w.Competitions.Where(keep).SelectMany(c => c.Clubs).SelectMany(t => t.Roster.Select(p => (p, (Team?)t, false))))
                .Concat((w.College?.Players ?? Enumerable.Empty<Player>()).Select(p => (p, (Team?)null, true)));
        _nationsAll ??= Hardwood.Core.International.NationalTeams.Build(Pool(_ => true), day).Select(t => t.Nation.Code).ToHashSet();
        var left = Hardwood.Core.International.NationalTeams.Build(Pool(c => !drop.Contains(c.Key)), day).Select(t => t.Nation.Code).ToHashSet();
        var lost = _nationsAll.Except(left).Select(c => Hardwood.Core.International.NationalTeams.ByCode(c)?.Name ?? c).OrderBy(n => n).ToList();
        return _lostCache[cacheKey] = lost;
    }
    private GameWorld? _nationsFor;
    private HashSet<string>? _nationsAll;
    private readonly Dictionary<string, IReadOnlyList<string>> _lostCache = new();

    /// <summary>The leagues a new career leaves out: never one the team picked plays in.</summary>
    public List<string> LeftOutKeys() => _leftOut.Except(CompetitionsOf(SelectedTeam?.Team)).ToList();
    public bool InFull(string key) => !IsLeftOut(key) && (PlaysIn(key) || Leagues.Any(l => l.Key == key && l.FullSim));
    public void SetDetail(string[] keys, bool full) { foreach (var l in Leagues.Where(l => keys.Contains(l.Key))) l.FullSim = full; SizeDrawn(); }

    /// <summary>The competitions a new career plays on the match engine.</summary>
    public List<string> FullDetail()
    {
        _mine = OutOfWork ? new() : CompetitionsOf(SelectedTeam?.Team);
        return Leagues.Select(l => l.Key).Where(InFull).ToList();
    }

    private static bool In(WorldCompetition c, int team) => c.Clubs.Any(t => t.Id == team) || c.Season.Fixtures.Any(f => f.HomeId == team || f.AwayId == team);
    private HashSet<string> CompetitionsOf(Team? t) => t == null || _previewWorld == null ? new()
        : _previewWorld.Competitions.Where(c => c.Profile.Kind != CompetitionKind.GuestPool && In(c, t.Id)).Select(c => c.Key).ToHashSet();

    [ObservableProperty] private IReadOnlyList<WorldRow> _nations = Array.Empty<WorldRow>();
    [ObservableProperty] private string _worldTeamTitle = "";
    [ObservableProperty] private string _worldTeamSub = "";
    [ObservableProperty] private string _startDay = "";
    public string HeadCoach => $"Head coach {CoachFullName}";

    private void WorldDrawn()
    {
        if (!Step4 || Screen != NewScreen || _preview == null || _previewWorld == null || SelectedTeam is not { } mine) return;
        _mine = OutOfWork ? new() : CompetitionsOf(mine.Team);
        _anchor = CompetitionsOf(mine.Team);
        _leftOut.ExceptWith(_anchor); // run 461: a team picked in a league left out brings it back
        WorldTeamTitle = OutOfWork ? "No team: you start out of work" : $"{mine.Name} · {PlayLeague}";
        WorldTeamSub = OutOfWork ? $"A few {(InCollege ? "programs" : "clubs")} have a job open on day one, the most from {(InCollege ? "college" : PlayLeague)}. Apply on the Board page."
            : string.Join(" · ", new[] { mine.Group, mine.Strength, $"{Boss(InCollege)} asks: {Lower(TeamGoal)}" }.Where(x => x.Length > 0));
        StartDay = GameSession.FirstDay(GameSession.OpeningNightOf(_preview.Season), _previewWorld.LeagueOf(mine.Team)).ToString("MMM d, yyyy")
            + (OutOfWork ? " · out of work, jobs open" : " · rosters set, straight into the season");
        foreach (var p in new[] { nameof(ChangeTeamLabel), nameof(StripBanner), nameof(StripEdge), nameof(ShowTeamLogo) }) OnPropertyChanged(p);
        Nations = BuildNations();
        SizeDrawn();
    }

    /// <summary>A name matches without its accents ("fenerbahce", "malaga").</summary>
    private static bool Matches(string name, string typed) => System.Globalization.CultureInfo.InvariantCulture.CompareInfo
        .IndexOf(name, typed, System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;
    private static string Boss(bool college) => college ? "the AD" : "the owner";
    private static string Lower(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];

    private List<WorldRow> BuildNations()
    {
        var w = _previewWorld!; var nba = _preview!;
        static int Count(IEnumerable<Team> clubs) => clubs.Sum(t => t.Roster.Count);
        static string N(int n) => $"{n:N0} players";
        string top = Hardwood.Core.Names.Brand.TopShort;
        var plays = w.Competitions.Where(c => c.Profile.Kind != CompetitionKind.GuestPool).ToList();
        var tiers = plays.Where(c => UsaPyramid.IsPyramid(c.Key)).OrderBy(c => UsaPyramid.Level(c.Key)).ToList();
        var cups = plays.Where(c => c.Profile.Kind == CompetitionKind.Continental).ToList();
        var rows = new List<WorldRow>();

        var depths = new List<WorldDepth> { new($"{top} only", Later, false) };
        depths.AddRange(tiers.Select((t, i) => new WorldDepth($"{t.Profile.Name} and above", i == tiers.Count - 1 ? N(Count(nba.Teams) + Count(tiers.SelectMany(x => x.Clubs))) : Later, i == tiers.Count - 1)));
        rows.Add(new WorldRow(this, UsaRow, tiers.Select(t => t.Key).ToArray())
        {
            Name = "USA · pro", Kicker = "MAJOR NATION", Nation = "USA", Depth = $"USA · all {tiers.Count + 1} tiers", Brand = CompetitionBrand.League(Hardwood.Core.Names.Brand.Top, top, true),
            Depths = depths, Leagues = tiers.Select(t => new WorldLeague(t.Profile.Name, N(Count(t.Clubs)))).Prepend(new WorldLeague(top, N(Count(nba.Teams)))).ToList(),
            PlayerCount = Count(nba.Teams) + Count(tiers.SelectMany(t => t.Clubs)), Mine = InUsa && !OutOfWork,
        });
        if (w.College is { } cw)
        {
            int programs = cw.Programs.Count, all = cw.Players.Count(), conferences = cw.ConferenceOf.Values.Distinct().Count();
            rows.Add(new WorldRow(this, CollegeRow)
            {
                Name = "USA · college", Kicker = "COLLEGE", Nation = null, Depth = $"College · all {conferences} conferences", Brand = CompetitionBrand.Ncaa(),
                Depths = new WorldDepth[] { new($"Division I · all {conferences} conferences", $"{programs} programs", true), new("Power conferences only", Later, false), new("Division II", NotYet, false) },
                Leagues = new WorldLeague[] { new($"Division I · {programs} programs", N(Count(cw.Programs))), new("High-school prospects", N(all - Count(cw.Programs))) },
                PlayerCount = all, Mine = InCollege && !OutOfWork,
            });
        }
        foreach (var c in plays.Where(c => c.Profile.Kind == CompetitionKind.Domestic && !UsaPyramid.IsPyramid(c.Key)))
        {
            var p = c.Profile; bool nation = p.Country.Length > 0;
            var feeds = cups.FirstOrDefault(x => c.Clubs.Any(t => In(x, t.Id)));
            var deeper = new List<WorldDepth> { new(p.Name, $"{c.Clubs.Count} clubs", true) };
            if (c.Key == Competitions.Spain) deeper.Add(new("Primera FEB and above", NotYet, false));
            if (c.Key == Competitions.Turkey) deeper.Add(new("TBL and above", NotYet, false));
            rows.Add(new WorldRow(this, c.Key, c.Key)
            {
                Name = nation ? p.Country : p.Name, Kicker = nation ? "NATION" : "REGION", Nation = nation ? p.Country : null, Depth = nation ? $"{p.Country} · {p.Name}" : p.Name,
                Brand = CompetitionBrand.League(p.Name, p.Short), Depths = deeper, Leagues = new[] { new WorldLeague(p.Name, N(Count(c.Clubs))) }, PlayerCount = Count(c.Clubs),
                Mine = PlaysIn(c.Key), Feeds = feeds != null ? $"Feeds the {CupName(feeds)}" : "",
                Removable = GameWorld.CanLeaveOut(p) && !_anchor.Contains(c.Key),
            });
        }
        foreach (var c in cups)
        {
            int from = plays.Count(d => d.Profile.Kind == CompetitionKind.Domestic && d.Clubs.Any(t => In(c, t.Id)));
            rows.Add(new WorldRow(this, c.Key, c.Key)
            {
                IsCup = true, Name = CupName(c), Kicker = "CONTINENTAL", Depth = CupName(c), Brand = CompetitionBrand.Continental(c.Profile.Name, c.Profile.Short),
                Depths = new[] { new WorldDepth(c.Profile.Name, "continental", true) }, Leagues = new[] { new WorldLeague(c.Profile.Name, "continental") },
                Mine = PlaysIn(c.Key), Feeds = from > 0 ? $"Clubs from {Drawn.Plural(from, "league")}" : "",
            });
        }
        // Your nation first, then the USA, then the leagues that send clubs to a cup; the cups last.
        return rows.OrderBy(r => r.Mine && !r.IsCup ? 0 : r.IsUsa ? 1 : r.IsCollege ? 2 : r.IsCup ? 6 : r.Feeds.Length == 0 ? 5 : r.Feeds.EndsWith(CupName(w[Competitions.Elite]), StringComparison.Ordinal) ? 3 : 4).ToList();
    }
    private static string CupName(WorldCompetition c) => c.Profile.Name == "Basketball Champions League Americas" ? "Champions League Americas" : c.Profile.Name;

    // ---- The game's size and speed -------------------------------------------------------------------
    /// <summary>Run 370, measured over a season to April: a day takes about 40 ms with no league in full, and each league game played in
    /// full adds about 2.2 ms (all 31 competitions: 176 ms a day, 10,714 games in 178 days).</summary>
    private const double QuickDayMs = 40, GameMs = 2.2, SeasonDays = 178;
    [ObservableProperty] private string _playerTotal = "";
    [ObservableProperty] private string _playerNote = "";
    [ObservableProperty] private double _speed;
    [ObservableProperty] private string _speedText = "";
    [ObservableProperty] private IReadOnlyList<DrawnFact> _sees = Array.Empty<DrawnFact>();

    private void SizeDrawn()
    {
        if (_previewWorld is not { } w || Nations.Count == 0) return;
        var full = w.Competitions.Where(c => InFull(c.Key)).ToList();
        var plays = w.Competitions.Where(c => c.Profile.Kind != CompetitionKind.GuestPool && !IsLeftOut(c.Key)).ToList();
        var gone = Nations.Where(n => n.IsOut).Select(n => n.Name).ToList();
        double slower = 1 + full.Sum(c => c.Season.Fixtures.Count) * GameMs / SeasonDays / QuickDayMs;
        PlayerTotal = Nations.Where(n => !n.IsOut).Sum(n => n.PlayerCount).ToString("N0");
        var lostNations = NationsLostWithout(Nations.Where(n => n.IsOut).Select(n => n.Id));
        PlayerNote = gone.Count == 0 ? "Every league in the game is loaded." : $"Left out: {string.Join(", ", gone)}."
            + (lostNations.Count > 0 ? $" National teams left with too few players for FIBA events: {string.Join(", ", lostNations)}." : "");
        Speed = Math.Clamp(5.6 - slower * 0.75, 0.5, 5);
        SpeedText = slower < 1.15 ? "Quick days: about as fast as the game gets."
            : $"{(Speed >= 4 ? "Quick" : Speed >= 3 ? "Average" : "Slower")} days: about {slower:0.0}× as long as with quick results everywhere.";
        int domestic = Nations.Count(n => !n.IsCup && !n.IsCollege && !n.IsOut);
        Sees = new DrawnFact[]
        {
            new("Nations and regions", domestic.ToString(), Drawn.Ink, "A region is a league shared by several countries, such as the ABA League"),
            new("Leagues and cups in full", $"{full.Count + 1} of {plays.Count + 1}", Drawn.Ink, "The NBA always plays in full. College isn't counted: your own games and March Madness play in full"),
            new("Clubs and programs", (_preview!.Teams.Count + w.Competitions.Where(c => !IsLeftOut(c.Key)).Sum(c => c.Clubs.Count) + (w.College?.Programs.Count ?? 0)).ToString("N0"), Drawn.Ink),
            new("Lower USA tiers", $"All {UsaPyramid.LowerTiers.Length}", Drawn.Ink),
        };
    }

    // ---- Drawn, and not in the game yet ---------------------------------------------------------------
    // ---- Run 460: a saved setup (one, kept beside the careers): which leagues play in full, and whether you start out of work ----
    /// <summary>What a saved setup keeps. The leagues your team plays in always play in full, whatever it says.</summary>
    public sealed record WorldSetupFile(List<string> Full, bool OutOfWork, DateTime Saved, List<string>? LeftOut = null);
    public static string SetupPath => Path.Combine(CareersFolder, "world-setup.json");
    [ObservableProperty] private string _setupNote = "";
    private WorldSetupFile? ReadSetup()
    {
        try { return File.Exists(SetupPath) ? System.Text.Json.JsonSerializer.Deserialize<WorldSetupFile>(File.ReadAllText(SetupPath)) : null; }
        catch (Exception) { return null; }
    }
    public bool HasSetup => ReadSetup() != null;
    public string LoadSetupWhy => HasSetup ? "" : File.Exists(SetupPath) ? "Greyed out: the saved setup can't be read. Save setup writes a new one" : "Greyed out: no setup saved yet. Save setup keeps these choices for your next career";
    public string LoadSetupTip => ReadSetup() is { } f ? $"Your setup of {f.Saved:MMM d, yyyy}: {SetupWords(f.Full.Count, f.OutOfWork, f.LeftOut?.Count ?? 0)}" : "";
    public string SaveSetupTip => "Keep which leagues play in full, which are left out, and whether you start out of work, for your next career";
    private static string SetupWords(int full, bool outOfWork, int leftOut) => $"{(full == 0 ? "no league" : Drawn.Plural(full, "league"))} abroad and below the NBA in full"
        + (leftOut > 0 ? $", {Drawn.Plural(leftOut, "league")} left out" : "") + (outOfWork ? ", starting out of work" : "");

    [RelayCommand]
    private void SaveSetup()
    {
        var full = Leagues.Where(l => l.FullSim && !IsLeftOut(l.Key)).Select(l => l.Key).ToList();
        var leftOut = _leftOut.ToList();
        try
        {
            Directory.CreateDirectory(CareersFolder);
            File.WriteAllText(SetupPath, System.Text.Json.JsonSerializer.Serialize(new WorldSetupFile(full, OutOfWork, DateTime.Now, leftOut.Count > 0 ? leftOut : null)));
            SetupNote = $"Setup saved: {SetupWords(full.Count, OutOfWork, leftOut.Count)}.";
        }
        catch (Exception ex) { SetupNote = $"The setup couldn't be saved: {ex.Message}"; }
        SetupChanged();
    }

    [RelayCommand(CanExecute = nameof(HasSetup))]
    private void LoadSetup()
    {
        if (ReadSetup() is not { } f) { SetupChanged(); return; }
        foreach (var l in Leagues) l.FullSim = f.Full.Contains(l.Key);
        _leftOut.Clear();
        foreach (var k in f.LeftOut ?? new()) if (Hardwood.Core.World.Competitions.All.FirstOrDefault(p => p.Key == k) is { } p && GameWorld.CanLeaveOut(p)) _leftOut.Add(k);
        OutOfWork = f.OutOfWork;
        WorldDrawn();
        // Review: count what this world will do (the team's leagues stay in and play in full whatever the file says).
        int kept = _leftOut.Count, full = Leagues.Count(l => l.FullSim && !IsLeftOut(l.Key));
        SetupNote = $"Setup of {f.Saved:MMM d, yyyy} loaded: {SetupWords(full, f.OutOfWork, kept)}"
            + (kept < (f.LeftOut?.Count ?? 0) ? ". The team you picked keeps its league in." : !f.OutOfWork && _mine.Count > 0 ? ". Your team's leagues play in full as always." : ".");
    }

    private void SetupChanged()
    {
        foreach (var p in new[] { nameof(HasSetup), nameof(LoadSetupWhy), nameof(LoadSetupTip) }) OnPropertyChanged(p);
        LoadSetupCommand.NotifyCanExecuteChanged();
    }
    public string SummerWhy => "Greyed out: a summer start comes later. Careers start before the season for now";
    public IReadOnlyList<WorldOption> Advanced { get; } = new WorldOption[]
    {
        new("Quiet first window", "Computer clubs don't buy or sell until the first January window.", "Greyed out: careers start in October, after the summer window, so January is already the first window. It comes with the summer start"),
    };

    // ---- Run 460: starting out of work -----------------------------------------------------------------
    /// <summary>Start without a team: the world is built around the team picked (its league is the one you looked at), and you
    /// apply for jobs from day one (<see cref="GameSession.NewGame"/>'s <c>outOfWork</c>).</summary>
    [ObservableProperty] private bool _outOfWork;
    partial void OnOutOfWorkChanged(bool value) { SuggestName(); WorldDrawn(); PickerDrawn(); }
    [RelayCommand] private void StartWithoutTeam() { OutOfWork = true; CloseDialogs(); }
    public string ChangeTeamLabel => OutOfWork ? "Pick a team" : "Change team";
    public IBrush StripBanner => OutOfWork ? Drawn.Card : TeamBanner;
    public IBrush StripEdge => OutOfWork ? Drawn.Line : TeamEdge;
    public bool ShowTeamLogo => !OutOfWork;
    /// <summary>The mock-up's nations that have no league in the game.</summary>
    public IReadOnlyList<WorldDepth> Addable => new[] { "France", "Italy", "Greece", "Germany", "Lithuania", "Serbia", "Israel", "Argentina", "Japan", "Philippines", "Canada" }
        .Where(n => !Domestic.Any(c => c.Country == n || c.LocalNationalities.Contains(n))).Select(n => new WorldDepth(n, NotYet, false)).ToList();

    // ---- The two dialogs ------------------------------------------------------------------------------
    [ObservableProperty, NotifyPropertyChangedFor(nameof(NoDialog))] private bool _leaguesOpen;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(NoDialog))] private bool _pickerOpen;
    public bool NoDialog => !LeaguesOpen && !PickerOpen;
    [RelayCommand] private void OpenLeagues() => LeaguesOpen = true;
    [RelayCommand] public void CloseDialogs() { LeaguesOpen = false; PickerOpen = false; }

    private readonly Dictionary<string, List<TeamChoice>> _choices = new();
    private List<TeamChoice> Cached(string league) => _choices.TryGetValue(league, out var l) ? l : _choices[league] = ChoicesOf(league);

    private string _pickLeague = "", _pickGroup = "";
    private bool _pickMore;
    [ObservableProperty] private string _pickQuery = "";
    partial void OnPickQueryChanged(string value) => PickerDrawn();
    [ObservableProperty] private IReadOnlyList<DrawnPill> _pickLeagues = Array.Empty<DrawnPill>();
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasPickGroups))] private IReadOnlyList<DrawnPill> _pickGroups = Array.Empty<DrawnPill>();
    public bool HasPickGroups => PickGroups.Count > 0;
    [ObservableProperty] private IReadOnlyList<PickCard> _pickCards = Array.Empty<PickCard>();
    [ObservableProperty] private string _pickNote = "";
    /// <summary>The most teams a search shows.</summary>
    public const int PickMost = 30;

    [RelayCommand]
    private void OpenPicker()
    {
        CommitSeed();
        if (!EnsurePreview()) return;
        _pickLeague = PlayLeague; _pickGroup = SelectedTeam?.Group ?? ""; _pickMore = false;
        PickQuery = "";
        PickerOpen = true; PickerDrawn();
    }

    private void PickerDrawn()
    {
        if (!PickerOpen || _preview == null || _previewWorld == null) return;
        string top = Hardwood.Core.Names.Brand.Top, q = PickQuery.Trim();
        DrawnPill League(string label, string league) => new(label, q.Length == 0 && _pickLeague == league, new RelayCommand(() => { _pickLeague = league; _pickGroup = ""; _pickMore = false; Browse(); }));
        var leagues = Domestic.OrderBy(c => UsaPyramid.IsPyramid(c.Key) ? UsaPyramid.Level(c.Key) : 99).ToList();
        PickLeagues = leagues.Select(c => League(UsaPyramid.IsPyramid(c.Key) || c.Country.Length == 0 ? c.Name : c.Country, c.Name)).Prepend(League(Hardwood.Core.Names.Brand.TopShort, top)).Prepend(League("College", CollegeChoice)).ToList();

        IEnumerable<(string League, TeamChoice Team)> found;
        if (q.Length > 0)
        {
            PickGroups = Array.Empty<DrawnPill>();
            found = leagues.Select(c => c.Name).Prepend(top).Prepend(CollegeChoice).SelectMany(l => Cached(l).Select(t => (l, t)))
                .Where(x => Matches(x.t.Name, q) || x.t.Team.Abbreviation.Equals(q, StringComparison.OrdinalIgnoreCase));
        }
        else
        {
            var teams = Cached(_pickLeague);
            var power = Hardwood.Core.College.CollegeWorld.Conferences.Where(c => c.Power).Select(c => c.Short).ToHashSet();
            bool college = _pickLeague == CollegeChoice;
            var groups = teams.Select(t => t.Group).Where(g => g.Length > 0).Distinct().OrderBy(g => college && !power.Contains(g) ? 1 : 0).ThenBy(g => g).ToList();
            if (!groups.Contains(_pickGroup)) _pickGroup = groups.FirstOrDefault() ?? "";
            var pills = groups.Where(g => !college || _pickMore || power.Contains(g) || g == _pickGroup).Select(g => new DrawnPill(g, g == _pickGroup, new RelayCommand(() => { _pickGroup = g; PickerDrawn(); }))).ToList();
            if (college) pills.Add(new DrawnPill(_pickMore ? "Fewer conferences" : "More conferences…", false, new RelayCommand(() => { _pickMore = !_pickMore; PickerDrawn(); })));
            PickGroups = pills;
            found = teams.Where(t => t.Group == _pickGroup).Select(t => (_pickLeague, t));
        }
        var list = found.ToList();
        PickCards = list.Take(q.Length > 0 ? PickMost : int.MaxValue).Select(x => new PickCard(x.Team,
            $"{(q.Length > 0 ? x.League + " · " : "")}{x.Team.Strength} · {Boss(x.League == CollegeChoice)} asks: {GameSession.FirstGoal(_preview, _previewWorld, x.Team.Team).Text}",
            !OutOfWork && x.Team.Team.Id == SelectedTeam?.Team.Id, new RelayCommand(() => PickFrom(x.League, x.Team.Team.Id)))).ToList();
        PickNote = list.Count == 0 ? "No team matches." : list.Count > PickCards.Count ? $"The first {PickCards.Count} of {list.Count}: type more of the name." : "";
    }

    /// <summary>A league pill leaves the search.</summary>
    private void Browse() { if (PickQuery.Length > 0) PickQuery = ""; else PickerDrawn(); }

    private void PickFrom(string league, int id)
    {
        OutOfWork = false;
        if (PlayLeague != league) PlayLeague = league;
        if (_teams.FirstOrDefault(t => t.Team.Id == id) is { } t) PickTeam(t);
        CloseDialogs();
    }
}
