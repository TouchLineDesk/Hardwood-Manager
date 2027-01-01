using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.ViewModels;

/// <summary>
/// Run 378 (Danny, Dec 8): the live game's Tactics tab is the Tactics page: the same steps, questions, buttons and lines
/// (<see cref="PlanRows"/>), in place of the shout buttons, the sliders and the drop-downs. Everything changed here counts
/// from the next possession and for this game only: your own plan comes back when it ends.
/// </summary>
public sealed partial class LiveGameViewModel
{
    private static readonly string[] PlanStepNames = { "Offence", "Defence", "Matchups", "Roles" };
    /// <summary>Offence, Defence, Matchups or Roles, as the page numbers them.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(PlanOffence), nameof(PlanDefence), nameof(PlanMatchups), nameof(PlanRoles), nameof(ShowPlanFine))]
    private int _planStep;
    partial void OnPlanStepChanged(int value) => BuildPlan();
    public bool PlanOffence => PlanStep == TacticsViewModel.OffenceTab;
    public bool PlanDefence => PlanStep == TacticsViewModel.DefenceTab;
    public bool PlanMatchups => PlanStep == TacticsViewModel.MatchupsTab;
    public bool PlanRoles => PlanStep == TacticsViewModel.RolesTab;
    [RelayCommand] private void GoPlan(string step) => PlanStep = Math.Max(0, Array.IndexOf(PlanStepNames, step));

