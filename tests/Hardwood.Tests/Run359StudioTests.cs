using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 359 (queue item 8, part 5): the studio shows as drawn. Four sets, the club's own desk on a regional night, the national desk's order,
/// the camera, and nothing cut at 1480 and 1280 / 130%.</summary>
[Collection(SharedUiState.Name)]
public class Run359StudioTests
{
    private readonly ITestOutputHelper _out;
    public Run359StudioTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void A_club_channels_desk_is_invented_and_always_the_same_two()
    {
        foreach (var n in LocalDesk.Women.Concat(LocalDesk.Men).Concat(LocalDesk.Pals)) Assert.False(RealNames.IsReal(n) || RealCareers.Players.ContainsKey(n), n);
        foreach (var country in new[] { "USA", "Serbia", "Lithuania", "Spain", "Japan" })
        {
            var t = new Team { Id = 1, Division = "Test", City = "Testville", Name = "Rockets", Abbreviation = "TST" };
            var (h, p) = LocalDesk.Of(t, country, "Test Sports");
            _out.WriteLine($"{country}: {h.Name} ({h.Role}), {p.Name} ({p.Role})");
            Assert.Equal((h, p), LocalDesk.Of(t, country, "Test Sports"));
            Assert.NotEqual(h.Name, p.Name);
            Assert.False(h.IsGuest || p.IsGuest);
            Assert.Contains(StudioVoiceCast.For(h), StudioVoiceCast.All);
            Assert.NotEqual(StudioVoiceCast.For(h), StudioVoiceCast.For(p));
        }
    }

    [Fact]
    public void Every_channels_set_reads()
    {
        var club = new Team { Id = 1, Division = "Test", City = "Boston", Name = "Celtics", Abbreviation = "BOS", PrimaryColor = "#007A33", SecondaryColor = "#FFFFFF" };
        var dress = Hardwood.Core.College.ArenaDress.ForPro(club, club, "NBA");
        var looks = Broadcasters.Current.All.Select(o => StudioLook.For(BroadcastPackage.For(new(BroadcastKind.National, o, o.Code, o.Code), dress, club), null, false, club)).ToList();
        for (var d = new DateOnly(2026, 10, 1); d < new DateOnly(2027, 8, 1); d = d.AddDays(1))
            if (HolidayLook.On(d) is { } h) looks.Add(StudioLook.For(looks[0].Package, h, false, club));
        foreach (var c in new[] { "#FFFFFF", "#000000", "#FDB927", "#CE1141" }) { var t = new Team { Id = 2, Division = "Test", City = "X", Name = "Y", Abbreviation = "XY", PrimaryColor = c }; looks.Add(StudioLook.For(looks[0].Package, null, true, t)); }
        looks.Add(StudioLook.For(looks[0].Package with { Kind = BroadcastKind.Playoffs }, null, false, club));
        foreach (var k in looks)
        {
            string who = $"{k.Stage} {k.Word} {k.Motif}";
            Assert.True(BroadcastPackage.Contrast(k.TagInk, k.Tag) >= 4.4, $"{who} tag");
            Assert.True(BroadcastPackage.Contrast("#FFFFFF", k.Bar) >= 4.4, $"{who} bar {k.Bar}");
            Assert.True(BroadcastPackage.Contrast(k.BarSub, k.Bar) >= 4.4, $"{who} bar sub");
            Assert.True(BroadcastPackage.Contrast(k.Trim, k.Plate) >= 4.4, $"{who} plate");
            Assert.True(BroadcastPackage.Contrast(k.Accent, "#171B23") >= 4.4, $"{who} accent");
            Assert.True(BroadcastPackage.Contrast("#E6EDF3", k.Graphic0) >= 4.4, $"{who} graphic {k.Graphic0}");
        }
    }

