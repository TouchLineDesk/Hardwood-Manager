using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>One of the banners hanging beside the big one. Picking it raises it.</summary>
public sealed record HungJersey(string Number, string Name, string Tip, IBrush Fill, IBrush Ink, IBrush Accent, IRelayCommand Pick);

/// <summary>
/// Run 537 (broadcast package item 6; Danny's canvas board "Jersey retirement", https://claude.ai/artifact/EzNwPrfUmBRxh6VdBcueZv):
/// the retired numbers of the club on the Team page, one banner at a time. Read from <see cref="JerseyShow"/>.
/// </summary>
public sealed partial class JerseyBoardModel : ObservableObject
{
    /// <summary>How many of the club's other banners hang beside the big one, two a side.</summary>
    public const int Beside = 4;

    [ObservableProperty] private bool _hasBoard;
    [ObservableProperty] private string _club = "";
    [ObservableProperty] private string _count = "";
    [ObservableProperty] private string _number = "";
    [ObservableProperty] private string _last = "";
    [ObservableProperty] private string _under = "";
    [ObservableProperty] private string _kicker = "";
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _line = "";
    [ObservableProperty] private string _when = "";
    [ObservableProperty] private bool _waiting;
    [ObservableProperty] private bool _hasPlayer;
    [ObservableProperty] private bool _hasMore;
    [ObservableProperty] private IBrush _fill = Brushes.Transparent;
    [ObservableProperty] private IBrush _ink = Brushes.White;
    [ObservableProperty] private IBrush _accent = Brushes.White;
    [ObservableProperty] private IReadOnlyList<HungJersey> _leftSide = Array.Empty<HungJersey>();
    [ObservableProperty] private IReadOnlyList<HungJersey> _rightSide = Array.Empty<HungJersey>();
    [ObservableProperty] private IReadOnlyList<NightStat> _stats = Array.Empty<NightStat>();
    /// <summary>Bumped when a banner has to go up, so the view plays it.</summary>
    [ObservableProperty] private int _stamp;
    /// <summary>A raising the viewer hasn't seen yet (the page is filled before its view exists).</summary>
    public bool EntranceDue { get; set; }

    private readonly Action<Player> _open;
    private JerseyShow? _show;
    private int? _pick, _shown;

    public JerseyBoardModel(Action<Player> open) => _open = open;

    public void Show(JerseyShow show, int? pick = null)
    {
        _show = show;
        if (pick != null) _pick = pick;
        HasBoard = show.Men.Count > 0;
        if (!HasBoard) { _shown = null; EntranceDue = false; return; }
        Draw();
    }

    private int At => Math.Max(0, _show!.Men.ToList().FindIndex(m => m.PlayerId == _pick));

    private void Draw()
    {
        var men = _show!.Men;
        int at = At;
        var m = men[at];
        var t = _show.Club;
        (Fill, Ink, Accent, var card) = GameNightViewModel.Colours(t);
        Club = (_show.College ? t.City : t.FullName).ToUpperInvariant();
        // The game holds no list of the numbers retired before it, so the count says whose it is.
        Count = men.Count == 1 ? "1 number retired in this career" : $"{at + 1} of {men.Count} numbers retired in this career";
        Number = m.Number.ToString();
        Last = m.LastName.ToUpperInvariant();
        Under = m.Under;
        Waiting = m.Waiting;
        Kicker = m.Waiting ? "ON HIS WAY TO THE RAFTERS" : "FOREVER IN THE RAFTERS";
        Title = $"{m.Name.ToUpperInvariant()} · NO. {m.Number}";
        Line = m.Line; When = m.When;
        HasPlayer = m.Player != null;
        HasMore = men.Count > 1;
        Stats = m.Stats.Select(x => new NightStat(x.Value, x.Label)).ToList();
        // The next ones round the list, so every banner can be reached from here.
        var others = Enumerable.Range(1, Math.Min(Beside, men.Count - 1)).Select(i => men[(at + i) % men.Count])
            .Select(o => new HungJersey(o.Number.ToString(), o.LastName.ToUpperInvariant(), $"{o.Name}, No. {o.Number}: show his banner", card, Ink, Accent, new RelayCommand(() => Pick(o.PlayerId)))).ToList();
        LeftSide = others.Where((_, i) => i % 2 == 0).ToList();
        RightSide = others.Where((_, i) => i % 2 == 1).ToList();
        if (_shown == m.PlayerId) return;
        _shown = m.PlayerId;
        Raise();
    }

    private void Pick(int id) { _pick = id; Draw(); }

    /// <summary>"Raise it again".</summary>
    [RelayCommand] private void Raise() { EntranceDue = true; Stamp++; }
    [RelayCommand] private void Next() { if (HasMore) Pick(_show!.Men[(At + 1) % _show.Men.Count].PlayerId); }
    [RelayCommand] private void OpenMan() { if (_show!.Men[At].Player is { } p) _open(p); }
}
