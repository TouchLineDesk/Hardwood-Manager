using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 524 (polish): a rookie-scale deal or one signed this season isn't "feeling underpaid" (H707); a coach abroad
/// has no NBA playoff race tab (H712); a first season that made the playoffs on a winning record is no final warning (H699);
/// the bubble watch board reflows two by two on a narrow page and your place is at the top (H705).</summary>
[Collection(SharedUiState.Name)]
public class Run524PolishTests
{
    private readonly ITestOutputHelper _out;
    public Run524PolishTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void A_rookie_scale_or_new_deal_is_not_a_grievance()
    {
        var today = new DateOnly(2026, 10, 14);
        Assert.Equal(2026, PeopleEngine.SeasonYear(today));
        Assert.Equal(2026, PeopleEngine.SeasonYear(new DateOnly(2027, 6, 20)));
        Assert.Equal(2027, PeopleEngine.SeasonYear(new DateOnly(2027, 7, 1)));
        Player P(DraftRecord? d) => new() { FirstName = "Test", LastName = "Player", Draft = d };
        // Wembanyama: the 2023 draft's first pick, in his fourth season, on a deal from before this season.
        var old = new Contract { Years = 2, Salary = 1, StartSeason = 2024 };
        Assert.True(PeopleEngine.AcceptedDeal(P(new DraftRecord(2023, 1, 1)), old, today));
        // A fifth-season player's old cheap deal is a grievance again; so is an undrafted veteran's.
        Assert.False(PeopleEngine.AcceptedDeal(P(new DraftRecord(2022, 1, 5)), old, today));
        Assert.False(PeopleEngine.AcceptedDeal(P(null), old, today));
        // A second-rounder counts only on a team-option deal (the game's own rookie deals).
        Assert.False(PeopleEngine.AcceptedDeal(P(new DraftRecord(2025, 2, 40)), old, today));
        Assert.True(PeopleEngine.AcceptedDeal(P(new DraftRecord(2025, 2, 40)), new Contract { Years = 3, Salary = 1, StartSeason = 2025, TeamOption = true }, today));
        // A deal that began this season, whoever signed it.
        Assert.True(PeopleEngine.AcceptedDeal(P(null), new Contract { Years = 1, Salary = 1, StartSeason = 2026 }, today));
        Assert.False(PeopleEngine.AcceptedDeal(P(null), new Contract { Years = 1, Salary = 1, StartSeason = 2026 }, new DateOnly(2027, 10, 20)));
    }

    /// <summary>H707's verify line: the Spurs' day one doesn't put Wembanyama lowest, and no rookie-scale man reads "Feels underpaid".</summary>
    [Fact]
    public void Day_one_has_no_underpaid_rookie_scale_stars()
    {
        var s = GameSession.NewGame(9, Hardwood.Core.RealWorld.RealWorldData.NewWorld(9).Item1.Teams.First(t => t.Abbreviation == "SAS").Id, null);
        var team = s.HumanTeam;
        int grumbles = 0;
        foreach (var p in team.Roster)
        {
            var f = PeopleEngine.Factors(p, team, 0, null, s.League.Finance, s.Today);
            bool under = f.Any(x => x.reason == "Feels underpaid");
            if (under) grumbles++;
            if (p.Contract is { } c && PeopleEngine.AcceptedDeal(p, c, s.Today)) Assert.False(under, p.Name);
            _out.WriteLine($"{p.Name} {p.Morale:0} {(under ? "underpaid" : "")}");
        }
        var wemby = team.Roster.FirstOrDefault(p => p.LastName == "Wembanyama");
        if (wemby != null) Assert.NotEqual(wemby, team.Roster.OrderBy(p => p.Morale).First());
        _out.WriteLine($"{grumbles} underpaid on day one");
        // Measured: the whole NBA's day one, the old rule (any deal under 65% of market) against the new.
        int before = 0, after = 0;
        foreach (var t in s.League.Teams)
            foreach (var p in t.Roster)
            {
                if (p.Contract is not { Salary: > 0 } c) continue;
                double market = ContractMarket.MarketSalary(p.CurrentAbility, p.Age(s.Today), s.League.Finance);
                if (c.Salary / Math.Max(1.0, market) >= 0.65) continue;
                before++;
                if (!PeopleEngine.AcceptedDeal(p, c, s.Today)) after++;
            }
        _out.WriteLine($"NBA day one underpaid: {before} under the old rule, {after} now");
        Assert.True(after < before);
    }

