using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.ViewModels;

/// <summary>One shout button: its words, its tooltip and whether it's on.</summary>
public sealed partial class ShoutRow : ObservableObject
{
    public required ShoutInfo Info { get; init; }
    public string Label => Info.Label;
    public string Tip => Info.Tip + " Tap again to cancel. For this game only.";
    public string Key => ((int)Info.Shout).ToString();
    /// <summary>The page's toggle (the button binds to it with its <see cref="Key"/>).</summary>
    public required System.Windows.Input.ICommand Toggle { get; init; }
    [ObservableProperty] private bool _isOn;
    /// <summary>Run 542: what it gives and what it costs, naming the men it is about.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Plus), nameof(Minus))] private IReadOnlyList<ProCon> _lines = Array.Empty<ProCon>();
    public string Plus => Lines.FirstOrDefault(l => l.Plus)?.Text ?? "";
    public string Minus => Lines.FirstOrDefault(l => !l.Plus)?.Text ?? "";
}

/// <summary>
/// M3 of the 2D match engine (run 150, `claude/match-engine-2d-design.md` C): the shout bar, changes on the fly and the
/// commentary naming them. Shouts move the levers the engine already reads (Danny's answer 4, #1027): no new effect.
/// They are for this game only: Continue puts every lever back.
/// </summary>
public sealed partial class LiveGameViewModel
{
    private readonly List<ActiveShout> _shouts = new();
    private readonly HashSet<Shout> _newShouts = new();
    private TacticSnapshot? _homeSnap, _awaySnap;

    private ObservableCollection<ShoutRow>? _shoutRows;
    public ObservableCollection<ShoutRow> ShoutRows => _shoutRows ??= new(Shouts.All.Select(i => new ShoutRow { Info = i, Toggle = ToggleShoutCommand }));
    /// <summary>The shout bar folds away to its header (FM's mentality picker style).</summary>
    [ObservableProperty] private bool _shoutsOpen = true;
    public string ShoutsHeader => _shouts.Count == 0 ? "Shouts" : $"Shouts · {_shouts.Count} on";
    /// <summary>The active shouts, as chips under the bar.</summary>
    /// <summary>Run 309 (T5): the rail's words for what the shouts have set ("3PT Let it fly · Pressure Gamble · Double On").</summary>
    public string ActiveShoutsLine
    {
        get
        {
            var now = TacticSnapshot.Of(Us.Tactic, PaceNormal);
            return string.Join(" · ", _shouts.Select(a => RailWords.Now(a.Shout, now)).Distinct());
        }
    }
    /// <summary>The chip's tooltip: which shouts are on, by name.</summary>
    public string ActiveShoutsTip => _shouts.Count == 0 ? "" : "Shouts on: " + string.Join(", ", _shouts.Select(a => Shouts.Info(a.Shout).Label)) + ". For this game only.";
    public bool HasActiveShouts => _shouts.Count > 0;
    public IReadOnlyList<ActiveShout> ActiveShouts => _shouts;
    /// <summary>The subs waiting for the next dead ball ("Smith, Jones in at the next dead ball"), or "".</summary>
    [ObservableProperty] private string _subChip = "";
    public bool HasSubChip => SubChip.Length > 0;
    partial void OnSubChipChanged(string value) => OnPropertyChanged(nameof(HasSubChip));

    [RelayCommand] private void ToggleShouts() => ShoutsOpen = !ShoutsOpen;

    /// <summary>Turn a shout on (cancelling its opposite) or off. It counts from the next possession the engine plays.</summary>
    [RelayCommand]
    public void ToggleShout(string key)
    {
        if (Complete || !int.TryParse(key, out int i) || i < 0 || i >= Shouts.All.Count) return;
        var s = (Shout)i;
        var info = Shouts.Info(s);
        var t = Us.Tactic;
        var before = TacticSnapshot.Of(t, PaceNormal);
        bool on = Shouts.Toggle(t, _shouts, s, PaceNormal);
        _lastShout = s; NotifyShoutLines();
        // Review (run 150): a shout that moved nothing (its lever already at the limit) isn't announced.
        bool moved = _shouts.FirstOrDefault(a => a.Shout == s) is { } act && (act.Moved != 0 || act.WasDoubling == false);
        if (on && moved) _newShouts.Add(s); else _newShouts.Remove(s);
        if (info.Opposite is { } opp) _newShouts.Remove(opp);
        foreach (var row in ShoutRows) row.IsOn = _shouts.Any(a => a.Shout == row.Info.Shout);
        Status = on ? $"Shout: {info.Label} · {LeverWords(before, TacticSnapshot.Of(t, PaceNormal))}. It counts from the next possession."
                    : $"{info.Label} cancelled · {LeverWords(before, TacticSnapshot.Of(t, PaceNormal))}.";
        Log.Insert(0, $"{ClockNow}  >> {Nick(Us)}: {(on ? info.Label : info.Label + " off")}");
        if (IsPlays) UpdatePlays();
        OnPropertyChanged(nameof(ShoutsHeader)); OnPropertyChanged(nameof(ActiveShoutsLine)); OnPropertyChanged(nameof(ActiveShoutsTip)); OnPropertyChanged(nameof(HasActiveShouts));
        NotifyRail();
        // The drawer's sliders read the same levers.
        foreach (var n in new[] { nameof(Pace), nameof(PaceOffset), nameof(ThreeEmphasis), nameof(CrashGlass), nameof(Aggression), nameof(StarUsage), nameof(DoubleStar) }) OnPropertyChanged(n);
    }