    public ObservableCollection<ChoiceRow> LiveRows { get; } = new();
    public ObservableCollection<ChoiceRow> LiveFineRows { get; } = new();
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowPlanFine), nameof(PlanFineText))] private bool _planFineOpen;
    public bool ShowPlanFine => PlanOffence && PlanFineOpen;
    private int PlanFineChanged => TacticsViewModel.PlayMap.Count(m => (m.Lever is { } l ? Us.Tactic.Lever(l) : Us.Tactic.PickAndRollStep) != 0);
    public string PlanFineText => (PlanFineOpen ? "Hide fine-tuning" : "Fine-tune the plays") + (PlanFineChanged is var n and > 0 ? $" · {n} changed" : " (optional)");
    [RelayCommand] private void TogglePlanFine() { PlanFineOpen = !PlanFineOpen; BuildPlan(); }

    // ---- what you had before the tip ----
    private sealed record PlanBefore(OwnSetup Own, int Threes, int Glass, int Stars, bool Press, Dictionary<int, Role> Roles);
    private PlanBefore? _before;
    private readonly HashSet<string> _changed = new();
    private void KeepPlan()
    {
        var t = Us.Tactic;
        _tipPlan = TacticPreset.From(t, "Your plan before the tip");
        _before = new(OwnSetup.Of(t), t.ThreePointEmphasis, t.CrashGlass, t.StarUsage, t.FullCourtPress, new(t.Roles));
        _changed.Clear();
    }

    /// <summary>The game is over: whatever you changed here goes back. (The matchups have their own way back, <see cref="RestoreMatchups"/>.)</summary>
    private void RestorePlan()
    {
        if (_before is not { } b) return;
        var t = Us.Tactic;
        foreach (var x in _changed)
            switch (x)
            {
                case "system": t.System = b.Own.System; break;
                case "scheme": t.Scheme = b.Own.Scheme; break;
                case "pace": t.Pace = b.Own.Pace; break;
                case "threes": t.ThreePointEmphasis = b.Threes; break;
                case "glass": t.CrashGlass = b.Glass; break;
                case "stars": t.StarUsage = b.Stars; break;
                case "pressure": t.DefensiveAggression = b.Own.DefensiveAggression; break;
                case "double": t.DoubleStar = b.Own.DoubleStar; break;
                case "press": t.FullCourtPress = b.Press; break;
                case "levers": t.Levers = b.Own.Levers?.Clone(); break;
                case "roles": t.Roles = new(b.Roles); break;
            }
        _changed.Clear();
    }

    private void Change(string what, string said, Action<Tactic> set, bool follow = true)
    {
        if (Complete || Watching) return;
        _changed.Add(what);
        if (what is "system" or "scheme") { DropTip(); _planAt = _possIndex; }   // run 545: his line lets it play
        DropShoutsOn(what);
        set(Us.Tactic);
        // Run 543: what has happened since, wherever the change was made.
        if (follow && what == "system") Track("offence", Systems.Name(Us.Tactic.System)); else if (follow && what == "scheme") Track("defence", Systems.Name(Us.Tactic.Scheme));
        bool late = (UsHome ? _clutchHome : _clutchAway) && what is not ("roles" or "levers");   // the late-game plan has its own
        Status = $"{said}. {(late ? "Counts when your main plan comes back" : "From the next possession")}, this game only.";
        foreach (var n in new[] { nameof(Pace), nameof(PaceOffset), nameof(ThreeEmphasis), nameof(CrashGlass), nameof(Aggression), nameof(StarUsage), nameof(DoubleStar), nameof(FullCourtPress), nameof(OffenseChoice), nameof(DefenseChoice) }) OnPropertyChanged(n);
        NotifyRail(); UpdateBenchRow(); TickShouts();
    }

    /// <summary>The matchups you want tonight, their men on the bench included. What the engine gets
    /// (<see cref="SettleMatchups"/>) is these with the five on the floor paired one to one.</summary>
    private Dictionary<int, int>? _wanted;
    private string _floorKey = "";

    /// <summary>After a sub: a defender you put on a starter and on his replacement never has both, and a starter who comes
    /// back gets the man you gave him.</summary>
    private void SettleMatchups(bool force = false)
    {
        if (_wanted == null || Complete) return;
        var (us, them, star) = Floor();
        string key = string.Join(",", us.Concat(them).Select(p => p.Id));
        if (key == _floorKey && !force) return;
        _floorKey = key;
        var m = new Dictionary<int, int>(_wanted);
        foreach (var kv in FloorPairing(new Tactic { Matchups = _wanted, StarStopperId = Us.Tactic.StarStopperId }, us, them, star)) m[kv.Key] = kv.Value.Id;
        Us.Tactic.Matchups = m;
    }

    /// <summary>Puts <paramref name="d"/> on <paramref name="them"/> and gives his man to whoever had him.</summary>
    private bool GuardWith(Player them, Player d)
    {
        if (Complete || Watching) return false;
        var (us, theirs, star) = Floor();
        if (!us.Contains(d) || !theirs.Contains(them)) { Status = "Too late: somebody has gone off."; BuildPlan(); return false; }
        var t = Us.Tactic;
        var map = FloorPairing(t, us, theirs, star);
        var had = map.First(kv => kv.Value.Id == d.Id).Key;
        (map[had], map[them.Id]) = (map[them.Id], d);
        _ownMatchups ??= (t.Matchups is { } own ? new Dictionary<int, int>(own) : null, t.StarStopperId);
        _wanted ??= t.Matchups is { } now ? new Dictionary<int, int>(now) : new Dictionary<int, int>();
        foreach (var kv in map) _wanted[kv.Key] = kv.Value.Id;
        // The engine asks the stopper first, so moving him off their best scorer makes the new man the stopper. A stopper on
        // the bench, or none at all, stays as it is: the matchups say enough.
        if (star != null && t.StarStopperId is { } sid && us.Any(p => p.Id == sid) && map[star.Id].Id != sid) t.StarStopperId = _liveStopper = map[star.Id].Id;
        SettleMatchups(force: true);
        Call = null;
        Status = $"{Nm(d)} takes {Nm(them)}. From the next possession, this game only.";
        Log.Insert(0, $"{ClockNow}  >> {Hardwood.Core.Presentation.ClubNames.Call(Us, Them)}: {Nm(d)} switches onto {Nm(them)}");
        if (IsPlays) UpdatePlays();
        NotifyRail();
        return true;
    }

    private readonly HashSet<int> _openRoles = new();

    /// <summary>The open step's rows. Only a row that changed is replaced, so a possession ending never takes a button from under the mouse.</summary>
    private void BuildPlan()
    {
        if (!IsCalls || _live == null) return;
        var t = Us.Tactic;
        bool can = !Complete, college = CollegeGameNow;
        Choice B(string label, bool on, Action pick, string tip = "", double stars = -1, string sub = "", Color? color = null) => new(label, on, pick, tip, stars, sub, color, can, "The game is over");
        var rows = new List<ChoiceRow>(); var fine = new List<ChoiceRow>();
        // Run 543: the ten in the picture. The engine is a trip ahead, and its subs showed here before they came on.
        var (us, them) = (FiveShown(UsHome).ToList(), FiveShown(!UsHome).ToList());
        var star = them.Count > 0 ? TheirStar(them) : null;
        var theirs = Them.Tactic;
        if (PlanOffence)
        {
            var rot = CoachAi.Rotation(Us, Session.Today);
            rows.Add(PlanRows.System(B, Enum.GetValues<OffensiveSystem>().Select(s => PlanRows.Option(s, rot, FitLevel.Between(Us, Them, college), Tactics.Matchup(s, theirs.Scheme))).ToList(), t.System,
                o => Change("system", o.Name, x => x.System = o.System!.Value), Them.Abbreviation));
            rows.Add(PlanRows.Pace(B, t.Pace, PaceNormal, v => Change("pace", "Pace: " + Paces.Word(v, PaceNormal), x => x.Pace = v), TacticsGuide.SliderLine(TacticsGuide.Slider.Pace, t.Pace, t.System, college, t.FullCourtPress, PaceNormal)));
            rows.Add(PlanRows.Threes(B, t.ThreePointEmphasis, v => Change("threes", "Threes: " + Hardwood.Core.Presentation.RailWords.Threes(v), x => x.ThreePointEmphasis = v)));
            rows.Add(PlanRows.Stars(B, t.StarUsage, v => Change("stars", "Shots: " + Hardwood.Core.Presentation.RailWords.Stars(v), x => x.StarUsage = v)));
            rows.Add(PlanRows.Glass(B, t.CrashGlass, v => Change("glass", "After a miss: " + Hardwood.Core.Presentation.RailWords.Glass(v), x => x.CrashGlass = v)));
            if (PlanFineOpen)
                foreach (var m in TacticsViewModel.PlayMap)
                    fine.Add(PlanRows.Play(B, m.Name, "", m.Lever is { } l ? t.Lever(l) : t.PickAndRollStep, m.Tip,
                        v => Change("levers", $"{m.Name}: {(v < 0 ? "less" : v > 0 ? "more" : "normal")}", x => { if (m.Lever is { } p) x.SetLever(p, v); else x.SetPickAndRoll(v); })));
        }
        else if (PlanDefence)
        {
            var rot = CoachAi.Rotation(Us, Session.Today);
            rows.Add(PlanRows.Scheme(B, Tactics.Schemes(college).Select(d => PlanRows.Option(d, rot, FitLevel.Between(Us, Them, college), -Tactics.Matchup(theirs.System, d))).ToList(), t.Scheme,
                o => Change("scheme", o.Name, x => x.Scheme = o.Scheme!.Value), Them.Abbreviation));
            rows.Add(PlanRows.Pressure(B, t.DefensiveAggression, v => Change("pressure", "Pressure: " + Hardwood.Core.Presentation.RailWords.Pressure(v), x => x.DefensiveAggression = v), college));
            rows.Add(PlanRows.Double(B, t.DoubleStar, v => Change("double", v ? "Double-team on" : "Double-team off", x => x.DoubleStar = v), star));
            if (college) rows.Add(PlanRows.Press(B, t.FullCourtPress, v => Change("press", v ? "Press on" : "Press off", x => x.FullCourtPress = v), "After every basket."));
        }
        else if (PlanMatchups)
        {
            if (us.Count == 5 && them.Count == 5)
            {
                var map = FloorPairing(t, us, them, star);
                var five = us.OrderBy(p => p.PrimaryPosition).ThenBy(p => p.Id).ToList();
                foreach (var th in them.OrderBy(p => p.PrimaryPosition).ThenBy(p => p.Id)) rows.Add(PlanRows.Guard(B, th, th == star, five, map[th.Id], d => GuardWith(th, d), Us.Roster));
            }
        }
        else
            foreach (var p in us.OrderBy(p => p.PrimaryPosition).ThenBy(p => p.Id))
            {
                var all = PlanRows.RoleChoices(p);
                rows.Add(PlanRows.Role(B, p, all, all.First(c => c.Role == t.RoleOf(p)), _openRoles.Contains(p.Id),
                    c => Change("roles", $"{Nm(p)}: {c.Name}", x => { if (c.Role == Roles.Best(p)) x.Roles.Remove(p.Id); else x.Roles[p.Id] = c.Role; }),
                    () => { if (!_openRoles.Add(p.Id)) _openRoles.Remove(p.Id); BuildPlan(); }, p.PrimaryPosition.ToString()));
            }
        Show(LiveRows, rows); Show(LiveFineRows, fine);
        OnPropertyChanged(nameof(PlanFineText));
    }

    private static string Key(ChoiceRow r) => $"{r.Player?.Id}{r.Ask}{r.Sub}{r.Line}" + string.Join(",", r.Choices.Select(c => $"{c.Label}{c.On}{c.Sub}{c.Enabled}{Math.Round(c.Stars * 2)}"));
    private static void Show(ObservableCollection<ChoiceRow> now, List<ChoiceRow> next)
    {
        while (now.Count > next.Count) now.RemoveAt(now.Count - 1);
        for (int i = 0; i < next.Count; i++)
            if (i >= now.Count) now.Add(next[i]);
            else if (Key(now[i]) != Key(next[i])) now[i] = next[i];
    }
}