    /// <summary>Every game on the schedule has a show, from a campus, from Madrid and from the fifth tier.</summary>
    [Theory, InlineData("college"), InlineData("abroad"), InlineData("pyramid")]
    public void Every_career_gets_a_show_for_every_game(string who)
    {
        var (league, world) = RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
        int id = who == "college" ? world.College!.Programs.First(t => t.FullName.StartsWith("Duke")).Id
            : who == "abroad" ? world.Clubs.First(t => t.FullName == "Real Madrid").Id : world.Competitions.First(c => c.Key == Hardwood.Core.World.UsaPyramid.Tier2).Season.Fixtures[0].HomeId;
        var s = GameSession.NewGame(2026, id, null);
        var seen = new HashSet<string>();
        for (int round = 0; round < 2; round++)
        {
            foreach (var g in s.MyGames().Where(g => !g.Played))
            {
                var (home, away) = g.Home ? (s.HumanTeam, g.Opponent) : (g.Opponent, s.HumanTeam);
                var p = s.StudioPregame(s.BuildStudioShow(home, away, g.Date));
                Assert.Equal(!s.BroadcastFor(g).OnNationalTv, p.Local);
                Assert.All(p.Beats.Where(b => b.Line != null), b => Assert.Contains(b.Line!.Speaker, p.Cast));
                Assert.NotEmpty(p.Tick);
                if (p.Look.Package.Code != "HSN") Assert.DoesNotContain(p.Beats, b => System.Text.RegularExpressions.Regex.IsMatch(b.Line?.Text ?? "", @"\bHSN\b"));
                if (!seen.Add($"{round} {p.Package}")) continue;
                _out.WriteLine($"{g.Date:MMM d} {p.ShowName} | {p.Package} | {string.Join(", ", p.Cast.Select(a => a.Name))} | {p.TickLabel}: {string.Join(" · ", p.Tick.Take(3))}");
                foreach (var b in p.Beats.Take(2)) _out.WriteLine($"     {b.Title}: {b.Line?.Text}");
            }
            for (int d = 0; d < 60; d++) s.AdvanceDay();
        }
        Assert.NotEmpty(seen);
    }

    [AvaloniaFact]
    public void The_four_shows_air_as_drawn()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-359-{Guid.NewGuid():N}.save");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "31";
            start.SelectedTeam = start.Teams.First(t => t.Team.Abbreviation == "OKC");
            start.NewGame();
            var s = vm.Session!;
            foreach (var p in typeof(Delegation).GetProperties().Where(p => p.PropertyType == typeof(bool) && p.CanWrite)) p.SetValue(s.Delegated, true);

            DeskReelViewModel Show(MyGame g, string name)
            {
                var (home, away) = g.Home ? (s.HumanTeam, g.Opponent) : (g.Opponent, s.HumanTeam);
                var page = new StudioShowViewModel(vm, null, new(), s.BuildStudioShow(home, away, g.Date));
                vm.CurrentPage = page;
                Air(window, page.Reel, name, problems);
                return page.Reel;
            }
            var games = s.MyGames().ToList();
            var tuesday = games.First(g => !s.BroadcastFor(g).OnNationalTv && s.HolidayOf(g) == null && g.Home);
            var road = games.First(g => !s.BroadcastFor(g).OnNationalTv && !g.Home);
            var saturday = games.First(g => s.BroadcastFor(g) is { Kind: BroadcastKind.National, Code: "HSN" });
            var other = games.FirstOrDefault(g => s.BroadcastFor(g) is { Kind: BroadcastKind.National, Code: not "HSN" });

            // Your club's own channel: brick wall, two on the desk, a short show about your team. The same desk on the road.
            var local = Show(tuesday, "regional");
            Assert.Equal((StudioStage.Regional, 2, "THUNDER PREGAME"), (local.Look.Stage, local.Program.Cast.Count, local.ShowName));
            Assert.Equal(new[] { "TONIGHT", "INJURY REPORT", "THREE KEYS", "OUR PREDICTION" }, local.Beats.Select(b => b.Kicker).Distinct());
            Assert.Equal(local.Program.Cast, Show(road, "regional-road").Program.Cast);
            Assert.DoesNotContain(local.Beats, b => b.Line!.Text.Contains("HSN"));

