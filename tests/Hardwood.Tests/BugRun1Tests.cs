using System.IO.Compression;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Jobs;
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

/// <summary>Bug run B1: H1006 to H1012, H996, H764, H701, K114.</summary>
[Collection(SharedUiState.Name)]
public class BugRun1Tests
{
    private readonly ITestOutputHelper _out;
    public BugRun1Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly (double W, double H, double Scale)[] Sizes = { (1480, 900, 1), (1280, 800, 1), (1280, 800, 1.3) };

    private static void Settle(Window w) { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static void Shot(Window w, string name)
    {
        if (Dir is not { } dir) return;
        Directory.CreateDirectory(dir); Settle(w); w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"b1-{name}.png"));
    }
    private static void WithWindow(GameSession s, Action<MainWindow, MainViewModel> body, double width, double height, double scale)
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
    private static GameSession Nba(ulong seed, string club) =>
        GameSession.NewGame(seed, RealWorldData.NewWorld(seed).Item1.Teams.First(t => t.Abbreviation == club).Id, savePath: null);
    private static void Answer(GameSession s) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); }

    // ---- H1006

    [Fact]
    public void A_veteran_with_no_past_on_record_isnt_given_a_short_career()
    {
        Assert.True(RealCareers.Unrecorded("Luke Kennard")); Assert.True(RealCareers.Unrecorded("Duncan Robinson"));
        Assert.False(RealCareers.Unrecorded("LeBron James")); Assert.False(RealCareers.Unrecorded("Nobody Atall"));
        Assert.All(RealPlayers.Rookies, r => Assert.False(RealCareers.Unrecorded(r)));
        var c = new CareerTotals { PlayerId = 1, Seasons = 3, Games = 210, Points = 1850 };
        Assert.False(RealCareers.Counted("Luke Kennard", null)); Assert.False(RealCareers.Counted("Luke Kennard", c));
        Assert.Equal("", RealCareers.SeasonsText("Luke Kennard", c)); Assert.Equal("", RealCareers.GamesText("Luke Kennard", c));
        Assert.Equal("3 seasons", RealCareers.SeasonsText("Nobody Atall", c));
        // Nor is a young man's one season missing: Flagg's third summer here is his fourth, whatever he has played (review of PR #714).
        foreach (var young in new[] { "Cooper Flagg", "Khaman Maluach" })
        {
            Assert.True(RealCareers.Unrecorded(young)); c.Games = 70; Assert.False(RealCareers.Counted(young, c));
            c.Games = 900; Assert.Equal("", RealCareers.SeasonsText(young, c)); Assert.Equal("", RealCareers.GamesText(young, c)); Assert.True(RealCareers.Counted(young, c));
        }
        c.Games = 210;
        // A save made before keeps the short career in his second job.
        var old = new SecondCareer { PlayerId = 1, Name = "Luke Kennard", Career = "3 seasons, 8.8 ppg", Yours = "" };
        Assert.Equal("Luke Kennard", SecondCareers.Who(old)); Assert.Equal("Former player", SecondCareers.CardLine(old));
        old.Career = "3 seasons, 1 MVP, 8.8 ppg"; Assert.Equal("Luke Kennard (1 MVP)", SecondCareers.Who(old));
        var line = GameSession.HallOfFameLine(new Player { FirstName = "Luke", LastName = "Kennard" }, c);
        Assert.Contains("In the seasons played here: 1,850 points", line); Assert.DoesNotContain("3-season", line);
    }

    // ---- K114 and H1006 in a played season

    [AvaloniaFact]
    public void A_series_lost_without_the_stars_says_so()
    {
        var s = Nba(31, "SAS");
        while (s.Phase is SessionPhase.Preseason or SessionPhase.RegularSeason)
        {
            if (s.Schedule.Count(g => !s.Results.ContainsKey(g.Index)) is > 0 and <= 16 && s.HumanTeam.Roster.All(p => p.Injury?.Name != "Sprained knee"))
            {
                foreach (var p in s.HumanTeam.Roster) p.Injury = null;
                foreach (var p in s.HumanTeam.Roster.Where(p => s.Stats.GetValueOrDefault(p.Id)?.Mpg >= GameSession.RotationMinutes).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).Take(6))
                    p.Injury = new Injury { Name = "Sprained knee", Occurred = s.Today, ReturnDate = new DateOnly(2027, 6, 25) };
            }
            Answer(s); s.AdvanceDay();
        }
        var hurt = s.HumanTeam.Roster.Where(p => p.Injury?.Name == "Sprained knee").ToList();
        Assert.Equal(6, hurt.Count);
        var eve = s.Inbox.First(m => m.Title.StartsWith("The playoffs begin") || m.Title.Contains(": you play the "));
        _out.WriteLine(eve.Body); Assert.All(hurt, p => Assert.Contains(p.Name, eve.Body));

        (string Title, string Question)? asked = null; int guard = 0;
        while (s.HumanSeries is { } live && !(live.Complete && live.Winner != s.HumanTeam) && guard++ < 90)
        {
            if (s.SeriesPress() is { } q) { asked = q; _out.WriteLine($"{q.Title} | {q.Question}"); }
            Answer(s); s.AdvanceDay();
        }
        Assert.NotNull(asked); Assert.StartsWith("down ", asked!.Value.Title); Assert.Contains("Can you come back without ", asked.Value.Question);
        Assert.Null(s.SeriesPress());
        var told = s.Inbox.First(m => m.Title.Contains(": lost "));
        _out.WriteLine(told.Title + "\n" + told.Body);
        Assert.Contains("You were without ", told.Body); Assert.All(hurt, p => Assert.Contains(p.Name, told.Body)); Assert.Contains(" for them.", told.Body);

        while (s.Phase != SessionPhase.Offseason && guard++ < 200) { Answer(s); s.AdvanceDay(); }
        var review = s.Inbox.First(m => m.Title is "Season review" or "You have been sacked");
        _out.WriteLine(review.Body); Assert.Contains("Injuries: you lost the last ", review.Body);

        // H1009: no word about minutes with no game left; one about his pay still comes.
        PeopleEvent Word(PeopleEventKind kind, string text) => new(hurt[0], s.HumanTeam, kind, text);
        Assert.False(s.TooLateToTell(Word(PeopleEventKind.WantsTalk, "x is unhappy and wants to talk. Feels underpaid.")));
        s.Inbox.RemoveAll(m => m.Title.StartsWith(hurt[0].Name));
        Assert.True(s.MyGamesDone);
        Assert.True(s.TooLateToTell(Word(PeopleEventKind.WantsTalk, "x is unhappy and wants to talk. Wants more minutes (17 a game; expects about 29).")));
        Assert.True(s.TooLateToTell(Word(PeopleEventKind.Settled, "x has accepted his situation")));
        s.Post($"{hurt[0].Name} wants a word", "", "Squad"); Assert.False(s.TooLateToTell(Word(PeopleEventKind.Settled, "x has accepted his situation")));

        // H1012: the roster tile counts the deals that are up.
        Assert.NotEmpty(s.MyExpiring);
        Assert.True(s.MyRosterShort > 0);
            WithWindow(s, (win, vm) =>
            {
                vm.Navigate("Transactions"); Settle(win); Shot(win, "transactions");
                Assert.Equal($"{s.HumanTeam.Roster.Count - s.MyExpiring.Count} signed · {s.MyExpiring.Count} up · need {s.MyRosterMin}", Assert.IsType<TransactionsViewModel>(vm.CurrentPage).Tiles.First(t => t.Label == "ROSTER").Note);
            }, 1280, 800, 1.3);

        // H1006: no mark for a man whose past isn't on record, and no career on his page.
        Assert.DoesNotContain(s.League.Records.Milestones, m => RealCareers.Unrecorded(m.PlayerName));
        var man = s.League.AllActivePlayers.Concat(s.League.FreeAgents).Concat(s.League.Retired).First(p => p.Name == "Luke Kennard");
        Assert.True(s.League.Careers[man.Id].Seasons <= 1);
        Assert.Equal("Earlier seasons aren't on record", CollectorCard.BackOf(s, man).Career);
        WithWindow(s, (win, vm) =>
        {
            vm.ShowPlayer(man); Settle(win); Shot(win, "kennard");
            var page = win.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? "").ToList();
            Assert.Contains(page, t => t.Contains("Kennard"));
            var him = Assert.IsType<PlayerViewModel>(vm.CurrentPage); Assert.DoesNotContain("Career:", him.Honours);
            Assert.DoesNotContain(him.SeasonTiles, t => t.ToString().Contains("NBA career"));
            var lebron = s.League.AllActivePlayers.Concat(s.League.FreeAgents).Concat(s.League.Retired).First(p => p.Name == "LeBron James");
            vm.ShowPlayer(lebron); Settle(win); Assert.Contains("Career: 2", Assert.IsType<PlayerViewModel>(vm.CurrentPage).Honours);
        }, 1480, 900, 1);
    }

    /// <summary>Review of PR #714: a title abroad is still known by its first line, with what decided it told under it.</summary>
    [Fact]
    public void A_title_abroad_keeps_its_card_and_says_what_decided_it()
    {
        var world = RealWorldData.NewWorld(9).Item2; string key = "";
        GameSession s = null!;
        foreach (var comp in world.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic && c.Profile.Playoffs.Length > 0 && !UsaPyramid.IsPyramid(c.Key)))
            if (comp.Profile.Playoffs[^1].BestOf >= 5) { key = comp.Key; s = GameSession.NewGame(9, comp.Clubs.OrderByDescending(t => t.Roster.Sum(p => p.CurrentAbility)).First().Id, null); break; }
        Assert.NotEqual("", key); _out.WriteLine($"{key} {s.HumanTeam.FullName}");
        var c = s.World.Competitions.First(x => x.Key == key); int us = s.HumanTeam.Id, need = c.Profile.Playoffs[^1].BestOf / 2 + 1;
        var foe = c.Clubs.First(t => t.Id != us);
        var x = new SeriesState { Id = 9999, RoundIndex = c.Profile.Playoffs.Length - 1, Round = c.Profile.Playoffs[^1].Name, HighId = us, LowId = foe.Id, BestOf = need * 2 - 1, HighWins = need, LowWins = 0 };
        c.Season.Series.Add(x);
        for (int i = 0; i < need; i++)
            c.Season.Fixtures.Add(new Fixture { Index = 90000 + i, Date = s.Today.AddDays(i), HomeId = us, AwayId = foe.Id, SeriesId = 9999, Stage = x.Round, HomePts = 90, AwayPts = 82 });
        s.ReportWorldSeries(c, x);
        var m = s.Inbox[0]; _out.WriteLine(m.Title + "\n" + m.Body);
        Assert.Equal($"You are the {c.Profile.Name} champions.", m.Body.Split('\n')[0]);
        Assert.Contains("You were 8 points a game better.", m.Body);
        Assert.NotNull(s.TitleWon(m));
    }

    // ---- H996, H1011

    [Fact]
    public void A_rival_coachs_words_fit_the_score_and_dont_repeat()
    {
        foreach (var name in Enumerable.Range(0, 40).Select(i => $"Coach Number{i}"))
            foreach (bool won in new[] { true, false })
            {
                var c = new BenchCoach { Name = name, Wins = 100 };
                Assert.DoesNotContain("ran them out", RivalCoaches.RivalryQuote(c, won, "Purdue", "the rivalry", 1, 3));
                var told = new List<string>();
                for (int i = 0; i < 4; i++) told.Insert(0, "x " + RivalCoaches.RivalryQuote(c, won, "Purdue", "the rivalry", 700 + i, 10, told));
                Assert.Equal(4, told.Distinct().Count());
                // All told: the one told longest ago comes round again.
                var pool = new HashSet<string>(told);
                for (int i = 0; i < 6; i++) { var q = "x " + RivalCoaches.RivalryQuote(c, won, "Purdue", "the rivalry", 800 + i, 10, told); Assert.NotEqual(told[0], q); told.Insert(0, q); }
            }
    }

    // ---- H1010

    [Fact]
    public void A_wage_a_little_over_says_by_how_much()
    {
        Assert.Equal(", $10K over", GameSession.OverBy(16_110_000, 16_100_000));
        Assert.Equal(", $1K over", GameSession.OverBy(16_100_100, 16_100_000));
        Assert.Equal("", GameSession.OverBy(17_100_000, 16_100_000));
    }

    // ---- H1008

    [Fact]
    public void Every_clubs_accent_is_a_colour()
    {
        static double Sat(Color c) { double mx = Math.Max(c.R, Math.Max(c.G, c.B)), mn = Math.Min(c.R, Math.Min(c.G, c.B)); return mx == 0 ? 0 : (mx - mn) / mx; }
        var s = Nba(129, "BOS");
        var clubs = s.League.Teams.Concat(s.World.Clubs).Concat(s.World.College!.Programs).DistinctBy(t => t.Id).ToList();
        Assert.All(clubs, t => Assert.True(Sat(ThemeService.AccentFor(t)) > ThemeService.Muted, t.FullName));
        var orange = clubs.Where(t => ThemeService.AccentFor(t) == ThemeService.DefaultAccent).Select(t => t.FullName).ToList();
        _out.WriteLine($"{orange.Count} of {clubs.Count} orange: {string.Join(", ", orange)}");
        Assert.Contains(orange, n => n.Contains("Paris")); Assert.Contains(orange, n => n.Contains("UConn"));
        Assert.DoesNotContain(orange, n => n.Contains("Boston Celtics"));
    }

    // ---- H701

    [Fact]
    public void The_jobs_you_didnt_get_are_one_message()
    {
        var s = Nba(129, "IND"); s.Fire(); s.AdvanceDay(); s.Job.ClubsWaitUntil = null;
        s.Coach.Reputation = 1;
        foreach (var t in s.League.Teams.Where(t => t.Id != s.HumanTeam.Id).Take(12))
            s.Job.Vacancies.Add(new Vacancy { TeamId = t.Id, Opened = s.Today, Status = "applied", DecideOn = s.Today });
        int before = s.Inbox.Count(m => m.Title.Contains("went another way"));
        s.AdvanceDay();
        int no = s.Job.Vacancies.Count(v => v.Status == "rejected");
        var told = s.Inbox.Where(m => m.Title.Contains("went another way")).ToList();
        _out.WriteLine(told[0].Title + "\n" + told[0].Body);
        Assert.True(no >= 2); Assert.Equal(before + 1, told.Count); Assert.Equal($"{no} clubs went another way", told[0].Title); Assert.Equal(no, told[0].Body.Split("• ").Length - 1);
    }

    // ---- H1007, H1012

    [AvaloniaFact]
    public void Two_pages_name_one_leader()
    {
        var s = Nba(129, "IND");
        for (int i = 0; i < 60; i++) { Answer(s); s.AdvanceDay(); }
        // Two men level on points a game.
        var men = s.Stats.Values.Where(x => x.Games > 0).OrderByDescending(x => x.Games).ThenBy(x => x.PlayerId).Take(2).ToList();
        foreach (var m in men) { m.Games = men.Max(x => x.Games); m.Points = 60 * m.Games; }
        WithWindow(s, (win, vm) =>
        {
            vm.Navigate("League Leaders"); Settle(win);
            var one = Assert.IsType<LeadersViewModel>(vm.CurrentPage).Cards.First(c => c.Category == "Points").Entries.Take(2).Select(e => e.Name).ToList();
            vm.Navigate("Leagues"); Settle(win);
            var world = Assert.IsType<WorldViewModel>(vm.CurrentPage);
            Assert.Equal(one, world.Leaders.Take(2).Select(l => l.Name));
        }, 1480, 900, 1);
    }

    // ---- H764

    [AvaloniaFact]
    public void The_years_names_and_key_stand_still_at_large_text()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-b1-{Guid.NewGuid():N}"); Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "career.hwsave");
        using (var src = new GZipStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "SaveFixtures", CollegeSaveCompatibilityTests.LaunchFixtureName)), CompressionMode.Decompress))
        using (var dst = File.Create(path)) src.CopyTo(dst);
        var s = GameSession.Load(path);
        foreach (var (w, h, scale) in Sizes)
            WithWindow(s, (win, vm) =>
            {
                vm.Nav.First(n => n.Name == "Schedule & Results").Command!.Execute(null); Settle(win);
                var yp = Assert.IsType<YearViewModel>(vm.CurrentPage);
                Shot(win, $"year-{w:0}-{scale:0.0}");
                var view = win.GetVisualDescendants().OfType<YearView>().First(v => v.IsEffectivelyVisible && v.GetVisualDescendants().OfType<ScrollViewer>().Any(x => x.Name == "YearTimelineScroll"));
                var scroll = view.GetVisualDescendants().OfType<ScrollViewer>().First(x => x.Name == "YearTimelineScroll");
                var names = view.GetVisualDescendants().OfType<ItemsControl>().First(x => x.Name == "YearLaneNames");
                var key = view.GetVisualDescendants().OfType<TextBlock>().First(x => x.Name == "YearLegend");
                Assert.DoesNotContain(names, scroll.GetVisualDescendants()); Assert.DoesNotContain(key, scroll.GetVisualDescendants());
                Assert.Equal(scroll.Extent.Width > scroll.Viewport.Width + 1, key.Text!.StartsWith("Scroll sideways"));
                // Each name stands beside its lane, and a day is a point.
                var lanes = view.GetVisualDescendants().OfType<ItemsControl>().First(x => x.Name == "YearLanes");
                Assert.Equal(names.Bounds.Height, lanes.Bounds.Height, 1.0);
                var sunday = yp.LaneRows.SelectMany(l => l.Chips).Single(c => c.Id == "ssun");
                Assert.InRange(sunday.BarWidth, 1, YearViewModel.PointWidth);
                // The whole year fits at every size, so no name is ever cut (review of PR #714: it was, in March).
                Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 1, $"{scroll.Extent.Width} in {scroll.Viewport.Width}");
                Assert.All(yp.LaneRows.SelectMany(l => l.Chips), c => Assert.InRange(c.X, 0, yp.TimelineWidth - c.Width + 0.01));
            }, w, h, scale);
        try { Directory.Delete(dir, true); } catch { }
    }
}