    /// <summary>H699: Bridgeport, tier 5's strongest, went 28-22 and made the playoffs (top two in its division) in the coach's
    /// first season against "win the championship" (36 wins), and read "Consider this a final warning".</summary>
    [Fact]
    public void A_winning_first_season_in_the_playoffs_is_no_final_warning()
    {
        var league = new WorldGenerator(new Rng(3)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        GameWorld.Generate(league, 3, Array.Empty<string>(), new DateOnly(2026, 10, 1));
        Board.EnsureOwnersAndCoaches(league, 3);
        var team = league.Teams.First();
        team.Owner.Patience = 8;
        var tier5 = new LeagueContext("Tier 5", league.Teams, 50, 8, false, null, -40, 5);
        var job = new JobState
        {
            Confidence = 15, HiredSeason = 2026, SeasonStartSeason = 2026, SeasonStartConfidence = 55,
            Current = new Expectations { Season = 2026, Goal = SeasonGoal.Title, TargetWins = 36, TeamId = team.Id },
        };
        var (_, body, sacked) = Board.SeasonReview(job, new Coach(), tier5, team, SeasonGoal.Playoffs, 28, 22, new Dictionary<int, PlayerSeasonStats>(), new DateOnly(2027, 4, 19), 2026);
        _out.WriteLine($"{body}\n{job.Confidence}");
        Assert.False(sacked);
        Assert.DoesNotContain("final warning", body);
        Assert.True(job.Confidence >= Board.FirstSeasonRunFloor);
        // A first season that missed the playoffs on a losing record still gets the warning.
        var poor = new JobState
        {
            Confidence = 10, HiredSeason = 2026, SeasonStartSeason = 2026, SeasonStartConfidence = 40,
            Current = new Expectations { Season = 2026, Goal = SeasonGoal.Title, TargetWins = 36, TeamId = team.Id },
        };
        Assert.Contains("final warning", Board.SeasonReview(poor, new Coach(), tier5, team, SeasonGoal.Develop, 18, 32, new Dictionary<int, PlayerSeasonStats>(), new DateOnly(2027, 4, 19), 2026).body);
    }

    [AvaloniaFact]
    public void Abroad_has_no_playoff_race_and_the_bubble_board_reflows_narrow()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        bool oldMotion = BubbleWatchView.Motion;
        BubbleWatchView.Motion = false;
        var problems = new List<string>();
        MainWindow? window = null;
        try
        {
            // H712: a coach in the ACB gets Table, Leaders and Awards race, not the NBA's race.
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = Path.Combine(Path.GetTempPath(), $"hw-run524a-{Guid.NewGuid():N}.save"); start.SeedText = "31";
            start.PlayLeague = start.PlayLeagues.First(x => x.Contains("ACB") || x.Contains("Spain"));
            start.SelectedTeam = start.Teams.First();
            start.NewGame();
            Assert.False(vm.Session!.InNabl);
            var abroad = LeagueTabs.For(vm, LeagueTabs.Table).Select(t => t.Label).ToList();
            _out.WriteLine(string.Join(", ", abroad));
            Assert.DoesNotContain(LeagueTabs.PlayoffRace, abroad);
            Assert.Contains(LeagueTabs.Race, abroad);
            window.Close();

            // An NBA club keeps it.
            vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = Path.Combine(Path.GetTempPath(), $"hw-run524b-{Guid.NewGuid():N}.save"); start.SeedText = "31";
            start.SelectedTeam = start.Teams.First(t => t.Team.Abbreviation == "SAS");
            start.NewGame();
            Assert.Contains(LeagueTabs.PlayoffRace, LeagueTabs.For(vm, LeagueTabs.Table).Select(t => t.Label));
            window.Close();

            // H705: Drake's bubble board, wide at 1480 and two by two at 1280/130%, your place above the board.
            vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = Path.Combine(Path.GetTempPath(), $"hw-run524c-{Guid.NewGuid():N}.save"); start.SeedText = "518"; start.PlayLeague = "College basketball";
            start.SelectedTeam = start.Teams.First(t => t.Team.City == "Drake");
            start.NewGame();
            var s = vm.Session!; int y = s.World.College!.Season.Year;
            while (s.Today < new DateOnly(y + 1, 2, 20)) s.AdvanceDay();
            vm.AfterTick();
            vm.Navigate(MainViewModel.BubbleWatchPage);
            var bw = Assert.IsType<BubbleWatchViewModel>(vm.CurrentPage);
            Assert.True(bw.HasBoard);
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window!.UpdateLayout(); } }
            foreach (var (w, scale, narrow) in new[] { (1480, 1.0, false), (1280, 1.3, true) })
            {
                window.Width = w; window.Height = w == 1480 ? 900 : 800;
                UiScale.Set(scale);
                Settle();
                var view = window.GetVisualDescendants().OfType<BubbleWatchView>().Single(v => v.IsEffectivelyVisible && v.DataContext == bw);
                _out.WriteLine($"{w}: page {view.Bounds.Width:0}, narrow {view.Narrow}");
                Assert.Equal(narrow, view.Narrow);
                var box = view.FindControl<Avalonia.Controls.Viewbox>("BoardBox")!;
                var board = view.FindControl<Avalonia.Controls.Canvas>("Board")!;
                double shown = box.Bounds.Width / board.Width;
                _out.WriteLine($"   board {board.Width}×{board.Height:0} drawn at {shown:P0}");
                // Text drawn at 13 px on the board reads at 9 px or more on screen (was about 7 at 130%).
                Assert.True(13 * shown * scale >= 9, $"{w}: {shown:P0}");
                if (bw.Mine.Length > 0)
                {
                    var mine = view.FindControl<Avalonia.Controls.TextBlock>("BwMine")!;
                    Assert.True(mine.TranslatePoint(default, view)!.Value.Y < box.TranslatePoint(default, view)!.Value.Y, "your place is above the board");
                }
                foreach (var p in LayoutCheck.Scan(window)) problems.Add($"bubble {w} | {p}");
                if (dir != null) { using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run524-bubble-{w}.png")); }
            }
            UiScale.Set(1.0);
        }
        finally
        {
            UiScale.Set(1.0);
            BubbleWatchView.Motion = oldMotion;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
        foreach (var p in problems) _out.WriteLine(p);
        Assert.Empty(problems);
    }
}
