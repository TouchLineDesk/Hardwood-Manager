using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 286 (S1): who handles each duty, as FM's Responsibilities lists it.</summary>
public sealed record DutyLine(string Duty, string Who, bool Yours, string Tip);

public sealed partial class StaffViewModel
{
    /// <summary>Run 286 (S1): the page's tabs, FM21's Staff screen in basketball terms.</summary>
    /// <summary>Run 307 (T4): the page's "?".</summary>
    public static readonly string[] Help =
    {
        "Overview: your staff, the rating that matters for each job, and what it does for you. Press a name or Profile to extend or release him.",
        "The white mark on a bar is the league's average (the NBA only: elsewhere other clubs aren't rated coach by coach).",
        "This week: click a practice day to change it. Your week repeats, so a Monday you change is every Monday.",
        "Staff search: press a post for its candidates, then a candidate to compare him with your man. An interview is free.",
        "Responsibilities: what you hand to your staff (training, recruiting, the press, summer signings).",
        "Training plan: pick a session, then click a slot. Every practice day counts: harder weeks grow players faster and bring more injuries.",
        "Individual focus: what each player works on. It moves which attributes grow, not how much he grows.",
        "Injury balance: what your practice and your staff do to injuries, time out and growth. Move the practice slider to see another week; nothing changes until you set it.",
    };
    public string[] Tabs { get; } = { "Overview", "Staff search", "Training plan", "Responsibilities", "Injury balance" };
    public const int OverviewTab = 0, SearchTab = 1, TrainingTab = 2, DutiesTab = 3, BalanceTab = 4;
    [ObservableProperty] private int _tab;
    /// <summary>Run 307 (T4): opening the Training tab counts as looking at the practice week for Home's first-week card.</summary>
    partial void OnTabChanged(int value)
    {
        OnPropertyChanged(nameof(ShowTiles)); OnPropertyChanged(nameof(TabLine));
        if (value != TrainingTab || !Session.Employed) return;
        if (Hardwood.Core.Guide.FirstWeek.Visited(Session, "Training", AppSettings.Current.GuideProgress)
            | Hardwood.Core.Guide.FirstMonth.Visited(Session, "Training", AppSettings.Current.GuideProgress)) { AppSettings.Current.Save(); Shell.Guide.Refresh(); }   // run 598
    }
    /// <summary>H331 (run 312): the page's summary tiles show on the Overview only.</summary>
    /// <summary>Run 368: the line beside the page's title is the open tab's.</summary>
    public string TabLine => Tab == SearchTab ? SearchLine : Tab == TrainingTab ? PlanLine : HeadLine;
    public bool ShowTiles => Tab == OverviewTab;
    [ObservableProperty] private List<DutyLine> _duties = new();

    /// <summary>Your staff's training work counts toward growth only in the NBA and college: elsewhere every club trains at its
    /// league's standard (`GameWorld`'s summer: 10 plus facilities), so the page mustn't promise more.</summary>
    private bool StaffTrainsHere => Session.InNabl || Session.InCollege;

    private static string Initials(Staff s) => $"{(s.FirstName.Length > 0 ? s.FirstName[0] : ' ')}{(s.LastName.Length > 0 ? s.LastName[0] : ' ')}".Trim();

    /// <summary>What a role does, in plain words (Danny: "what does the staff member do?").</summary>
    public static string JobOf(StaffRole r, bool college, bool trainsHere = true) => r switch
    {
        StaffRole.DevelopmentCoach when !trainsHere => "Teaches skills on the practice floor. Hand him Training and he sets the focus and intensity every Monday.",
        StaffRole.AssistantCoach => "Helps you run practice and prepares the game plan. Hand him Tactics and he picks the system for each opponent; hand him the press and he fronts it.",
        StaffRole.DevelopmentCoach => "Teaches skills on the practice floor: the biggest staff lever on how fast your players grow. Hand him Training and he sets the focus and intensity every Monday.",
        StaffRole.StrengthCoach => "Keeps bodies fit and strong. The fitter the programme, the fewer players get hurt, at any training intensity.",
        StaffRole.Physio => college ? "Treats injuries and runs rehab: a good athletic trainer gets hurt players back sooner." : "Treats injuries and runs rehab: a good physio gets hurt players back sooner.",
        _ => college ? "Courts high-school recruits: the better he is, the more recruiting points you have each month." : "Works on next year's prospects: the better he is, the more recruiting points you have each month.",
    };

