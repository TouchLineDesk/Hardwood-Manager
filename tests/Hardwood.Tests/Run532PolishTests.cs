using Avalonia.Headless;
using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 532 (polish): the assistant's read of the other bench (K88), your proudest moments (K89), the owner's push once a
/// season (H728), a fee that leaves no wage (H732), the wages a January arrival has earned (H737) and the digest's list lines (H733).</summary>
[Collection(SharedUiState.Name)]
public class Run532PolishTests
{
    private readonly ITestOutputHelper _out;
    public Run532PolishTests(ITestOutputHelper o) => _out = o;

    private static void SetCoaching(Team t, int c)
    {
        foreach (var st in t.Staff.Where(x => x.Role == StaffRole.AssistantCoach)) st.Coaching = c;
    }

    // ------------------------------------------------------------------ K88

    /// <summary>Critic #40's probe: "their likely plan" against what their bench picks at the tip, every game of a schedule.</summary>
    [Theory]
    [InlineData(31UL, "Drake")]
    [InlineData(77UL, "Vermont")]
    [InlineData(2026UL, "Virginia Tech")]
    public void The_read_of_their_plan_is_right_about_half_the_time_and_better_with_a_better_assistant(ulong seed, string school)
    {
        var (_, world) = RealWorldData.NewWorld(seed);
        int id = world.College!.Programs.First(p => p.City == school || p.FullName.StartsWith(school + " ")).Id;
        var s = GameSession.NewGame(seed, id, null);
        var us = s.HumanTeam;
        var opps = world.College!.Programs.Where(p => p.Id != id).Select(p => s.World.College!.Program(p.Id)!).Take(120).ToList();
        double Both(int coaching)
        {
            SetCoaching(us, coaching);
            int n = 0, both = 0;
            foreach (var opp in opps)
                for (int d = 0; d < 3; d++)
                {
                    var on = s.Today.AddDays(20 + d * 9);
                    n++;
                    if (CoachAi.TheirPlan(opp, us, on, true) == CoachAi.PlanFor(opp, us, on, true)) both++;
                }
            return both / (double)n;
        }
        double c5 = Both(5), c10 = Both(10), c15 = Both(15), c20 = Both(20);
        _out.WriteLine($"{school} {seed}: both sides right {c5:P0} at Coaching 5, {c10:P0} at 10, {c15:P0} at 15, {c20:P0} at 20");
        Assert.True(c10 >= 0.45, $"{c10:P1}");
        Assert.True(c5 < c10 && c10 < c15 && c15 < c20);
        Assert.InRange(c20, 0.75, 0.95);   // never the exact plan every night
    }

    [Fact]
    public void A_man_fifteen_points_better_is_a_mismatch()
    {
        var (l, w) = RealWorldData.NewWorld(31);
        int seen = 0, starters = 0, bad = 0, nbaRule = 0;
        foreach (var teams in new[] { l.Teams.ToList(), w.College!.Programs.ToList() })
            for (int i = 0; i + 1 < Math.Min(80, teams.Count); i++)
            {
                var ours = TacticSetups.StartingFive(teams[i], new DateOnly(2026, 11, 10)); var theirs = TacticSetups.StartingFive(teams[i + 1], new DateOnly(2026, 11, 10));
                for (int k = 0; k < Math.Min(ours.Count, theirs.Count); k++)
                {
                    int g = TacticsViewModel.Grade(ours[k], theirs[k]);
                    bool nba = l.Teams.Contains(teams[i]);
                    if (nba) { starters++; if (g < -1) bad++; }
                    if (theirs[k].CurrentAbility - ours[k].CurrentAbility < TacticsViewModel.Outclassed) continue;
                    seen++;
                    if (nba && TacticsViewModel.Balance(ours[k], theirs[k]) > -1.5 - TacticsViewModel.Beaten) nbaRule++;
                    Assert.True(g < -1, $"{ours[k].Name} {ours[k].CurrentAbility} on {theirs[k].Name} {theirs[k].CurrentAbility}: {g}");
                }
            }
        _out.WriteLine($"{seen} starters outclassed by 15+, every one a mismatch; the NBA's starters: {bad} of {starters} mismatches, {nbaRule} of them by the new rule");
        Assert.True(seen > 20);
    }

    // ------------------------------------------------------------------ H728, H732, H737

