using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.ViewModels;

/// <summary>One of the deal panel's six areas (1-20), coloured low to high.</summary>
public sealed record AreaChip(string Name, int Value)
{
    private static readonly IBrush High = Drawn.B("#5FD08A"), Good = Drawn.B("#A8D46A"), Fair = Drawn.B("#E2C172"), Low = Drawn.B("#F08A5D");
    public IBrush Bg => Value >= 16 ? High : Value >= 13 ? Good : Value >= 9 ? Fair : Low;
}

/// <summary>
/// Run 365 (`danny-summer-mockup-approved-dec5`): the deal panel as drawn: his six areas, a wage stepper, years 1 to 5, the wages
/// after this deal against the budget and the owner's stretch, and "Will he accept?".
/// </summary>
public sealed partial class TalkViewModel
{
    private static readonly string[] Big = { "Inside", "Rebounding", "Interior D", "Athleticism", "Mid-range", "Three-point" },
        Small = { "Three-point", "Mid-range", "Inside", "Playmaking", "Perimeter D", "Athleticism" };
    private static readonly Color Signed_ = Color.Parse("#5B6475"), Fits = Color.Parse("#5FD08A"), Stretch = Color.Parse("#E0A040"), Over = Color.Parse("#A04040"), Ink = Color.Parse("#E8EBF0");

    /// <summary>What he asks now: his opening ask, or his last counter.</summary>
    private ContractDemand? _askNow;

    [ObservableProperty] private IReadOnlyList<AreaChip> _areas = Array.Empty<AreaChip>();
    [ObservableProperty] private string _sub = "";
    [ObservableProperty] private string _ca = "";
    [ObservableProperty] private string _pa = "";
    [ObservableProperty] private IReadOnlyList<DrawnPill> _yearPicks = Array.Empty<DrawnPill>();
    [ObservableProperty] private string _askLine = "";
    [ObservableProperty] private string _wagesText = "";
    [ObservableProperty] private IBrush _wagesFg = Drawn.Green;
    [ObservableProperty] private IReadOnlyList<BarPart> _wageParts = Array.Empty<BarPart>();
    [ObservableProperty] private IReadOnlyList<BarLine> _wageLines = Array.Empty<BarLine>();
    [ObservableProperty] private double _wageMax = 1;
    [ObservableProperty] private string _wageLegend = "";
    [ObservableProperty] private string _acceptText = "";
    [ObservableProperty] private IBrush _acceptFg = Drawn.Green;
    [ObservableProperty] private double _acceptFill;
    /// <summary>One line at most: why you can't talk, the deal he signed, or what is unusual about his ask.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasNote))] private string _note = "";
    public bool HasNote => Note.Length > 0;

    /// <summary>The stepper's step: a quarter of a million in the NBA, less where wages are small. The box still takes any figure.</summary>
    private decimal BigStep => Session.MySalaryScale >= 0.5 ? 0.25m : 0.01m;
    [RelayCommand] private void WageDown() => Wage = Math.Max(0.01m, (Wage ?? 0) - BigStep);
    [RelayCommand] private void WageUp() => Wage = (Wage ?? 0) + BigStep;

