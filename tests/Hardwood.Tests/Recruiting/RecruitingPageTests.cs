using System.IO.Compression;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 345 (queue item 4 of `danny-build-the-mockups-first-dec5`; mock-up `danny-recruiting-mockup-dec5`): the college
/// coach's Recruiting page, its own sidebar entry: six tiles, the board with filter pills, the picked prospect on the right
/// (standing, his schools, what he weighs, when he decides) and actions greyed with their reason.
/// </summary>
[Collection(SharedUiState.Name)]
public class RecruitingPageTests
{
    private readonly ITestOutputHelper _out;
    public RecruitingPageTests(ITestOutputHelper output) => _out = output;

    [AvaloniaFact]
    public void A_college_coach_recruits_from_one_screen_as_drawn()
    {
        var path = Fixture();
        Run(window =>
        {
            var vm = (MainViewModel)window.DataContext!;
            var s = GameSession.Load(path);
            vm.AttachSession(s);
            Settle(window);
            var nav = vm.Nav.First(n => n.Name == "Recruiting");
            Assert.True(nav.IsVisible);
            nav.Command!.Execute(null); Settle(window);
            var rp = Assert.IsType<RecruitingViewModel>(vm.CurrentPage);
            Assert.True(nav.IsActive);
            Assert.True(rp.IsOpen);
            Assert.StartsWith("Recruiting · Class of ", rp.Heading);
            Assert.Equal(new[] { "COACH HOURS", "SCHOLARSHIPS", "OFFERS OUT", "COMMITTED", "CLASS RANK", "NEXT ON THE TRAIL" }, rp.Tiles.Select(t => t.Key));
            Assert.Equal($"{s.TrailHoursLeft} / {CollegeWorld.WeeklyHours}", rp.Tiles[0].Value);
            Assert.Equal(RecruitingViewModel.Views, rp.Filters.Select(f => f.Label));
            _out.WriteLine($"{rp.Heading} | {rp.Headline} | " + string.Join(" · ", rp.Tiles.Select(t => $"{t.Key} {t.Value} ({t.Sub})")));

            // Best fits: a board with chips and crests; the first prospect is shown on the right.
            rp.Filters.First(f => f.Label == "Best fits").Go.Execute(null); Settle(window);
            Assert.Equal("Best fits", rp.View);
            Assert.NotEmpty(rp.Board);
            Assert.All(rp.Board, r => Assert.False(string.IsNullOrEmpty(r.Chip)));
            Assert.All(rp.Board.Where(r => s.TrailWorld!.RecruitOf(r.Player)!.CommittedTo == null), r => Assert.InRange(r.TopThree.Count, 0, 3));
            var row = rp.Board.First(r => s.TrailWorld!.RecruitOf(r.Player)!.CommittedTo == null);
            row.Pick.Execute(null); Settle(window);
            Assert.Same(row.Player, rp.Picked);
            Assert.Same(vm.CurrentPage, rp);   // the page stays
            Assert.True(rp.Board.First(r => r.Player == row.Player).Selected);
            Assert.NotEmpty(rp.Schools);
            Assert.Contains(rp.Schools, x => x.Team == s.HumanTeam);
            Assert.Equal(new[] { "Offer a scholarship", "Call him", "Home visit", "Official visit" }.Length, rp.Actions.Count(a => !a.Label.StartsWith("Visit at")));
            Assert.False(string.IsNullOrEmpty(rp.When));
            Assert.InRange(rp.LineToday, 0, 1);
            _out.WriteLine($"{row.Name}: {rp.CurPlace} | {rp.CurChance} | {rp.When} | " + string.Join(", ", rp.Weighs.Select(w => $"{w.Factor} {w.Tag}")));

            // The board's place agrees with the outlook's.
            var c = s.TrailWorld!; var rec = c.RecruitOf(row.Player)!;
            Assert.Equal(c.Outlook(s.HumanTeam, row.Player, rec, s.Today).MyPlace, c.Standing(s.HumanTeam, row.Player, rec).Place);

            Shots(window, "college-recruiting");

            // A call: interest moves, the log says so, and the button is greyed "Once a week" until Monday.
            var call = rp.Actions.First(a => a.Label == "Call him");
            if (call.Enabled)
            {
                int hours = s.TrailHoursLeft;
                double before = CollegeWorld.InterestIn(rec, s.HumanTeam);
                call.Go.Execute(null); Settle(window);
                Assert.True(CollegeWorld.InterestIn(rec, s.HumanTeam) > before);
                Assert.Equal(hours - CollegeWorld.CallHours, s.TrailHoursLeft);
                Assert.Contains("Call: interest", rp.Log[0]);
                var again = rp.Actions.First(a => a.Label.StartsWith("Called"));
                Assert.False(again.Enabled);
                Assert.Equal("Once a week", again.Reason);
                Assert.False(again.Go.CanExecute(null));
                Assert.Equal($"{s.TrailHoursLeft} / {CollegeWorld.WeeklyHours}", rp.Tiles[0].Value);
                // The board row now carries him at his new interest.
                Assert.Equal(CollegeWorld.InterestIn(rec, s.HumanTeam), rp.Board.First(r => r.Player == row.Player).Interest, 3);
            }
            Shots(window, "college-recruiting-called");

            // My board: he's on it now (a call puts him on your board).
            rp.Filters.First(f => f.Label == "My board").Go.Execute(null); Settle(window);
            Assert.Contains(rp.Board, r => r.Player == row.Player);

            // K75 B (run 439): an official visit hosted at one of the next home games (the result and the crowd count).
            rp.Filters.First(f => f.Label == "Best fits").Go.Execute(null); Settle(window);
            RecruitActionButton? visit = null;
            foreach (var b in rp.Board.Where(r => c.RecruitOf(r.Player)!.CommittedTo == null).ToList())
            {
                b.Pick.Execute(null); Settle(window);
                if ((visit = rp.Actions.FirstOrDefault(a => a.Label.StartsWith("Visit at") && a.Enabled)) != null) break;
            }
            Assert.NotNull(visit);
            Assert.InRange(rp.Actions.Count(a => a.Label.StartsWith("Visit at")), 1, CollegeWorld.VisitGamesShown);
            _out.WriteLine(string.Join(" | ", rp.Actions.Select(a => $"{a.Label}: {a.Effect} ({a.Cost})")));
            window.FindControl<Border>("RecruitActions")?.BringIntoView(); Settle(window);
            Shots(window, "college-recruiting-visit-games");
            var vrec = c.RecruitOf(rp.Picked!)!;
            visit!.Go.Execute(null); Settle(window);
            Assert.NotNull(vrec.VisitGame);
            Assert.Contains("will take his official visit", rp.Reply);
            Assert.Contains(rp.Actions, a => a.Label.StartsWith("Visit booked"));
            Assert.DoesNotContain(rp.Actions, a => a.Label.StartsWith("Visit at"));
            _out.WriteLine(rp.Reply);
            Shots(window, "college-recruiting-visit-booked");
        });
    }

