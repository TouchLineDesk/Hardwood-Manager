using Hardwood.Core.Engine;
using Hardwood.Core.International;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>W1 (run 583, `claude/danny-watch-mode-dec29.md`): watching somebody else's game changes nothing: not its score, not the day, not the
/// career after it.</summary>
public class Run583WatchTests
{
    private readonly ITestOutputHelper _out;
    public Run583WatchTests(ITestOutputHelper o) => _out = o;

    private static string Line(GameResult r) => $"{r.Away.Team.Abbreviation} {r.Away.Points} {r.Home.Team.Abbreviation} {r.Home.Points} " + string.Join(",", r.Home.Lines.Concat(r.Away.Lines).OrderBy(l => l.Player.Id).Select(l => $"{l.Player.Id}:{l.Points}:{l.Rebounds}:{l.Assists}:{l.Fouls}:{l.Seconds:F1}"))
        + "|" + string.Join(",", r.Injuries.Select(x => $"{x.player.Id}{x.injury.Name}{x.injury.ReturnDate}"));

    /// <summary>What a day leaves behind, in the order it left it.</summary>
    private static string After(GameSession s, List<GameResult> played) => $"{s.Today} {s.Phase}\n" + string.Join("\n", played.Select(Line)) + "\n"
        + string.Join("\n", s.Inbox.Take(12).Select(m => $"{m.Date} {m.Title} {m.Body}")) + "\n"
        + string.Join(",", s.Standings.All().Select(r => $"{r.Team.Abbreviation}{r.Wins}-{r.Losses}")) + "\n"
        + string.Join(",", s.League.Teams.SelectMany(t => t.Roster).Select(p => $"{p.Id}:{p.Tired}:{p.Morale}"));

    /// <summary>Plays <paramref name="days"/> days twice: with Continue, and watching another game whenever there is one (your own live too, or not).</summary>
    private int SameDays(GameSession plain, GameSession watched, int days, Func<GameSession, bool>? from = null)
    {
        int seen = 0, both = 0;
        for (int d = 0; d < days && plain.Phase != SessionPhase.Offseason; d++)
        {
            var games = from?.Invoke(watched) == false ? Array.Empty<GameSession.WatchGame>() : watched.GamesToWatch;
            bool mine = watched.HumanPlaysToday;
            if (mine)
            {
                // Your own live game is written down after the others, so the plain day is one with yours live.
                var (l0, p0) = plain.BeginLiveDay(); var a0 = plain.FinishLiveDay(l0, p0);
                if (games.Count > 0) watched.AskToWatch(games[d % games.Count]);
                var (own, p1) = watched.BeginLiveDay();
                own!.Finish();
                if (games.Count > 0) { Assert.NotNull(watched.WatchedGame); watched.EnterWatch(); Assert.True(watched.Watching); while (watched.WatchedGame!.Step()) { } seen++; both++; }
                var b0 = watched.FinishLiveDay(own, p1);
                Assert.Equal(After(plain, a0), After(watched, b0));
            }
            else
            {
                var a = plain.AdvanceDay();
                if (games.Count > 0)
                {
                    var pick = games[d % games.Count];
                    watched.AskToWatch(pick);
                    var p1 = watched.BeginWatchDay();
                    var live = watched.WatchedGame;
                    Assert.NotNull(live);
                    Assert.Same(pick.Home, live!.Result.Home.Team);
                    watched.EnterWatch();
                    if (d % 2 == 0) while (live.Step()) { }   // the other nights he leaves before the end
                    var b = watched.FinishLiveDay(null, p1);
                    Assert.Contains(live.Result, b);
                    Assert.False(watched.Watching); Assert.Null(watched.WatchedGame); Assert.Null(watched.WatchAsked);
                    Assert.Equal(After(plain, a), After(watched, b));
                    seen++;
                }
                else Assert.Equal(After(plain, a), After(watched, watched.AdvanceDay()));
            }
        }
        _out.WriteLine($"{seen} games watched, {both} on a night of your own, to {plain.Today}");
        return seen;
    }

