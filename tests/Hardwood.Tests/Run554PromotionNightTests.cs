using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Core.Guide;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 554, a bug-fix run on hunt 114 and critic #43: H850, K98, K99 (its goal and words), H851, H852, H856, H857, H859, H129's letter.</summary>
[Collection(SharedUiState.Name)]
public class Run554PromotionNightTests
{
    private readonly ITestOutputHelper _out;
    public Run554PromotionNightTests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly (double W, double H, double Scale)[] Sizes = { (1480, 900, 1), (1280, 800, 1), (1280, 800, 1.3) };

    private static void Settle(Window w) { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static void Shot(Window w, string name)
    {
        if (Dir is not { } dir) return;
        Directory.CreateDirectory(dir); Settle(w); w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run554-{name}.png"));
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

    private static GameSession ToThePlayoff(ulong seed, Func<GameSession, Team> pick, bool stronger = false)
    {
        var s = GameSession.NewGame(seed, pick(GameSession.NewGame(seed, 1, null)).Id, null);
        // (Run 561: not left to one seed's luck. A second-tier club is made too good for its division.)
        if (stronger) foreach (var p in s.HumanTeam.Roster) foreach (var a in Enum.GetValues<Attr>()) p.Attributes[a] = Math.Min(20, p.Attributes[a] + 3);
        for (int i = 0; i < 330 && s.MyPromotionTie == null && s.Phase != SessionPhase.Offseason; i++) s.AdvanceDay();
        Assert.NotNull(s.MyPromotionTie);
        foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);   // (run 561: a question in the Inbox rightly comes first)
        return s;
    }

    // ---- H850: the morning before it, from both sides; K98: the night it is won

    [AvaloniaFact]
    public void A_g_league_club_is_told_what_the_playoff_is_for_and_going_up_is_a_moment()
    {
        // Maine Celtics, the critic's club: division winners against Brooklyn.
        var s = ToThePlayoff(31, p => p.World[UsaPyramid.Tier2].Clubs.OrderByDescending(t => QuickSim.Strength(t)).ThenBy(t => t.Id).First(), stronger: true);
        var e = s.Job.Current!;
        // K99: first in the division skips the league's playoffs, so the best squad isn't asked for that title.
        Assert.True(e.PromotionGoal);
        Assert.Equal($"win the {s.HumanTeam.Division} division, then the promotion playoff, and go up to the NBA", Board.GoalText(e, s.ContextOf(s.HumanTeam)));
        Assert.Equal(e.TargetWins, GameSession.FirstGoal(GameSession.NewGame(31, s.HumanTeam.Id, null).League, s.World, s.HumanTeam).Goal.TargetWins);

        var tie = s.MyPromotionTie!;
        Assert.Equal("Game 1 of 3: win two and you go up to the NBA; lose two and you stay in the NBA G League.", tie.Stakes);
        CheckMorning(s, tie, "gleague", $"Still open: win the promotion playoff and you go up to the NBA ({s.MyBoardRecord.Wins} wins against {e.TargetWins})");
        Assert.Null(s.PromotedTo());
        Assert.DoesNotContain(s.CoachHonours(), h => h.Text.Contains("Promoted"));

        // The desk and the voice.
        var g = s.NextMyGame!;
        var show = s.BuildStudioShow(g.Home ? s.HumanTeam : g.Opponent, g.Home ? g.Opponent : s.HumanTeam, g.Date);
        string desk = string.Join("\n", show.Segments.SelectMany(x => x.Lines).Select(l => l.Text)) + "\n" + string.Join("\n", show.ImpactLines.Select(l => l.Text));
        _out.WriteLine($"{show.ShowName} | {show.SetLine} | {show.Stakes}\n{desk}");
        Assert.Equal("HSN Promotion Playoff", show.ShowName);
        Assert.Contains("One of these clubs plays in the NBA next season, and the other in the NBA G League.", desk);
        Assert.DoesNotContain("Another night", desk);
        Assert.Empty(show.Impact);

        // Win it.
        foreach (var p in tie.Opponent.Roster) foreach (var a in Enum.GetValues<Attr>()) p.Attributes[a] = Math.Max(1, p.Attributes[a] - 6);
        int honours = s.CoachHonours().Count;
        while (s.Today < g.Date) s.AdvanceDay();
        var (live, played) = s.BeginLiveDay();
        var home = live!.Result.Home.Team;
        var at = s.LiveSeriesAtTip(home, live.Result.Away.Team)!;
        Assert.Equal(new GameSession.PromotionPrize("the NBA", "the NBA G League", home == s.HumanTeam), at.Promotion);
        live.Finish();
        s.FinishLiveDay(live, played);
        for (int i = 0; i < 12 && s.MyPromotionTie != null; i++) s.AdvanceDay();
        Assert.Equal("the NBA", s.PromotedTo());

        var night = Assert.Single(s.Inbox, m => m.Title.StartsWith(GameSession.PromotedLead));
        _out.WriteLine($"{night.Title}\n{night.Body}");
        Assert.Equal("Promoted: up to the NBA", night.Title);
        Assert.Contains($"Promoted to the NBA with {s.HumanTeam.FullName}", Assert.Single(s.CoachHonours(), h => h.Text.Contains("Promoted")).Text);
        Assert.Equal(honours + 1, s.CoachHonours().Count);
        var review = s.Inbox.First(m => m.Title == "Season review");
        _out.WriteLine(review.Body);
        Assert.Contains("won your division and go up", review.Body);
        Assert.DoesNotContain("playoff round", review.Body);
        Assert.Contains("Promoted to the NBA", s.SeasonHonours());
        Assert.Equal("the NBA", s.Coach.SeasonLog.Last().UpTo);
        foreach (var (w, h, scale) in Sizes)
            WithWindow(s, (win, vm) =>
            {
                vm.Navigate("Home"); Settle(win);
                var card = Assert.IsType<HomeViewModel>(vm.CurrentPage).Proud.First(c => c.Icon == "Trophy");
                Assert.Equal("We're going up to the NBA", card.Title);
                Assert.StartsWith("You beat ", card.Sub);
                Assert.Contains(card.Title, OnScreen(win));
                Shot(win, $"up-home-{w:0}-{scale:0.0}");
                vm.Navigate("Profile"); Settle(win);
                Assert.Contains(Assert.IsType<ProfileViewModel>(vm.CurrentPage).HonourRows, r => r.Label == "Promoted to the NBA");
                Shot(win, $"up-profile-{w:0}-{scale:0.0}");
            }, scale, w, h);

        // H129: the summer's letter quotes the budget the deals answer to.
        for (int i = 0; i < 120 && s.Phase != SessionPhase.Offseason; i++) s.AdvanceDay();
        Assert.Equal("the NBA", s.PromotedTo());
        _out.WriteLine($"{s.MyBudgetLine} | {s.MySummerBudget:N0} | {s.HumanTeam.Money.WageBudget:N0}");
        Assert.True(s.MySummerBudget > s.HumanTeam.Money.WageBudget * 3);
        Assert.Contains($"of a {Budgets.Money(s.MySummerBudget)} budget", s.MyBudgetLine);
        Assert.Single(s.CoachHonours(), h => h.Text.Contains("Promoted"));   // the log's now, once
    }

    private static List<string> OnScreen(Window w) => Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(w).OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? "").ToList();