    [AvaloniaFact]
    public void A_college_coachs_Program_page_takes_the_Boards_place_as_drawn()
    {
        var path = Fixture();
        Run(window =>
        {
            var vm = (MainViewModel)window.DataContext!;
            var s = GameSession.Load(path);
            vm.AttachSession(s);
            Settle(window);
            Assert.False(vm.Nav.First(n => n.Name == "Board").IsVisible);
            var nav = vm.Nav.First(n => n.Name == "Program");
            Assert.True(nav.IsVisible);
            vm.GoBoardCommand.Execute(null); Settle(window);   // the top bar's AD chip opens Program
            var pg = Assert.IsType<ProgramViewModel>(vm.CurrentPage);
            Assert.True(nav.IsActive);
            Assert.True(pg.IsOpen);
            Assert.StartsWith("Your AD: ", pg.Headline);
            Assert.Equal(s.Job.Confidence, pg.Approval, 3);
            Assert.Equal(new[] { "PRESTIGE", "BOOSTERS", "BOOSTER FUND", "ACADEMICS" }, pg.Tiles.Select(t => t.Key));
            var c = s.World.College!;
            Assert.Equal(CollegeWorld.PrestigeLetter(c.Prestige[s.HumanTeam.Id]), pg.Tiles[0].Value);
            Assert.Equal(Hardwood.Core.College.ProgramBuilding.Money(s.MyProgramBooks.Fund), pg.Tiles[2].Value);
            Assert.Equal(3, pg.Facilities.Count);
            Assert.All(pg.Facilities, f => Assert.Equal(f.Enabled, f.Reason.Length == 0));
            Assert.All(pg.Facilities, f => Assert.Equal(f.Enabled, f.Build.CanExecute(null)));
            Assert.NotEmpty(pg.Goals);
            Assert.Contains(pg.Goals[0].Tag, new[] { "ON COURSE", "AT RISK", "TOO EARLY", "MET", "MISSED" });
            Assert.Equal(s.AcademicRoster().Count, pg.Students.Count);
            Assert.All(pg.Students, x => Assert.Equal(x.Enabled, x.Toggle.CanExecute(null)));
            _out.WriteLine($"{pg.Headline} | {pg.ApprovalWord} {pg.ApprovalNumber} | " + string.Join(" · ", pg.Tiles.Select(t => $"{t.Key} {t.Value} ({t.Sub})"))
                + " | " + string.Join(" / ", pg.Goals.Select(g => $"{g.Label} {g.Tag}")) + " | " + string.Join(", ", pg.Facilities.Select(f => $"{f.Name} {f.Button} {f.Cost}")));
            pg.ToggleHowCommand.Execute(null); Settle(window);
            Assert.True(pg.ShowHow);
            Assert.Equal(5, pg.Chains.Count);
            Shots(window, "college-program");
            foreach (var n in new[] { "ProgramGoals", "ProgramPrestige", "ProgramFacilities", "ProgramAcademics" })
            {
                var b = window.GetVisualDescendants().OfType<Control>().FirstOrDefault(x => x.Name == n);
                _out.WriteLine($"{n}: {(b == null ? "missing" : $"{b.Bounds} visible {b.IsEffectivelyVisible}")}");
            }
            var sv = window.GetVisualDescendants().OfType<ScrollViewer>().First(x => x.Name == "ProgramScroll");
            sv.Offset = new Avalonia.Vector(0, 520); Settle(window);
            Shots(window, "college-program-lower");

            // Build what the fund affords: the fund drops by the cost and the button says so.
            if (pg.Facilities.FirstOrDefault(f => f.Enabled) is { } can)
            {
                long before = s.MyProgramBooks.Fund;
                can.Build.Execute(null); Settle(window);
                Assert.True(s.MyProgramBooks.Fund < before);
                Assert.False(string.IsNullOrEmpty(pg.Reply));
            }
            // A study-hall toggle on a flagged player puts him in, and costs a recruiting hour.
            if (pg.Students.FirstOrDefault(x => x.Enabled && x.Button.StartsWith("Study hall")) is { } flagged)
            {
                flagged.Toggle.Execute(null); Settle(window);
                Assert.Contains(pg.Students, x => x.Player == flagged.Player && x.Button.StartsWith("✓"));
            }

            // Jobs & schedule: the Board page, one press away.
            pg.OpenBoardCommand.Execute(null); Settle(window);
            Assert.IsType<BoardViewModel>(vm.CurrentPage);
        });
    }

