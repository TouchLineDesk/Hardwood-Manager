using Avalonia;
using Avalonia.Layout;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 346: an event on the year's timeline, placed in pixels on its lane (row by row, so labels never collide).</summary>
public sealed record YearChip(string Id, string Label, double X, double Width, double Top, IBrush Bg, IBrush Fg, IBrush Border, double Faded, string Tip, IRelayCommand Pick,
                              double BarWidth, IBrush Bar, HorizontalAlignment BarSide, Thickness LabelAt);

/// <summary>Run 346: one lane of the timeline (a game mechanic) with its colour and its events.</summary>
public sealed record YearLane(string Label, IBrush Colour, IBrush Fg, double Height, IReadOnlyList<YearChip> Chips, double TodayX, bool TodayShown, double TimelineWidth);

/// <summary>Run 346: a month's column on the timeline.</summary>
public sealed record YearMonth(string Label, double X, double Width, IBrush Fg);

/// <summary>Run 346: a row of "Coming up": a date tile, the event, what it means for you and a tag.</summary>
public sealed record YearUpcoming(string Id, string Month, IBrush MonthBrush, string Day, string Label, string Sub, string Tag, IBrush TagBg, IBrush TagFg,
                                  IBrush Bg, IBrush Border, IRelayCommand Pick)
{
    public bool HasSub => Sub.Length > 0;
}

/// <summary>Run 346: one option of a choice event, with what it gives, the staff default or your pick, and why it's greyed.</summary>
public sealed record YearOption(string Label, string Info, string Tag, IBrush TagFg, IBrush Bg, IBrush Border, bool Enabled, string Reason, IRelayCommand Pick)
{
    public double Faded => Enabled ? 1 : 0.5;
}

/// <summary>
/// Run 346 (queue item 5 of `danny-build-the-mockups-first-dec5`; Danny's approved mock-up `danny-year-calendar-dec5`,
/// https://claude.ai/artifact/A6X5mtN5BQv5LM4M9eY7tc 'College year'): "The year", the Schedule page's first view for a college
/// coach. A timeline from August to July with one lane per game mechanic (Season, Recruiting, Academics, Program), a gold
/// line for today, past events faded and an amber outline on any event that waits for your choice; "Coming up" (the next
/// seven events with what each means for you); and the picked event's panel (what it does, and for the road events your
/// options, the staff's default and your pick). Every date is the game's own rule (<see cref="MarchCalendar"/>,
/// <see cref="CollegeWorld"/>'s road and recruiting calendar, <see cref="Academics"/>, the session's season review and summer);
/// every choice is <see cref="GameSession.ChooseRoad"/>. Choices never hold the game (the Inbox rule: only questions do).
/// </summary>
public sealed partial class YearViewModel : PageViewModel
{
    public YearViewModel(MainViewModel shell) : base(shell) { }
    public override string Title => "The year";