    private void CheckMorning(GameSession s, GameSession.PromotionTie tie, string name, string board)
    {
        var tasks = Assistant.Advise(s, "Home", GuideLevel.Experienced, new GuideProgress { SeasonsPlayed = 1 });
        _out.WriteLine($"{s.Today} {tasks.Headline}\n{string.Join("\n", tasks.Tasks.Select(t => $"{t.Priority} {t.Title}: {t.Detail}"))}");
        Assert.Contains(tie.Opponent.FullName, tasks.Tasks[0].Title);
        Assert.StartsWith(tie.Stakes, tasks.Tasks[0].Detail);
        Assert.False(tasks.Tasks[0].NeedsYou);
        Assert.DoesNotContain(tasks.Tasks, t => t.Title.StartsWith("Next up"));
        if (!tasks.Tasks.Any(t => t.Priority <= 10 && !t.Key.StartsWith("scout-"))) Assert.Equal("The promotion playoff decides our season.", tasks.Headline);
        foreach (var (w, h, scale) in Sizes)
            WithWindow(s, (win, vm) =>
            {
                vm.Navigate("Board"); Settle(win);
                var b = Assert.IsType<BoardViewModel>(vm.CurrentPage);
                _out.WriteLine($"{b.BoardTiles[1].Sub} | {b.BoardLine}");
                Assert.Equal(board, b.BoardTiles[1].Sub);
                Assert.DoesNotContain("missed", b.BoardLine);
                Shot(win, $"{name}-board-{w:0}-{scale:0.0}");
                vm.Navigate("Home"); Settle(win);
                var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
                Assert.StartsWith("Promotion playoff · " + tie.Stakes.TrimEnd('.'), home.GameTag);
                Assert.Contains(home.Tiles, t => t.Sub.EndsWith("the promotion playoff decides it"));
                Assert.Equal(("GAME", tasks.Tasks[0].Title), (home.Needs[0].Tag, home.Needs[0].Title));
                Shot(win, $"{name}-home-{w:0}-{scale:0.0}");
            }, scale, w, h);
    }

