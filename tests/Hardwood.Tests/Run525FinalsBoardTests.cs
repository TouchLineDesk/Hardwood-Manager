using Avalonia.Headless;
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

/// <summary>
/// Run 525, broadcast package item (6), the Finals (notebook note <c>danny-broadcast-graphics-dec22</c>): the intro, the
/// series tracker and the champions, read from the season's series, through a reload and into the summer.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run525FinalsBoardTests
{
    private readonly ITestOutputHelper _out;
    public Run525FinalsBoardTests(ITestOutputHelper o) => _out = o;

    private static FinalsShow.Crown Crown(int titles, int? before, int row, int yours) =>
        new(null!, null!, 4, 2, "", null, titles, before, row, yours, Array.Empty<string>());

    [Fact]
    public void The_title_lines_read_as_words()
    {
        Assert.Equal("The club's first title", Crown(1, null, 1, 0).TitleLine("NBA"));
        Assert.Equal("Your first NBA title · the club's second title, its first since 2008", Crown(2, 2008, 1, 1).TitleLine("NBA"));
        Assert.Equal("Your second NBA title · the club's 19th title, its second in a row", Crown(19, 2026, 2, 2).TitleLine("NBA"));
    }

    [Fact]
    public void A_franchise_s_real_titles_count_before_the_career_s()
    {
        var (probe, _) = RealWorldData.NewWorld(9);
        var s = GameSession.NewGame(9, probe.Teams.First(t => t.Abbreviation == "SAS").Id, null);
        Assert.False(FinalsShow.Drawn(s));
        Assert.Null(FinalsShow.Build(s));
        var spurs = s.League.Teams.First(t => t.Abbreviation == "SAS");
        Assert.Equal(RealWorldData.Titles("SAS"), Eras.ProTitleYears(s, spurs).Count);
        Assert.Contains(2014, Eras.ProTitleYears(s, spurs));
        Assert.Empty(Eras.ProTitleYears(s, s.League.Teams.First(t => t.Abbreviation == "LVA")));
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_finals_page_follows_the_series_and_fits()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run525-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        bool oldMotion = FinalsView.Motion;
        FinalsView.Motion = false;
        var problems = new List<string>();
        MainWindow? window = null;
        var oldSink = Avalonia.Logging.Logger.Sink;
        var sink = new BugFinder.BindingSink();
        try
        {
            var (probe, _) = RealWorldData.NewWorld(2026);
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            Avalonia.Logging.Logger.Sink = sink;
            vm.AttachSession(s);
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window!.UpdateLayout(); } }
            void Look(string name)
            {
                foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
                {
                    window!.Width = w; window.Height = w == 1480 ? 900 : 800;
                    UiScale.Set(scale);
                    Settle();
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{name} {w} {scale} | {p}");
                    if (dir != null) { using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run525-{name}-{w}-{scale * 100:0}.png")); }
                }
                UiScale.Set(1.0); window!.Width = 1480; window.Height = 900; Settle();
            }
            FinalsViewModel Open()
            {
                vm.Navigate("Home"); vm.Navigate(MainViewModel.FinalsPage);
                Settle();
                return Assert.IsType<FinalsViewModel>(vm.CurrentPage);
            }
            string Short(Team t) => t.City;

            // Before the Finals: no tab; the page (reached by name) says when it opens.
            Assert.DoesNotContain(LeagueTabs.Finals, LeagueTabs.For(vm, LeagueTabs.Table).Select(t => t.Label));
            Assert.False(Open().HasBoard);
            Look("none");

            int guard = 0;
            while (!FinalsShow.Drawn(s) && guard++ < 400) s.AdvanceDay();
            var se = s.PlayoffSeries.Single(x => x.Round == FinalsShow.Round);
            var show = FinalsShow.Build(s)!;
            Assert.Equal(0, show.Latest);
            Assert.Equal(new[] { se.Higher.Id, se.Lower.Id }.OrderBy(x => x), new[] { show.East.Team.Id, show.West.Team.Id }.OrderBy(x => x));
            Assert.Equal(Conference.East, show.East.Team.Conference);
            foreach (var side in new[] { show.East, show.West })
            {
                Assert.Equal(12, side.PlayoffWins);   // three rounds of a best of seven
                Assert.Equal(82, side.Wins + side.Losses);
                Assert.True(BroadcastPackage.Contrast("#FFFFFF", side.Back) >= 4.5);
            }
            Assert.Equal(7, show.Games.Count);
            Assert.Equal(new[] { false, false, false, false, true, true, true }, show.Games.Select(g => g.IfNeeded));
            Assert.All(show.Games, g => Assert.NotNull(g.On));
            Assert.Equal("First to four", show.Lead(Short));
            var planned = show.Games.Select(g => (g.Host.Id, g.On)).ToList();

            vm.AfterTick();
            Assert.Contains(LeagueTabs.Finals, LeagueTabs.For(vm, LeagueTabs.Table).Select(t => t.Label));
            var page = Open();
            Assert.True(page.ShowIntro);
            Assert.StartsWith("Game 1 · ", page.CardLine);
            Assert.Equal(new[] { true, true, false }, page.Stages.Select(t => t.Open));
            _out.WriteLine($"{page.East.Kicker} {page.East.City} {page.East.Name} {page.East.Line} v {page.West.Kicker} {page.West.City} {page.West.Name} {page.West.Line} | {page.CardLine}");
            Look("intro");
            page.Stages[1].Go.Execute(null);
            Settle();
            Assert.Equal("FIRST TO FOUR", page.Lead);
            Look("series-before");
            // The five tabs fit on the other Standings pages too.
            foreach (var (name, nav) in new[] { ("table", "Standings"), ("leaders", MainViewModel.LeadersPage), ("awards", MainViewModel.AwardsRacePage), ("race", MainViewModel.PlayoffRacePage) })
            { vm.Navigate(nav); Look("tabs-" + name); }

            // Game by game: the tracker agrees with the series, and the days and courts came out as first shown.
            page = Open();
            int stamp = page.Stamp;
            page.Refresh();
            Assert.Equal(stamp, page.Stamp);   // nothing new: no entrance
            bool shotMid = false;
            while (!se.Complete && guard++ < 500)
            {
                int before = se.Games.Count;
                s.AdvanceDay();
                if (se.Games.Count == before) continue;
                show = FinalsShow.Build(s)!;
                Assert.Equal(se.Games.Count, show.Played);
                Assert.Equal(se.HigherWins + se.LowerWins, show.East.FinalsWins + show.West.FinalsWins);
                Assert.Equal(show.East.FinalsWins, show.Games.Count(g => g.EastWon));
                var last = show.Games[show.Played - 1];
                Assert.Equal(planned[show.Played - 1], (last.Host.Id, last.On));
                page.Refresh();
                _out.WriteLine($"Game {show.Played}: {page.Lead} | " + string.Join(" · ", page.Games.Select(g => $"{g.Head} {g.Where} {g.When} {g.East} {g.West} {g.Note}")));
                if (!se.Complete) { Assert.True(page.ShowSeries); }
                if (show.Played == 3 && !se.Complete)
                {
                    vm.AfterTick(); page = Open(); Look("series"); shotMid = true;
                    // A reload in the middle of the series reads the same.
                    s.SaveNow();
                    var again = GameSession.Load(path);
                    var b = FinalsShow.Build(again)!;
                    Assert.Equal(show.Lead(Short), b.Lead(Short));
                    Assert.Equal(show.Games.Select(g => (g.Number, g.Host.Id, g.On, g.EastPts, g.WestPts, g.IfNeeded)), b.Games.Select(g => (g.Number, g.Host.Id, g.On, g.EastPts, g.WestPts, g.IfNeeded)));
                }
            }
            Assert.True(shotMid);

            // The champions.
            show = FinalsShow.Build(s)!;
            var k = show.Champion!;
            Assert.Equal(2, show.Latest);
            Assert.Equal(se.Winner, k.Team);
            Assert.Equal(4, k.Wins);
            Assert.Equal(7 - k.Losses - 4, show.Games.Count(g => g.NotNeeded));
            Assert.Single(show.Games, g => g.Clinched);
            // Review: the stage was reached while the page was hidden; opening it still plays the entrance, once.
            vm.Navigate("Home");
            vm.AfterTick();
            page.Refresh();
            Assert.True(page.EntranceDue);
            FinalsView.Motion = true;
            page = Open();
            Assert.False(page.EntranceDue);
            FinalsView.Motion = false;
            page = Open();
            Assert.False(page.EntranceDue);
            Assert.True(page.ShowChamp);
            Assert.Equal(40, page.Confetti.Count);
            _out.WriteLine($"{page.ChampKicker} | {page.ChampName} | {page.ChampLine} | {page.ChampTitles}");
            Look("champions");
            page.Stages[1].Go.Execute(null); Settle(); Look("series-done");
            page.Stages[0].Go.Execute(null); Settle(); Look("intro-done");

            // Into the summer: the history book names the same Finals MVP and the count doesn't take this title twice.
            while (s.League.History.All(h => h.Season != show.Year - 1) && guard++ < 560) s.AdvanceDay();
            var book = s.League.History.Last();
            var summer = FinalsShow.Build(s)!;
            Assert.Equal(book.ChampionTeamId, summer.Champion!.Team.Id);
            Assert.Equal(s.AnyPlayer(book.FinalsMvpPlayerId!.Value)!.Name, k.Mvp);
            Assert.Equal((k.Mvp, k.MvpPpg, k.Titles, k.Before, k.InARow, k.Yours),
                (summer.Champion.Mvp, summer.Champion.MvpPpg, summer.Champion.Titles, summer.Champion.Before, summer.Champion.InARow, summer.Champion.Yours));
            // Review: yours only if you were there to the end (the Profile page's rule), whoever you coach now.
            int season = show.Year - 1;
            Assert.Equal(0, k.Yours);
            s.Coach.History.Add(new Hardwood.Core.Jobs.JobRecord(k.Team.Id, k.Team.FullName, season, season, 30, 12, "Sacked"));
            Assert.Equal(0, FinalsShow.Build(s)!.Champion!.Yours);
            s.Coach.History[^1] = new Hardwood.Core.Jobs.JobRecord(k.Team.Id, k.Team.FullName, season, season, 60, 22, "Resigned");
            Assert.StartsWith("Your first NBA title", FinalsShow.Build(s)!.Champion!.TitleLine("NBA"));
            s.Coach.History.RemoveAt(s.Coach.History.Count - 1);
            // An older save kept the wins without the games: played, no scores, nothing "not needed" that was played.
            var kept = se.Games.ToList();
            se.Games.Clear();
            var bare = FinalsShow.Build(s)!;
            Assert.Equal(kept.Count, bare.Games.Count(g => g.NoRecord && g.Played && !g.NotNeeded));
            Assert.Equal(k.Mvp, bare.Champion!.Mvp);
            se.Games.AddRange(kept);
            var story = s.Inbox.First(m => m.Title == $"{k.Team.FullName} are champions");
            Assert.Equal(MainViewModel.FinalsPage, InboxRules.Link(s, story).page);
            s.SaveNow();
            var loaded = FinalsShow.Build(GameSession.Load(path))!;
            Assert.Equal((show.East.Team.Id, show.East.Wins, k.Mvp, k.Titles), (loaded.East.Team.Id, loaded.East.Wins, loaded.Champion!.Mvp, loaded.Champion.Titles));
            vm.AfterTick();
            Assert.True(Open().HasBoard);   // the stage picked by hand stays

            // The board by itself at its own size (for the check against Danny's canvas).
            if (dir != null)
                for (int st = 0; st < 3; st++)
                {
                    page = Open();
                    if (page.Stage != st) page.Stages[st].Go.Execute(null);
                    var solo = new Avalonia.Controls.Window { Width = 1280, Height = 790, Content = new FinalsView { DataContext = page } };
                    solo.Show();
                    for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); solo.UpdateLayout(); }
                    using (var f = solo.CaptureRenderedFrame()) f?.Save(Path.Combine(dir, $"run525-board-{st}.png"));
                    solo.Close();
                }
        }
        finally
        {
            UiScale.Set(1.0);
            FinalsView.Motion = oldMotion;
            Avalonia.Logging.Logger.Sink = oldSink;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
        foreach (var p in problems) _out.WriteLine(p);
        Assert.Empty(problems);
        Assert.Empty(sink.Errors);
    }
}