    [Fact]
    public void The_decision_line_runs_the_weekly_commitment_chance_forward()
    {
        var five = new Recruit { ClassOf = 2027, Stars = 5 };
        var three = new Recruit { ClassOf = 2027, Stars = 3 };
        var two = new Recruit { ClassOf = 2027, Stars = 1 };
        // A five-star in September: likely gone by the end of the early period (17.5% a week inside it).
        var by5 = CollegeWorld.LikelyDecisionBy(five, new DateOnly(2026, 9, 2));
        Assert.NotNull(by5);
        Assert.True(by5 <= CollegeWorld.EarlySigningEnd(2027), $"{by5}");
        // Lower stars wait longer: a three-star later than a five-star.
        var by3 = CollegeWorld.LikelyDecisionBy(three, new DateOnly(2026, 9, 2));
        Assert.True(by3 == null || by3 > by5);
        // In March everyone hurries (22% a week): within the month.
        var spring = CollegeWorld.LikelyDecisionBy(two, new DateOnly(2027, 3, 1));
        Assert.NotNull(spring);
        Assert.True(spring!.Value.Month == 3, $"{spring}");
        Assert.Equal(0.22, CollegeWorld.WeeklyCommitChance(two, new DateOnly(2027, 3, 1)), 6);
        Assert.Equal((0.01 + 0.008 * 5 + 0.02) * 2.5, CollegeWorld.WeeklyCommitChance(five, new DateOnly(2026, 11, 9)), 6);
    }

    private static string Fixture()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run345-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "career.hwsave");
        using (var src = new GZipStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "SaveFixtures", CollegeSaveCompatibilityTests.LaunchFixtureName)), CompressionMode.Decompress))
        using (var dst = File.Create(path)) src.CopyTo(dst);
        return path;
    }

    private void Shots(MainWindow window, string tag)
    {
        foreach (var (width, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
        {
            window.Width = width; window.ApplyScale(scale); Settle(window);
            var problems = LayoutCheck.Scan(window);
            if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } dir)
            {
                Directory.CreateDirectory(dir);
                using var frame = window.CaptureRenderedFrame();
                frame?.Save(Path.Combine(dir, $"run345-{tag}-{width}-{scale * 100:0}.png"));
            }
            Assert.True(problems.Count == 0, $"{tag} {width}/{scale}:\n" + string.Join("\n", problems));
        }
        window.Width = 1480; window.ApplyScale(1.0); Settle(window);
    }

    private static void Run(Action<MainWindow> body)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false, StudioShow = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            body(window);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        }
    }

    private static void Settle(MainWindow window)
    {
        for (int i = 0; i < 4; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }
}