            // The national show: every line of the panel's show once, in the drawn order.
            var nat = Show(saturday, "national");
            Assert.Equal(StudioStage.National, nat.Look.Stage);
            Assert.Equal(5, nat.Program.Cast.Count);   // the four regulars and the month's guest
            var order = nat.Beats.Select(b => StudioProgram.Place(b.Kicker)).ToList();
            Assert.Equal(order.OrderBy(x => x), order);
            Assert.Equal("THE PICKS", nat.Beats[^1].Kicker);
            Assert.All(nat.Beats.Where(b => b.Line != null), b => Assert.Contains(b.Line!.Speaker, nat.Program.Cast));
            if (other != null) { var x = Show(other, "national-other"); Assert.DoesNotContain(x.Beats, b => b.Line?.Text.Contains("HSN") == true || b.Title.Contains("HSN")); Assert.StartsWith(x.Look.Package.Code, x.ShowName); }

            // Christmas (whoever you are, the set is the day's): Vern Haskell and his corner, no hot take.
            if (games.FirstOrDefault(g => s.BroadcastFor(g) is { Holiday.Marquee: true }) is { } day)
            {
                var hol = Show(day, "holiday");
                Assert.Equal(StudioStage.Holiday, hol.Look.Stage);
                Assert.Contains(StudioShow.Coach, hol.Program.Cast);
                Assert.Contains(hol.Beats, b => b.Kicker == "COACH'S CORNER");
                Assert.DoesNotContain(hol.Beats, b => b.Kicker == "HOT TAKE");
            }
            else Assert.Fail("Oklahoma City have no national holiday game");

            // The camera: the open is wide, the tape is a graphic, the next line in a segment a close-up; and you can hold a shot.
            nat.Index = 0; Assert.Equal(StudioCamera.Wide, nat.Shot);
            nat.Index = 1; Assert.Equal(StudioCamera.Close, nat.Shot);
            nat.Index = nat.Beats.ToList().FindIndex(b => b.Kicker == "TALE OF THE TAPE"); Assert.Equal(StudioCamera.Graphic, nat.Shot);
            nat.Cameras[1].Pick.Execute(null); Assert.Equal(StudioCamera.Wide, nat.Shot);
            nat.RunDown[^1].Pick.Execute(null); Assert.Equal("THE PICKS", nat.Kicker);

            // A regional game live: the halftime and postgame desks are the club's, and the national panel's picks aren't on the record.
            while (!(s.HumanPlaysToday && s.MyGames().First(g => g.Date == s.Today) is var g0 && !s.BroadcastFor(g0).OnNationalTv)) s.AdvanceDay();
            Live(vm, window, "regional", problems, r => { Assert.True(r.Program.Local); Assert.Equal(2, r.Program.Cast.Count); });
            Assert.DoesNotContain(s.Media.Studio.Picks, p => p.Date >= s.Today.AddDays(-1));

