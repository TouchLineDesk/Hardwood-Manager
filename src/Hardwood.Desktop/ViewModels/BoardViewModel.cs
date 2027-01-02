using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.ViewModels;

public sealed class DemandRow
{
    public string Text { get; init; } = "";
    public bool Met { get; init; }
    /// <summary>Run 360: the drawn Board pairs the colour with a tick and a word (H344).</summary>
    public string Tick => Waiting ? "·" : Met ? "✓" : "!";
    /// <summary>H494 (run 375): the season is reviewed, so nothing is "not yet".</summary>
    public bool Reviewed { get; init; }
    /// <summary>H561 (run 422): the regular season is over and the club isn't in the playoffs, so "make the playoffs" is missed before the review.</summary>
    public bool Missed { get; init; }
    /// <summary>H1115 (bug run B17): a wish that only games can answer, before the first one ("Make the playoffs, whatever it takes ✓ Being done" at 0-0).</summary>
    public bool Waiting { get; init; }
    public string State => Waiting ? "Not started" : Reviewed ? Met ? "Done" : "Not done" : Missed ? "Missed" : Met ? "Being done" : "Not yet";
    public string Icon => Waiting || Met ? "Smile" : "TriangleAlert";
    public IBrush Brush => new SolidColorBrush(Color.Parse(Waiting ? "#8B96A5" : Met ? "#3FB950" : "#D29922"));
}

/// <summary>Staff F3 (run 311): one short pill on the Job Centre for what holds your job hunt back; the sentence is its tooltip.</summary>
public sealed record JobFlag(string Text, string Tip);

public sealed class VacancyRow
{
    public required Team Team { get; init; }
    public string Name => Team.FullName;
    /// <summary>The row's full line (league · boss · record · chance): the tooltip on the row since Staff F3 (run 311).</summary>
    public string Detail { get; init; } = "";
    public string Status { get; init; } = "";
    // ---- Staff F3 (run 311, `danny-staff-keep-going-dec3`): FM's Job Centre, one row of short pills per opening. ----
    public string League { get; init; } = "";
    /// <summary>H349 (run 314): in work, what the opening is to you: "Step up", "To the pros" or "To college" (empty out of work).</summary>
    public string Move { get; init; } = "";
    public string MoveTip { get; init; } = "";
    public Avalonia.Media.IBrush MoveBrush { get; init; } = Brushes.Gray;
    public bool HasMove => Move.Length > 0;
    public string Record { get; init; } = "";
    public string Boss { get; init; } = "";
    public string BossTip { get; init; } = "";
    public string Chance { get; init; } = "";
    public Avalonia.Media.IBrush ChanceBrush { get; init; } = Brushes.Gray;
    public string ChanceTip { get; init; } = "";
    public string State { get; init; } = "";
    public Avalonia.Media.IBrush StateBrush { get; init; } = Brushes.Gray;
    public bool CanApply { get; init; }
    public bool HasOffer { get; init; }
    public required IRelayCommand Apply { get; init; }
    public required IRelayCommand Accept { get; init; }
    public required IRelayCommand Decline { get; init; }
}

/// <summary>Item M (#281): one of your club's facilities.</summary>
public sealed class FacilityRow
{
    public string Name { get; init; } = "";
    public string Pitch { get; init; } = "";
    public int Level { get; init; }
    public string LevelText { get; init; } = "";
    public string Effect { get; init; } = "";
    public string Status { get; init; } = "";
    public IBrush StatusBrush { get; init; } = Brushes.Gray;
}

/// <summary>CS7 part 2c (run 175): one of your players' grades this term.</summary>
public sealed class AcademicRow
{
    public string Name { get; init; } = "";
    public string Detail { get; init; } = "";
    public string Standing { get; init; } = "";
    public IBrush StandingBrush { get; init; } = Brushes.Gray;
    public string ButtonText { get; init; } = "";
    public required IRelayCommand Toggle { get; init; }
}

/// <summary>CS9 (run 191): one change on the college coaching carousel.</summary>
public sealed class CarouselRow
{
    public required Team Team { get; init; }
    public string Name => Team.FullName;
    public string Detail { get; init; } = "";
    public string Tag { get; init; } = "";
    public bool HasTag => Tag.Length > 0;
}

/// <summary>Run 277 (Danny's `-nonconference` note): one non-conference option in plain words.</summary>
public sealed record PlanGuideRow(string Title, string What, string Changes);

/// <summary>Item M (#281): a project the front office proposes.</summary>
public sealed class ProposalRow
{
    public string Title { get; init; } = "";
    public string Detail { get; init; } = "";
    public required IRelayCommand Approve { get; init; }
    public required IRelayCommand Decline { get; init; }
}

/// <summary>The Board page (decisions #70-74): owner, expectations, board confidence, a short card on you (the rest is on the
/// Profile page since run 278), and jobs when out of work.</summary>
public sealed partial class BoardViewModel : PageViewModel
{
    /// <summary>H561 (run 422): the club's regular season is over, its league's playoffs are drawn and it isn't in them
    /// (a 9-53 tier-5 club read "Make the playoffs · Not yet" in April). College is left to its own March pages.</summary>
    public static bool MissedPlayoffs(Hardwood.Core.Season.GameSession s, Team t)
    {
        if (!s.Employed || s.InCollege) return false;
        // Review (run 422): a club that goes straight through (seeds 1-6 past the play-in, group winners past the
        // eighth-finals, tier 2's division winners before the promotion playoff) isn't in a series yet, so the club is
        // only out once the round every qualifier plays has been drawn without it.
        if (s.InNabl)
            return s.Phase == Hardwood.Core.Season.SessionPhase.Postseason && s.Postseason is { } post
                && post.Series.Any(x => !x.Round.Contains("Play-In") && !Hardwood.Core.Season.Postseason.IsThirdPlace(x.Round))
                && !post.Series.Any(x => x.Higher == t || x.Lower == t);
        if (s.HumanLeague is not { } hl) return false;
        var cs = hl.Season;
        if (cs.Stage == Hardwood.Core.World.CompetitionSeason.RegularSeason || cs.Series.Any(x => x.HighId == t.Id || x.LowId == t.Id)) return false;
        if (hl.Profile.Key == Hardwood.Core.World.UsaPyramid.Tier2 && !cs.Series.Any(x => Hardwood.Core.World.UsaPyramid.IsPromotion(x.Round))) return false;
        int allIn = cs.GroupTables().Count == 2 ? 1 : 0;   // grouped knockouts: the group winners join at the quarter-finals
        return cs.Series.Any(x => x.RoundIndex >= allIn && !Hardwood.Core.World.UsaPyramid.IsPromotion(x.Round) && !Hardwood.Core.Season.Postseason.IsThirdPlace(x.Round));
    }

    /// <summary>The club's money (decision #88).</summary>
    [ObservableProperty] private string _finances = "";
    /// <summary>Roadmap 1: club finances as stat chips instead of one long sentence.</summary>
    [ObservableProperty] private List<Hardwood.Desktop.Controls.Chip> _financeChips = new();
    public Avalonia.Media.Color Accent => ThemeService.AccentFor(Session.HumanTeam);
    public override string Title => "Board";
    public BoardViewModel(MainViewModel shell) : base(shell) { }

    [ObservableProperty] private bool _employed;
    [ObservableProperty] private Team? _team;
    [ObservableProperty] private string _ownerName = "";
    /// <summary>"The owner", or "Athletic director" at a college program (C2).</summary>
    [ObservableProperty] private string _ownerTitle = "The owner";
    [ObservableProperty] private string _financeTitle = "Club finances";
    [ObservableProperty] private string _confidenceTitle = "Board approval rating";
    [ObservableProperty] private string _financeNote = "Revenue comes from the league, the arena, the fans and results. The owner sets the wage budget from it each summer: ambitious owners spend more, careful ones keep a margin.";
    [ObservableProperty] private string _ownerStyle = "";
    /// <summary>CS2 (run 126): the money icon for a club, a graduation cap for a college program (no money lines in college).</summary>
    [ObservableProperty] private string _financeIcon = "DollarSign";
    /// <summary>CS2 (run 126): how confidence moves, in the boss's words (the athletic director and March in college).</summary>
    [ObservableProperty] private string _confidenceNote = ProConfidenceNote;
    public const string ProConfidenceNote = "Confidence follows your pace against the target each week (faster with impatient owners), and the owner's demands. After the playoffs the board reviews the season against the goal.";
    public const string CollegeConfidenceNote = "Confidence follows your regular-season pace against the target and your place in the conference table each week (faster with an impatient athletic director). After March Madness the AD reviews the season against the goal and your seed: a run past your seed counts for a lot; conference tournament and March games don't count toward the win target.";
    [ObservableProperty] private int _patience;
    [ObservableProperty] private int _ambition;
    [ObservableProperty] private string _patienceText = "";
    [ObservableProperty] private string _ambitionText = "";
    [ObservableProperty] private string _goal = "";
    [ObservableProperty] private string _pace = "";
    public ObservableCollection<DemandRow> Demands { get; } = new();
    [ObservableProperty] private double _confidence;
    [ObservableProperty] private string _confidenceText = "";
    [ObservableProperty] private IBrush _confidenceBrush = Brushes.Gray;
    [ObservableProperty] private IReadOnlyList<LineSeries>? _confidenceTrend;
    /// <summary>H231 (run 232): which weeks the chart covers, and the step to today's number when a review moved it.</summary>
    [ObservableProperty] private string _confidenceTrendCaption = "";

