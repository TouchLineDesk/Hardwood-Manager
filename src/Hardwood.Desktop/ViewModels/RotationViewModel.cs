using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Engine;

namespace Hardwood.Desktop.ViewModels;

public sealed partial class RotationRow : ObservableObject
{
    public required Player Player { get; init; }
    public RotationViewModel Owner { get; init; } = null!;
    public string Name => Player.Name;
    public string Pos => Player.PrimaryPosition + (Player.SecondaryPosition is { } s ? "/" + s : "");
    public double Ovr => Math.Round(Player.Overall, 1);
    public string Health { get; init; } = "";
    public bool Healthy { get; init; }
    [ObservableProperty] private bool _isStarter;
    [ObservableProperty] private double _minutes;
    public string MinutesText => Minutes.ToString("0");

    // Run 73 (review #13 rank 10): the depth chart's cards, chips and minute bars.
    public Team? Team { get; init; }
    public string ShortName => Player.FirstName.Length > 0 ? $"{Player.FirstName[0]}. {Player.LastName}" : Player.LastName;
    /// <summary>The line under a starter's name on the court: rating and minutes, or why he can't play.</summary>
    public string CardLine => Healthy ? $"{Ovr:0.0} OVR · {Minutes:0} min" : $"{Ovr:0.0} OVR · {Health}";
    /// <summary>A bench chip: who, where, and how much he plays.</summary>
    public string ChipLine => $"{ShortName} · {Pos} · {Ovr:0.0} · " + (!Healthy ? Health : Minutes > 0 ? $"{Minutes:0} min" : "DNP");
    public string ChipTip => !Healthy ? $"{Name} is out: {Player.Injury?.Name}. He can't start until he's back."
        : "Pick him to start: at the spot you picked on the court, or at his own position. He takes the starter's minutes.";
    public Avalonia.Media.IBrush BarBrush => !Healthy ? Bad : IsStarter ? new Avalonia.Media.SolidColorBrush(Hardwood.Desktop.ThemeService.Accent) : Bench;
    private static readonly Avalonia.Media.IBrush Bad = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#F85149"));
    private static readonly Avalonia.Media.IBrush Bench = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#6E7C8F"));
    public string Role => IsStarter ? "Starter" : Minutes > 0 ? "Bench" : "Out of the rotation";

    [RelayCommand] private void More() => Minutes = Math.Min(40, Minutes + 2);
    [RelayCommand] private void Less() => Minutes = Math.Max(0, Minutes - 2);

    partial void OnMinutesChanged(double value)
    {
        OnPropertyChanged(nameof(MinutesText)); OnPropertyChanged(nameof(CardLine)); OnPropertyChanged(nameof(ChipLine)); OnPropertyChanged(nameof(Role));
        Owner.Recalc();
    }
    partial void OnIsStarterChanged(bool value) { OnPropertyChanged(nameof(BarBrush)); OnPropertyChanged(nameof(Role)); }
}

public sealed partial class StarterSlot : ObservableObject
{
    public required Position Position { get; init; }
    public RotationViewModel Owner { get; init; } = null!;
    public string Label => Position.ToString();
    public ObservableCollection<Player> Options { get; } = new();
    [ObservableProperty] private Player? _selected;
    partial void OnSelectedChanged(Player? value) => Owner.StartersChanged();

    // Run 73: the slot as a card on the half court.
    [ObservableProperty] private RotationRow? _row;
    [ObservableProperty] private bool _picked;
    public double Left { get; init; }
    public double Top { get; init; }
    public bool Filled => Row != null;
    public bool Empty => Row == null;
    public string Tip => Row == null ? $"No {Label}: pick a bench player to start here."
        : $"{Row.Name} starts at {Label}. Click, then a bench player to swap him out, or another starter to swap spots.";
    partial void OnRowChanged(RotationRow? value) { OnPropertyChanged(nameof(Filled)); OnPropertyChanged(nameof(Empty)); OnPropertyChanged(nameof(Tip)); }
}

public sealed partial class RotationViewModel : PageViewModel
{
    /// <summary>Run 307 (T4): the page's "?" (it was a paragraph under the title).</summary>
    public static readonly string[] Help =
    {
        "Starters by position, then the minutes each player gets.",
        "The game follows these targets and adjusts for fatigue and foul trouble.",
        "\"Suggest rotation\" fills it from the best healthy players.",
        "Chose \"Keep automatic\" on Home? Your assistant picks before every game until you change something here.",
        "The minutes should add up to 240 (200 for your national team: FIBA games are 40 minutes); the total under the table turns green when they do.",
    };

