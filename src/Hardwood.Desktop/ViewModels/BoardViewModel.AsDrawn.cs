using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 360: a chip of the confidence sum (the sign before it, the words and its points).</summary>
public sealed record SumChip(string Sign, string Text, string Points, IBrush Bg, IBrush Fg, string Tip);

/// <summary>Run 360: a legend entry under a bar.</summary>
public sealed record BarKey(IBrush Color, string Text, string Tip);

/// <summary>
/// Run 360 (queue item 9 of `danny-build-the-mockups-first-dec5`; `danny-board-mockup-approved-dec5`,
/// https://claude.ai/artifact/PVy8bWokSVp8AzSqAgUZDJ): a pro club's Board as drawn. One line on where you stand, four tiles, the
/// confidence bar on the real lines (<see cref="Board.SackLine"/>, <see cref="Board.Mood"/>) with the sum behind where it's
/// heading (<see cref="Board.Outlook"/>), the season goal as wins, pace and target, the owner, and the season's money. The job
/// market, facilities and match-day prices stay below it; a college coach has the Program page.
/// </summary>
public sealed partial class BoardViewModel
{
    private static Color C(string hex) => Color.Parse(hex);
    private static IBrush Ink(string hex) => new SolidColorBrush(C(hex));
    private static readonly IBrush ChipBg = Ink("#1D222C"), ChipGood = Ink("#1E3A2A"), ChipBad = Ink("#3A1F1F"), ChipWarn = Ink("#3A2E14");

    /// <summary>A pro club's coach gets the drawn page; a college coach or a coach out of work keeps the older panels.</summary>
    [ObservableProperty] private bool _asDrawn;
    [ObservableProperty] private bool _olderPanels;
    [ObservableProperty] private string _boardLine = "";
    [ObservableProperty] private IBrush _boardLineBrush = SquadHeaderModel.Muted;
    [ObservableProperty] private bool _showHow;
    [RelayCommand] private void ToggleHow() => ShowHow = !ShowHow;
    [ObservableProperty] private bool _showChart;
    public string ChartToggleText => ShowChart ? "Hide the weekly chart" : "Weekly chart";
    partial void OnShowChartChanged(bool value) => OnPropertyChanged(nameof(ChartToggleText));
    [RelayCommand] private void ToggleChart() => ShowChart = !ShowChart;
    [ObservableProperty] private IReadOnlyList<RecruitTile> _boardTiles = Array.Empty<RecruitTile>();
    [ObservableProperty] private string _confidenceOf = "";
    [ObservableProperty] private IReadOnlyList<BarPart> _zoneParts = Array.Empty<BarPart>();
    [ObservableProperty] private IReadOnlyList<BarLine> _zoneLines = Array.Empty<BarLine>();
    [ObservableProperty] private IReadOnlyList<BarKey> _zoneKeys = Array.Empty<BarKey>();
    [ObservableProperty] private IReadOnlyList<SumChip> _sum = Array.Empty<SumChip>();
    [ObservableProperty] private string _goalTitle = "";
    [ObservableProperty] private string _goalTarget = "";
    /// <summary>H653 (run 486): the whole goal under its short headline (empty when the headline says it all).</summary>
    [ObservableProperty] private string _goalDetail = "";
    [ObservableProperty] private double _goalMax = 82;
    [ObservableProperty] private IReadOnlyList<BarPart> _goalParts = Array.Empty<BarPart>();
    [ObservableProperty] private IReadOnlyList<BarLine> _goalLines = Array.Empty<BarLine>();
    [ObservableProperty] private IReadOnlyList<BarKey> _goalKeys = Array.Empty<BarKey>();
    [ObservableProperty] private bool _hasDemands;
    [ObservableProperty] private string _patienceShort = "";
    [ObservableProperty] private string _ambitionShort = "";
    [ObservableProperty] private string _patienceTip = "";
    [ObservableProperty] private string _ambitionTip = "";
    [ObservableProperty] private bool _moneySet = true;
    [ObservableProperty] private string _moneyTitle = "Money this season";
    [ObservableProperty] private string _revenueText = "";
    [ObservableProperty] private double _moneyMax = 1;
    [ObservableProperty] private IReadOnlyList<BarPart> _moneyParts = Array.Empty<BarPart>();
    [ObservableProperty] private IReadOnlyList<BarKey> _moneyKeys = Array.Empty<BarKey>();
    [ObservableProperty] private string _budgetText = "";
    [ObservableProperty] private double _budgetMax = 1;
    [ObservableProperty] private IReadOnlyList<BarPart> _budgetParts = Array.Empty<BarPart>();
    [ObservableProperty] private IReadOnlyList<BarKey> _budgetKeys = Array.Empty<BarKey>();
    [ObservableProperty] private IReadOnlyList<RecruitTile> _moneyTiles = Array.Empty<RecruitTile>();

