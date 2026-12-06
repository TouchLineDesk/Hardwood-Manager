using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.ViewModels;

/// <summary>One rating on a staff card (run 66): a label, the 1–20 value as a bar, and whether it's the role's key.</summary>
public sealed record StaffBar(string Label, int Value, bool IsKey, Avalonia.Media.IBrush Brush, string Tip)
{
    public Avalonia.Media.FontWeight Weight => IsKey ? Avalonia.Media.FontWeight.Bold : Avalonia.Media.FontWeight.Normal;
}

/// <summary>Staff F2 (run 310): one rating cell in the Staff search table: the number on its band's colour (15+ green,
/// 8–14 blue, 7 and under red), bold when it's the role's key rating.</summary>
public sealed record StaffCell(int Value, bool IsKey, Avalonia.Media.IBrush Brush, string Tip)
{
    public Avalonia.Media.FontWeight Weight => IsKey ? Avalonia.Media.FontWeight.Bold : Avalonia.Media.FontWeight.Normal;
    /// <summary>The key rating's cell wears a white outline, so the column that matters for his role stands out.</summary>
    public Avalonia.Thickness Outline => IsKey ? new(1.5) : new(0);
}

public sealed partial class StaffRow : ObservableObject
{
    public required Staff Staff { get; init; }
    public bool College { get; init; }
    public string Role => Staff.RoleName(Staff.Role, College);
    public string Name => Staff.Name;
    public int Age { get; init; }
    public int Key => Staff.KeyAttribute;
    public int Coaching => Staff.Coaching;
    public int Development => Staff.Development;
    public int Fitness => Staff.Fitness;
    public int Medical => Staff.Medical;
    public int Scouting => Staff.Scouting;
    /// <summary>What he'd cost you (market staff abroad are paid on your league's scale when hired).</summary>
    public long Pay { get; init; } = -1;
    public string Salary => (Pay >= 0 ? Pay : Staff.Salary) is var v && v >= 1_000_000 ? $"${v / 1e6:F2}M" : $"${v / 1e3:F0}K";
    public string Contract => Staff.ContractYears > 1 ? $"{Staff.ContractYears} yr" : "final yr";
    /// <summary>His way of working (roadmap 12): one of two styles per role, each with an effect.</summary>
    public string Style => Staff.Style;
    public string StyleText => Staff.StyleText;

    // ---- Run 66 (review #13 rank 5, Danny's #464): the staff card. ----
    /// <summary>The card is lit when he's the one picked.</summary>
    [ObservableProperty] private bool _picked;
    /// <summary>On the market: is he better than the man you have in the role? "" on your own staff.</summary>
    public string Compare { get; init; } = "";
    public Avalonia.Media.IBrush CompareBrush { get; init; } = StaffCards.Neutral;
    public string CompareTip { get; init; } = "";
    public bool HasCompare => Compare.Length > 0;
    public Avalonia.Media.IBrush RoleBrush => StaffCards.RoleBrush(Staff.Role);
    public Avalonia.Media.IBrush KeyBrush => StaffCards.BandBrush(Key);
    public string KeyLabel => StaffCards.KeyName(Staff.Role);
    public string AgeLine => $"Age {Age} · {Style}";
    /// <summary>Run 350 (danny-assistant-decides-dec5): an assistant coach's card says how well he runs your tactics when you
    /// let him decide (his Coaching rating sets how often he gets a call wrong, <see cref="Hardwood.Core.Engine.CoachAi.MissChance"/>).</summary>
    public bool HasTacticsRead => Staff.Role == StaffRole.AssistantCoach;
    public string TacticsChip => $"Tactics: {Hardwood.Core.Engine.CoachAi.CoachingWord(Staff.Coaching)}";
    public string TacticsTip => $"Runs your tactics when you let him: Coaching {Staff.Coaching} = {Hardwood.Core.Engine.CoachAi.CoachingWord(Staff.Coaching)}. "
        + (Hardwood.Core.Engine.CoachAi.MissChance(Staff.Coaching) is var p && p > 0
            ? $"Each call (reading their plan, the system, the scheme, the stopper, the double) goes wrong {p * 100:0}% of the time."
            : "He makes the best call every time.");
    /// <summary>W4 (run 243): a former player's playing past ("Former player · 9 seasons"), or "".</summary>
    public string Past { get; init; } = "";
    public string PastTip { get; init; } = "";
    public bool HasPast => Past.Length > 0;
    /// <summary>Run 286 (S1, Danny: "what does the staff member do?"): his job in plain words, and what his ratings change.</summary>
    public string Job { get; init; } = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(JobTip))] private string _impact = "";
    public bool HasJob => Job.Length > 0;
    /// <summary>Staff F3 (run 311, `danny-staff-keep-going-dec3`): what his rating changes as one short chip ("Injury risk ×0.92 ·
    /// empty ×1.06"); his job and the sentence behind the number are its tooltip.</summary>
    [ObservableProperty] private string _impactChip = "";
    public string JobTip => Job.Length == 0 ? Impact : $"{Job}\n\n{Impact}";
    /// <summary>The five ratings as bars, the role's own first and in bold.</summary>
    public List<StaffBar> Bars => StaffCards.Bars(Staff);
    // ---- Staff F2 (run 310): the Staff search table's coloured cells and the shortlist star. ----
    public StaffCell CoaCell => StaffCards.Cell(Staff, StaffRole.AssistantCoach);
    public StaffCell DevCell => StaffCards.Cell(Staff, StaffRole.DevelopmentCoach);
    public StaffCell FitCell => StaffCards.Cell(Staff, StaffRole.StrengthCoach);
    public StaffCell MedCell => StaffCards.Cell(Staff, StaffRole.Physio);
    public StaffCell ScoCell => StaffCards.Cell(Staff, StaffRole.Scout);
    /// <summary>On your staff shortlist (saved with the career).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Star), nameof(StarTip))] private bool _shortlisted;
    public string Star => Shortlisted ? "★" : "☆";
    public string StarTip => Shortlisted ? "On your shortlist: press to remove him" : "Add him to your shortlist";
    /// <summary>What he'd cost a season, for sorting the Asks column by money rather than by text.</summary>
    public long PayValue => Pay >= 0 ? Pay : Staff.Salary;
    /// <summary>The "vs yours" pill's key-rating gap, for sorting (a vacancy sorts first).</summary>
    public int CompareValue { get; init; }
    /// <summary>A former player's tag in the table; his playing past is its tooltip.</summary>
    public string PastTag => HasPast ? "Ex-player" : "";
    /// <summary>The Staff search table's short role word (the full title is its tooltip), so names keep their room.</summary>
    public string RoleShort => StaffCards.ShortRole(Staff.Role, College);
    public string PastTagTip => HasPast ? $"{Past}. {PastTip}" : "";
    /// <summary>Your staff: years left, amber in his final year. The market: what he'd ask a season.</summary>
    public string ContractChip => Pay >= 0 ? $"Asks {Salary} a season" : Staff.ContractYears > 1 ? $"{Staff.ContractYears} yrs left · {Salary}" : $"Final year · {Salary}";
    public Avalonia.Media.IBrush ContractBrush => Pay < 0 && Staff.ContractYears <= 1 ? StandingRow.PlayInBrush : StaffCards.Neutral;
    public string ContractTip => Pay >= 0 ? "His salary a season if you hire him (staff pay isn't counted against the cap)"
        : Staff.ContractYears > 1 ? "Years left on his deal and his salary a season" : "His deal ends this summer: pick him and press Extend, or he leaves";
}