    /// <summary>Run 542: a lever set by hand on the Tactics tab takes the place of a shout that was holding it, so calling the
    /// shout off later can't move it again.</summary>
    private void DropShoutsOn(string lever)
    {
        bool Holds(Shout s) => lever switch
        {
            "pace" => s is Shout.PushPace or Shout.SlowDown, "threes" => s is Shout.AttackPaint or Shout.HuntThrees,
            "glass" => s is Shout.CrashGlass or Shout.GetBack, "pressure" => s is Shout.Pressure or Shout.PackPaint,
            "stars" => s is Shout.FeedStar, "double" => s is Shout.DoubleStar, _ => false,
        };
        if (_shouts.RemoveAll(a => Holds(a.Shout)) == 0) return;
        _newShouts.RemoveWhere(Holds);
        foreach (var row in ShoutRows) row.IsOn = _shouts.Any(a => a.Shout == row.Info.Shout);
        OnPropertyChanged(nameof(ShoutsHeader)); OnPropertyChanged(nameof(ActiveShoutsTip)); OnPropertyChanged(nameof(HasActiveShouts));
    }

    /// <summary>What a shout moved, in the Tactics rail's words (run 309, T5): "Pace Normal → Fast (99 → 105)".</summary>
    public static string LeverWords(TacticSnapshot a, TacticSnapshot b)
    {
        var w = RailWords.Changes(a, b);
        return w.Count == 0 ? "already at the limit" : string.Join(", ", w);
    }

    /// <summary>H811 (run 544): the clock on screen, for what you do yourself. The engine's own is a trip ahead of the picture.</summary>
    private string ClockNow => _script != null && _scriptPeriod > 0 ? $"{PeriodShort(_scriptPeriod)} {BarClock}" : $"{_live.PeriodText} {_live.ClockText}";
    private int _scriptPeriod;
    private string PeriodShort(int period) => period <= _live.Result.Periods ? $"{(_live.Result.Periods == 2 ? "H" : "Q")}{period}" : $"OT{period - _live.Result.Periods}";

    private void InitShouts()
    {
        _homeSnap = TacticSnapshot.Of(HomeTeam.Tactic);
        _awaySnap = TacticSnapshot.Of(AwayTeam.Tactic);
    }

    /// <summary>What both benches changed since the last possession, as commentary lines (said as the next one starts).</summary>
    private List<string> TakeChangeNotes(string clock)
    {
        var notes = new List<string>();
        if (_homeSnap == null || _awaySnap == null) InitShouts();
        foreach (var home in new[] { false, true })
        {
            var team = home ? HomeTeam : AwayTeam;
            var snap = home ? _homeSnap! : _awaySnap!;
            var now = TacticSnapshot.Of(team.Tactic);
            var said = now.ChangesFrom(snap, team == Us ? _newShouts : Array.Empty<Shout>());
            if (TacticSnapshot.Line(Short(team), said) is { } line)
            {
                notes.Add(line);
                Log.Insert(0, $"{clock}  >> {line}");   // H811: as the trip about to be shown starts
            }
            if (home) _homeSnap = now; else _awaySnap = now;
        }
        _newShouts.Clear();
        return notes;
    }

    /// <summary>The subs chip: who comes in at the next dead ball.</summary>
    private void UpdateSubChip()
    {
        if (Complete || !_live.LineupPending(Us)) { SubChip = ""; return; }
        var floor = (_live.Result.Home.Team == Us ? _live.HomeOnCourt : _live.AwayOnCourt).ToHashSet();
        var ins = Lineup.Select(s => s.Selected).OfType<Player>().Where(p => !floor.Contains(p)).Select(Nm).ToList();
        SubChip = ins.Count == 0 ? "Lineup change at the next dead ball" : $"{string.Join(", ", ins)} {(ins.Count == 1 ? "checks" : "check")} in at the next dead ball";
    }

    /// <summary>At the final the shouts come off: your saved tactics are as they were before the game's shouts.</summary>
    public void ClearShouts()
    {
        Shouts.ClearAll(Us.Tactic, _shouts);
        RestorePlan();
        RestoreMatchups();   // run 357: his switches are for this game too
        _newShouts.Clear();
        foreach (var row in ShoutRows) row.IsOn = false;
        OnPropertyChanged(nameof(ShoutsHeader)); OnPropertyChanged(nameof(ActiveShoutsLine)); OnPropertyChanged(nameof(ActiveShoutsTip)); OnPropertyChanged(nameof(HasActiveShouts));
        NotifyRail();
    }
}