    private static string Signed(double v) => Math.Round(v) switch { > 0 and var p => $"+{p:0}", 0 => "0", var n => $"−{-n:0}" };

    /// <summary>H547 (run 404): the confidence tile's band (2 good, 1 warning, 0 bad): today's level, or where the weekly drift
    /// is heading when that is lower. A 67 "Stable" heading to 0 (a mid-season hire at 7-46) reads as trouble, not green.</summary>
    public static int ConfidenceBand(double now, double? heading)
    {
        static int Band(double c) => c >= 50 ? 2 : c >= 35 ? 1 : 0;
        int b = Band(now);
        return heading is { } h && h < now ? Math.Min(b, Band(h)) : b;
    }

    private void FillAsDrawn(BoardOutlook? outlook, bool reviewed, bool hiredAfter, bool over)
    {
        var s = Session; var job = s.Job; var t = s.HumanTeam; var o = t.Owner; var m = t.Money; var e = job.Current; var ctx = s.ContextOf(t); var rec = s.MyBoardRecord;
        static string M(long v) => Budgets.Money(v);
        IBrush good = SquadHeaderModel.SoftGreen, warn = SquadHeaderModel.SoftAmber, bad = SquadHeaderModel.SoftRed, plain = SquadHeaderModel.Ink;
        var (mood, _) = MoodNow(s);
        double sack = Board.SackLine(o);
        IBrush Tone(double c) => c >= 50 ? good : c >= 35 ? warn : bad;
        IBrush Edge(IBrush b) => b == good ? SquadHeaderModel.Green : b == warn ? SquadHeaderModel.Amber : b == bad ? SquadHeaderModel.Red : SquadHeaderModel.Line;

        // H265 (run 375): a coach hired mid-season is judged on his own games.
        var judged = s.MyJudgedRecord;
        int games = judged.Wins + judged.Losses, full = ctx.SeasonGames, target = e?.TargetWins ?? 0;
        bool done = over || rec.Games >= full;
        if (done) outlook = null;   // the weekly drift runs in the regular season only

        // Confidence. After the review the tile says what the review did (H446), not the weeks before it.
        double lastWeek = job.History.Count > 0 ? job.History[^1].Confidence : job.Confidence;
        // Only this season's weeks: a preseason Board doesn't quote last spring's.
        var august = new DateOnly(s.Today.Month >= 8 ? s.Today.Year : s.Today.Year - 1, 8, 1);
        var weeks = job.History.Where(h => h.Date >= august).ToList();
        int back = Math.Min(3, weeks.Count - 1);
        double moved = back > 0 ? weeks[^1].Confidence - weeks[^(1 + back)].Confidence : 0;
        string move = reviewed && WarnedRise(s, job.Confidence - lastWeek) ? "Final warning" : reviewed ? $"Season review: {Signed(job.Confidence - lastWeek)}"
            : weeks.Count == 0 ? "No weekly review yet" : back == 0 ? "One weekly review so far" : Math.Abs(moved) < 0.5 ? $"Steady for {back} week{(back == 1 ? "" : "s")}" : $"{(moved > 0 ? "▲" : "▼")} {Math.Abs(moved):0} in {back} week{(back == 1 ? "" : "s")}";
        if (outlook != null) move += $" · heading to {outlook.Level:0}";
        // H547 (run 404): a confidence still "Stable" but heading for the sack zone isn't drawn green: the tile takes the
        // tone of where the weekly drift is taking it when that is worse.
        var tone = ConfidenceBand(job.Confidence, outlook?.Level) switch { 2 => good, 1 => warn, _ => bad };

        // The goal.
        string? relegatedAlready = hiredAfter ? null : s.RelegatedTo();
        double pace = games == 0 ? 0 : done && !judged.Own ? rec.Wins : (double)judged.Wins / games * full;
        double gap = judged.Own && games > 0 && $"{judged.Wins}-{judged.Losses}" == Board.TargetPace(target, games, ctx) ? 0 : Math.Round(pace) - target;   // review: the tile shows both records, so equal is on pace
        bool? met = reviewed ? Board.GoalMet(e, ctx) : null;
        bool promoted = reviewed && Board.MetByGoingUp(e, s.InCollege);   // H739 (run 536)
        // H845 (run 552): in the playoffs, the goal is judged on them, not on the wins: 19-31 against 25 read "The target was missed" in red
        // on the first playoff morning of a season whose goal was the playoffs.
        bool inPlayoffs = done && met == null && !hiredAfter && e is { Survive: false, PromotionGoal: false } && s.RelegatedTo() is null
            && (s.PlayoffsMeetGoal || s.PlayoffsReached is >= SeasonGoal.Playoffs);
        bool goalDone = inPlayoffs && s.PlayoffsMeetGoal, goalOn = !goalDone && s.StillInPlayoffs;
        string goalNow = goalDone ? "goal met" : goalOn ? "the goal is still on" : "goal missed", place = s.PlayoffsPlace;
        string vsTarget = judged.Own && games > 0 ? $"{judged.Wins}-{judged.Losses} yours" : $"{rec.Wins} wins against {target}";
        // H850 (run 554): a goal of staying up or going up hangs on the promotion playoff, not on the wins: "The target was missed: 16 wins
        // against 22", the morning before it. Once it is settled, going up meets any goal, and a promotion goal without it is missed.
        bool judging = done && met == null && !hiredAfter && e != null && relegatedAlready == null;
        string? hangsOn = judging ? s.PromotionStillOn : null, wentUp = judging ? s.PromotedTo() : null;
        bool upMissed = judging && hangsOn == null && wentUp == null && e!.PromotionGoal;
        string? promotionNow = hangsOn != null ? $"{(s.GoalBeforePromotion switch { true => "Goal met", false => "Goal missed", _ => "Still open" })}: {hangsOn}" : wentUp != null ? $"Going up to {wentUp}: goal met" : upMissed ? $"Promotion missed{(s.StillInPlayoffs ? ", the playoffs are still on" : "")}" : null;
        string paceText = hiredAfter ? $"Last season, before you came: {rec.Wins}-{rec.Losses}" : games == 0 ? judged.Own ? $"{rec.Wins}-{rec.Losses} when you came: your own games count" : "The season hasn't started"
            : met is { } ok ? $"Finished {rec.Wins}-{rec.Losses}{(job.HiredSeason == e!.Season && job.HiredWins is { } hw ? $" ({Math.Max(0, rec.Wins - hw)}-{Math.Max(0, rec.Losses - (job.HiredLosses ?? 0))} yours)" : "")} · {(promoted ? "short of the goal, but going up" : ok ? "goal met" : "goal missed")}"
            : promotionNow != null ? $"{promotionNow} ({vsTarget})"
            : inPlayoffs ? $"{place}: {goalNow} ({vsTarget})"
            : done ? $"Finished with {rec.Wins} wins vs {target}" + (judged.Own ? $" ({judged.Wins}-{judged.Losses} yours)" : "") : judged.Own ? $"{judged.Wins}-{judged.Losses} under you · target pace {Board.TargetPace(target, games, ctx)}" : $"{(gap >= 0 ? "On pace" : "Behind")}: {pace:0} wins vs {target}" + (gap == 0 ? "" : $" · {Math.Abs(gap):0} {(gap > 0 ? "ahead" : "short")}");
        var paceTone = promotionNow != null ? wentUp != null || hangsOn != null && s.GoalBeforePromotion == true ? good : upMissed || s.GoalBeforePromotion == false ? bad : plain : inPlayoffs ? goalDone ? good : goalOn ? plain : bad : hiredAfter || games == 0 || (done && judged.Own && met == null) ? plain : met is { } k ? k ? good : bad : gap >= 0 ? good : gap * 82.0 / full >= -6 ? warn : bad;
        string goal = e == null ? "No goal yet" : Board.Upper(Board.GoalText(e, ctx));
        // H653 (run 486): once the club is certain to go down, the result says so wherever the goal's result is told.
        // Review: not for a coach hired after the season (that relegation isn't his); the tile's edge is red, whatever the pace said.
        string? relegatedTo = relegatedAlready;
        if (relegatedTo is { } down) { paceText = $"Relegated to {down} · " + LowerFirst(paceText); paceTone = bad; }

        // The wages, as the older chips count them (H45: in the summer the deals that are up aren't spent).
        long wages = s.MyExpiring.Count > 0 ? s.MyCommittedWages : ContractMarket.Payroll(t);
        // In a relegation summer the room is the next league's (MySummerBudget), as every deal is judged.
        long budget = s.MySummerBudget, room = budget - wages;
        BoardTiles = new List<RecruitTile>
        {
            new("BOARD APPROVAL RATING", $"{job.Confidence:0} {mood}", tone, move, Edge(tone), "How sure the board is of you, out of 100"),
            // H653 (run B4): the short headline here too: "win the Great Lakes division and go straight back up" in headline type left three tiles
            // stretched empty beside it. The whole goal is the tooltip, and the card below.
            new("SEASON GOAL", e == null ? goal : Board.GoalHeadline(e, ctx), plain, paceText, Edge(paceTone), (e == null ? "" : goal + ". ") + "The regular season's wins against the target"),
            new("WAGE ROOM", room < 0 ? $"−{M(-room)}" : M(room), room < 0 ? bad : plain, $"{M(wages)} of {M(budget)} budget" + (budget < m.WageBudget ? " after the drop" : "") + (s.MyExpiring.Count > 0 ? $" · {s.MyExpiring.Count} expiring not counted" : ""), Edge(room < 0 ? bad : plain), "What's left of the wage budget"),
            new("BANK", m.Balance < 0 ? $"−{M(-m.Balance)}" : M(m.Balance), m.Balance < 0 ? bad : plain, m.Embargo ? "Deep in debt: no transfer fees" : m.Balance < 0 ? "In debt" : "Balance", Edge(m.Balance < 0 ? bad : plain), "The club's money: revenue minus wages and costs goes in each summer"),
        };
        bool unmet = !s.HiredForNextSeason && games >= 5 && Demands.Any(d => !d.Met);
        string needs = HasProposals ? "The front office's proposals need your answer." : unmet && !reviewed ? Demands.First(d => !d.Met) is { Missed: true } gone ? $"Missed: {gone.Text.ToLowerInvariant()}." : $"{o.Name.Split(' ')[0]} wants more: {Demands.First(d => !d.Met).Text.ToLowerInvariant()}." : met != null ? "The next goal comes with the new season."
            : promotionNow != null ? $"{promotionNow} ({vsTarget})."
            : inPlayoffs ? $"{place}: {goalNow} ({vsTarget})."
            // H536 (run 432): the regular season over and short of the target is something the board needs, whatever the confidence.
            : done && e != null && !hiredAfter && games > 0 && !judged.Own && rec.Wins < target ? $"The target was missed: {rec.Wins} wins against {target}."
            // Review: a mid-season hire is judged on his own games' pace.
            : done && e != null && !hiredAfter && games > 0 && judged.Own && (double)judged.Wins / games * full < target - 0.5 && $"{judged.Wins}-{judged.Losses}" != Board.TargetPace(target, games, ctx)
                ? $"The target's pace was missed: {judged.Wins}-{judged.Losses} under you against {Board.TargetPace(target, games, ctx)}."
            : job.Confidence < Hardwood.Core.Guide.Assistant.BoardPatienceLine ? $"Confidence is {job.Confidence:0}: the board needs wins from you."
            // H1060 (bug run B9): 0-19 against a target of 20, with last season's confidence still at 75: "you're well short of the target. The board needs nothing from you."
            : !hiredAfter && !done && games >= 5 && relegatedTo == null && paceTone == bad ? "The board needs wins from you." : "The board needs nothing from you.";   // H536 (runs 400, 422): only what the board needs; below the assistant's "losing patience" line it needs wins
        BoardLine = (met is { } mm ? $"The season is reviewed: {(promoted ? "short of the goal, but the club goes up" : mm ? "goal met" : "goal missed")}." : s.HiredForNextSeason ? $"Owner {o.Name} starts judging you next season, after five {LeagueGames(s)}."
            : (hiredAfter || games < 5) && !done ? $"Owner {o.Name} starts judging {(judged.Own ? $"you after five {LeagueGames(s)} of your own" : $"the season after five {LeagueGames(s)}")}."
            // Run 474 (H661): a club with no game left hears when the review comes (the summer opens with the top league's Finals).
            : done && s.MySeasonDone ? "Your season is over: the owner's review comes today."   // U2 (run 478): the day the season ends
            : inPlayoffs && !s.StillInPlayoffs ? "The owner's review comes when your last game is played."   // review (run 552): out of them, with a cup still to play
            : done ? "The regular season is over: the owner's review comes when your playoff run ends."
            : gap >= 0 ? $"Owner {o.Name} is happy with the pace." : paceTone == warn ? $"Owner {o.Name} expects a few more wins." : $"Owner {o.Name} is worried: you're well short of the target.") + " " + needs;
        bool notJudging = met == null && (hiredAfter || (games < 5 && !done));   // H536 (run 422): "starts judging after five games" isn't a warning
        var lineTone = notJudging ? plain : paceTone;
        bool lowConfidence = job.Confidence < Hardwood.Core.Guide.Assistant.BoardPatienceLine;
        BoardLineBrush = met == false || lineTone == bad ? bad : HasProposals || unmet || lineTone == warn || lowConfidence ? warn : SquadHeaderModel.Muted;
        // H654 (run 486): a club certain to go down hears it before the review, which can cost the job (Home's assistant agrees).
        if (!reviewed && relegatedTo is { } goingDown)
        {
            BoardLine = $"Relegated to {goingDown}: the owner's review will judge it, and a coach who goes down can lose the job. " + BoardLine.Replace(" The board needs nothing from you.", "");
            if (BoardLineBrush != bad) BoardLineBrush = warn;
        }

        // K95 (run 546): a cup won this season is said here too.
        // K70 (bug run B11): and the title itself, first ("You won the NBA Cup and the National Cup" under an NBA title).
        const string champs = " champions";
        var won = s.SeasonHonours().Where(h => h == "Champions" || h.EndsWith(champs, StringComparison.Ordinal)).Select(h => h == "Champions" ? "league title" : h == "National champions" ? "national title" : h[..^champs.Length] + " title")
            .Concat(s.CupsThisSeason().Select(c => Hardwood.Core.Season.Postseason.InWords(c.Cup))).ToList();
        if (won.Count > 0) BoardLine = $"You won the {(won.Count == 1 ? won[0] : string.Join(", the ", won.SkipLast(1)) + " and the " + won[^1])} this season. " + BoardLine;

        // The bar's zones: the owner's own sack line at the review, then the moods' 50 and 70.
        ConfidenceOf = $"{job.Confidence:0} / 100";
        // H1071 (bug run B12): while a winning team reads "Under pressure" all the way down, the two bands above the sack line are one
        // ("0–31 Under pressure: sack zone", "31–35 Under pressure", "35–50 Under pressure").
        bool oneBand = LowWord(s) == "Under pressure";
        ZoneParts = new BarPart[] { new(sack, C("#5A2626")), new(35 - sack, C(oneBand ? "#5A4C20" : "#5A3420")), new(15, C("#5A4C20")), new(20, C("#2B3B2F")), new(30, C("#1F4A33")) };
        var lines = new List<BarLine>();
        if (outlook != null) lines.Add(new(outlook.Level, C("#7FDCA0"), 2, true));
        lines.Add(new(job.Confidence, C("#E8EBF0"), 4));
        ZoneLines = lines;
        var bands = new List<BarKey>
        {
            new(Ink("#5A2626"), $"0–{sack:0} {LowWord(s)}: sack zone", $"After your first season, a review below {sack:0} can cost you the job unless you won about {Board.WinningRecord * 100:0}% of your games. During a season the line is {Board.MidSeasonSackLine(o):0}. A patient owner's lines are lower."),
            new(Ink("#5A3420"), $"{sack:0}–35 {LowWord(s)}", "The board is close to acting (a winning team reads as under pressure)"), new(Ink("#5A4C20"), oneBand ? $"{sack:0}–50 Under pressure" : "35–50 Under pressure", oneBand ? "The board is unhappy, and below 35 it is close to acting" : "The board is unhappy"), new(Ink("#2B3B2F"), "50–70 Stable", "Your job is safe for now"), new(Ink("#1F4A33"), "70+ Secure", "The board is fully behind you"),
        };
        if (oneBand) bands.RemoveAt(1);
        ZoneKeys = bands;
        var sum = new List<SumChip>();
        if (outlook != null)
        {
            sum.Add(new("", "On target", $"{Board.BaseLevel:0}", ChipBg, plain, "Where confidence settles on target with every demand met (not where it started the season)")); // H636 (run 498): was "Start", read as the season's opening confidence
            var demands = outlook.Drivers.Where(d => d.Label == "Owner's demand").ToList();
            foreach (var d in outlook.Drivers.Except(demands).Where(d => d.Label == "Pace")) sum.Add(Chip(d.Label, d.Points, d.Text));
            if (demands.Count > 0) sum.Add(Chip("Demands", demands.Sum(d => d.Points), string.Join("\n", demands.Select(d => d.Text))));
            foreach (var d in outlook.Drivers.Except(demands).Where(d => d.Label != "Pace"))
                sum.Add(d.Label == "Final warning" ? new("·", d.Label, "", ChipBad, bad, d.Text) : Chip(d.Label, d.Points, d.Text));
            var to = Tone(outlook.Level);
            sum.Add(new("→", "Heading to", $"{outlook.Level:0}", to == good ? ChipGood : to == warn ? ChipWarn : ChipBad, to, $"Each week confidence closes {outlook.Rate * 100:0}% of the gap. The scale stops at 0 and 100."));
        }
        Sum = sum;
        SumChip Chip(string label, double pts, string tip) => new(pts < -0.5 ? "−" : "+", label, $"{Math.Abs(pts):0}", pts >= 0.5 ? ChipGood : pts <= -0.5 ? ChipBad : ChipBg, pts >= 0.5 ? good : pts <= -0.5 ? bad : plain, tip);

        // H653 (run 486): a short headline with the whole goal as body text (five lines of headline type at 130% before).
        string headline = e == null ? "" : Board.GoalHeadline(e, ctx);
        GoalTitle = e == null ? "Season goal" : $"Season goal: {LowerFirst(headline)}";
        GoalDetail = e == null || string.Equals(headline, goal, StringComparison.OrdinalIgnoreCase) ? "" : goal + ".";
        GoalTarget = e == null ? "" : $"about {target} wins needed";   // H248 (run 385): the yardstick, not a second goal
        GoalMax = Math.Max(1, full);
        bool mine = !hiredAfter;
        // H265: where the club would finish: what it has, and your own win rate from here.
        double finish = !judged.Own ? pace : rec.Wins + (games == 0 ? 0 : (double)judged.Wins / games) * Math.Max(0, full - rec.Games);
        GoalParts = mine ? new BarPart[] { new(rec.Wins, C("#C9A24A")), new(done ? 0 : Math.Max(0, finish - rec.Wins), C("#40C9A24A")) } : Array.Empty<BarPart>();
        GoalLines = e == null ? Array.Empty<BarLine>() : new BarLine[] { new(target, C("#E8EBF0")) };
        var keys = new List<BarKey>();
        if (mine) keys.Add(new(Ink("#C9A24A"), $"{rec.Wins} win{(rec.Wins == 1 ? "" : "s")}{(done ? "" : " so far")}{(judged.Own ? $", {judged.Wins} yours" : "")}", $"{rec.Wins}-{rec.Losses}"));   // H631 (bug run B9): "2 wins so far" were the last coach's
        if (mine && games > 0 && !done) keys.Add(new(Ink("#40C9A24A"), $"on pace for {finish:0}", judged.Own ? "Your own win rate over the games left" : "Your win rate over the whole season"));
        if (e != null) keys.Add(new(Ink("#E8EBF0"), $"target {target}", "What the owner expects"));
        keys.Add(new(Brushes.Transparent, $"of {full} games", "The regular season"));
        GoalKeys = keys;
        HasDemands = Demands.Count > 0;
        PatienceShort = $"{o.Patience}/20"; AmbitionShort = $"{o.Ambition}/20";
        PatienceTip = $"How fast confidence moves, and how low it can go before a sacking (this owner's line is {sack:0})";
        AmbitionTip = t.Money.Tight ? $"Sets the share of revenue the owner gives you for wages (78–88% in a lower division, where money is tight). With money, the owner is {Franchise.StyleWords(t)}." : "Sets the share of revenue the owner gives you for wages (55–74%)";

        // The season's money, as the summer's books will close it at today's wages. Once they have closed, it's next season's,
        // without the deals that are up.
        bool closed = m.Business.BooksClosed;
        MoneyTitle = closed ? "Money next season" : "Money this season";
        long income = m.Income, pay = closed ? wages : ContractMarket.Payroll(t), staff = t.Staff.Sum(x => x.Salary), run = HasFacilities ? s.MyRunningCosts : 0,
            work = m.Facilities.Building.Where(p => p.SeasonsLeft > 1).Sum(p => p.Instalment), left = income - pay - staff - run - work;
        RevenueText = M(income);
        MoneyMax = Math.Max(1, Math.Max(income, pay + staff + run + work));
        MoneyParts = new BarPart[] { new(pay, C("#C9A24A")), new(staff, C("#8A6FD1")), new(run, C("#5B6475")), new(work, C("#3E7CB1")), new(Math.Max(0, left), C("#3F8F5F")) };
        MoneyKeys = new List<BarKey>
        {
            new(Ink("#C9A24A"), $"player wages {M(pay)}", closed ? "Next season's wages on the deals signed so far" : "The wages you pay this season"), new(Ink("#8A6FD1"), $"staff {M(staff)}", "Your coaches and staff"),
            new(Ink("#5B6475"), $"running costs {M(run)}", "What the facilities cost to run"),
            left >= 0 ? new(Ink("#3F8F5F"), $"to the bank {M(left)}", "What's left when the summer's books close, before new projects or anything the owner takes out") : new(Ink("#EF4444"), $"from the bank {M(-left)}", "More goes out than comes in: the bank pays the difference"),
        };
        if (work > 0) MoneyKeys = MoneyKeys.Append(new(Ink("#3E7CB1"), $"building work {M(work)}", "The next instalments on projects under way")).ToList();
        if (m.Parachute > 0) MoneyKeys = MoneyKeys.Append(new(Brushes.Transparent, $"includes {M(m.Parachute)} parachute", ParachuteNote(m))).ToList();
        double share = Budgets.WageShare(t);
        long own = Math.Min(m.WageBudget, (long)(income * share)), extra = m.WageBudget - own;
        BudgetText = M(m.WageBudget); BudgetMax = Math.Max(1, m.WageBudget);
        BudgetParts = new BarPart[] { new(own, C("#4A7BD1")), new(extra, C("#704A7BD1")) };
        bool topped = extra > m.WageBudget * 0.01;
        BudgetKeys = topped
            ? new BarKey[] { new(Ink("#4A7BD1"), $"owner's share, {share * 100:0}% of revenue: {M(own)}", "From the owner's ambition"), new(Ink("#704A7BD1"), $"topped up {M(extra)}", "Raised above the owner's usual share: to cover deals already signed, or because the bank is full") }
            : new BarKey[] { new(Ink("#4A7BD1"), $"{(income == 0 ? 0 : 100.0 * m.WageBudget / income):0}% of revenue", $"The owner's usual share is {share * 100:0}%, from ambition; debt cuts it") };
        // Changing league, next season's revenue, wages and budget are set when the summer ends: no numbers from the league you're leaving.
        MoneySet = !(closed && s.ChangingLeague);
        MoneyTiles = new List<RecruitTile>
        {
            new("FAN BASE", $"{m.FanBase:0}", m.FanBase >= 70 ? good : m.FanBase < 35 ? warn : plain, "of 100 · moves each summer", SquadHeaderModel.Line, "Moves with winning, titles and ticket prices, and settles toward the club's market and history"),
            new("TRANSFER BUDGET", M(m.TransferBudget), plain, "for fees", SquadHeaderModel.Line, "Transfer fees only; wages come from the wage budget"),
            new("ARENA", t.ArenaCapacity.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), plain, HasBusiness ? $"seats · tickets {Ticket.ToLowerInvariant()}" : "seats", SquadHeaderModel.Line, Hardwood.Core.World.RealClubs.ArenaOf(t) ?? "Your home floor"),
        };
        // Fan culture (run 455): the fans' mood this season, beside the fan base it rests on.
        if (t == s.HumanTeam && s.MyFanMood() is { } fanMood)
        {
            int sellRun = s.MySellOutStreak();
            var tiles = MoneyTiles.ToList();
            tiles.Insert(1, new("FANS", Hardwood.Core.Season.FanCulture.Word(fanMood), fanMood >= 62 ? good : fanMood < Hardwood.Core.Season.FanCulture.TurnLine ? warn : plain,
                sellRun > 0 ? $"mood {fanMood:0} · {sellRun} sell-out{(sellRun == 1 ? "" : "s")} in a row" : $"mood {fanMood:0} of 100", SquadHeaderModel.Line,
                "This season's mood: the fan base sets where it rests; the last ten games and a run of wins or losses move it; a promoted club's first season has a honeymoon. "
                + "The mood fills the arena on league nights; below 25 the fans turn on the coach. A promoted club that holds its own keeps some of the new following at the summer."));
            MoneyTiles = tiles;
        }
    }
}