    /// <summary>
    /// H231 (run 232): the weekly confidence line, ending at today's number. The weekly reviews are the line; the season's
    /// review (and the owner's demands) move confidence between them, so the Board showed "Under pressure (45/100)" over a
    /// line at 60-65: last season's weeks, without the review's drop. The chart now ends with today's value when it differs
    /// from the last weekly point, and the caption says which weeks it covers.
    /// </summary>
    public static (double[] Values, string Caption) TrendFor(JobState job, DateOnly? today = null)
    {
        var h = job.History;
        if (h.Count == 0) return (Array.Empty<double>(), "");
        var values = h.Select(x => x.Confidence).ToList();
        // H342 (run 332): out of season the weekly reviews stop, so a line that ended in April read as "ends early" on a May
        // Board: past a week since the last review, today's number is always the last point, and the caption dates it.
        bool late = today is { } d && d.DayNumber - h[^1].Date.DayNumber > 7;
        bool stepped = late || Math.Abs(h[^1].Confidence - Math.Round(job.Confidence, 1)) >= 0.5;
        if (stepped) values.Add(Math.Round(job.Confidence, 1));
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        string caption = $"Weekly, {h[0].Date.ToString("MMM d, yyyy", inv)} to {h[^1].Date.ToString("MMM d, yyyy", inv)}"
            + (late ? $"; the last point is today's {job.Confidence:0} ({today!.Value.ToString(today.Value.Year == h[^1].Date.Year ? "MMM d" : "MMM d, yyyy", inv)})." : stepped ? $"; the last point is today's {job.Confidence:0}." : ".");
        return (values.ToArray(), caption);
    }

    /// <summary>H381 (run 332): the chart's y-range: the line's own range padded by 10, at least 30 wide, inside 0–100, so a
    /// fall from 62 to 43 reads as a fall rather than a flat line on a 0–100 axis.</summary>
    public static (double Min, double Max) AxisFor(IReadOnlyList<double> values)
    {
        if (values.Count == 0) return (0, 100);
        double lo = Math.Max(0, values.Min() - 10), hi = Math.Min(100, values.Max() + 10);
        if (hi - lo < 30)
        {
            double mid = (lo + hi) / 2;
            lo = Math.Max(0, mid - 15); hi = Math.Min(100, lo + 30); lo = Math.Max(0, hi - 30);
        }
        return (lo, hi);
    }
    [ObservableProperty] private double _confidenceMinY;
    [ObservableProperty] private double _confidenceMaxY = 100;
    [ObservableProperty] private bool _hasTrend;
    /// <summary>Roadmap 4, the assistant explains why: what's pushing confidence up or down this week, and where it's heading.</summary>
    [ObservableProperty] private List<Hardwood.Desktop.Controls.Chip> _confidenceDrivers = new();
    [ObservableProperty] private string _confidenceHeading = "";
    [ObservableProperty] private string _confidenceRecent = "";

    [ObservableProperty] private string _coachName = "";
    [ObservableProperty] private double _reputation;
    /// <summary>Run 278 (Danny's `-coach-profile` note): the coach's own records live on the Profile page; the Board keeps a
    /// short card (name, reputation, resign) with a link there.</summary>
    [ObservableProperty] private string _profileLink = "";
    [RelayCommand] private void OpenProfile() => Shell.Navigate("Profile");

    public ObservableCollection<VacancyRow> Vacancies { get; } = new();

    // CS9 (run 191): the college coaching carousel, the newest spring.
    public ObservableCollection<CarouselRow> CarouselRows { get; } = new();
    [ObservableProperty] private bool _hasCarousel;
    [ObservableProperty] private string _carouselTitle = "";
    [ObservableProperty] private string _carouselNote = "";
    [ObservableProperty] private bool _hasCarouselMore;
    [ObservableProperty] private bool _carouselAll;
    [ObservableProperty] private string _carouselToggle = "";
    /// <summary>The carousel panel shows 10 changes until you ask for all.</summary>
    public const int CarouselShown = 10;
    [CommunityToolkit.Mvvm.Input.RelayCommand] private void ToggleCarousel() { CarouselAll = !CarouselAll; RefreshCarousel(); }

    // Item M (#281): facilities.
    [ObservableProperty] private bool _hasFacilities;
    /// <summary>Visual run V14: the Board's two views for a pro coach, this page and the club's block.</summary>
    [ObservableProperty] private IReadOnlyList<ViewTab> _viewTabs = Array.Empty<ViewTab>();
    [ObservableProperty] private List<Hardwood.Desktop.Controls.Chip> _facilityChips = new();
    public ObservableCollection<FacilityRow> Facilities { get; } = new();
    public ObservableCollection<ProposalRow> Proposals { get; } = new();
    [ObservableProperty] private bool _hasProposals;
    [ObservableProperty] private string _proposalNote = "";
    [ObservableProperty] private string _facilityStatus = "";
    [ObservableProperty] private string _building = "";
    [ObservableProperty] private bool _hasBuilding;
    private bool _refreshing;
    [ObservableProperty] private bool _gmDecides;
    partial void OnGmDecidesChanged(bool value)
    {
        if (_refreshing) return;
        Session.DelegateFacilities(value);
        FacilityStatus = value ? "From next summer your general manager approves the projects the owner will fund." : "From next summer the proposals come to you.";
        Session.SaveNow();
    }
    [ObservableProperty] private string _status = "";

    // The career path (run 61, #651): jobs and offers while in work, and resigning.
    [ObservableProperty] private bool _hasVacancies;
    [ObservableProperty] private string _jobsTitle = "Out of work: open jobs";
    [ObservableProperty] private string _jobsNote = "";
    /// <summary>The jobs panel shows when you're out of work, or when there's an opening or offer for you.</summary>
    [ObservableProperty] private bool _showJobs;
    // Staff F3 (run 311): the Job Centre's help text, count line and pills.
    [ObservableProperty] private string[] _jobsHelp = Array.Empty<string>();
    [ObservableProperty] private string _jobsSummary = "";
    [ObservableProperty] private List<JobFlag> _jobFlags = new();
    /// <summary>Resign asks once before it acts.</summary>
    [ObservableProperty] private bool _confirmingResign;
    [ObservableProperty] private string _resignNote = "";

    [RelayCommand]
    private void Resign()
    {
        if (!Session.Employed) return;
        if (!ConfirmingResign) { ConfirmingResign = true; return; }
        ConfirmingResign = false;
        Status = Session.Resign() ?? "You have resigned. Open jobs are listed below.";
        ThemeService.Apply(Session.HumanTeam);
        Shell.AfterTick();
        Refresh();
    }

    [RelayCommand]
    private void CancelResign() => ConfirmingResign = false;

    public static (string label, string colour) Mood(double c) => Board.Mood(c, false);

    /// <summary>H631 (run 462): the one mood word every page shows: "New" until the board has five games of yours to judge,
    /// then <see cref="Board.Mood"/>.</summary>
    public static (string Label, string Colour) MoodNow(Hardwood.Core.Season.GameSession s) =>
        s.NotYetJudged ? ("New", "#8B96A5") : Board.Mood(s.Job.Confidence, WinningForMood(s));

    /// <summary>H1110 (bug run B17): a career starts with a made-up age for every arena, so "18 years old" was wrong for a real one (Denver's
    /// opened in 1999). Only an arena built in this career has an age to tell; the others say how long the owner is content with them.</summary>
    public static string ArenaAge(Hardwood.Core.Model.ClubFacilities f) => f.ArenasBuilt > 0 ? f.ArenaYears <= 1 ? "brand new" : Drawn.Plural(f.ArenaYears - 1, "year") + " old"   // the summer that opens it already counts one
        : f.ArenaYears >= Hardwood.Core.Season.Franchise.ArenaLife ? "due for a new one" : $"good for about {Drawn.Plural(Hardwood.Core.Season.Franchise.ArenaLife - f.ArenaYears, "more year")}";

    /// <summary>H1114 (bug run B17): only the league's games count towards the first five; a club abroad or in the lower tiers can have played more.</summary>
    internal static string LeagueGames(Hardwood.Core.Season.GameSession s) => s.Abroad && !s.InCollege ? "league games" : "games";

    /// <summary>H608 (run B4): the mood word for everything under 35, so the gauge's and the bar's legends say what the page's big word says
    /// ("25 Under pressure" stood over "0–32 Sack zone · 32–35 Critical").</summary>
    internal static string LowWord(Hardwood.Core.Season.GameSession s) => Board.Mood(0, WinningForMood(s)).Label;

    /// <summary>H70 (run 123): "Critical" needs a losing record; before a ball is bounced, last season's record counts.</summary>
    public static bool WinningForMood(Hardwood.Core.Season.GameSession s) =>
        s.MyRecord is { Games: > 0 } r ? r.Wins >= r.Losses : s.Job.LastSeasonWinning ?? false;

    /// <summary>CS2: the college regular season is over once the conference tournaments have begun.</summary>
    internal static bool RegularSeasonOver(Hardwood.Core.Season.GameSession s) =>
        s.World.College!.Season.Games.Any(g => !Hardwood.Core.College.CollegeWorld.IsRegularSeason(g));

    private static string LowerFirst(string x) => x.Length == 0 ? x : char.ToLowerInvariant(x[0]) + x[1..];

    /// <summary>
    /// H23: the season's line. In season, the pace over the regular season; once the regular season is over (or the record
    /// passes its length, as college tournament games do) the finished record against the target.
    /// H314 (run 375): never "met" or "missed": the playoffs decide the goal, and the review says so.
    /// </summary>
    public static string PaceLine(int wins, int losses, int seasonGames, int? target, bool seasonOver, string done = "Finished")
    {
        int games = wins + losses;
        if (games == 0) return seasonOver ? "No games played this season." : "The season hasn't started.";
        if (seasonOver || games >= seasonGames)
            return target is { } tw
                ? $"{done} {wins}-{losses}, {(wins == tw ? "on" : $"{Math.Abs(wins - tw)} {(wins > tw ? "past" : "short of")}")} the {tw}-win target"
                : $"{done} {wins}-{losses}";
        return $"{wins}-{losses}: on pace for {(double)wins / games * seasonGames:0} wins of {seasonGames}";
    }

    /// <summary>Hired this season after your club's regular season ended (H249, run 248: the rule lives on the session).</summary>
    private static bool HiredAfterSeason(Hardwood.Core.Season.GameSession s) => s.HiredAfterSeason();