    [AvaloniaFact]
    public void An_nba_club_hears_that_its_place_is_at_stake()
    {
        // The hunter's case: Las Vegas, last in the Mojave.
        var s = ToThePlayoff(9, p => p.League.Teams.OrderBy(t => QuickSim.Strength(t)).ThenBy(t => t.Id).First());
        var tie = s.MyPromotionTie!;
        Assert.Equal("Game 1 of 3: win two and you stay in the NBA; lose two and you go down to the NBA G League.", tie.Stakes);
        CheckMorning(s, tie, "nba", $"Still open: win the promotion playoff and you stay in the NBA ({s.MyBoardRecord.Wins} wins against {s.Job.Current!.TargetWins})");
        Assert.Null(s.PromotedTo());
        // Review of PR #649: staying up doesn't meet a goal of the playoffs, and the Board doesn't say it's still open.
        (s.Job.Current!.Survive, s.Job.Current.Goal, s.Job.Current.TargetWins) = (false, SeasonGoal.Playoffs, 43);
        Assert.False(s.GoalBeforePromotion);
        WithWindow(s, (win, vm) =>
        {
            vm.Navigate("Board"); Settle(win);
            Assert.StartsWith("Goal missed: win the promotion playoff and you stay in the NBA (", Assert.IsType<BoardViewModel>(vm.CurrentPage).BoardTiles[1].Sub);
        });
    }

    // ---- words

