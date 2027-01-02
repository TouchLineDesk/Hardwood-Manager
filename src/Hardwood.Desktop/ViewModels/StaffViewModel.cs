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
    /// <summary>What his style does in your career (<see cref="Hardwood.Core.Season.GameSession.StyleHere"/>).</summary>
    public string StyleText { get; init; } = "";

    // ---- Run 66 (review #13 rank 5, Danny's #464): the staff card. ----
    /// <summary>The card is lit when he's the one picked.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(RowBg), nameof(RowEdge))] private bool _picked;
    /// <summary>On the market: your man's key rating (null = the post is empty), and whether he'd come.</summary>
    public int? Yours { get; init; }
    public bool Comes { get; init; }
    public string Versus => Yours is not { } y ? "new post" : Key == y ? "level" : $"{Key - y:+0;−0}";
    public Avalonia.Media.IBrush VersusFg => Yours is not { } y || Key > y ? Drawn.Green : Key < y ? Drawn.Red : Drawn.Muted;
    public string ComeText => Comes ? "Yes" : "Wants a bigger club";
    public Avalonia.Media.IBrush ComeFg => Comes ? Drawn.Green : Drawn.Red;
    public string Wage => $"{PlayerViewModel.Money(Pay)} a year";
    public string SearchSub => $"{Age} · Out of work";
    public string Ink => Controls.RatingTiers.Ink(Key);
    public string Fill => Controls.RatingTiers.Fill(Key);
    public Avalonia.Media.IBrush RowBg => Picked ? Drawn.B("#222A38") : Avalonia.Media.Brushes.Transparent;
    public Avalonia.Media.IBrush RowEdge => Picked ? Drawn.Gold : Avalonia.Media.Brushes.Transparent;
    public Avalonia.Media.IBrush RoleBrush => StaffCards.RoleBrush(Staff.Role);
    public string AgeLine => $"Age {Age} · {Style}";
    /// <summary>Run 350 (danny-assistant-decides-dec5): an assistant coach's card says how well he runs your tactics when you
    /// let him decide (his Coaching rating sets how often he gets a call wrong, <see cref="Hardwood.Core.Engine.CoachAi.MissChance"/>).</summary>
    public bool HasTacticsRead => Staff.Role == StaffRole.AssistantCoach;
    public string TacticsChip => $"Tactics: {Hardwood.Core.Engine.CoachAi.CoachingWord(Staff.Coaching)}";
    public string TacticsTip => $"Runs your tactics when you let him: Coaching {Staff.Coaching} = {Hardwood.Core.Engine.CoachAi.CoachingWord(Staff.Coaching)}. "
        + (Hardwood.Core.Engine.CoachAi.MissChance(Staff.Coaching) is var p && p > 0
            ? $"Each call (the system, the scheme, the stopper, the double) goes wrong {p * 100:0}% of the time."
            : "He makes the best call every time.")
        // K88 (run 532): his read of their plan has its own odds.
        + $" He reads each side of their plan, offence and defence, right about {(1 - Hardwood.Core.Engine.CoachAi.ReadMissChance(Staff.Coaching)) * 100:0}% of the time.";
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
    /// <summary>On your staff shortlist (saved with the career).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Star), nameof(StarTip))] private bool _shortlisted;
    public string Star => Shortlisted ? "★" : "☆";
    public string StarTip => Shortlisted ? "On your shortlist: press to remove him" : "Add him to your shortlist";
    /// <summary>A former player's tag in the table; his playing past is its tooltip.</summary>
    public string PastTag => HasPast ? "Ex-player" : "";
    public string PastTagTip => HasPast ? $"{Past}. {PastTip}" : "";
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

    /// <summary>Run 368: a candidate's five ratings against the man in the post, in the mock-up's order.</summary>
    public static List<VersusRow> Versus(Staff him, Staff? yours, bool trains) =>
        Order.Select(o => new VersusRow(KeyName(o.Role), Value(him, o.Role), yours == null ? null : Value(yours, o.Role), o.Role == him.Role,
            (!trains && o.Role == StaffRole.DevelopmentCoach ? "Development: no effect on growth in this league" : !trains && o.Role == StaffRole.AssistantCoach ? "Coaching: your game plans, when he makes them" : o.Tip) + (o.Role == him.Role ? " (the one this post uses)" : " (this post doesn't use it)"))).ToList();

    /// <summary>15+ green, 8–14 blue, 7 and under red: the summer cards' coach bands.</summary>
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
        (StaffRole.StrengthCoach, "Fit", "Fitness: lowers injury risk"),
        (StaffRole.Physio, "Med", "Medical: shortens injuries"),
        (StaffRole.Scout, "Sco", "Scouting: his recruiting work (every player's ratings are known)"),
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