            // A playoff game live (run 469: on a game day; the playoffs have days off now): the series box, THE SERIES, and the postgame show counts tonight.
            int guard = 0;
            while (!(s.Phase == SessionPhase.Postseason && s.HumanSeries is { Complete: false } hs && hs.Games.Count >= 2 && s.HumanPlaysToday) && s.Phase != SessionPhase.Offseason && guard++ < 400) s.AdvanceDay();
            Assert.Equal(SessionPhase.Postseason, s.Phase);
            var po = Live(vm, window, "playoffs", problems, r => Assert.True(r.HasSeries));
            Assert.Contains(po.Beats, b => b.Kicker == "THE SERIES");
            // Before tip-off nobody else's result tonight is given away: every other series has played the same two games.
            Assert.All(po.Program.Tick, x => Assert.Matches(@" (2-0|1-1)$", x));
            Assert.DoesNotContain(po.Beats, b => b.Kicker == "STANDINGS WATCH");
        }
        finally
        {
            window?.Close();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            if (File.Exists(AppSettings.FilePath)) File.Delete(AppSettings.FilePath);
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(path)) File.Delete(path);
        }
        Assert.True(problems.Count == 0, $"{problems.Count} pieces of text are cut off:\n" + string.Join("\n", problems.Take(60)));
    }

    /// <summary>Tonight's game from the pre-game show to the postgame one; returns the pre-game reel.</summary>
    private DeskReelViewModel Live(MainViewModel vm, MainWindow window, string name, List<string> problems, Action<DeskReelViewModel> check)
    {
        var s = vm.Session!;
        vm.AfterTick();
        var (game, played) = s.BeginLiveDay();
        vm.InLiveGame = true;
        var studio = new StudioShowViewModel(vm, game, played);
        vm.CurrentPage = studio;
        check(studio.Reel);
        Air(window, studio.Reel, $"live-{name}-pre", problems);
        studio.TipOff();
        var live = (LiveGameViewModel)vm.CurrentPage!;
        while (!(live.ShowBreak && live.BreakTitle == "Halftime") && !game!.Complete) live.StepOne();
        if (live.HalfUp) live.ToHalftimeShowCommand.Execute(null);   // run 514: the halftime board first
        check(live.HalftimeReel!);
        Air(window, live.HalftimeReel!, $"live-{name}-half", problems);
        live.SimToEnd();
        if (live.FinalUp) live.ToPostgameCommand.Execute(null);   // run 513: the final board first
        check(live.HalftimeReel!);
        if (!live.HalftimeReel!.Program.Local) Assert.Contains(live.HalftimeReel.Beats, b => b.Kicker == "GRADING THE PICKS");
        Air(window, live.HalftimeReel!, $"live-{name}-post", problems);
        string ours = live.HalftimeReel.Program.Tick.FirstOrDefault(x => x.StartsWith("Record ")) ?? "";
        live.Continue();
        if (ours != "") Assert.Equal($"Record {s.MyRecord.Wins}-{s.MyRecord.Losses}", ours);   // the ticker counts tonight
        return studio.Reel;
    }

    private void Air(MainWindow window, DeskReelViewModel r, string name, List<string> problems)
    {
        _out.WriteLine($"== {name}: {r.ShowName} | {r.Program.Package} | {r.Length} | {r.Program.TickLabel}: {string.Join(" · ", r.Program.Tick)} | {r.Program.SeriesTitle} {r.Program.SeriesLine}");
        foreach (var b in r.Beats) _out.WriteLine($"   {b.Kicker} [{b.Title}] {b.Line?.Speaker.Name}: {b.Line?.Text}");
        Assert.Empty(r.Beats.Where(b => b.Line?.Text.Contains("  ") == true));
        foreach (var (width, scale) in new[] { (1480, 1.0), (1280, 1.3) })
        {
            window.Width = width; window.ApplyScale(scale);
            for (int i = 0; i < r.Beats.Count; i++)
            {
                r.Index = i; Settle(window);
                foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{name} {width} beat {i} {r.Kicker} {r.Shot} | {p}");
                var desk = window.GetVisualDescendants().OfType<StudioDeskView>().First(d => d.IsEffectivelyVisible);
                var frame = desk.FindControl<Border>("Frame")!; var bubble = desk.FindControl<Border>("Bubble")!;
                if (r.HasLine && (Canvas.GetTop(bubble) < 0 || Canvas.GetTop(bubble) + bubble.Bounds.Height > frame.Bounds.Height || Canvas.GetLeft(bubble) + bubble.Bounds.Width > frame.Bounds.Width))
                    problems.Add($"{name} {width} beat {i}: the bubble leaves the picture");
                var next = desk.FindControl<Button>("NextButton")!;
                if (next.TranslatePoint(new(0, next.Bounds.Height), window) is not { } at || at.Y > window.Height) problems.Add($"{name} {width}: Next is below the window");
                if (i == 0 || i == 1 || r.Kicker is "TALE OF THE TAPE" or "INJURY REPORT" or "THE SERIES" or "GRADING THE PICKS" or "STANDINGS WATCH") Snap(window, $"{name}-{width}-{i:00}");
            }
        }
        window.ApplyScale(1.0); window.Width = 1480; r.Index = 0;
    }

    private static void Settle(MainWindow window) { for (int i = 0; i < 3; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }

    private static void Snap(MainWindow window, string name)
    {
        if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is not { Length: > 0 } shots) return;
        Directory.CreateDirectory(shots);
        // Let the camera finish its move.
        for (int i = 0; i < 12; i++) { Thread.Sleep(70); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
        using var frame = window.CaptureRenderedFrame();
        frame?.Save(Path.Combine(shots, $"run359-{name}.png"));
    }
}
