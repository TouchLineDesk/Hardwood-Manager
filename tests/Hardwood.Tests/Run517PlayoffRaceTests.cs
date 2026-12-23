using Avalonia.Controls;
using Avalonia.Headless;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 517, broadcast package item (5), the playoff race board (notebook note <c>danny-broadcast-graphics-dec22</c>): the NBA
/// conference table with the playoff and play-in lines, tags that are certain (a CLINCHED club never finishes outside the top
/// six, an ELIMINATED one never inside the top ten), and the night's games before and after.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run517PlayoffRaceTests
{
    private readonly ITestOutputHelper _out;
    public Run517PlayoffRaceTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void The_clinch_and_elimination_counts_are_certain_and_the_magic_numbers_count_down()
    {
        // Me on 50 wins; rivals (wins, most they can reach).
        var rivals = new List<(int W, int Max)> { (55, 60), (52, 56), (48, 50), (45, 49), (40, 44), (39, 42), (30, 40) };
        // Three rivals can still reach 50 (60, 56 and 50): not sure of the top three on 50 wins, sure of the top four;
        // a rival level on wins at the most counts against you (a tie could go either way).
        Assert.False(PlayoffRace.Clinched(50, rivals, 3));
        Assert.True(PlayoffRace.Clinched(50, rivals, 4));
        Assert.True(PlayoffRace.Clinched(51, rivals, 3));
        // Magic for the top three: the third-best reach is 50, so one more win (or one loss by that club) does it.
        Assert.Equal(1, PlayoffRace.Magic(50, rivals, 3));
        Assert.Equal(0, PlayoffRace.Magic(51, rivals, 3));
        // Out of the top two when two rivals already have more wins than you can reach; tragic counts down to it.
        Assert.True(PlayoffRace.Out(51, rivals, 2));
        Assert.False(PlayoffRace.Out(52, rivals, 2));
        Assert.Equal(1, PlayoffRace.Tragic(52, rivals, 2));
        Assert.Equal(0, PlayoffRace.Tragic(51, rivals, 2));
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void A_real_season_s_race_board_tags_only_what_is_certain_and_reads_the_night()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run517-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        bool oldMotion = PlayoffRaceView.Motion;
        PlayoffRaceView.Motion = false;
        MainWindow? window = null;
        var problems = new List<string>();
        try
        {
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
            void Snap(string name) { if (dir != null) { Settle(); using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, name)); } }
            void Scan(string where) { foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{where}: {p}"); }

            // Opening night: everyone 0-0, no tags.
            vm.Navigate(MainViewModel.PlayoffRacePage);
            var race = Assert.IsType<PlayoffRaceViewModel>(vm.CurrentPage);
            Settle();
            Assert.True(race.HasBoard);
            // Run 528: the board was filled before its view was on screen, so its entrance is still owed; opening it plays it once.
            Assert.True(race.EntranceDue);
            PlayoffRaceView.Motion = true;
            vm.Navigate("Home"); Settle(); vm.Navigate(MainViewModel.PlayoffRacePage); Settle();
            Assert.False(race.EntranceDue);
            race.Refresh(); Assert.False(race.EntranceDue);   // nothing new: nothing owed
            PlayoffRaceView.Motion = false;
            vm.Navigate("Home"); Settle(); vm.Navigate(MainViewModel.PlayoffRacePage); Settle();
            Assert.Equal(s.League.Teams.Count(t => t.Conference == Conference.East), race.Rows.Count);
            bool divisions = Postseason.UsesDivisions(s.League);
            Assert.All(race.Rows, r => Assert.False(r.HasTag));
            Assert.Equal("EASTERN CONFERENCE", race.Heading);
            // H706 (run 520): before anyone has played, the previews name no places (they were only the 0-0 tie order).
            Assert.All(race.Games, g => Assert.DoesNotMatch(@"\d+(st|nd|rd|th) at \d+(st|nd|rd|th)", g.Line));
            // H704 (run 520): with a pyramid below, the legend names the last place's fate, not "the lottery".
            var bottom = PlayoffRace.BottomOf(s, divisions);
            if (bottom != PlayoffRace.BottomFate.None)
            {
                Assert.Contains(race.Legend, l => l.Text.StartsWith("Last in a division"));
                Assert.DoesNotContain(race.Legend, l => l.Text.Contains("lottery"));
            }
            _out.WriteLine($"divisions {divisions}, bottom {bottom}; legend: {string.Join(" · ", race.Legend.Select(l => l.Text))}");
            Scan("opening");
            Snap("run517-race-opening.png");

            // Late March: the tags arrive; each is checked against the final table below.
            var lastNight = s.Schedule.Max(g => g.Date);
            var checkDates = new[] { lastNight.AddDays(-24), lastNight.AddDays(-12), lastNight.AddDays(-4) };
            var boards = new List<PlayoffRace.Board>();
            int guard = 0;
            foreach (var at in checkDates)
            {
                while (s.Today < at && guard++ < 400) s.AdvanceDay();
                foreach (var c in new[] { Conference.East, Conference.West }) boards.Add(PlayoffRace.Of(s, c, s.Today, false)!);
            }
            vm.AfterTick();
            vm.Navigate("Standings");
            vm.Navigate(MainViewModel.PlayoffRacePage);
            race = Assert.IsType<PlayoffRaceViewModel>(vm.CurrentPage);
            race.Refresh();
            Settle();
            Assert.Contains(race.Rows, r => r.HasTag);
            Assert.Equal(divisions ? 0 : 2, race.Rows.Count(r => r.LineAfter));
            if (divisions) Assert.All(race.Rows, r => Assert.True(r.HasDiv));
            Scan("late season");
            Snap("run517-race-late.png");
            if (race.CanFlip) { race.FlipCommand.Execute(null); Settle(); Scan("results"); Snap("run517-race-results.png"); Assert.Contains("FINAL", race.Kicker); }
            else if (race.CanPrev) { race.PrevCommand.Execute(null); Settle(); Assert.True(race.CanFlip); Scan("night before"); }
            race.WestCommand.Execute(null);
            Settle();
            Assert.Equal("WESTERN CONFERENCE", race.Heading);
            Scan("west");
            Snap("run517-race-west.png");
            foreach (var b in boards.Take(2))
                _out.WriteLine($"{b.Conf} {b.Date}: " + string.Join(" | ", b.Rows.Select(r => $"{r.Rank} {r.Team.Abbreviation} {r.Wl} {r.Tag}")) + " || " + string.Join(" | ", b.Games.Select(g => $"{g.Score}: {g.Line}")));

            // Play out the regular season and hold every tag to the final table.
            while (s.Phase == SessionPhase.RegularSeason && guard++ < 600) s.AdvanceDay();
            foreach (var c in new[] { Conference.East, Conference.West })
            {
                var table = s.Standings.Conference(c).Select(r => r.Team).ToList();
                var final = table.Select((t, i) => (t.Id, Rank: i + 1)).ToDictionary(x => x.Id, x => x.Rank);
                // The division format seeds the top two of each division; the third goes to the third-place tournament.
                var divPlace = table.GroupBy(t => t.Division).SelectMany(g => g.Select((t, i) => (t.Id, P: i + 1))).ToDictionary(x => x.Id, x => x.P);
                foreach (var b in boards.Where(b => b.Conf == c))
                    foreach (var r in b.Rows)
                    {
                        int top = divisions ? divPlace[r.Team.Id] : final[r.Team.Id];
                        if (r.ClinchedPlayoffs) Assert.True(top <= (divisions ? 2 : PlayoffRace.Direct), $"{r.Team.Abbreviation} tagged CLINCHED on {b.Date} finished {top}");
                        if (r.ClinchedPlayIn) Assert.True(top <= PlayoffRace.PlayInLast, $"{r.Team.Abbreviation} sure of the play-in on {b.Date} finished {top}");
                        if (r.Eliminated) Assert.True(top > (divisions ? 3 : PlayoffRace.PlayInLast), $"{r.Team.Abbreviation} ELIMINATED on {b.Date} finished {top}");
                        if (r.Tag == "3RD AT BEST") Assert.True(top > 2, $"{r.Team.Abbreviation} out of the top two on {b.Date} finished {top}");
                        // H704 (run 520): sure of the last place, or safe from it, holds to the end.
                        int divSize = table.Count(t => t.Division == r.Team.Division);
                        if (r.CertainBottom) Assert.True(top == divSize, $"{r.Team.Abbreviation} sure of last on {b.Date} finished {top} of {divSize}");
                        if (r.SafeFromBottom) Assert.True(top < divSize, $"{r.Team.Abbreviation} safe on {b.Date} finished last");
                    }
            }
            // With every game played the table is final: the zones settle every tag (run 517 review), ties on wins included.
            foreach (var c in new[] { Conference.East, Conference.West })
            {
                var end = PlayoffRace.Of(s, c, s.Schedule.Max(g => g.Date), true)!;
                Assert.Equal(divisions ? 8 : PlayoffRace.Direct, end.Rows.Count(r => r.ClinchedPlayoffs));
                Assert.All(end.Rows.Where(r => r.Zone == PlayoffRace.Zone.Out), r => Assert.True(r.Eliminated, $"{r.Team.Abbreviation} out but not ELIMINATED"));
                // H704 (run 520): the last club in each division wears the promotion playoff (or the drop), the rest are safe.
                if (end.Bottom != PlayoffRace.BottomFate.None)
                {
                    int divs = end.Rows.Select(r => r.Team.Division).Distinct().Count();
                    Assert.Equal(divs, end.Rows.Count(r => r.Zone == PlayoffRace.Zone.Bottom));
                    Assert.All(end.Rows.Where(r => r.Zone == PlayoffRace.Zone.Bottom), r => Assert.Equal(PlayoffRace.BottomTag(end.Bottom), r.Tag));
                    Assert.All(end.Rows.Where(r => r.Zone != PlayoffRace.Zone.Bottom), r => Assert.True(r.SafeFromBottom));
                    _out.WriteLine($"{c} final: " + string.Join(" | ", end.Rows.Select(r => $"{r.Team.Abbreviation} {r.Wl} {r.Tag}")));
                }
            }
            int tags = boards.Sum(b => b.Rows.Count(r => r.ClinchedPlayoffs || r.Eliminated || r.ClinchedPlayIn));
            _out.WriteLine($"settled tags checked: {tags}");
            Assert.True(tags >= 6, $"only {tags} settled tags across the late-season boards");
            Assert.Empty(problems);
        }
        finally
        {
            PlayoffRaceView.Motion = oldMotion;
            window?.Close();
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
