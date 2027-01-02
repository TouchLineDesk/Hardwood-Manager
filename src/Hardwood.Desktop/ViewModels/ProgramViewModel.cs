using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using System.Linq;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 345: a step in one of "How it works"' rule chains (yours in gold).</summary>
public sealed record ProgramStep(string Label, bool Yours, string Arrow)
{
    public IBrush Fg => Yours ? SquadHeaderModel.SoftAmber : RecruitingViewModel.Grey;
    public IBrush Bg => Yours ? RecruitingViewModel.ChipAmberBg : RecruitingViewModel.PillBg;
    public IBrush Border => Yours ? SquadHeaderModel.Gold : RecruitingViewModel.PillLine;
}

/// <summary>Run 345: one rule chain on the Program page's "How it works".</summary>
public sealed record ProgramChain(IReadOnlyList<ProgramStep> Steps, string Note);

/// <summary>Run 345: one of the AD's goals with its progress bar, the target tick and a status chip.</summary>
public sealed record ProgramGoal(string Label, string Tag, IBrush TagBg, IBrush TagFg, bool HasBar, double Fill, double Mark, IBrush BarBrush, string Line)
{
    public bool HasLine => Line.Length > 0;
}

/// <summary>Run 345: a season's prestige mark as a bar (green up, red down).</summary>
public sealed record ProgramMark(string Season, string Value, double Height, IBrush Fill, IBrush Fg, string Tip);

/// <summary>Run 345: a facility with its level pips and a Build button greyed with the reason.</summary>
public sealed record ProgramFacility(string Name, string Does, IReadOnlyList<IBrush> Pips, string Button, string Cost, bool Enabled, string Reason, IBrush ButtonBg, IBrush ButtonFg, IBrush ButtonBorder, IRelayCommand Build)
{
    public double Faded => Enabled ? 1 : 0.45;
}

/// <summary>Run 345: a player's projected grades against the 2.0 mark, with study hall.</summary>
public sealed record ProgramStudent(Player Player, string Gpa, double Fill, IBrush Fg, string Button, bool Enabled, string Reason, IBrush ButtonBg, IBrush ButtonFg, IBrush ButtonBorder, IRelayCommand Toggle, string Tip)
{
    public double Faded => Enabled ? 1 : 0.45;
}

/// <summary>
/// Run 345 (queue item 4 of `danny-build-the-mockups-first-dec5`; the Program mock-up `danny-program-mockup-dec5`,
/// https://claude.ai/artifact/A6X5mtN5BQv5LM4M9eY7tc 'Program'): a college coach's Program page, which takes the Board's
/// place in his sidebar. The AD's mood in one line; five tiles (AD approval as a gauge, prestige, the boosters, the booster
/// fund and academics); "How it works" as rule chains; the AD's goals with progress and status; the prestige marks; the
/// facilities with Build greyed and its reason; the midterm report with study hall. Every number is the game's own
/// (<see cref="Board"/>, <see cref="ProgramBuilding"/>, <see cref="Academics"/>, <see cref="CollegeWorld"/>'s prestige).
/// The job market, the coaching carousel and next season's non-conference plan stay on the Board page, one link away.
/// </summary>
public sealed partial class ProgramViewModel : PageViewModel
{
    public ProgramViewModel(MainViewModel shell) : base(shell) { }
    public override string Title => "Program";