    [Fact]
    public void The_voice_knows_what_the_promotion_playoff_decides()
    {
        var prize = new GameSession.PromotionPrize("the NBA", "the NBA G League", HomeFromBelow: true);
        GameSession.SeriesAtTip At(int h, int a) => new("Promotion playoff", h, a, 2, false, prize);
        Assert.Equal("Promotion playoff, Game 1: the series starts tonight. First to 2 plays in the NBA next season; the loser plays in the NBA G League.", GameSession.SeriesTipLine(At(0, 0), "Maine", "Boston"));
        Assert.EndsWith("Win tonight and Maine go up to the NBA; Boston have to win to stay alive.", GameSession.SeriesTipLine(At(1, 0), "Maine", "Boston"));
        Assert.EndsWith("Win tonight and Boston stay in the NBA; Maine have to win to stay alive.", GameSession.SeriesTipLine(At(0, 1), "Maine", "Boston"));
        Assert.EndsWith("Game 3 decides it: the winner plays in the NBA next season, the loser in the NBA G League.", GameSession.SeriesTipLine(At(1, 1), "Maine", "Boston"));
        Assert.EndsWith("A place in the NBA is on the line.", GameSession.SeriesSecondHalfLine(At(1, 1), "Maine", "Boston", 60, 41));
        Assert.Contains("Maine are five minutes from a place in the NBA.", GameSession.SeriesLateLine(At(1, 1), "Maine", "Boston", 90, 85));
        Assert.Equal(("Maine win the promotion playoff 2-1 and go up to the NBA; Boston go down to the NBA G League", "are going up"), GameSession.SeriesResultLine(At(1, 1), "Maine", "Boston", true));
        Assert.Equal(("Boston win the promotion playoff 2-1 and stay in the NBA; Maine stay in the NBA G League", "stay up"), GameSession.SeriesResultLine(At(1, 1), "Maine", "Boston", false));
        // The top-league club at home (Game 2) is the one that stays.
        var two = new GameSession.SeriesAtTip("Promotion playoff", 0, 1, 2, false, prize with { HomeFromBelow = false });
        Assert.Equal("are going up", GameSession.SeriesResultLine(two, "Boston", "Maine", false).Crown);
        Assert.Equal("The series is tied 1-1, first to 2", GameSession.SeriesResultLine(two, "Boston", "Maine", true).Line);
        // Any other series reads as before.
        Assert.Equal("Semifinals, Game 1: the series starts tonight. First to 4 takes the series.", GameSession.SeriesTipLine(new("Semifinals", 0, 0, 4, false), "Maine", "Boston"));
    }

    [Theory]
    [InlineData("WWWLLLL", "You led it 3-0.")]
    [InlineData("WWLWLLL", "You led it 3-1.")]
    [InlineData("LLLWWWW", "You were 3-0 down.")]
    [InlineData("LLWLWWW", "You were 3-1 down.")]
    [InlineData("WWLLWLL", "")]
    [InlineData("WWWW", "")]
    [InlineData("WWWLLLW", "")]
    [InlineData("LLLL", "")]
    [InlineData("LLLWL", "")]
    public void A_lead_thrown_away_is_named(string games, string line) => Assert.Equal(line, GameSession.SeriesTurn(games.Select(c => c == 'W'), 4));

