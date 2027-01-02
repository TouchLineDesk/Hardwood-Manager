using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 287 (S2): one slot of the practice calendar: a session in its colour, or a game / travel / recovery drawn
/// over it from this week's schedule.</summary>
public sealed record WeekCell(int Slot, int Day, int Part, string Text, string Sub, IBrush Fill, bool IsSchedule, string Tip)
{
    /// <summary>A slot with a game, travel or recovery in it this week isn't painted (your session there shows in other weeks).</summary>
    public bool Paintable => !IsSchedule;
    public StaffViewModel? Owner { get; init; }
}

/// <summary>Run 287 (S2): a session on the palette; the picked one is what a click on the calendar puts in a slot.</summary>
public sealed partial class SessionChoice : ObservableObject
{
    public required PracticeSession Session { get; init; }
    public required string Name { get; init; }
    public required IBrush Fill { get; init; }
    public required string Tip { get; init; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Shade))] private bool _picked;
    /// <summary>The sessions you haven't picked are dimmed.</summary>
    public double Shade => Picked ? 1 : 0.45;
    public StaffViewModel? Owner { get; set; }
}

/// <summary>Run 287 (S2): a day of the calendar: its name, what's on, and its load (<paramref name="Bar"/> 0–1 of a heavy day's 9).</summary>
public sealed record WeekDay(string Name, string Sub, IBrush NameFg, string Load, IBrush LoadFg, IBrush LoadBrush, string Tip, double Bar)
{
    public double Pct => Math.Clamp(Bar, 0, 1) * 100;
}

/// <summary>Run 368: a three-step gauge with one sentence ("Development pace · by the summer · Normal").</summary>
public sealed record PlanGauge(string Label, string When, string Value, IBrush Fg, IBrush[] Steps, string Text);

/// <summary>Run 368: the picked session: what it adds and what it costs.</summary>
public sealed record SessionPanel(string Name, string Hint, string Text, IBrush Fill, List<PlanChip> Adds, List<PlanChip> Costs, string Foot);

/// <summary>Run 368 (queue item 16, `danny-training-plan-mockup-dec5`): the Training plan's team week as drawn. Click a session, click a
/// slot; the side panel says what the week does and what the session adds and costs. Nothing changes on hover. Every claim is the game's
/// own rule: the week's load is the training intensity, and a week of your own that leans on one area tilts the players who follow it.</summary>
public sealed partial class StaffViewModel
{
    private static readonly IBrush GameFill = Drawn.RedBar, TravelFill = Drawn.B("#3A4250"), OffFill = Drawn.B("#335B6470"), Idle = Drawn.B("#3A4250");
    private static readonly Dictionary<PracticeSession, IBrush> SessionFills = PracticeWeek.All.ToDictionary(i => i.Session, i => Drawn.B(i.Colour));

