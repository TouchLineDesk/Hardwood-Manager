using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Engine;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 552, a bug-fix run on hunt 113: H631, H678, H837, H844, H845, H846, H848, H849.</summary>
[Collection(SharedUiState.Name)]
public class Run552PolishTests
{
    private readonly ITestOutputHelper _out;
    public Run552PolishTests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static void Settle(Window w) { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static void Shot(Window w, string name)
    {
        if (Dir is not { } dir) return;
        Directory.CreateDirectory(dir); Settle(w); w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run552-{name}.png"));
    }
    private static void WithWindow(GameSession s, Action<MainWindow, MainViewModel> body, double scale = 1, double width = 1480, double height = 900)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = width, Height = height };
            window.Show(); vm.AttachSession(s); window.ApplyScale(scale); window.Width = width; window.Height = height; Settle(window);
            body(window, vm);
        }
        finally
        {
            window?.Close();
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }
    private static GameSession Lower(ulong seed, string tier, int rank)
    {
        var probe = GameSession.NewGame(seed, 1, null);
        return GameSession.NewGame(seed, probe.World.Competitions.First(c => c.Key == tier).Clubs.OrderByDescending(t => QuickSim.Strength(t)).ThenBy(t => t.Id).ElementAt(rank).Id, null);
    }

    // ---- H631

    [AvaloniaFact]
    public void A_hire_abroad_before_the_nba_opens_answers_for_his_own_games()
    {
        var (probe, _) = RealWorldData.NewWorld(9);
        var s = GameSession.NewGame(9, probe.Teams.First(t => t.Abbreviation == "PHX").Id, savePath: null, outOfWork: true);
        Team? club = null;
        while (s.Phase == SessionPhase.Preseason && club == null)
        {
            s.AdvanceDay();
            if (s.Phase != SessionPhase.Preseason) break;
            club = s.World.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic && !UsaPyramid.IsNational(c.Key))
                .SelectMany(c => c.Season.Table().Where(r => r.Games is >= 2 and < 5 && r.Losses > 0).Select(r => s.World.FixtureTeam(r.TeamId))).FirstOrDefault(t => t != null);
        }
        Assert.NotNull(club);
        s.Job.Vacancies.RemoveAll(v => v.TeamId == club!.Id);
        s.Job.Vacancies.Add(new Vacancy { TeamId = club!.Id, Opened = s.Today, Status = "offered", DecideOn = s.Today.AddDays(5) });
        s.AcceptOffer(club.Id);
        Assert.Equal(SessionPhase.Preseason, s.Phase);
        var rec = s.MyRecord;
        _out.WriteLine($"{s.Today} {club.FullName} {rec.Wins}-{rec.Losses}");
        Assert.Equal((rec.Wins, rec.Losses), (s.Job.HiredWins ?? -1, s.Job.HiredLosses ?? -1));
        Assert.Equal((0, 0, true), s.MyJudgedRecord);
        WithWindow(s, (w, vm) =>
        {
            vm.Navigate("Board");
            var tile = Assert.IsType<BoardViewModel>(vm.CurrentPage).BoardTiles[1];
            _out.WriteLine(tile.Sub);
            Assert.Contains("your own games count", tile.Sub);
        });
    }

    // ---- H678

    [Fact]
    public void A_loan_never_puts_the_club_in_debt()
    {
        var s = Lower(31, UsaPyramid.Tier4, 20);
        while (s.Today.Month != 10 || s.Today.Day < 12) s.AdvanceDay();
        var parent = s.World.Competitions.First(c => c.Key == UsaPyramid.Tier2).Clubs.First(t => t.Roster.Count > GameWorld.RosterMinimum + 1);
        var man = parent.Roster.Where(p => p.Contract is { Salary: > 0 }).OrderBy(p => p.CurrentAbility).First();
        s.HumanTeam.Money.WageBudget += 5_000_000;
        var offer = new LoanOffer { PlayerId = man.Id, ParentId = parent.Id, BorrowerId = s.HumanTeam.Id, BorrowerPays = 200_000, Expires = s.Today.AddDays(7) };
        man.Contract!.Salary = Math.Max(man.Contract.Salary, 400_000);
        s.LoanOffers.Add(offer);
        Assert.Equal(200_000, s.LoanPaidNow(offer));   // no game played yet
        s.HumanTeam.Money.Balance = 60_000;
        Assert.Equal("The bank can't cover it: $200K is due the day he joins, and you have $60K.", s.LoanBlocked(offer));
        Assert.Contains("can't cover", s.AcceptLoan(offer));
        Assert.True(s.HumanTeam.Money.Balance == 60_000 && s.HumanTeam.Roster.All(p => p != man));
        s.HumanTeam.Money.Balance = 200_000;
        Assert.Null(s.LoanBlocked(offer));
        s.AcceptLoan(offer);
        Assert.Contains(man, s.HumanTeam.Roster);
        Assert.Equal(0, s.HumanTeam.Money.Balance);
    }

    /// <summary>What a club is offered fits its bank as well as its wage room, and the offer says what leaves the bank.</summary>
    [Theory]
    [InlineData(31UL, UsaPyramid.Tier4, 20)]
    [InlineData(2026UL, UsaPyramid.Tier3, 24)]
    public void Every_loan_offered_is_one_the_bank_can_pay(ulong seed, string tier, int rank)
    {
        var s = Lower(seed, tier, rank);
        int seen = 0;
        for (int i = 0; i < 160 && !(s.Today.Month == 1 && s.Today.Day > 13); i++)
        {
            s.AdvanceDay();
            foreach (var m in s.Inbox.Where(m => m.Date == s.Today.AddDays(-1) && m.Title.StartsWith("Loan offer: ")))
            {
                seen++;
                _out.WriteLine(m.Body);
                Assert.Contains("leaves your bank the day he joins", m.Body);
                var o = s.LoanOffers.Last(x => !x.ForYourPlayer);
                Assert.True(s.LoanPaidNow(o) <= s.HumanTeam.Money.Balance, $"{s.LoanPaidNow(o)} of {s.HumanTeam.Money.Balance}");
            }
        }
        Assert.True(seen > 0, "no offer to look at");
    }

    // ---- H845

    [AvaloniaFact]
    public void The_first_playoff_morning_outside_the_nba_says_you_are_in()
    {
        // The strongest clubs in turn, until one wins its division (run 572: it was the strongest only, one season's luck).
        GameSession s = null!;
        for (int rank = 0; rank < 6 && (s == null || !s.GoingUp()); rank++)
        {
            s = Lower(31, UsaPyramid.Tier4, rank);
            for (int i = 0; i < 260 && s.MyLeagueSeries == null; i++) s.AdvanceDay();
        }
        var x = Assert.IsType<SeriesState>(s.MyLeagueSeries);
        var opp = s.World.FixtureTeam(x.HighId == s.HumanTeam.Id ? x.LowId : x.HighId)!;
        var eve = Assert.Single(s.Inbox, m => m.Title.StartsWith("The playoffs begin: "));
        _out.WriteLine($"{s.Today}\n{eve.Title}\n{eve.Body}");
        Assert.Contains(opp.FullName, eve.Title);
        Assert.Matches(@"Game 1: \w{3}, \w{3} \d+\.", eve.Body);
        // The hunter's case: in with a losing record (Washington City, 19-31 against 25), under an owner who demands the playoffs.
        var comp = s.HumanLeague!; string stage = comp.Season.Stage;
        // As division winners (40-10) they go up whatever the bracket does: a goal of the title is met too.
        Assert.True(s.GoingUp());
        (s.Job.Current!.Goal, s.Job.Current.Survive, s.Job.Current.PromoteNote) = (SeasonGoal.Title, false, null);
        Assert.True(s.PlayoffsMeetGoal); Assert.Equal("Going up", s.PlayoffsPlace);
        int us = s.HumanTeam.Id;
        // Run 558: only as many as a losing record takes, and wins over his own division last: the seeded table moved (an ignored star bid now
        // costs a mood), and 21 defeats handed to his rivals could leave him last, so relegated, which isn't the case this is about.
        _out.WriteLine($"{s.MyRecord.Wins}-{s.MyRecord.Losses}; {s.Media.Decisions.Count(d => d.Topic == GameSession.DeniedTopic)} star told no");
        bool Rival(Fixture f) => s.World.FixtureTeam(f.HomeId == us ? f.AwayId : f.HomeId)?.Division == s.HumanTeam.Division;
        foreach (var f in comp.Season.Fixtures.Where(f => f.Played && f.WinnerId == us && f.Stage == CompetitionSeason.RegularSeason).OrderBy(Rival).ToList())
        {
            if (s.MyRecord.Wins < s.MyRecord.Losses && !s.GoingUp()) break;   // run 572: a weak division can be won at 24-26
            (f.HomePts, f.AwayPts) = (f.AwayPts, f.HomePts);
        }
        // Run L7: a re-rolled season left him last all the same. The case is a club that stays up, so a rival (not the one in his series) loses more.
        var last = comp.Season.Fixtures.Select(f => s.World.FixtureTeam(f.HomeId)).OfType<Team>().Distinct()
            .Where(t => t.Id != us && t.Id != opp.Id && t.Division == s.HumanTeam.Division).OrderBy(t => t.Id).First();
        foreach (var f in comp.Season.Fixtures.Where(f => f.Played && f.WinnerId == last.Id && f.HomeId != us && f.AwayId != us && f.Stage == CompetitionSeason.RegularSeason).ToList())
        {
            if (s.RelegatedTo() == null) break;
            (f.HomePts, f.AwayPts) = (f.AwayPts, f.HomePts);
        }
        int wins = s.MyRecord.Wins;
        Assert.True(wins < s.MyRecord.Losses, $"{wins}-{s.MyRecord.Losses}");
        var e = s.Job.Current!;
        (e.Goal, e.Survive, e.PromoteNote, e.TargetWins) = (SeasonGoal.Playoffs, false, null, wins + 6);
        if (!e.Demands.Contains(Demand.MakePlayoffs)) e.Demands.Add(Demand.MakePlayoffs);
        Assert.Null(s.RelegatedTo());
        Assert.True(s.PlayoffsMeetGoal && s.StillInPlayoffs);
        foreach (var (width, height, scale) in new[] { (1480.0, 900.0, 1.0), (1280.0, 800.0, 1.3) })
            WithWindow(s, (w, vm) =>
            {
                vm.Navigate("Board"); Settle(w);
                var board = Assert.IsType<BoardViewModel>(vm.CurrentPage);
                _out.WriteLine($"{board.BoardTiles[1].Sub} | {board.BoardLine}");
                Assert.Contains($"In the playoffs: goal met ({wins} wins against {wins + 6})", board.BoardTiles[1].Sub);
                Assert.EndsWith($"In the playoffs: goal met ({wins} wins against {wins + 6}).", board.BoardLine);
                Assert.DoesNotContain("missed", board.BoardLine);
                Assert.All(board.Demands.Where(d => d.Text == Board.Describe(Demand.MakePlayoffs)), d => Assert.True(d.Met && !d.Missed));
                Shot(w, $"board-{width:0}-{scale:0.0}");
                vm.Navigate("Home"); Settle(w);
                var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
                _out.WriteLine(home.GameTag);
                Assert.StartsWith($"{x.Round} · Game 1 of {x.BestOf} · series 0-0 · home court: ", home.GameTag);
                Assert.True(home.HasSeries);
                Assert.Contains(home.Tiles, t => t.Sub.Contains("in the playoffs: goal met"));
                Shot(w, $"home-{width:0}-{scale:0.0}");
            }, scale, width, height);
        string Line()
        {
            string line = "";
            WithWindow(s, (w, vm) => { vm.Navigate("Board"); line = Assert.IsType<BoardViewModel>(vm.CurrentPage).BoardLine; });
            _out.WriteLine(line);
            return line;
        }
        // A higher goal is still to play for, until he is out; a goal to stay up isn't the playoffs' to decide.
        e.Goal = SeasonGoal.Finals;
        Assert.False(s.PlayoffsMeetGoal);
        Assert.Contains("In the playoffs: the goal is still on", Line());
        bool high = x.HighId == us;
        if (high) x.LowWins = x.WinsNeeded; else x.HighWins = x.WinsNeeded;
        Assert.False(s.StillInPlayoffs);
        Assert.Contains("Out of the playoffs: goal missed", Line());
        e.Goal = SeasonGoal.Playoffs;
        Assert.Contains("Out of the playoffs: goal met", Line());
        x.LowWins = x.HighWins = 0;
        e.Survive = true; Assert.False(s.PlayoffsMeetGoal); e.Survive = false;
        // The third-place tournament meets a goal of third place, and no other.
        string round = x.Round; x.Round = Postseason.ThirdQuarters;
        Assert.False(s.PlayoffsMeetGoal);
        e.Demands.Clear(); e.Goal = SeasonGoal.PlayIn;
        Assert.Contains("Third in the division: goal met", Line());
        e.Goal = SeasonGoal.Develop; Assert.False(s.PlayoffsMeetGoal);
        // Champions while a cup is still on are champions, not "out".
        (comp.Season.ChampionId, comp.Season.Stage) = (us, CompetitionSeason.Complete); e.Goal = SeasonGoal.Title;
        Assert.Equal("Champions", s.PlayoffsPlace); Assert.True(s.PlayoffsMeetGoal && !s.StillInPlayoffs);
        (comp.Season.ChampionId, comp.Season.Stage) = (null, stage);
        x.Round = round; e.Goal = SeasonGoal.Playoffs;
        // The owner's review agrees, one eve a season however long the run, and nothing is said once it is reviewed.
        Assert.Same(eve, Assert.Single(s.Inbox, m => m.Title.StartsWith("The playoffs begin: ")));
        s.Inbox.Remove(eve);
        for (int i = 0; i < 70 && !s.ReviewedThisSeason; i++) s.AdvanceDay();
        Assert.True(s.ReviewedThisSeason);
        Assert.True(e.Met, s.Inbox.First(m => m.Title == "Season review").Body);
        Assert.DoesNotContain(s.Inbox, m => m.Title.StartsWith("The playoffs begin: "));
        Assert.False(s.PlayoffsMeetGoal);
    }

    [Fact]
    public void A_hire_during_the_clubs_own_playoffs_answers_for_no_game_before_him()
    {
        var (probe, _) = RealWorldData.NewWorld(9);
        var s = GameSession.NewGame(9, probe.Teams.First(t => t.Abbreviation == "PHX").Id, savePath: null, outOfWork: true);
        for (int i = 0; i < 260 && s.Phase != SessionPhase.Postseason; i++) s.AdvanceDay();
        Team? club = null;
        for (int i = 0; i < 40 && club == null; i++)
        {
            club = s.World.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic && !UsaPyramid.IsNational(c.Key))
                .SelectMany(c => c.Season.Series.Where(x => !x.Complete && c.Season.Fixtures.Any(f => f.SeriesId == x.Id && !f.Played)).Select(x => s.World.FixtureTeam(x.HighId))).FirstOrDefault(t => t != null);
            if (club == null) s.AdvanceDay();
        }
        Assert.NotNull(club);
        s.Job.Vacancies.RemoveAll(v => v.TeamId == club!.Id);
        s.Job.Vacancies.Add(new Vacancy { TeamId = club!.Id, Opened = s.Today, Status = "offered", DecideOn = s.Today.AddDays(5) });
        s.AcceptOffer(club.Id);
        _out.WriteLine($"{s.Today} {s.Phase} {club.FullName} {s.MyRecord.Wins}-{s.MyRecord.Losses}");
        Assert.Equal(SessionPhase.Postseason, s.Phase);
        Assert.Equal((0, 0, true), s.MyJudgedRecord);
    }

    // ---- H846, H848

    [AvaloniaFact]
    public void No_defender_guards_two_of_your_men_on_the_whiteboard()
    {
        foreach (var (width, height, scale) in new[] { (1480.0, 900.0, 1.0), (1280.0, 800.0, 1.0), (1280.0, 800.0, 1.3) })
        {
            var s = GameSession.NewGame(2026, 5, null);
            WithWindow(s, (w, vm) =>
            {
                var us = s.HumanTeam; var them = s.League.Teams.First(t => t.Abbreviation == (us.Abbreviation == "DAL" ? "BOS" : "DAL"));
                var game = new GameSimulator().StartLive(us, them, s.League.Rules, 314, s.Today);
                var page = new LiveGameViewModel(vm, game, new()) { PauseAtBreaks = false };
                vm.InLiveGame = true; vm.CurrentPage = page; Settle(w);
                page.SkipBoardsCommand.Execute(null); Settle(w);
                int boards = 0;
                for (int stop = 0; stop < 3; stop++)
                {
                    for (int i = 0; i < 25; i++) page.StepOne();
                    if (!page.CanCallTimeout) continue;
                    page.CallTimeoutCommand.Execute(null);
                    for (int i = 0; i < 12 && !page.WhiteboardUp; i++) page.StepOne();
                    Assert.True(page.WhiteboardUp, page.Status);
                    Assert.False(page.CanCallTimeout);   // H848: not lit during your own timeout
                    Assert.StartsWith("In your timeout", page.TimeoutButtonText);
                    page.WhitePlays[1].C.Pick.Execute(null); Settle(w);
                    var notes = page.WhiteMen.Select(m => m.Note).ToList();
                    _out.WriteLine(string.Join(" | ", page.WhiteMen.Select(m => $"{m.Label}: {m.Note} ({m.Why})")));
                    if (notes.All(n => n.EndsWith("guards him")))
                    {
                        boards++;
                        Assert.Equal(5, notes.Select(n => n[(n.IndexOf('·') + 2)..]).Distinct().Count());
                    }
                    var body = w.GetVisualDescendants().OfType<StackPanel>().First(c => c.Name == "WhiteBody");
                    var view = w.GetVisualDescendants().OfType<ScrollViewer>().First(c => c.Name == "WhitePage");
                    _out.WriteLine($"{width} x{scale}: {body.DesiredSize.Height:0} in {view.Bounds.Height:0}");
                    if (stop == 0) Shot(w, $"whiteboard-{width:0}-{scale:0.0}");
                    Assert.True(body.DesiredSize.Height <= view.Bounds.Height + 1.5, $"{width} x{scale}: the men are cut");
                    page.WhiteboardGo(); page.PlayPause();
                    Assert.True(page.CanCallTimeout || game.TimeoutsLeft(true) == 0);
                }
                Assert.True(boards > 0);
            }, scale, width, height);
        }
    }

    // ---- H837, H844, H849

    [Fact]
    public void The_locker_room_says_it_another_way_next_time()
    {
        var s = GameSession.NewGame(31, 1, null);
        var ways = new[] { "one", "two", "three", "four" };
        var said = new List<string>();
        for (int i = 0; i < 8; i++)
        {
            string text = s.Worded("feud", ways);
            Assert.Equal(text, s.Worded("feud", ways));   // asking twice changes nothing
            said.Add(text);
            s.Media.Told["feud"] = i + 1;   // as opening one does
            s.Media.Told["late"] = 7;       // another moment's count is its own
        }
        Assert.Equal(4, said.Take(4).Distinct().Count());
        Assert.Equal(said.Take(4), said.Skip(4));
        Assert.Empty(System.Text.Json.JsonSerializer.Deserialize<MediaDesk>("{}")!.Told);   // an older save
    }

    /// <summary>The real moments: opening one moves its count on.</summary>
    [Fact]
    public void A_locker_room_moment_counts_itself()
    {
        var s = GameSession.NewGame(31, 1, null);
        for (int i = 0; i < 150 && s.Media.Told.Count == 0; i++) { s.AdvanceDay(); foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); }
        var topic = Assert.Single(s.Media.Told);
        Assert.Contains(s.Media.Decisions, d => d.Kind == "locker" && d.Topic == topic.Key);
    }

    [Fact]
    public void A_club_that_went_up_is_not_compared_with_the_league_below()
    {
        var (league, world) = RealWorldData.NewWorld(31);
        var ctx = LeagueContext.Nabl(league); var team = league.Teams[5];
        string Review(string? was, bool survive)
        {
            var e = new Expectations { Goal = SeasonGoal.Develop, Survive = survive, TargetWins = 34, TeamId = team.Id, League = "here", Season = 2027 };
            var job = new JobState { Current = e, Confidence = 60, HiredSeason = 2025, LastSeasonPct = 0.72, LastSeasonLeague = was };
            var body = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.PlayIn, 34, 48, new Dictionary<int, PlayerSeasonStats>(), new DateOnly(2028, 5, 8), 2027).body;
            Assert.Equal("here", job.LastSeasonLeague);
            return body;
        }
        Assert.Contains("no better than last season", Review("here", false));
        Assert.DoesNotContain("no better than last season", Review("below", false));
        Assert.Contains("no better than last season", Review(null, false));        // an older save: as before
        Assert.DoesNotContain("no better than last season", Review(null, true));   // ... but a club asked to stay up came from below
        // An older save has no such field.
        var old = System.Text.Json.JsonSerializer.Deserialize<JobState>("{\"LastSeasonPct\":0.5}")!;
        Assert.True(old.LastSeasonLeague == null && old.LastSeasonPct == 0.5);
    }

    [Fact]
    public void Small_sums_read_in_thousands()
    {
        Assert.Equal("$28K", Franchise.Money(28_000));
        Assert.Equal("-$28K", Franchise.Money(-28_000));
        Assert.Equal("$0.0M", Franchise.Money(0));
        Assert.Equal("$0.1M", Franchise.Money(100_000));
        Assert.Equal("$12.6M", Franchise.Money(12_600_000));
    }
}