public sealed partial class StaffViewModel : PageViewModel
{
    public override string Title => "Staff & Training";
    public ObservableCollection<StaffRow> Ours { get; } = new();
    public ObservableCollection<StaffRow> Market { get; } = new();
    [ObservableProperty] private StaffRow? _selectedOurs;
    [ObservableProperty] private StaffRow? _selectedMarket;
    [ObservableProperty] private string _status = "";
    public Avalonia.Media.Color Accent => ThemeService.AccentFor(Session.HumanTeam);
    // Interviews and delegation (roadmap 12).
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
    // Staff part 2: extending your staff.
    [ObservableProperty] private string _renewal = "";
    [ObservableProperty] private string _renewalTip = "";
    [ObservableProperty] private bool _canExtend;
    /// <summary>Run 459: the new-deal strip for the picked man when his deal ends this summer (his own wage and years).</summary>
    [ObservableProperty] private StaffTalkViewModel? _renewTalk;
    /// <summary>Run 286: outside the NBA and college, what training does and doesn't change here (empty where it all counts).</summary>
    public string TrainingNote => StaffTrainsHere ? "" : "In this league every club grows at the league's standard plus its practice facility: focus and your staff's training ratings don't change growth here yet. How hard you practise does, and it sets the injury risk too.";
    public bool TrainingManual => !DelegateTraining;
    partial void OnSelectedMarketChanged(StaffRow? value) => FillHire();
    partial void OnSelectedMarketChanged(StaffRow? oldValue, StaffRow? newValue) { if (oldValue != null) oldValue.Picked = false; if (newValue != null) newValue.Picked = true; }
    partial void OnSelectedOursChanged(StaffRow? oldValue, StaffRow? newValue) { if (oldValue != null) oldValue.Picked = false; if (newValue != null) newValue.Picked = true; }
    partial void OnDelegateTrainingChanged(bool value)
    {
        OnPropertyChanged(nameof(TrainingManual)); OnPropertyChanged(nameof(PlannerTitle)); OnPropertyChanged(nameof(PlannerText)); OnPropertyChanged(nameof(PlannerEdge)); OnPropertyChanged(nameof(PlanOpacity));
        if (_loading) return;
        Session.Delegated.Training = value;
        if (value) { Session.DelegateTrainingNow(); Refresh(); }
        else FillWeek();   // run 367: the practice days can be clicked again
        Session.SaveNow();
        FillDelegationNote();   // run 286: Responsibilities and the note follow the switch both ways
    }
    partial void OnDelegateRecruitingChanged(bool value) { if (_loading) return; Session.Delegated.Recruiting = value; Session.SaveNow(); FillDelegationNote(); }
    partial void OnDelegateTacticsChanged(bool value) { if (_loading || !Session.Employed) return; if (value) Session.HandOverGames(); else Session.TakeBackGames(); Session.SaveNow(); FillDelegationNote(); Shell.RefreshHeader(); }   // SA1 (run 579): the Tactics page's switch
    private bool _loading;

    public StaffViewModel(MainViewModel shell) : base(shell) { }

    public override void Refresh()
    {
        _loading = true;
        _balanceOf = BalanceOf.Today;   // run 613: a visit starts from the club as it is
        var s = Session; var team = s.HumanTeam;
        var keepOurs = SelectedOurs?.Staff;
        Ours.Clear();
        foreach (var role in Enum.GetValues<StaffRole>())
        {
            var st = team.Staff.FirstOrDefault(x => x.Role == role);
            if (st != null) Ours.Add(WithPast(new StaffRow { Staff = st, Age = st.Age(s.Today), College = s.CollegeWords, StyleText = s.StyleHere(st), Job = JobOf(role, s.CollegeWords, StaffTrainsHere), Impact = ImpactOf(st), ImpactChip = ImpactChipOf(st) }));
        }
        if (keepOurs != null && Ours.FirstOrDefault(r => r.Staff == keepOurs) is { } again) { again.Picked = true; SelectedOurs = again; }
        else if (SelectedOurs != null) SelectedOurs = null;   // he was released or left: nothing picked, no stale renewal line
        FillMarket();
        FillPlayers();
        DelegateTraining = s.Delegated.Training; DelegateRecruiting = s.Delegated.Recruiting; DelegateTactics = s.AssistantRunsGames; DelegateMedia = s.Delegated.Media;
        DelegateSignings = s.Delegated.Signings; DelegateStaffHiring = s.Delegated.StaffHiring;
        FillDelegationNote();
        FillWeek();
        OnPropertyChanged(nameof(HowTrainingWorks));
        _loading = false;
    }

    /// <summary>W4 (run 243): the card's line for a former player.</summary>
    private StaffRow WithPast(StaffRow r) => Session.FormerPlayerOf(r.Staff) is { } sc
        ? new StaffRow { Staff = r.Staff, College = r.College, Age = r.Age, Pay = r.Pay, StyleText = r.StyleText, Yours = r.Yours, Comes = r.Comes, Shortlisted = r.Shortlisted, Job = r.Job, Impact = r.Impact, ImpactChip = r.ImpactChip,
                         Past = Hardwood.Core.People.SecondCareers.CardLine(sc), PastTip = Hardwood.Core.People.SecondCareers.Who(sc) + "." }
        : r;

