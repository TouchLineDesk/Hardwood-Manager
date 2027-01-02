using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 613: a dial of the Injury balance and the number under it.</summary>
public sealed record BalanceDial(string Name, Impact Value, string Tip);

/// <summary>Run 613: one row of the Injury balance: what it is, where it stands, and its bar under each dial.</summary>
public sealed record BalanceLine(string Icon, string Name, string State, Impact Injuries, Impact TimeOut, Impact Growth, string Tip)
{
    /// <summary>A coach's rating as a bar (0 to 100); −1 for a row without one.</summary>
    public double Rating { get; init; } = -1;
    public IBrush RatingInk { get; init; } = Drawn.Green;
    public bool HasRating => Rating >= 0;
}

/// <summary>
/// Run 613 (`danny-injury-balance-jan2`; Danny: "visual graphics that show how these weights and balance are impacted"): the Injury balance
/// tab. Three dials (injuries, time out, player growth) and, under them, what practice, the strength coach, the physio and the medical center
/// each do to them. Every number is <see cref="StaffEffects.Balance"/>'s, against normal (×1.00). Moving the practice slider is a preview.
/// </summary>
public sealed partial class StaffViewModel
{
    private enum BalanceOf { Today, Week, Preview }
    private BalanceOf _balanceOf;
    private bool _balanceMoving;

    [ObservableProperty] private List<BalanceDial> _balanceDials = new();
    [ObservableProperty] private BalanceLine? _practiceBalance;
    [ObservableProperty] private List<BalanceLine> _staffBalance = new();
    [ObservableProperty] private List<DrawnPill> _balancePills = new();
    [ObservableProperty] private string _balanceNote = "";
    /// <summary>The practice slider, 0 (no practice) to 100 (the hardest week).</summary>
    [ObservableProperty] private double _balanceLoad = PracticeLoad.Normal;
    public bool HasBalance => Session.Employed;
    public bool NoBalance => !HasBalance;
    public bool CanSetBalance => HasBalance && TrainingManual && _balanceOf == BalanceOf.Preview && PreviewLoad != Session.HumanTeam.Training.Intensity;
    public string SetBalanceReason => !TrainingManual ? PlannerLock : _balanceOf == BalanceOf.Preview ? "This is your week already" : "Move the practice slider first";
    private const string SummerTip = "Your week for the new season: nobody practises until the autumn";
    [ObservableProperty] private string _setBalanceTip = "";
    private int PreviewLoad => (int)Math.Round(BalanceLoad);

    partial void OnBalanceLoadChanged(double value)
    {
        if (_balanceMoving) return;
        _balanceOf = BalanceOf.Preview;
        FillBalance();
    }

    private void ShowBalance(BalanceOf of, int load = 0)
    {
        _balanceOf = of;
        if (of == BalanceOf.Preview) { _balanceMoving = true; BalanceLoad = load; _balanceMoving = false; }
        FillBalance();
    }

    /// <summary>The previewed load becomes your week: a ready-made one at that load. The only thing on the tab that changes the game.</summary>
    [RelayCommand]
    private void SetBalanceWeek()
    {
        if (!CanSetBalance) return;
        int load = PreviewLoad;
        _balanceOf = BalanceOf.Week;
        UseReadyWeek(load);
    }

