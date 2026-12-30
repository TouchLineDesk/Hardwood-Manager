using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>W1 (run 583): one World Cup or Olympic game on the day shown.</summary>
public sealed record SummerWatchRow(string Round, string Home, string HomeName, string Away, string AwayName, string Score, string Button, bool CanWatch, string Tip, IRelayCommand Go);

/// <summary>W1 (run 583, `claude/danny-watch-mode-dec29.md`): the summer's World Cup or Olympics, a day at a time, before its results are out.
/// Scores stay hidden until you have watched the game or asked for them; a later day's pairings give away who went through.</summary>
public sealed partial class InternationalViewModel
{
    public ObservableCollection<SummerWatchRow> WatchGames { get; } = new();
    [ObservableProperty] private bool _hasWatch;
    [ObservableProperty] private string _watchTitle = "";
    [ObservableProperty] private string _watchNote = "";
    [ObservableProperty] private string _watchDay = "";
    [ObservableProperty] private bool _canWatchBack;
    [ObservableProperty] private bool _canWatchNext;
    [ObservableProperty] private bool _showScores;
    partial void OnShowScoresChanged(bool value) => DrawWatch();

    private GameSession.SummerShow? _watchShow;
    private List<DateOnly> _watchDays = new();
    private int _watchAt;
    private readonly HashSet<string> _watched = new();
    private static string KeyOf(string show, GameSession.SummerGame g) => $"{show}|{g.Round}|{g.Home}|{g.Away}";

    private void FillWatch()
    {
        var show = Session.SummerToWatch;
        if (show?.Key != _watchShow?.Key) { _watchAt = 0; ShowScores = false; _watched.Clear(); }
        _watchShow = show;
        HasWatch = show is { Games.Count: > 0 };
        if (!HasWatch) { WatchGames.Clear(); return; }
        _watchDays = show!.Games.Select(g => g.Day).Distinct().Order().ToList();
        WatchTitle = $"{show.Title}: watch any game";
        WatchNote = show.Whole ? "Pick a day, then a game. Continue goes on to the results and the new season."
            : "The games before your nation's next one. The rest come once you have played it.";
        DrawWatch();
    }

    private void DrawWatch()
    {
        if (_watchShow is not { } show || _watchDays.Count == 0) return;
        _watchAt = Math.Clamp(_watchAt, 0, _watchDays.Count - 1);
        var day = _watchDays[_watchAt];
        WatchDay = $"{day.ToString("ddd, MMM d", CultureInfo.InvariantCulture)} · day {_watchAt + 1}{(show.Whole ? $" of {_watchDays.Count}" : "")}";
        (CanWatchBack, CanWatchNext) = (_watchAt > 0, _watchAt < _watchDays.Count - 1);
        WatchGames.Clear();
        foreach (var g in show.Games.Where(g => g.Day == day))
        {
            bool seen = _watched.Contains(KeyOf(show.Key, g));
            WatchGames.Add(new(g.Round, g.Home, g.HomeName, g.Away, g.AwayName, ShowScores || seen || g.Mine ? $"{g.HomePts}-{g.AwayPts}" : "v", seen ? "Watch again" : "Watch", !g.Mine,
                $"Watch {g.HomeName} v {g.AwayName}", new RelayCommand(() => { _watched.Add(KeyOf(show.Key, g)); Shell.WatchSummer(g); })));
        }
    }

    [RelayCommand] private void WatchBack() { _watchAt--; DrawWatch(); }
    [RelayCommand] private void WatchNext() { _watchAt++; DrawWatch(); }
}
