using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Guide;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 371: the first bug-fix batch after the page queue (Home and the top bar, the Team page, Awards, Profile).</summary>
[Collection(SharedUiState.Name)]
public class Run371BugBatchTests
{
    private readonly ITestOutputHelper _out;
    public Run371BugBatchTests(ITestOutputHelper o) => _out = o;

    private static GameSession AbroadCareer()
    {
        var (_, world) = RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        return GameSession.NewGame(31, world.Competitions.SelectMany(c => c.Clubs).First(t => t.FullName.Contains("Barcelona")).Id, null);
    }

    private static GameSession CollegeCareer()
    {
        var (_, world) = RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        return GameSession.NewGame(31, world.College!.Programs.First(t => t.City == "Duke").Id, null);
    }

    private static void Settle(Window w) { for (int i = 0; i < 4; i++) { Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }

    private static (MainViewModel, MainWindow) Open(GameSession s, int width = 1480, int height = 900)
    {
        var vm = new MainViewModel(); vm.AttachSession(s);
        var w = new MainWindow { DataContext = vm, Width = width, Height = height };
        w.Show(); Settle(w);
        return (vm, w);
    }

    [Fact]
    public void A_series_score_puts_the_asking_side_first()
    {
        var s = GameSession.NewGame(371, 1, null);
        var (a, b) = (s.League.Teams[0], s.League.Teams[1]);
        var se = new Series { Round = "Finals", Higher = a, Lower = b, HigherWins = 1 };
        Assert.Equal("1-0", se.ScoreFor(a)); Assert.Equal("0-1", se.ScoreFor(b));
        Assert.True(se.HigherHosts(2)); Assert.False(se.HigherHosts(3));
    }

    [Fact]
    public void The_real_2026_class_are_rookies_and_the_older_men_are_not()
    {
        Assert.All(RealPlayers.Rookies, n => Assert.Null(RealPlayers.Lines.Single(l => l.Name == n).Prev));
        var s = GameSession.NewGame(371, 1, null);
        var all = s.League.Teams.SelectMany(t => t.Roster).ToList();
        Assert.Equal(2026, all.Single(p => p.Name == "Cameron Boozer").RookieSeason);
        Assert.Null(all.Single(p => p.Name == "Kyrie Irving").RookieSeason);
        _out.WriteLine($"{all.Count(p => p.RookieSeason == 2026)} rookies on NBA rosters");
        Assert.True(all.Count(p => p.RookieSeason == 2026) >= 20);
    }

    /// <summary>The recap's scorer played for the side that won the period, and the desk's turning point is the winner's run.</summary>
    [Fact]
    public void The_story_of_a_game_belongs_to_the_side_that_won()
    {
        var league = new Hardwood.Core.Generation.WorldGenerator(new Hardwood.Core.Rng(371)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        int recaps = 0, turns = 0;
        for (ulong seed = 1; seed <= 30; seed++)
        {
            var r = new Hardwood.Core.Engine.GameSimulator().Simulate(league.Teams[0], league.Teams[1], Hardwood.Core.Model.Rules.Nba, seed, keepLog: true, date: new DateOnly(2026, 11, 5));
            foreach (var line in r.PlayLog.Where(l => l.Contains(" goes to ") && l.Contains(" led the way")))
            {
                var m = System.Text.RegularExpressions.Regex.Match(line, @"goes to (\S+), .*\. (.+) led the way");
                var box = r.Home.Team.Abbreviation == m.Groups[1].Value ? r.Home : r.Away;
                Assert.Contains(box.Lines, l => l.Player.LastName == m.Groups[2].Value);
                recaps++;
            }
            if (PostgameDesk.Build(r).FirstOrDefault(b => b.Kicker == "TURNING POINT") is { } beat && beat.Line!.Text.StartsWith("The game turned on "))
            {
                Assert.StartsWith($"The game turned on {r.Winner.Team.Abbreviation} ", beat.Line.Text);
                turns++;
            }
            Assert.Equal(Math.Sign(r.Home.Points - r.Away.Points), r.Flow.Where(p => p.Elapsed >= GameFlowFrom(r)).Select(p => Math.Sign(p.Home - p.Away)).Last());
        }
        _out.WriteLine($"{recaps} recaps, {turns} turning points");
        Assert.True(recaps > 60 && turns > 15);
    }
    private static double GameFlowFrom(Hardwood.Core.Engine.GameResult r) => Hardwood.Core.Engine.GameFlow.LedForGoodFrom(r);

    /// <summary>Every weekly message's tile agrees with its title (H434), and a loss is told by what the other side did better (H433).</summary>
    [AvaloniaFact]
    public void The_week_and_the_box_score_agree_with_the_result()
    {
        var s = GameSession.NewGame(371, 1, null);
        for (int i = 0; i < 80; i++) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        var (vm, w) = Open(s);
        try
        {
            vm.Navigate("Inbox"); Settle(w);
            var weeks = ((InboxViewModel)vm.CurrentPage!).Items.Where(i => i.Week != null).ToList();
            Assert.True(weeks.Count >= 4);
            Assert.All(weeks, i => Assert.Contains($": {i.Week!.WeekRecord} (", i.Title));
            int flipped = 0, losses = 0;
            foreach (var g in s.MyGames().Where(g => g.Played && !g.Won && g.Result != null))
            {
                vm.ShowBoxScore(g.Result!);
                var box = Assert.IsType<BoxScoreViewModel>(vm.CurrentPage);
                losses++;
                if (box.Story.Count(x => x.Icon == "+") > 1) flipped++;
            }
            _out.WriteLine($"{weeks.Count} weeks; {losses} losses, {flipped} told mostly by our pluses");
            Assert.Equal(0, flipped);
        }
        finally { w.Close(); }
    }

    [AvaloniaFact]
    public void A_page_opens_at_its_top()
    {
        var (vm, w) = Open(GameSession.NewGame(371, 1, null), 1280, 640);
        try
        {
            var scroll = w.GetVisualDescendants().OfType<ScrollViewer>().First(x => x.Name == "PageScroll");
            vm.Navigate("Roster"); Settle(w);   // a page the shell scrolls; the Inbox fits the window since bug run B11 (H512)
            scroll.Offset = new Avalonia.Vector(0, 90); Settle(w);
            Assert.True(scroll.Offset.Y > 0);
            vm.Navigate("Awards"); Settle(w);
            Assert.Equal(0, scroll.Offset.Y);
        }
        finally { w.Close(); }
    }

    [AvaloniaFact]
    public void A_first_day_table_marks_no_places_and_the_tiles_say_whose()
    {
        var (vm, w) = Open(GameSession.NewGame(371, 1, null));
        try
        {
            vm.Navigate("Home"); Settle(w);
            var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
            Assert.All(home.Stand, r => Assert.Equal("", r.Inf));
            Assert.Equal("Program", Assistant.MenuName("Board", true));
            Assert.Equal("Squad", Assistant.MenuName("Roster", false));
        }
        finally { w.Close(); }
    }

    /// <summary>A whole season in Boston: the rookie vote, the finished season once, the real banners, and the series tile.</summary>
    [AvaloniaFact]
    public void A_season_in_Boston_reads_right_to_the_summer()
    {
        int boston = RealWorldData.Teams.ToList().FindIndex(t => t.Abbr == "BOS") + 1;
        var s = GameSession.NewGame(371, boston, null);
        bool series = false;
        for (int i = 0; i < 320 && s.Phase != SessionPhase.Offseason; i++)
        {
            foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
            s.AdvanceDay();
            // Review: the season's last game, even against your first-round opponent, never counts in the series.
            if (s.Phase == SessionPhase.Postseason && s.HumanSeries is { Complete: false, Games.Count: 0 } first && s.MyGames().Last(g => g.Played).Result is { } prev)
                Assert.StartsWith(first.WinsNeeded > 1 ? "Game 1 " : "", s.KnockoutNext(prev)!.Short);
            if (s.Phase == SessionPhase.Postseason && s.HumanSeries is { Complete: false, Games.Count: > 0 } hs)
            {
                var step = s.KnockoutNext(hs.Games[^1])!;
                Assert.StartsWith($"Game {hs.GameNumber} {(hs.HigherHostsNext == (hs.Higher == s.HumanTeam) ? "vs" : "at")}", step.Short);
                series = true;
            }
        }
        Assert.Equal(SessionPhase.Offseason, s.Phase);
        // Review: the last game of every finished series, once the summer has begun, seen from your club's side.
        if (s.PlayoffSeries.LastOrDefault(x => x.Higher == s.HumanTeam || x.Lower == s.HumanTeam) is { } last)
            Assert.Contains(s.KnockoutNext(last.Games[^1])!.Short, last.Winner == s.HumanTeam ? new[] { "Champions", "Winners" } : new[] { "Season over" });
        // A coach hired in January isn't credited with his predecessor's games; one hired in the spring for next season has none.
        var (hired, season) = (s.Job.HiredOn, s.Job.HiredSeason);
        s.Job.HiredOn = new DateOnly(2027, 1, 9); s.Job.HiredWins = 10; s.Job.HiredLosses = 20;
        Assert.Equal((s.MyRecord.Wins - 10, s.MyRecord.Losses - 20), s.OwnSeasonRecord());
        s.Job.HiredWins = null; s.Job.HiredLosses = null; Assert.Equal((0, 0), s.OwnSeasonRecord());
        s.Job.HiredSeason = 2027; Assert.Equal((0, 0), s.OwnSeasonRecord());
        (s.Job.HiredOn, s.Job.HiredSeason) = (hired, season);
        Assert.Equal((s.MyRecord.Wins, s.MyRecord.Losses), s.OwnSeasonRecord());
        _out.WriteLine($"series seen: {series}");
        var awards = s.League.History.Single(h => h.Season == 2026).Awards!;
        Assert.NotEmpty(awards.RoyVoting);
        _out.WriteLine("ROY: " + string.Join(", ", awards.RoyVoting.Take(5).Select(v => $"{v.Name} {v.Share:P0}")));
        var (vm, w) = Open(s);
        try
        {
            vm.ShowTeam(s.HumanTeam); Settle(w);
            var page = Assert.IsType<TeamViewModel>(vm.CurrentPage);
            page.SelectedTab = 2; Settle(w);
            Assert.Single(page.SeasonLines, l => l.Year == "2026-27");
            Assert.DoesNotContain(page.SeasonLines, l => l.Result.StartsWith("In progress"));
            Assert.Contains(page.Banners2, b => b.Year == "2023-24" && b.Won);
            Assert.StartsWith("+", page.Banners2[^1].Year);
            Assert.Equal(RealWorldData.Titles("BOS").ToString(), page.Book.Single(b => b.Key == "Championships before it").Value);
            Shot(w, "boston-legacy");
            page.SelectedTab = 3; Settle(w); Shot(w, "boston-identity");
            vm.Navigate("Home"); Settle(w); Shot(w, "boston-home-may");
            Assert.DoesNotContain(((HomeViewModel)vm.CurrentPage!).Tiles, t => t.Sub.Contains("on pace"));
        }
        finally { w.Close(); }
    }

    [AvaloniaFact]
    public void A_EuroLeague_club_shows_both_competitions()
    {
        var s = AbroadCareer();
        for (int i = 0; i < 60; i++) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        var (vm, w) = Open(s);
        try
        {
            vm.ShowTeam(s.HumanTeam); Settle(w);
            var page = Assert.IsType<TeamViewModel>(vm.CurrentPage);
            var mine = s.MyGames().Where(g => g.Played).TakeLast(10).ToList();
            Assert.Equal(mine.Count(g => g.Won), page.Form.Count(f => f.R == "W"));
            var next = s.MyGames().Where(g => !g.Played && g.Date >= s.Today).Take(3).Select(g => g.Opponent).ToList();
            Assert.Equal(next, page.Coming.Select(c => c.Team));
            Shot(w, "abroad-team");
            vm.Navigate("Profile"); Settle(w); Shot(w, "abroad-profile");
            Assert.Contains(((ProfileViewModel)vm.CurrentPage!).CareerRows, r => r.Result.Contains("EuroLeague"));
        }
        finally { w.Close(); }
    }

    /// <summary>March, program by program: the top bar's stage is your own, and the gap in the table is the conference's.</summary>
    [AvaloniaFact]
    public void A_college_March_names_your_own_round()
    {
        var s = CollegeCareer();
        var cw = s.World.College!;
        int seen = 0;
        for (int i = 0; i < 220 && cw.Season.ChampionId == null; i++)
        {
            foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
            s.AdvanceDay();
            if (!cw.Season.Selected) continue;
            foreach (var g in cw.Season.Games.Where(g => g.Event == CollegeWorld.Madness && g.Played && g.Round == cw.Season.Games.Where(x => x.Event == CollegeWorld.Madness && x.Played).Max(x => x.Round)))
            {
                if (cw.Season.ChampionId != null) break;
                int loser = g.WinnerId == g.HomeId ? g.AwayId : g.HomeId;
                Assert.Equal($"March Madness: out, {CollegeWorld.RoundName(g.Round)}", cw.StageTextFor(loser));
                Assert.Equal($"March Madness: {CollegeWorld.RoundName(g.Round + 1)}", cw.StageTextFor(g.WinnerId!.Value));
                seen++;
            }
        }
        Assert.True(seen > 60);
        var (vm, w) = Open(s);
        try
        {
            var a = cw.Awards.OrderByDescending(x => x.Year).First();
            var mop = cw.Program(a.ProgramOf[a.OutstandingId!.Value])!;
            vm.ShowTeam(mop); Settle(w);
            var page = Assert.IsType<TeamViewModel>(vm.CurrentPage);
            page.SelectedTab = 2; Settle(w);
            Assert.Contains(page.TeamAwards, x => x.Award == "Most Outstanding Player");
            _out.WriteLine($"{mop.FullName}: {page.StandingLine}; {string.Join(", ", page.Banners2.Select(b => b.Year))}");
            Shot(w, "college-legacy");
        }
        finally { w.Close(); }
    }

    private static void Shot(Window w, string name)
    {
        if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is not { Length: > 0 } dir) return;
        Directory.CreateDirectory(dir);
        Avalonia.Headless.HeadlessWindowExtensions.CaptureRenderedFrame(w)?.Save(Path.Combine(dir, $"run371-{name}.png"));
    }
}