    private static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));
    private static readonly IBrush Track = B("#1D222C"), PipLine = B("#3A4150"), Dim = B("#9AA3B2");

    /// <summary>Visual run V12: this page and the campus.</summary>
    [ObservableProperty] private IReadOnlyList<ViewTab> _viewTabs = Array.Empty<ViewTab>();
    [ObservableProperty] private bool _isOpen;
    [ObservableProperty] private string _headline = "";
    [ObservableProperty] private IBrush _headlineBrush = SquadHeaderModel.Muted;
    [ObservableProperty] private double _approval;
    [ObservableProperty] private string _approvalNumber = "";
    [ObservableProperty] private string _approvalWord = "";
    [ObservableProperty] private Color _approvalColor = Colors.Gray;
    [ObservableProperty] private IBrush _approvalBrush = SquadHeaderModel.Muted;
    [ObservableProperty] private string _approvalSub = "";
    /// <summary>K91 (run 569): where the conference table has you against your prestige, when it moves the AD (empty otherwise).</summary>
    [ObservableProperty] private string _tableLine = "";
    [ObservableProperty] private IBrush _tableBrush = SquadHeaderModel.Muted;
    public bool HasTableLine => TableLine.Length > 0;
    partial void OnTableLineChanged(string value) => OnPropertyChanged(nameof(HasTableLine));
    [ObservableProperty] private IReadOnlyList<RecruitTile> _tiles = Array.Empty<RecruitTile>();
    [ObservableProperty] private bool _showHow;
    [ObservableProperty] private IReadOnlyList<ProgramChain> _chains = Array.Empty<ProgramChain>();
    [ObservableProperty] private string _adLine = "";
    [ObservableProperty] private IReadOnlyList<ProgramGoal> _goals = Array.Empty<ProgramGoal>();
    [ObservableProperty] private IReadOnlyList<ProgramMark> _marks = Array.Empty<ProgramMark>();
    [ObservableProperty] private string _prestigeLine = "";
    public bool HasMarks => Marks.Count > 0;
    partial void OnMarksChanged(IReadOnlyList<ProgramMark> value) => OnPropertyChanged(nameof(HasMarks));
    [ObservableProperty] private string _fundText = "";
    [ObservableProperty] private IReadOnlyList<ProgramFacility> _facilities = Array.Empty<ProgramFacility>();
    [ObservableProperty] private string _academicsHeader = "";
    [ObservableProperty] private string _academicsNote = "";
    [ObservableProperty] private IReadOnlyList<ProgramStudent> _students = Array.Empty<ProgramStudent>();
    [ObservableProperty] private string _hallLine = "";
    [ObservableProperty] private string _reply = "";
    public bool HasReply => Reply.Length > 0;
    partial void OnReplyChanged(string value) => OnPropertyChanged(nameof(HasReply));
    public IBrush HowBorder => ShowHow ? SquadHeaderModel.Gold : RecruitingViewModel.PillLine;
    partial void OnShowHowChanged(bool value) => OnPropertyChanged(nameof(HowBorder));
    [RelayCommand] private void ToggleHow() => ShowHow = !ShowHow;
    [RelayCommand] private void OpenBoard() => Shell.Navigate("Board");

    public override void Refresh()
    {
        var s = Session;
        IsOpen = s.Employed && s.InCollege && s.World.College != null;
        if (!IsOpen) { Headline = "Only a college coach has a program to build."; return; }
        ViewTabs = CampusViewModel.TabsFor(Shell, false);
        var c = s.World.College!;
        var t = s.HumanTeam;
        var job = s.Job;
        var rec = s.MyBoardRecord;
        var ctx = s.ContextOf(t);
        var e = job.Current;
        double prestige = c.Prestige.GetValueOrDefault(t.Id, 50);
        var books = s.MyProgramBooks;

        // The AD's mood, in the game's own words.
        var (label, colour) = BoardViewModel.MoodNow(s);
        string pace = e == null ? "" : BoardViewModel.PaceLine(rec.Wins, rec.Losses, ctx.SeasonGames, e.TargetWins, BoardViewModel.RegularSeasonOver(s), done: "Regular season").TrimEnd('.');   // H544 (run 400): no ".."
        Headline = $"Your AD: {label.ToLowerInvariant()}" + (pace.Length > 0 ? $" · {pace}." : ".");
        HeadlineBrush = B(colour);
        Approval = job.Confidence; ApprovalNumber = $"{job.Confidence:0}"; ApprovalWord = label; ApprovalColor = Color.Parse(colour); ApprovalBrush = B(colour);
        // H885 (bug run B12): only this season's weeks, as on the Board (a new season opened with last spring's step). They end before the
        // season's review, so after it the step before is the last week, not the week before that.
        var august = new DateOnly(s.Today.Month >= 8 ? s.Today.Year : s.Today.Year - 1, 8, 1);
        var weeks = job.History.Where(h => h.Date >= august).ToList();
        bool stepped = weeks.Count > 0 && (e is { Achieved: not null } || Math.Abs(job.Confidence - weeks[^1].Confidence) >= 0.5);
        double? last = stepped ? weeks[^1].Confidence : weeks.Count >= 2 ? weeks[^2].Confidence : null;
        // The review that ended in a final warning isn't a step up here either ("▲9 since the last step" beside "Critical").
        ApprovalSub = (e is { Achieved: not null } && BoardViewModel.WarnedRise(s, job.Confidence - (last ?? job.Confidence)) ? "Final warning · "
            : last is { } l && Math.Abs(job.Confidence - l) >= 0.5 ? $"{(job.Confidence > l ? "▲" : "▼")}{Math.Abs(job.Confidence - l):0} since the last step · " : "")
            + "Under 35 is \"Critical\" when losing";
        // K91 (run 569): the conference table moves him too, so the page says so while he judges week by week.
        var outlook = e is not { Achieved: null } || s.HiredAfterSeason() || c.Season.Selected ? null   // the weekly judging ends on Selection Sunday
            : Board.Outlook(job, ctx, t, rec.Wins, rec.Losses, s.MyStats, s.Today, race: s.MyConferenceRace);
        TableLine = outlook?.Drivers.FirstOrDefault(d => d.Label == Board.TableDriver) is { } table
            ? $"{(table.Points < 0 ? "▼" : "▲")} {table.Text}." : "";
        TableBrush = TableLine.StartsWith('▲') ? SquadHeaderModel.SoftGreen : SquadHeaderModel.SoftAmber;

        // Tiles.
        var ranks = c.PrestigeRanks();
        int rank = ranks.GetValueOrDefault(t.Id);
        double form = c.FormOf(t.Id);
        string letter = CollegeWorld.PrestigeLetter(prestige);
        long gift = ProgramBuilding.Gift(prestige, books.Boosters);
        var roster = s.AcademicRoster();
        var risky = roster.Where(x => x.Standing != Academics.Standing.Fine && !x.StudyHall).ToList();
        bool goodPrestige = prestige >= 62;
        Tiles = new List<RecruitTile>
        {
            new("PRESTIGE", letter, goodPrestige ? SquadHeaderModel.SoftGreen : prestige >= 44 ? RecruitingViewModel.Grey : SquadHeaderModel.SoftAmber,
                $"{prestige:0} of 100 · No. {rank} nationally" + (Math.Abs(form) >= 0.05 ? $" · form {CollegeWorld.Signed(form)}" : ""),
                goodPrestige ? SquadHeaderModel.Green : SquadHeaderModel.Line, BoardViewModel.PrestigeMemoryLine(c, t.Id)),
            new("BOOSTERS", $"{books.Boosters:0} · {RecruitingText.Cap(ProgramBuilding.Mood(books.Boosters))}", books.Boosters >= 60 ? SquadHeaderModel.SoftGreen : books.Boosters >= 45 ? RecruitingViewModel.Grey : SquadHeaderModel.SoftAmber,
                BoostersMoveLine(books.LastLines),
                books.Boosters >= 60 ? SquadHeaderModel.Green : books.Boosters >= 45 ? SquadHeaderModel.Line : SquadHeaderModel.Amber,
                "The boosters' mood, 0 to 100: each summer it moves with the record, the tournament, March wins, a title and the rivalry games, and drifts back toward 50."),
            new("BOOSTER FUND", ProgramBuilding.Money(books.Fund), RecruitingViewModel.Grey, $"Next summer's gift: about {ProgramBuilding.Money(gift)}", SquadHeaderModel.Line,
                "The gift: $0.4M plus up to $2.6M by prestige, times 0.5 to 1.5 by the boosters' mood. It pays for facilities."),
            new("ACADEMICS", s.AcademicTerm == null ? "Summer" : risky.Count == 0 ? "All safe" : $"{risky.Count} at risk",
                s.AcademicTerm == null || risky.Count == 0 ? SquadHeaderModel.SoftGreen : SquadHeaderModel.SoftAmber,
                s.AcademicTerm == null ? "No term until the fall" : roster.Count == 0 ? "No grades this term" : risky.Count == 0 ? $"Lowest {roster[0].Projected:0.00} · the mark is {Academics.PassMark:0.0}" : $"{risky[0].Player.Name}: {risky[0].Projected:0.00}",
                s.AcademicTerm == null || risky.Count == 0 ? SquadHeaderModel.Green : SquadHeaderModel.Amber,
                "Players projected under 2.0 at the grades sit out (the fall's grades until mid-February)."),
        };

        // How it works: each arrow is a rule in the game.
        static ProgramChain Chain(string note, params (string L, bool Y)[] steps) =>
            new(steps.Select((x, i) => new ProgramStep(x.L, x.Y, i < steps.Length - 1 ? "→" : "")).ToList(), note);
        Chains = new List<ProgramChain>
        {
            Chain("March runs count most, and repeated bids last.", ("Win games", true), ("AD approval", false), ("Prestige", false), ("Recruit appeal", false), ("Better classes", false)),
            Chain("Gift: $0.4M + up to $2.6M by prestige, ×0.5 to ×1.5 by mood.", ("Win + beat rivals", true), ("Boosters' mood", false), ("Summer gift", false), ("Booster fund", false), ("Build facilities", true)),
            Chain("", ("Arena level", false), ($"+{ProgramBuilding.ArenaAppeal:0} recruit appeal a level", false)),
            Chain("", ("Practice gym level", false), ($"Players grow faster (+{ProgramBuilding.GymEdge:0} training edge a level)", false), ($"+{ProgramBuilding.GymAppeal:0} recruit appeal a level", false)),
            Chain("A player not flagged at midterm can't fail.", ($"Study hall ({Academics.StudyHallHours} recruiting hour/week)", true), ($"GPA +{Academics.StudyHallLift:0.0}", false), ("Stays eligible", false)),
        };

        // The AD's goals.
        AdLine = $"AD: {t.Owner.Name} · {t.Owner.Style.ToLowerInvariant()}";
        var goals = new List<ProgramGoal>();
        if (e != null)
        {
            int games = Math.Max(1, ctx.SeasonGames);
            bool reviewed = e.Achieved != null;
            var met = Board.GoalMet(e, ctx);
            bool early = rec.Games < 5 && !reviewed;
            double onPace = rec.Games > 0 ? (double)rec.Wins / rec.Games * ctx.SeasonGames : 0;
            // H617 (run 450): once March is over for the program, the chip judges the goal named, not the win target (Florida,
            // out in the Round of 32 against a Sweet 16 goal, read "TARGET MET").
            if (!reviewed && !e.Survive && e.Goal > SeasonGoal.Develop && MarchDone(c, t.Id))
                met = Board.Judge(e, ctx, Board.Achieved(c, t.Id), rec.Wins, rec.Losses,   // review: the review's own rule (a seed beaten counts)
                    seed: c.Season.Seeds.TryGetValue(t.Id, out var sd) ? sd : 0, madnessRound: c.MadnessReached(t.Id), marchWins: c.MadnessWins(t.Id)).GoalMet;
            bool marchAhead = !reviewed && !e.Survive && e.Goal > SeasonGoal.Develop && !MarchDone(c, t.Id);
            bool marchOn = marchAhead && c.Season.Games.Any(g => g.Event == CollegeWorld.Madness && g.Played && (g.HomeId == t.Id || g.AwayId == t.Id));
            // Still alive in March and the goal already reached: it is met (review: "MARCH TO COME" from the Elite Eight).
            if (marchOn && Board.Judge(e, ctx, Board.Achieved(c, t.Id), rec.Wins, rec.Losses,
                    seed: c.Season.Seeds.TryGetValue(t.Id, out var liveSeed) ? liveSeed : 0, madnessRound: c.MadnessReached(t.Id), marchWins: c.MadnessWins(t.Id)).GoalMet) met = true;
            var (tag, bg, fg) = (reviewed || met != null) && met is { } m ? (m ? ("MET", RecruitingViewModel.ChipGreenBg, SquadHeaderModel.SoftGreen) : ("MISSED", RecruitingViewModel.ChipRedBg, SquadHeaderModel.SoftRed))
                : rec.Games >= ctx.SeasonGames && marchAhead ? (MarchChip(rec.Wins, e.TargetWins, marchOn), rec.Wins >= e.TargetWins ? RecruitingViewModel.ChipGreenBg : RecruitingViewModel.ChipAmberBg,
                    rec.Wins >= e.TargetWins ? SquadHeaderModel.SoftGreen : SquadHeaderModel.SoftAmber)
                : rec.Games >= ctx.SeasonGames ? (rec.Wins >= e.TargetWins ? ("TARGET MET", RecruitingViewModel.ChipGreenBg, SquadHeaderModel.SoftGreen) : ("TARGET MISSED", RecruitingViewModel.ChipRedBg, SquadHeaderModel.SoftRed))   // H428 (run 373): the season is played, the review still to come
                : early ? ("TOO EARLY", RecruitingViewModel.ChipGreyBg, RecruitingViewModel.Grey)
                : onPace >= e.TargetWins ? ("ON COURSE", RecruitingViewModel.ChipGreenBg, SquadHeaderModel.SoftGreen) : ("AT RISK", RecruitingViewModel.ChipAmberBg, SquadHeaderModel.SoftAmber);
            goals.Add(new ProgramGoal($"{Board.Upper(Board.GoalText(e, ctx))} · about {e.TargetWins} wins needed", tag, bg, fg, true,
                Math.Clamp(rec.Wins / (double)games, 0, 1) * 100, Math.Clamp(e.TargetWins / (double)games, 0, 1) * 100,
                tag == "AT RISK" || bg == RecruitingViewModel.ChipAmberBg ? SquadHeaderModel.Amber : tag.EndsWith("MISSED", StringComparison.Ordinal) ? SquadHeaderModel.Red : SquadHeaderModel.Green,
                (pace.Length > 0 ? pace + ". " : "") + "The white tick is the win target."));
            foreach (var d in e.Demands)
            {
                bool ok = Board.Meeting(d, ctx, t, s.MyStats, s.Today, rec.Wins, rec.Games, e.Achieved, e.WagesSigned);
                if (!reviewed && rec.Games == 0 && d != Demand.StayUnderTax)   // H1115 (bug run B17): as on the Board
                { goals.Add(new ProgramGoal(Board.Describe(d, e, t), "TOO EARLY", RecruitingViewModel.ChipGreyBg, RecruitingViewModel.Grey, false, 0, 0, SquadHeaderModel.Green, "")); continue; }
                goals.Add(new ProgramGoal(Board.Describe(d, e, t), reviewed ? ok ? "MET" : "MISSED" : ok ? "ON COURSE" : "AT RISK", ok ? RecruitingViewModel.ChipGreenBg : RecruitingViewModel.ChipAmberBg,
                    ok ? SquadHeaderModel.SoftGreen : SquadHeaderModel.SoftAmber, false, 0, 0, SquadHeaderModel.Green, ""));
            }
        }
        Goals = goals;

        // Prestige: the season marks it remembers.
        var marks = c.Form.TryGetValue(t.Id, out var fm) ? fm.TakeLast(CollegeWorld.PrestigeMemory).ToList() : new List<double>(); // K27 A: an older save's five, newest three
        double top = Math.Max(1, marks.Count == 0 ? 1 : marks.Max(x => Math.Abs(x)));
        int newest = c.Season.Year - 1;
        Marks = marks.Select((v, i) =>
        {
            int yr = newest - (marks.Count - 1 - i);
            return new ProgramMark($"'{(yr + 1) % 100:00}", CollegeWorld.Signed(v), 10 + 60 * Math.Abs(v) / top, v >= 0 ? SquadHeaderModel.Green : SquadHeaderModel.Red,
                v >= 0 ? SquadHeaderModel.SoftGreen : SquadHeaderModel.SoftRed, $"{yr}-{(yr + 1) % 100:00}: a mark of {CollegeWorld.Signed(v)}");
        }).ToList();
        // K27 A (run 441): prestige moves about ±3 a season, mostly by the season just played.
        PrestigeLine = marks.Count == 0 ? $"Now {letter}. Each summer the season's mark (the record, the conference, March wins and titles) moves prestige, about ±3 for a clear season, less near the top."
            : $"Now {letter}. The season just played moves prestige most (about ±3 for a clear one, less near the top); the two before add a little. A deep March run counts most.";
        if (c.LastingLiftLine(t.Id) is { Length: > 0 } lasting) PrestigeLine += " " + lasting; // K91 B (run 571)

        // Facilities.
        FundText = NewArena.Pledged(books) is > 0 and var pledged ? pledged == books.Fund ? $"{ProgramBuilding.Money(books.Fund)}, all pledged" : $"{ProgramBuilding.Money(books.Fund)} · {ProgramBuilding.Money(pledged)} pledged" : $"{ProgramBuilding.Money(books.Fund)} in the fund";
        bool now = s.ProgramBuildsNow;
        var list = new List<ProgramFacility>();
        foreach (var k in new[] { FacilityKind.Arena, FacilityKind.Practice })
        {
            var f = t.Money.Facilities.Get(k);
            string? why = ProgramBuilding.Blocked(t, k);
            bool pending = books.Pending == k;
            list.Add(Facility($"{ProgramBuilding.Name(k)} · level {f.Level} of 5" + (pending ? " (+1 being built)" : ""),
                k == FacilityKind.Arena ? $"Recruiting appeal: +{ProgramBuilding.ArenaAppeal:0} for each level built past where you started."
                    : $"Player growth: +{ProgramBuilding.GymEdge:0} training edge, and recruiting appeal +{ProgramBuilding.GymAppeal:0}, for each level built.",
                f.Level, 5, f.Level >= 5, ProgramBuilding.Cost(k, f.Level), now, why, () => s.BuildProgramFacility(k)));
        }
        list.Add(Facility($"Academic support center · level {books.AcademicCenter} of {Academics.MaxCenter}",
            $"Every player's grades +{Academics.CenterLift:0.00} a level. Opens at once.", books.AcademicCenter, Academics.MaxCenter, books.AcademicCenter >= Academics.MaxCenter,
            Academics.CenterCost(books.AcademicCenter), true, Academics.CenterBlocked(books), () => s.BuildAcademicCenter()));
        Facilities = list;
        RefreshArena(c, t);   // run 575

        // Academics: the term's projections against the 2.0 mark.
        var term = s.AcademicTerm;
        if (term is { } tm)
        {
            var mid = tm.Fall ? Academics.FallMidterm(tm.Year) : Academics.SpringMidterm(tm.Year);
            var due = tm.Fall ? Academics.FallGrades(tm.Year) : Academics.SpringGrades(tm.Year);
            AcademicsHeader = s.Today >= mid ? "ACADEMICS · MIDTERM REPORT" : "ACADEMICS · PROJECTED";
            AcademicsNote = $"Below {Academics.PassMark:0.0} at the grades ({due:MMM d}): ineligible until {(tm.Fall ? Academics.FallBack(tm.Year) : Academics.SpringBack(tm.Year)):MMM d}";
        }
        else { AcademicsHeader = "ACADEMICS"; AcademicsNote = "No term in the summer: grades start again in the fall."; }
        Students = roster.Select(x =>
        {
            bool risk = x.Standing != Academics.Standing.Fine;
            bool can = risk || x.StudyHall;
            IBrush fg = x.Projected < 2.3 ? SquadHeaderModel.Amber : SquadHeaderModel.Green;
            if (x.Projected < Academics.PassMark) fg = SquadHeaderModel.Red;
            var p = x.Player;
            return new ProgramStudent(p, $"{x.Projected:0.00}", Math.Clamp(x.Projected / 4, 0, 1) * 100, fg,
                x.StudyHall ? "✓ In study hall" : risk ? $"Study hall · {Academics.StudyHallHours} h/wk" : "Not needed", can, can ? "" : "Not needed: he's on track",
                x.StudyHall ? RecruitingViewModel.ChipAmberBg : risk ? SquadHeaderModel.Gold : Track, x.StudyHall ? SquadHeaderModel.SoftAmber : risk ? RecruitingViewModel.GoldInk : RecruitingViewModel.Grey,
                x.StudyHall || risk ? SquadHeaderModel.Gold : RecruitingViewModel.PillLine,
                new RelayCommand(() => { Reply = s.ToggleStudyHall(p); s.SaveNow(); Refresh(); Shell.RefreshHeader(); }, () => can),
                $"{p.Name}: projected {x.Projected:0.00} ({Academics.Word(x.Standing)})" + (x.StudyHall ? ", in study hall" : ""));
        }).ToList();
        int hall = roster.Count(x => x.StudyHall);
        HallLine = term == null ? "" : hall > 0
            ? $"Study hall costs {hall} of your {CollegeWorld.WeeklyHours} recruiting hours a week until the grades."
            : $"The red tick is the {Academics.PassMark:0.0} pass mark. Study hall lifts a player {Academics.StudyHallLift:0.0} and costs {Academics.StudyHallHours} recruiting hour a week.";
    }

    private ProgramFacility Facility(string name, string does, int level, int max, bool maxed, long cost, bool opensNow, string? blocked, Func<string> build)
    {
        bool ok = blocked == null;
        string reason = maxed ? "Top level ✓" : blocked == null ? "" : blocked.Contains("under way") ? "A project is under way" : blocked.Contains("new arena") ? "Pledged to the arena" : "Can't afford yet";
        var pips = Enumerable.Range(0, max).Select(i => i < level ? SquadHeaderModel.Green : Track).ToList();
        return new ProgramFacility(name, does, pips, maxed ? "Top level ✓" : ok ? $"Build level {level + 1}" : reason,
            maxed ? "Nothing more to build" : $"{ProgramBuilding.Money(cost)} · {(opensNow ? "opens now" : "opens next summer")}", ok, blocked ?? "",
            ok ? SquadHeaderModel.Gold : Track, ok ? RecruitingViewModel.GoldInk : RecruitingViewModel.Grey, ok ? SquadHeaderModel.Gold : RecruitingViewModel.PillLine,
            new RelayCommand(() => { Reply = build(); Session.SaveNow(); Refresh(); Shell.RefreshHeader(); }, () => ok));
    }
    /// <summary>H617 (run 532): the regular season is played and March isn't: the chip names the half that is settled, never
    /// "TARGET MET" beside a Final Four goal.</summary>
    public static string MarchChip(int wins, int target, bool marchOn) =>
        (wins >= target ? $"{wins} WINS ✓" : $"{wins} OF {target} WINS") + (marchOn ? " · STILL ALIVE IN MARCH" : " · MARCH TO COME");

    /// <summary>H617 (run 450): the program's March is decided: the title is won, or the field is picked without it, or it lost a game.</summary>
    internal static bool MarchDone(CollegeWorld c, int id)
    {
        var s = c.Season;
        if (s.ChampionId != null) return true;
        if (!s.Selected) return false;
        var mine = s.Games.Where(g => g.Event == CollegeWorld.Madness && (g.HomeId == id || g.AwayId == id)).ToList();
        return mine.Count == 0 ? !s.Seeds.ContainsKey(id) : mine.Any(g => g.Played && g.WinnerId != id);
    }

    /// <summary>H655 (run 474): the boosters' last move is last summer's, so it says so ("Moved 27 → 30 after last season (10-21, …)"),
    /// rather than reading as this season's after a different record.</summary>
    public static string BoostersMoveLine(IEnumerable<string> lastLines) =>
        lastLines.FirstOrDefault(x => x.StartsWith("Booster mood ", StringComparison.Ordinal)) is { } moved
            ? $"Moved {moved["Booster mood ".Length..].TrimEnd('.').Replace(" (", " after last season (")}"
            : "Moves each summer: the record, March and rivals";
}
