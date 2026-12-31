using System.Text.RegularExpressions;
using Avalonia.Headless;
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

/// <summary>
/// Run 531, broadcast package item (6), the power rankings (notebook note <c>danny-broadcast-graphics-dec22</c>): every club in
/// your league in order each Monday, the move since the Monday before, and lines that are true of the games they're read from.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run531PowerRankingsTests
{
    private readonly ITestOutputHelper _out;
    public Run531PowerRankingsTests(ITestOutputHelper o) => _out = o;

    private static int IdOf(string abbreviation, ulong seed) => RealWorldData.NewWorld(seed).Item1.Teams.First(t => t.Abbreviation == abbreviation).Id;
    private static string Line(PowerRankings.Row r) => $"{r.Rank} {r.Team.FullName} {r.Wins}-{r.Losses} {r.Score:0.0} move {r.Move?.ToString() ?? "-"} mine {r.Mine} | {r.Take}";

    /// <summary>Each line checked against the games by a second reading of them.</summary>
    private static void Truthful(GameSession s, PowerRankings x)
    {
        var games = PowerRankings.BookOf(s)!.Games().Where(g => g.Played && g.Stage == CompetitionSeason.RegularSeason && (x.AsOf is not { } m || g.Date < m)).ToList();
        var ppg = x.Rows.ToDictionary(r => r.Team, r => games.Where(g => g.Involves(r.Team)).Average(g => (double)(g.Home == r.Team ? g.HomePts : g.AwayPts)!));
        var opp = x.Rows.ToDictionary(r => r.Team, r => games.Where(g => g.Involves(r.Team)).Average(g => (double)(g.Home == r.Team ? g.AwayPts : g.HomePts)!));
        foreach (var r in x.Rows)
        {
            var mine = games.Where(g => g.Involves(r.Team)).ToList();
            bool Won(BookGame g) => g.Home == r.Team == (g.HomePts > g.AwayPts);
            Assert.Equal((mine.Count(Won), mine.Count(g => !Won(g))), (r.Wins, r.Losses));
            Assert.EndsWith(".", r.Take);
            Assert.DoesNotContain("..", r.Take);
            if (Regex.Match(r.Take, @"(Won|Lost|Finished with) (\w+) straight") is { Success: true } run)
            {
                int n = Array.IndexOf(new[] { "", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine" }, run.Groups[2].Value) is > 0 and var w ? w : int.Parse(run.Groups[2].Value);
                Assert.Single(mine.TakeLast(n).Select(Won).Distinct());
                Assert.NotEqual(Won(mine[^1]), Won(mine[^(n + 1)]));
                Assert.Equal(Won(mine[^1]), !(run.Groups[1].Value == "Lost" || r.Take.Contains("straight losses")));
            }
            if (Regex.Match(r.Take, @"(\d+)-(\d+) in the last ten") is { Success: true } ten) Assert.Equal(int.Parse(ten.Groups[1].Value), mine.TakeLast(10).Count(Won));
            if (Regex.IsMatch(r.Take, "Scored? the most points in the league")) Assert.Equal(ppg.Values.Max(), ppg[r.Team]);
            if (Regex.IsMatch(r.Take, "Allow(ed)? the fewest points in the league"))   // (run 561: a club can also "Allow the most" and "Score the fewest")
                Assert.Equal(opp.Values.Min(), opp[r.Team]);
            if (r.Take.Contains("Top three in scoring and in fewest points allowed")) Assert.True(ppg.Values.Count(v => v > ppg[r.Team]) < 3 && opp.Values.Count(v => v < opp[r.Team]) < 3);
            if (Regex.Match(r.Take, @"(\d+)-(\d+) at home, (\d+)-(\d+) on the road") is { Success: true } split)
            {
                Assert.Equal(int.Parse(split.Groups[1].Value), mine.Count(g => g.Home == r.Team && !g.Neutral && Won(g)));
                Assert.Equal(int.Parse(split.Groups[4].Value), mine.Count(g => g.Away == r.Team && !g.Neutral && !Won(g)));
            }
            if (Regex.Match(r.Take, @"(\d+)-(\d+) in games decided by five") is { Success: true } close)
                Assert.Equal((int.Parse(close.Groups[1].Value), int.Parse(close.Groups[2].Value)),
                    (mine.Count(g => Math.Abs(g.HomePts!.Value - g.AwayPts!.Value) <= 5 && Won(g)), mine.Count(g => Math.Abs(g.HomePts!.Value - g.AwayPts!.Value) <= 5 && !Won(g))));
            if (Regex.Match(r.Take, @"(Beat|Lost to) (.+?) by (\d+) on (\w+ \d+)") is { Success: true } rout)
                Assert.Contains(mine, g => g.Date.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture) == rout.Groups[4].Value && (g.Home == r.Team ? g.Away : g.Home).TheFullName == rout.Groups[2].Value && Won(g) == (rout.Groups[1].Value == "Beat") && Math.Abs(g.HomePts!.Value - g.AwayPts!.Value) == int.Parse(rout.Groups[3].Value));
            var elite = x.Rows.Take(x.Rows.Count >= 20 ? 10 : 5).Select(y => y.Team).ToHashSet();
            if (Regex.Match(r.Take, @"(\d+)-(\d+) against (?:the rest of )?the top") is { Success: true } best)
                Assert.Equal((int.Parse(best.Groups[1].Value), int.Parse(best.Groups[2].Value)),
                    (mine.Count(g => elite.Contains(g.Home == r.Team ? g.Away : g.Home) && Won(g)), mine.Count(g => elite.Contains(g.Home == r.Team ? g.Away : g.Home) && !Won(g))));
            if (Regex.Match(r.Take, @"(?:averaging|led them with) (\d+\.\d) points( a game)?") is { Success: true } star && mine.All(g => g.Box is { } b && b.Home.Lines.Count > 0))
                Assert.Contains(mine.SelectMany(g => (g.Home == r.Team ? g.Box!.Home : g.Box!.Away).Lines.Where(l => l.Seconds > 0)).GroupBy(l => l.Player.Id),
                    p => r.Take.Contains(p.First().Player.Name) && p.Average(l => (double)l.Points).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) == star.Groups[1].Value);
            foreach (Match man in Regex.Matches(r.Take, @"(?:^|\. )([^.]+(?:\. ?[^.]+)?) (?:is averaging|is out|led them)"))
                Assert.Contains(r.Team.Roster, p => man.Groups[1].Value.EndsWith(p.Name, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Every_monday_the_order_the_moves_and_the_lines_come_from_the_games()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run531a-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = GameSession.NewGame(531, IdOf("DET", 531), path);
            Assert.Null(PowerRankings.Build(s));
            int guard = 0, messages = 0, apart = 0, editions = 0;
            PowerRankings? last = null;
            bool reloaded = false;
            while (s.Phase is SessionPhase.Preseason or SessionPhase.RegularSeason && s.Schedule.Any(g => !s.Results.ContainsKey(g.Index)) && guard++ < 260)
            {
                bool monday = s.Today.DayOfWeek == DayOfWeek.Monday;
                s.AdvanceDay();
                if (PowerRankings.Build(s) is not { } now) { Assert.Null(last); continue; }
                // The results message of the day before reads the same edition.
                if (monday && s.Inbox.FirstOrDefault(m => m.Date == s.Today.AddDays(-1) && m.Body.Contains(GameSession.RankingsHead)) is { } msg)
                {
                    messages++;
                    var me = now.Rows.Single(r => r.Mine);
                    Assert.Contains($"{s.HumanTeam.FullName}: {AwardsEngine.Ordinal(me.Rank)} of 32", msg.Body);
                    foreach (var r in now.Rows.Take(5)) Assert.Contains($"{r.Rank}. {r.Team.FullName} ({r.Wins}-{r.Losses})", msg.Body);
                    Assert.True(PowerRankings.IsStory(s, msg));
                    if (messages == 3) _out.WriteLine(msg.Body);
                }
                if (now.AsOf == last?.AsOf) { if (!now.Final) Assert.Equal(last!.Rows.Select(r => (r.Team, r.Move)), now.Rows.Select(r => (r.Team, r.Move))); continue; }
                editions++;
                Assert.Equal(32, now.Rows.Count);
                Assert.Equal(Enumerable.Range(1, 32), now.Rows.Select(r => r.Rank));
                if (!now.Final)   // run 536 (H740): the last edition ranks the season, checked in Run536PolishTests
                    Assert.Equal(now.Rows.OrderByDescending(r => r.Score).ThenBy(r => r.Team.Id).Select(r => r.Team), now.Rows.Select(r => r.Team));
                if (last == null) Assert.All(now.Rows, r => Assert.Null(r.Move));
                else foreach (var r in now.Rows) Assert.Equal(last.Rows.Single(y => y.Team == r.Team).Rank - r.Rank, r.Move);
                Truthful(s, now);
                var table = s.Standings.All();
                apart += now.Rows.Count(r => table[r.Rank - 1].Team != r.Team);
                last = now;
                if (editions == 12)
                {
                    foreach (var r in now.Rows) _out.WriteLine(Line(r));
                    // No kind of sentence takes over the page.
                    Assert.InRange(now.Rows.Select(r => r.Take).Distinct().Count(), 30, 32);
                    s.SaveNow();
                    Assert.Equal(now.Rows.Select(Line), PowerRankings.Build(GameSession.Load(path))!.Rows.Select(Line));
                    reloaded = true;
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    for (int i = 0; i < 20; i++) PowerRankings.Build(s);
                    _out.WriteLine($"{clock.ElapsedMilliseconds / 20.0:0.0} ms a build");
                }
            }
            Assert.True(reloaded);
            _out.WriteLine($"{editions} editions, {messages} messages, {(double)apart / editions:0.0} of 32 clubs a week not where the table has them");
            Assert.InRange(messages, 4, 7);
            Assert.True(apart > editions * 3);
            var end = PowerRankings.Build(s)!;
            Assert.True(end.Final);
            Assert.Equal(GameSession.MondayOf(s.Schedule.Max(g => g.Date)), end.Before);
            Truthful(s, end);
            _out.WriteLine("");
            foreach (var r in end.Rows) _out.WriteLine(Line(r));
            Assert.All(end.Rows, r => Assert.Equal(82, r.Wins + r.Losses));

            // The summer: the same final board while its season is the one on show; never a board you aren't on.
            while (s.Phase != SessionPhase.Offseason && guard++ < 700) s.AdvanceDay();
            if (PowerRankings.Build(s) is { } summer)
            {
                Assert.True(summer.Final);
                Assert.Equal(end.Rows.Select(r => (r.Team, r.Rank, r.Move, r.Take)), summer.Rows.Select(r => (r.Team, r.Rank, r.Move, r.Take)));
            }
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(32, 8)]
    [InlineData(30, 10)]
    [InlineData(20, 10)]
    [InlineData(18, 9)]
    [InlineData(16, 8)]
    [InlineData(12, 12)]
    [InlineData(14, 8)]
    public void The_pages_are_even(int clubs, int each) => Assert.Equal(each, PowerRankingsViewModel.PerPage(clubs));

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_board_is_a_standings_tab_for_your_own_league_and_fits()
    {
        var files = new List<string>();
        string Save() { var p = Path.Combine(Path.GetTempPath(), $"hw-run531-{Guid.NewGuid():N}.hwsave"); files.Add(p); return p; }
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        bool oldMotion = PowerRankingsView.Motion;
        PowerRankingsView.Motion = false;
        var problems = new List<string>();
        MainWindow? window = null;
        var oldSink = Avalonia.Logging.Logger.Sink;
        var sink = new BugFinder.BindingSink();
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            Avalonia.Logging.Logger.Sink = sink;
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
            if (dir != null) Directory.CreateDirectory(dir);
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window!.UpdateLayout(); } }
            void Look(string name)
            {
                foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
                {
                    window!.Width = w; window.Height = w == 1480 ? 900 : 800;
                    UiScale.Set(scale);
                    Settle();
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{name} {w} {scale} | {p}");
                    if (dir != null) { using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run531-{name}-{w}-{scale * 100:0}.png")); }
                }
                UiScale.Set(1.0); window!.Width = 1480; window.Height = 900; Settle();
            }
            PowerRankingsViewModel Open()
            {
                vm.AfterTick(); vm.Navigate("Home"); vm.Navigate(MainViewModel.PowerRankingsPage);
                Settle();
                return Assert.IsType<PowerRankingsViewModel>(vm.CurrentPage);
            }

            var s = GameSession.NewGame(2026, IdOf("OKC", 2026), Save());
            vm.AttachSession(s);
            var page = Open();
            Assert.False(page.HasBoard);
            Assert.Contains("first rankings", page.None);
            Look("closed");
            while (s.Today < new DateOnly(2027, 2, 3)) s.AdvanceDay();
            page = Open();
            Assert.True(page.HasBoard);
            Assert.Equal(new[] { "1–8", "9–16", "17–24", "25–32" }, page.Pages.Select(t => t.Label));
            var x = PowerRankings.Build(s)!;
            for (int i = 0; i < 4; i++)
            {
                page.Pages[i].Go.Execute(null);
                Assert.Equal(x.Rows.Skip(i * 8).Take(8).Select(r => r.Team.FullName.ToUpperInvariant()), page.Rows.Select(r => r.Team));
                Look($"february-{i}");
            }
            Assert.Contains(LeagueTabs.Power, LeagueTabs.For(vm, LeagueTabs.Table).Select(t => t.Label));

            // The entrance: owed until the page is on screen, once per edition, and again on another page of clubs.
            vm.Navigate("Home");
            do s.AdvanceDay(); while (s.Today.DayOfWeek != DayOfWeek.Monday);
            vm.AfterTick(); page.Refresh();
            Assert.True(page.EntranceDue);
            PowerRankingsView.Motion = true;
            page = Open();
            Assert.False(page.EntranceDue);
            int stamp = page.Stamp;
            page.Refresh();
            Assert.Equal(stamp, page.Stamp);
            page.Pages[page.PageAt == 0 ? 1 : 0].Go.Execute(null);
            Assert.Equal(stamp + 1, page.Stamp);
            Settle();
            Assert.False(page.EntranceDue);
            PowerRankingsView.Motion = false;
            // The results message that carries them opens the board; a card opens the club.
            var msg = s.Inbox.First(m => m.Body.Contains(GameSession.RankingsHead));
            Assert.Equal(MainViewModel.PowerRankingsPage, InboxRules.Link(s, msg).page);
            Assert.NotEqual(MainViewModel.PowerRankingsPage, InboxRules.Link(s, s.Inbox.First(m => GameSession.IsResultsTitle(m.Title) && !m.Body.Contains(GameSession.RankingsHead))).page);
            page.Rows[0].Open.Execute(null);
            Settle();
            Assert.NotEqual(page, vm.CurrentPage);

            // With the assistant's panel open the page is narrower still.
            foreach (var nav in new[] { "Standings", MainViewModel.LeadersPage, MainViewModel.AwardsRacePage }) { vm.Navigate(nav); Settle(); Look($"february-{nav.Replace(" ", "")}"); }

            // June: six tabs on every Standings page.
            int guard = 0;
            while (!FinalsShow.Drawn(s) && guard++ < 250) s.AdvanceDay();
            page = Open();
            Assert.Contains("FINAL", page.Kicker);
            Look("final");
            foreach (var (name, nav) in new[] { ("table", "Standings"), ("leaders", MainViewModel.LeadersPage), ("awards", MainViewModel.AwardsRacePage), ("race", MainViewModel.PlayoffRacePage), ("finals", MainViewModel.FinalsPage) })
            {
                vm.Navigate(nav);
                Settle();
                Look($"june-{name}");
            }

            // Abroad and in the lower tiers: your own league, not the NBA.
            foreach (var key in new[] { "esp", UsaPyramid.Tier2, "ltu" })
            {
                var world = RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim).Item2;
                var comp = world.Competitions.First(c => c.Key == key);
                var away = GameSession.NewGame(31, comp.Clubs.First().Id, Save());
                while (away.Today < new DateOnly(2027, 1, 20)) away.AdvanceDay();
                vm.AttachSession(away);
                page = Open();
                Assert.True(page.HasBoard);
                Assert.Equal(1, PowerRankings.Build(away)!.Rows.Count(r => r.Mine));
                Truthful(away, PowerRankings.Build(away)!);
                Assert.DoesNotContain("NBA ·", page.Kicker);
                _out.WriteLine($"{key} {page.Kicker}\n" + string.Join("\n", PowerRankings.Build(away)!.Rows.Select(Line)));
                Look($"away-{comp.Key}");
            }
        }
        finally
        {
            UiScale.Set(1.0);
            PowerRankingsView.Motion = oldMotion;
            Avalonia.Logging.Logger.Sink = oldSink;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            foreach (var f in files) File.Delete(f);
        }
        foreach (var p in problems) _out.WriteLine(p);
        Assert.Empty(problems);
        Assert.Empty(sink.Errors);
    }
}
