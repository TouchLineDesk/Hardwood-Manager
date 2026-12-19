using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Core.Guide;
using Hardwood.Core.Jobs;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Polish486;

/// <summary>
/// Run 486 (polish): a club certain to go down. H653: the Board's Season goal card has a short headline with the goal as body
/// text and names the relegation; H654: Board and Home don't read "all clear" between the settled relegation and the review.
/// Also H668 (History's WENT UP/DOWN facts wrap) by the layout check at 1280/130%.
/// </summary>
[Collection(SharedUiState.Name)]
public class RelegatedBoardTests
{
    private readonly ITestOutputHelper _out;
    public RelegatedBoardTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void A_goal_headline_is_a_few_words()
    {
        var ctx = new LeagueContext("Test", Array.Empty<Hardwood.Core.Model.Team>(), 50, 4, false, null, 0, PyramidLevel: 4);
        Assert.Equal("Stay up", Board.GoalHeadline(new Expectations { Survive = true, SurviveNote = "finish above last in the Mojave division" }, ctx));
        Assert.Equal("Go straight back up", Board.GoalHeadline(new Expectations { Goal = SeasonGoal.SecondRound, PromoteNote = "win the Atlantic division and go straight back up" }, ctx));
        Assert.Equal("Push for promotion", Board.GoalHeadline(new Expectations { Goal = SeasonGoal.Playoffs, PromoteNote = "finish in the National Road division's top two and push for promotion" }, ctx));
        Assert.Equal("Make the playoffs", Board.GoalHeadline(new Expectations { Goal = SeasonGoal.Playoffs }, new LeagueContext("Test", Array.Empty<Hardwood.Core.Model.Team>(), 82, 16, true, null, 0)));
    }

    [AvaloniaFact]
    public void A_club_certain_to_go_down_hears_it_on_Board_and_Home_before_the_review()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run486-{Guid.NewGuid():N}.save");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false, StudioShow = false });
        MainWindow? window = null;
        var problems = new List<string>();
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "2026";
            var probe = GameSession.NewGame(2026, humanTeamId: 1, savePath: null);
            var tier = probe.World.Competitions.First(c => c.Key == UsaPyramid.Tier4);
            start.PlayLeague = start.PlayLeagues.First(l => l.Contains(tier.Profile.Name));
            start.SelectedTeam = start.Teams.First(t => t.Team.Id == tier.Clubs.OrderBy(x => x.Id).ElementAt(5).Id);
            start.NewGame();
            var s = vm.Session!;
            var c = s.HumanLeague!;
            var me = s.HumanTeam;
            // Script the season (as Run339's H405 test): your club loses every game, the rest of the division wins outside it.
            var div = UsaPyramid.Divisions(c.Key, c.Clubs).First(d => d.Teams.Contains(me)).Teams.Select(t => t.Id).ToHashSet();
            foreach (var f in c.Season.Fixtures.Where(f => f.Stage == CompetitionSeason.RegularSeason && (div.Contains(f.HomeId) || div.Contains(f.AwayId))))
            {
                bool homeWins = f.AwayId == me.Id || (f.HomeId != me.Id && div.Contains(f.HomeId) && !div.Contains(f.AwayId));
                if (!div.Contains(f.HomeId) && div.Contains(f.AwayId) && f.AwayId != me.Id) homeWins = false;
                (f.HomePts, f.AwayPts) = homeWins ? (90, 80) : (80, 90);
            }
            Assert.Null(s.RelegatedTo());
            for (int i = 0; i < 300 && UsaPyramid.DivisionFate(c, me, s.Today) != UsaPyramid.Fate.Down; i++)
            {
                foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
                // Review: last in the division with games still to play isn't relegated yet.
                Assert.Null(s.RelegatedTo());
                s.AdvanceDay();
            }
            foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
            var down = s.RelegatedTo();
            _out.WriteLine($"{s.Today}: {me.FullName} relegated to {down}; confidence {s.Job.Confidence:0}; reviewed {s.Job.Current?.Achieved != null}");
            Assert.NotNull(down);
            Assert.StartsWith("the ", down);
            Assert.Null(s.Job.Current!.Achieved);

            // H654: the assistant names it (or the board's patience, when confidence is already low), so Home isn't "all clear".
            var tasks = Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()).ToList();
            foreach (var t in tasks) _out.WriteLine($"   {t.Priority} {t.Key} {t.Title}");
            Assert.Contains(tasks, t => t.NeedsYou && (t.Key.StartsWith("relegated-") || t.Key.StartsWith("board-")));
            // A board still at Stable confidence (Noblesville's 52 in hunt 89): the relegation itself is the item.
            s.Job.Confidence = 52;
            var stable = Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()).ToList();
            Assert.Contains(stable, t => t.NeedsYou && t.Key == $"relegated-{s.League.Season}" && t.Detail.Contains(down!));

            vm.AfterTick();
            vm.Navigate("Home");
            var home = (HomeViewModel)vm.CurrentPage!;
            _out.WriteLine($"Home: {home.HomeHeadline}");
            Assert.NotEqual("All clear. Ready to play on.", home.HomeHeadline);
            Check("home");

            vm.Navigate("Board");
            var board = (BoardViewModel)vm.CurrentPage!;
            _out.WriteLine($"Board: {board.GoalTitle} | {board.GoalDetail} | {board.BoardLine}");
            foreach (var t in board.BoardTiles) _out.WriteLine($"   {t.Key}: {t.Value} · {t.Sub}");
            // H653: a short headline; the whole goal is body text; the result names the relegation.
            Assert.True(board.GoalTitle.Length <= 40, board.GoalTitle);
            Assert.StartsWith("Relegated to the ", board.BoardLine);
            Assert.DoesNotContain("needs nothing from you", board.BoardLine);
            Assert.Contains(board.BoardTiles, t => t.Key == "SEASON GOAL" && t.Sub.StartsWith("Relegated to the "));
            Check("board");
            Assert.Empty(problems);
        }
        finally
        {
            UiScale.Set(1.0);
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }

        void Check(string name)
        {
            foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.3) })
            {
                window!.Width = w; window.Height = w == 1480 ? 900 : 800;
                UiScale.Set(scale);
                for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
                foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{name} {w} | {p}");
                if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } shots)
                {
                    Directory.CreateDirectory(shots);
                    using var frame = window.CaptureRenderedFrame();
                    frame?.Save(Path.Combine(shots, $"run486-{name}-{w}.png"));
                }
            }
            UiScale.Set(1.0); window!.Width = 1480; window.Height = 900;
            foreach (var p in problems) _out.WriteLine(p);
        }
    }
}
