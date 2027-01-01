using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.ViewModels;

public sealed record CoachAttrLine(string Label, int Value, string What, string Grow, string Trend, bool Open, IRelayCommand Pick)
{
    public double Fill => Value * 5;
    public IBrush Fg => Value >= 15 ? Drawn.Green : Value <= 8 ? Drawn.Red : Drawn.Ink;
    public IBrush BarBrush => Value >= 15 ? Drawn.GreenBar : Value <= 8 ? Drawn.RedBar : Drawn.Bar;
    public IBrush Bg => Open ? Drawn.Row : Brushes.Transparent;
    public IBrush Edge => Open ? Drawn.Gold : Drawn.Line;
}
public sealed record GrowthRow(string Head, string Text, bool Met)
{
    public string Mark => Met ? "✓" : "!";
    public IBrush DotBg => Met ? Drawn.GreenBg : Drawn.AmberBg;
    public IBrush DotFg => Met ? Drawn.Green : Drawn.Amber;
}
public sealed record HonourRow(string Label, string Sub, string Icon, IBrush Fg);
public sealed record JobRow(Team? Team, string Title, string Sub);
public sealed record CareerRow(string Season, Team? Team, string TeamName, string Record, double Fill, string Place, string Result, string Rep, bool Now, bool Big)
{
    public IBrush Bg => Big ? Drawn.GoldBg : Now ? Drawn.BlueBg : Brushes.Transparent;
    public IBrush BarBrush => Big ? Drawn.Gold : Drawn.GreenBar;
    public IBrush Fg => Big ? Drawn.Gold : Now ? Drawn.Blue : Drawn.Grey;
}
public sealed record MilestoneRow(string When, string Text);
public sealed record TreeCard(string Name, string Job, string Record, bool Ready, string Runs = "", string RunsTip = "")
{
    /// <summary>Career ties step 6: "Runs your Motion · man-to-man" for a branch that took your system with him.</summary>
    public bool HasRuns => Runs.Length > 0;
    public IBrush Fg => Ready ? Drawn.Amber : Drawn.SoftGold;
    public IBrush Edge => Ready ? Drawn.AmberBg : Drawn.GoldLine;
}
public sealed record RivalRow(string Name, Team Team, string Style, string Record, string RecordTip, int Rep, string Series, int Wins, int Losses, bool Rival)
{
    public string TeamName => Team.Id >= CollegeWorld.FirstId ? Team.City : Team.FullName;
    public IBrush RepBrush => Rep >= 80 ? Drawn.Gold : Rep >= 65 ? Drawn.AmberBar : Drawn.Bar;
    public IBrush RepFg => Rep >= 80 ? Drawn.Gold : Drawn.Grey;
    public IBrush SeriesFg => Wins + Losses == 0 ? Drawn.Muted : Wins > Losses ? Drawn.Green : Wins < Losses ? Drawn.Red : Drawn.Amber;
}