/// <summary>Run 66: the colours and bars shared by the staff cards.</summary>
public static class StaffCards
{
    public static readonly Avalonia.Media.IBrush Neutral = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#2A3440"));
    private static readonly Avalonia.Media.IBrush Other = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#5A6573"));
    private static readonly Avalonia.Media.IBrush Mid = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#2F6FB3"));
    private static readonly Dictionary<StaffRole, Avalonia.Media.IBrush> Roles = new()
    {
        [StaffRole.AssistantCoach] = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#7A4FB3")),
        [StaffRole.DevelopmentCoach] = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#2E8B57")),
        [StaffRole.StrengthCoach] = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#B7642A")),
        [StaffRole.Physio] = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#B23A5A")),
        [StaffRole.Scout] = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#2F7F9F")),
    };

    public static Avalonia.Media.IBrush RoleBrush(StaffRole r) => Roles[r];

    /// <summary>Staff F2 (run 310): one word per role for the table's pill (FM's short job names).</summary>
    public static string ShortRole(StaffRole r, bool college) => r switch
    {
        StaffRole.AssistantCoach => "Assistant",
        StaffRole.DevelopmentCoach => "Development",
        StaffRole.StrengthCoach => "Strength",
        StaffRole.Physio => college ? "Trainer" : "Physio",
        _ => college ? "Recruiting" : "Scout",
    };

    /// <summary>Staff F2 (run 310): one rating as a table cell, in its band's colour.</summary>
    public static StaffCell Cell(Staff s, StaffRole column)
    {
        var o = Order.First(x => x.Role == column);
        int v = Value(s, column); bool key = s.Role == column;
        return new StaffCell(v, key, BandBrush(v), $"{o.Tip}. {v} of 20" + (key ? " (his role's key rating)" : ""));
    }

    /// <summary>15+ green, 8–14 blue, 7 and under red: the same bands the coach chips use.</summary>
    public static Avalonia.Media.IBrush BandBrush(int v) => v >= 15 ? StandingRow.PlayoffBrush : v <= 7 ? StandingRow.RelegationBrush : Mid;

    public static string KeyName(StaffRole r) => r switch
    {
        StaffRole.AssistantCoach => "Coaching",
        StaffRole.DevelopmentCoach => "Development",
        StaffRole.StrengthCoach => "Fitness",
        StaffRole.Physio => "Medical",
        _ => "Scouting",
    };

    private static readonly (StaffRole Role, string Label, string Tip)[] Order =
    {
        (StaffRole.AssistantCoach, "Coa", "Coaching: tactics and in-game work; also feeds development"),
        (StaffRole.DevelopmentCoach, "Dev", "Development: teaching young players, the main driver of growth"),
        (StaffRole.StrengthCoach, "Fit", "Fitness: lowers injury risk and slows physical decline"),
        (StaffRole.Physio, "Med", "Medical: shortens injuries"),
        (StaffRole.Scout, "Sco", "Scouting: how much of other players' ratings you can see"),
    };