    public override void Refresh()
    {
        var s = Session; var job = s.Job; var coach = s.Coach;
        Employed = s.Employed;
        Team = s.Employed ? s.HumanTeam : null;
        if (s.Employed)
        {
            var t = s.HumanTeam; var o = t.Owner; var rec = s.MyBoardRecord; var ctx = s.ContextOf(t);
            OwnerName = o.Name; OwnerStyle = o.Style; Patience = o.Patience; Ambition = o.Ambition;
            // H169 (run 172): the bars say what they're out of, and each has the word its style uses.
            PatienceText = $"{o.Patience} of 20 · {o.PatienceWord}"; AmbitionText = $"{o.Ambition} of 20 · {o.AmbitionWord}";
            var e = job.Current;
            Goal = e == null ? "" : $"{Board.Upper(Board.GoalText(e, ctx))} · " + (e.Survive ? $"the owner hopes for about {e.TargetWins} wins; the table decides" : $"about {e.TargetWins} wins needed");
            bool over = s.Phase is Hardwood.Core.Season.SessionPhase.Postseason or Hardwood.Core.Season.SessionPhase.Offseason;
            if (s.MyLeagueGamesLeft) over = false;   // H318 (run 324): abroad, the NBA's calendar isn't your league's
            bool hiredAfter = HiredAfterSeason(s) && (over || rec.Games >= ctx.SeasonGames);
            Pace = hiredAfter
                ? $"Last season, before you came: {rec.Wins}-{rec.Losses}"
                : PaceLine(rec.Wins, rec.Losses, ctx.SeasonGames, e?.TargetWins, over || (s.InCollege && RegularSeasonOver(s)));
            // CS2 (run 126): the target covers the regular season; say so in college.
            if (s.InCollege && rec.Games > 0 && !hiredAfter) Pace = "Regular season " + LowerFirst(Pace);
            // K70 (run 336): once the season is reviewed, the line is the review's verdict (a champion short of its win
            // target read "missed by 4").
            bool reviewed = !hiredAfter && e?.Achieved != null;
            if (reviewed && Board.GoalMet(e, ctx) is { } met)
                Pace = $"Finished {rec.Wins}-{rec.Losses} · {(Board.MetByGoingUp(e, s.InCollege) ? "short of the goal, but going up" : met ? "goal met" : "goal missed")}" + (met || e!.TargetWins <= rec.Wins ? "" : $" · {e.TargetWins - rec.Wins} short of {e.TargetWins} wins");
            Demands.Clear();
            if (e != null)
            {
                // H834 (run 550): next season's demands aren't judged on the season before you came.
                bool before = s.HiredForNextSeason;
                bool missedPlayoffs = !before && e.Achieved == null && MissedPlayoffs(s, t);
                foreach (var d in e.Demands)
                {
                    bool gone = d == Demand.MakePlayoffs && (missedPlayoffs || s.PlayoffsReached == SeasonGoal.PlayIn);   // third place: the playoffs are gone (run 552)
                    Demands.Add(new DemandRow { Reviewed = e.Achieved != null, Missed = gone, Waiting = d != Demand.StayUnderTax && e.Achieved == null && !gone && s.PlayoffsReached == null && (before || s.MyJudgedRecord.Wins + s.MyJudgedRecord.Losses == 0), Text = Board.Describe(d, e, t), Met = !gone && !before && Board.Meeting(d, ctx, t, s.MyStats, s.Today, s.MyJudgedRecord.Wins, s.MyJudgedRecord.Wins + s.MyJudgedRecord.Losses, e.Achieved ?? s.PlayoffsReached, e.WagesSigned) });   // H845 (run 552): in the playoffs, "make the playoffs" is done; H287: the result once reviewed
                }
            }
            Confidence = job.Confidence;
            var (label, colour) = MoodNow(s);
            ConfidenceText = $"{label} ({job.Confidence:0}/100)";
            ConfidenceBrush = new SolidColorBrush(Color.Parse(colour));
            var m = t.Money;
            static string M(long v) => Hardwood.Core.Season.Budgets.Money(v);   // H98 (run 109): one money format everywhere
            // Bug hunt H45 (run 84): in the summer the deals that are up (and leave unless renewed) aren't spent, the way
            // Transactions, Offseason and the inbox count them (GameSession.MyBudgetLine); they're named under the chip.
            var expiring = s.MyExpiring;
            long upWages = expiring.Sum(p => p.Contract?.Salary ?? 0);
            long wages = expiring.Count > 0 ? s.MyCommittedWages : Hardwood.Core.Season.ContractMarket.Payroll(t);
            string wagesNote = expiring.Count > 0
                ? $"committed of a {M(m.WageBudget)} budget (not counting {M(upWages)} of {expiring.Count} expiring)"
                : $"of a {M(m.WageBudget)} budget";
            Finances = $"Revenue {M(m.Revenue)} a season" + (m.Parachute > 0 ? $" + parachute {M(m.Parachute)}" : "") + $" · wage budget {M(m.WageBudget)} · wages {M(wages)} · "
                       + $"transfer budget {M(m.TransferBudget)} · bank balance {M(m.Balance)} · fan base {m.FanBase:0}/100";
            FinanceChips = new List<Hardwood.Desktop.Controls.Chip>
            {
                // D81 (run 169): revenue includes what your prices add or cost.
                new("Revenue", M(m.Revenue + Hardwood.Core.Season.Business.Change(m)), Hardwood.Core.Season.Business.Change(m) is var bc && bc != 0 ? $"a season · {(bc > 0 ? "+" : "-")}{M(Math.Abs(bc))} from your prices" : "a season", "team"),
                // H144 (run 229): a relegated club's parachute is its own line, so the bank's swing is explained.
                new("Parachute", M(m.Parachute), ParachuteNote(m), "team"),
                new("Wages", M(wages), wagesNote, wages > m.WageBudget ? "bad" : wages > m.WageBudget * 0.95 ? "warn" : "good"),
                new("Wage room", M(Math.Max(0, m.WageBudget - wages)), wages > m.WageBudget ? $"{M(wages - m.WageBudget)} over" : "to spend on wages", wages > m.WageBudget ? "bad" : ""),
                new("Transfer budget", M(m.TransferBudget), "for transfer fees"),
                new("Bank", M(m.Balance), m.Balance < 0 ? "in debt" : "balance", m.Balance < 0 ? "bad" : ""),
                new("Fan base", $"{m.FanBase:0}", "out of 100", m.FanBase >= 70 ? "good" : m.FanBase < 35 ? "warn" : ""),
            };
            if (m.Parachute <= 0) FinanceChips = FinanceChips.Where(c => c.Label != "Parachute").ToList();
            OwnerTitle = s.InCollege ? "Athletic director" : "The owner";
            FinanceTitle = s.InCollege ? "The program" : "Club finances";
            FinanceIcon = s.InCollege ? "GraduationCap" : "DollarSign";
            ConfidenceTitle = s.InCollege ? "AD approval rating" : "Board approval rating";
            ConfidenceNote = s.InCollege ? CollegeConfidenceNote : ProConfidenceNote;
            FinanceNote = s.InCollege
                ? "College players are paid nothing (the classic era): the program's pull is its prestige, its conference and its winning. The athletic director judges the season by March Madness."
                : "Revenue comes from the league, the arena, the fans and results. The owner sets the wage budget from it each summer: ambitious owners spend more, careful ones keep a margin.";
            if (s.InCollege) FinanceChips = ProgramChips(s);
            // H180 (run 172): the record of a season you were hired after isn't yours, so nothing is judged on it.
            // K70 (run 336): the weekly drift runs in the regular season only, so after the review there's no pace to show.
            var outlook = HiredAfterSeason(s) || reviewed ? null : Board.Outlook(job, ctx, t, rec.Wins, rec.Losses, s.MyStats, s.Today, s.MyLastInDivision, s.MyConferenceRace);
            ConfidenceDrivers = outlook == null ? new() : DriverChips(outlook);
            ConfidenceHeading = reviewed
                ? "Season reviewed · weekly judging resumes with next season's games."
                : outlook == null
                ? $"The {(s.InCollege ? "athletic director" : "board")} starts judging the season after five {LeagueGames(s)}."
                : $"Heading toward {outlook.Level:0} (now {job.Confidence:0}): each week it closes {outlook.Rate * 100:0}% of the gap. "
                  + (o.Impatient ? $"An impatient {s.BossTitle}: it moves fast." : o.IsPatient ? $"A patient {s.BossTitle}: it moves slowly." : "");
            ConfidenceRecent = Recent(job);
            RefreshFacilities();
            RefreshBusiness();
            RefreshProgram();
            RefreshAcademics();
            AsDrawn = !s.InCollege;   // run 360
            if (AsDrawn) FillAsDrawn(outlook, reviewed, hiredAfter || HiredAfterSeason(s), over);
            // Run 527: the weekly drift runs in the regular season only, so past it the gauge has no heading.
            bool regularDone = over || rec.Games >= ctx.SeasonGames || (s.InCollege && RegularSeasonOver(s));
            FillHotSeat(regularDone ? null : outlook, reviewed, hiredAfter || HiredAfterSeason(s));
            HasTrend = job.History.Count >= 2;
            var (trend, caption) = TrendFor(job, s.Today);
            (ConfidenceMinY, ConfidenceMaxY) = AxisFor(trend);
            ConfidenceTrend = HasTrend ? new[] { new LineSeries { Name = s.InCollege ? "AD approval rating" : "Board approval rating", Values = trend, Color = ThemeService.Accent, Emphasis = true } } : null;
            ConfidenceTrendCaption = HasTrend ? caption : "";
        }

        else { HasFacilities = false; HasBusiness = false; HasProgram = false; AsDrawn = false; HasHotSeat = false; }
        OlderPanels = Employed && !AsDrawn;
        CoachName = coach.Name;
        Reputation = coach.Reputation;
        ProfileLink = s.InCollege ? "Your record, honours, coaching tree and rival coaches are on your Profile page." : "Your record, honours and job history are on your Profile page.";

        Vacancies.Clear();
        bool summer = s.Phase == Hardwood.Core.Season.SessionPhase.Offseason;
        // H167 (run 144): out of work, the jobs most likely to answer come first (offers, applications, then by hire chance);
        // the list opened on NBA long shots while the programs that would consider a sacked college coach sat below them.
        var listed = s.LiveVacancies.Where(v => !s.Employed || v.WhileEmployed);
        if (!s.Employed)
            listed = listed.OrderBy(v => v.Status switch { "offered" => 0, "applied" => 1, _ => 2 })
                .ThenByDescending(v => s.FindTeam(v.TeamId) is { } vt ? s.HireChanceFor(vt) : 0).ToList();
        foreach (var v in listed)
        {
            var t = s.FindTeam(v.TeamId)!;
            var vctx = s.ContextOf(t);
            double chance = s.HireChanceFor(t); // H167; H194 (run 182): in work too, as the club decides on it
            var vrec = s.RecordOf(t);   // H1030 (run B5): a club just promoted has no row in last season's NBA table
            int id = v.TeamId;
            bool college = s.IsCollegeProgram(t);
            string status = s.WaitingStatus(v) ?? v.Status switch // H124 (run 254): the wait after a sacking
            {
                "applied" => summer ? "Applied · they answer at the next step of the summer" : $"Applied · decision by {v.DecideOn:MMM d}",
                "offered" => (v.Approach ? "They came to you! " : "Offer! ") + (summer ? "Answer before the season starts" : $"Answer by {v.DecideOn:MMM d}"),
                _ => $"Open since {v.Opened:MMM d}",
            };
            var move = s.MoveKind(t); // H349 (run 314)
            Vacancies.Add(new VacancyRow
            {
                Team = t,
                League = vctx.Name + s.GoingDownNote(t), Record = $"{vrec.Wins}-{vrec.Losses}",
                Move = s.DropsToMyLevel(t) ? "Going down" : move switch { Hardwood.Core.Season.JobMove.StepUp => "Step up", Hardwood.Core.Season.JobMove.ToPros => "To the pros", Hardwood.Core.Season.JobMove.ToCollege => "To college", _ => "" },
                MoveTip = s.DropsToMyLevel(t) ? $"Relegated: next season they play no higher than {s.HumanTeam.TheFullName}" : move == Hardwood.Core.Season.JobMove.StepUp ? $"A bigger job than {s.HumanTeam.TheFullName}, on your own side"
                    : move == Hardwood.Core.Season.JobMove.None ? "" : $"Not ranked against {s.HumanTeam.TheFullName}: college and the pros aren't one ladder. This is {Hardwood.Core.Season.GameSession.MoveWords(move)}.",
                MoveBrush = s.DropsToMyLevel(t) ? StandingRow.RelegationBrush : move == Hardwood.Core.Season.JobMove.StepUp ? StandingRow.PlayoffBrush : StandingRow.PromotionBrush,
                Boss = $"{(college ? "AD" : "Owner")}: {t.Owner.Style.ToLower()}",
                BossTip = $"{(college ? "Athletic director" : "Owner")}: {t.Owner.Name} ({t.Owner.Style.ToLower()})",
                Chance = chance >= 0.6 ? "Good chance" : chance >= 0.3 ? "Worth a try" : "Long shot",
                ChanceBrush = chance >= 0.6 ? StandingRow.PlayoffBrush : chance >= 0.3 ? StandingRow.PlayInBrush : StandingRow.RelegationBrush,
                ChanceTip = "How likely they are to hire you, from your reputation against the job",
                State = v.Status switch
                {
                    // Review (run 311): an offer lapses on its date, so the date stays on the pill.
                    "offered" => (v.Approach ? "They came to you" : "Offer") + (summer ? " · by preseason" : $" · {v.DecideOn:MMM d}"),
                    "applied" => s.WaitsOutSummer || summer ? "Applied" : $"Applied · {v.DecideOn:MMM d}",
                    _ => $"Open · {v.Opened:MMM d}",
                },
                StateBrush = v.Status switch { "offered" => StandingRow.PlayoffBrush, "applied" => StandingRow.PromotionBrush, _ => StaffCards.Neutral },
                // H183 (run 176): a college opening's boss is its athletic director, not an owner.
                Detail = $"{vctx.Name} · {(s.IsCollegeProgram(t) ? "AD" : "owner")}: {t.Owner.Name} ({t.Owner.Style.ToLower()}) · {vrec.Wins}-{vrec.Losses} · " + (chance >= 0.6 ? "good chance" : chance >= 0.3 ? "worth a try" : "long shot"),
                Status = status,
                CanApply = v.Status == "open", HasOffer = v.Status == "offered",
                Apply = new RelayCommand(() => { Status = Session.Apply(id) ?? ""; Refresh(); Shell.AfterTick(); }),   // run 311: the row's pill says "Applied"
                Accept = new RelayCommand(() => { Status = Session.AcceptOffer(id) ?? "You have a new job."; ThemeService.Apply(Session.HumanTeam); Shell.AfterTick(); Refresh(); }),
                Decline = new RelayCommand(() => { Session.DeclineOffer(id); Status = "Offer declined."; Refresh(); }),
            });
        }
        HasVacancies = Vacancies.Count > 0;
        RefreshCarousel();
        RefreshPlan();
        ShowJobs = !s.Employed || HasVacancies || s.LosingSeasonJobsNote().Length > 0; // H281: the reason shows with no openings too
        // H349 (run 314): a step up only on your own side; jobs across (college ↔ pros) are called a move.
        bool allUps = Vacancies.All(v => v.Move == "Step up");
        JobsTitle = s.Employed ? (allUps ? "Your career: bigger jobs" : "Your career: open jobs") : "Out of work: open jobs";
        JobsNote = s.Employed
            ? (HasVacancies ? (allUps ? $"These clubs changed coach and would be a step up from {s.HumanTeam.TheFullName}."
                  : $"These changed coach. \"Step up\" marks a bigger job on your own side; \"{(s.InCollege ? "To the pros" : "To college")}\" a move across, which isn't ranked against {s.HumanTeam.TheFullName}.")
              + " Apply without leaving your job; if an offer comes and you accept it, you move at once and your history goes with you. Openings close when the new season starts."
              + (s.InCollege && s.Coach.Reputation < Hardwood.Core.Season.GameSession.CollegeToProReputation
                  ? " Pro clubs hire college coaches with a record: titles and deep March runs build the reputation they look for." : "") + " " : "")
              + s.LosingSeasonJobsNote() // H281 (run 269): the panel shows with no openings too, for this line
            // H220 (run 212): an empty list says so, rather than showing nothing under the title.
            : (HasVacancies ? "" : "No openings right now. Clubs post them when they change coach, and most come in the spring. ")
              + "Clubs that change coach post openings here. Apply, wait for a decision, then accept or decline an offer. Keep pressing Continue while you wait: the computer runs every team."
              + (s.World.College == null ? ""
                  : summer ? " College programs posted theirs when the season ended; more open as their coaches move."
                  : " College programs post theirs at the end of the season.")
              + (s.RecentlySackedFromCollege && s.Coach.Reputation < Hardwood.Core.Season.GameSession.SackedCollegeCoachProReputation
                  ? " Pro clubs rarely hire a college coach straight after a sacking: a college program is the likelier way back." : "")
              + (s.SackingNote() is { Length: > 0 } wait ? " " + wait : ""); // H124 (run 254)
        // Staff F3 (run 311, `danny-staff-keep-going-dec3`): FM's Job Centre. The note above is the "?" button's text; on the
        // panel stand one line of counts and short pills for what holds you back (each pill's sentence is its tooltip).
        JobsHelp = new[] { JobsNote };
        // Review (run 311): counted from the openings' own states, so "open" is only the ones you can still apply to.
        int open = Vacancies.Count(v => v.CanApply), offers = Vacancies.Count(v => v.HasOffer), applied = Vacancies.Count - open - offers;
        JobsSummary = HasVacancies ? $"{open} open · {applied} applied · {offers} offer{(offers == 1 ? "" : "s")}" : "No openings";
        var flags = new List<JobFlag>();
        if (s.ClubsWaiting)
            flags.Add(new JobFlag(s.WaitsOutSummer ? "Clubs wait: summer" : $"Clubs wait: {s.Job.ClubsWaitUntil:MMM d}", s.SackingNote()));
        else if (s.SackingNote() is { Length: > 0 } top)
            flags.Add(new JobFlag($"Top clubs: rep {Hardwood.Core.Season.GameSession.SackedProReputation:0}+", top));
        // U1 (run 477): the NBA's bar, when it holds you back and an opening (or an out-of-work search) makes it matter.
        if ((HasVacancies || !s.Employed) && s.StandingBarNote() is { Length: > 0 } bar
            && !(s.Employed && s.PyramidLevelOf(s.HumanTeam) == 1))
            flags.Add(new JobFlag($"NBA: rep {Hardwood.Core.Season.GameSession.NbaBenchReputation:0}+", bar));
        if (s.LosingSeasonJobsNote() is { Length: > 0 } losing)
            flags.Add(new JobFlag("Losing season: no NBA", losing));
        if (s.Employed && HasVacancies && s.InCollege && s.Coach.Reputation < Hardwood.Core.Season.GameSession.CollegeToProReputation)
            flags.Add(new JobFlag($"Pro clubs: rep {Hardwood.Core.Season.GameSession.CollegeToProReputation:0}+", "Pro clubs hire college coaches with a record: titles and deep March runs build the reputation they look for."));
        if (!s.Employed && s.RecentlySackedFromCollege && s.Coach.Reputation < Hardwood.Core.Season.GameSession.SackedCollegeCoachProReputation)
            flags.Add(new JobFlag("Pros: long shot", "Pro clubs rarely hire a college coach straight after a sacking: a college program is the likelier way back."));
        JobFlags = flags;
        ResignNote = !s.Employed ? "" : ConfirmingResign
            ? $"Resign as head coach of {s.HumanTeam.TheFullName}? You'll be out of work (reputation −2) and can apply for open jobs."
            : "Bigger clubs and programs come for coaches who beat expectations. You can also resign and look for work.";
    }

