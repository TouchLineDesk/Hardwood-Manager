using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Bug run B8: one-club men's games (H1034), Golden State as a place (H1038), the head-to-head of a coach hired in mid-season (H1039), the box
/// score's head and bold leaders (H1040, H344, H682), the first day's national applications (H799) and the World Cup's second round (H802).</summary>
[Collection(SharedUiState.Name)]
public class BugRun8Tests
{
    private readonly ITestOutputHelper _out;
    public BugRun8Tests(ITestOutputHelper output) => _out = output;
    private static readonly (double W, double H, double K)[] Sizes = { (1480, 900, 1), (1280, 800, 1), (1280, 800, 1.3) };

    private static void Settle(Window w) { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static void Shot(Window w, string name)
    {
        if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is not { Length: > 0 } dir) return;
        Directory.CreateDirectory(dir); w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"b8-{name}.png"));
    }

    private static void WithWindow(GameSession s, double w, double h, double k, Action<MainWindow, MainViewModel> body)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = w, Height = h };
            window.Show(); vm.AttachSession(s); window.ApplyScale(k); window.Width = w; window.Height = h; Settle(window);
            body(window, vm);
        }
        finally
        {
            window?.Close();
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }

    private static void Play(GameSession s, Func<bool> until)
    {
        for (int i = 0; i < 400 && !until(); i++)
        {
            foreach (var d in s.OpenDecisions.ToList()) if (d.Options.Count > 0) s.Answer(d.Id, d.SafeOption);
            if (s.CallUpStopDue) s.ConfirmCallUp();
            s.AdvanceDay();
        }
        Assert.True(until());
    }

    [Fact]
    public void A_mans_games_are_his_clubs_games()
    {
        // H1034: one apart is a slip; a bigger gap is a short spell the honours file leaves out.
        var slips = RealCareers.Players.Where(kv => kv.Value.Games is { } g && RealCareers.Honours.TryGetValue(kv.Key, out var h) && h.Clubs.Count > 0 && Math.Abs(g - h.Clubs.Values.Sum()) == 1)
            .Select(kv => kv.Key).ToList();
        Assert.True(slips.Count == 0, string.Join(", ", slips));
        Assert.Equal(1069, RealCareers.Players["Stephen Curry"].Games);
    }

    [Fact]
    public void An_older_careers_extra_game_is_taken_off_when_it_loads()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-b8-{Guid.NewGuid():N}.hwsave");
        try
        {
            var (league, _) = RealWorldData.NewWorld(8);
            var s = GameSession.NewGame(8, league.Teams.First(t => t.Abbreviation == "GSW").Id, path);
            CareerTotals Of(GameSession x, string name) => x.League.Careers[x.League.Teams.SelectMany(t => t.Roster).First(p => p.Name == name).Id];
            var curry = Of(s, "Stephen Curry"); var butler = Of(s, "Jimmy Butler");
            Assert.Equal(curry.GamesByTeam.Values.Sum(), curry.Games);
            int butlers = butler.Games;
            curry.Games++;   // as v0.613.0 wrote it
            s.SaveNow();
            var back = GameSession.Load(path);
            Assert.Equal(1069, Of(back, "Stephen Curry").Games);
            Assert.Equal(butlers, Of(back, "Jimmy Butler").Games);
            back.SaveNow();
            Assert.Equal(1069, Of(GameSession.Load(path), "Stephen Curry").Games);
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); try { File.Delete(path); } catch { } }
    }

    /// <summary>H1041: "Zion Williamson, Dejounte Murray used", "drop into NBA G League", "0 of the 2 ties".</summary>
    [Fact]
    public void The_worlds_news_reads_as_sentences()
    {
        Assert.Equal("", Hardwood.Core.Names.Words.And(Array.Empty<string>()));
        Assert.Equal("A", Hardwood.Core.Names.Words.And(new[] { "A" }));
        Assert.Equal("A and B", Hardwood.Core.Names.Words.And(new[] { "A", "B" }));
        Assert.Equal("A, B and C", Hardwood.Core.Names.Words.And(new[] { "A", "B", "C" }));
        Assert.StartsWith("None of the 2 ties", GameSession.TiersLine(0, 2, new[] { 1, 2 }));
        Assert.StartsWith("1 of the 2 ties", GameSession.TiersLine(1, 2, new[] { 1, 2 }));
        // A real spring: the promotion playoffs, and the clubs that went down.
        var (league, _) = RealWorldData.NewWorld(31);
        var s = GameSession.NewGame(31, league.Teams[0].Id, savePath: null);
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && guard++ < 400) { foreach (var d in s.OpenDecisions.ToList()) if (d.Options.Count > 0) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        while (s.Phase == SessionPhase.Offseason && guard++ < 500) s.AdvanceOffseason();
        var lines = s.WorldDigest.Select(d => d.Line).Concat(s.Inbox.Select(m => m.Body)).Where(x => x.Contains("G League")).ToList();
        Assert.Contains(lines, x => x.Contains("the NBA G League"));
        Assert.DoesNotContain(lines, x => System.Text.RegularExpressions.Regex.IsMatch(x, "(into|stay in|divisions in|division in) NBA G League"));
    }

    [Fact]
    public void Golden_State_play_in_San_Francisco()
    {
        var teams = RealWorldData.NewWorld(8).League.Teams;
        Assert.Equal("in San Francisco", teams.First(t => t.Abbreviation == "GSW").InTheirCity);
        Assert.Equal("in Boston", teams.First(t => t.Abbreviation == "BOS").InTheirCity);
        Assert.DoesNotContain(teams, t => t.InTheirCity.Contains("Golden State"));
    }

    [AvaloniaFact]
    public void A_coach_hired_in_mid_season_has_only_his_own_head_to_head()
    {
        var (_, world) = RealWorldData.NewWorld(31);
        var s = GameSession.NewGame(31, world[UsaPyramid.Tier4].Clubs[0].Id, savePath: null);
        Play(s, () => s.Today >= new DateOnly(2027, 1, 10));
        var club = s.World[UsaPyramid.Tier4].Clubs.First(t => t != s.HumanTeam);
        s.Job.Vacancies.Add(new Hardwood.Core.Jobs.Vacancy { TeamId = club.Id, Opened = s.Today, Status = "offered", DecideOn = s.Today.AddDays(7) });
        Assert.Null(s.AcceptOffer(club.Id));
        var before = s.MyGames().Where(g => g.Played).ToList();
        Assert.NotEmpty(before);
        Assert.All(before, g => Assert.Equal(0, s.HeadToHead(g.Opponent).Games));   // H1039
        for (int i = 0; i < 25; i++) { foreach (var d in s.OpenDecisions.ToList()) if (d.Options.Count > 0) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        var mine = s.MyGames().Where(g => g.Played && g.Date >= s.Job.HiredOn).ToList();
        Assert.NotEmpty(mine);
        Assert.Equal(mine.Count, s.MyGames().Select(g => g.Opponent).Distinct().Sum(t => s.HeadToHead(t).Games));
        WithWindow(s, 1280, 800, 1, (win, vm) =>
        {
            vm.Navigate("Schedule & Results"); Settle(win);
            foreach (var row in ((ScheduleViewModel)vm.CurrentPage!).Games.Where(g => !g.Played))
            {
                var r = s.HeadToHead(row.OpponentTeam!);
                Assert.Equal(r.Games == 0 ? s.MyGames().Any(g => g.Played && g.Opponent == row.OpponentTeam && g.Date < s.Job.HiredOn) ? "None with you yet" : "No meetings yet" : $"Head-to-head {r.Line} going in", row.TileFoot);
            }
            Shot(win, "schedule");
        });
    }

    [Fact]
    public void A_game_on_the_day_you_came_is_yours_and_one_after_you_left_is_not()
    {
        var (league, _) = RealWorldData.NewWorld(31);
        var s = GameSession.NewGame(31, league.Teams.First(t => t.Abbreviation == "SAS").Id, savePath: null);
        Play(s, () => s.Today >= new DateOnly(2026, 11, 20));
        int Book() => s.League.Teams.Where(t => t != s.HumanTeam).Sum(t => s.HeadToHead(t).Games);
        int played = s.MyGames().Count(g => g.Played);
        Assert.Equal(played, Book());
        s.Resign();
        for (int i = 0; i < 12; i++) s.AdvanceDay();
        Assert.True(s.MyGames().Count(g => g.Played) > played);   // his old club plays on
        Assert.Equal(played, Book());
        // The new job starts on a day its club plays.
        Team? club = null;
        while (club == null) { club = s.Schedule.FirstOrDefault(g => g.Date == s.Today && !s.Results.ContainsKey(g.Index) && g.Home.Abbreviation != "SAS")?.Home; if (club == null) s.AdvanceDay(); }
        s.Job.Vacancies.Add(new Hardwood.Core.Jobs.Vacancy { TeamId = club.Id, Opened = s.Today, Status = "offered", DecideOn = s.Today.AddDays(7) });
        Assert.Null(s.AcceptOffer(club.Id));
        var day = s.Today; Assert.Equal(day, s.Job.HiredOn);
        Assert.Equal(0, Book());
        s.AdvanceDay();
        var first = Assert.Single(s.MyGames(), g => g.Played && g.Date == day);
        Assert.Equal(1, s.HeadToHead(first.Opponent).Games);
        Assert.Equal(1, Book());
    }

    [Fact]
    public void An_older_book_that_counted_too_much_is_counted_again()
    {
        var (league, _) = RealWorldData.NewWorld(8); var opp = league.Teams[3];
        MyGame G(int day, bool coached) => new(new DateOnly(2027, 1, day), opp, true, "NBA", ScheduleFilter.Regular, 100, 90, null) { NotCoached = !coached };
        var book = new HeadToHeadBook();
        var games = new List<MyGame> { G(2, false), G(5, false), G(9, true) };
        book.Sync(1, games, new DateOnly(2027, 1, 10));
        Assert.Equal(1, book.Of(1, opp.Id).Games);
        book.Current[HeadToHeadBook.Key(1, opp.Id)] = new H2HRecord { Wins = 3 };   // what v0.613.0 kept
        book.Sync(1, games, new DateOnly(2027, 1, 10));
        Assert.Equal(1, book.Of(1, opp.Id).Games);
    }

    [AvaloniaFact]
    public void The_box_scores_head_has_room_and_the_leader_is_bold()
    {
        var (league, _) = RealWorldData.NewWorld(31);
        var s = GameSession.NewGame(31, league.Teams.First(t => t.Abbreviation == "SAS").Id, savePath: null);
        Play(s, () => s.MyGames().Any(g => g.Result is { } r && r.Home.Points >= 100 && r.Away.Points >= 100));
        var game = s.MyGames().Last(g => g.Result is { } r && r.Home.Points >= 100 && r.Away.Points >= 100).Result!;
        foreach (var (w, h, k) in Sizes) WithWindow(s, w, h, k, (win, vm) =>
        {
            vm.ShowBoxScore(game); Settle(win);
            Shot(win, $"box-{w}-{k * 100:0}");
            foreach (var name in new[] { "AwayScoreText", "HomeScoreText" })
            {
                var score = win.GetVisualDescendants().OfType<TextBlock>().First(t => t.Name == name && t.IsEffectivelyVisible);
                var row = (Grid)score.GetVisualAncestors().OfType<Viewbox>().First().Parent!;
                var crest = row.Children.OfType<Hardwood.Desktop.Controls.TeamLogo>().Single();
                double Left(Avalonia.Visual v) => v.TranslatePoint(default, row)!.Value.X;
                double Right(Avalonia.Visual v) => v.TranslatePoint(new(v.Bounds.Width, 0), row)!.Value.X;
                double gap = name[0] == 'A' ? Left(score) - Right(crest) : Left(crest) - Right(score);
                Assert.True(gap >= 7, $"{name} {w}/{k}: {gap:0.0}");   // H1040
            }
            var rows = ((BoxScoreViewModel)vm.CurrentPage!).StatRows;
            Assert.Contains(rows, r => r.Lead == 1); Assert.Contains(rows, r => r.Lead == -1);
            Assert.All(rows, r => Assert.Equal(r.Lead == 0, r.UsWeight == r.ThemWeight));   // H344
        });
    }

    [Fact]
    public void Applications_of_the_first_day_are_still_there_the_next()
    {
        var (league, _) = RealWorldData.NewWorld(108);
        var s = GameSession.NewGame(108, league.Teams[4].Id, savePath: null);
        Assert.Equal(new DateOnly(2026, 10, 14), s.Today);
        var can = s.NationalVacancies().Where(v => v.CanApply).Take(NationalJob.MaxApplications).ToList();
        Assert.NotEmpty(can);
        foreach (var v in can) Assert.True(s.ApplyForNationalJob(v.Code));
        s.AdvanceDay();
        foreach (var v in can) Assert.StartsWith("Applied Oct 14", s.NationalVacancies().Single(x => x.Code == v.Code).Status);   // H799
        if (can.Count == NationalJob.MaxApplications) Assert.DoesNotContain(s.NationalVacancies(), v => v.CanApply);
        Assert.Equal(2026, GameSession.NationalYearOf(new DateOnly(2027, 10, 14)));
        Assert.Equal(2027, GameSession.NationalYearOf(new DateOnly(2027, 10, 15)));
    }

    [AvaloniaFact]
    public void In_the_World_Cups_second_round_the_table_is_that_round()
    {
        GameSession s = null!; GameSession.TournamentCard? card = null;
        for (int n = 0; n < 4 && card?.Next?.Group != WorldCup.SecondRound; n++)
        {
            // A nation that gets there in the tournament as the world plays it; with a coach of its own it may not, so the next one is tried.
            (s, _) = Run327TournamentLiveTests.HeldAtTheOpener(null);
            var rec = WorldCup.Play(s, 2027)!; var job = s.NationalJobState;
            var code = rec.Games.Where(g => g.Round == WorldCup.QuarterRound).SelectMany(g => new[] { g.Home, g.Away }).Distinct().ElementAt(n);
            job.Code = code; job.Name = rec.Teams.First(t => t.Code == code).Name; job.Picks.Clear(); job.Games.Clear(); job.Setup = null; job.CallUp = null;
            for (int i = 0; i < 3 && s.InSummerTournament; i++) s.AdvanceOffseason();
            card = s.MySummerTournament;
            _out.WriteLine($"{code}: {card?.Next?.Group ?? "out"}");
        }
        Assert.NotNull(card);
        _out.WriteLine($"{card!.Title} {card.Group}: next {card.NextOpponent} {card.Next?.Group}; {string.Join(", ", card.Table.Select(r => $"{r.Name} {r.Won}-{r.Lost} {r.Diff}"))}");
        Assert.Equal(WorldCup.SecondRound, card.Next!.Group);
        Assert.StartsWith("Second round, groups ", card.Group);
        Assert.Equal(4, card.Table.Count);
        Assert.All(card.Table, r => Assert.Equal(1, r.Won + r.Lost));   // the group game against the other nation that came through
        Assert.Contains(card.Table, r => r.Code == (card.Next.Home == s.NationalJobState.Code ? card.Next.Away : card.Next.Home));
        foreach (var (w, h, k) in Sizes) WithWindow(s, w, h, k, (win, vm) =>
        {
            vm.Navigate("International"); Settle(win); Shot(win, $"worldcup-{w}-{k * 100:0}");
            Border Card(string name) => win.GetVisualDescendants().OfType<Border>().First(b => b.Name == name);
            var cup = Card("SummerCard"); Assert.True(cup.IsEffectivelyVisible);
            if (Card("WindowGamesPanel") is { IsEffectivelyVisible: true } window) Assert.True(cup.TranslatePoint(default, win)!.Value.Y < window.TranslatePoint(default, win)!.Value.Y);
        });
    }
}