    public override string Title => "Rotation";
    /// <summary>N1 (run 323): the page is showing your national team (the top bar's switch).</summary>
    public bool ForNation => !ReferenceEquals(Shell.ActiveTeam, Session.HumanTeam);
    /// <summary>N1: the nation's code beside the title, with the flag ("USA"); its tooltip says it's the national team.</summary>
    public string TeamPill => ForNation ? Shell.ActiveTeam.Abbreviation : "";
    /// <summary>N1b (run 325): a FIBA game is 40 minutes, so the national team's minutes are shown out of 200. The chart keeps the
    /// engine's 48-minute scale (it scales the targets by the rules' length), so a change is stored back at 240.</summary>
    public double MinuteScale => ForNation ? FibaTotal / 240.0 : 1;
    /// <summary>N1b: the minutes the five spots share in a game on this page: 200 for the national team, 240 for a club.</summary>
    public double GameTotal => ForNation ? FibaTotal : 240;
    public const double FibaTotal = 200;
    /// <summary>N1b: the chart's own minutes as loaded, so a row nobody touched is stored back exactly (viewing never rounds a saved plan).</summary>
    private Dictionary<int, double> _loadedMinutes = new();
    public ObservableCollection<RotationRow> Rows { get; } = new();
    public ObservableCollection<StarterSlot> Starters { get; } = new();
    [ObservableProperty] private string _totalText = "";
    [ObservableProperty] private bool _totalOk;
    [ObservableProperty] private string _status = "";

    private bool _loading;