    [Fact]
    public void The_autumn_is_the_same_watched_or_not() =>
        Assert.True(SameDays(GameSession.NewGame(583, 5, null), GameSession.NewGame(583, 5, null), 75) > 40);   // the cup's knockouts among them

    [Fact]
    public void So_are_the_playoffs()
    {
        var (a, b) = Twins(s => { while (s.Phase != SessionPhase.Postseason) s.AdvanceDay(); });
        Assert.True(SameDays(a, b, 80) > 25);
    }

    [Fact]
    public void A_college_coach_can_watch_the_nba()
    {
        GameSession New()
        {
            var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
            return GameSession.NewGame(31, world.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech")).Id, null);
        }
        Assert.True(SameDays(New(), New(), 40) > 15);
    }

    [Fact]
    public void A_day_that_goes_by_drops_the_game_you_asked_for()
    {
        var s = GameSession.NewGame(583, 5, null);
        Assert.Empty(s.GamesToWatch);   // preseason
        while (s.GamesToWatch.Count == 0) s.AdvanceDay();
        s.AskToWatch(s.GamesToWatch[0]);
        s.AdvanceDay();
        Assert.Null(s.WatchAsked); Assert.Null(s.WatchedGame);
    }

    /// <summary>One career played as far as <paramref name="to"/>, and its save opened twice.</summary>
    private static (GameSession, GameSession) Twins(Action<GameSession> to)
    {
        var dir = Path.Combine(Path.GetTempPath(), "hw-run583-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "a.hwsave"), copy = Path.Combine(dir, "b.hwsave");
        var s = GameSession.NewGame(583, 5, path);
        to(s); s.SaveNow();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Copy(path, copy);
        return (GameSession.Load(path), GameSession.Load(copy));
    }

    /// <summary>To the last step of the summer of <paramref name="year"/>, an NBA career with no national job.</summary>
    private static void LastStep(GameSession s, int year)
    {
        for (int guard = 0; guard < 4000; guard++)
        {
            if (s.Phase != SessionPhase.Offseason) { s.AdvanceDay(); continue; }
            if (s.Offseason!.Phase == OffseasonPhase.FreeAgency && s.Today.Year == year) return;
            s.AdvanceOffseason();
        }
        throw new InvalidOperationException();
    }

    private static string Cup(WorldCupRecord r) => string.Join("\n", r.Games) + r.Gold + r.Silver + r.Bronze + string.Join(",", r.Lines!.Select(l => $"{l.PlayerId}:{l.Pts}")) + string.Join(",", r.Injuries);

    [Theory]
    [InlineData(2027)]
    [InlineData(2028)]
    public void The_summers_tournament_is_the_one_you_watched(int year)
    {
        var (plain, s) = Twins(x => LastStep(x, year));
        s.StopToWatch = true;
        Assert.Equal(year == 2027 ? "World Cup" : "Olympics", s.TournamentThisSummer);
        Assert.Null(s.SummerToWatch);
        s.AdvanceOffseason();
        Assert.True(s.StoppedToWatch);
        Assert.Equal(SessionPhase.Offseason, s.Phase);
        var tired = s.League.Teams.SelectMany(t => t.Roster).Select(p => (p.Tired, p.TiredTip, p.TiredOn)).ToList();
        var show = s.SummerToWatch!;
        Assert.True(show.Whole);
        _out.WriteLine($"{show.Title}: {show.Games.Count} games, {show.Games[0].Day} to {show.Games[^1].Day}");
        foreach (var g in new[] { show.Games[0], show.Games[show.Games.Count / 2], show.Games.First(x => x.Round == WorldCup.SemiRound), show.Games[^1] })
        {
            var live = s.WatchSummerGame(g)!;
            Assert.Equal(show.Title, s.LiveTournamentTitle);
            var night = s.LiveNationalNight(g.HomeName)!;
            live.Finish();
            var (line, crown) = s.LiveNationalResult(live.Result.Home.Points > live.Result.Away.Points, g.HomeName, g.AwayName, live.Result.Home.Points, live.Result.Away.Points);
            _out.WriteLine($"{night.Tip} -> {line} {crown}");
            Assert.Equal((g.HomePts, g.AwayPts), (live.Result.Home.Points, live.Result.Away.Points));
            s.EndSummerGame();
            Assert.False(s.Watching); Assert.Null(s.LiveNational); Assert.Null(s.LiveTournamentTitle);
        }
        Assert.Equal(tired, s.League.Teams.SelectMany(t => t.Roster).Select(p => (p.Tired, p.TiredTip, p.TiredOn)));

        plain.AdvanceOffseason(); s.AdvanceOffseason();
        Assert.NotEqual(SessionPhase.Offseason, s.Phase); Assert.False(s.StoppedToWatch);
        WorldCupRecord Last(GameSession x) => year == 2027 ? x.World.International.WorldCups[^1] : x.World.International.Olympics[^1];
        Assert.Equal(show.Games.Select(g => (g.Home, g.Away, g.HomePts, g.AwayPts)), Last(s).Games.Select(g => (g.Home, g.Away, g.HomePts, g.AwayPts)));
        Assert.Equal(Cup(Last(plain)), Cup(Last(s)));
        for (int d = 0; d < 25; d++) Assert.Equal(After(plain, plain.AdvanceDay()), After(s, s.AdvanceDay()));
    }

    [Fact]
    public void With_your_nation_in_it_the_games_come_as_far_as_your_next_one()
    {
        var (s, nation) = Run327TournamentLiveTests.HeldAtTheOpener(null);
        var job = s.NationalJobState;
        s.AdvanceOffseason();   // your first game
        var show = s.SummerToWatch!;
        Assert.False(show.Whole);
        var next = s.MyTournamentNext!;
        Assert.All(show.Games, g => Assert.True(g.Day <= next.Next!.Day));
        var mine = Assert.Single(show.Games, g => g.Mine);
        Assert.Null(s.WatchSummerGame(mine));
        var other = show.Games.Last(g => !g.Mine);
        double[] Legs() => next.NextHome!.Roster.Concat(next.NextAway!.Roster).Select(p => p.Tired).ToArray();
        var before = Legs();
        var live = s.WatchSummerGame(other)!;
        live.Finish(); s.EndSummerGame();
        Assert.Equal((other.HomePts, other.AwayPts), (live.Result.Home.Points, live.Result.Away.Points));
        Assert.Equal(before, Legs());   // your next game finds its men as they were
        Assert.Same(next, s.MyTournamentNext);
        int guard = 0;
        while (s.InSummerTournament && guard++ < 20) s.AdvanceOffseason();
        var rec = s.World.International.WorldCups[^1];
        foreach (var g in show.Games) Assert.Contains(rec.Games, x => (x.Home, x.Away, x.HomePts, x.AwayPts) == (g.Home, g.Away, g.HomePts, g.AwayPts));
        Assert.Contains(rec.Games, x => x.Home == nation.Code || x.Away == nation.Code);
        Assert.Empty(job.Games);
    }

    [Fact]
    public void Out_of_work_your_old_clubs_game_is_one_to_watch()
    {
        var s = GameSession.NewGame(583, 5, null);
        while (s.Today < s.OpeningNight.AddDays(3)) s.AdvanceDay();
        s.Resign();
        Assert.False(s.Employed);
        while (s.GamesToWatch.All(g => g.Home != s.HumanTeam && g.Away != s.HumanTeam)) s.AdvanceDay();
        s.AskToWatch(s.GamesToWatch.First(g => g.Home == s.HumanTeam || g.Away == s.HumanTeam));
        var played = s.BeginWatchDay();
        Assert.NotNull(s.WatchedGame);
        s.EnterWatch(); s.FinishLiveDay(null, played);
        Assert.Null(s.WatchedGame);
    }

    [Fact]
    public void A_job_offer_waiting_is_answered_before_the_season_not_at_the_stop()
    {
        var (s, _) = Twins(x => LastStep(x, 2027));
        s.StopToWatch = true;
        s.Job.Vacancies.Add(new Hardwood.Core.Jobs.Vacancy { TeamId = s.League.Teams.First(t => t != s.HumanTeam).Id, Status = "offered" });
        s.AdvanceOffseason();
        Assert.False(s.StoppedToWatch);
    }
}
