using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

public sealed record StudioVoice(string Name, string Role, string Initials, IBrush Colour, string Bio);
public sealed record StudioSay(string Speaker, IBrush Colour, string Text);
public sealed record StudioCard(string Kicker, string Title, IReadOnlyList<StudioSay> Lines);
public sealed record StudioTape(string Label, string Away, string Home, FontWeight AwayWeight, FontWeight HomeWeight, IBrush AwayBrush, IBrush HomeBrush);
public sealed record StudioImpactRow(string Place, Team Team, string Name, string Record, string Back, string Zone, IBrush ZoneBrush, IBrush Row);
public sealed record StudioImpactTable(string Title, IReadOnlyList<StudioImpactRow> Rows);
public sealed record StudioRace(string Rank, string Name, string Team, string Line, IBrush Row);
/// <summary>Run 235: one side of the versus card.</summary>
public sealed record StudioDebateSide(string Name, string Initials, IBrush Colour, string Says, string Take, string Record);
public sealed record StudioPickRow(string Name, string Initials, IBrush Colour, Team Pick, string PickText, string Why, string Record);

/// <summary>
/// The pre-game studio show (Danny's design, #446, D53 B; part 1): opens before a game you watch, with the HSN desk,
/// then tips off into the live game. "Skip the show" (remembered in the settings) goes straight to the game.
/// </summary>
public sealed partial class StudioShowViewModel : PageViewModel
{
    private readonly GameSimulator.LiveGame? _live;
    private readonly List<GameResult> _played;
    public StudioShow Show { get; }
    public override string Title => "Pre-game show";

    public StudioShowViewModel(MainViewModel shell, GameSimulator.LiveGame? live, List<GameResult> played, StudioShow? show = null) : base(shell)
    {
        _live = live; _played = played;
        Show = show ?? Session.BuildStudioShow(live!.Result.Home.Team, live.Result.Away.Team);
        // The picks are on the record once the show airs before the game itself.
        if (live != null) Session.LockStudioPicks(Show);
        Build();
        Reel = new DeskReelViewModel(DeskReel.Pregame(Show), Show.Away, Show.Home, "Pregame", Show.Accent, Hardwood.Desktop.Audio.StudioSpeech.ForShows());
    }

    /// <summary>B4a (run 143): the show on the studio set, one beat at a time.</summary>
    public DeskReelViewModel Reel { get; }

