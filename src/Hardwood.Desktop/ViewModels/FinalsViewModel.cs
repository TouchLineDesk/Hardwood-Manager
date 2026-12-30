using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 525: one half of the Finals intro (a conference champion on its colour).</summary>
public sealed record FinalsHalf(string Kicker, string City, string Name, string Line, IBrush Back, string Tag)
{
    /// <summary>Never null, so the board's bindings always have a source.</summary>
    public static readonly FinalsHalf Empty = new("", "", "", "", Brushes.Transparent, "");
    public bool HasTag => Tag.Length > 0;
}

/// <summary>Run 525: one game of the series tracker. A played one opens its box score.</summary>
public sealed record FinalsTile(string Head, string Where, string When, string East, string West, IBrush EastInk, IBrush WestInk, IBrush Bg, IBrush Ring,
                                double Fade, string Note, IRelayCommand Open, bool Played, string Tip);

/// <summary>
/// Run 525 (broadcast package item 6, `danny-broadcast-graphics-dec22`; Danny's canvas board "The Finals",
/// https://claude.ai/artifact/EzNwPrfUmBRxh6VdBcueZv): the NBA Finals as an HSN board with three stages: Intro (the two
/// conference champions), Series (the seven games as they come in) and Champions (the trophy, the series, the Finals MVP and
/// the title count). A Standings tab from the day the Finals are set until the next season; it lands on the latest stage.
/// Read from <see cref="FinalsShow"/>.
/// </summary>
public sealed partial class FinalsViewModel : PageViewModel
{
    public FinalsViewModel(MainViewModel shell) : base(shell) { }
    public override string Title => MainViewModel.FinalsPage;
    public static readonly string[] StageNames = { "Intro", "Series", "Champions" };

    [ObservableProperty] private IReadOnlyList<ViewTab> _tabs = Array.Empty<ViewTab>();
    [ObservableProperty] private IReadOnlyList<StageTab> _stages = Array.Empty<StageTab>();
    [ObservableProperty] private bool _hasBoard;
    [ObservableProperty] private int _stage;
    [ObservableProperty] private FinalsHalf _east = FinalsHalf.Empty;
    [ObservableProperty] private FinalsHalf _west = FinalsHalf.Empty;
    [ObservableProperty] private string _cardLine = "";
    [ObservableProperty] private string _lead = "";
    [ObservableProperty] private string _seriesKicker = "";
    [ObservableProperty] private IReadOnlyList<FinalsTile> _games = Array.Empty<FinalsTile>();
    [ObservableProperty] private Color _champGlow = Color.Parse("#13294B");
    [ObservableProperty] private string _champKicker = "";
    [ObservableProperty] private string _champName = "";
    [ObservableProperty] private string _champLine = "";
    [ObservableProperty] private string _champTitles = "";
    [ObservableProperty] private IReadOnlyList<ConfettiBit> _confetti = Array.Empty<ConfettiBit>();
    /// <summary>Bumped when a stage is new to the viewer, so the view plays its entrance.</summary>
    [ObservableProperty] private int _stamp;

    /// <summary>Review: an entrance the viewer hasn't seen yet. The page is filled before its view exists (and refreshed while
    /// hidden), so the view plays what is due when it is shown, not only when the stamp moves under its eyes.</summary>
    public bool EntranceDue { get; set; }

    public bool NoBoard => !HasBoard;
    public bool ShowIntro => HasBoard && Stage == 0;
    public bool ShowSeries => HasBoard && Stage == 1;
    public bool ShowChamp => HasBoard && Stage == 2;
    partial void OnStageChanged(int value) => Notify();
    partial void OnHasBoardChanged(bool value) => Notify();
    private void Notify() { foreach (var n in new[] { nameof(NoBoard), nameof(ShowIntro), nameof(ShowSeries), nameof(ShowChamp) }) OnPropertyChanged(n); }

    private FinalsShow? _show;
    private int _latest = -1, _year, _played = -1;
    private GameSession? _of;

    /// <summary>Fills the board. A newly reached stage (or another season or career) moves it there; else the picked stage stays.</summary>
    public override void Refresh()
    {
        Tabs = LeagueTabs.For(Shell, LeagueTabs.Finals);
        var show = FinalsShow.Build(Session);
        _show = show;
        if (show == null) { HasBoard = false; _latest = -1; return; }
        bool moved = !HasBoard || _of != Session || _year != show.Year || _latest != show.Latest;
        bool fresh = moved || Stage == 1 && _played != show.Played;
        (_of, _year, _latest, _played) = (Session, show.Year, show.Latest, show.Played);
        if (moved) Stage = show.Latest;
        HasBoard = true;
        Draw(show, fresh);
    }

    private void Go(int stage)
    {
        if (_show is not { } show || stage == Stage || stage == 2 && show.Champion == null) return;
        Stage = stage;
        Draw(show, true);
    }

    private static readonly IBrush Gold = Drawn.B("#F2B632"), GoldInk = Drawn.B("#141007"), Off = Drawn.B("#1A2030"), Muted = Drawn.B("#5E6878"),
        Won = Drawn.B("#F2C94C"), Tile = Drawn.B("#1A2030"), Ahead = Drawn.B("#121722");

    /// <summary>The city, or the nickname when both clubs (or two in the league) share the city: "Boston lead", "Lakers lead".</summary>
    private string Short(Team t) => Session.League.Teams.Count(x => x.City == t.City) > 1 ? t.Name : t.City;