    /// <summary>The Spurs in January, a contender with the owner's push unspent (hunt 103's probe).</summary>
    private static GameSession Contender(ulong seed, string club, string? path = null)
    {
        var (probe, _) = RealWorldData.NewWorld(seed);
        var s = GameSession.NewGame(seed, probe.Teams.First(t => t.Abbreviation == club).Id, path);
        int guard = 0;
        while (!(s.Today.Month == 1 && s.Today.Day >= 3) && guard++ < 200) s.AdvanceDay();
        if (!s.Contender) { var r = s.Standings[s.HumanTeam]; r.Wins += r.Losses; r.Losses = 0; r.PointsFor = r.PointsAgainst + 300; }
        Assert.True(s.Contender && s.ContenderFund > 0);
        return s;
    }

    [Fact]
    public void The_owners_push_is_spent_for_the_season_whatever_happens_to_the_man()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-532-{Guid.NewGuid():N}"); Directory.CreateDirectory(dir);
        try
        {
            string path = Path.Combine(dir, "push.hwsave");
            var s = Contender(9, "OKC", path);
            var fin = s.League.Finance;
            long budget = s.HumanTeam.Money.WageBudget, fund = s.ContenderFund;
            // A man whose wage goes past your own room, so the owner has to raise the budget for him.
            var target = s.League.Teams.Where(t => t != s.HumanTeam && t.Roster.Count > fin.RosterMin).SelectMany(t => t.Roster.Select(p => (p, t)))
                .Where(x => s.WontCome(x.p) == null).Select(x => (x.p, ask: TransferMarket.Ask(x.p, x.t, s.Today, s.ScaleOf(x.t), fin, s.PaidFor(x.p)), w: s.WageFit(x.p)))
                .Where(x => x.ask <= s.TransferBudgetLeft(x.p) && x.w.Ask > x.w.Room && s.FeeLeavesNoWage(x.p, x.ask) == null
                    && x.w.Ask <= x.w.Room + fund - Math.Max(0, x.ask - s.HumanTeam.Money.TransferBudget)
                    && x.ask < s.HumanTeam.Money.Balance)   // a club in debt isn't given a bigger budget
                .OrderBy(x => x.ask).First();
            var bid = s.Bid(target.p, target.ask);
            Assert.True(bid.Answer == BidAnswer.Accepted, bid.Text);
            var ask = s.DemandOf(target.p);
            var reply = s.Offer(target.p, ask.Wage, ask.Years);
            Assert.True(reply.Accepted, reply.Text);
            long raised = s.HumanTeam.Money.WageBudget;
            _out.WriteLine($"{target.p.Name}: asked {Budgets.Money(ask.Wage)}, room {Budgets.Money(target.w.Room)}, payroll now {Budgets.Money(ContractMarket.Payroll(s.HumanTeam))}, committed {Budgets.Money(s.MyCommittedWages)}, budget {Budgets.Money(budget)} -> {Budgets.Money(raised)}, summer {Budgets.Money(s.MySummerBudget)}, push {s.ContenderPush}");
            Assert.True(raised > budget);
            Assert.True(s.ContenderPush!.Spent);
            Assert.Equal(raised - budget, s.ContenderPush.Raised);

            // H737: he came today, so he has earned nothing here yet.
            Assert.Equal(0, s.ReleaseCostOf(target.p).Earned);
            Assert.Null(s.Waive(target.p, ignoreMinimum: true));
            _out.WriteLine($"{target.p.Name}: wage budget {Budgets.Money(budget)} -> {Budgets.Money(raised)} -> {Budgets.Money(s.HumanTeam.Money.WageBudget)}, push {Budgets.Money(fund)} -> {Budgets.Money(s.ContenderFund)}");
            Assert.Equal(0, s.ContenderFund);
            Assert.Equal(budget, s.HumanTeam.Money.WageBudget);
            Assert.Equal(0, s.ContenderStretchFor(target.p));   // nor for the same man again
            s.SaveNow();
            var again = GameSession.Load(path);
            Assert.Equal(0, again.ContenderFund);
            Assert.Equal(budget, again.HumanTeam.Money.WageBudget);
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    [Fact]
    public void An_older_saves_push_loads_without_the_new_fields()
    {
        var c = SaveFile.FromJson<GameSession.PushClaim>("{\"Season\":2026,\"ClubId\":3,\"PlayerId\":77,\"Pot\":25000000}")!;
        Assert.Equal(25_000_000, c.Pot); Assert.False(c.Spent); Assert.Equal(0, c.Raised);
    }

    [Fact]
    public void A_bid_that_leaves_too_little_for_his_wages_is_refused_with_the_most_you_can_pay()
    {
        var s = Contender(31, "OKC");
        // A man whose lowest terms need part of the push.
        var man = s.League.Teams.Where(t => t != s.HumanTeam).SelectMany(t => t.Roster).Where(p => s.WontCome(p) == null)
            .Select(p => (p, w: s.WageFit(p))).Where(x => x.w.CanFit && x.w.Least > x.w.Room + 2_000_000).OrderBy(x => x.p.Id).First();
        long all = s.TransferBudgetLeft(man.p);
        var no = s.Bid(man.p, all);
        _out.WriteLine(no.Text);
        Assert.Equal(BidAnswer.Rejected, no.Answer);
        Assert.Contains("won't sign for less than", no.Text);
        Assert.False(s.AgreedFees.ContainsKey(man.p.Id));
        // The most it names leaves him payable; a step more doesn't.
        long most = all - (man.w.Least - man.w.Room);
        Assert.Null(s.FeeLeavesNoWage(man.p, most / 10_000 * 10_000));
        Assert.NotNull(s.FeeLeavesNoWage(man.p, most + 20_000));
    }

    // ------------------------------------------------------------------ H731

    [Fact]
    public void Three_exits_from_the_same_season_get_three_verdicts_in_order()
    {
        var (l, _) = RealWorldData.NewWorld(31);
        var team = l.Teams.First(t => t.Abbreviation == "OKC");
        var ctx = LeagueContext.Nabl(l);
        (double Confidence, string Body) After(SeasonGoal got, int wins = 61, int losses = 21)
        {
            var job = new JobState { Confidence = 65, HiredSeason = 2020, Current = new Expectations { Season = 2026, Goal = SeasonGoal.Title, TargetWins = 59 } };
            var body = Board.SeasonReview(job, new Coach(), ctx, team, got, wins, losses, new Dictionary<int, PlayerSeasonStats>(), new DateOnly(2027, 6, 20), 2026).body;
            _out.WriteLine($"{got} {wins}-{losses}: {job.Confidence:0} | {body.Split('\n')[^1]}");
            return (job.Confidence, body);
        }
        var (first, conf, final) = (After(SeasonGoal.Playoffs), After(SeasonGoal.ConferenceFinals), After(SeasonGoal.Finals));
        Assert.True(first.Confidence < conf.Confidence && conf.Confidence < final.Confidence);
        Assert.Equal(65, final.Confidence);
        Assert.Contains("one series short of the title", final.Body);
        Assert.Contains("one round from the final", conf.Body);
        Assert.Contains("disappointed with the playoff exit", first.Body);
        // Short of the win target the order holds too.
        var (f2, c2, n2) = (After(SeasonGoal.Playoffs, 56, 26), After(SeasonGoal.ConferenceFinals, 56, 26), After(SeasonGoal.Finals, 56, 26));
        Assert.True(f2.Confidence < c2.Confidence && c2.Confidence < n2.Confidence);
    }

    // ------------------------------------------------------------------ wording

    [Fact]
    public void A_digest_line_that_opens_a_list_takes_the_first_of_it()
    {
        Assert.Equal("Next, in Las Vegas: Boston Celtics v Denver Nuggets.", GameSession.FirstSentence("Next, in Las Vegas:\n• Boston Celtics v Denver Nuggets. Tip at 8.\nMore"));
        Assert.Equal("One line.", GameSession.FirstSentence("One line. Two."));
        Assert.Equal("Only:", GameSession.FirstSentence("Only:"));
    }

    [Fact]
    public void The_marks_and_lines_say_what_is_settled()
    {
        // H617: nothing is "met" before March is played.
        Assert.Equal("29 WINS ✓ · MARCH TO COME", ProgramViewModel.MarchChip(29, 27, false));
        Assert.Equal("19 OF 21 WINS · STILL ALIVE IN MARCH", ProgramViewModel.MarchChip(19, 21, true));
        // H726.
        Assert.Equal("Only NBA clubs are left.", GameSession.TiersLine(0, 0, new[] { 1, 1, 1 }));
        Assert.Equal("Every tie was between clubs from the same tier.", GameSession.TiersLine(0, 0, new[] { 1, 2 }));
        Assert.Equal("The one tie between clubs from different tiers went to the club from the higher tier.", GameSession.TiersLine(0, 1, new[] { 1, 2 }));
        Assert.StartsWith("3 of the 9 ties", GameSession.TiersLine(3, 9, new[] { 1, 2 }));
    }

    // ------------------------------------------------------------------ K89

    /// <summary>The pros: a season to the awards; each award of yours or your players' is told once, also after a reload.</summary>
    [Fact]
    public void An_nba_coachs_honours_are_told_once()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-532-{Guid.NewGuid():N}.hwsave");
        try
        {
            var (l, _) = RealWorldData.NewWorld(2026);
            var s = GameSession.NewGame(2026, l.Teams.First(t => t.Abbreviation == "OKC").Id, path);
            int guard = 0;
            while (s.League.History.All(h => h.Season != 2026 || h.Awards == null) && guard++ < 320) s.AdvanceDay();
            var a = s.League.History.Last(h => h.Season == 2026).Awards!;
            var told = s.Inbox.Where(GameSession.IsProudMoment).ToList();
            foreach (var m in told) _out.WriteLine($"{m.Date}: {m.Title} | {m.Body.Replace("\n", " / ")}");
            var all = s.League.AllActivePlayers.Concat(s.League.FreeAgents).ToDictionary(p => p.Id);
            bool Ours(int? id) => id is { } i && all.TryGetValue(i, out var p) && p.TeamId == s.HumanTeam.Id;
            var fm = s.League.History.Last(h => h.Season == 2026).FinalsMvpPlayerId;
            bool player = Ours(a.Mvp) || Ours(a.Dpoy) || Ours(a.Roy) || Ours(a.SixthMan) || Ours(fm);
            _out.WriteLine($"a player's award: {player}; coach of the year: {a.CoachOfYearName}");
            Assert.Equal((player ? 1 : 0) + (a.CoachOfYearTeamId == s.HumanTeam.Id ? 1 : 0), told.Count);
            // Told by hand, both read as yours and are on Home; a reload tells neither again.
            int before = told.Count;
            s.TellProHonours("NBA", true, "Expected 9th, finished 1st.", new[] { ("Chet Holmgren", "MVP"), ("Chet Holmgren", "Finals MVP") });
            Assert.Equal("Honours: you are the NBA's Coach of the Year", s.ProudMoments()[0].Title);
            Assert.Equal("Honours: Chet Holmgren is the NBA's MVP", s.ProudMoments()[1].Title);
            s.SaveNow();
            var back = GameSession.Load(path);
            Assert.Equal(before + 2, back.Inbox.Count(GameSession.IsProudMoment));
            back.AdvanceDay();
            Assert.Equal(before + 2, back.Inbox.Count(GameSession.IsProudMoment));
            // At a new club last week's cards stay behind (review).
            back.Job.HiredOn = back.Today;
            Assert.Empty(back.ProudMoments());
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileNameWithoutExtension(path) + "*")) File.Delete(f); }
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Your_award_your_players_award_and_your_title_each_get_a_message_and_a_card()
    {
        var (_, world) = RealWorldData.NewWorld(31);
        int id = world.College!.Programs.First(p => p.City == "Drake" || p.FullName.StartsWith("Drake ")).Id;
        var s = GameSession.NewGame(31, id, null);
        var c = s.World.College!;
        // A team good enough to win its league.
        foreach (var p in s.HumanTeam.Roster.OrderByDescending(p => p.CurrentAbility).Take(9)) { foreach (var a in Enum.GetValues<Attr>()) p.Attributes[a] = Math.Min(20, p.Attributes[a] + 5); p.CurrentAbility += 40; }
        var vm = new MainViewModel();
        vm.AttachSession(s);
        var cards = new List<string>();
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && guard++ < 400)
        {
            s.AdvanceDay();
            if (s.ProudMoments().Count == 0) continue;
            vm.Navigate("Home");
            if (vm.CurrentPage is HomeViewModel h) { h.Refresh(); foreach (var x in h.Proud) if (!cards.Contains(x.Title)) cards.Add(x.Title); }
        }
        var told = s.Inbox.Where(GameSession.IsProudMoment).OrderBy(m => m.Id).ToList();
        foreach (var m in told) _out.WriteLine($"{m.Date}: {m.Title}\n   {m.Body.Replace("\n", "\n   ")}");
        _out.WriteLine("Home: " + string.Join(" | ", cards));
        var aw = c.Awards.Last();
        string conf = s.MyConference!.Short;
        Assert.Equal(told.Count + (c.Season.ChampionId == id ? 1 : 0), cards.Count);   // run 536: March Madness won has its card too
        // The conference tournament: told as ours, and not a second time as the world's.
        if (c.Season.EventWinners[$"{conf} tournament"] == id)
        {
            Assert.Single(told, m => m.Title == $"Champions: we win the {conf} tournament");
            Assert.DoesNotContain(s.Inbox, m => m.Title.Contains($"win the {conf} tournament") && !GameSession.IsProudMoment(m));
        }
        var hon = c.HonoursOf(c.Season.Year, s.MyConference.Key)!;
        bool confAward = new[] { hon.PlayerId, hon.DefensiveId, hon.FreshmanId }.Any(x => x is { } i && hon.ProgramOf[i] == id);
        Assert.Equal(confAward ? 1 : 0, told.Count(m => m.Title.StartsWith("Honours: ") && m.Body.Contains($"{conf} honours, ")));
        Assert.Equal(1, s.Inbox.Count(m => m.Body.Contains($"{conf} honours, ")));
        Assert.Equal(aw.CoachProgramId == id ? 1 : 0, told.Count(m => m.Title == "Honours: you are the National Coach of the Year"));
        Assert.True(told.Count >= 2);
        Assert.Contains(told, m => m.Title.Contains(" is "));
    }

    /// <summary>Home's gold cards, the pre-game read and the college Standings head at three sizes: nothing cut (HW_SCREENSHOT_DIR
    /// saves the pictures).</summary>
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_changed_pages_fit()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        MainWindow? window = null;
        var problems = new List<string>();
        try
        {
            var (_, world) = RealWorldData.NewWorld(2026);
            int id = world.College!.Programs.First(p => p.FullName.StartsWith("Mississippi Valley State", StringComparison.Ordinal)).Id;
            var s = GameSession.NewGame(2026, id, null);
            int guard = 0;
            while (s.Today < new DateOnly(2027, 1, 20) && guard++ < 200) s.AdvanceDay();
            var man = s.HumanTeam.Roster[0];
            s.Post($"{GameSession.HonoursLead}Alexander-Christopher Washington-Montgomery is the SWAC Player of the Year · {man.Name}: Freshman of the Year", "SWAC honours, 2026-27: Player of the Year Alexander-Christopher Washington-Montgomery (Mississippi Valley State Delta Devils).", "Awards");
            s.Post($"{GameSession.ChampionsLead}we win the SWAC tournament", "We beat Prairie View A&M Panthers 71-64 in the final. We're 22-11, and the automatic bid is ours: we're going to March Madness.", "Awards");
            s.Post($"{GameSession.HonoursLead}you are the National Coach of the Year", $"{s.Coach.Name}, {s.HumanTeam.FullName}. Picked 212th on talent, finished No. 25 at 24-6.", "Awards");
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
            if (dir != null) Directory.CreateDirectory(dir);
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window!.UpdateLayout(); } }
            foreach (var name in new[] { "Home", MainViewModel.CollegeStandingsPage, "Squad", "Board" })
            {
                vm.Navigate(name);
                Settle();
                if (vm.CurrentPage is HomeViewModel h)
                {
                    Assert.Equal(3, h.Proud.Count);
                    Assert.Equal("You are the National Coach of the Year", h.Proud[0].Title);
                }
                foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
                {
                    window.Width = w; window.Height = w == 1480 ? 900 : 800;
                    UiScale.Set(scale);
                    Settle();
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{name} {w} {scale} | {p}");
                    if (dir != null) { using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run532-{name.Replace(' ', '-')}-{w}-{scale * 100:0}.png")); }
                }
                UiScale.Set(1.0); window.Width = 1480; window.Height = 900; Settle();
            }
            // Reading one opens it in the Inbox.
            vm.Navigate("Home");
            var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
            home.Proud[0].Open.Execute(null);
            Assert.IsType<InboxViewModel>(vm.CurrentPage);
        }
        finally
        {
            UiScale.Set(1.0); window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }
}