    private static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));
    private static readonly IBrush Dim = B("#8B96A5"), Plain = B("#E6EDF3"), Good = B("#3FB950"), Row = B("#00000000"), Tonight = B("#2A58A6FF");

    public IBrush AccentBrush => B(Show.Accent);
    public IBrush SecondBrush => B(Show.Second);
    public Color Glow => Color.Parse(Show.Accent);
    public string Network => StudioShow.Network;
    public string ShowName => Show.ShowName;
    public string SetLine => Show.SetLine;
    public string Where => string.Join(" · ", new[] { Show.Date.ToString("dddd, MMMM d"), Show.TipTime, Show.Venue }.Where(s => s != ""));
    public Team AwayTeam => Show.Away;
    public Team HomeTeam => Show.Home;
    public string AwayName => Show.Away.FullName;
    public string HomeName => Show.Home.FullName;
    public string AwayRecord => Show.AwayRecord;
    public string HomeRecord => Show.HomeRecord;
    public string Stakes => Show.Stakes;
    public string Versus => Show.Versus;
    public bool HasStakes => Show.Stakes != "";
    public string Chance => $"{Show.Away.Abbreviation} {(1 - Show.HomeChance) * 100:0}% · {Show.Home.Abbreviation} {Show.HomeChance * 100:0}%";
    public bool CanTipOff => _live != null;

    public List<StudioVoice> Desk { get; private set; } = new();
    public List<StudioCard> Cards { get; private set; } = new();
    public List<StudioTape> Tape { get; private set; } = new();
    public List<StudioImpactTable> Impact { get; private set; } = new();
    public List<StudioSay> ImpactLines { get; private set; } = new();
    public bool HasImpact => Impact.Count > 0 || ImpactLines.Count > 0;
    public bool HasTables => Impact.Count > 0;
    /// <summary>K48 (run 250): the colours' key; a cup night's group table adds its own.</summary>
    public string Legend => (Show.Impact.Any(t => t.Title.StartsWith(Hardwood.Core.Season.NbaCup.Name, StringComparison.Ordinal)) ? $"{Hardwood.Core.Season.NbaCup.Name}: green through to the quarter-finals, red out · " : "") +
        "Green: playoffs · gold: third-place tournament · red: relegation (the top league: promotion playoff) · blue: promotion";
    /// <summary>A college night is set on the home program's own court from Danny's pack (run 45).</summary>
    public IBrush? CourtBrush => Graphics.GraphicsPackService.CourtFor(Show.Home) is { } b ? new ImageBrush(b) { Stretch = Stretch.UniformToFill, Opacity = 0.55 } : null;
    public bool HasCourt => CourtBrush != null;
    public string RaceTitle => Show.RaceTitle;
    public List<StudioRace> Race { get; private set; } = new();
    public List<StudioSay> RaceLines { get; private set; } = new();
    public bool HasRace => Race.Count > 0;
    public List<StudioPickRow> Picks { get; private set; } = new();

    // Run 235 (b): the debate ("versus") card and the hot take.
    public bool HasDebate => Show.Debate != null;
    public string DebateQuestion => Show.Debate?.Question ?? "";
    public StudioDebateSide? DebateYes { get; private set; }
    public StudioDebateSide? DebateNo { get; private set; }
    public bool HasHotTake => Show.HotTake != null;
    public string HotTakeName => Show.HotTake?.Analyst.Name ?? "";
    public string HotTakeInitials => Show.HotTake?.Analyst.Initials ?? "";
    public IBrush HotTakeColour => B(Show.HotTake?.Analyst.Colour ?? "#E6EDF3");
    public string HotTakeText => Show.HotTake?.Take ?? "";
    public string HotTakeTracker => Show.HotTake?.Tracker ?? "";

    public bool SkipShow
    {
        get => !AppSettings.Current.StudioShow;
        set { AppSettings.Current.StudioShow = !value; AppSettings.Current.Save(); OnPropertyChanged(); }
    }

    private void Build()
    {
        var voices = new[] { Show.Host }.Concat(Show.Panel).ToList();
        Desk = voices.Select(a => new StudioVoice(a.Name, a.Role, a.Initials, B(a.Colour), a.Bio)).ToList();
        StudioSay Say(StudioLine l) => new(l.Speaker.Name, B(l.Speaker.Colour), l.Text);
        Cards = Show.Segments.Select(s => new StudioCard(s.Kicker, s.Title, s.Lines.Select(Say).ToList())).ToList();
        Tape = Show.Tape.Select(t => new StudioTape(t.Label, t.Away, t.Home,
            t.Edge < 0 ? FontWeight.Bold : FontWeight.Normal, t.Edge > 0 ? FontWeight.Bold : FontWeight.Normal,
            t.Edge < 0 ? Good : Plain, t.Edge > 0 ? Good : Plain)).ToList();
        Impact = Show.Impact.Select(t => new StudioImpactTable(t.Title, t.Rows.Select(r => new StudioImpactRow(r.Place.ToString(), r.Team, r.Team.FullName, r.Record, r.Back, r.Zone,
            r.Zone switch { "Playoffs" or "Cup through" => B("#3FB950"), "Promotion" => B("#58A6FF"), "Third place" => B("#E3B341"), "Relegation" or "Cup out" => B("#F85149"), _ => Dim },
            r.Tonight ? Tonight : Row)).ToList())).ToList();
        ImpactLines = Show.ImpactLines.Select(Say).ToList();
        Race = Show.Race.Select(r => new StudioRace(r.Rank.ToString(), r.Name, r.Team, r.Line, r.Tonight ? Tonight : Row)).ToList();
        RaceLines = Show.RaceLines.Select(Say).ToList();
        Picks = Show.Picks.Select(p => new StudioPickRow(p.Analyst.Name, p.Analyst.Initials, B(p.Analyst.Colour), p.Pick, $"{p.Pick.Abbreviation} by {p.Margin}", p.Why,
            p.Wins + p.Losses == 0 ? "First pick of the season" : $"Season record on your games: {p.Record}")).ToList();
        if (Show.Debate is { } d)
        {
            StudioDebateSide Side(DebateSide x)
            {
                var (r, w) = Session.Media.Studio.DebateRecord(x.Analyst.Key, Session.League.Season);
                return new(x.Analyst.Name, x.Analyst.Initials, B(x.Analyst.Colour), x.Yes ? "YES" : "NO", x.Take,
                    r + w == 0 ? "First debate of the season" : $"Debates this season: {r}-{w}");
            }
            DebateYes = Side(d.Yes); DebateNo = Side(d.No);
        }
    }

    public override void Refresh() { }

    [RelayCommand]
    public void TipOff()
    {
        Reel.StopAutorun(); Reel.Silence();
        if (_live == null) { Shell.GoBack(); return; }
        Shell.CurrentPage = new LiveGameViewModel(Shell, _live, _played);
    }

    /// <summary>Play the game without watching it and go to the box score.</summary>
    [RelayCommand]
    public void SimGame()
    {
        Reel.StopAutorun(); Reel.Silence();
        if (_live == null) { Shell.GoBack(); return; }
        _live.Finish();
        Session.FinishLiveDay(_live, _played);
        Shell.AfterTick();
        Shell.ShowBoxScore(_live.Result);
    }
}