    /// <summary>What his ratings change, read from the same formulas the game plays with (with him, and with the post empty).</summary>
    public string ImpactOf(Staff st)
    {
        var t = Session.HumanTeam;
        string key = StaffCards.KeyName(st.Role);
        switch (st.Role)
        {
            case StaffRole.AssistantCoach:
            case StaffRole.DevelopmentCoach:
                if (!StaffTrainsHere)
                    return $"{key} {st.KeyAttribute}. In this league every club trains at the league's standard, so his {key.ToLowerInvariant()} doesn't change growth here.";
                double with = StaffEffects.TrainingQuality(t), without = StaffEffects.TrainingQuality(t, st);
                string share = st.Role == StaffRole.AssistantCoach ? "30%" : "70%";
                return $"{key} {st.KeyAttribute} is {share} of your staff's training: training quality {with:0.0} with him, {without:0.0} with the post empty.";
            case StaffRole.StrengthCoach:
                return $"Fitness {st.Fitness}: injury risk ×{StaffEffects.InjuryRiskFactor(t, college: Session.InCollege):0.00} with him, ×{StaffEffects.InjuryRiskFactor(t, st, Session.InCollege):0.00} with the post empty.";
            case StaffRole.Physio:
                return $"Medical {st.Medical}: time out injured ×{StaffEffects.RecoveryFactor(t):0.00} with him, ×{StaffEffects.RecoveryFactor(t, st):0.00} with the post empty.";
            default:
                return $"Scouting {st.Scouting}: +{Hardwood.Core.Season.GameSession.MonthlyRecruitingPoints(st)} recruiting points a month with him, +{Hardwood.Core.Season.GameSession.MonthlyRecruitingPoints(null)} with the post empty; he also courts the seniors when you hand recruiting over. "
                     + "He no longer changes what you see: every player's ratings are exact (scouting was removed).";
        }
    }

    /// <summary>Staff F3 (run 311): <see cref="ImpactOf"/> as one short chip: the number with him, then with the post empty.</summary>
    public string ImpactChipOf(Staff st)
    {
        var t = Session.HumanTeam;
        switch (st.Role)
        {
            case StaffRole.AssistantCoach:
            case StaffRole.DevelopmentCoach:
                if (!StaffTrainsHere) return "Growth: league standard";
                return $"Training {StaffEffects.TrainingQuality(t):0.0} · empty {StaffEffects.TrainingQuality(t, st):0.0}";
            case StaffRole.StrengthCoach:
                return $"Injury risk ×{StaffEffects.InjuryRiskFactor(t, college: Session.InCollege):0.00} · empty ×{StaffEffects.InjuryRiskFactor(t, st, Session.InCollege):0.00}";
            case StaffRole.Physio:
                return $"Time out ×{StaffEffects.RecoveryFactor(t):0.00} · empty ×{StaffEffects.RecoveryFactor(t, st):0.00}";
            default:
                return $"Recruiting +{Hardwood.Core.Season.GameSession.MonthlyRecruitingPoints(st)} · empty +{Hardwood.Core.Season.GameSession.MonthlyRecruitingPoints(null)}";
        }
    }

    /// <summary>Run 311: the card's chip and its tooltip sentence move together (the intensity slider, a new week).</summary>
    private void SetImpact(StaffRow r) { r.Impact = ImpactOf(r.Staff); r.ImpactChip = ImpactChipOf(r.Staff); }

    private static string Initials2(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? "" : parts.Length == 1 ? parts[0][..1] : $"{parts[0][0]}{parts[^1][0]}";
    }

    /// <summary>FM's Responsibilities: each duty and who holds it now.</summary>
    private List<DutyLine> DutiesFor()
    {
        var s = Session; var t = s.HumanTeam; var d = s.Delegated; bool college = s.CollegeWords;
        string Who(StaffRole r, bool handed) => handed ? (t.Staff.FirstOrDefault(x => x.Role == r) is { } st ? $"{st.Name} ({Staff.RoleWords(r, college)})" : $"Your {Staff.RoleWords(r, college)} (post empty)") : "You";
        var list = new List<DutyLine>
        {
            new("Training: focus and intensity", Who(StaffRole.DevelopmentCoach, d.Training), !d.Training, "The Training plan tab, every week"),
            new("Tactics for each opponent", Who(StaffRole.AssistantCoach, s.Employed && t.Tactic.AssistantPlans), !t.Tactic.AssistantPlans, "The Tactics page"),
            new("The lineup, halftime and roles", Who(StaffRole.AssistantCoach, s.AssistantRunsGames), !s.AssistantRunsGames, "\"My assistant runs the games\", below or on the Tactics page. With no rotation of yours he picks the lineup anyway"),
            // Review: with the post empty the game hands the press back to you (`GameSession.Media`), so the list says so.
            new("The press and the locker room", d.Media && t.Staff.All(x => x.Role != StaffRole.AssistantCoach) ? "You (no assistant to hand it to)" : Who(StaffRole.AssistantCoach, d.Media), !d.Media, "Press conferences and players' moments"),
        };
        if (ShowDelegateRecruiting)
            list.Add(new(college ? "Recruiting: the unused hours" : "Courting college seniors", Who(StaffRole.Scout, d.Recruiting), !d.Recruiting, college ? "College > Recruiting" : "The draft's senior board"));
        if (ShowSummerDuties)
        {
            list.Add(new("End-of-summer signings", d.Signings ? "Your sporting director" : "You", !d.Signings, "Up to the roster minimum, within the budget"));
            list.Add(new("Filling empty staff posts", d.StaffHiring ? "Your general manager" : "You", !d.StaffHiring, "When the summer ends"));
        }
        return list;
    }

}