    /// <summary>The Training plan's two views.</summary>
    public const int WeekView = 0, FocusView = 1;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowWeek), nameof(ShowFocus), nameof(TrainingViews))] private int _trainingSub;
    public bool ShowWeek => TrainingSub == WeekView;
    public bool ShowFocus => TrainingSub == FocusView;
    public IReadOnlyList<ViewTab> TrainingViews => new[] { "Team week", "Individual focus" }.Select((x, i) => new ViewTab(x, i == TrainingSub, new RelayCommand(() => TrainingSub = i))).ToList();

    [ObservableProperty] private List<WeekCell> _weekCells = new();
    [ObservableProperty] private List<WeekDay> _weekDays = new();
    public List<SessionChoice> SessionChoices { get; } = PracticeWeek.All.Select(i => new SessionChoice
    {
        Session = i.Session, Name = i.Short, Fill = SessionFills[i.Session], Tip = $"{i.Name}: {i.Text}", Picked = i.Session == PracticeSession.Shooting,
    }).ToList();
    private SessionChoice Brush => SessionChoices.First(c => c.Picked);
    /// <summary>The slot last clicked ("Tue morning"), until another session is picked.</summary>
    private string _placed = "";

    [ObservableProperty] private SessionPanel? _sessionCard;
    [ObservableProperty] private List<PlanGauge> _gauges = new();
    [ObservableProperty] private List<DrawnPill> _readyWeeks = new();
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasWeekMorale))] private string _weekMorale = "";
    public bool HasWeekMorale => WeekMorale.Length > 0;
    /// <summary>H863 (run 609): the practice done this season (empty before its first day, and in a save from before it was counted).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasPracticeSoFar))] private string _practiceSoFar = "";
    public bool HasPracticeSoFar => PracticeSoFar.Length > 0;
    [ObservableProperty] private string _weekSummary = "";
    [ObservableProperty] private string _planLine = "";
    [ObservableProperty] private bool _weekIsYours;
    [ObservableProperty] private string _growTag = "";
    [ObservableProperty] private IBrush _growBg = Drawn.AmberBg;
    [ObservableProperty] private IBrush _growFg = Drawn.Amber;
    /// <summary>H953 (bug run B11): the title follows the switch.</summary>
    public string PlannerTitle => DelegateTraining ? "Your development coach plans training" : "You plan training";
    public string PlannerText => DelegateTraining ? "He sets the week's load and each player's focus every Monday. The calendar is greyed out until you take it back." : "You plan the week and each player's focus yourself.";
    public IBrush PlannerEdge => DelegateTraining ? Drawn.GreenBar : Drawn.Line;
    public double PlanOpacity => DelegateTraining ? 0.55 : 1;
    public const string PlannerLock = "Your development coach plans training: switch him off above to change it";

    public string[] HowTrainingWorks => StaffTrainsHere
        ? new[]
        {
            LoadLine, TradeLine,
            "3 · The week's lean → if one kind is 40% of your own week's work (load 6 or more), players set to \"Follow the week\" develop that area faster. A skill lean slows the other two skills.",
            "4 · Game nights → training doesn't change how you play tonight. Only hard days you set do, through morale.",
        }
        : new[]
        {
            LoadLine, TradeLine,
            "3 · What a day works on → nothing in this league: focus and your staff don't change growth here, only how hard you practise does.",
            "4 · Game nights → training doesn't change how you play tonight. Only hard days you set do, through morale.",
        };

    // H863 (run 609): every practice day counts, and the trade has a price on both sides.
    private const string LoadLine = "1 · Every practice day counts → growth lands on the first of each month, November to July, and reads all your practice since the last one. A game's injury risk reads about your last two weeks.";
    private string TradeLine => $"2 · The trade → the hardest week: players grow {StaffEffects.HardGrowth * 100:0}% faster, with "
        + (Session.InCollege ? $"{1 + StaffEffects.CollegeHardRisk:0} times the injuries" : $"{StaffEffects.HardRisk * 100:0}% more injuries")
        + $". No practice at all: {StaffEffects.RestGrowth * 100:0}% slower, with {(Session.InCollege ? StaffEffects.CollegeRestRisk : StaffEffects.RestRisk) * 100:0}% fewer.";

    internal static string AreaName(AttrGroup g) => g == AttrGroup.Defense ? "Defence" : g.ToString();
    private static bool IsSkill(AttrGroup? g) => g is AttrGroup.Shooting or AttrGroup.Playmaking or AttrGroup.Defense;
    private static string Others(AttrGroup g) => string.Join(" + ", new[] { AttrGroup.Shooting, AttrGroup.Playmaking, AttrGroup.Defense }.Where(x => x != g).Select(AreaName));
    private static string Short(AttrGroup g) => g switch { AttrGroup.Shooting => "SHO", AttrGroup.Playmaking => "PLY", AttrGroup.Defense => "DEF", AttrGroup.Mental => "MEN", _ => "PHY" };

    [RelayCommand]
    private void PickSession(SessionChoice choice)
    {
        foreach (var c in SessionChoices) c.Picked = c == choice;
        _placed = "";
        FillCard();
    }

    [RelayCommand]
    private void Paint(WeekCell cell)
    {
        if (_loading || !Session.Employed || !TrainingManual || !cell.Paintable) return;
        var plan = Session.HumanTeam.Training;
        _placed = $"{PracticeWeek.DayNames[cell.Day]} {PracticeWeek.PartNames[cell.Part].ToLowerInvariant()}";
        if (plan.Sessions()[cell.Slot] == Brush.Session) { FillCard(); return; }   // no change, so a ready week and its intensity stay
        plan.Set(cell.Slot, Brush.Session);
        AfterWeekChanged();
    }

    /// <summary>A ready-made week: sessions balanced up to a load (it costs no morale), or the defence week.</summary>
    public void UseReadyWeek(int intensity) => ChangeWeek(p => p.SetIntensity(intensity));
    private void ChangeWeek(Action<TrainingPlan> change)
    {
        if (_loading || !Session.Employed || !TrainingManual) return;   // H52 (run 84)
        change(Session.HumanTeam.Training);
        _placed = "";
        AfterWeekChanged();
    }

    private void AfterWeekChanged()
    {
        foreach (var r in Ours) SetImpact(r);
        FillWeek();
        FillPlayers();   // the projections and "Follow the week" read the new week
        Session.SaveNow();
    }

    /// <summary>Builds the calendar for the week that holds today: your sessions, with the schedule drawn over them.</summary>
    internal void FillWeek()
    {
        var s = Session; var plan = s.HumanTeam.Training;
        var week = plan.Sessions();
        var monday = s.Today.AddDays(-(((int)s.Today.DayOfWeek + 6) % 7));
        var games = s.Employed ? s.MyGames().Concat(s.SeriesGamesAhead()).Where(g => g.Date >= monday.AddDays(-1) && g.Date <= monday.AddDays(7)).ToList() : new();
        var cells = new List<WeekCell>();
        var days = new List<WeekDay>();
        for (int d = 0; d < PracticeWeek.Days; d++)
        {
            var date = monday.AddDays(d);
            var game = games.FirstOrDefault(g => g.Date == date);
            var after = games.FirstOrDefault(g => g.Date == date.AddDays(-1));
            var nextRoad = games.FirstOrDefault(g => g.Date == date.AddDays(1) && !g.Home && !g.Neutral);
            double load = 0;
            for (int part = 0; part < PracticeWeek.Parts; part++)
            {
                int slot = d * PracticeWeek.Parts + part;
                var info = PracticeWeek.Of(week[slot]);
                string when = $"{PracticeWeek.DayNames[d]} {PracticeWeek.PartNames[part].ToLowerInvariant()}";
                if (part == 2 && game != null)
                {
                    cells.Add(new WeekCell(slot, d, part, "GAME", game.Played ? $"{(game.Us > game.Them ? "W" : "L")} {game.Us}-{game.Them}" : $"{At(game)} {game.Opponent.Abbreviation}", GameFill, true,
                        $"{when}: {(game.Home ? "home" : game.Neutral ? "neutral site" : "road")} game against {game.Opponent.FullName} ({game.Competition})."));
                    load += 3;
                }
                else if (part == 0 && after != null)
                    cells.Add(new WeekCell(slot, d, part, "Recovery", "after a game", SessionFills[PracticeSession.Recovery], true, $"{when}: recovery after last night's game (no load)."));
                else if (part == 2 && nextRoad != null)
                    cells.Add(new WeekCell(slot, d, part, "TRAVEL", $"to {nextRoad.Opponent.Abbreviation}", TravelFill, true, $"{when}: travel to tomorrow's game at {nextRoad.Opponent.FullName}."));
                else
                {
                    string does = info.Load <= 0 ? "rest" : (!StaffTrainsHere ? "" : info.Trains is { } g ? $"+{Short(g)} · " : "+ALL · ") + $"−{info.Load:0.#}";
                    cells.Add(new WeekCell(slot, d, part, info.Short, does, info.Session == PracticeSession.Off ? OffFill : SessionFills[info.Session], false, $"{when}: {info.Name}. {info.Text}"));
                    load += info.Load;
                }
            }
            bool hard = plan.Week != null && PracticeWeek.IsHardDay(week, d);
            var (word, fg, bar) = hard ? ("Hard day", Drawn.Red, Drawn.RedBar) : load >= 6 ? ("Heavy", Drawn.Red, Drawn.RedBar) : load >= 3 ? ("Normal", Drawn.Muted, Drawn.GreenBar) : load > 0 ? ("Light", Drawn.Muted, Idle) : ("Rest", Drawn.Muted, Idle);
            days.Add(new WeekDay(PracticeWeek.DayNames[d], game == null ? $"{date:MMM d}" : $"{At(game)} {game.Opponent.Abbreviation}", game != null ? Drawn.Amber : Drawn.Ink, word, fg, bar,
                $"{date:dddd, MMM d}: load {load:0.#} (a game counts 3; 6 or more is heavy)." + (hard ? $" Three loaded sessions in your week's {date:dddd} take {PracticeWeek.HardDayCost:0.#} off each player's morale target." : ""), load / 9.0));
        }
        foreach (var c in SessionChoices) c.Owner = this;
        WeekCells = cells.Select(c => c with { Owner = this }).OrderBy(c => c.Part).ThenBy(c => c.Day).ToList();   // row by row for the grid
        WeekDays = days;
        WeekIsYours = plan.Week != null;
        WeekSummary = $"Week load {PracticeWeek.Load(week):0.#} of {PracticeWeek.FullLoad:0} → intensity {plan.Intensity}" + (WeekIsYours ? " · your week" : " · a ready-made week");
        double cost = plan.Week == null ? 0 : PracticeWeek.MoraleEffect(week);
        WeekMorale = cost > -0.5 ? "" : $"Morale: {Drawn.Plural(PracticeWeek.HardDays(week), "hard day")} (three loaded sessions): {-cost:0.#} off each player's morale target. A day off wins back {PracticeWeek.DayOffBack:0}.";
        PlanLine = !s.Employed ? "Out of work: no practice to plan." : GamesLine(games.Where(g => g.Date >= monday && g.Date <= monday.AddDays(6)).ToList());
        ReadyWeeks = new (string Name, int Intensity)[] { ("Balanced", 50), ("Light (rest week)", 25), ("Heavy (no games)", 80) }
            .Select(r => new DrawnPill(r.Name, plan.Week == null && plan.Intensity == r.Intensity, new RelayCommand(() => UseReadyWeek(r.Intensity))))
            .Append(new DrawnPill("Defence focus", plan.Week == PracticeWeek.DefenceWeek, new RelayCommand(() => ChangeWeek(p => p.SetWeek(PracticeWeek.DefenceWeek))))).ToList();
        FillGauges(plan, week);
        FillCard();
        FillGrowTag();
        FillBalance();   // run 613
        FillDrawn(week, games);   // run 367: the tiles, the table and This week read the same plan
    }

    private static string At(MyGame g) => g.Home || g.Neutral ? "vs" : "at";

    private string GamesLine(List<MyGame> games)
    {
        if (games.Count == 0) return "No games this week.";
        string Who(MyGame g) => games.Count > 2 ? g.Opponent.Abbreviation : Session.InCollege ? g.Opponent.City : Session.InNabl && g.Opponent.Name.Length > 0 ? g.Opponent.Name : g.Opponent.FullName;
        string[] words = { "", "One", "Two", "Three", "Four", "Five", "Six", "Seven" };
        return $"{words[Math.Min(7, games.Count)]} game{(games.Count == 1 ? "" : "s")} this week: {string.Join(", ", games.Select(g => $"{At(g)} {Who(g)} {(games.Count > 2 ? g.Date.ToString("ddd") : g.Date.ToString("dddd"))}"))}.";
    }

    private void FillGauges(TrainingPlan plan, PracticeSession[] week)
    {
        static IBrush[] Steps(int n, IBrush on) => Enumerable.Range(0, 3).Select(i => i < n ? on : Drawn.Track).ToArray();
        int step = plan.Intensity < 30 ? 1 : plan.Intensity > HeavyFrom ? 3 : 2;
        var lean = plan.Week != null ? PracticeWeek.Tilt(week) : null;
        int follow = Session.HumanTeam.Roster.Count(p => !plan.Focus.ContainsKey(p.Id));
        var list = new List<PlanGauge>();
        bool over = Session.Phase != SessionPhase.Offseason && Session.MyGamesDone;   // no practice left to count: the season you had decides
        double pace = (over ? Session.PracticeAhead(plan.Intensity) : StaffEffects.LoadGrowth(plan.Intensity)) - 1, risk = StaffEffects.LoadRisk(plan.Intensity, Session.InCollege) - 1;
        list.Add(new("Development pace", "every month", Against(pace), pace < -0.005 ? Drawn.Amber : Drawn.Green, Steps(over ? 2 : step, step == 1 && !over ? Drawn.AmberBar : Drawn.GreenBar), WorthLine(over)));
        if (StaffTrainsHere)
            list.Add(new("The week's lean", "every month", lean is { } l ? AreaName(l) : "None", lean != null ? Drawn.Gold : Drawn.Muted, Steps(lean != null ? 3 : 1, lean != null ? Drawn.Gold : Idle),
                lean is not { } a ? "Players who follow the week develop evenly. Put 40% of your own week's work (load 6 or more) on one kind to lean it."
                : IsSkill(a) ? $"Players who follow the week ({follow}) develop {AreaName(a)} faster and the other two skills slower. Players with their own focus ignore the lean."
                : $"Players who follow the week ({follow}) get extra {AreaName(a)} growth. Players with their own focus ignore the lean."));
        list.Add(new("Injury risk", "every game", Against(risk), new[] { Drawn.Green, Drawn.Muted, Drawn.Red }[step - 1], Steps(step, new[] { Drawn.GreenBar, Drawn.Bar, Drawn.RedBar }[step - 1]),
            (step == 3 ? "More injuries in games. " : step == 2 ? "" : "Fewer injuries: good in a heavy schedule. ")
            + (Session.Phase != SessionPhase.Offseason && plan.Load is { } done && done.Season == Session.League.Season ? $"Your players carry about two weeks of work, so a change shows little by little: {Against(StaffEffects.LoadRisk(done.Recent, Session.InCollege) - 1).ToLowerInvariant()} today." : "A change takes about two weeks to show in full.")));
        Gauges = list;
        PracticeSoFar = Session.Phase != SessionPhase.Offseason && plan.Load is { SeasonAverage: { } season, MonthAverage: { } month } log && log.Season == Session.League.Season
            ? $"Your practice so far: {(log.MonthDays > 0 && !over ? $"load {month:0} since growth last landed, " : "load ")}{season:0} over the season (a balanced week is {PracticeLoad.Normal})." : "";
    }

    /// <summary>The load above which a week is called heavy. College legs pay for it sooner (<see cref="StaffEffects.CollegeHardRisk"/>).</summary>
    private int HeavyFrom => Session.InCollege ? 60 : 70;

    /// <summary>A rate against a balanced week's: "+12%", or "Normal".</summary>
    private static string Against(double change) => Math.Round(change * 100) == 0 ? "Normal" : $"{(change > 0 ? "+" : "−")}{Math.Abs(change) * 100:0}%";

    /// <summary>H863 (run 609): what this week is worth to this squad, so the coach can weigh it against the injuries.</summary>
    private string WorthLine(bool over)
    {
        var s = Session;
        if (!s.Employed) return "";
        if (over) return "Your games are over, so a new week changes nothing until autumn. The growth still to come this year reads the season's practice.";
        if (s.HumanTeam.Training.Intensity == PracticeLoad.Normal) return "The usual pace for everyone. A harder week grows your players faster, at a price in injuries.";
        var (points, most) = s.PracticeWorth();
        if (most == null || Math.Abs(points) < 0.05) return "Worth nothing to this squad now: nobody here has growth left this year.";
        return $"{(s.Phase == SessionPhase.Offseason ? "Kept up next season" : "Kept up for the rest of the season")}, {(points > 0 ? "it is worth" : "it costs")} about {Math.Abs(points).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} ability points across your squad, against a balanced week. {most.Name} {(points > 0 ? "gains" : "loses")} the most.";
    }

    private void FillCard()
    {
        var b = Brush; var i = PracticeWeek.Of(b.Session);
        var adds = new List<PlanChip>(); var costs = new List<PlanChip>();
        if (i.Load <= 0) adds.Add(PlanChip.Add("Rest: lowers the week's load"));
        else
        {
            string little = i.Load <= 1 ? " (small)" : "";
            if (StaffTrainsHere) adds.Add(PlanChip.Add(i.Trains is { } g ? (IsSkill(g) ? $"{AreaName(g)} skills" : $"{AreaName(g)} attributes{little}") : "Every area: no lean"));
            adds.Add(PlanChip.Add($"Development pace for everyone{little}"));
        }
        if (i.Load <= 0) costs.Add(PlanChip.Cost("No work toward growth"));
        else costs.Add(PlanChip.Cost($"Load {i.Load:0.#}: " + (i.Load >= 3 ? "the most injury risk" : i.Load <= 1 ? "almost no injury risk" : "injury risk")));
        if (StaffTrainsHere && i.Trains is { } t && IsSkill(t)) costs.Add(PlanChip.Cost($"{Others(t)} grow slower if the week leans {AreaName(t)}"));
        SessionCard = new(i.Name, _placed.Length > 0 ? $"Placed: {_placed}" : "Your brush: click slots to place it", i.Text, b.Fill, adds, costs,
            (StaffTrainsHere && i.Trains != null ? $"{AreaName(i.Trains.Value)} grows faster only if your week leans that way. Growth lands month by month. " : "")
            + (i.Load >= PracticeWeek.LoadedSession ? "Three loaded sessions in one day cost a little morale." : i.Load <= 0 ? "A whole day off wins back morale that hard days cost." : "Too light to make a hard day."));
    }

    /// <summary>Your own Development rating: the season's end gives it a point when you plan training for enough young players.</summary>
    private void FillGrowTag()
    {
        var s = Session;
        if (!s.Employed) { GrowTag = "Out of work"; (GrowBg, GrowFg) = (Drawn.Row, Drawn.Grey); return; }
        var line = s.GrowthSoFar().Single(g => g.Attr == CoachAttr.Development);
        int young = s.HumanTeam.Roster.Count(p => p.Age(s.Today) <= GameSession.GrowthYoungAge);
        bool full = s.Coach[CoachAttr.Development] >= Coach.MaxAttr;
        GrowTag = full ? "Your Development rating is at its best" : DelegateTraining ? "Your Development rating doesn't grow while he plans"
            : line.Picked ? $"✓ Your Development rating grows: you plan {young} young players"
            : line.Met ? "Your Development rating waits: two others grow first" : $"Plan for {GameSession.GrowthYoung}+ players aged {GameSession.GrowthYoungAge} or under to grow your Development rating";
        (GrowBg, GrowFg) = line.Picked || full ? (Drawn.GreenBg, Drawn.Green) : (Drawn.AmberBg, Drawn.Amber);
    }
}
