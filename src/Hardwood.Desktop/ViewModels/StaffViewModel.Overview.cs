using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 286 (S1): one person on a department panel: his initials in the role's colour, or an outlined empty post.</summary>
public sealed record PersonDot(string Initials, Avalonia.Media.IBrush Brush, bool Vacant, string Tip)
{
    public bool Filled => !Vacant;
}

/// <summary>Run 286 (S1): "1/1 Development coach", in red when a post is empty.</summary>
public sealed record PostLine(string Count, string Role, bool Short, string Tip)
{
    public Avalonia.Media.IBrush Brush => Short ? StandingRow.RelegationBrush : StaffCards.Neutral;
}

/// <summary>Run 301 (Danny's `danny-staff-replicate-fm-dec2`): one bar of a department's Team Comparison, FM style: your
/// post's key rating, with the league's highest and lowest as ticks (-1 = no league to compare with).</summary>
public sealed record DeptBar(string Label, double Value, double High, double Low, Avalonia.Media.IBrush Brush, string Tip)
{
    public string ValueText => $"{Value:0}";
}

/// <summary>Run 286 (S1), rebuilt in run 301 to FM's Staff Overview: a coloured header, a big headcount, a person icon per
/// post, filled/allowed lines and the Team Comparison chart. Every sentence (what the department does, the owner's view of
/// its size, where it ranks) lives in a tooltip, not on the panel.</summary>
public sealed record DepartmentPanel(string Name, string About, string Headcount, string BossLine, bool BossHappy,
    List<PersonDot> People, List<PostLine> Posts, List<DeptBar> Bars, string CompareNote, string Rank)
{
    public Avalonia.Media.IBrush BossBrush => BossHappy ? StandingRow.PlayoffBrush : StandingRow.RelegationBrush;
    public string Header => Name.ToUpperInvariant();
    public string HeadNumber => Headcount.Split(' ')[0];
    public string Status => BossHappy ? "Full" : $"{Posts.Count(p => p.Short)} empty";
    public bool HasRank => Rank.Length > 0;
    public bool HasLeague => Bars.Any(b => b.High >= 0);
    public Avalonia.Media.IBrush HeaderBrush { get; init; } = StaffCards.Neutral;
    /// <summary>Review (run 301): the header's text colour, readable on the club's accent (gold or yellow clubs get dark ink).</summary>
    public Avalonia.Media.IBrush HeaderInk { get; init; } = Avalonia.Media.Brushes.White;
    public string ChartTip { get; init; } = "";
}

/// <summary>Run 286 (S1): who handles each duty, as FM's Responsibilities lists it.</summary>
public sealed record DutyLine(string Duty, string Who, bool Yours, string Tip);