/// <summary>Run 361 (queue item 10, `danny-profile-mockup-dec5`): your profile as drawn, for a college and a pro coach.</summary>
public sealed partial class ProfileViewModel
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsCoach), nameof(IsCareer), nameof(IsRivals), nameof(IsLegacy), nameof(IsYear))] private int _view;
    public bool IsCoach => View == 0;
    public bool IsCareer => View == 1;
    public bool IsRivals => View == 2;
    [ObservableProperty] private List<ViewTab> _tabs = new();
    [ObservableProperty] private IBrush _banner = Brushes.Transparent;
    [ObservableProperty] private IBrush _ring = Brushes.Gray;
    [ObservableProperty] private string _initials = "";
    [ObservableProperty] private Team? _club;
    [ObservableProperty] private List<DrawnFact> _facts = new();
    [ObservableProperty] private string _repNumber = "";
    [ObservableProperty] private string _repWord = "";
    [ObservableProperty] private IBrush _repBrush = Drawn.Grey;
    [ObservableProperty] private string _repNext = "";
    [ObservableProperty] private IReadOnlyList<BarLine> _repLines = Array.Empty<BarLine>();
    [ObservableProperty] private List<CoachAttrLine> _attrLines = new();
    [ObservableProperty] private string _growthTitle = "";
    [ObservableProperty] private List<GrowthRow> _growth = new();
    [ObservableProperty] private string _growthNote = "";
    [ObservableProperty] private List<HonourRow> _honourRows = new();
    [ObservableProperty] private List<JobRow> _jobRows = new();
    [ObservableProperty] private string _careerTitle = "";
    [ObservableProperty] private List<CareerRow> _careerRows = new();
    [ObservableProperty] private string _careerNote = "";
    [ObservableProperty] private List<MilestoneRow> _milestoneRows = new();
    [ObservableProperty] private bool _hasMilestoneRows;
    [ObservableProperty] private bool _hasTree;
    [ObservableProperty] private List<TreeCard> _treeCards = new();
    [ObservableProperty] private string _treeRoot = "";
    [ObservableProperty] private string _treeNote = "";
    [ObservableProperty] private string _rivalsTitle = "";
    [ObservableProperty] private string _rivalRecordHeader = "";
    [ObservableProperty] private string _rivalRepHeader = "";
    [ObservableProperty] private string _rivalRepTip = "";
    [ObservableProperty] private string _rivalsEmpty = "";
    [ObservableProperty] private List<RivalRow> _rivalRows = new();
    [ObservableProperty] private List<DrawnPill> _rivalSorts = new();
    private CoachAttr? _openAttr = CoachAttr.Tactics;
    private int _sort;

    /// <summary>The reputation gauge's six bands, by <see cref="ReputationWord"/>'s lines.</summary>
    public static readonly (double From, string Word)[] RepBands = { (0, "unknown"), (20, "little known"), (35, "known"), (50, "respected"), (65, "highly respected"), (80, "world class") };
    public IReadOnlyList<BarPart> RepParts { get; } = new BarPart[]
    {
        new(20, Color.Parse("#3D4350")), new(15, Color.Parse("#565E6D")), new(15, Color.Parse("#6B7383")), new(15, Color.Parse("#8C7A4A")), new(15, Color.Parse("#B08A3A")), new(20, Color.Parse("#C9A24A")),
    };

    partial void OnViewChanged(int value) { BuildTabs(); BuildLegacy(); BuildYear(); }
    private void BuildTabs() => Tabs = new[] { "You as a coach", Session.InCollege && !Session.Coach.SeasonLog.Any(x => !x.College) ? "College career" : "Your seasons", "Rival coaches", "Legacy" }.Concat(YearReview.Ready(Session) ? new[] { "Year in review" } : Array.Empty<string>())
        .Select((t, i) => new ViewTab(t, View == i, new RelayCommand(() => View = i))).ToList();

    private void RefreshDrawn()
    {
        var s = Session; var coach = s.Coach;
        BuildTabs();
        Club = s.Employed ? s.HumanTeam : null;
        Banner = Drawn.Banner(Club); Ring = Drawn.Accent(Club);
        Initials = string.Concat(coach.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => w[0]));

        // Reputation: where it stands, where the season began (kept from v0.348.0) and the next word up.
        double r = Math.Round(coach.Reputation); bool started = coach.SeasonStartYear == s.League.Season;
        int change = started ? (int)(r - Math.Round(coach.SeasonStartReputation)) : 0;
        RepNumber = r.ToString("0");
        RepWord = ReputationWord(r) + (!started ? "" : change == 0 ? " · no change this season" : $" · {(change > 0 ? "+" : "−")}{Math.Abs(change)} this season");
        RepBrush = change > 0 ? Drawn.Green : change < 0 ? Drawn.Red : Drawn.Grey;
        RepLines = (started ? new[] { new BarLine(coach.SeasonStartReputation, Color.Parse("#99C8CDD6"), 4) } : Array.Empty<BarLine>()).Append(new BarLine(r, Colors.White, 4)).ToList();
        var next = RepBands.FirstOrDefault(b => b.From > r);
        RepNext = (next.Word != null ? $"{Math.Max(1, (int)Math.Ceiling(next.From - r))} more to “{next.Word}”. " : "") + (s.InCollege ? "A title, a final or a long March adds most; a sacking costs 5." : "A title, a final or a deep run adds most; a sacking costs 5.");

        BuildLook();   // visual run V7
        BuildCareer();
        BuildGrowth();
        AttrLines = Enum.GetValues<CoachAttr>().Select(a =>
        {
            var gain = coach.Gains.LastOrDefault(g => g.Attr == a);
            return new CoachAttrLine(Coach.Label(a), coach[a], Coach.Describe(a), HowItGrows(a), gain == null ? "" : $"+1 in {gain.Year}", _openAttr == a,
                new RelayCommand(() => { _openAttr = _openAttr == a ? null : a; RefreshDrawn(); }));
        }).ToList();

        HonourRows = s.CoachHonours().Select(h =>
        {
            string text = h.Text[(h.Text.IndexOf('·') + 2)..];
            bool title = text.StartsWith("Promoted ", StringComparison.Ordinal) || text.Contains("hampions with") || text.Contains(" winners with ") || text.Contains("gold medal with"), coy = text.Contains("Coach of the Year");
            int w = text.LastIndexOf(" with ", StringComparison.Ordinal);
            return new HonourRow(w > 0 ? text[..w] : text, JobRecords.Season(h.Season) + (w > 0 ? $" · {text[(w + 6)..]}" : ""), title ? "Trophy" : coy ? "Star" : "Award", title || coy ? Drawn.SoftGold : Drawn.Ink);
        }).ToList();

        var jobs = new List<JobRow>();
        if (s.Employed)
        {
            int from = s.Job.HiredSeason > 0 ? s.Job.HiredSeason : s.League.Season;
            var mine = CareerRows.Where(x => x.Team == s.HumanTeam && int.Parse(x.Season[..4]) >= from).Select(x => Split(x.Record)).ToList();
            bool waiting = s.HiredForNextSeason;
            // H316: every season of the job you hold, not only this one.
            jobs.Add(new JobRow(s.HumanTeam, $"{s.HumanTeam.FullName} · {(waiting ? "from " + JobRecords.Season(from) : JobRecords.Season(from) + " to now")}",
                (waiting ? "starts with the new season" : mine.Count == 0 ? "current job" : $"{mine.Sum(x => x.W)}-{mine.Sum(x => x.L)}{(mine.Count < s.League.Season - (s.BetweenSeasons ? 1 : 0) - from + 1 ? $" in {Drawn.Plural(mine.Count, "listed season")}" : "")} · current job") + (coach.History.Count == 0 ? " · your first head job" : "")));
        }
        // H792 (run 544): the national teams you coached are jobs too.
        var nation = s.NationalJobState;
        if (nation.Code != null) jobs.Add(new JobRow(null, $"{nation.Name} national team · {(nation.Since is { } d ? $"since {d:MMM yyyy}" : "now")}", !s.Employed ? "current job" : s.InCollege ? "current job, beside your program's" : "current job, beside your club's"));
        foreach (var h in coach.History.AsEnumerable().Reverse())
            jobs.Add(new JobRow(s.FindTeam(h.TeamId) ?? s.World.College?.Program(h.TeamId), $"{h.TeamName} · {JobRecords.Seasons(h)}", $"{h.Ended} · {h.Wins}-{h.Losses} in {JobRecords.Season(h.ToSeason)}"));
        foreach (var x in nation.Past.AsEnumerable().Reverse())
            jobs.Add(new JobRow(null, $"{x.Name} national team · {x.From:MMM yyyy} to {x.To:MMM yyyy}", x.Sacked ? "Let go by the federation" : "Stepped down"));
        JobRows = jobs;
        BuildRivals();
        BuildLegacy();
        BuildYear();
    }

    private static (int W, int L) Split(string rec) => rec.Split('-') is { Length: 2 } p && int.TryParse(p[0], out int w) && int.TryParse(p[1], out int l) ? (w, l) : (0, 0);

    private string HowItGrows(CoachAttr a)
    {
        var s = Session; var (won, lost) = s.OwnSeasonRecord(); bool live = s.Employed && s.Phase != SessionPhase.Offseason;
        return a switch
        {
            CoachAttr.Tactics => $"A season of {GameSession.GrowthGames}+ games at .600 or better." + (live && won + lost > 0 ? $" You are {won}-{lost} ({Drawn.Pct(won, lost)})." : ""),
            CoachAttr.Motivation => $"Press conferences and locker-room moments you front yourself: {GameSession.GrowthAnswers} or more in a season." + (live ? $" You've fronted {s.Coach.SeasonAnswers}." : ""),
            CoachAttr.ManManagement => $"One-on-one talks with your players: {GameSession.GrowthTalks} or more in a season." + (live ? $" You've held {s.Coach.SeasonTalks}." : ""),
            CoachAttr.Development => $"Planning training yourself with {GameSession.GrowthYoung} or more players aged {GameSession.GrowthYoungAge} or under, instead of leaving it to your staff.",
            _ => "Doesn't grow in-game: set when you created your coach.",
        };
    }

    /// <summary>H1066 (bug run B10): "0 of 6", but "11", not "11 of 5", once the count is reached.</summary>
    private static string Done(int done, int needed) => done >= needed ? $"{done}" : $"{done} of {needed}";

    private void BuildGrowth()
    {
        var s = Session; var c = s.Coach;
        if (s.Phase == SessionPhase.Offseason || !s.Employed)
        {
            // The season's end has been read (CoachGrowth) and its counters cleared.
            var got = s.Phase == SessionPhase.Offseason ? c.Gains.Where(g => g.Year == s.League.Season + 1).ToList() : new();
            GrowthTitle = got.Count > 0 ? "GROWTH THIS SUMMER" : "GROWTH";
            Growth = got.Select(g => new GrowthRow($"{Coach.Label(g.Attr)}: +1", $"{c[g.Attr] - 1} → {c[g.Attr]}", true)).ToList();
            GrowthNote = !s.Employed ? "You grow as a coach while you have a job." : got.Count > 0 || !c.SeasonLog.Any(x => x.Season == s.League.Season) ? "The next season starts a new count." : "Nothing grew this summer. The next season starts a new count.";
            return;
        }
        GrowthTitle = $"GROWTH THIS SEASON · UP TO {(GameSession.GrowthPoints == 2 ? "TWO" : GameSession.GrowthPoints)} POINTS AT THE END";
        var (won, lost) = s.OwnSeasonRecord(); int young = s.HumanTeam.Roster.Count(p => p.Age(s.Today) <= GameSession.GrowthYoungAge);
        var lines = s.GrowthSoFar();
        Growth = lines.OrderByDescending(g => g.Met).Select(g => new GrowthRow($"{Coach.Label(g.Attr)}: {(c[g.Attr] >= Coach.MaxAttr ? "already 20" : g.Met ? "on track" : "not yet")}", g.Attr switch
        {
            CoachAttr.Tactics => won + lost == 0 ? $"No games of yours yet. Needs {GameSession.GrowthGames}+ at .600." : $"{Drawn.Plural(won + lost, "game")} at {Drawn.Pct(won, lost)}. Needs {GameSession.GrowthGames}+ at .600.",
            CoachAttr.Motivation => $"{Done(c.SeasonAnswers, GameSession.GrowthAnswers)} press conferences and locker-room moments fronted.",
            CoachAttr.ManManagement => $"{Done(c.SeasonTalks, GameSession.GrowthTalks)} one-on-one talks held.",
            _ => s.Delegated.Training ? "Your staff plan the training. Take it over to put this in play." : $"You plan training for {Drawn.Plural(young, "young player")} yourself. Needs {GameSession.GrowthYoung}.",
        }, g.Met && c[g.Attr] < Coach.MaxAttr)).ToList();
        var picked = lines.Where(g => g.Picked).OrderByDescending(g => g.Weight).Select(g => Coach.Label(g.Attr)).ToList();
        GrowthNote = picked.Count == 0 ? "If the season ended today, nothing would grow." : $"If the season ended today: +1 {string.Join(" and +1 ", picked)}.";
    }

    /// <summary>Every season you've coached, newest first: the season log (v0.348.0), the college book, and the jobs you left before a review.</summary>
    private void BuildCareer()
    {
        var s = Session; var cw = s.World.College; var c = s.Coach; var book = s.MyCoachBook;
        Team? T(int id) => s.FindTeam(id) ?? cw?.Program(id);
        var rows = new List<(int Season, int Order, int W, int L, CareerRow Row)>();
        void Add(int season, int team, string name, int w, int l, string place, string result, string rep, bool now = false, bool big = false, int order = 0) =>
            rows.Add((season, order, w, l, new CareerRow(JobRecords.Season(season), T(team), T(team)?.Abbreviation ?? name, $"{w}-{l}", 100.0 * w / Math.Max(1, w + l), place, result, rep, now, big)));
        string March(CoachSeason x) => x.Seed == 0 ? "No NCAA bid" : x.Reached >= 7 ? "NATIONAL CHAMPIONS" : x.Reached == 6 ? "NATIONAL FINAL" : $"{Reach(x.Reached)} · {x.Seed} seed";
        var seen = new HashSet<(int, int)>();
        bool done = c.SeasonLog.Any(x => x.Season == s.League.Season && x.TeamId == s.HumanTeam.Id) || book.Seasons.Any(x => x.Year == s.League.Season && x.ProgramId == s.HumanTeam.Id);
        // H979 (run 580): while your nation's tournament holds the summer, the clubs' year has moved on and MyRecord is still last season's (in the log).
        if (s.Employed && !done && !s.BetweenSeasons && !(s.Job.HiredSeason > s.League.Season) && s.OwnSeasonKnown() && (s.Phase != SessionPhase.Offseason || s.MyRecord.Games > 0))
        {
            var rec = s.MyRecord; bool mid = s.Job.HiredSeason == s.League.Season;
            int w = Math.Max(0, rec.Wins - (mid ? s.Job.HiredWins ?? 0 : 0)), l = Math.Max(0, rec.Losses - (mid ? s.Job.HiredLosses ?? 0 : 0));
            string result = s.Phase == SessionPhase.Offseason ? "season over" : "in progress";
            // H499 (run 371): the record is the home league's, so a club in Europe shows that record too.
            foreach (var g in s.MyGames().Where(g => s.Abroad && g.Played && g.Competition != s.HumanLeagueName && !(mid && g.Date <= s.Job.HiredOn)).GroupBy(g => g.Competition))
                result += $" · {g.Key} {g.Count(x => x.Won)}-{g.Count(x => !x.Won)}";
            if (s.InCollege && cw != null && rec.Games > 0)
                result = cw.Season.Selected ? (cw.MadnessReached(s.HumanTeam.Id) is >= 0 and var m ? Reach(m) : "No NCAA bid") : cw.ProjectNow().Seeds.GetValueOrDefault(s.HumanTeam.Id) is > 0 and var seed ? $"Projected {seed} seed" : "Not in the projected field";
            Add(s.League.Season, s.HumanTeam.Id, "", w, l, rec.Games > 0 && s.MyRank > 0 ? Drawn.Ord(s.MyRank) : "–", result, c.Reputation.ToString("0"), now: s.Phase != SessionPhase.Offseason, order: 1);
            seen.Add((s.HumanTeam.Id, s.League.Season));
        }
        foreach (var x in c.SeasonLog)
        {
            if (!seen.Add((x.TeamId, x.Season))) continue;
            var b = x.College ? book.Seasons.FirstOrDefault(y => y.Year == x.Season && y.ProgramId == x.TeamId) : null;
            Add(x.Season, x.TeamId, x.Team, x.Wins, x.Losses, x.Place > 0 ? $"{Drawn.Ord(x.Place)} {x.Table}" : "–", b != null ? March(b) : char.ToUpperInvariant(x.Result[0]) + x.Result[1..],
                x.Reputation.ToString("0"), big: b != null ? b.Reached >= 6 : !x.College && x.Achieved >= SeasonGoal.Finals);
        }
        foreach (var x in book.Seasons.Where(x => !seen.Contains((x.ProgramId, x.Year))))
        {
            seen.Add((x.ProgramId, x.Year));
            // Gone before the review (sacked or resigned in January): how it ended, not a March he wasn't there for.
            var left = x.Seed == 0 ? c.History.FirstOrDefault(h => h.TeamId == x.ProgramId && h.ToSeason == x.Year) : null;
            Add(x.Year, x.ProgramId, x.Program, x.Wins, x.Losses, "–", left?.Ended ?? March(x), "–", big: x.Reached >= 6);
        }
        foreach (var h in c.History.Where(h => h.Wins + h.Losses > 0 && seen.Add((h.TeamId, h.ToSeason))))
            Add(h.ToSeason, h.TeamId, h.TeamName, h.Wins, h.Losses, "–", h.Ended, "–");
        rows = rows.OrderByDescending(x => x.Season).ThenByDescending(x => x.Order).ToList();
        CareerRows = rows.Select(x => x.Row).ToList();
        int tw = rows.Sum(x => x.W), tl = rows.Sum(x => x.L), seasons = s.SeasonsCoached();
        bool whole = rows.Select(x => x.Season).Distinct().Count() >= seasons; // an older save doesn't hold every season's record
        bool college = s.InCollege || (!s.Employed && book.Seasons.Count > 0);
        CareerTitle = college && !c.SeasonLog.Any(x => !x.College) ? "YOUR COLLEGE COACHING CAREER" : "YOUR COACHING CAREER";
        CareerNote = rows.Count == 0 ? "Your first season is still to come." : c.SeasonLogFromStart ? "" : "This save kept no season log before v0.348.0, so earlier places, reputations and some seasons aren't listed.";
        var honours = s.CoachHonours();
        int playoffs = c.SeasonLog.Count(x => !x.College && x.HadPlayoffs && x.Achieved >= SeasonGoal.Playoffs), finals = c.SeasonLog.Count(x => !x.College && x.HadPlayoffs && x.Achieved >= SeasonGoal.Finals);
        int lateBid = cw != null && s.CoachingThisCollegeSeason && !book.Seasons.Any(x => x.Year == s.League.Season) && cw.SeedOf(s.HumanTeam.Id) > 0 ? 1 : 0;
        // H1103 (bug run B16): "0 trips" stood beside a first-round series; this season's counts from its first playoff game, as a bid does above.
        int lateTrip = !college && s.Employed && s.InNabl && s.Phase == SessionPhase.Postseason && !s.ReviewedThisSeason && s.HumanSeries is { } series
            && !series.Round.Contains("Play-In", StringComparison.Ordinal) && !Postseason.IsThirdPlace(series.Round) ? 1 : 0;
        int nationalFinals = book.Seasons.Count(x => x.Reached >= 6);
        Facts = new()
        {
            new("SEASONS", seasons.ToString(), Drawn.Ink, s.BetweenSeasons ? "The new one counts once it starts." : "Counting this one."),
            new(whole ? s.Employed && s.Abroad && !college ? "LEAGUE RECORD" : "RECORD" : "RECORD, LISTED SEASONS", tw + tl == 0 ? "0-0" : $"{tw}-{tl} · {Drawn.Pct(tw, tl)}", tw > tl ? Drawn.Green : tw < tl ? Drawn.Red : Drawn.Ink, whole ? "Every season in the list on the next tab, this one included." : "Only the seasons this save kept a record for: they're listed on the next tab."),
            college ? new("MARCH", $"{Drawn.Plural(book.Bids + lateBid, "bid")} · {Drawn.Plural(nationalFinals, "final")}", Drawn.Ink, "NCAA tournaments and national finals.")
                    : new("PLAYOFFS", $"{Drawn.Plural(playoffs + lateTrip, "trip")} · {Drawn.Plural(finals, "final")}", Drawn.Ink, "Seasons that reached the playoffs, this one included, and finals, counted at each review."),
            new("HONOURS", honours.Count.ToString(), honours.Count > 0 ? Drawn.Gold : Drawn.Ink, "Titles, promotions, cups, finals, Coach of the Year awards and medals with a national team."),
        };

        var miles = book.Milestones.Select(m => (Key: m.Date, Row: new MilestoneRow(m.Date.ToString("MMM d, yyyy"), m.Text))).ToList();
        if (c.SeasonLogFromStart)
        {
            var pro = c.SeasonLog.Where(x => !x.College).OrderBy(x => x.Season).ToList();
            void First(Func<CoachLogSeason, bool> when, string text)
            {
                if (pro.FirstOrDefault(when) is { } x) miles.Add((new DateOnly(x.Season + 1, 6, 1), new MilestoneRow(JobRecords.Season(x.Season), $"{text} ({x.Team}).")));
            }
            First(x => x.Wins > x.Losses, "First winning season as a pro coach");
            First(x => x.HadPlayoffs && x.Achieved >= SeasonGoal.Playoffs, "First playoffs");
            First(x => x.HadPlayoffs && x.Achieved >= SeasonGoal.Finals, "First final");
            First(x => x.Achieved == SeasonGoal.Title, "First title");
            int sum = 0;
            foreach (var x in pro) { int before = sum; sum += x.Wins; foreach (int m in CoachingLegacy.WinMarks.Where(m => m > 1 && before < m && sum >= m)) miles.Add((new DateOnly(x.Season + 1, 6, 1), new MilestoneRow(JobRecords.Season(x.Season), $"{m} wins as a pro head coach."))); }
        }
        MilestoneRows = miles.OrderByDescending(x => x.Key).Select(x => x.Row).Take(10).ToList();
        HasMilestoneRows = MilestoneRows.Count > 0;

        // Your coaching tree: assistants who became college head coaches, and the one who may be next (the rule, never the draw).
        var tree = new List<TreeCard>();
        if (cw != null)
        {
            foreach (var b in book.Tree)
            {
                // Career ties step 6: what he took from you, and whether a bench of his plays it.
                string runs = s.LeanedBenchOf(b.Name) is { } lb ? $"Runs your {s.LeanText(lb)}"
                    : b.System is { } bs && b.Scheme is { } bd ? $"Took your {GameSession.LeanWords(bs, bd)}" : "";
                string runsTip = runs.Length == 0 ? "" : $"He was your assistant at {b.FromProgram} until spring {b.Year}: his teams lean to the system and scheme you ran then. A roster that suits something else can still overrule it.";
                tree.Add(cw.BenchNamed(b.Name) is { } now && cw.Program(now.ProgramId) is { } t ? new TreeCard(b.Name, $"Head coach, {t.City}", $"{(now.ProgramId == b.ProgramId ? $"Since {b.Year}" : $"Left you in {b.Year}")} · {now.Record}", false, runs, runsTip)
                    : new TreeCard(b.Name, $"Took the {b.Program} job", $"{b.Year} · no longer a head coach", false, runs, runsTip));
            }
            if (s.Employed && s.InCollege)
            {
                int here = book.Seasons.Count(x => x.ProgramId == s.HumanTeam.Id) + (s.CoachingThisCollegeSeason && !book.Seasons.Any(x => x.Year == s.League.Season) ? 1 : 0);
                foreach (var a in s.HumanTeam.Staff.Where(x => x.Role == StaffRole.AssistantCoach).OrderByDescending(x => x.Coaching))
                {
                    bool ready = here >= CoachingLegacy.TreeSeasons && a.Coaching >= CoachingLegacy.TreeCoaching;
                    tree.Add(new TreeCard(a.Name, $"Your assistant · Coaching {a.Coaching}", ready ? "Ready: may leave in the spring" : a.Coaching < CoachingLegacy.TreeCoaching ? $"Needs Coaching {CoachingLegacy.TreeCoaching}" : $"Needs {CoachingLegacy.TreeSeasons} seasons with you here", ready));
                }
            }
        }
        TreeCards = tree;
        HasTree = cw != null && (s.Employed && s.InCollege || book.Tree.Count > 0);
        TreeRoot = s.Employed ? $"You · {s.HumanTeam.City}" : "You";
        TreeNote = $"After {CoachingLegacy.TreeSeasons} seasons at your program, an assistant of yours with Coaching {CoachingLegacy.TreeCoaching}+ may take a head job in the spring. He takes your system with him.";
    }

    internal static string Reach(int r) => r switch { 7 => "National champions", 6 => "National final", 5 => "Final Four", 4 => "Elite Eight", 3 => "Sweet 16", 2 => "Round of 32", 1 => "Round of 64", 0 => "First Four", _ => "No NCAA bid" };

    private void BuildRivals()
    {
        var s = Session; var cw = s.World.College;
        RivalSorts = new[] { s.InCollege ? "By reputation" : "By club standing", "Toughest for you", "A to Z" }.Select((t, i) => new DrawnPill(t, _sort == i, new RelayCommand(() => { _sort = i; BuildRivals(); }))).ToList();
        RivalRows = new(); RivalsEmpty = s.Employed ? "" : "Out of work: the coaches you face are listed here once you have a job.";
        RivalsTitle = "RIVAL COACHES";
        if (!s.Employed) return;
        s.SyncHeadToHead();
        (string, int, int) Series(Team t)
        {
            var h = s.HeadToHeadBook.Of(s.HumanTeam.Id, t.Id);
            // The book is the club's. Only a first job's meetings are all yours; after a move they can be your predecessor's.
            if (h.Games > 0 && s.Coach.History.Count > 0) return ($"{s.HumanTeam.Abbreviation} {h.Wins}-{h.Losses}" + (h.Wins == h.Losses ? " · even" : ""), h.Wins, h.Losses);
            return (h.Games == 0 ? "Not met yet" : $"You {h.Wins}-{h.Losses}" + (h.Wins < h.Losses ? " · they have your number" : h.Wins == h.Losses ? " · even" : ""), h.Wins, h.Losses);
        }
        var rows = new List<RivalRow>();
        if (s.InCollege && cw != null)
        {
            int me = s.HumanTeam.Id; string conf = cw.ConferenceOf[me];
            RivalsTitle = $"RIVAL COACHES · THE {s.MyConference!.Short.ToUpperInvariant()} AND YOUR RIVALS";
            RivalRecordHeader = "AT THE PROGRAM"; RivalRepHeader = "REPUTATION"; RivalRepTip = "His winning, his NCAA bids and titles, and the size of his job (1 to 99).";
            bool booked = cw.Season.ChampionId != null && s.Phase == SessionPhase.Offseason; // as RefreshRivalCoaches
            var rivals = cw.RivalsOf(me).Select(x => x.RivalId).ToHashSet();
            foreach (var t in cw.Programs.Where(t => t.Id != me && (rivals.Contains(t.Id) || cw.ConferenceOf.GetValueOrDefault(t.Id) == conf)))
            {
                if (cw.BenchOf(t.Id) is not { } b) continue;
                var (nw, nl) = booked ? (0, 0) : cw.RegularSeasonRecord(t.Id);
                var (line, w, l) = Series(t);
                rows.Add(new RivalRow(b.Name, t, RivalCoaches.StyleLabel(b.Style), $"{b.Wins + nw}-{b.Losses + nl}",
                    $"{char.ToUpperInvariant(b.SeasonText[0])}{b.SeasonText[1..]}. Career {b.CareerWins + nw}-{b.CareerLosses + nl}, {Drawn.Plural(b.Bids, "NCAA bid")}, {Drawn.Plural(b.Titles, "title")}.", cw.ReputationOf(b), line, w, l, rivals.Contains(t.Id)));
            }
        }
        else
        {
            RivalsTitle = $"RIVAL COACHES · {(s.InNabl ? Hardwood.Core.Names.Brand.TopShort : s.HumanLeagueName).ToUpperInvariant()}";
            RivalRecordHeader = "THIS SEASON"; RivalRepHeader = "CLUB STANDING"; RivalRepTip = "The size of his job: how the club's squad and spending rank, as clubs weigh it when they hire. The pros keep no reputation for a computer coach.";
            var ctx = s.ContextOf(s.HumanTeam);
            foreach (var r in s.MyStandings.All().Where(r => r.Team != s.HumanTeam && r.Team.CoachName is not ("" or "Interim coach")))
            {
                var (line, w, l) = Series(r.Team);
                rows.Add(new RivalRow(r.Team.CoachName, r.Team, RivalCoaches.StyleLabel(RivalCoaches.StyleOf(r.Team.CoachName)), $"{r.Wins}-{r.Losses}", $"{r.Team.FullName} this season.",
                    (int)Math.Round(Math.Clamp(Board.Prestige(ctx, r.Team), 0, 100)), line, w, l, false));
            }
        }
        RivalRows = (_sort switch
        {
            1 => rows.OrderBy(r => r.Wins + r.Losses == 0).ThenBy(r => r.Wins - r.Losses).ThenByDescending(r => r.Rep),
            2 => rows.OrderBy(r => r.Team.FullName, StringComparer.Ordinal),
            _ => rows.OrderByDescending(r => r.Rep).ThenBy(r => r.Team.FullName, StringComparer.Ordinal),
        }).ToList();
        if (rows.Count == 0) RivalsEmpty = "No other coaches to list yet.";
    }
}