    internal void FillBalance()
    {
        var s = Session; var t = s.HumanTeam; bool college = s.InCollege;
        OnPropertyChanged(nameof(HasBalance)); OnPropertyChanged(nameof(NoBalance));
        if (!HasBalance) { BalanceDials = new(); PracticeBalance = null; StaffBalance = new(); BalancePills = new(); BalanceNote = ""; return; }
        double load = _balanceOf switch { BalanceOf.Today => t.Training.RecentLoad, BalanceOf.Week => t.Training.Intensity, _ => PreviewLoad };
        if (_balanceOf != BalanceOf.Preview) { _balanceMoving = true; BalanceLoad = Math.Round(load); _balanceMoving = false; }
        var b = StaffEffects.Balance(t, college, _balanceOf == BalanceOf.Today ? null : load);

        Impact Inj(double f) => new(f, Wide: college);
        Impact Out(double f) => new(f);
        Impact Grow(double f) => new(f, MoreIsGood: true);
        BalanceDials = new()
        {
            new("INJURIES", Inj(b.Injuries), $"How often your players get hurt, against normal: ×{b.Injuries:0.00}."),
            new("TIME OUT", Out(b.TimeOut), $"How long an injury keeps a man out, against normal: ×{b.TimeOut:0.00}."),
            new("PLAYER GROWTH", Grow(b.Growth), $"What practice does to how fast your players grow: ×{b.Growth:0.00}." + (StaffTrainsHere ? " Your coaches' part is the TRAINING tile on the Overview." : "")),
        };
        BalanceLine Line(string icon, string name, string state, BalancePart p, string tip) => new(icon, name, state, Inj(p.Injuries), Out(p.TimeOut), Grow(p.Growth), tip);
        PracticeBalance = Line("CalendarDays", "Practice", load < 0.5 ? "none" : load < 30 ? "light" : load <= HeavyFrom ? "balanced" : "heavy", b.Practice,
            (_balanceOf == BalanceOf.Today ? $"Practice load of 100: {load:0} over about the last two weeks (injuries), {t.Training.MonthLoad:0} since growth last landed (growth)." : $"Practice load {load:0} of 100.")
            + $" A balanced week is {PracticeLoad.Normal}.");
        BalanceLine Coach(StaffRole role, string icon, BalancePart p)
        {
            string name = Staff.RoleName(role, college);
            if (t.Staff.FirstOrDefault(x => x.Role == role) is not { } man) return Line(icon, name, "empty post", p, "Nobody in the post: the worst case.") with { Rating = 0, RatingInk = Drawn.Red };
            return Line(icon, name, $"{man.KeyAttribute} / 20", p, $"{man.Name}: {StaffCards.KeyName(role)} {man.KeyAttribute} of 20. {man.Style}: {man.StyleText}")
                with { Rating = man.KeyAttribute * 5, RatingInk = Drawn.B(RatingTiers.Bar(man.KeyAttribute)) };
        }
        var rows = new List<BalanceLine> { Coach(StaffRole.StrengthCoach, "Dumbbell", b.Strength), Coach(StaffRole.Physio, "Bandage", b.Physio) };
        if (!college)   // a program has no medical center of its own
        {
            var med = t.Money.Facilities.Medical;
            rows.Add(Line("Activity", "Medical center", med.Edge >= 0.25 ? "better than most" : med.Edge <= -0.25 ? "worse than most" : "league average", b.Medical,
                $"Level {med.Level} of 5; your league's average is {med.Level - med.Edge:0.0}."));
        }
        StaffBalance = rows;
        bool resting = s.Phase == SessionPhase.Offseason || s.MyGamesDone;
        SetBalanceTip = resting ? SummerTip : "Practise at this load from today: a ready-made week takes the place of yours";
        DrawnPill Pill(string label, bool on, Action go, string tip) => new(label, on, new RelayCommand(go), true, tip);
        bool Shows(int at) => _balanceOf == BalanceOf.Preview && PreviewLoad == at;
        BalancePills = new()
        {
            Pill("Today", _balanceOf == BalanceOf.Today, () => ShowBalance(BalanceOf.Today), "The practice your players have really done: about the last two weeks for injuries, the month for growth"),
            Pill("Your week", _balanceOf == BalanceOf.Week, () => ShowBalance(BalanceOf.Week), resting ? SummerTip : "Where the week you have planned takes you, if you keep it up"),
            Pill("Balanced", Shows(PracticeLoad.Normal), () => ShowBalance(BalanceOf.Preview, PracticeLoad.Normal), "A preview: a balanced week, as every other club practises"),
            Pill("Full rest", Shows(0), () => ShowBalance(BalanceOf.Preview, 0), "A preview: no practice at all"),
            Pill("Hardest week", Shows(100), () => ShowBalance(BalanceOf.Preview, 100), "A preview: the hardest week there is"),
        };
        BalanceNote = _balanceOf switch
        {
            BalanceOf.Today when s.Phase == SessionPhase.Offseason => "As last season's practice left it: legs start fresh in the autumn",
            BalanceOf.Today => "Your club today",
            _ when resting => "Your games are over: a new week counts from the autumn",
            BalanceOf.Week => "Your week, if you keep it up",
            _ => "Preview: nothing changes until you set it",
        };
        OnPropertyChanged(nameof(CanSetBalance)); OnPropertyChanged(nameof(SetBalanceReason));
    }
}
