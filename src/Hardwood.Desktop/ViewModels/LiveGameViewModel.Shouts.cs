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
    public string Tip => Info.Tip + " Lasts 3 minutes of play; press again to call it off.";
    public string Key => ((int)Info.Shout).ToString();
    /// <summary>The page's toggle (the button binds to it with its <see cref="Key"/>).</summary>
    public required System.Windows.Input.ICommand Toggle { get; init; }
    [ObservableProperty] private bool _isOn;
    /// <summary>Run 545: it can be called (or called off) now; if not, why not is its tooltip.</summary>
    [ObservableProperty] private bool _can = true;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(TipNow))] private string _blocked = "";
    public string TipNow => Blocked.Length > 0 ? Blocked : Tip;
    /// <summary>"1:45 left", and how much of its bar is left.</summary>
    [ObservableProperty] private string _left = "";
    [ObservableProperty] private double _bar;
    public const double BarWidth = 222;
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
        if (LastTrip()) return;
        if (Block(s) is { Length: > 0 } why) { Status = why; return; }   // run 545
        var t = Us.Tactic;
        var before = TacticSnapshot.Of(t, PaceNormal);
        bool on = Shouts.Toggle(t, _shouts, s, PaceNormal, _live.Result.Elapsed);
        if (on) _calledAt = PlayedShown;
        _lastShout = s; NotifyShoutLines();
        // Review (run 150): a shout that moved nothing (its lever already at the limit) isn't announced.
        bool moved = _shouts.FirstOrDefault(a => a.Shout == s) is { } act && (act.Moved != 0 || act.WasDoubling == false);
        if (on && moved) _newShouts.Add(s); else _newShouts.Remove(s);
        if (info.Opposite is { } opp) _newShouts.Remove(opp);
        if (on) Track("shout", info.Label); else _since.RemoveAll(x => x.Kind == "shout" && x.Name == info.Label);
        if (info.Opposite is { } other) _since.RemoveAll(x => x.Kind == "shout" && x.Name == Shouts.Info(other).Label);
        ShowSince(); TickShouts();
        Status = on ? $"Shout: {info.Label} · {LeverWords(before, TacticSnapshot.Of(t, PaceNormal))}. It counts from the next possession."
                    : $"{info.Label} cancelled · {LeverWords(before, TacticSnapshot.Of(t, PaceNormal))}.";
        Log.Insert(0, $"{ClockNow}  >> {ClubNames.Call(Us, Them)}: {(on ? info.Label : info.Label + " off")}");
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
        EndShoutCounts(); TickShouts();
        OnPropertyChanged(nameof(ShoutsHeader)); OnPropertyChanged(nameof(ActiveShoutsTip)); OnPropertyChanged(nameof(HasActiveShouts));
    }

    // ---------------------------------------------------------------- run 545 (Danny's match screen, slice 3): the limits
    /// <summary>The seconds played when the last shout was called, on the clock in the picture.</summary>
    private double? _calledAt;
    /// <summary>Tests: the wait after the last shout is over.</summary>
    public void ShoutWaitOverForTest() { _calledAt = null; TickShouts(); }
    private double _scriptEnd;
    /// <summary>The seconds of the game played so far in the picture (the engine is a trip ahead of it).</summary>
    private double PlayedShown => _live.Result.Elapsed - (_script != null && MatchFrame is { } f ? Math.Max(0, f.Clock - _scriptEnd) : 0);

    /// <summary>Why a shout can't be called now, or "".</summary>
    private string Block(Shout s) => Shouts.Blocked(_shouts, s, _calledAt, PlayedShown) switch
    {
        ShoutBlock.TooSoon => $"Let the last shout land first: the next one in {MinSec(Shouts.Wait - (PlayedShown - _calledAt!.Value))} of play.",
        ShoutBlock.Full => $"{Shouts.MostOn} shouts are on. Call one off, or wait for one to wear off.",
        _ when _shouts.Any(a => a.Shout == s) => "",
        _ when LateOn => "Your late-game plan is on, and it has its own settings: a shout would change nothing.",
        _ when !Shouts.Moves(Us.Tactic, _shouts, s, PaceNormal) => s == Shout.DoubleStar ? "You are doubling him already." : "Your plan is already as far that way as it goes.",
        _ => "",
    };
    private static string MinSec(double seconds) { int n = (int)Math.Ceiling(Math.Max(0, seconds) - 1e-6); return $"{n / 60}:{n % 60:00}"; }

    /// <summary>Measured over 60,000 NBA games (15,000 college games: within 2.4, standard error 1.2) (<c>hardwood liveadvice --kind shout</c>, two seeds, points per 100 trips against leaving
    /// things alone, standard error 0.5): every shout was within 1.0 of nothing, no more than chance explains. So none is
    /// marked Good or Poor, and the rail says so.</summary>
    public const string ShoutWorth = "A shout is a nudge: no more than a point or two in 100 trips. So none is marked Good or Poor.";

    /// <summary>The line over the shouts: whether one can be called, and if not when.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShoutReadyFg))] private string _shoutReady = "Ready for a shout";
    public Avalonia.Media.IBrush ShoutReadyFg => ShoutReady.StartsWith("Ready", StringComparison.Ordinal) ? LvGreenText : LvAmberText;
    [ObservableProperty] private bool _slotOne;
    [ObservableProperty] private bool _slotTwo;

    /// <summary>The shouts' clocks, as the clock on screen moves.</summary>
    private void TickShouts()
    {
        double now = PlayedShown;
        foreach (var row in ShoutRows)
        {
            var a = _shouts.FirstOrDefault(x => x.Shout == row.Info.Shout);
            double left = a == null ? 0 : Math.Clamp(Shouts.Lasts - (now - a.At), 0, Shouts.Lasts);
            row.IsOn = a != null;
            row.Left = a == null ? "" : MinSec(left);
            row.Bar = ShoutRow.BarWidth * left / Shouts.Lasts;
            row.Blocked = Complete ? "" : Block(row.Info.Shout);
            row.Can = row.Blocked.Length == 0;
        }
        (SlotOne, SlotTwo) = (_shouts.Count > 0, _shouts.Count > 1);
        ShoutReady = Complete ? "The game is over" : LateOn ? "Not while your late-game plan is on" : _calledAt is { } c && now - c < Shouts.Wait ? $"Next shout in {MinSec(Shouts.Wait - (now - c))} of play"
            : _shouts.Count >= Shouts.MostOn ? "Two on, the most at a time" : "Ready for a shout";
    }

    /// <summary>Before the engine plays a trip: the shouts that have had their time come off, and the levers go back.</summary>
    private void WearOffShouts(bool simmed = false)
    {
        var over = Shouts.WearOff(Us.Tactic, _shouts, _live.Result.Elapsed);
        if (over.Count == 0) return;
        foreach (var a in over)
        {
            _newShouts.Remove(a.Shout);
            string name = Shouts.Info(a.Shout).Label;
            string line = _since.FirstOrDefault(s => s.Kind == "shout" && s.Name == name && s.Trips + s.Faced > 0)?.Line ?? "";
            Status = $"{name} has worn off{(line.Length > 0 ? $": {line}" : "")}.";
            if (!simmed) Log.Insert(0, $"{ClockNow}  >> {ClubNames.Call(Us, Them)}: {name} wears off");   // simmed, the plays are written down later
        }
        // The levers going back is the shout ending, not a new instruction: the commentary doesn't call it one.
        if ((UsHome ? _homeSnap : _awaySnap) is { } snap)
        {
            var now = TacticSnapshot.Of(Us.Tactic);
            foreach (var a in over)
                snap = RailWords.LabelOf(a.Shout) switch
                {
                    "Pace" => snap with { Pace = now.Pace }, "3PT" => snap with { Threes = now.Threes }, "Glass" => snap with { Glass = now.Glass },
                    "Pressure" => snap with { Aggression = now.Aggression }, "Stars" => snap with { Star = now.Star }, _ => snap with { Double = now.Double },
                };
            if (UsHome) _homeSnap = snap; else _awaySnap = snap;
        }
        EndShoutCounts(); TickShouts();
        foreach (var n in new[] { nameof(ShoutsHeader), nameof(ActiveShoutsTip), nameof(HasActiveShouts), nameof(Pace), nameof(PaceOffset), nameof(ThreeEmphasis), nameof(CrashGlass), nameof(Aggression), nameof(StarUsage), nameof(DoubleStar) }) OnPropertyChanged(n);
        NotifyRail();
    }
    /// <summary>A shout no longer on has no count running.</summary>
    private void EndShoutCounts() { if (_since.RemoveAll(s => s.Kind == "shout" && !_shouts.Any(a => Shouts.Info(a.Shout).Label == s.Name)) > 0) ShowSince(); }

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
        EndShoutCounts(); TickShouts();
        OnPropertyChanged(nameof(ShoutsHeader)); OnPropertyChanged(nameof(ActiveShoutsLine)); OnPropertyChanged(nameof(ActiveShoutsTip)); OnPropertyChanged(nameof(HasActiveShouts));
        NotifyRail();
    }
}