    // Run 73 (review #13 rank 10): the depth chart. The five on a half court, the bench as chips, minutes as bars;
    // the table one switch away (the same words as Roster, Schedule and the market).
    public string[] Views { get; } = { "Cards", "Full table" };
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowCards), nameof(ShowTable))] private string _view = "Cards";
    public bool ShowCards => View == "Cards";
    public bool ShowTable => !ShowCards;
    public ObservableCollection<RotationRow> Bench { get; } = new();
    /// <summary>Everyone, starters first in court order, then the bench by minutes: the minute bars.</summary>
    public ObservableCollection<RotationRow> MinuteRows { get; } = new();
    [ObservableProperty] private Avalonia.Media.Color _accent = Avalonia.Media.Color.Parse("#F0A33A");
    [ObservableProperty] private string _hint = "";
    [ObservableProperty] private string _shareText = "";
    public StarterSlot? PickedSlot => Starters.FirstOrDefault(s => s.Picked);

    /// <summary>The court the cards sit on (50 × 47 ft, drawn to fill it exactly) and a card's size.</summary>
    public const double CourtWidth = 470, CourtHeight = CourtWidth * 47 / 50, CardWidth = 168, CardHeight = 100;
    /// <summary>Where each position stands, in feet from the left sideline and the baseline: the point guard up top,
    /// the wings out wide, the bigs on the blocks.</summary>
    private static readonly (double x, double y)[] Spots = { (25, 37), (43, 24), (7, 24), (36, 7.5), (14, 7.5) };
    public static (double left, double top) SpotFor(int slot)
    {
        var (x, y) = Spots[slot];
        double left = x / 50 * CourtWidth - CardWidth / 2, top = CourtHeight - y / 47 * CourtHeight - CardHeight / 2;
        return (Math.Clamp(left, 0, CourtWidth - CardWidth), Math.Clamp(top, 0, CourtHeight - CardHeight));
    }

    public RotationViewModel(MainViewModel shell) : base(shell) { }



    private bool _keepAuto, _display;
    private DepthChart _chart = new();
    /// <summary>The chart the page edits: on your first change it becomes the club's (run 307 review: until then a
    /// "Keep automatic" club keeps no chart).</summary>
    private DepthChart EditChart()
    {
        var team = Shell.ActiveTeam;
        if (team.DepthChart == null && !_display) team.DepthChart = _chart;
        return team.DepthChart ?? _chart;
    }

    public override void Refresh()
    {
        _loading = true;
        var team = Shell.ActiveTeam;
        // Run 307 review: "Keep automatic" on Home's first week means the assistant picks before every game; looking at
        // this page mustn't fix his suggestion as your rotation. The suggestion is shown and becomes yours on your first change.
        // N1 review (run 323): the national team likewise: until you change something, the engine picks its five on the day.
        _keepAuto = team.DepthChart == null && Session.Employed && (!ReferenceEquals(team, Session.HumanTeam)
            || Hardwood.Core.Guide.FirstWeek.Peek(Session, AppSettings.Current.GuideProgress).Contains(Hardwood.Core.Guide.FirstWeek.RotationAuto));
        // H397 (run 336): left automatic, the page shows the five the engine will start at the next game (the Tactics
        // court's date); a suggestion that becomes your rotation is the whole roster's, so a man out for two days isn't
        // benched for good (the engine replaces a hurt starter on the day).
        var chart = team.DepthChart ?? (_keepAuto ? Suggest(team, SuggestDate(Session, team)) : Suggest(team));
        _chart = chart;
        if (Session.Employed && !_keepAuto) team.DepthChart = chart;   // H52 (run 84): never write a chart to a club you've left

        _loadedMinutes = new Dictionary<int, double>(chart.MinutesTargets);
        Rows.Clear();
        foreach (var p in team.Roster.OrderByDescending(p => chart.MinutesTargets.GetValueOrDefault(p.Id)).ThenByDescending(p => p.Overall))
        {
            bool healthy = p.IsAvailable(Session.Today);
            Rows.Add(new RotationRow
            {
                Player = p, Owner = this, Healthy = healthy, Team = team,
                Health = p.OutShort(Session.Today),
                IsStarter = chart.Starters.Contains(p.Id),
                Minutes = Shown(chart.MinutesTargets.GetValueOrDefault(p.Id)),
            });
        }

        Starters.Clear();
        var positions = Enum.GetValues<Position>();
        for (int i = 0; i < 5; i++)
        {
            var (left, top) = SpotFor(i);
            var slot = new StarterSlot { Position = positions[i], Owner = this, Left = left, Top = top };
            foreach (var p in team.Roster.OrderByDescending(p => p.Overall)) slot.Options.Add(p);
            slot.Selected = i < chart.Starters.Count ? team.Roster.FirstOrDefault(p => p.Id == chart.Starters[i]) : null;
            Starters.Add(slot);
        }

        _loading = false;
        Accent = ThemeService.AccentFor(team);
        _display = true;
        try { Recalc(); } finally { _display = false; }
        RebuildDepth();
    }

    /// <summary>Puts each starter on his spot, the rest on the bench, and orders the minute bars.</summary>
    private void RebuildDepth()
    {
        foreach (var slot in Starters) slot.Row = slot.Selected == null ? null : Rows.FirstOrDefault(r => r.Player == slot.Selected);
        Bench.Clear();
        foreach (var r in Rows.Where(r => !r.IsStarter).OrderByDescending(r => r.Healthy).ThenByDescending(r => r.Minutes).ThenByDescending(r => r.Ovr)) Bench.Add(r);
        MinuteRows.Clear();
        foreach (var slot in Starters) if (slot.Row != null) MinuteRows.Add(slot.Row);
        foreach (var r in Bench) MinuteRows.Add(r);
        Hint = PickedSlot is { } p
            ? p.Row == null ? $"Pick a bench player to start at {p.Label}." : $"{p.Row.ShortName} picked at {p.Label}: now a bench player to start in his place, or another starter to swap spots."
            : "Click a starter on the court, then a bench player to swap them (he takes the starter's minutes). A bench player on his own goes in at his position.";
    }

    /// <summary>Click a starter's card: pick it; click it again to let go; click another starter to swap their spots.</summary>
    public void PickSlot(StarterSlot slot)
    {
        var picked = PickedSlot;
        if (picked == slot) { slot.Picked = false; RebuildDepth(); return; }
        if (picked != null && picked.Selected != null && slot.Selected != null)
        {
            var a = picked.Selected; var b = slot.Selected;
            _loading = true;
            picked.Selected = b; slot.Selected = a;
            picked.Picked = false;
            _loading = false;
            if (!StartersChanged())
            {
                // Code review (run 73): the five weren't valid (a duplicate pick in the table): undo, say why.
                _loading = true; picked.Selected = a; slot.Selected = b; _loading = false;
                RebuildDepth();
                Status = "Pick five different starters first (Full table), then swap.";
                return;
            }
            string warn = Status;
            Status = $"{a.LastName} and {b.LastName} swap spots: {a.LastName} at {slot.Label}, {b.LastName} at {picked.Label}." + (warn.Length > 0 ? " " + warn : "");
            return;
        }
        foreach (var s in Starters) s.Picked = s == slot;
        RebuildDepth();
    }

    /// <summary>Click a bench chip: he starts at the picked spot (or his own position) and takes that starter's minutes.</summary>
    public void SwapIn(RotationRow bench)
    {
        if (bench.IsStarter) return;
        if (!bench.Healthy) { Status = $"{bench.Name} is out ({bench.Health}): he can't start until he's back."; return; }
        var slot = PickedSlot
                   ?? Starters.FirstOrDefault(s => s.Selected == null)
                   ?? Starters.FirstOrDefault(s => s.Position == bench.Player.PrimaryPosition)
                   ?? Starters.FirstOrDefault(s => s.Position == bench.Player.SecondaryPosition);
        if (slot == null) { Status = $"Pick a spot on the court first, then {bench.ShortName}."; return; }
        var outRow = slot.Row;
        double minIn = bench.Minutes, minOut = outRow?.Minutes ?? 0;
        _loading = true;
        slot.Selected = bench.Player;
        slot.Picked = false;
        if (outRow != null) { outRow.Minutes = minIn; bench.Minutes = minOut; }
        _loading = false;
        if (!StartersChanged())
        {
            // Code review (run 73): the five weren't valid (a duplicate pick in the table): undo the swap and its minutes.
            _loading = true;
            slot.Selected = outRow?.Player;
            if (outRow != null) { outRow.Minutes = minOut; bench.Minutes = minIn; }
            _loading = false;
            RebuildDepth();
            Status = "Pick five different starters first (Full table), then swap.";
            return;
        }
        string warn = Status;
        Status = (outRow == null
            ? $"{bench.Name} starts at {slot.Label}."
            : $"{bench.Name} starts at {slot.Label} in place of {outRow.Name}; they swap minutes ({minOut:0} and {minIn:0}).") + (warn.Length > 0 ? " " + warn : "");
    }

    /// <summary>H397 (run 336): the day an automatic rotation is read for: the side's next game, else today (as the Tactics court).</summary>
    public static DateOnly SuggestDate(Hardwood.Core.Season.GameSession s, Team side) =>
        (ReferenceEquals(side, s.HumanTeam) ? s.NextMyGame?.Date : s.MyNationalNextGame?.Date) ?? s.Today;

    /// <summary>A sensible default rotation: best healthy player per position starts; minutes by quality.</summary>
    public static DepthChart Suggest(Team team, DateOnly? on = null)
    {
        var chart = new DepthChart();
        // H397/H398 (run 336): the engine's own pick of the five (so a rotation left automatic shows the five that start),
        // drawn PG to C by the best fit (a guard never lands at centre while a centre starts).
        var pool = Lineups.Dressed(team, on);
        var starters = Lineups.Starters(null, pool);
        var ordered = Lineups.BySlot(starters);
        chart.Starters = ordered.Select(p => p.Id).ToList();

        double[] starterMins = { 36, 34, 32, 30, 28 };
        double[] benchMins = { 24, 20, 16, 12, 8 };
        var s = starters.OrderByDescending(p => p.Overall).ToList();
        for (int i = 0; i < s.Count; i++) chart.MinutesTargets[s[i].Id] = starterMins[i];
        var bench = pool.Where(p => !starters.Contains(p)).Take(5).ToList();
        for (int i = 0; i < bench.Count; i++) chart.MinutesTargets[bench[i].Id] = benchMins[i];
        return chart;
    }

    /// <summary>True when the five picks are valid and now the chart's starters.</summary>
    public bool StartersChanged()
    {
        if (_loading || !Session.Employed) return false;
        var chart = EditChart();
        var ids = Starters.Select(s => s.Selected?.Id).ToList();
        if (ids.Any(id => id == null) || ids.Distinct().Count() < 5)
        {
            Status = "Pick five different starters.";
            // Code review (run 73): the cards follow the picks even when they're not valid yet, so they show what the table shows.
            RebuildDepth();
            return false;
        }
        chart.Starters = ids.Select(id => id!.Value).ToList();
        foreach (var row in Rows) row.IsStarter = chart.Starters.Contains(row.Player.Id);
        Status = "";
        Recalc();
        RebuildDepth();
        return true;
    }

    public void Recalc()
    {
        if (_loading || !Session.Employed) return;
        var chart = EditChart();
        chart.MinutesTargets = Rows.Where(r => r.Minutes > 0).ToDictionary(r => r.Player.Id, Stored);
        // H143 (run 228): only fit players count. Two injured starters with 34 and 30 minutes read "240 of 240" in green,
        // though the engine plays neither; their minutes are named apart and the total says what will really happen.
        var fit = Rows.Where(r => r.Healthy).ToList();
        double total = fit.Sum(r => r.Minutes);
        double hurt = Rows.Where(r => !r.Healthy).Sum(r => r.Minutes);
        TotalOk = Math.Abs(total - GameTotal) <= 3;
        double starters = fit.Where(r => r.IsStarter).Sum(r => r.Minutes);
        ShareText = total > 0 ? $"Starters {starters:0} min ({starters / total * 100:0}%) · bench {total - starters:0} min · {fit.Count(r => r.Minutes > 0)} players in the rotation" : "";
        TotalText = TotalLine(total, hurt, GameTotal);
        var hurtStarters = Rows.Where(r => r.IsStarter && !r.Healthy).Select(r => r.Player.LastName).ToList();
        var starterNoMinutes = fit.Where(r => r.IsStarter && r.Minutes < Math.Round(20 * MinuteScale)).Select(r => r.Player.LastName).ToList();
        if (hurtStarters.Count > 0) Status = $"Injured starters: {string.Join(", ", hurtStarters)}. Pick fit players to start, or the engine starts someone else.";
        else if (starterNoMinutes.Count > 0) Status = $"Starters with under {Math.Round(20 * MinuteScale):0} minutes: {string.Join(", ", starterNoMinutes)}";
        else if (fit.Count(r => r.Minutes > 0) < 8) Status = "Give at least eight fit players minutes.";
        else Status = "";
        Session.SaveNow();
    }

    /// <summary>"238 of 240 minutes", the fit players' total; the minutes set for injured players are named apart.</summary>
    public static string TotalLine(double fitTotal, double injuredMinutes, double gameTotal = 240)
    {
        bool ok = Math.Abs(fitTotal - gameTotal) <= 3;
        return $"{fitTotal:0} of {gameTotal:0} minutes" + (ok ? "" : fitTotal > gameTotal ? " (over; the engine scales everyone down)" : " (under; the engine scales everyone up)")
            + (injuredMinutes > 0 ? $" · {injuredMinutes:0} more set for injured players, who won't play" : "");
    }

    [RelayCommand]
    public void AutoRotation()
    {
        if (!Session.Employed) return;   // H52 (run 84)
        var team = Shell.ActiveTeam;
        string before = ChartKey(team.DepthChart);
        team.DepthChart = Suggest(team, Session.Today);
        bool same = ChartKey(team.DepthChart) == before;
        Refresh();
        // Bug list H2: say what happened, and say so when the suggestion was already in place.
        if (Status.Length == 0)
            Status = same ? "Already the assistant's rotation: the same starters and minutes. Nothing changed."
                : "The assistant's rotation is in: his starters and minutes.";
    }

    /// <summary>N1b: a stored (48-minute scale) target as this page shows it: whole minutes of a FIBA game for the nation.</summary>
    private double Shown(double stored) => ForNation ? Math.Round(stored * MinuteScale) : stored;

    /// <summary>N1b: a row's minutes back on the chart's scale; a row still showing what was loaded keeps its exact value.</summary>
    private double Stored(RotationRow r) =>
        !ForNation ? r.Minutes
        : _loadedMinutes.TryGetValue(r.Player.Id, out var v) && Shown(v) == r.Minutes ? v
        : r.Minutes / MinuteScale;

    private static string ChartKey(DepthChart? c) => c == null ? "" :
        string.Join(",", c.Starters) + "|" + string.Join(",", c.MinutesTargets.Where(kv => kv.Value > 0).OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}:{Math.Round(kv.Value)}"));

}