    private static int Value(Staff s, StaffRole r) => r switch
    {
        StaffRole.AssistantCoach => s.Coaching,
        StaffRole.DevelopmentCoach => s.Development,
        StaffRole.StrengthCoach => s.Fitness,
        StaffRole.Physio => s.Medical,
        _ => s.Scouting,
    };

    /// <summary>The five ratings, the role's key one first (in its band colour) and the rest in grey.</summary>
    public static List<StaffBar> Bars(Staff s) =>
        Order.OrderBy(o => o.Role == s.Role ? 0 : 1)
             .Select(o => { int v = Value(s, o.Role); bool key = o.Role == s.Role; return new StaffBar(o.Label, v, key, key ? BandBrush(v) : Other, $"{o.Tip}. {v} of 20" + (key ? " (his role's key rating)" : "")); })
             .ToList();
}

/// <summary>Run 66: a role with nobody in it, as a card that sends you to the market for one.</summary>
public sealed record VacantRole(StaffRole Role, string Text, bool College = false)
{
    public string Name => Staff.RoleName(Role, College);
    public Avalonia.Media.IBrush RoleBrush => StaffCards.RoleBrush(Role);
}

public sealed partial class FocusRow : ObservableObject
{
    public required Player Player { get; init; }
    public StaffViewModel Owner { get; init; } = null!;
    public string Name => Player.Name;
    public string Pos => Player.PrimaryPosition.ToString();
    public int Age { get; init; }
    /// <summary>CP3 (run 132): a college player's potential (exact since run 289).</summary>
    public string? PaText { get; init; }
    public string Ability => $"{Player.CurrentAbility} / {PaText ?? Player.PotentialAbility.ToString()}";
    /// <summary>Where this summer's development is heading at his minutes, and your staff's share of it (roadmap 12).</summary>
    public string Projected { get; init; } = "";
    public string FromStaff { get; init; } = "";
    [ObservableProperty] private string _focus = "Balanced";
    partial void OnFocusChanged(string value) => Owner.FocusChanged(this);
}