    private static string Day(DateOnly d, string format) => d.ToString(format, CultureInfo.InvariantCulture);

    private void Draw(FinalsShow show, bool fresh)
    {
        string league = Hardwood.Core.Names.Brand.TopShort;
        Stages = StageNames.Select((label, i) =>
        {
            bool open = i < 2 || show.Champion != null;
            return new StageTab(label, i == Stage ? Gold : Off, i == Stage ? GoldInk : open ? Brushes.White : Muted, new RelayCommand(() => Go(i)), open,
                i == 0 ? "The two conference champions." : i == 1 ? "The series game by game." : open ? "The champions." : "Opens once the Finals are won.");
        }).ToList();

        FinalsHalf Half(FinalsShow.Side x, string conf) => new($"{conf} CHAMPIONS · {x.Wins}-{x.Losses}", x.Team.City.ToUpperInvariant(), x.Team.Name.ToUpperInvariant(),
            $"{x.PlayoffWins}-{x.PlayoffLosses} in the playoffs", Drawn.B(x.Back), x.Mine ? "YOU" : "");
        East = Half(show.East, "EAST");
        West = Half(show.West, "WEST");
        CardLine = show.Played > 0 ? show.Lead(Short)
            : show.Next is { On: { } first } ? $"Game 1 · {Day(first, "dddd, MMMM d")}" : "Game 1 next";

        SeriesKicker = $"THE FINALS {show.Year} · SERIES";
        Lead = show.Lead(Short).ToUpperInvariant();
        string ea = show.East.Team.Abbreviation, wa = show.West.Team.Abbreviation;
        Games = show.Games.Select(g =>
        {
            string score = g.Result != null ? $"{ea} {g.EastPts}, {wa} {g.WestPts}" + (g.Result.Overtimes == 1 ? " (OT)" : g.Result.Overtimes > 1 ? $" ({g.Result.Overtimes}OT)" : "") : "";
            string note = g.Clinched ? "CHAMPIONS" : g.Latest ? "LATEST" : g.NotNeeded ? "NOT NEEDED" : g.IfNeeded ? "IF NEEDED" : g == show.Next ? "NEXT" : "";
            if (g.Result is { Overtimes: > 0 }) note = note.Length > 0 ? $"{note} · OT" : "OT";
            // Without box scores (an older save) there is nothing to open.
            bool box = g.Result is { } r && r.Home.Lines.Count > 0;
            // W1 (run 583): tonight's game, when it isn't yours, opens to watch.
            var tonight = g == show.Next && g.On == Session.Today ? Session.GamesToWatch.FirstOrDefault(x => x.Home == g.Host && (x.Away == show.East.Team || x.Away == show.West.Team)) : null;
            if (tonight != null) note = Session.WatchAsked is { } w && w.Home == tonight.Home && w.Away == tonight.Away ? "PICKED" : "WATCH";
            return new FinalsTile($"GAME {g.Number}", $"at {g.Host.Abbreviation}", g.On is { } d ? Day(d, "ddd, MMM d") : "",
                $"{ea} {(g.Result != null ? g.EastPts : "–")}", $"{wa} {(g.Result != null ? g.WestPts : "–")}",
                g.EastWon ? Won : Brushes.White, g.Result != null && !g.EastWon ? Won : Brushes.White, g.Played ? Tile : Ahead,
                g.Clinched ? Gold : Brushes.Transparent, g.NotNeeded ? 0.45 : 1, note,
                new RelayCommand(() => { if (box) Shell.ShowBoxScore(g.Result!); else if (tonight != null) _ = Shell.WatchTonight(tonight); }), box || tonight != null,
                tonight != null ? $"Watch Game {g.Number} at {g.Host.FullName}, tonight." + (Session.HumanPlaysToday ? " It comes after your game; press again to leave it." : "")
                : g.NoRecord ? $"Game {g.Number} was played before this save kept playoff scores."
                : g.Played ? $"Game {g.Number} at {g.Host.FullName}: {score}." + (box ? " Open the box score." : "")
                : g.NotNeeded ? $"The series ended before Game {g.Number}."
                : $"Game {g.Number} at {g.Host.FullName}" + (g.IfNeeded ? ", if the series gets that far." : "."));
        }).ToList();

        if (show.Champion is { } k)
        {
            ChampGlow = Color.Parse(FinalsGlow(k.Team));
            ChampKicker = $"{show.Year} {league} CHAMPIONS";
            ChampName = k.Team.FullName.ToUpperInvariant();
            ChampLine = $"Beat {k.RunnerUp.TheFullName} {k.Wins}–{k.Losses}" + (k.Mvp.Length > 0 ? $" · Finals MVP: {k.Mvp}" : "")
                + (k.Mvp.Length > 0 && k.MvpPpg is { } p ? $", {p.ToString("0.0", CultureInfo.InvariantCulture)} pts" : "");
            ChampTitles = k.TitleLine(league);
            var colours = k.Confetti.Select(Drawn.B).ToList();
            Confetti = Enumerable.Range(0, 40).Select(i => new ConfettiBit(10 + (i * 331) % 1260, 6 + (i % 3) * 4, colours[i % colours.Count], (i % 9) * 0.35)).ToList();
        }
        if (fresh) { EntranceDue = true; Stamp++; }
    }

    private static string FinalsGlow(Team t) => Hardwood.Core.College.FinalFourShow.Colours(t).Back;
}