    partial void OnConfirmingResignChanged(bool value) { if (Session.Employed) ResignNote = value
        ? $"Resign as head coach of {Session.HumanTeam.TheFullName}? You'll be out of work (reputation −2) and can apply for open jobs."
        : "Bigger clubs and programs come for coaches who beat expectations. You can also resign and look for work."; }

    // CS7 (run 170, K19): the college program's boosters and facilities.
    [ObservableProperty] private bool _hasProgram;
    [ObservableProperty] private List<Hardwood.Desktop.Controls.Chip> _programBuildChips = new();
    [ObservableProperty] private string _programAppeal = "";
    /// <summary>CS7 part 2b (run 173): how prestige's memory moves it (three seasons since K27 A, run 441).</summary>
    [ObservableProperty] private string _programPrestige = "";
    [ObservableProperty] private string _programStatus = "";
    [ObservableProperty] private string _programLastSummer = "";
    [ObservableProperty] private string _buildGymText = "";
    [ObservableProperty] private string _buildArenaText = "";
    [ObservableProperty] private string _buildGymTip = "";
    [ObservableProperty] private string _buildArenaTip = "";
    [ObservableProperty] private bool _canBuildGym;
    [ObservableProperty] private bool _canBuildArena;

    [RelayCommand] private void BuildGym() { ProgramStatus = Session.BuildProgramFacility(Hardwood.Core.Model.FacilityKind.Practice); Refresh(); }
    [RelayCommand] private void BuildArena() { ProgramStatus = Session.BuildProgramFacility(Hardwood.Core.Model.FacilityKind.Arena); Refresh(); }

