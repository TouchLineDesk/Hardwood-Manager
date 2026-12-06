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
/// Run 346 (queue item 5 of `danny-build-the-mockups-first-dec5`): the college year calendar (`danny-year-calendar-dec5`)
/// as the Schedule page's first view, and a college coach's Standings as drawn (`danny-college-standings-mockup-dec5`):
/// the conference table and the Top 25.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run346YearStandingsTests
{
    private readonly ITestOutputHelper _out;
    public Run346YearStandingsTests(ITestOutputHelper output) => _out = output;

    [AvaloniaFact]
    public void A_college_coachs_Schedule_opens_on_the_year_as_drawn()
    {
        var path = Fixture();
        Run(window =>
        {
            var vm = (MainViewModel)window.DataContext!;
            var s = GameSession.Load(path);
            vm.AttachSession(s);
            Settle(window);
            Assert.False(vm.Nav.First(n => n.Name == MainViewModel.YearPage).IsVisible);
            var nav = vm.Nav.First(n => n.Name == "Schedule & Results");
            nav.Command!.Execute(null); Settle(window);
            var yp = Assert.IsType<YearViewModel>(vm.CurrentPage);
            Assert.True(nav.IsActive);
            Assert.True(yp.IsOpen);
            int y = YearViewModel.YearOf(s.Today);
            Assert.Equal($"Your year · {y}-{(y + 1) % 100:00}", yp.Heading);
            Assert.Equal(new[] { "SEASON", "RECRUITING", "ACADEMICS", "PROGRAM" }, yp.LaneRows.Select(l => l.Label));
            _out.WriteLine($"{s.Today} | {yp.Heading} | {yp.Headline}");
            foreach (var e in yp.Events) _out.WriteLine($"  {e.Lane,-8} {e.Start:MMM d}{(e.End is { } end ? $"–{end:MMM d}" : "")} {e.Name}");

            // The dates are the game's own rules.
            Assert.Equal(MarchCalendar.SelectionSunday(y), yp.Events.Single(e => e.Id == "ssun").Start);
            Assert.Equal(CollegeWorld.SigningDay(y + 1), yp.Events.Single(e => e.Id == "signing").Start);
            Assert.Equal(Academics.SpringMidterm(y), yp.Events.Single(e => e.Id == "smid").Start);
            Assert.Equal(CollegeWorld.RoadStart(RoadEvent.Camp, y + 2), yp.Events.Single(e => e.Id == "camp").Start);
            // Danny's correction: no early entry, ever; the camp is a recruiting event.
            Assert.DoesNotContain(yp.Events, e => e.Text.Contains("underclassm", StringComparison.OrdinalIgnoreCase));
            Assert.Contains("not training", yp.Events.Single(e => e.Id == "camp").Text);
            Assert.Contains("no early entry", yp.Events.Single(e => e.Id == "grads").Text);

            // No two chips in a lane's row overlap, and every chip sits on the timeline.
            foreach (var lane in yp.LaneRows)
            {
                Assert.All(lane.Chips, c => Assert.InRange(c.X, 0, yp.TimelineWidth - c.Width + 0.01));
                foreach (var row in lane.Chips.GroupBy(c => c.Top))
                {
                    var ordered = row.OrderBy(c => c.X).ToList();
                    for (int i = 1; i < ordered.Count; i++) Assert.True(ordered[i].X >= ordered[i - 1].X + ordered[i - 1].Width, $"{ordered[i - 1].Label} / {ordered[i].Label}");
                }
            }

            // Coming up: at most seven, soonest first, none over.
            Assert.InRange(yp.Upcoming.Count, 1, YearViewModel.UpcomingCount);
            var ups = yp.Upcoming.Select(u => yp.Events.First(e => e.Id == u.Id)).ToList();
            Assert.All(ups, e => Assert.True(e.Last >= s.Today));
            foreach (var u in yp.Upcoming) _out.WriteLine($"  UP {u.Month} {u.Day} {u.Label} | {u.Sub} | {u.Tag}");
            Shots(window, "college-year");

            // A road event that can be chosen: pick a non-default option; it's yours, the tag says so, and the game has it.
            var open = yp.Events.FirstOrDefault(e => YearViewModel.Choosable(s, e));
            if (open != null)
            {
                yp.LaneRows.SelectMany(l => l.Chips).First(c => c.Id == open.Id).Pick.Execute(null); Settle(window);
                Assert.Equal(open.Id, yp.SelectedId);
                Assert.True(yp.SelHasChoice);
                Assert.Contains(yp.SelOptions, o => o.Tag == "STAFF DEFAULT");
                Assert.All(yp.SelOptions, o => Assert.True(o.Enabled));
                var other = yp.SelOptions.First(o => o.Tag != "STAFF DEFAULT");
                other.Pick.Execute(null); Settle(window);
                Assert.Equal(other.Label, YearViewModel.PickOf(s, open));
                Assert.Equal("✓ YOUR PICK", yp.SelOptions.First(o => o.Label == other.Label).Tag);
                Assert.StartsWith("Locked in", yp.SelNote);
                if (yp.Upcoming.FirstOrDefault(u => u.Id == open.Id) is { } up) Assert.Equal("✓ CHOSEN", up.Tag);
                _out.WriteLine($"Picked {other.Label} for {open.Name}: {yp.Feedback}");
                Shots(window, "college-year-picked");
            }
            // A road event for next year's class is greyed with the reason until signing day.
            var later = yp.Events.FirstOrDefault(e => e.Road != null && s.TrailWorld!.RecruitingClass(s.Today) < e.ClassOf);
            if (later != null)
            {
                yp.LaneRows.SelectMany(l => l.Chips).First(c => c.Id == later.Id).Pick.Execute(null); Settle(window);
                Assert.All(yp.SelOptions, o => { Assert.False(o.Enabled); Assert.False(o.Pick.CanExecute(null)); Assert.StartsWith("Opens after signing day", o.Reason); });
            }

            // The switch: Games and results is the old page, with the switch back.
            yp.Tabs.First(t => t.Label == "Games and results").Go.Execute(null); Settle(window);
            var sp = Assert.IsType<ScheduleViewModel>(vm.CurrentPage);
            Assert.True(sp.HasViewTabs);
            Assert.True(nav.IsActive);
            Shots(window, "college-games");
            sp.ViewTabs.First(t => t.Label == "The year").Go.Execute(null); Settle(window);
            Assert.IsType<YearViewModel>(vm.CurrentPage);
        });
    }

    [AvaloniaFact]
    public void A_road_choice_is_made_on_the_year_page()
    {
        Run(window =>
        {
            var vm = (MainViewModel)window.DataContext!;
            var path = Path.Combine(Path.GetTempPath(), $"hw-run346-new-{Guid.NewGuid():N}.hwsave");
            var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(9, 2026, GameSession.DefaultFullSim);
            int id = world.College!.Programs.First(p => p.FullName.StartsWith("George Mason")).Id;
            var s = GameSession.NewGame(9, id, path);
            vm.AttachSession(s);
            Settle(window);
            vm.Nav.First(n => n.Name == "Schedule & Results").Command!.Execute(null); Settle(window);
            var yp = Assert.IsType<YearViewModel>(vm.CurrentPage);
            var open = yp.Events.Single(e => e.Id == "visits");
            Assert.True(YearViewModel.Choosable(s, open));
            Assert.True(YearViewModel.Waiting(s, open));
            Assert.Equal("visits", yp.SelectedId);   // the page opens on the open choice
            Assert.Equal(YearViewModel.ChooseLine, yp.LaneRows.SelectMany(l => l.Chips).Single(c => c.Id == "visits").Border);
            Assert.StartsWith("1 choice to make", yp.Headline);
            Assert.StartsWith("CHOOSE BY", yp.Upcoming.Single(u => u.Id == "visits").Tag);
            Assert.Contains(yp.SelOptions, o => o.Tag == "STAFF DEFAULT");
            Assert.All(yp.SelOptions, o => Assert.True(o.Enabled));
            Assert.StartsWith("Leave it and your staff go with their default", yp.SelNote);
            Shots(window, "college-year-choice");
            var other = yp.SelOptions.First(o => o.Tag != "STAFF DEFAULT");
            other.Pick.Execute(null); Settle(window);
            Assert.Equal(other.Label, YearViewModel.PickOf(s, open));
            Assert.Equal(other.Label, s.RoadCalendar().Single(r => r.Event == RoadEvent.VisitWeekend).Choice);
            Assert.Equal("✓ YOUR PICK", yp.SelOptions.First(o => o.Label == other.Label).Tag);
            Assert.StartsWith("Locked in", yp.SelNote);
            Assert.Equal("✓ CHOSEN", yp.Upcoming.Single(u => u.Id == "visits").Tag);
            Assert.False(YearViewModel.Waiting(s, open));
            _out.WriteLine($"{s.Today} | {yp.Headline} | {yp.Feedback}");
            foreach (var u in yp.Upcoming) _out.WriteLine($"  UP {u.Month} {u.Day} {u.Label} | {u.Sub} | {u.Tag}");
            // A later class's road event is greyed with the reason.
            var later = yp.Events.First(e => e.Id == "spring");
            yp.LaneRows.SelectMany(l => l.Chips).First(c => c.Id == "spring").Pick.Execute(null); Settle(window);
            Assert.All(yp.SelOptions, o => { Assert.False(o.Enabled); Assert.False(o.Pick.CanExecute(null)); Assert.StartsWith("Opens after signing day", o.Reason); });
            Shots(window, "college-year-greyed");
        });
    }

    [AvaloniaFact]
    public void A_college_coachs_Standings_show_the_conference_and_the_Top_25_as_drawn()
    {
        var path = Fixture();
        Run(window =>
        {
            var vm = (MainViewModel)window.DataContext!;
            var s = GameSession.Load(path);
            vm.AttachSession(s);
            Settle(window);
            var nav = vm.Nav.First(n => n.Name == "Standings");
            nav.Command!.Execute(null); Settle(window);
            var cs = Assert.IsType<CollegeStandingsViewModel>(vm.CurrentPage);
            Assert.True(nav.IsActive);
            Assert.True(cs.IsConference);
            var cw = s.World.College!; var conf = s.MyConference!;
            Assert.Equal($"{conf.Short} standings", cs.Heading);
            Assert.Equal(cw.InConference(conf.Key).Count(), cs.Table.Count);
            Assert.Single(cs.Table, r => r.Mine);
            Assert.Equal(s.HumanTeam, cs.Table.Single(r => r.Mine).Team);
            var table = cw.ConferenceTable(conf.Key);
            if (table.Any(r => r.Wins + r.Losses > 0)) Assert.Equal(table.Select(r => r.TeamId), cs.Table.Select(r => r.Team.Id));
            Assert.All(cs.Table, r => Assert.Contains(r.Ncaa, new[] { "LOCK", "BUBBLE", "OUT" }.Concat(Enumerable.Range(1, 16).Select(i => $"IN · {i}"))));
            Assert.All(cs.Table, r => Assert.InRange(r.Last5.Count, 0, 5));
            Assert.True(cs.Pills[0].On);
            _out.WriteLine($"{cs.Heading} | {cs.Headline} | {cs.TourneyLegend} | {cs.EndLegend}");
            foreach (var r in cs.Table.Take(5)) _out.WriteLine($"  {r.Pos} {r.Name} {r.Rank} {r.Conf} {r.Overall} {r.Gb} {r.Streak} {r.Ppg}/{r.Opp} {r.Margin} {r.Ncaa}");
            Shots(window, "college-standings");

            // Another conference from its pill.
            if (cs.Pills.Count > 1)
            {
                cs.Pills[1].Go.Execute(null); Settle(window);
                Assert.True(cs.Pills.Single(p => p.On).Key != conf.Key);
                Assert.DoesNotContain(cs.Table, r => r.Mine);
                cs.Pills[0].Go.Execute(null); Settle(window);
            }

            // The Top 25.
            cs.Views.First(v => v.Label == "Top 25").Go.Execute(null); Settle(window);
            Assert.True(cs.IsPoll);
            Assert.Equal(CollegeWorld.PollSize, cs.Poll.Count);
            Assert.Equal(Enumerable.Range(1, 25), cs.Poll.Select(p => p.Rank));
            Assert.Equal(cw.Top25(), cs.Poll.Select(p => p.Team));
            Assert.Equal(cw.Rank(s.HumanTeam.Id) is { } r0 ? $"No. {r0}" : cs.YouValue, cs.YouValue);
            _out.WriteLine($"{cs.Heading} | {cs.Headline} | you {cs.YouValue} ({cs.YouSub}) | {cs.ConfInPollKey} {cs.ConfInPollValue} ({cs.ConfInPollSub}) | {cs.WeekValue} ({cs.WeekSub}) | {cs.PollFoot}");
            Shots(window, "college-top25");
        });
    }

    private static string Fixture()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run346-{Guid.NewGuid():N}");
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
                frame?.Save(Path.Combine(dir, $"run346-{tag}-{width}-{scale * 100:0}.png"));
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
