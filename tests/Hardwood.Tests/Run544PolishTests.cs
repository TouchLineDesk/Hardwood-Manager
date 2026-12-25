using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Engine;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 544, a polish run on hunt 109's findings.</summary>
[Collection(SharedUiState.Name)]
public class Run544PolishTests
{
    private readonly ITestOutputHelper _out;
    public Run544PolishTests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static void Settle(Window w) { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static void Shot(Window w, string name)
    {
        if (Dir is not { } dir) return;
        Directory.CreateDirectory(dir); Settle(w); w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run544-{name}.png"));
    }

    private static void WithWindow(GameSession s, Action<MainWindow, MainViewModel> body)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show(); vm.AttachSession(s);
            body(window, vm);
        }
        finally
        {
            window?.Close();
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }

    private static readonly (double Width, double Scale)[] Sizes = { (1480, 1.0), (1280, 1.0), (1280, 1.3) };

    // ---- H805: the score reads on every club's own colour

    [Fact]
    public void Every_club_in_the_world_can_read_its_own_score()
    {
        var (nba, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var clubs = nba.Teams.Concat(world.Competitions.SelectMany(c => c.Clubs)).Concat(world.College!.Programs).DistinctBy(t => t.Id).ToList();
        Assert.True(clubs.Count > 600, $"{clubs.Count}");
        foreach (var t in clubs)
        {
            double c = ThemeService.Contrast(LiveGameViewModel.BugInkOn(t.PrimaryColor), Avalonia.Media.Color.Parse(t.PrimaryColor));
            Assert.True(c >= 3, $"{t.FullName}: {c:0.0} on {t.PrimaryColor}");
        }
        _out.WriteLine($"{clubs.Count} clubs; {clubs.Count(t => LiveGameViewModel.BugInkOn(t.PrimaryColor) != Avalonia.Media.Colors.White)} print dark");
    }

    // ---- H685: the columnists' words

    [Fact]
    public void No_columnist_says_the_same_thing_two_years_running()
    {
        var team = new Team { Id = 7, City = "Boston", Name = "Celtics", Abbreviation = "BOS", Conference = Conference.East, Division = "Atlantic" };
        var cast = MediaCast.CastFor(team, false).Concat(MediaCast.CastFor(team, true)).DistinctBy(w => w.Key).ToList();
        Assert.Equal(4, cast.Count);
        static string Quote(string line) => line[line.IndexOf('"')..];
        foreach (var w in cast)
            for (int pick = 1; pick <= 15; pick++)
            {
                for (int y = 2026; y < 2034; y++)
                    Assert.NotEqual(Quote(MediaCast.PreseasonLine(w, pick, 15, "Boston Celtics", "East", y)), Quote(MediaCast.PreseasonLine(w, pick, 15, "Boston Celtics", "East", y + 1)));
                for (int finish = 1; finish <= 15; finish++)
                    for (int y = 2026; y < 2034; y++)
                    {
                        string q = Quote(MediaCast.VerdictLine(w, pick, finish, "Boston Celtics", "East", 15, true, y));
                        Assert.NotEqual(q, Quote(MediaCast.VerdictLine(w, pick, finish, "Boston Celtics", "East", 15, true, y + 1)));
                        // "Exactly", "to the place", "on the nose": only when he was.
                        if (pick != finish) Assert.DoesNotMatch("[Ee]xactly|to the place|on the nose|word for word|Just what|No error|Told you so|landed on|Right where", q);
                    }
            }
    }

    // ---- H806: the AD's next goal

    [Fact]
    public void A_season_short_of_progress_is_not_followed_by_a_harder_goal()
    {
        var league = new Hardwood.Core.Generation.WorldGenerator(new Hardwood.Core.Rng(3)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        Board.EnsureOwnersAndCoaches(league, 3);
        var ctx = new LeagueContext("College basketball", league.Teams, 31, 68, false, null, -10, 0, true);
        int harder = 0;
        foreach (var t in league.Teams)
        {
            Expectations Next(int wins, bool? met) => Board.NextExpectations(ctx, t, 2027, new Expectations
            {
                Season = 2026, TeamId = t.Id, League = "college", Goal = SeasonGoal.Develop, TargetWins = 16, Wins = wins, Achieved = SeasonGoal.Develop, Met = met,
            }, "college", 0, 0);
            Assert.Equal(SeasonGoal.Develop, Next(14, false).Goal);
            Assert.Equal(SeasonGoal.Develop, Next(15, true).Goal);   // one short of the number he named
            Assert.DoesNotContain(Demand.MakePlayoffs, Next(14, false).Demands);
            Assert.True(Next(14, false).TargetWins <= 16 && Next(15, true).TargetWins <= 16, "no more wins than the target just missed");
            if (Next(18, true).Goal > SeasonGoal.Develop) harder++;   // progress made: the goal may rise, as before
        }
        Assert.True(harder > 0);
    }

    // ---- H807: the season's welcome to a coach without a club

    [Fact]
    public void Out_of_work_the_welcome_speaks_of_no_game_and_no_rotation()
    {
        foreach (bool out_ in new[] { true, false })
        {
            var s = GameSession.NewGame(31, 5, savePath: null, outOfWork: out_);
            string body = s.SeasonWelcomeBody(new SeasonSummary { Season = 2025, ChampionTeamId = 5, RunnerUpTeamId = 6 });
            _out.WriteLine(body);
            Assert.Equal(!out_, body.Contains("Your first game is on") && body.Contains("rotation"));
            Assert.Equal(out_, body.Contains("open jobs are on the Board page"));
        }
    }

    // ---- H803: one verdict for the coach hired in mid-season

    [Fact]
    public void A_mid_season_hire_short_of_the_pace_reads_one_verdict()
    {
        var league = new Hardwood.Core.Generation.WorldGenerator(new Hardwood.Core.Rng(3)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        Board.EnsureOwnersAndCoaches(league, 3);
        var ctx = new LeagueContext("LKL", league.Teams, 36, 8, false, null, -10, 0);
        string Review(int hiredW, int hiredL)
        {
            var job = new JobState { Current = new Expectations { Season = 2026, Goal = SeasonGoal.Develop, TargetWins = 15 }, Confidence = 70, HiredSeason = 2026, HiredWins = hiredW, HiredLosses = hiredL };
            var (_, body, _) = Board.SeasonReview(job, new Coach(), ctx, league.Teams[0], SeasonGoal.Develop, hiredW + 9, hiredL + 14, new Dictionary<int, PlayerSeasonStats>(), new DateOnly(2027, 5, 20), 2026);
            _out.WriteLine(body); return body;
        }
        string better = Review(3, 10);
        Assert.Contains("is content: your 9-14 fell behind the target's pace (10-13), but it is better than the 3-10 you took over.", better);
        Assert.DoesNotContain("the goal was met, and", better);
        Assert.DoesNotContain("better than", Review(7, 6));
        var up = new JobState { Current = new Expectations { Season = 2026, Goal = SeasonGoal.Develop, Survive = true, TargetWins = 15 }, Confidence = 70, HiredSeason = 2026, HiredWins = 3, HiredLosses = 10 };
        Assert.Contains("the goal was met", Board.SeasonReview(up, new Coach(), ctx, league.Teams[0], SeasonGoal.Develop, 12, 24, new Dictionary<int, PlayerSeasonStats>(), new DateOnly(2027, 5, 20), 2026).body);
    }

    // ---- H795: the release clause caps what a club asks

    [Fact]
    public void No_club_asks_for_more_than_his_release_clause()
    {
        var s = GameSession.NewGame(108, 5, null);
        int capped = 0, countered = 0;
        foreach (var club in s.World.Competitions.SelectMany(c => c.Clubs).Concat(s.League.Teams).DistinctBy(t => t.Id))
            foreach (var p in club.Roster.Where(p => p.Contract is { Buyout: > 0 }))
            {
                long clause = p.Contract!.Buyout;
                var reply = Hardwood.Core.Season.TransferMarket.Answer(p, club, clause - 10_000, s.Today, s.ScaleOf(club), s.League.Finance);
                if (reply.Answer != Hardwood.Core.Season.BidAnswer.Countered) continue;
                countered++;
                Assert.True(reply.Fee <= clause, $"{p.Name}: {reply.Fee} over {clause}");
                if (reply.Fee == clause) { capped++; Assert.Contains("release clause", reply.Text); Assert.Equal(Hardwood.Core.Season.BidAnswer.Accepted, Hardwood.Core.Season.TransferMarket.Answer(p, club, reply.Fee, s.Today, s.ScaleOf(club), s.League.Finance).Answer); }
            }
        _out.WriteLine($"{countered} counters, {capped} at the clause");
        Assert.True(capped > 20);
    }

    // ---- H792: medals are honours, and the national job is a job

    [AvaloniaFact]
    public void Medals_with_a_nation_are_on_the_profile()
    {
        var s = GameSession.NewGame(2026, 5, null);
        var h = s.World.International; var job = h.Coaching;
        job.Code = "USA"; job.Name = "USA"; job.Since = new DateOnly(2026, 10, 20);
        job.Past.Add(new Hardwood.Core.International.NationalSpell("LTU", "Lithuania", new DateOnly(2024, 10, 20), new DateOnly(2026, 9, 1)));
        var teams = new List<Hardwood.Core.International.CupTeam>();
        h.WorldCups.Add(new() { Year = 2027, Gold = "USA", Silver = "FRA", Bronze = "LTU" });
        h.Continentals.Add(new() { Year = 2025, Name = "FIBA EuroBasket 2025", Kind = "Continental", Gold = "GER", Silver = "FRA", Bronze = "LTU" });
        Assert.DoesNotContain(s.CoachHonours(), x => x.Text.Contains("medal"));   // nobody judged you on them yet
        job.Verdicts.Add("EuroBasket 2025: bronze, seeded 5th of 24 · delighted");
        job.Verdicts.Add("World Cup 2027: gold, seeded 1st of 32 · satisfied");
        var medals = s.CoachHonours().Where(x => x.Text.Contains("medal")).Select(x => x.Text).ToList();
        Assert.Equal(new[] { "2026-27 · World Cup 2027 gold medal with USA", "2024-25 · EuroBasket 2025 bronze medal with LTU" }, medals);
        WithWindow(s, (w, vm) =>
        {
            vm.Navigate("Profile"); Settle(w);
            var page = (ProfileViewModel)vm.CurrentPage!;
            Assert.Contains(page.HonourRows, r => r.Label == "World Cup 2027 gold medal" && r.Icon == "Trophy");
            Assert.Contains(page.JobRows, r => r.Title == "USA national team · since Oct 2026");
            Assert.Contains(page.JobRows, r => r.Title.StartsWith("Lithuania national team · Oct 2024 to Sep 2026"));
            foreach (var (width, scale) in Sizes) { w.ApplyScale(scale); w.Width = width; Settle(w); Assert.Empty(LayoutCheck.Scan(w)); Shot(w, $"profile-{width}-{scale * 100:0}"); }
        });
    }

    // ---- H812, H810: Schedule's header and the trail's tile

    [AvaloniaFact]
    public void Schedules_tabs_go_under_the_title_on_a_narrow_page()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(9, 2026, GameSession.DefaultFullSim);
        var me = world.College!.Programs.First(t => t.FullName.StartsWith("Wichita State"));
        var s = GameSession.NewGame(9, me.Id, null);
        WithWindow(s, (w, vm) =>
        {
            foreach (var (width, scale) in Sizes)
            {
                w.ApplyScale(scale); w.Width = width; w.Height = width > 1400 ? 900 : 800;
                vm.Navigate("Schedule & Results"); Settle(w);
                if (vm.CurrentPage is not ScheduleViewModel) { ((dynamic)vm.CurrentPage!).ToString(); foreach (var tab in ViewTab.Schedule(vm, year: true)) if (tab.Label.Contains("Games")) tab.Go.Execute(null); Settle(w); }
                Assert.IsType<ScheduleViewModel>(vm.CurrentPage);
                Shot(w, $"schedule-{width}-{scale * 100:0}");
                Assert.Empty(LayoutCheck.Scan(w));
                var view = w.GetVisualDescendants().OfType<ScheduleView>().Single(v => v.IsEffectivelyVisible);
                var text = view.FindControl<Control>("HeadText")!;
                Assert.True(text.Bounds.Width >= Math.Min(ScheduleView.HeadNeed, view.FindControl<Control>("Head")!.Bounds.Width) - 1, $"{width}/{scale}: the title has {text.Bounds.Width:0} px");
            }
        });
        var tile = new RecruitTile("NEXT ON THE TRAIL", "Commitments open", Avalonia.Media.Brushes.White, "", Avalonia.Media.Brushes.White, "");
        Assert.True(tile.ValueSize < 18); Assert.Equal(18, (tile with { Value = "No. 12" }).ValueSize);
    }

    // ---- The live game: H805, H808, H809, H811

    [AvaloniaFact]
    public void The_live_game_at_home_in_silver()
    {
        var s = GameSession.NewGame(2026, 5, null);
        WithWindow(s, (w, vm) =>
        {
            var us = s.League.Teams.First(t => t.Abbreviation == "SAS"); var them = s.League.Teams.First(t => t.Abbreviation == "LAC");
            var game = new GameSimulator().StartLive(us, them, s.League.Rules, 314, s.Today);
            var page = new LiveGameViewModel(vm, game, new()) { PauseAtBreaks = false };
            vm.InLiveGame = true; vm.CurrentPage = page; Settle(w);
            page.SkipBoardsCommand.Execute(null);
            while (game.Result.Elapsed < 500) page.Play(0.1);
            var view = w.GetVisualDescendants().OfType<LiveGameView>().Single(v => v.IsEffectivelyVisible);
            var court = view.FindControl<MatchCourt>("Match")!;
            var px = new Dictionary<(double, double, string), double>();
            foreach (var (width, scale) in Sizes)
            {
                w.ApplyScale(scale); w.Width = width; w.Height = width > 1400 ? 900 : 800; Settle(w); Settle(w);
                foreach (var v in new[] { "start", "court", "coach", "tv" })
                {
                    page.SetView(v == "start" ? "court" : v); if (v == "start") page.Fold("panel"); Settle(w);
                    page.ShowPop(new BugPop(BugPopKind.Three, true, "THREE", "GILGEOUS-ALEXANDER", "1 of 1 from deep tonight · 7 points"), DateTime.UtcNow.AddSeconds(60));
                    Settle(w);
                    var pop = view.FindControl<Border>("BugPopCard")!;
                    Assert.True(pop.IsEffectivelyVisible);
                    Rect In(Control c) => new Rect(c.Bounds.Size).TransformToAABB(c.TransformToVisual(w)!.Value);
                    Assert.False(In(pop).Intersects(In(court)), $"{width}/{scale} {v}: the pop-up lies on the court");
                    Assert.False(In(pop).Intersects(In(view.FindControl<Control>("ScoreButtons")!)), $"{width}/{scale} {v}: the pop-up lies on the buttons");
                    Assert.True(ThemeService.Contrast(((Avalonia.Media.ISolidColorBrush)page.PopKickerInk).Color, ((Avalonia.Media.ISolidColorBrush)page.PopFill).Color) >= 3);
                    var bad = LayoutCheck.Scan(w); Assert.True(bad.Count == 0, $"{width}/{scale} {v}: {string.Join("\n", bad)}");
                    var (sc, _) = MatchCourt.Fit(court.Bounds.Size, court.Reserve);
                    _out.WriteLine($"{width}/{scale} {v}: {sc:0.00} px a foot, court {court.Bounds.Size}, reserve {court.Reserve}, bar {view.FindControl<Control>("ScoreBar")!.Bounds.Height}, dock {view.FindControl<Control>("ControlsDock")!.Bounds.Height}");
                    px[(width, scale, v)] = sc;
                    Shot(w, $"live-{width}-{scale * 100:0}-{v}");
                }
                // H808: Full court is a bigger court than the one beside the panel, at every size.
                Assert.True(px[(width, scale, "court")] > px[(width, scale, "start")] * 1.04, $"{width}/{scale}: {px[(width, scale, "court")]:0.00} against {px[(width, scale, "start")]:0.00}");
            }
            // H811: a shout is written down at the clock on screen, not the engine's, a trip ahead.
            page.SetView("coach"); int ahead = 0;
            for (int i = 0; i < 12; i++)
            {
                for (int k = 0; k < 40; k++) page.Play(0.1);
                if (page.Script == null) continue;
                var row = page.ShoutRows.First(r => r.Info.Shout == Shout.PushPace);
                page.ShoutWaitOverForTest();   // run 545
                row.Toggle.Execute(row.Key);
                Assert.StartsWith($"Q{game.Period} {page.BarClock}  >> ", page.Log[0]);
                if (page.BarClock != game.ClockText) ahead++;
            }
            Assert.True(ahead > 5);
        });
    }
}