    private static string Cap(string w) => w.Length == 0 ? w : char.ToUpperInvariant(w[0]) + w[1..];

    // Run 192 (slice 2 of the revised launch plan): a college coach plans next season's non-conference schedule with the AD (the Board page scrolls; the Schedule page's side column didn't have the room).
    public const string MixDraw = "The conference office's draw";
    public const string MixBuy = "Buy games: 5 at home";
    public const string MixTough = "Home-and-homes: 3 series";
    public string[] PlanMixes { get; } = { MixDraw, MixBuy, MixTough };
    [ObservableProperty] private bool _hasPlan;
    [ObservableProperty] private string _planTitle = "";
    [ObservableProperty] private string? _planMix;
    /// <summary>Run 393 (I2): this season's holiday events in one line (the Invitationals page has the bids and brackets).</summary>
    [ObservableProperty] private string _planEvents = "";
    [ObservableProperty] private string _planEffect = "";
    [ObservableProperty] private string _planNow = "";
    [ObservableProperty] private string _planSeries = "";
    // Run 277 (Danny's Dec 1 note `-nonconference`): every choice explained, in this program's own numbers, with a pick.
    [ObservableProperty] private string _planStanding = "";
    [ObservableProperty] private string _planRecommendation = "";
    [ObservableProperty] private string _planWhy = "";
    [ObservableProperty] private string _planUnchanged = "";
    [ObservableProperty] private bool _planGuideOpen;
    public ObservableCollection<PlanGuideRow> PlanGuideRows { get; } = new();
    private Hardwood.Core.College.NonConferenceGuide? _guide;
    public string PlanGuideToggleText => PlanGuideOpen ? "Hide how these choices work" : "How these choices work";
    partial void OnPlanGuideOpenChanged(bool value) => OnPropertyChanged(nameof(PlanGuideToggleText));
    [RelayCommand] private void TogglePlanGuide() => PlanGuideOpen = !PlanGuideOpen;

    /// <summary>Run 277: sets the plan to the guide's pick (the mix; holiday events are bid for on the Invitationals page).</summary>
    [RelayCommand]
    private void UsePlanRecommendation()
    {
        if (_guide is not { } g) return;
        PlanMix = g.RecommendedMix switch { Hardwood.Core.College.ScheduleMix.BuyGames => MixBuy, Hardwood.Core.College.ScheduleMix.Tough => MixTough, _ => MixDraw };
    }

    /// <summary>Run 393: the Invitationals page.</summary>
    [RelayCommand] private void OpenInvitationals() => Shell.Navigate("Invitationals");
    private bool _planLoading;

    partial void OnPlanMixChanged(string? value) => SavePlan();

    private void SavePlan()
    {
        if (_planLoading || Session is not { } s || s.World.College is not { } c || !HasPlan) return;
        var books = s.HumanTeam.Money.Program;
        var plan = books.Schedule ??= new Hardwood.Core.College.NonConferencePlan();
        plan.Mix = PlanMix switch { MixBuy => Hardwood.Core.College.ScheduleMix.BuyGames, MixTough => Hardwood.Core.College.ScheduleMix.Tough, _ => Hardwood.Core.College.ScheduleMix.Balanced };
        PlanEffect = EffectText(plan.Mix);
    }

    /// <summary>Run 393 (I2): the coached program's invitationals this season, or its bids for the coming one.</summary>
    private static string EventsLine(Hardwood.Core.Season.GameSession s, Hardwood.Core.College.CollegeWorld c, int me)
    {
        var playing = c.EventsOf(c.Season.Year).Where(e => c.Season.InvitationalFields.TryGetValue(e.Key, out var f) && f.Contains(me)).ToList();
        int season = Hardwood.Core.College.CollegeWorld.InvitationalSeason(s.Today);
        var bids = c.MyBids(me, season).Where(b => b.Status is not Hardwood.Core.College.BidStatus.TurnedDown).ToList();
        string Bid(Hardwood.Core.College.InvitationalBid b) => $"{Hardwood.Core.College.CollegeWorld.EventOf(b.Event)!.Name} ({b.Status switch { Hardwood.Core.College.BidStatus.Accepted => "in", Hardwood.Core.College.BidStatus.Waitlist => "waitlist", Hardwood.Core.College.BidStatus.Queued => "backup", _ => "bid out" }})";
        if (season > c.Season.Year)
            return bids.Count > 0 ? $"{season}-{(season + 1) % 100:00}: {string.Join(", ", bids.Select(Bid))}." : $"No bids yet for {season}-{(season + 1) % 100:00}.";
        return playing.Count > 0 ? $"This season: {string.Join(" and ", playing.Select(e => e.Name))}." : "No invitationals this season.";
    }

    /// <summary>Run 277: the chosen mix's own line from the guide (its numbers), else the fixed text.</summary>
    private string EffectText(Hardwood.Core.College.ScheduleMix mix) =>
        _guide is { } g ? g.Mixes[mix switch { Hardwood.Core.College.ScheduleMix.BuyGames => 1, Hardwood.Core.College.ScheduleMix.Tough => 2, _ => 0 }].Changes : FixedEffectText(mix);

    private static string FixedEffectText(Hardwood.Core.College.ScheduleMix mix) => mix switch
    {
        Hardwood.Core.College.ScheduleMix.BuyGames => "Five low-majors (prestige under 40/100) are paid to come to your gym: near-certain wins. The AD expects one more win, and they barely move your rating, so your strength of schedule falls.",
        Hardwood.Core.College.ScheduleMix.Tough => "Three power programs (prestige B or better), one game this season and the return next season. The AD allows one win for them; a win moves your rating most, and your strength of schedule rises.",
        _ => "The conference office fills the dates, leaning to home games against smaller names. The AD's target is set as usual.",
    };

    private void RefreshPlan()
    {
        var s = Session;
        HasPlan = s != null && s.Employed && s.InCollege && s.World.College != null;
        if (!HasPlan) return;
        var c = s!.World.College!;
        int me = s.HumanTeam.Id, next = c.Season.Year + 1;
        var plan = s.HumanTeam.Money.Program.Schedule;
        _guide = c.ScheduleGuide(me);
        PlanGuideRows.Clear();
        if (_guide is { } g)
        {
            foreach (var o in g.Mixes) PlanGuideRows.Add(new PlanGuideRow(o.Title, o.What, o.Changes));
            PlanGuideRows.Add(new PlanGuideRow(g.Holiday.Title, g.Holiday.What, g.Holiday.Changes));
            PlanGuideRows.Add(new PlanGuideRow(g.Showcase.Title, g.Showcase.What, g.Showcase.Changes));
        }
        PlanStanding = _guide?.Standing ?? "";
        PlanRecommendation = _guide?.Recommendation ?? "";
        PlanWhy = _guide?.Why ?? "";
        PlanUnchanged = _guide?.Unchanged ?? "";
        _planLoading = true;
        PlanTitle = $"Your non-conference schedule for {next}-{(next + 1) % 100:00}";
        PlanMix = plan?.Mix switch { Hardwood.Core.College.ScheduleMix.BuyGames => MixBuy, Hardwood.Core.College.ScheduleMix.Tough => MixTough, _ => MixDraw };
        _planLoading = false;
        PlanEffect = EffectText(plan?.Mix ?? Hardwood.Core.College.ScheduleMix.Balanced);
        PlanEvents = EventsLine(s, c, me);
        var st = c.ScheduleStrength(me);
        string slate = c.NonConferenceSummary(me);
        PlanNow = slate.Length == 0 ? "" : $"This season: {slate}" + (st is { } x ? $" Strength of schedule {Hardwood.Core.Presentation.GameCalls.Ordinal(x.Rank)} of {x.Of} (non-conference {Hardwood.Core.Presentation.GameCalls.Ordinal(x.NonConfRank)})." : "");
        var returns = plan?.Series.Where(x => x.FirstYear == c.Season.Year).ToList() ?? new();
        PlanSeries = returns.Count == 0 ? "" : "Returns next season: " + string.Join(", ", returns.Select(x => $"{(x.HomeFirst ? "at" : "vs")} {c.Program(x.OpponentId)?.FullName}")) + ".";
    }

    /// <summary>CS9 (run 191): the newest spring's coaching changes. In college your conference and your rivals come first,
    /// then the biggest jobs; each row says who left, why, and who came in.</summary>
    private void RefreshCarousel()
    {
        var s = Session;
        CarouselRows.Clear();
        var spring = s.LatestCarousel;
        HasCarousel = s.World.College != null && spring.Count > 0 && (s.InCollege || !s.Employed);   // H223 (run 229): not on a pro club's Board
        if (!HasCarousel) return;
        var cw = s.World.College!;
        bool mine = s.Employed && s.InCollege;
        string? conf = mine ? cw.ConferenceOf[s.HumanTeam.Id] : null;
        var rivals = mine ? cw.RivalsOf(s.HumanTeam.Id).Select(r => r.RivalId).ToHashSet() : new HashSet<int>();
        bool Ours(Hardwood.Core.Season.CarouselMove m) => rivals.Contains(m.ProgramId) || (conf != null && cw.ConferenceOf.GetValueOrDefault(m.ProgramId) == conf);
        var ordered = spring.Where(m => s.FindTeam(m.ProgramId) != null)
            .OrderByDescending(m => m.Why == "you" || (mine && m.ProgramId == s.HumanTeam.Id))
            .ThenByDescending(Ours)
            .ThenByDescending(m => s.CarouselSize(s.FindTeam(m.ProgramId)!)).ToList();
        foreach (var m in CarouselAll ? ordered : ordered.Take(CarouselShown))
        {
            var t = s.FindTeam(m.ProgramId)!;
            string line = s.CarouselLine(m);
            string detail = line.StartsWith(t.FullName + ": ") ? line[(t.FullName.Length + 2)..] : line;
            CarouselRows.Add(new CarouselRow
            {
                Team = t, Detail = UpperFirst(detail),
                Tag = rivals.Contains(m.ProgramId) ? "Rival" : Ours(m) ? Hardwood.Core.College.CollegeWorld.Conferences.First(c => c.Key == conf).Short : "",
            });
        }
        int fired = spring.Count(m => m.Why is "fired" or "you"), retired = spring.Count(m => m.Why == "retired"), left = spring.Count(m => m.Why == "left"), nba = spring.Count(m => m.Why == "nba");
        CarouselTitle = $"The coaching carousel, spring {spring[0].Year}";
        CarouselNote = $"{spring.Count} programs changed head coach: {fired} let go, {retired} retired, {left} hired away by bigger jobs" + (nba > 0 ? $", {nba} hired by the NBA." : ".")
            + (mine ? " Your conference and your rivals first, then the biggest jobs." : " The biggest jobs first.");
        HasCarouselMore = ordered.Count > CarouselShown;
        CarouselToggle = CarouselAll ? "Show fewer" : $"Show all {ordered.Count}";
    }