    private static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));
    public static readonly IBrush LaneBg = B("#13161D"), ChipLine = B("#2C3340"), ChooseLine = B("#F59E0B"), RowBg = B("#1A1F28"), RowLine = B("#232935"),
        ChooseRowLine = B("#5A4520"), ChooseTagBg = B("#3A2E14"), NowTagBg = B("#14243F"), NowTagFg = B("#9CC4FF");

    /// <summary>The lanes' colours: (label, colour, ink, chip background).</summary>
    public static readonly IReadOnlyDictionary<string, (string Label, IBrush Col, IBrush Fg, IBrush Bg)> Lanes = new Dictionary<string, (string, IBrush, IBrush, IBrush)>
    {
        ["season"] = ("SEASON", B("#3B82F6"), B("#9CC4FF"), B("#14243F")),
        ["recruit"] = ("RECRUITING", B("#C9A24A"), B("#F0C56A"), B("#2A2414")),
        ["school"] = ("ACADEMICS", B("#A78BFA"), B("#C9B8FF"), B("#251F3A")),
        ["program"] = ("PROGRAM", B("#22C55E"), B("#7FDCA0"), B("#1E3A2A")),
    };

    /// <summary>The timeline's widest and narrowest widths in pixels (the months share it). The page fits it to the panel;
    /// below the narrowest the panel scrolls sideways.</summary>
    public const double MaxTimelineWidth = 1200, MinTimelineWidth = 300;   // H764 (bug run B1): was 720, which scrolled at large text and cut names
    /// <summary>The timeline's width now (the view sets it from the panel's width).</summary>
    [ObservableProperty] private double _timelineWidth = 960;

    /// <summary>The view's panel changed width: fit the timeline to it and place the chips again.</summary>
    public void FitTo(double available)
    {
        double w = Math.Clamp(Math.Floor(available), MinTimelineWidth, MaxTimelineWidth);
        bool scrolls = available < MinTimelineWidth;
        if (scrolls != _scrolls) { _scrolls = scrolls; if (IsOpen) Legend = LegendText(Session.Today); }
        if (w >= TimelineWidth && w - TimelineWidth < 8) return;   // review: no redraw for every pixel of a drag
        TimelineWidth = w;
        if (IsOpen && Events.Count > 0) Draw();
    }
    /// <summary>H764 (bug run B1): the panel is narrower than the year, so the key says that the months scroll.</summary>
    private bool _scrolls;
    private string LegendText(DateOnly today) => (_scrolls ? "Scroll sideways for the rest of the year. " : "")
        + $"Gold line: today ({today:MMM d}). Faded: done. Amber outline: you have a choice to make. Click any event.";

    /// <summary>H764: where the scrolled year opens, as near <paramref name="wanted"/> as it can with today in view and no further than it scrolls (<paramref name="most"/>): the start of a
    /// month or of an event that cuts the fewest names on the left (none, for most of the year).</summary>
    public double OpensAt(double wanted, double least, double most)
    {
        var chips = LaneRows.SelectMany(l => l.Chips).ToList();
        return Months.Select(m => m.X).Concat(chips.Select(c => c.X)).Where(x => x <= Math.Min(TodayX - 10, most) && x >= Math.Min(least, most))
            .DefaultIfEmpty(Math.Clamp(wanted, 0, most)).MinBy(x => (chips.Count(c => c.X < x - 0.5 && c.X + c.Width > x + 0.5), Math.Abs(x - wanted)));
    }

    /// <summary>The bar of an event of one day.</summary>
    public const double PointWidth = 8;
    public const double ChipHeight = 24, RowStep = 28;
    public const int UpcomingCount = 7;

    /// <summary>A calendar event of the year.</summary>
    public sealed record YearEvent(string Id, string Lane, string Name, DateOnly Start, DateOnly? End, string Text, RoadEvent? Road = null, int ClassOf = 0)
    {
        public DateOnly Last => End ?? Start;
        /// <summary>Over already, whatever its date says (the season review once the summer has begun).</summary>
        public bool Done { get; init; }
        /// <summary>Its date is the game's estimate ("about").</summary>
        public bool About { get; init; }
        public bool Past(DateOnly today) => Done || Last < today;
    }

    [ObservableProperty] private bool _isOpen;
    [ObservableProperty] private string _heading = "Your year";
    [ObservableProperty] private string _headline = "";
    [ObservableProperty] private IBrush _headlineBrush = SquadHeaderModel.Muted;
    [ObservableProperty] private string _closedText = "";
    [ObservableProperty] private IReadOnlyList<ViewTab> _tabs = Array.Empty<ViewTab>();
    [ObservableProperty] private IReadOnlyList<YearMonth> _months = Array.Empty<YearMonth>();
    [ObservableProperty] private IReadOnlyList<YearLane> _laneRows = Array.Empty<YearLane>();
    [ObservableProperty] private double _todayX;
    [ObservableProperty] private bool _todayShown;
    [ObservableProperty] private string _legend = "";
    [ObservableProperty] private IReadOnlyList<YearUpcoming> _upcoming = Array.Empty<YearUpcoming>();
    [ObservableProperty] private string _upcomingEmpty = "";
    [ObservableProperty] private string _selectedId = "";
    // The picked event's panel.
    [ObservableProperty] private string _selLane = "";
    [ObservableProperty] private IBrush _selLaneBg = Brushes.Transparent;
    [ObservableProperty] private IBrush _selLaneFg = Brushes.Transparent;
    [ObservableProperty] private string _selName = "";
    [ObservableProperty] private string _selWhen = "";
    [ObservableProperty] private string _selText = "";
    [ObservableProperty] private IBrush _selBorder = SquadHeaderModel.Line;
    [ObservableProperty] private bool _selHasChoice;
    [ObservableProperty] private string _selChoiceHead = "";
    [ObservableProperty] private IReadOnlyList<YearOption> _selOptions = Array.Empty<YearOption>();
    [ObservableProperty] private string _selNote = "";
    [ObservableProperty] private IBrush _selNoteBrush = SquadHeaderModel.SoftAmber;
    /// <summary>The last road pick's answer from the game ("Summer camp (Jun 15–Jun 17): Elite camp.").</summary>
    [ObservableProperty] private string _feedback = "";
    public bool HasFeedback => Feedback.Length > 0;
    partial void OnFeedbackChanged(string value) => OnPropertyChanged(nameof(HasFeedback));
    public bool HasUpcomingEmpty => UpcomingEmpty.Length > 0;
    partial void OnUpcomingEmptyChanged(string value) => OnPropertyChanged(nameof(HasUpcomingEmpty));

    /// <summary>The events shown (for tests and the panel).</summary>
    public IReadOnlyList<YearEvent> Events { get; private set; } = Array.Empty<YearEvent>();
    /// <summary>The timeline's first day (Aug 1 of the season's year).</summary>
    public DateOnly From { get; private set; }

    /// <summary>The season year the timeline shows: August to July.</summary>
    public static int YearOf(DateOnly today) => today.Month >= 8 ? today.Year : today.Year - 1;

    public override void Refresh()
    {
        var s = Session;
        IsOpen = s.Employed && s.InCollege && s.World.College != null;
        Tabs = ViewTab.Schedule(Shell, year: true);
        if (!IsOpen)
        {
            ClosedText = s.Employed ? "The year calendar shows a college coach's year for now; the pro version comes next." : "You aren't coaching a program: the year opens with your next job.";
            Heading = "Your year"; Headline = ""; LaneRows = Array.Empty<YearLane>(); Upcoming = Array.Empty<YearUpcoming>();
            return;
        }
        var cw = s.World.College!;
        int y = YearOf(s.Today);
        From = new DateOnly(y, 8, 1);
        Events = Build(s, cw, y);
        Heading = $"Your year · {y}-{(y + 1) % 100:00}";
        if (SelectedId.Length == 0 || Events.All(e => e.Id != SelectedId)) SelectedId = DefaultPick(s);
        Draw();
    }

    /// <summary>The event the page opens on: the first open choice, else the next event, else the last one.</summary>
    private string DefaultPick(GameSession s) =>
        (Events.Where(e => Waiting(s, e)).OrderBy(e => e.Start).FirstOrDefault()
         ?? Events.Where(e => !e.Past(s.Today)).OrderBy(e => e.Start).FirstOrDefault()
         ?? Events.LastOrDefault())?.Id ?? "";

    /// <summary>H382 (run 468): "All 14 play" / "The top 15 play" for a conference's tournament.</summary>
    private static string FieldWords(CollegeWorld cw, string? confKey)
    {
        if (confKey == null) return "The conference's teams play";
        int places = cw.TournamentPlaces(confKey);
        int members = cw.InConference(confKey).Count();
        return places >= members ? $"All {members} play" : $"The top {places} play";
    }

    /// <summary>The year's events from the game's own calendar rules.</summary>
    public static List<YearEvent> Build(GameSession s, CollegeWorld cw, int y)
    {
        var list = new List<YearEvent>();
        var me = s.HumanTeam;
        var conf = s.MyConference;
        string confShort = conf?.Short ?? "Conference";
        bool thisSeason = cw.Season.Year == y;
        bool weekdays = thisSeason ? cw.Season.Weekdays : true;
        var mine = thisSeason ? cw.GamesOf(me.Id).ToList() : new List<CollegeGame>();

        // SEASON
        bool sameNight = CollegeWorld.VisitFriday(y) == CollegeWorld.MadnessFriday(y);
        list.Add(new("madness", "season", "Midnight Madness", CollegeWorld.MadnessFriday(y), null,
            "The season opens on campus: the first practice and the crowd." + (sameNight ? " The official-visit weekend is the same night." : $" The official-visit weekend follows on {CollegeWorld.VisitFriday(y):MMM d}.")));
        if (thisSeason && cw.FirstGameDay is { } first)
            list.Add(new("opener", "season", "Season opens", first, null, "Non-conference games: the schedule you planned in the summer."));
        foreach (var g in mine.Where(g => g.Stage is "Invitational" or "Showcase").GroupBy(g => g.Event ?? g.Stage).Take(3))
        {
            var a = g.Min(x => x.Date); var b = g.Max(x => x.Date);
            bool inv = g.First().Stage == "Invitational";
            list.Add(new("ev-" + g.Key, "season", g.Key, a, b > a ? b : null,
                inv ? "An eight-team bracket on a neutral floor, Thanksgiving week." : "A December showcase game on a neutral floor."));
        }
        var confGames = mine.Where(g => g.Stage == "Conference").ToList();
        if (confGames.Count > 0)
            list.Add(new("conf", "season", $"{confShort} play", confGames.Min(g => g.Date), confGames.Max(g => g.Date),
                $"{confGames.Count} conference games. {FieldWords(cw, conf?.Key)} the {confShort} tournament."));
        // H382 (run 468): each conference's own field and days (drawn dates once the tournament is drawn).
        var ct = thisSeason && cw.Season.RoundDates.TryGetValue($"{confShort} tournament", out var drawnCt) && drawnCt.Count > 0 ? drawnCt
            : MarchCalendar.ConferenceTournament(y, weekdays, conf != null ? cw.TournamentRounds(conf.Key) : 3);
        list.Add(new("ctourn", "season", $"{confShort} tournament", ct[0], ct[^1],
            $"{FieldWords(cw, conf?.Key)} it. Win it and you're in March Madness, whatever the seed lines say."));
        list.Add(new("ssun", "season", "Selection Sunday", weekdays ? MarchCalendar.SelectionSunday(y) : ct[^1], null, "The field of 68 is revealed on the Selection Show."));
        var mm = MarchCalendar.Madness(y, weekdays);
        list.Add(new("ncaa", "season", "March Madness", mm[0], mm[^1],
            $"The First Four, then the Round of 64 through the Final Four ({mm[5]:MMM d}) and the final ({mm[6]:MMM d})."));

        // RECRUITING: this year's class (the seniors) until signing day, then next year's road.
        int cls = y + 1;
        list.Add(new("sep1", "recruit", "Seniors open", CollegeWorld.CommitmentsOpen(cls), null, "From Sep 1 the Class of " + cls + " can take visits and commit."));
        var visit = CollegeWorld.RoadStart(RoadEvent.VisitWeekend, cls);
        list.Add(new("visits", "recruit", "Official visit weekend", visit, null, CollegeWorld.RoadHelp(RoadEvent.VisitWeekend), RoadEvent.VisitWeekend, cls));
        list.Add(new("early", "recruit", "Early period", CollegeWorld.EarlySigningStart(cls), CollegeWorld.EarlySigningEnd(cls),
            "The early signing period: many 5- and 4-stars decide."));
        list.Add(new("signing", "recruit", "Signing day", CollegeWorld.SigningDay(cls), null,
            "Everyone left signs. An offered prospect leaning your way signs with you. The next class's road opens the day after.", null, cls));
        foreach (var (id, e, name) in new[] { ("spring", RoadEvent.SpringEvaluation, "Spring evaluation"), ("camp", RoadEvent.Camp, "Summer camp"), ("july", RoadEvent.JulyEvaluation, "July evaluation") })
        {
            var a = CollegeWorld.RoadStart(e, cls + 1); var b = CollegeWorld.RoadDay(e, cls + 1);
            string text = e == RoadEvent.Camp
                ? "A recruiting event, not training: high-school prospects come to your campus for three days. Your own players aren't involved and their ratings don't change. "
                  + "Every camper's interest in you rises."
                : CollegeWorld.RoadHelp(e);
            list.Add(new(id, "recruit", name, a, b > a ? b : null, text, e, cls + 1));
        }

        // ACADEMICS
        list.Add(new("fmid", "school", "Fall midterms", Academics.FallMidterm(y), null, "Who is at risk this term: study hall can lift him."));
        list.Add(new("fgr", "school", "Fall grades", Academics.FallGrades(y), null, $"Below {Academics.PassMark:0.0}: out until {Academics.FallBack(y):MMM d}."));
        list.Add(new("smid", "school", "Spring midterms", Academics.SpringMidterm(y), null, "Flags who needs study hall before the grades."));
        list.Add(new("sgr", "school", "Spring grades", Academics.SpringGrades(y), null, $"Below {Academics.PassMark:0.0}: out until {Academics.SpringBack(y):MMM d}."));

        // PROGRAM: U2 (run 478): the AD's review and the coaching carousel come the day of the national final (they waited for
        // the pros' Finals until then); the summer is July 1.
        var reviewDay = Hardwood.Core.College.MarchCalendar.FinalFour(y).AddDays(2);
        bool summer = CollegeWorld.SchoolYear(s.Today) == y && (s.Phase == SessionPhase.Offseason || cw.Season.ChampionId != null);
        list.Add(new("review", "program", "AD review · carousel", reviewDay, null,
            summer ? "Done: the AD judged your season against his goals, and programs changed coaches (the inbox and the Program page have his verdict)."
                   : "The night of the national final: the AD judges your season against his goals, and programs change coaches. A big season brings calls.")
            { Done = summer, About = !summer });
        list.Add(new("grads", "program", "Seniors graduate", CollegeWorld.SummerAfter(y), null,
            "Your seniors finish their four years and turn pro (the draft follows). Everyone else stays: no early entry, no one-and-dones."));
        double prestige = cw.Prestige.GetValueOrDefault(me.Id, 50);
        long gift = ProgramBuilding.Gift(prestige, ProgramBuilding.BoostersOf(me, prestige));   // review: read, never seed
        list.Add(new("gift", "program", "Boosters' gift", CollegeWorld.SummerAfter(y).AddDays(1), null,
            $"About {ProgramBuilding.Money(gift)} at today's prestige and booster mood; a facility you started opens."));
        return list.OrderBy(e => e.Start).ToList();
    }

    /// <summary>Whether an event can still be chosen for now (a road event of the class you recruit, before its day).</summary>
    public static bool Choosable(GameSession s, YearEvent e) =>
        e.Road is { } r && s.TrailOpen && s.TrailWorld!.RecruitingClass(s.Today) == e.ClassOf && s.Today <= CollegeWorld.RoadDay(r, e.ClassOf)
        && s.TrailWorld.RoadEntry(s.HumanTeam.Id, e.ClassOf, r)?.Result == null;

    /// <summary>Your own pick for a road event (null when your staff will choose).</summary>
    public static string? PickOf(GameSession s, YearEvent e) =>
        e.Road is { } r && s.TrailWorld is { } c && c.RoadEntry(s.HumanTeam.Id, e.ClassOf, r) is { ByStaff: false, Choice: { } ch } ? ch : null;

    /// <summary>An event waiting for your choice (amber): choosable and not picked yet.</summary>
    public static bool Waiting(GameSession s, YearEvent e) => Choosable(s, e) && PickOf(s, e) == null;

    private double Pct(DateOnly d)
    {
        double span = From.AddYears(1).DayNumber - From.DayNumber;
        return Math.Clamp((d.DayNumber - From.DayNumber) / span, 0, 1);
    }

    /// <summary>A chip's width: its label (10 px extra-bold, about 6.4 px a letter) or its range, whichever is wider.</summary>
    public static double LabelWidth(string label) => Math.Ceiling(label.Length * 6.4) + 16;

    /// <summary>Today's bracketology, worked out once per drawing (review: it scans every conference).</summary>
    private BracketProjection? _bp;

    private void Draw()
    {
        var s = Session; var today = s.Today;
        _bp = null;
        TodayX = Pct(today) * TimelineWidth;
        TodayShown = today >= From && today < From.AddYears(1);
        string[] mon = { "Aug", "Sep", "Oct", "Nov", "Dec", "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul" };
        var months = new List<YearMonth>();
        for (int i = 0; i < 12; i++)
        {
            var a = From.AddMonths(i); var b = From.AddMonths(i + 1);
            bool now = today >= a && today < b;
            months.Add(new YearMonth(TimelineWidth < 12 * 34 ? mon[i][..1] : mon[i], Pct(a) * TimelineWidth, (Pct(b) - Pct(a)) * TimelineWidth, now ? SquadHeaderModel.SoftAmber : SquadHeaderModel.Muted));
        }
        Months = months;

        var lanes = new List<YearLane>();
        foreach (var (key, (label, col, fg, bg)) in Lanes)
        {
            var rows = new List<double>(); // each row's right edge so far
            var chips = new List<YearChip>();
            foreach (var e in Events.Where(e => e.Lane == key).OrderBy(e => e.Start))
            {
                double x = Pct(e.Start) * TimelineWidth;
                // H764 (bug run B1): the bar is as long as the event, a point for one day; a name that doesn't fit in it stands beside it,
                // before it at the end of the year (Selection Sunday ran from March into May).
                double bar = Math.Max(PointWidth, e.End is { } end ? (Pct(end) - Pct(e.Start)) * TimelineWidth : 0), name = LabelWidth(e.Name);
                bool inside = bar >= name; double w = inside ? bar : bar + name;
                bool before = x + w > TimelineWidth;
                if (before) x = Math.Max(0, Math.Min(x + bar, TimelineWidth) - w);
                int row = rows.FindIndex(r => r + 4 <= x);
                if (row < 0) { rows.Add(0); row = rows.Count - 1; }
                rows[row] = x + w;
                bool picked = e.Id == SelectedId, past = e.Past(today), wait = Waiting(s, e);
                string id = e.Id;
                chips.Add(new YearChip(e.Id, e.Name, x, w, 4 + row * RowStep, picked && inside ? col : inside ? bg : Brushes.Transparent, picked && inside ? B("#0F1218") : fg,
                    wait ? ChooseLine : picked ? col : inside ? ChipLine : Brushes.Transparent, past ? 0.45 : 1, $"{e.Name} · {When(e)}", new RelayCommand(() => Pick(id)),
                    inside ? 0 : bar - 2, col, before ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                    new Thickness(inside || before ? 6 : bar + 4, 0, 0, 0)));
            }
            lanes.Add(new YearLane(label, col, fg, Math.Max(3, rows.Count) * RowStep + 8, chips, TodayX, TodayShown, TimelineWidth));
        }
        LaneRows = lanes;
        Legend = LegendText(today);

        // Coming up: the next seven events (one under way counts), soonest first.
        var ups = Events.Where(e => !e.Past(today)).OrderBy(e => e.Start < today ? today : e.Start).ThenBy(e => e.Start).Take(UpcomingCount).ToList();
        Upcoming = ups.Select(e =>
        {
            var (_, col, _, _) = Lanes[e.Lane];
            bool wait = Waiting(s, e), chosen = PickOf(s, e) != null && Choosable(s, e), now = e.Start <= today;
            int days = e.Start.DayNumber - today.DayNumber;
            string tag = wait ? $"CHOOSE BY {CollegeWorld.RoadDay(e.Road!.Value, e.ClassOf):MMM d}".ToUpperInvariant()
                : chosen ? "✓ CHOSEN" : now ? (e.End is { } end && end > today ? $"ON NOW · TO {end:MMM d}".ToUpperInvariant() : "TODAY") : days == 1 ? "TOMORROW" : $"IN {days} DAYS";
            var (tagBg, tagFg) = wait ? (ChooseTagBg, SquadHeaderModel.SoftAmber) : chosen ? (RecruitingViewModel.ChipGreenBg, SquadHeaderModel.SoftGreen)
                : now ? (NowTagBg, NowTagFg) : (RecruitingViewModel.ChipGreyBg, RecruitingViewModel.Grey);
            bool picked = e.Id == SelectedId;
            string id = e.Id;
            return new YearUpcoming(e.Id, e.Start.ToString("MMM").ToUpperInvariant(), col, e.Start.Day.ToString(), e.Name, Sub(s, e), tag, tagBg, tagFg,
                picked ? RecruitingViewModel.SelectedBg : RowBg, picked ? SquadHeaderModel.Gold : wait ? ChooseRowLine : RowLine, new RelayCommand(() => Pick(id)));
        }).ToList();
        UpcomingEmpty = Upcoming.Count == 0 ? "Nothing left this year: the summer comes next." : "";

        int open = Events.Count(e => Waiting(s, e));
        Headline = open > 0
            ? $"{open} {(open == 1 ? "choice" : "choices")} to make on the road. Nothing holds the season: your staff decide on the day."
            : Events.Any(e => Choosable(s, e)) ? "Every road choice for now is made." : "No choices open: the road's next ones open after signing day.";
        HeadlineBrush = open > 0 ? SquadHeaderModel.SoftAmber : SquadHeaderModel.SoftGreen;
        DrawSelected();
    }

    /// <summary>"Nov 8 to Nov 21 · in 12 days", "Mar 2 · done", "· on now".</summary>
    public string When(YearEvent e)
    {
        var today = Session.Today;
        string range = e.About ? $"about {e.Start:MMM d}" : e.End is { } end ? $"{e.Start:MMM d} to {end:MMM d}" : $"{e.Start:ddd, MMM d}";
        int days = e.Start.DayNumber - today.DayNumber;
        string rel = e.Past(today) ? "done" : e.Start <= today ? (e.End != null ? "on now" : "today") : days == 1 ? "tomorrow" : $"in {days} days";
        return $"{range} · {rel}";
    }

    /// <summary>The one-line note of what the event means for you, from today's data.</summary>
    private string Sub(GameSession s, YearEvent e)
    {
        var cw = s.World.College!; var me = s.HumanTeam;
        BracketProjection bracket() => _bp ??= cw.Bracketology();
        try
        {
            switch (e.Id)
            {
                case "conf": return $"Regular season ends {e.Last:MMM d}";
                case "ctourn":
                {
                    var table = cw.ConferenceTable(s.MyConference!.Key);
                    int place = table.FindIndex(r => r.TeamId == me.Id) + 1;
                    int places = cw.TournamentPlaces(s.MyConference!.Key);
                    bool everyone = places >= table.Count;
                    if (place <= 0 || table.All(r => r.Wins + r.Losses == 0)) return everyone ? "Every team plays" : $"The top {places} qualify";
                    if (everyone) return $"You're {Hardwood.Core.Presentation.GameCalls.Ordinal(place)}: the No. {place} seed";
                    return place <= places ? $"You're {Hardwood.Core.Presentation.GameCalls.Ordinal(place)}: inside the top {places}" : $"You're {Hardwood.Core.Presentation.GameCalls.Ordinal(place)}: outside the top {places}";
                }
                case "ssun":
                case "ncaa":
                {
                    var bp = bracket();
                    if (bp.Seeds.TryGetValue(me.Id, out var seed)) return bp.Final ? $"In: the No. {seed} seed" : $"Projected {seed} seed today";
                    return bp.FirstFourOut.Contains(me.Id) ? "First four out today" : bp.NextFourOut.Contains(me.Id) ? "Next four out today" : "Outside the field today";
                }
                case "signing":
                {
                    if (!s.TrailOpen) return "";
                    if (e.Last < s.Today) return "";
                    int offers = s.TrailWorld!.OffersOut(me, e.ClassOf);
                    return offers > 0 ? $"{offers} {(offers == 1 ? "offer" : "offers")} still out" : "No offers out";
                }
                case "fmid": case "smid": case "fgr": case "sgr":
                {
                    if (e.Last < s.Today) return "";
                    var risk = s.AcademicRoster().Where(x => x.Standing != Academics.Standing.Fine).ToList();
                    return risk.Count == 0 ? "Nobody at risk today" : risk.Count == 1 ? $"1 player at risk: {risk[0].Player.Name}" : $"{risk.Count} players at risk";
                }
                case "grads":
                {
                    int n = cw.FinalYear(me).Count;
                    return n == 0 ? "No seniors this year" : $"{n} {(n == 1 ? "senior leaves" : "seniors leave")}";
                }
                case "review": return s.Job.Current != null ? "Program page: the AD's goals" : "";
            }
            if (e.Road is { } r)
            {
                if (PickOf(s, e) is { } p) return $"Your pick: {p}";
                if (Choosable(s, e)) return r == RoadEvent.Camp ? "Pick a camp" : r == RoadEvent.VisitWeekend ? "Pick your guests" : "Pick a region";
                if (s.TrailOpen && s.TrailWorld!.RecruitingClass(s.Today) < e.ClassOf) return $"Opens after signing day ({CollegeWorld.SigningDay(e.ClassOf - 1):MMM d})";
            }
        }
        catch (Exception) { return ""; } // a note is a courtesy: never let it break the page
        return "";
    }

    private void Pick(string id)
    {
        SelectedId = id;
        Feedback = "";
        Draw();
    }

    private void DrawSelected()
    {
        var s = Session;
        var e = Events.FirstOrDefault(x => x.Id == SelectedId);
        if (e == null) { SelName = ""; SelHasChoice = false; return; }
        var (lane, col, fg, bg) = Lanes[e.Lane];
        SelLane = lane; SelLaneBg = bg; SelLaneFg = fg;
        SelName = e.Name; SelWhen = When(e); SelText = e.Text;
        SelHasChoice = e.Road != null;
        if (e.Road is not { } road) { SelOptions = Array.Empty<YearOption>(); SelNote = ""; SelBorder = SquadHeaderModel.Line; return; }
        bool choosable = Choosable(s, e);
        string? pick = PickOf(s, e);
        var c = s.TrailWorld;
        string? staff = c != null && s.TrailOpen ? c.RoadDefault(s.HumanTeam, road, e.ClassOf) : null;
        var entry = c?.RoadEntry(s.HumanTeam.Id, e.ClassOf, road);
        string reason = !s.TrailOpen ? "Only a college coach who recruits goes on the road."
            : entry?.Result != null || s.Today > CollegeWorld.RoadDay(road, e.ClassOf) ? "This event is over."
            : c!.RecruitingClass(s.Today) < e.ClassOf ? $"Opens after signing day ({CollegeWorld.SigningDay(e.ClassOf - 1):MMM d}): it's for the Class of {e.ClassOf}."
            : "";
        SelChoiceHead = road switch
        {
            RoadEvent.Camp => "WHICH CAMP? (PROSPECTS ONLY)",
            RoadEvent.VisitWeekend => "WHO COMES ON THE VISIT WEEKEND?",
            RoadEvent.JulyEvaluation => "WHERE DO YOUR STAFF GO IN JULY?",
            _ => "WHERE DO YOUR STAFF GO?",
        };
        SelOptions = CollegeWorld.RoadOptions(road).Select(o =>
        {
            bool mine = pick == o, def = staff == o && pick == null;
            string tag = mine ? "✓ YOUR PICK" : def ? "STAFF DEFAULT" : "";
            string option = o;
            return new YearOption(o, OptionInfo(s, road, e.ClassOf, o), tag, mine ? SquadHeaderModel.SoftGreen : SquadHeaderModel.Muted,
                mine ? RecruitingViewModel.ChipGreenBg : RecruitingViewModel.PillBg, mine ? RecruitingViewModel.StandGreen : RecruitingViewModel.PillLine,
                choosable, reason, new RelayCommand(() => Choose(road, option), () => choosable));
        }).ToList();
        bool wait = choosable && pick == null;
        SelBorder = wait ? ChooseRowLine : SquadHeaderModel.Line;
        SelNote = entry?.Result is { } result ? result
            : !choosable ? reason
            : pick != null ? "Locked in. You can change it until the day it starts."
            : $"Leave it and your staff go with their default: {staff}.";
        SelNoteBrush = pick != null || entry?.Result != null ? SquadHeaderModel.SoftGreen : choosable ? SquadHeaderModel.SoftAmber : SquadHeaderModel.Muted;
    }

    /// <summary>What an option gives, in a line, from today's board.</summary>
    private static string OptionInfo(GameSession s, RoadEvent road, int cls, string option)
    {
        if (!s.TrailOpen) return "";
        var c = s.TrailWorld!; var me = s.HumanTeam;
        switch (road)
        {
            case RoadEvent.Camp:
                return option == CollegeWorld.EliteCamp
                    ? $"The {CollegeWorld.EliteCampInvites} best rising seniors on your board ({Math.Min(CollegeWorld.EliteCampInvites, c.BoardSeniorCount(me, cls))} today) come to campus: +{CollegeWorld.EliteCampInterest:0} interest each. Best for targets you already want."
                    : $"Your staff see {CollegeWorld.TeamCampLooks} of the best rising seniors from your state and region; your state's join your board at +{CollegeWorld.TeamCampInterest:0}. Best for finding new names.";
            case RoadEvent.VisitWeekend:
                return option == CollegeWorld.BringStars ? $"Up to {CollegeWorld.VisitWeekendGuests} offered seniors, the highest-ranked first." : $"Up to {CollegeWorld.VisitWeekendGuests} offered seniors, the closest to saying yes first.";
            default:
                var (board, offBoard) = c.RegionLook(me, cls, option);
                bool home = CollegeWorld.RegionOf(CollegeWorld.HomeState(me)) == option;
                return $"{(home ? "Home region · " : "")}{board} on your board · {offBoard} of the top 150 not on it";
        }
    }

    private void Choose(RoadEvent road, string option)
    {
        Feedback = Session.ChooseRoad(road, option);
        Draw();
        Shell.RefreshHeader();
    }
}

/// <summary>Run 346: a segmented switch's button ("The year" / "Games and results"; "Conference" / "Top 25"), as drawn.</summary>
public sealed record ViewTab(string Label, bool Active, IRelayCommand Go)
{
    public IBrush Bg => Active ? RecruitingViewModel.ChipGreyBg : Brushes.Transparent;
    public IBrush Fg => Active ? SquadHeaderModel.Ink : SquadHeaderModel.Muted;

    /// <summary>The Schedule page's two views for a college coach.</summary>
    public static IReadOnlyList<ViewTab> Schedule(MainViewModel shell, bool year) => new[]
    {
        new ViewTab("The year", year, new RelayCommand(() => shell.Navigate(MainViewModel.YearPage))),
        new ViewTab("Games and results", !year, new RelayCommand(() => shell.Navigate("Schedule & Results"))),
    };
}