public sealed partial class StaffViewModel
{
    /// <summary>Run 286 (S1): the page's tabs, FM21's Staff screen in basketball terms.</summary>
    /// <summary>Run 307 (T4): the page's "?".</summary>
    public static readonly string[] Help =
    {
        "Overview: each department's posts and how your staff compare with the league.",
        "Your staff and Staff search: who you have, and who you could hire.",
        "Responsibilities: what you hand to your staff (training, recruiting, the press, summer signings).",
        "Training: the weekly practice calendar. Its load is the training intensity: heavier weeks risk more injuries and, in the NBA and college, grow players faster.",
        "Training · Coaches: who runs each part of practice, their stars and their workload this week.",
    };
    public string[] Tabs { get; } = { "Overview", "Your staff", "Staff search", "Responsibilities", "Training" };
    public const int OverviewTab = 0, StaffTab = 1, SearchTab = 2, DutiesTab = 3, TrainingTab = 4;
    [ObservableProperty] private int _tab;
    /// <summary>Run 307 (T4): opening the Training tab counts as looking at the practice week for Home's first-week card.</summary>
    partial void OnTabChanged(int value)
    {
        OnPropertyChanged(nameof(ShowTiles));
        if (value != TrainingTab || !Session.Employed) return;
        if (Hardwood.Core.Guide.FirstWeek.Visited(Session, "Training", AppSettings.Current.GuideProgress)) AppSettings.Current.Save();
    }
    /// <summary>H331 (run 312): the page's summary tiles show on Overview and Your staff only.</summary>
    public bool ShowTiles => Tab is OverviewTab or StaffTab;
    [ObservableProperty] private List<DepartmentPanel> _departments = new();
    [ObservableProperty] private string _overviewNote = "";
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
        _ => college ? "Watches high-school recruits and rival programs: the better his eye, the more of their real ratings you see." : "Watches other clubs' players and draft prospects: the better his eye, the more of their real ratings you see.",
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
                return $"Fitness {st.Fitness}: injury risk ×{StaffEffects.InjuryRiskFactor(t):0.00} with him, ×{StaffEffects.InjuryRiskFactor(t, st):0.00} with the post empty.";
            case StaffRole.Physio:
                return $"Medical {st.Medical}: time out injured ×{StaffEffects.RecoveryFactor(t):0.00} with him, ×{StaffEffects.RecoveryFactor(t, st):0.00} with the post empty.";
            default:
                return $"Scouting {st.Scouting}: you see {StaffEffects.ScoutingKnowledge(t) * 100:F0}% of other players' ratings with him, {StaffEffects.ScoutingKnowledge(t, st) * 100:F0}% with the post empty.";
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
                return $"Injury risk ×{StaffEffects.InjuryRiskFactor(t):0.00} · empty ×{StaffEffects.InjuryRiskFactor(t, st):0.00}";
            case StaffRole.Physio:
                return $"Time out ×{StaffEffects.RecoveryFactor(t):0.00} · empty ×{StaffEffects.RecoveryFactor(t, st):0.00}";
            default:
                return $"Sees {StaffEffects.ScoutingKnowledge(t) * 100:F0}% · empty {StaffEffects.ScoutingKnowledge(t, st) * 100:F0}%";
        }
    }

    /// <summary>Run 311: the card's chip and its tooltip sentence move together (the intensity slider, a new week).</summary>
    private void SetImpact(StaffRow r) { r.Impact = ImpactOf(r.Staff); r.ImpactChip = ImpactChipOf(r.Staff); }

    private void FillOverview()
    {
        var s = Session; var team = s.HumanTeam; bool college = s.CollegeWords;
        // Review (run 286): only the NBA's clubs all have a staff the game rates. In the pyramid a relegated club keeps its old
        // staff, which the world's summer ignores, so charting against those few would be a made-up league.
        IEnumerable<Team> league = s.InNabl ? s.ContextOf(team).Teams : new[] { team };
        string boss = team.Owner.Name.Length > 0 ? $"{team.Owner.Name} ({s.BossTitle})" : $"The {s.BossTitle}";
        var panels = new List<DepartmentPanel>();
        string chartTip = s.InNabl
            ? "Each bar is a post's key rating, out of 20. Yellow marks the league's highest, purple its lowest. An empty post reads 0."
            : college ? "Each bar is a post's key rating, out of 20. An empty post reads 0. Other programs aren't rated staff by staff, so there's no league line."
            : "Each bar is a post's key rating, out of 20. An empty post reads 0. Other clubs in this league aren't rated staff by staff, so there's no league line.";
        foreach (var d in Enum.GetValues<StaffDepartment>())
        {
            var r = StaffDepartments.Report(team, league, d);
            var people = new List<PersonDot>();
            var posts = new List<PostLine>();
            foreach (var p in r.Posts)
            {
                string role = Staff.RoleName(p.Role, college);
                if (p.Holder is { } h) people.Add(new PersonDot(Initials(h), StaffCards.RoleBrush(p.Role), false, $"{h.Name}, {role.ToLowerInvariant()} ({StaffCards.KeyName(p.Role)} {h.KeyAttribute})"));
                else people.Add(new PersonDot("", StaffCards.RoleBrush(p.Role), true, $"{role}: empty post"));
                int have = p.Holder != null ? 1 : 0;
                posts.Add(new PostLine($"{have}/{p.Allowed}", role, have < p.Allowed,
                    have < p.Allowed ? $"The {s.BossTitle} pays for {p.Allowed}; nobody holds it. Find one on the Staff search tab." : $"{p.Holder!.Name}"));
            }
            if (d == StaffDepartment.Coaching)
            {
                // The head coach is you: shown first, never empty.
                people.Insert(0, new PersonDot(Initials2(s.Coach.Name), new Avalonia.Media.SolidColorBrush(ThemeService.AccentFor(team)), false, $"{s.Coach.Name}, head coach (you)"));
                posts.Insert(0, new PostLine("1/1", "Head coach (you)", false, "You"));
            }
            int empty = r.Allowed - r.Filled;
            string bossLine = empty == 0
                ? $"{boss} is happy with the department's size: every post is filled."
                : $"{boss} pays for {r.Allowed} post{(r.Allowed == 1 ? "" : "s")} here and {empty} {(empty == 1 ? "is" : "are")} empty. An empty post works at 0: worse than any coach.";
            int headcount = r.Filled + (d == StaffDepartment.Coaching ? 1 : 0);
            var accent = ThemeService.AccentFor(team);
            var brush = new Avalonia.Media.SolidColorBrush(accent);
            var ink = new Avalonia.Media.SolidColorBrush(ThemeService.ReadableOn(accent, Avalonia.Media.Colors.White));
            string leagueName = s.ContextOf(team).Name;
            var bars = StaffDepartments.Compare(team, league, d).Select(c =>
            {
                string role = Staff.RoleName(c.Role, college);
                string tip = $"{role}: {StaffCards.KeyName(c.Role)} {c.Mine} of 20" + (c.Mine == 0 ? " (empty post)" : "")
                    + (c.High is { } hi ? $"\nLeague high {hi} ({c.HighClub}) · low {c.Low} ({c.LowClub})" : "");
                return new DeptBar(c.Short, c.Mine, c.High ?? -1, c.Low ?? -1, BarFill, tip);
            }).ToList();
            string note, rank = "";
            if (r.LeagueBest is { } best && r.LeagueAverage is { } avg)
            {
                note = $"Quality {r.Quality:0.0} of 20 (the average of its posts' key ratings): {Ordinal(r.Rank)} of {r.Of} clubs in {leagueName}. Best {r.BestClub} ({best:0.0}), average {avg:0.0}.";
                rank = $"{Ordinal(r.Rank)}/{r.Of}";
            }
            else note = college ? "Other programs aren't rated staff by staff, so there's no league chart." : "Other clubs in this league aren't rated staff by staff, so there's no league chart.";
            panels.Add(new DepartmentPanel(Name(d, college), AboutOf(d, college), $"{headcount} staff", bossLine, empty == 0, people, posts, bars, note, rank) { HeaderBrush = brush, HeaderInk = ink, ChartTip = chartTip });
        }
        Departments = panels;
        OverviewNote = $"Each bar is a post's key rating, out of 20: yellow marks the league's highest, purple its lowest. Staff wages {PlayerViewModel.Money(team.Staff.Sum(x => x.Salary))} a season ({PayrollNote}).";
        Duties = DutiesFor();
    }

    /// <summary>Review (run 301): one slate fill for every bar, so the yellow and purple ticks show on any club's colours.</summary>
    public static readonly Avalonia.Media.IBrush BarFill = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#6E8BAA"));

    /// <summary>Run 301: FM's footer buttons under the Overview ("Staff Search ›", "Responsibilities ›").</summary>
    [RelayCommand] private void OpenSearch() => Tab = SearchTab;
    [RelayCommand] private void OpenDuties() => Tab = DutiesTab;

    private static string Initials2(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? "" : parts.Length == 1 ? parts[0][..1] : $"{parts[0][0]}{parts[^1][0]}";
    }

    private static string Name(StaffDepartment d, bool college) => StaffDepartments.Name(d, college);

    private static string Ordinal(int n) => n + (n % 100 is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

    private static string AboutOf(StaffDepartment d, bool college) => d switch
    {
        StaffDepartment.Coaching => "You and your assistant: the game plan, practice and the touchline.",
        StaffDepartment.Performance => "Growth, fitness and injuries: who trains the players and who keeps them on the floor.",
        _ => college ? "Who judges recruits and rival programs for you." : "Who judges other clubs' players and the draft for you.",
    };

    /// <summary>FM's Responsibilities: each duty and who holds it now.</summary>
    private List<DutyLine> DutiesFor()
    {
        var s = Session; var t = s.HumanTeam; var d = s.Delegated; bool college = s.CollegeWords;
        string Who(StaffRole r, bool handed) => handed ? (t.Staff.FirstOrDefault(x => x.Role == r) is { } st ? $"{st.Name} ({Staff.RoleWords(r, college)})" : $"Your {Staff.RoleWords(r, college)} (post empty)") : "You";
        var list = new List<DutyLine>
        {
            new("Training: focus and intensity", Who(StaffRole.DevelopmentCoach, d.Training), !d.Training, "The Training tab, every week"),
            new("Tactics for each opponent", Who(StaffRole.AssistantCoach, t.Tactic.Auto), !t.Tactic.Auto, "The Tactics page"),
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