    private static string UpperFirst(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private void RefreshProgram()
    {
        var s = Session;
        HasProgram = s.HasProgramBuilding;
        if (!HasProgram) return;
        var t = s.HumanTeam; var b = s.MyProgramBooks; var f = t.Money.Facilities;
        string M(long v) => Hardwood.Core.College.ProgramBuilding.Money(v);
        string Built(Hardwood.Core.Model.FacilityKind k) => Hardwood.Core.College.ProgramBuilding.Built(t, k) is var n && n > 0 ? $"+{n} built" : "as you found it";
        string Pending(Hardwood.Core.Model.FacilityKind k) => b.Pending == k ? " · next level opens next summer" : "";
        ProgramBuildChips = new List<Hardwood.Desktop.Controls.Chip>
        {
            new("Booster fund", M(b.Fund), Hardwood.Core.College.NewArena.Pledged(b) is > 0 and var pledged ? pledged == b.Fund ? "all pledged to the new arena" : $"{M(pledged)} pledged to the new arena" : b.LastGift > 0 ? $"to spend · {M(b.LastGift)} last summer" : "to spend", "team"),
            new("Boosters", Cap(Hardwood.Core.College.ProgramBuilding.Mood(b.Boosters)), // H199 (run 183): "Content", like "Level 3"
                $"{b.Boosters:0}/100 · winning and rivalry wins please them", b.Boosters >= 60 ? "good" : b.Boosters < 30 ? "warn" : ""),
            new("Practice gym", $"Level {f.Practice.Level}", Built(Hardwood.Core.Model.FacilityKind.Practice) + Pending(Hardwood.Core.Model.FacilityKind.Practice), f.Practice.Level >= 4 ? "good" : f.Practice.Level <= 2 ? "warn" : ""),
            new("Arena", $"Level {f.Arena.Level}", Built(Hardwood.Core.Model.FacilityKind.Arena) + Pending(Hardwood.Core.Model.FacilityKind.Arena), f.Arena.Level >= 4 ? "good" : f.Arena.Level <= 2 ? "warn" : ""),
        };
        double appeal = Hardwood.Core.College.ProgramBuilding.Appeal(t, s.World.College!.Season.Year);
        int gymBuilt = Hardwood.Core.College.ProgramBuilding.Built(t, Hardwood.Core.Model.FacilityKind.Practice);
        ProgramAppeal = appeal > 0
            ? $"What you've built adds +{appeal:0} to your appeal with every recruit (two neighbouring programs are about 4 apart)"
              + (gymBuilt > 0 ? $", and the practice gym lifts training quality by +{gymBuilt * Hardwood.Core.College.ProgramBuilding.GymEdge * 0.4:0.0}." : ".")
            : $"Nothing built yet. Each arena level adds +{Hardwood.Core.College.ProgramBuilding.ArenaAppeal:0} appeal with recruits; each practice gym level +{Hardwood.Core.College.ProgramBuilding.GymAppeal:0}, and faster growth for your players.";
        ProgramPrestige = PrestigeMemoryLine(s.World.College!, t.Id);
        (BuildGymText, CanBuildGym, BuildGymTip) = BuildButton(t, Hardwood.Core.Model.FacilityKind.Practice);
        (BuildArenaText, CanBuildArena, BuildArenaTip) = BuildButton(t, Hardwood.Core.Model.FacilityKind.Arena);
        // H191 (run 183): say what building does now, not "a project paid for", beside "Nothing built yet".
        ProgramLastSummer = b.LastLines.Count > 0 ? "Last summer: " + string.Join(" ", b.LastLines)
            : s.ProgramBuildsNow ? "Build now and it's ready for the season." : "Build during the season and it opens next summer.";
        // H199 (run 183): the fund may pay for one build but not both; say so beside the two buttons.
        if (CanBuildGym && CanBuildArena && b.Pending == null)
        {
            long gym = Hardwood.Core.College.ProgramBuilding.Cost(Hardwood.Core.Model.FacilityKind.Practice, f.Practice.Level);
            long arena = Hardwood.Core.College.ProgramBuilding.Cost(Hardwood.Core.Model.FacilityKind.Arena, f.Arena.Level);
            if (b.Fund < gym + arena) ProgramLastSummer += $" The {M(b.Fund)} fund pays for one of these, not both.";
        }
    }

    /// <summary>CS7 part 2b (run 173): prestige's memory in words: the form and the remembered marks, newest first. K27 (run
    /// 180): the newest season counts most; K27 A (run 441): three seasons, the newest moving it most.</summary>
    public static string PrestigeMemoryLine(Hardwood.Core.College.CollegeWorld cw, int programId)
    {
        const string how = "the season just played moves it most, the two before it a little"; // K27 A (run 441)
        string lasting = cw.LastingLiftLine(programId) is { Length: > 0 } l ? " " + l : ""; // K91 B (run 571)
        if (!cw.Form.TryGetValue(programId, out var marks) || marks.Count == 0)
            return $"Prestige remembers {Hardwood.Core.College.CollegeWorld.PrestigeMemory} seasons: each summer their marks (the record, the conference record, March wins and titles) move it; {how}.{lasting}";
        static string Signed(double v) => Hardwood.Core.College.CollegeWorld.Signed(v);
        double form = cw.FormOf(programId);
        // An older save keeps five marks until its next summer; only the newest three count (K27 A, run 441).
        string list = string.Join(", ", Enumerable.Reverse(marks).Take(Hardwood.Core.College.CollegeWorld.PrestigeMemory).Select(Signed));
        return $"Prestige remembers {Hardwood.Core.College.CollegeWorld.PrestigeMemory} seasons: form {Signed(form)} (marks {list}, newest first); {how}.{lasting}";
    }

    private static (string, bool, string) BuildButton(Hardwood.Core.Model.Team t, Hardwood.Core.Model.FacilityKind k)
    {
        var lvl = t.Money.Facilities.Get(k).Level;
        string name = Hardwood.Core.College.ProgramBuilding.Name(k);
        if (lvl >= 5) return ($"{name}: top level", false, $"The {name.ToLowerInvariant()} is already the best in the country.");
        var why = Hardwood.Core.College.ProgramBuilding.Blocked(t, k);
        return ($"Build {name.ToLowerInvariant()} level {lvl + 1} · {Hardwood.Core.College.ProgramBuilding.Money(Hardwood.Core.College.ProgramBuilding.Cost(k, lvl))}", why == null,
                why ?? (k == Hardwood.Core.Model.FacilityKind.Arena ? "Recruits notice a better arena." : "Recruits notice it, and your players grow faster."));
    }

    // CS7 part 2c (run 175): academics.
    [ObservableProperty] private bool _hasAcademics;
    [ObservableProperty] private List<Hardwood.Desktop.Controls.Chip> _academicChips = new();
    [ObservableProperty] private List<AcademicRow> _academicRows = new();
    [ObservableProperty] private string _academicSummary = "";
    [ObservableProperty] private string _academicStatus = "";
    [ObservableProperty] private string _buildCenterText = "";
    [ObservableProperty] private string _buildCenterTip = "";
    [ObservableProperty] private bool _canBuildCenter;

    [RelayCommand] private void BuildCenter() { AcademicStatus = Session.BuildAcademicCenter(); Refresh(); }

    /// <summary>How many of the term's rows the panel lists: everyone at risk, then the lowest projections up to this.</summary>
    public const int AcademicRowsShown = 5;

    private void RefreshAcademics()
    {
        var s = Session;
        HasAcademics = s.HasAcademics;
        if (!HasAcademics) return;
        var b = s.HumanTeam.Money.Program;
        var term = s.AcademicTerm;
        var roster = s.AcademicRoster();
        int risk = roster.Count(x => x.Standing != Hardwood.Core.College.Academics.Standing.Fine);
        var ineligible = s.HumanTeam.Roster.Where(p => p.IsIneligible(s.Today)).ToList();
        int hall = roster.Count(x => x.StudyHall);
        AcademicChips = new List<Hardwood.Desktop.Controls.Chip>
        {
            new("Term", term is { } t ? char.ToUpperInvariant(Hardwood.Core.College.Academics.TermName(t)[0]) + Hardwood.Core.College.Academics.TermName(t)[1..] : "Summer", term is { } t2 ? $"grades {(t2.Fall ? Hardwood.Core.College.Academics.FallGrades(t2.Year) : Hardwood.Core.College.Academics.SpringGrades(t2.Year)):MMM d}" : "classes start in the fall", "team"),
            new("At risk", risk.ToString(), term == null ? "no classes" : risk == 0 ? "everyone on track" : $"under {Hardwood.Core.College.Academics.PassMark:0.0} possible", risk > 0 ? "warn" : "good"),
            new("Ineligible", ineligible.Count.ToString(), ineligible.Count == 0 ? "nobody sitting out" : string.Join(", ", ineligible.Select(p => p.LastName)), ineligible.Count > 0 ? "bad" : ""),
            new("Study hall", hall.ToString(), hall == 0 ? "nobody in it" : $"costs {hall * Hardwood.Core.College.Academics.StudyHallHours} recruiting hours a week", ""), // H199 (run 183)
            new("Academic center", $"Level {b.AcademicCenter}", b.AcademicCenter > 0 ? $"+{Hardwood.Core.College.Academics.CenterLift * b.AcademicCenter:0.00} on grades" : "not built", b.AcademicCenter >= 2 ? "good" : ""),
        };
        var good = (IBrush)new SolidColorBrush(Color.Parse("#3FB37F")); var warn = (IBrush)new SolidColorBrush(Color.Parse("#E0A33A")); var bad = (IBrush)new SolidColorBrush(Color.Parse("#E05A4F"));
        AcademicRows = roster.Where((x, i) => x.Standing != Hardwood.Core.College.Academics.Standing.Fine || x.StudyHall || i < 3).Take(Math.Max(AcademicRowsShown, risk))
            .Select(x =>
            {
                var player = x.Player;
                return new AcademicRow
                {
                    Name = $"{x.Player.Name} ({x.Player.PrimaryPosition})",
                    Detail = $"Projected {x.Projected:0.00}" + (x.StudyHall ? " · in study hall" : "") + (x.Player.IsIneligible(s.Today) ? $" · ineligible to {x.Player.IneligibleUntil:MMM d}" : ""),
                    Standing = Hardwood.Core.College.Academics.Word(x.Standing),
                    StandingBrush = x.Standing == Hardwood.Core.College.Academics.Standing.Failing ? bad : x.Standing == Hardwood.Core.College.Academics.Standing.AtRisk ? warn : good,
                    ButtonText = x.StudyHall ? "Out of study hall" : "Study hall",
                    Toggle = new RelayCommand(() => { AcademicStatus = Session.ToggleStudyHall(player); Refresh(); }),
                };
            }).ToList();
        AcademicSummary = term == null
            ? (b.LastTerm != "" ? $"Last term ({b.LastTerm}): team average {(b.LastGrades.Count > 0 ? b.LastGrades.Values.Average() : 0):0.00}. " : "") + "Classes start again in the fall; the midterm report comes out on Nov 20."
            : risk == 0 ? $"Everyone is on track to stay eligible this term (the mark is {Hardwood.Core.College.Academics.PassMark:0.0}). The lowest projections are listed."
            : $"{risk} player{(risk == 1 ? " is" : "s are")} at risk: under {Hardwood.Core.College.Academics.PassMark:0.0} at the grades, a player sits out " + (term.Value.Fall ? "until mid-February." : "until December.")
              + $" Study hall (+{Hardwood.Core.College.Academics.StudyHallLift:0.0}) gets anyone at risk through; a failing player may need the academic center too.";
        if (Hardwood.Core.College.Academics.CenterBlocked(b) is { } why && b.AcademicCenter >= Hardwood.Core.College.Academics.MaxCenter)
            (BuildCenterText, CanBuildCenter, BuildCenterTip) = ("Academic center: top level", false, why);
        else
            (BuildCenterText, CanBuildCenter, BuildCenterTip) = ($"Build academic center level {b.AcademicCenter + 1} · {Hardwood.Core.College.ProgramBuilding.Money(Hardwood.Core.College.Academics.CenterCost(b.AcademicCenter))}",
                Hardwood.Core.College.Academics.CenterBlocked(b) == null, Hardwood.Core.College.Academics.CenterBlocked(b) ?? $"Tutors and advisers: +{Hardwood.Core.College.Academics.CenterLift:0.00} on every player's grades, from this term.");
    }

    // D81 (run 169): the revenue levers.
    [ObservableProperty] private bool _hasBusiness;
    [ObservableProperty] private List<Hardwood.Desktop.Controls.Chip> _businessChips = new();
    public IReadOnlyList<string> TicketChoices => Hardwood.Core.Season.Business.TicketNames;
    public IReadOnlyList<string> FoodChoices => Hardwood.Core.Season.Business.FoodNames;
    public IReadOnlyList<string> ParkingChoices => Hardwood.Core.Season.Business.ParkingNames;
    public IReadOnlyList<string> FanDayChoices { get; } = new[] { "None", "1 a season", "2 a season", "3 a season", "4 a season" };
    [ObservableProperty] private string _ticket = "Standard";
    [ObservableProperty] private string _food = "Standard";
    [ObservableProperty] private string _parking = "Standard";
    [ObservableProperty] private string _fanDays = "None";
    [ObservableProperty] private string _businessPreview = "";
    [ObservableProperty] private string _businessWhen = "";
    [ObservableProperty] private string _businessStatus = "";
    // A blank selection (a template swap) is never taken for the cheapest level.
    partial void OnTicketChanged(string value) { if (value != null) ApplyBusiness(); }
    partial void OnFoodChanged(string value) { if (value != null) ApplyBusiness(); }
    partial void OnParkingChanged(string value) { if (value != null) ApplyBusiness(); }
    partial void OnFanDaysChanged(string value) { if (value != null) ApplyBusiness(); }

    private Hardwood.Core.Model.BusinessPlan PickedPlan() => new()
    {
        Tickets = Level(Hardwood.Core.Season.Business.TicketNames, Ticket),
        Food = Level(Hardwood.Core.Season.Business.FoodNames, Food),
        Parking = Level(Hardwood.Core.Season.Business.ParkingNames, Parking),
        FanDays = Math.Max(0, Array.IndexOf((string[])FanDayChoices, FanDays)),
    };

    /// <summary>A choice's level (-1 first); anything not in the list is standard.</summary>
    private static int Level(string[] names, string? v) => Array.IndexOf(names, v) is var i && i >= 0 ? i - 1 : 0;

    private void ApplyBusiness()
    {
        if (_refreshing || !HasBusiness) return;
        BusinessStatus = Session.SetBusiness(PickedPlan());
        Refresh();
    }

    private void RefreshBusiness()
    {
        var s = Session;
        HasBusiness = s.HasBusiness;
        if (!HasBusiness) return;
        var m = s.HumanTeam.Money;
        string M(long v) => Hardwood.Core.Season.Budgets.Money(v);
        string Signed(long v) => (v >= 0 ? "+" : "-") + M(Math.Abs(v));
        var now = s.MyMatchDay();
        var next = s.MyNextPlan;
        BusinessChips = new List<Hardwood.Desktop.Controls.Chip>
        {
            new("Match day", M(now.Total), now.Change == 0 ? "this season · standard prices" : $"this season · {Signed(now.Change)} on standard", now.Change > 0 ? "good" : now.Change < 0 ? "warn" : "team"),
            new("Arena", $"{now.Fill * 100:0}%", $"full · {(int)Math.Round(now.Fill * s.HumanTeam.ArenaCapacity):N0} of {s.HumanTeam.ArenaCapacity:N0}", now.Fill >= 0.95 ? "good" : now.Fill < 0.8 ? "warn" : ""),
            new("Fans", Hardwood.Core.Season.Business.FanDelta(s.MyPlan) is var fd && Math.Abs(fd) < 0.05 ? "±0" : $"{fd:+0.0;-0.0}", "fan base next summer, from prices", fd > 0.05 ? "good" : fd < -0.05 ? "warn" : ""),
        };
        _refreshing = true;
        Ticket = Hardwood.Core.Season.Business.TicketName(next.Tickets);
        Food = Hardwood.Core.Season.Business.FoodName(next.Food);
        Parking = Hardwood.Core.Season.Business.ParkingName(next.Parking);
        FanDays = FanDayChoices[Math.Clamp(next.FanDays, 0, 4)];
        _refreshing = false;
        var md = s.MyMatchDay(next);
        BusinessPreview = $"At these prices: tickets {M(md.Tickets)}, food and drink {M(md.Food)}, parking {M(md.Parking)}"
            + (md.FanDayCost > 0 ? $", fan days cost {M(md.FanDayCost)}" : "")
            + $". Match day {M(md.Total)} ({(md.Change == 0 ? "standard" : Signed(md.Change) + " on standard")}), the arena {md.Fill * 100:0}% full.";
        BusinessWhen = s.BusinessChangesNow ? "Changes take effect this season."
            : next.Same(s.MyPlan) ? "Season tickets are sold: a change now starts next season."
            : $"Next season's prices are set. This season stays at tickets {Hardwood.Core.Season.Business.TicketName(s.MyPlan.Tickets).ToLower()}, food {Hardwood.Core.Season.Business.FoodName(s.MyPlan.Food).ToLower()}, parking {Hardwood.Core.Season.Business.ParkingName(s.MyPlan.Parking).ToLower()}, {s.MyPlan.FanDays} fan day{(s.MyPlan.FanDays == 1 ? "" : "s")}.";
    }

    /// <summary>A project the front office proposes, in words: what it is, then the price and when it opens (the Board and the block, visual run V14).</summary>
    public static (string Title, string Price) ProposalWords(Hardwood.Core.Model.FacilityProject p)
    {
        static string M(long v) => v == 0 ? "$0" : Hardwood.Core.Season.Franchise.Money(v);
        string name = Hardwood.Core.Season.Franchise.Info(p.Kind).Name;
        string title = p.Kind == Hardwood.Core.Model.FacilityKind.NewArena ? $"A new arena: {p.Capacity:N0} seats" : p.Renewal ? $"Renew the {name.ToLower()} (level {p.ToLevel})" : $"{name} to level {p.ToLevel}";
        return (title, $"{(p.Instalments > 1 ? $"{M(p.Cost)} in {p.Instalments} payments of {M(p.Instalment)}" : M(p.Cost))} · {(p.SeasonsLeft <= 1 ? "opens next summer" : $"opens in {p.SeasonsLeft} summers")}");
    }

    /// <summary>Where a facility stands: being built, modern, ageing or about to lose a level, and its colour.</summary>
    public static (string Text, string Tone) FacilityState(Hardwood.Core.Model.ClubFacilities f, Hardwood.Core.Model.FacilityKind k)
    {
        var fac = f.Get(k); var build = f.Building.FirstOrDefault(b => b.Kind == k || (k == Hardwood.Core.Model.FacilityKind.Arena && b.Kind == Hardwood.Core.Model.FacilityKind.NewArena));
        int left = Hardwood.Core.Season.Franchise.Lifespan(k, fac.Level) - fac.Age;
        string status = build != null ? (build.Kind == Hardwood.Core.Model.FacilityKind.NewArena ? $"New arena: opens in {build.SeasonsLeft} summer{(build.SeasonsLeft == 1 ? "" : "s")}" : build.Renewal ? "Being renewed: done next summer" : $"Building level {build.ToLevel}: opens next summer")
            : left <= 1 ? "Dated: drops a level next summer unless it's renewed" : left <= 3 ? $"Ageing: dates in {left} seasons" : $"Modern: good for {left} more seasons";
        string tone = build != null ? "#58A6FF" : left <= 1 ? "#F85149" : left <= 3 ? "#D29922" : "#3FB950";
        return (status, tone);
    }

    private void RefreshFacilities()
    {
        var s = Session;
        HasFacilities = s.HasFacilities;
        if (!HasFacilities) return;
        ViewTabs = BlockViewModel.TabsFor(Shell, false);
        var t = s.HumanTeam; var f = s.MyFacilities; var m = t.Money;
        string M(long v) => v == 0 ? "$0" : Hardwood.Core.Season.Franchise.Money(v);   // H896 (run 560): "$0.0M" on a small club's tiles
        long reserve = Hardwood.Core.Season.Franchise.Reserve(t), budget = s.FacilityBudget;
        FacilityChips = new List<Hardwood.Desktop.Controls.Chip>
        {
            // H67 (run 105): the reserve is a floor he won't spend below, not money he holds ("keeps $72M in the bank" beside "Bank $34M").
            new("Owner will fund", M(budget), budget > 0 ? $"bank above his {M(reserve)} floor" : $"he spends only bank above {M(reserve)}", budget > 0 ? "good" : ""),
            new("Running costs", M(s.MyRunningCosts), "a season", ""),
            // H99 (run 109): money spent this summer reads "this summer" until the season starts.
            new("Invested", M(f.LastInvested), s.Phase is Hardwood.Core.Season.SessionPhase.Offseason or Hardwood.Core.Season.SessionPhase.Preseason ? "this summer" : "last summer", ""),
            new("Arena", $"{t.ArenaCapacity:N0}", $"seats · {ArenaAge(f)}", f.ArenaYears >= Hardwood.Core.Season.Franchise.ArenaLife ? "warn" : "team"),
        };
        Facilities.Clear();
        foreach (var k in Hardwood.Core.Season.Franchise.Kept(yours: true)) // the analytics department is gone with scouting (Dec 11, 2026)
        {
            var fac = f.Get(k); var info = Hardwood.Core.Season.Franchise.Info(k);
            var (status, tone) = FacilityState(f, k);
            Facilities.Add(new FacilityRow
            {
                Name = info.Name, Pitch = info.Pitch, Level = fac.Level,
                LevelText = $"{fac.Level}/5 · {(fac.Edge >= 0.05 ? "+" : "")}{fac.Edge:0.0} on the league",
                Effect = $"{Hardwood.Core.Season.Franchise.ClubEffect(k, fac.Edge)}. {info.Effect}", Status = status, StatusBrush = new SolidColorBrush(Color.Parse(tone)), // H102 (run 112)
            });
        }
        HasBuilding = f.Building.Count > 0;
        Building = HasBuilding ? "Under way: " + string.Join("; ", f.Building.Select(Hardwood.Core.Season.Franchise.Describe)) : "";
        Proposals.Clear();
        for (int i = 0; i < f.Proposals.Count; i++)
        {
            int idx = i; var p = f.Proposals[i]; var info = Hardwood.Core.Season.Franchise.Info(p.Kind);
            var (title, price) = ProposalWords(p);
            Proposals.Add(new ProposalRow
            {
                Title = title,
                Detail = $"{price} · {info.Effect}",
                Approve = new RelayCommand(() => { FacilityStatus = Session.ApproveFacility(idx) ?? $"Approved: {title}."; Refresh(); }),
                Decline = new RelayCommand(() => { Session.DeclineFacility(idx); FacilityStatus = $"Declined: {title}."; Refresh(); }),
            });
        }
        HasProposals = Proposals.Count > 0;
        ProposalNote = !s.Delegated.Facilities
            ? (HasProposals ? "The front office's proposals. The owner will fund any of these from the bank; each summer brings new ones." : "No proposals right now. They come each summer, when the owner has money above his reserve.")
            : "Your general manager decides each summer, within what the owner will fund.";
        ProposalNote += $" Your owner {Hardwood.Core.Season.Franchise.Stance(t.Owner)}.";
        _refreshing = true; GmDecides = s.Delegated.Facilities; _refreshing = false;
    }

    /// <summary>Each thing the board weighs as a chip: the points it adds to or takes off where confidence settles.</summary>
    /// <summary>A college program at a glance: prestige, national rank, records, and next summer's graduates.</summary>
    public static List<Hardwood.Desktop.Controls.Chip> ProgramChips(Hardwood.Core.Season.GameSession s)
    {
        var cw = s.World.College!; var t = s.HumanTeam;
        double prestige = cw.Prestige.GetValueOrDefault(t.Id, 50);
        int rank = cw.PollPosition(t.Id); // H153 (run 136): the poll's rank, as the Top 25 shows it (was the rating alone)
        var rec = s.MyRecord; var conf = s.MyStandings[t];
        // H181 (run 172): after graduation day the chip counts next season's seniors, as Home's chart does (K22); it read
        // "Graduating 0" all summer while Home showed four seniors.
        var (summer, nextSeason) = HomeViewModel.ClassSummer(s);
        int seniors = t.Roster.Count(p => p.Age(summer) >= Hardwood.Core.College.CollegeWorld.GraduateAge);
        return new List<Hardwood.Desktop.Controls.Chip>
        {
            // CS2 (run 126, #166): prestige as a letter, the number beside it.
            new("Prestige", Hardwood.Core.College.CollegeWorld.PrestigeLetter(prestige), $"{prestige:0.0}/100, " + PrestigeWords(prestige, cw.PrestigeRanks().GetValueOrDefault(t.Id, cw.Programs.Count)), prestige >= 75 ? "good" : prestige < 40 ? "warn" : "team"),
            new("National rank", rank <= Hardwood.Core.College.CollegeWorld.PollSize ? $"No. {rank}" : "Unranked", rank <= Hardwood.Core.College.CollegeWorld.PollSize ? "in the Top 25 poll" : $"No. {rank} of {cw.Programs.Count} in the ratings", rank <= Hardwood.Core.College.CollegeWorld.PollSize ? "good" : ""),
            new("Overall", $"{rec.Wins}-{rec.Losses}", "this season", rec.Games > 0 && rec.WinPct >= 0.6 ? "good" : rec.Games > 0 && rec.WinPct < 0.4 ? "bad" : ""),
            // H160 (run 155): before conference play the chip said "0-0" with 14 games played; it says when play starts.
            conf.Games == 0 && FirstConferenceGame(cw, t) is { } first
                ? new("Conference", "Not started", $"{s.MyConference!.Short} play starts {first:MMM d}", "")
                : new("Conference", $"{conf.Wins}-{conf.Losses}", s.MyConference!.Short, conf.Games > 0 && conf.WinPct >= 0.6 ? "good" : ""),
            new("Graduating", $"{seniors}", nextSeason ? "next season's seniors" : "turn pro next summer", "info"),
        };
    }

    /// <summary>H136 (run 132): "a blue blood" is the top handful by prestige rank, not every program at 75+ (the No. 50
    /// program read "a blue blood"); the rest of 75+ are power programs.</summary>
    public const int BlueBloods = 8;
    /// <summary>H160: the date of a program's first unplayed conference game, or null.</summary>
    private static DateOnly? FirstConferenceGame(Hardwood.Core.College.CollegeWorld cw, Hardwood.Core.Model.Team t) =>
        cw.GamesOf(t.Id).Where(g => !g.Played && g.Stage == "Conference").Select(g => (DateOnly?)g.Date).Min();

    public static string PrestigeWords(double prestige, int prestigeRank) =>
        prestige >= 75 && prestigeRank <= BlueBloods ? "a blue blood" : prestige >= 75 ? "a power program" : prestige >= 55 ? "a known name" : "building a name";

    public static List<Hardwood.Desktop.Controls.Chip> DriverChips(BoardOutlook outlook)
    {
        var chips = new List<Hardwood.Desktop.Controls.Chip> { new("Starting point", $"{Board.BaseLevel:0}", "on target, demands met", "info") };
        foreach (var d in outlook.Drivers)
            chips.Add(new(d.Label, d.Points >= 0 ? $"+{d.Points:0}" : $"{d.Points:0}", d.Text, d.Points >= 1 ? "good" : d.Points <= -1 ? "bad" : ""));
        chips.Add(new("Heading toward", $"{outlook.Level:0}", "where confidence settles", outlook.Level >= 50 ? "good" : outlook.Level >= 35 ? "warn" : "bad"));
        return chips;
    }

    /// <summary>How confidence moved over the last four weekly reviews.</summary>
    public static string Recent(JobState job)
    {
        var h = job.History;
        if (h.Count < 2) return "";
        int back = Math.Min(4, h.Count - 1);
        double change = h[^1].Confidence - h[h.Count - 1 - back].Confidence;
        string weeks = back == 1 ? "last week" : $"the last {back} weeks";
        return Math.Abs(change) < 0.5 ? $"Steady over {weeks}." : $"{(change > 0 ? "Up" : "Down")} {Math.Abs(change):0} over {weeks}.";
    }

    internal static string Bio(CoachBackground b) => b switch
    {
        CoachBackground.ExAllStar => "former All-Star",
        CoachBackground.ExPro => "former pro",
        CoachBackground.CollegeStar => "former college star",
        _ => "no playing career",
    };

    /// <summary>H144 (run 229): "a season · year 1 of 3 after going down" for the parachute chip.</summary>
    public static string ParachuteNote(Hardwood.Core.Model.ClubFinance m) =>
        // ParachuteYears counts the seasons still to come (Budgets.Summer lowers it as ParachuteYear rises), so the total is both.
        m.ParachuteYears > 0 && m.ParachuteYear > 0 ? $"a season · year {m.ParachuteYear} of {m.ParachuteYear + m.ParachuteYears - 1} after going down" : "a season after going down";
}