    [Fact]
    public void A_near_miss_reads_as_one_and_a_round_nobody_played_isnt_claimed()
    {
        var p = GameSession.NewGame(31, 1, null);
        var comp = p.World[UsaPyramid.Tier2];
        var ctx = LeagueContext.Of(comp);
        Assert.Equal("won your division but lost the promotion playoff", Board.DescribeResult(SeasonGoal.SecondRound, ctx, wonDivision: true, goingUp: false));
        Assert.Equal("won your division and go up", Board.DescribeResult(SeasonGoal.SecondRound, ctx, wonDivision: true, goingUp: true));
        Assert.StartsWith("won your division and go up; reached the Finals", Board.DescribeResult(SeasonGoal.Finals, LeagueContext.Of(p.World[UsaPyramid.Tier4]), wonDivision: true, goingUp: true));
        // The critic's Maine: 36-14 against 36, first, beaten in the decider: "disappointed with the playoff exit", 68 → 62.
        var team = comp.Clubs[0]; team.Owner ??= new Owner();
        (string Body, double After) Review(SeasonGoal goal, string? note)
        {
            var job = new JobState { Confidence = 68, HiredSeason = 2025, Current = new Expectations { Season = 2026, TeamId = team.Id, League = UsaPyramid.Tier2, Goal = goal, TargetWins = 36, PromoteNote = note } };
            var (_, body, sacked) = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.SecondRound, 36, 14, new Dictionary<int, PlayerSeasonStats>(), new DateOnly(2027, 4, 20), 2026, wonDivision: true, goingUp: false);
            Assert.False(sacked);
            return (body, job.Confidence);
        }
        var now = Review(SeasonGoal.SecondRound, "win it and go up to the NBA");
        _out.WriteLine($"{now.Body} {now.After}");
        Assert.Contains("proud of the division title and sore about the promotion playoff", now.Body);
        Assert.InRange(now.After, 60, 68);
        Assert.True(now.After > Review(SeasonGoal.Title, null).After);
    }

    [Fact]
    public void No_tier_two_club_is_asked_for_a_title_that_first_place_rules_out()
    {
        foreach (ulong seed in new ulong[] { 31, 77 })
        {
            var p = GameSession.NewGame(seed, 1, null);
            var goals = p.World[UsaPyramid.Tier2].Clubs.Select(t => GameSession.FirstGoal(p.League, p.World, t).Goal).ToList();
            Assert.DoesNotContain(goals, g => g.Goal is SeasonGoal.Title or SeasonGoal.Finals);
            Assert.Contains(goals, g => g.PromotionGoal);
            // Tier 3's winners play their own playoffs too: theirs can still be the title.
            Assert.All(p.World[UsaPyramid.Tier3].Clubs, t => Assert.Null(GameSession.FirstGoal(p.League, p.World, t).Goal.PromoteNote));
        }
    }

    [Fact]
    public void An_older_log_still_shows_the_promotion()
    {
        var s = GameSession.NewGame(31, 1, null);
        var old = System.Text.Json.JsonSerializer.Deserialize<CoachLogSeason>("""{"Season":2025,"TeamId":1,"Team":"Yonkers","College":false,"League":"Premier Basketball League","Wins":40,"Losses":10,"Place":1,"Table":"T","Achieved":4,"Result":"won your division and go up; won the championship","Reputation":20}""")!;
        Assert.Null(old.UpTo);
        s.Coach.SeasonLog.Add(old);
        Assert.Contains(s.CoachHonours(), h => h.Text.EndsWith("Promoted from Premier Basketball League with Yonkers"));
    }

    [Fact]
    public void A_promotion_won_before_you_came_isnt_your_honour()
    {
        var p = GameSession.NewGame(31, 1, null);
        // The strongest clubs in turn, until one goes up (run 572: it was the strongest only, one season's luck).
        GameSession s = null!;
        foreach (int id in p.World[UsaPyramid.Tier4].Clubs.OrderByDescending(t => QuickSim.Strength(t)).ThenBy(t => t.Id).Take(6).Select(t => t.Id).ToList())
        {
            s = GameSession.NewGame(31, id, null);
            for (int i = 0; i < 260 && s.PromotedTo() == null; i++) s.AdvanceDay();
            if (s.PromotedTo() != null) break;
        }
        Assert.NotNull(s.PromotedTo());
        Assert.Contains(s.CoachHonours(), h => h.Text.Contains("Promoted to"));   // the night the division is won
        Assert.Contains(s.ProudMoments(), m => s.TitleWon(m) == $"we're going up to {s.PromotedTo()}");
        s.Job.HiredOn = s.Today;   // as if hired that night
        Assert.DoesNotContain(s.CoachHonours(), h => h.Text.Contains("Promoted"));
        for (int i = 0; i < 120 && !s.ReviewedThisSeason; i++) s.AdvanceDay();
        Assert.True(s.ReviewedThisSeason);
        _out.WriteLine($"{s.Coach.SeasonLog.LastOrDefault()?.Result} | {s.Coach.SeasonLog.LastOrDefault()?.UpTo ?? "null"}");
        Assert.DoesNotContain(s.CoachHonours(), h => h.Text.Contains("Promoted"));
    }

    [Theory]
    [InlineData("Latest: A.J. Green injured: High ankle sprain. Board news is worth reading.", "Latest: A.J. Green injured: High ankle sprain.")]
    [InlineData("Kelly Oubre Jr. is hurt. He is back soon.", "Kelly Oubre Jr. is hurt.")]
    [InlineData("They're in the NBA. Play on.", "They're in the NBA.")]
    public void Initials_dont_end_a_sentence(string text, string first) => Assert.Equal(first, HomeViewModel.FirstSentence(text));

    // ---- K101

    [Fact]
    public void A_star_fit_again_and_left_on_the_bench_is_named()
    {
        var s = GameSession.NewGame(31, 1, null);
        while (!s.MyGames().Any(g => g.Played)) s.AdvanceDay();
        var team = s.HumanTeam;
        var men = team.Roster.Where(p => p.PlaysFor(team, s.NextClubGame!.Date)).OrderByDescending(p => p.CurrentAbility).ToList();
        var star = men[0];
        var chart = team.DepthChart = new DepthChart { Starters = men.Skip(1).Take(5).Select(p => p.Id).ToList() };
        foreach (var p in men.Skip(1).Take(9)) chart.MinutesTargets[p.Id] = 26;
        List<GuideTask> Cards() => Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()).Where(t => t.Key.StartsWith("back-")).ToList();
        star.InjuryHistory.Clear();
        Assert.Empty(Cards());   // benched by choice: nobody asks
        star.InjuryHistory.Add(new Injury { Name = "Ankle sprain", Occurred = s.Today.AddDays(-20), ReturnDate = s.Today.AddDays(-2) });
        var card = Assert.Single(Cards());
        _out.WriteLine($"{card.Title}\n{card.Detail}");
        Assert.StartsWith($"{star.Name} is fit again", card.Title);
        Assert.Equal("Rotation", card.Page);
        chart.MinutesTargets[star.Id] = 30;   // a sixth man's minutes are a choice
        Assert.Empty(Cards());
        chart.MinutesTargets.Remove(star.Id);
        star.Injury = new Injury { Name = "Ankle sprain", Occurred = s.Today, ReturnDate = s.Today.AddDays(30) }; star.InjuryHistory.Add(star.Injury);
        Assert.Empty(Cards());   // still out
    }

    // ---- H852

    [Fact]
    public void Only_a_man_youd_know_reaches_the_digest()
    {
        var p = GameSession.NewGame(31, 1, null);
        var mine = p.World[UsaPyramid.Tier3].Clubs[0];
        var s = GameSession.NewGame(31, mine.Id, null);
        Milestone Of(int club, int at, int man = 1) => new() { Date = s.Today, PlayerId = man, PlayerName = "A Man", TeamId = club, Stat = "points", Threshold = at };
        int rival = s.World[UsaPyramid.Tier3].Clubs[1].Id, stranger = s.World[UsaPyramid.Tier5].Clubs[1].Id;
        Assert.True(s.WorthTelling(Of(rival, 5_000)));
        Assert.False(s.WorthTelling(Of(rival, 1_000)));
        Assert.False(s.WorthTelling(Of(stranger, 5_000)));
        s.Coach.SeasonLog.Add(new CoachLogSeason(2025, 1, "Old Club", false, "L", 1, 1, 1, "T", SeasonGoal.Develop, "", 10, true, new List<int> { 77 }));
        Assert.True(s.WorthTelling(Of(stranger, 5_000, man: 77)));
        // One a week, and a mark left out doesn't hold back the next.
        var book = s.LowerCareers.Milestones; book.Clear();
        for (int d = 0; d <= 20; d += 5) book.Add(new() { Date = s.Today.AddDays(d), PlayerId = 100 + d, PlayerName = "A Man", TeamId = rival, Stat = "points", Threshold = 5_000 });
        Assert.Equal(new[] { true, false, true, false, true }, book.Select(s.WeeksPick));
        Assert.False(GameSession.NewGame(31, 1, null).WorthTelling(Of(rival, 5_000)));   // an NBA coach: none of his
    }
}