    private void Draw()
    {
        if (Player is not { } p || _shell.Session is not { } s || _askNow is not { } ask)
        {
            Areas = Array.Empty<AreaChip>(); Sub = AskLine = ""; Note = Player == null ? AskText : "";
            return;
        }
        double know = Scouting.Knowledge(s.HumanTeam, p);
        var areas = CollectorCard.AllAreas(p, know).ToDictionary(a => a.Name, a => a.Value);
        Areas = (p.PrimaryPosition is Position.PF or Position.C ? Big : Small).Select(n => new AreaChip(n, areas[n])).ToList();
        Ca = Scouting.Ability(p, know).ToString(); Pa = Scouting.Potential(p, know).ToString();
        s.MyStats.TryGetValue(p.Id, out var st);
        Sub = $"{PosText.Of(p)} · {p.Age(s.Today)}" + (IsRenewal && st != null ? $" · {st.Ppg:F1} pts · {st.Rpg:F1} reb · {st.Mpg:F0} min" : "");
        int years = (int)(Years ?? 0);
        YearPicks = Enumerable.Range(1, 5).Select(n => new DrawnPill(n.ToString(), n == years, new RelayCommand(() => Years = n), Solid: true)).ToList();
        AskLine = $"He asks {Hardwood.Core.Season.Budgets.Wage(ask.Wage)} × {ask.Years}";

        // The owner's rule (GameSession.OwnerAllows): what is signed or kept back, plus this deal, against the budget and his stretch.
        long wage = (long)Math.Round((Wage ?? 0) * 1_000_000m / 10_000m) * 10_000;
        long signed = s.MyCommittedWages + s.MyReservedWages + s.MyRosterFillReserve, budget = s.MySummerBudget, stretch = s.MyStretchFor(p);
        bool allowed = s.OwnerAllows(p, wage) && !s.RenewalUnaffordable(p, wage), fills = allowed && signed + wage > budget + stretch;
        long total = signed + wage, over = total - budget;
        WagesText = !allowed ? (over > 0 ? $"{M(over)} over: the owner says no" : "The owner says no") : fills ? "Fills the roster: always allowed" : over > 0 ? $"{M(total)} · {M(over)} over, the owner stretches" : $"{M(total)} · fits";
        WagesFg = !allowed ? Drawn.Red : over > 0 && !fills ? Drawn.Amber : Drawn.Green;
        WageParts = new BarPart[] { new(signed, Signed_), new(wage, !allowed ? Over : over > 0 && !fills ? Stretch : Fits) };
        WageMax = Math.Max(1, Math.Max(budget + stretch, total) * 1.04);
        WageLines = stretch > 0 ? new BarLine[] { new(budget, Ink), new(budget + stretch, Stretch, 3, true) } : new BarLine[] { new(budget, Ink) };
        long kept = s.MyReservedWages + s.MyRosterFillReserve;
        WageLegend = $"Signed {M(s.MyCommittedWages)}" + (kept > 0 ? $" + {M(kept)} kept back" : "") + $" · budget {M(budget)}" + (stretch > 0 ? $" · the owner can stretch to {M(budget + stretch)}" : "");

        // Read against the ask he has told you, so the bar never gives away how far he would really come down.
        double share = ask.Wage <= 0 ? 1 : wage / (double)ask.Wage;
        bool yearsOk = Math.Abs(years - ask.Years) <= 1;
        bool atAsk = wage >= ask.Wage;
        (AcceptText, AcceptFill, AcceptFg) =
            years < ask.LeastYears ? ($"No: he wants at least {Drawn.Plural(ask.LeastYears, "year")}", 15, Drawn.Red)   // H1043 (run L2)
            : !yearsOk ? ($"No: he wants about {Drawn.Plural(ask.Years, "year")}", 15, Drawn.Red)
            : atAsk ? ("Yes: it's what he asks", 100, Drawn.Green)
            : wage < ask.LeastOffer ? ("No: less than he'd move for", 12, Drawn.Red)
            : share >= 0.9 ? ("Maybe: he may counter", 65, Drawn.Amber)
            : share >= 0.8 ? ("Unlikely: he'll counter", 35, Drawn.Amber)
            : ("Too low: he may walk away", 12, Drawn.Red);

        Note = !CanTalk ? _lead ?? "" : string.Join(" ", new[]
        {
            s.TieNote(p), s.AskingFloorNote(p), s.ReleaseClauseNote(p),   // career ties step 5 (D88 A) first: it lowers the ask
            IsRenewal && p.Morale < 45 ? "He isn't happy here: that pushes his price up." : null,
        }.Where(x => !string.IsNullOrEmpty(x)));
    }
}
