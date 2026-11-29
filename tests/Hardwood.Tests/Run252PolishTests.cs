using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 252, the polish run.</summary>
public class Run252PolishTests
{
    private readonly ITestOutputHelper _out;
    public Run252PolishTests(ITestOutputHelper output) => _out = output;

    // Every pairing's meetings split as evenly as they can (4 → 2–2, 2 → 1–1, 3 → 2–1), and every team hosts 41.
    private void AssertEven(League league, List<ScheduledGame> schedule, string label)
    {
        foreach (var t in league.Teams)
        {
            Assert.Equal(82, schedule.Count(g => g.Home == t || g.Away == t));
            Assert.Equal(41, schedule.Count(g => g.Home == t));
        }
        var lopsided = schedule
            .GroupBy(g => g.Home.Id < g.Away.Id ? (g.Home.Id, g.Away.Id) : (g.Away.Id, g.Home.Id))
            .Select(p => (p.Key, a: p.Count(g => g.Home.Id == p.Key.Item1), b: p.Count(g => g.Home.Id == p.Key.Item2)))
            .Where(p => Math.Abs(p.a - p.b) > 1).ToList();
        _out.WriteLine($"{label}: {lopsided.Count} lopsided pairings");
        Assert.Empty(lopsided);
    }

    [Theory]
    [InlineData(31UL)]
    [InlineData(2026UL)]
    [InlineData(77UL)]
    public void H254_the_nba_splits_every_pairing_home_and_away_with_the_cup(ulong seed)
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026);
        var s = GameSession.NewGame(seed, probe.Teams[0].Id, null);
        Assert.NotNull(s.Cup);
        AssertEven(s.League, s.Schedule.ToList(), $"seed {seed}");
        // The cup's group games are still found on their nights, with their hosts (two home games each).
        var cupGames = s.Cup!.GroupGames.Select(i => s.Schedule[i]).ToList();
        Assert.Equal(48, cupGames.Count);
        Assert.All(s.League.Teams, t => Assert.True(cupGames.Count(g => g.Home == t) is 1 or 2));
    }

    [Theory]
    [InlineData(30, 1UL)]
    [InlineData(30, 9UL)]
    [InlineData(32, 4UL)]
    [InlineData(32, 55UL)]
    public void H254_plain_leagues_split_every_pairing_too(int clubs, ulong seed)
    {
        var league = new League { Name = "Test" };
        int div = clubs == 30 ? 5 : 4;
        for (int i = 0; i < clubs; i++)
            league.Teams.Add(new Team { Id = i + 1, City = $"C{i}", Name = $"N{i}", Abbreviation = $"T{i}", Conference = i < clubs / 2 ? Conference.East : Conference.West, Division = $"D{i / div}" });
        AssertEven(league, ScheduleBuilder.Build(league, new DateOnly(2026, 10, 21), new Rng(seed)), $"{clubs} clubs, seed {seed}");
    }
    [Fact]
    public void H258_a_senior_whose_college_career_is_over_is_not_flagged_as_unhappy()
    {
        var (_, world0) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(9, 2026, GameSession.DefaultFullSim);
        int id = world0.College!.Programs.First(p => p.FullName.StartsWith("George Mason")).Id;
        var s = GameSession.NewGame(9, id, null);
        var c = s.World.College!;
        var senior = c.FinalYear(s.HumanTeam).First();
        var young = s.HumanTeam.Roster.First(p => !c.FinalYear(s.HumanTeam).Contains(p));
        senior.Morale = 20; young.Morale = 20;
        bool Flagged(Player p) => Hardwood.Core.Guide.Assistant.Tasks(s, Hardwood.Core.Guide.GuideStage.Beginner, new Hardwood.Core.Guide.GuideProgress())
            .Any(t => t.Key.StartsWith("morale-") && t.Key.Split('-')[1].Split('.').Contains(p.Id.ToString()));
        // The season still running: both need you.
        Assert.False(s.CollegeCareerOver(senior));
        Assert.True(Flagged(senior));
        // The title decided: the senior's career is over (he leaves in the summer); the younger player still needs a talk.
        c.Season.ChampionId = c.Programs[0].Id;
        Assert.True(s.CollegeCareerOver(senior));
        Assert.False(s.CollegeCareerOver(young));
        Assert.False(Flagged(senior));
        Assert.True(Flagged(young));
        Assert.Null(s.MoodStats(senior));
    }
}

public class Run252RatingProbe
{
    private readonly ITestOutputHelper _out;
    public Run252RatingProbe(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Probe_top_real_ratings()
    {
        if (Environment.GetEnvironmentVariable("HW_RUN252_PROBE") != "1") return;
        foreach (var r in Hardwood.Core.RealWorld.RealPlayers.Rate().OrderByDescending(r => r.Score).Take(25))
            _out.WriteLine($"{r.Line.Name,-28} score {r.Score:F1} per36 {r.Per36:F1} mpg {r.Minutes:F1} min {r.Rates["Min"]:F0} pts36 {r.Rates["PTS"]:F1} cur {r.Line.Cur?[0]}");
    }
}

public class Run252HallProbe
{
    private readonly ITestOutputHelper _out;
    public Run252HallProbe(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Probe_hall_over_a_long_run()
    {
        if (Environment.GetEnvironmentVariable("HW_RUN252_PROBE") != "1") return;
        var league = Legacy.Rules(new WorldGenerator(new Rng(77)).Generate("L", 2026, new DateOnly(2026, 10, 1)));
        var career = new Career(new Rng(9));
        for (int i = 0; i < 16; i++)
        {
            career.PlaySeason(league);
            _out.WriteLine($"after {i + 1}: hall {league.HallOfFame.Count}, pending {league.HallPending.Count} [{string.Join(",", league.HallPending.Values)}], season {league.Season}");
        }
    }
}