    private string VacancyText(StaffRole r) => r switch
    {
        StaffRole.AssistantCoach when !StaffTrainsHere => "Nobody to hand your game plans or the press to",
        StaffRole.DevelopmentCoach when !StaffTrainsHere => "Players grow at the league's standard rate either way",
        StaffRole.AssistantCoach => "Nobody helps with tactics or the training ground",
        StaffRole.DevelopmentCoach => "Young players grow slower without him",
        StaffRole.StrengthCoach => "Injury risk is higher without him",
        StaffRole.Physio => "Injuries last longer without him",
        _ => "Fewer recruiting points a month without him",
    };

    /// <summary>Run 66: pressing a card picks him.</summary>
    /// <summary>H570: a press on the open man's "Shown" closes his panel; any other press opens it and scrolls to it.</summary>
    public void PickOurs(StaffRow row)
    {
        if (SelectedOurs == row) { SelectedOurs = null; return; }
        SelectedOurs = row; PickOpened?.Invoke();
    }

    private void FillDelegationNote()
    {
        var d = Session.Delegated;
        var lines = new List<string>();
        if (d.Training && d.LastTraining.Length > 0) lines.Add(d.LastTraining);
        if (d.Recruiting) lines.Add(d.LastRecruiting.Length > 0 ? d.LastRecruiting : Session.TrailOpen ? "Your assistant spends the recruiting hours you leave unused each week (College > Recruiting)." : "Your head scout starts courting seniors from November (College > Recruiting).");
        if (Session.AssistantRunsGames) lines.Add("Your assistant runs the games: lineup, plan, halftime, subs and timeouts. You can take over during a game too.");
        else if (Session.Employed && Session.HumanTeam.Tactic.AssistantPlans) lines.Add("Your assistant sets the plan for each opponent (Tactics). The roles and halftime are yours.");
        if (d.Media) lines.Add(d.LastMedia.Length > 0 ? d.LastMedia : "Your assistant coach fronts the press and handles the locker room, in his own style (a Mentor protects team spirit).");
        if (d.Signings) lines.Add("Your sporting director makes the end-of-summer signings (one message lists each one)." + (d.LastSignings.Length > 0 ? " Last: " + d.LastSignings + "." : ""));
        if (d.StaffHiring) lines.Add("Your general manager fills empty staff posts when the summer ends.");
        DelegationNote = lines.Count == 0 ? "You're running everything yourself." : string.Join("\n", lines);
        Duties = DutiesFor();   // run 286 (S1): the Responsibilities list follows the switches
    }

    partial void OnSelectedOursChanged(StaffRow? value)
    {
        FillPick();
        CanExtend = false;
        if (value == null) { Renewal = ""; RenewTalk = null; return; }
        var a = Session.StaffRenewal(value.Staff);
        CanExtend = a.Willing;
        (Renewal, RenewalTip) = RenewalLine(value.Staff, a);
        CanExtend = a.Willing;
        RenewTalk = !a.Willing ? null : RenewTalk?.Staff == value.Staff ? RenewTalk : new StaffTalkViewModel(Session, value.Staff, AfterRenewOffer);
    }

    /// <summary>Staff F3 (run 311): the picked man's renewal as one short line; his answer in full is its tooltip.</summary>
    public static (string Line, string Tip) RenewalLine(Staff st, Hardwood.Core.Season.StaffAnswer a) =>
        (a.Willing ? $"{st.Name} · {a.Years} more yr{(a.Years == 1 ? "" : "s")} at ${a.Wage / 1e6:F2}M › Extend"
            : a.NoEnd ? $"{st.Name} · no end date"
            : st.ContractYears > 1 ? $"{st.Name} · {st.ContractYears} yrs left"
            : $"{st.Name} · won't extend", a.Text);

    /// <summary>Run 459: after a new-deal offer: signed or talks ended, the page re-reads him; a counter stays in the strip.</summary>
    private void AfterRenewOffer(Hardwood.Core.Season.StaffReply r, Staff? _)
    {
        if (!r.Accepted && !r.WalkedAway) return;
        Status = r.Text; Renewal = ""; CanExtend = false; RenewTalk = null;
        Shell.AfterTick();
    }

    /// <summary>Extend the selected staff member on the terms he asked for (staff part 2).</summary>
    [RelayCommand]
    public void Extend()
    {
        if (SelectedOurs == null) return;
        Status = Session.ExtendStaff(SelectedOurs.Staff);
        Renewal = ""; CanExtend = false; RenewTalk = null;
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