public sealed partial class StaffViewModel : PageViewModel
{
    public override string Title => "Staff & Training";
    public ObservableCollection<StaffRow> Ours { get; } = new();
    public ObservableCollection<StaffRow> Market { get; } = new();
    public ObservableCollection<FocusRow> Players { get; } = new();
    /// <summary>K14 (run 133): the role names follow the career (a college staff has an athletic trainer and a recruiting coordinator).</summary>
    public string[] RoleFilters => new[] { "All roles" }.Concat(Enum.GetValues<StaffRole>().Select(r => Staff.RoleName(r, Session.CollegeWords))).ToArray();
    public string[] FocusOptions { get; } = { "Balanced", "Shooting", "Playmaking", "Defense", "Mental", "Physical" };
    [ObservableProperty] private string _roleFilter = "All roles";
    // Run 66 (review #13 rank 5): cards first, the tables one click away; roles as chips with counts.
    // Staff F2 (run 310): the view picker is Your staff's only; Staff search is always FM's one table.
    public string[] Views { get; } = { "Cards", "Full table" };
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowCards), nameof(ShowTable))] private string _view = "Cards";
    public bool ShowCards => View == "Cards";
    public bool ShowTable => !ShowCards;
    public ObservableCollection<VacantRole> Vacant { get; } = new();
    [ObservableProperty] private List<FilterChip> _roleChips = new();
    /// <summary>Staff F2 (run 310): what the table shows when it's empty ("" when it isn't).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasEmptyNote))] private string _emptyNote = "";
    public bool HasEmptyNote => EmptyNote.Length > 0;
    /// <summary>Staff F2 (run 310): FM's strip over Staff search: posts filled, staff payroll, people found, the shortlist.</summary>
    [ObservableProperty] private List<Hardwood.Desktop.Controls.Chip> _searchChips = new();
    /// <summary>Staff F2 (run 310): only the men you starred.</summary>
    [ObservableProperty] private bool _shortlistOnly;
    [ObservableProperty] private string _shortlistLabel = "★ Shortlist 0";
    partial void OnShortlistOnlyChanged(bool value) => FillMarket();
    [ObservableProperty] private StaffRow? _selectedOurs;
    [ObservableProperty] private StaffRow? _selectedMarket;
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private string _effects = "";
    /// <summary>Roadmap 1: what your staff do for you, as stat chips (the same numbers the Effects line used to list).</summary>
    [ObservableProperty] private List<Hardwood.Desktop.Controls.Chip> _chips = new();
    public Avalonia.Media.Color Accent => ThemeService.AccentFor(Session.HumanTeam);
    [ObservableProperty] private double _intensity;
    // Interviews and delegation (roadmap 12).
    [ObservableProperty] private string _interview = "";
    [ObservableProperty] private bool _canHire;
    [ObservableProperty] private bool _delegateTraining;
    [ObservableProperty] private bool _delegateRecruiting;
    /// <summary>A pro club in a real career has no senior recruiting to delegate (D48 B): the draft replaces it.</summary>
    public bool ShowDelegateRecruiting => Session.InCollege || Session.SeniorRecruiting;
    public string DelegateRecruitingText => Session.TrailOpen ? "Assistant recruits high-schoolers with the hours you leave unused (offers included)" : "Head scout courts college seniors (spends the recruiting points; offers stay with you)";
    [ObservableProperty] private bool _delegateTactics;
    [ObservableProperty] private string _delegationNote = "";
    [ObservableProperty] private bool _delegateMedia;
    partial void OnDelegateMediaChanged(bool value) { if (_loading) return; Session.Delegated.Media = value; Session.SaveNow(); FillDelegationNote(); }
    // K46 (run 229): the end-of-summer signings and staff hiring are yours unless you switch them on (Danny, Nov 27).
    [ObservableProperty] private bool _delegateSignings;
    [ObservableProperty] private bool _delegateStaffHiring;
    /// <summary>College programs don't sign pros (C2), so the summer duties are for club careers only.</summary>
    public bool ShowSummerDuties => !Session.InCollege;
    partial void OnDelegateSigningsChanged(bool value) { if (_loading) return; Session.Delegated.Signings = value; Session.SaveNow(); FillDelegationNote(); }
    partial void OnDelegateStaffHiringChanged(bool value) { if (_loading) return; Session.Delegated.StaffHiring = value; Session.SaveNow(); FillDelegationNote(); }
    // Staff part 2: extending your staff, and you as a coach.
    [ObservableProperty] private string _renewal = "";
    [ObservableProperty] private string _renewalTip = "";
    [ObservableProperty] private string _coachLine = "";
    [ObservableProperty] private bool _canExtend;
    [ObservableProperty] private List<Hardwood.Desktop.Controls.Chip> _coachChips = new();
    [ObservableProperty] private string _coachNote = "";
    [ObservableProperty] private List<Hardwood.Desktop.Controls.Chip> _developmentChips = new();
    /// <summary>Run 286: outside the NBA and college, what training does and doesn't change here (empty where it all counts).</summary>
    public string TrainingNote => StaffTrainsHere ? "" : "In this league every club grows at the league's standard plus its practice facility: focus and your staff's training ratings don't change growth here yet. Intensity still changes the injury risk.";
    public bool HasTrainingNote => TrainingNote.Length > 0;
    /// <summary>Run 313: the note is an amber pill ("Growth: league standard"); its sentence is the tooltip.</summary>
    public string TrainingNotePill => StaffTrainsHere ? "" : "Growth: league standard · intensity: injuries only";
    /// <summary>Run 313: the intensity panel shows the word ("Light", "Normal", "Hard"); what it does is the tooltip.</summary>
    public string IntensityWord => $"{(int)Intensity} · {Describe((int)Intensity).Split(':')[0]}";   // review: the word from the same value
    public string IntensityTip => $"{IntensityText}. {IntensityHelp}";
    partial void OnIntensityTextChanged(string value) { OnPropertyChanged(nameof(IntensityWord)); OnPropertyChanged(nameof(IntensityTip)); }
    /// <summary>Run 313: the Individual tab's explanation, one point per line behind its "?".</summary>
    public string[] FocusHelpLines => FocusHelp.Split(new[] { ". ", "; " }, StringSplitOptions.RemoveEmptyEntries)
        .Select(x => char.ToUpperInvariant(x[0]) + x[1..].TrimEnd('.') + ".").ToArray();   // review: each point starts a line
    /// <summary>Review (run 286): the Training tab's own words follow where training counts.</summary>
    public string IntensityHelp => StaffTrainsHere ? "Harder training grows players faster and wears them down; your strength coach decides how much it costs."
        : "Harder training wears players down; your strength coach decides how much it costs. In this league it doesn't change growth.";
    public string FocusHelp => Session.InCollege
        // Run 287: college growth follows each player's path (CollegeWorld); a focus doesn't steer it, so don't say it does.
        ? "Projected is where this summer's development is heading at his minutes (before luck); Staff is your program's share of it (your staff, facility and Development rating) against an average program. Focus is kept, but in college a player's growth follows his own path: what he works on doesn't steer it."
        : StaffTrainsHere
        ? ("Pick what each player works on. Focus tilts skill growth toward one area; young players with headroom benefit most. Projected is where this summer's development is heading at his minutes (before luck); Staff is your staff's share of it against average training." + WeekLeanNote)
        : "Projected is where this summer's development is heading at his minutes (before luck), at this league's standard; the Staff column is your practice facility's share of it. Focus is kept for when it counts.";
    public bool TrainingManual => !DelegateTraining;
    partial void OnSelectedMarketChanged(StaffRow? value)
    {
        CanHire = false;
        // Run 66: picking a card says what's next (the bug finder saw a pick change nothing but the card's border).
        // Run 310: a short line, no sentence (the Interview button's tooltip says what it does).
        Interview = value == null ? "" : $"{value.Name} · {value.Role} › Interview";
    }
    partial void OnSelectedMarketChanged(StaffRow? oldValue, StaffRow? newValue) { if (oldValue != null) oldValue.Picked = false; if (newValue != null) newValue.Picked = true; }
    partial void OnSelectedOursChanged(StaffRow? oldValue, StaffRow? newValue) { if (oldValue != null) oldValue.Picked = false; if (newValue != null) newValue.Picked = true; }
    partial void OnDelegateTrainingChanged(bool value)
    {
        OnPropertyChanged(nameof(TrainingManual));
        if (_loading) return;
        Session.Delegated.Training = value;
        if (value) { Session.DelegateTrainingNow(); Refresh(); }
        Session.SaveNow();
        FillDelegationNote();   // run 286: Responsibilities and the note follow the switch both ways
    }
    partial void OnDelegateRecruitingChanged(bool value) { if (_loading) return; Session.Delegated.Recruiting = value; Session.SaveNow(); FillDelegationNote(); }
    partial void OnDelegateTacticsChanged(bool value) { if (_loading || !Session.Employed) return; Session.HumanTeam.Tactic.Auto = value; Session.SaveNow(); FillDelegationNote(); }
    [ObservableProperty] private string _intensityText = "";
    private bool _loading;

    public StaffViewModel(MainViewModel shell) : base(shell) { }

    partial void OnRoleFilterChanged(string value) => FillMarket();
    partial void OnIntensityChanged(double value)
    {
        OnPropertyChanged(nameof(IntensityWord));   // run 313
        if (_loading || !Session.Employed) return;   // H52 (run 84)
        Session.HumanTeam.Training.SetIntensity((int)value);   // run 287 (S2): the calendar goes back to the ready week
        IntensityText = Describe((int)value);
        UpdateEffects();
        foreach (var r in Ours) SetImpact(r);   // review: the cards' numbers move with the slider
        FillWeek();
        Session.SaveNow();
    }

    // Review (run 313): outside the NBA and college intensity doesn't change growth, so its words don't say it does.
    private string Describe(int i) => i < 30 ? (StaffTrainsHere ? "Light: fewer injuries, slower growth" : "Light: fewer injuries")
        : i > 70 ? (StaffTrainsHere ? "Hard: faster growth, more injuries" : "Hard: more injuries") : "Normal";

    public override void Refresh()
    {
        _loading = true;
        var s = Session; var team = s.HumanTeam;
        var keepOurs = SelectedOurs?.Staff;
        Ours.Clear(); Vacant.Clear();
        foreach (var role in Enum.GetValues<StaffRole>())
        {
            var st = team.Staff.FirstOrDefault(x => x.Role == role);
            if (st != null) Ours.Add(WithPast(new StaffRow { Staff = st, Age = st.Age(s.Today), College = s.CollegeWords, Job = JobOf(role, s.CollegeWords, StaffTrainsHere), Impact = ImpactOf(st), ImpactChip = ImpactChipOf(st) }));
            else Vacant.Add(new VacantRole(role, VacancyText(role), Session.CollegeWords));
        }
        if (keepOurs != null && Ours.FirstOrDefault(r => r.Staff == keepOurs) is { } again) { again.Picked = true; SelectedOurs = again; }
        else if (SelectedOurs != null) SelectedOurs = null;   // he was released or left: nothing picked, no stale renewal line
        FillMarket();
        Players.Clear();
        double staffTotal = 0; (Player p, double c)? riser = null;
        foreach (var p in team.Roster.OrderByDescending(p => p.PotentialAbility - p.CurrentAbility).ThenByDescending(p => p.CurrentAbility))
        {
            var (change, fromStaff) = s.Projection(p);
            staffTotal += fromStaff;
            if (riser == null || change > riser.Value.c) riser = (p, change);
            Players.Add(new FocusRow
            {
                PaText = s.CollegePotentialOf(p)?.ToString(),
                Player = p, Owner = this, Age = p.Age(s.Today), Focus = team.Training.Focus.TryGetValue(p.Id, out var f) ? f.ToString() : "Balanced",
                Projected = Math.Abs(change) < 0.5 ? "steady" : $"{change:+0;-0} CA", FromStaff = Math.Abs(fromStaff) < 0.05 ? "-" : $"{fromStaff:+0.0;-0.0}",
            });
        }
        int growing = Players.Count(r => r.Projected.StartsWith("+"));
        DevelopmentChips = new()
        {
            s.InCollege
                // CP2 (run 131): in college the program's standing counts too, and growth is against an average program.
                ? new("Your program adds", $"{Math.Round(staffTotal, 1) + 0.0:+0.0;-0.0} CA", "this summer", staffTotal >= 1 ? "good" : staffTotal < 0 ? "bad" : "",
                    "Across the roster this summer: your staff, facility and Development rating, against an average program.")
                : StaffTrainsHere ? new("Your staff add", $"{Math.Round(staffTotal, 1) + 0.0:+0.0;-0.0} CA", "this summer", staffTotal >= 1 ? "good" : staffTotal < 0 ? "bad" : "",
                    "Across the squad this summer, against average training.")
                // Run 286: outside the NBA only the practice facility moves growth (the league standard is 10).
                : new("Facilities add", $"{Math.Round(staffTotal, 1) + 0.0:+0.0;-0.0} CA", "this summer", staffTotal >= 1 ? "good" : staffTotal < 0 ? "bad" : "",
                    "Across the squad this summer: this league trains at its standard plus facilities."),
            new("Biggest riser", riser is { } r && r.c >= 0.5 ? $"{r.c:+0} CA" : "None", riser is { } rr ? rr.p.Name : "", riser is { } r2 && r2.c >= 3 ? "good" : "", "The player heading furthest up this summer at his minutes (before luck)."),
            new("Growing", growing.ToString(), "players", "info", "Players heading up at their minutes."),
        };
        DelegateTraining = s.Delegated.Training; DelegateRecruiting = s.Delegated.Recruiting; DelegateTactics = team.Tactic.Auto; DelegateMedia = s.Delegated.Media;
        DelegateSignings = s.Delegated.Signings; DelegateStaffHiring = s.Delegated.StaffHiring;
        var c = s.Coach;
        CoachChips = Enum.GetValues<Hardwood.Core.Jobs.CoachAttr>()
            // Run 311: what each rating does is the chip's tooltip, not a line under it.
            .Select(a => new Hardwood.Desktop.Controls.Chip(Hardwood.Core.Jobs.Coach.Label(a), c[a].ToString(), "", c[a] >= 14 ? "good" : c[a] <= 7 ? "warn" : "", Hardwood.Core.Jobs.Coach.Describe(a))).ToList();
        CoachNote = $"This season so far: {c.SeasonAnswers} press and locker-room moments answered yourself, {c.SeasonTalks} one-on-one talks. "
                    + "A season's work grows your ratings: fronting the press builds Motivation, talks build Man management, a winning season Tactics, planning your own training for young players Development (up to two points a season).";
        // Staff F3 (run 311): the season's count is one short line; how it grows your ratings is its tooltip.
        CoachLine = $"This season: {c.SeasonAnswers} answered yourself · {c.SeasonTalks} talks";
        // Run 311: an expiring deal is told by its amber "Final year" chip (its tooltip says pick him and Extend), not a sentence.
        FillDelegationNote();
        Intensity = team.Training.Intensity;
        IntensityText = Describe(team.Training.Intensity);
        UpdateEffects();
        FillOverview();
        FillWeek();
        OnPropertyChanged(nameof(TrainingNote)); OnPropertyChanged(nameof(HasTrainingNote)); OnPropertyChanged(nameof(IntensityHelp)); OnPropertyChanged(nameof(FocusHelp));
        OnPropertyChanged(nameof(TrainingNotePill)); OnPropertyChanged(nameof(IntensityTip)); OnPropertyChanged(nameof(FocusHelpLines));
        _loading = false;
    }

    /// <summary>W4 (run 243): the card's line for a former player.</summary>
    private StaffRow WithPast(StaffRow r) => Session.FormerPlayerOf(r.Staff) is { } sc
        ? new StaffRow { Staff = r.Staff, College = r.College, Age = r.Age, Pay = r.Pay, Compare = r.Compare, CompareBrush = r.CompareBrush, CompareTip = r.CompareTip, Job = r.Job, Impact = r.Impact, ImpactChip = r.ImpactChip,
                         Past = Hardwood.Core.People.SecondCareers.CardLine(sc), PastTip = $"He played: {sc.Career}" + (sc.IsYours ? $" ({sc.Yours})." : ".") }
        : r;

    private void FillMarket()
    {
        var keep = SelectedMarket?.Staff;
        // Review (run 310): a rebuild that keeps the same man picked keeps his interview answer and Hire.
        var (keptInterview, keptCanHire) = (Interview, CanHire);
        Market.Clear();
        var team = Session.HumanTeam;
        var free = Session.League.FreeStaff;
        var starred = Session.League.StaffShortlist.ToHashSet();
        foreach (var st in free.Where(st => (RoleFilter == "All roles" || Staff.RoleName(st.Role, Session.CollegeWords) == RoleFilter) && (!ShortlistOnly || starred.Contains(st.Id)))
                               .OrderByDescending(st => st.KeyAttribute))
        {
            var mine = team.Staff.FirstOrDefault(x => x.Role == st.Role);
            var (cmp, brush, tip) = CompareWith(mine, st, Session.CollegeWords);
            Market.Add(WithPast(new StaffRow { Staff = st, College = Session.CollegeWords, Age = st.Age(Session.Today), Pay = Session.StaffPayFor(st), Compare = cmp, CompareBrush = brush, CompareTip = tip,
                                               CompareValue = mine == null ? 99 : st.KeyAttribute - mine.KeyAttribute, Shortlisted = starred.Contains(st.Id) }));
        }
        if (keep != null && Market.FirstOrDefault(r => r.Staff == keep) is { } again)
        {
            again.Picked = true;
            if (SelectedMarket != again) { SelectedMarket = again; Interview = keptInterview; CanHire = keptCanHire; }
        }
        else if (SelectedMarket != null) SelectedMarket = null;
        RoleChips = RoleFilters.Select(f => new FilterChip
        {
            Name = f, Selected = f == RoleFilter,
            Record = (f == "All roles" ? free.Count : free.Count(x => Staff.RoleName(x.Role, Session.CollegeWords) == f)).ToString("N0"),
            Tip = f == "All roles" ? "Every candidate on the staff market" : $"Only {f.ToLowerInvariant()} candidates",
        }).ToList();
        EmptyNote = Market.Count > 0 ? ""
            : ShortlistOnly ? (free.Count(x => starred.Contains(x.Id)) == 0 ? "Shortlist empty · ☆ a candidate to add him" : "No one on your shortlist here · try All roles")
            : RoleFilter == "All roles" ? "Nobody on the market · candidates appear as clubs change staff"
            : $"No {RoleFilter.ToLowerInvariant()} on the market · pick another role";
        FillSearchChips();
    }

    /// <summary>Staff F2 (run 310): FM's thin strip over the table (found, the best and the typical ask among them, the
    /// shortlist) and the shortlist button's count. The page's own strip above already carries payroll and vacancies.</summary>
    private void FillSearchChips()
    {
        var onMarket = Session.League.FreeStaff.Select(x => x.Id).ToHashSet();
        int listed = Session.League.StaffShortlist.Count(onMarket.Contains);
        ShortlistLabel = $"★ Shortlist {listed}";
        var best = Market.FirstOrDefault();   // the table opens best key rating first
        var asks = Market.Select(r => r.PayValue).OrderBy(v => v).ToList();
        string Money(long v) => v >= 1_000_000 ? $"${v / 1e6:F2}M" : $"${v / 1e3:F0}K";
        SearchChips = new()
        {
            new("Found", Market.Count.ToString("N0"), ShortlistOnly ? "Candidates on your shortlist with this filter" : RoleFilter == "All roles" ? "Candidates on the staff market" : $"{RoleFilter} candidates on the market", "info"),
            new("Best", best == null ? "-" : $"{best.Key} · {best.Staff.LastName}", best == null ? "Nobody to rate" : $"The best key rating here: {best.Name}, {best.Role.ToLowerInvariant()} ({StaffCards.KeyName(best.Staff.Role).ToLowerInvariant()} {best.Key} of 20)", best != null && best.Key >= 15 ? "good" : ""),
            new("Typical ask", asks.Count == 0 ? "-" : Money(asks[asks.Count / 2]), $"The middle salary a season these candidates ask ({PayrollNote})", ""),
            new("Shortlist", listed.ToString(), "Candidates you starred (☆) who are still on the market", listed > 0 ? "info" : ""),
        };
    }

    /// <summary>Staff F2 (run 310): the star in a row adds him to your shortlist or takes him off it (saved with the career).</summary>
    public void ToggleShortlist(StaffRow row)
    {
        row.Shortlisted = Session.ToggleShortlist(row.Staff);
        if (ShortlistOnly && !row.Shortlisted) FillMarket(); else FillSearchChips();
    }

    /// <summary>Run 66: a role chip on the staff market.</summary>
    public void SetRole(string role)
    {
        if (!RoleFilters.Contains(role)) return;
        ShortlistOnly = false;   // run 310 (finder): a role chip shows that role's market, never an empty shortlist view
        RoleFilter = role;
    }

    /// <summary>Run 66: a vacant role's card sends you to the market for that role, in cards.</summary>
    public void FindFor(StaffRole role)
    {
        Tab = SearchTab;   // run 286 (S1): the market is its own tab
        ShortlistOnly = false;   // run 310: the whole market for that role
        RoleFilter = Staff.RoleName(role, Session.CollegeWords);
    }

    /// <summary>Run 66: how a candidate compares with the man you have in his role.</summary>
    public static (string Text, Avalonia.Media.IBrush Brush, string Tip) CompareWith(Staff? yours, Staff him, bool college = false)
    {
        string key = StaffCards.KeyName(him.Role).ToLowerInvariant();
        // H360 (run 312): the chip is the number alone ("+12 on Georgiou" was cut in its column at 1480); whose he beats is its tooltip.
        if (yours == null) return ("Vacancy", StandingRow.PlayoffBrush, $"Fills a vacancy: you have no {Staff.RoleWords(him.Role, college)}, and an empty role hurts");
        int d = him.KeyAttribute - yours.KeyAttribute;
        if (d == 0) return ("Level", StaffCards.Neutral, $"Same {key} as {yours.Name} ({yours.KeyAttribute})");
        return ($"{d:+0;-0}", d > 0 ? StandingRow.PlayoffBrush : StandingRow.RelegationBrush,
                $"{key} {him.KeyAttribute} against {yours.Name}'s {yours.KeyAttribute}");
    }

    private static string VacancyText(StaffRole r) => r switch
    {
        StaffRole.AssistantCoach => "Nobody helps with tactics or the training ground.",
        StaffRole.DevelopmentCoach => "Young players grow slower without him.",
        StaffRole.StrengthCoach => "Injury risk is higher without him.",
        StaffRole.Physio => "Injuries last longer without him.",
        _ => "You see less of other players' ratings.",
    };

    /// <summary>Run 66: pressing a card picks him (your staff or the market).</summary>
    public void PickOurs(StaffRow row) => SelectedOurs = row;
    public void PickMarket(StaffRow row) => SelectedMarket = row;

    /// <summary>K14 (run 133): a college program has no cap; the athletic department pays its staff.</summary>
    private string PayrollNote => Session.InCollege ? "paid by the athletic department" : "not counted against the cap";

    private void UpdateEffects()
    {
        var t = Session.HumanTeam;
        var missing = Enum.GetValues<StaffRole>().Where(r => t.Staff.All(s => s.Role != r)).Select(r => Staff.RoleName(r, Session.CollegeWords)).ToList();
        Effects = $"Training quality {StaffEffects.TrainingQuality(t):0.0}/20 · injury risk ×{StaffEffects.InjuryRiskFactor(t):0.00} · recovery time ×{StaffEffects.RecoveryFactor(t):0.00} · scouting knowledge {StaffEffects.ScoutingKnowledge(t) * 100:F0}% · staff payroll ${t.Staff.Sum(s => s.Salary) / 1e6:F2}M ({PayrollNote})"
                  + (missing.Count > 0 ? $"\nVacant: {string.Join(", ", missing)} — empty roles hurt." : "");
        double tq = StaffEffects.TrainingQuality(t), inj = StaffEffects.InjuryRiskFactor(t), rec = StaffEffects.RecoveryFactor(t), sc = StaffEffects.ScoutingKnowledge(t);
        Chips = new List<Hardwood.Desktop.Controls.Chip>
        {
            new("Training", $"{tq:0.0}", StaffTrainsHere ? "quality out of 20" : "out of 20; not used for growth here", tq >= 14 ? "good" : tq < 9 ? "warn" : ""),
            new("Injury risk", $"×{inj:0.00}", inj <= 1 ? "below normal" : "above normal", inj <= 0.95 ? "good" : inj > 1.05 ? "bad" : ""),
            new("Recovery", $"×{rec:0.00}", rec <= 1 ? "faster than normal" : "slower than normal", rec <= 0.95 ? "good" : rec > 1.05 ? "bad" : ""),
            new(Session.InCollege ? "Recruit scouting" : "Scouting", $"{sc * 100:F0}%", Session.InCollege ? "of recruits' and rivals' ratings known" : "of other players' ratings known", sc >= 0.8 ? "good" : sc < 0.5 ? "warn" : ""),
            new(Session.InCollege ? "Staff salaries" : "Staff payroll", PlayerViewModel.Money(t.Staff.Sum(s => s.Salary)), PayrollNote, "team"),
            new("Vacant roles", missing.Count.ToString(), missing.Count == 0 ? "every role filled" : string.Join(", ", missing), missing.Count > 0 ? "bad" : "good"),
        };
    }

    public void FocusChanged(FocusRow row)
    {
        if (_loading || !Session.Employed) return;   // H52 (run 84)
        var focus = Session.HumanTeam.Training.Focus;
        if (row.Focus == "Balanced") focus.Remove(row.Player.Id);
        else focus[row.Player.Id] = Enum.Parse<AttrGroup>(row.Focus);
        Session.SaveNow();
    }

    private void FillDelegationNote()
    {
        var d = Session.Delegated;
        var lines = new List<string>();
        if (d.Training && d.LastTraining.Length > 0) lines.Add(d.LastTraining);
        if (d.Recruiting) lines.Add(d.LastRecruiting.Length > 0 ? d.LastRecruiting : Session.TrailOpen ? "Your assistant spends the recruiting hours you leave unused each week (College > Recruiting)." : "Your head scout starts courting seniors from November (College > Recruiting).");
        if (Session.HumanTeam.Tactic.Auto) lines.Add("Your assistant picks the system, scheme and sliders for each opponent.");
        if (d.Media) lines.Add(d.LastMedia.Length > 0 ? d.LastMedia : "Your assistant coach fronts the press and handles the locker room, in his own style (a Mentor protects team spirit).");
        if (d.Signings) lines.Add("Your sporting director makes the end-of-summer signings (one message lists each one)." + (d.LastSignings.Length > 0 ? " Last: " + d.LastSignings + "." : ""));
        if (d.StaffHiring) lines.Add("Your general manager fills empty staff posts when the summer ends.");
        DelegationNote = lines.Count == 0 ? "You're running everything yourself." : string.Join("\n", lines);
        Duties = DutiesFor();   // run 286 (S1): the Responsibilities list follows the switches
    }

    /// <summary>Interview the selected candidate: will he come, and for what (roadmap 12).</summary>
    [RelayCommand]
    public void InterviewCandidate()
    {
        if (SelectedMarket == null) return;
        var a = Session.Interview(SelectedMarket.Staff);
        Interview = a.Text; CanHire = a.Willing;
    }

    [RelayCommand]
    public void Hire()
    {
        if (SelectedMarket == null) return;
        var st = SelectedMarket.Staff;
        var replaced = Session.HumanTeam.Staff.FirstOrDefault(x => x.Role == st.Role);
        Status = Session.HireOnTerms(st) + (replaced != null && Session.HumanTeam.Staff.Contains(st) ? $" {replaced.Name} released." : "");
        Interview = ""; CanHire = false;
        Shell.AfterTick();
    }

    partial void OnSelectedOursChanged(StaffRow? value)
    {
        CanExtend = false;
        if (value == null) { Renewal = ""; return; }
        var a = Session.StaffRenewal(value.Staff);
        CanExtend = a.Willing;
        if (_loading) return;   // Refresh re-picking the same man keeps the page's line as it was
        (Renewal, RenewalTip) = RenewalLine(value.Staff, a);
        CanExtend = a.Willing;
    }

    /// <summary>Staff F3 (run 311): the picked man's renewal as one short line; his answer in full is its tooltip.</summary>
    public static (string Line, string Tip) RenewalLine(Staff st, Hardwood.Core.Season.StaffAnswer a) =>
        (a.Willing ? $"{st.Name} · {a.Years} more yr{(a.Years == 1 ? "" : "s")} at ${a.Wage / 1e6:F2}M › Extend"
            : st.ContractYears > 1 ? $"{st.Name} · {st.ContractYears} yrs left"
            : $"{st.Name} · won't extend", a.Text);

    /// <summary>Extend the selected staff member on the terms he asked for (staff part 2).</summary>
    [RelayCommand]
    public void Extend()
    {
        if (SelectedOurs == null) return;
        Status = Session.ExtendStaff(SelectedOurs.Staff);
        Renewal = ""; CanExtend = false;
        Shell.AfterTick();
    }

    [RelayCommand]
    public void Fire()
    {
        if (SelectedOurs == null) return;
        Session.FireStaff(SelectedOurs.Staff);
        Status = $"Released {SelectedOurs.Name}.";
        Shell.AfterTick();
    }
}
