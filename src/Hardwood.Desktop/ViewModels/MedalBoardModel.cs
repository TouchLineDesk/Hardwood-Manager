using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.International;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>One nation's row of a group table. <paramref name="Under"/>: the gold line goes under it.</summary>
public sealed record MedalRow(string Place, string Code, string Name, string Won, string Lost, string Diff, IBrush DiffInk, string Points,
                              IBrush Zone, string Tag, IBrush TagBg, IBrush TagFg, bool Mine, bool Under);

/// <summary>One game of the group: the winner in white.</summary>
public sealed record MedalGame(string Day, string Home, string HomePts, IBrush HomeInk, string Away, string AwayPts, IBrush AwayInk, string Tip);

/// <summary>One step of the podium (silver, gold, bronze, left to right).</summary>
public sealed record MedalStep(string Code, string Name, string Place, string Medal, IBrush Disc, IBrush Block, double Height, double Delay, bool Mine);

/// <summary>
/// Run 538 (broadcast package item 6; Danny's canvas board "Olympic groups and medal podium",
/// https://claude.ai/artifact/EzNwPrfUmBRxh6VdBcueZv): a tab for each group's final table and one for the medals, on the
/// International page's ceremony view. Read from <see cref="MedalShow"/>.
/// </summary>
public sealed partial class MedalBoardModel : ObservableObject
{
    [ObservableProperty] private string _kicker = "";
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private IReadOnlyList<StageTab> _tabs = Array.Empty<StageTab>();
    [ObservableProperty] private bool _isTable;
    [ObservableProperty] private bool _isPodium;
    [ObservableProperty] private IReadOnlyList<MedalRow> _rows = Array.Empty<MedalRow>();
    [ObservableProperty] private string _note = "";
    [ObservableProperty] private IReadOnlyList<MedalGame> _games = Array.Empty<MedalGame>();
    [ObservableProperty] private IReadOnlyList<MedalStep> _podium = Array.Empty<MedalStep>();
    [ObservableProperty] private string _finalLine = "";
    /// <summary>Bumped when a tab is new to the viewer, so the view plays its entrance.</summary>
    [ObservableProperty] private int _stamp;
    /// <summary>An entrance the viewer hasn't seen yet (the page is filled before its view exists).</summary>
    public bool EntranceDue { get; set; }

    private MedalShow? _show;
    private int _stage;

    private static readonly IBrush Gold = Drawn.B("#F2B632"), GoldInk = Drawn.B("#141007"), Tile = Drawn.B("#14203A"), In = Drawn.B("#34D399"), InBg = Drawn.B("#13392A"),
        Out = Drawn.B("#5E6B85"), OutBg = Drawn.B("#2A2A2A"), OutFg = Drawn.B("#A3A3A3"), Minus = Drawn.B("#FF7B72"), Even = Drawn.B("#AEB7C6");

    /// <summary>Puts a tournament on the board. A new one opens on the medals, or on a group table when <paramref name="groups"/> is
    /// asked for (your nation's, else the first); the one already shown keeps its tab.</summary>
    public void Show(GameSession s, WorldCupRecord rec, bool? groups = null)
    {
        bool same = _show?.Rec == rec && groups == null;
        _show = MedalShow.Build(s, rec);
        int medals = _show.Tables.Count;
        if (!same)
            _stage = groups == true && medals > 0 ? Math.Max(0, _show.Tables.ToList().FindIndex(t => t.Rows.Any(r => r.Code == _show.Mine))) : medals;
        Draw(!same);
    }

    private void Go(int stage)
    {
        if (_show == null || stage == _stage) return;
        _stage = stage;
        Draw(true);
    }

    private void Draw(bool fresh)
    {
        var show = _show!;
        var rec = show.Rec;
        int medals = show.Tables.Count;
        _stage = Math.Clamp(_stage, 0, medals);
        Kicker = $"HSN · {rec.Short}{FibaCalendar.HostText(rec.Host, " · ")}".ToUpperInvariant();
        // Eight groups and a second round leave no room for the word on every tab.
        bool brief = medals > 4;
        StageTab Tab(int i, string label, string tip) => new(label, i == _stage ? Gold : Tile, i == _stage ? GoldInk : Brushes.White, new RelayCommand(() => Go(i)), true, tip);
        Tabs = show.Tables.Select((t, i) => Tab(i, brief ? t.Tab : $"GROUP {t.Tab}", $"{t.Title}: the final table")).Append(Tab(medals, "MEDALS", "The podium")).ToList();

        IsPodium = _stage == medals;
        IsTable = !IsPodium;
        if (IsPodium)
        {
            Title = "THE PODIUM";
            MedalStep Step(string code, string place, string medal, string disc, string block, double h, double d) =>
                new(code, rec.NameOf(code).ToUpperInvariant(), place, medal, Drawn.B(disc), Drawn.B(block), h, d, code == show.Mine);
            var steps = new List<MedalStep> { Step(rec.Silver, "2", "SILVER", "#C0C7D1", "#4A5568", 170, 300), Step(rec.Gold, "1", "GOLD", "#F2C94C", "#8A6A1A", 240, 600) };
            if (rec.Bronze != "") steps.Add(Step(rec.Bronze, "3", "BRONZE", "#D08850", "#6B4426", 120, 0));
            Podium = steps;
            string Score(CupGame g) => $"{rec.NameOf(g.Winner)} {Math.Max(g.HomePts, g.AwayPts)}, {rec.NameOf(g.Loser)} {Math.Min(g.HomePts, g.AwayPts)}";
            FinalLine = (rec.Final is { } f ? $"Gold-medal game: {Score(f)}" : "")
                + (rec.Games.LastOrDefault(g => g.Round == WorldCup.BronzeRound) is { } b ? $" · Bronze: {Score(b)}" : "");
        }
        else
        {
            var t = show.Tables[_stage];
            Title = $"{t.Title} · final table".ToUpperInvariant();
            Note = t.Note;
            Rows = t.Rows.Select(r => new MedalRow(r.Place.ToString(CultureInfo.InvariantCulture), r.Code, r.Name.ToUpperInvariant(), $"{r.Won}", $"{r.Lost}",
                r.Diff > 0 ? $"+{r.Diff}" : r.Diff < 0 ? $"−{-r.Diff}" : "0", r.Diff > 0 ? In : r.Diff < 0 ? Minus : Even, $"{r.Points}",
                r.Through ? In : Out, r.Tag, r.Through ? InBg : OutBg, r.Through ? In : OutFg, r.Code == show.Mine, r.Place == t.Line)).ToList();
            Games = t.Games.Select(g => new MedalGame(g.Day, g.Home, $"{g.HomePts}", g.Winner == g.Home ? Brushes.White : Even, g.Away, $"{g.AwayPts}", g.Winner == g.Away ? Brushes.White : Even,
                $"{g.Day}: {rec.NameOf(g.Home)} {g.HomePts}, {rec.NameOf(g.Away)} {g.AwayPts}")).ToList();
        }
        if (fresh) { EntranceDue = true; Stamp++; }
    }
}
