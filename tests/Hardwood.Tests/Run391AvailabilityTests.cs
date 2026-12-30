using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 391 (H357, approved by Danny #1613; panel: Priya, hunt 59): nearly everyone played all 82 games. A real-world
/// NBA season had 177-189 players at 82 (real 2024-25: 11 of 569; 2025-26: 18), its 30+ minute men averaged 77 games, and a
/// club lost 34-42 games to injury (real 2024-25: 273-536). Two causes: about 7 injuries a club, most healed before the next
/// game; and a computer coach never sat a fit man. Now the pros get hurt about three and a half times as often (the long
/// injuries about twice as often), a knock costs at least the next game, and a computer coach sits his ninth and tenth men
/// some nights and rests his veterans and his two best now and then (October to March). College keeps its own rate, and
/// your own club is never rested for you.</summary>
public sealed class Run391AvailabilityTests
{
    private readonly ITestOutputHelper _out;
    public Run391AvailabilityTests(ITestOutputHelper output) => _out = output;

    /// <summary>The engine as it was before run 391.</summary>
    private static EngineConfig Old() => new()
    {
        InjuryBaseRate = 0.011, SevereInjuryWeightScale = 1.0, InjuryMinDays = 1,
        CoachDecisionChance = 0, VeteranRestBase = 0, VeteranRestPerYear = 0, VeteranRestMax = 0, StarRestChance = 0,
    };

    private sealed record Availability(int AtAll82, int Played, double HeavyMeanGames, double InjuriesAClub);

    private static Availability Season(EngineConfig cfg, ulong seed)
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026);
        var rng = new Rng(seed ^ 0xABCDEF);
        var schedule = ScheduleBuilder.Build(league, new DateOnly(2026, 10, 21), rng);
        var games = new SeasonSimulator(rng, cfg).Run(league, schedule).RegularSeason;
        var gp = new Dictionary<Player, (int g, double min)>();
        foreach (var g in games)
        foreach (var box in new[] { g.Home, g.Away })
        foreach (var l in box.Lines.Where(l => l.Seconds > 0))
        {
            var t = gp.GetValueOrDefault(l.Player);
            gp[l.Player] = (t.g + 1, t.min + l.Minutes);
        }
        var heavy = gp.Values.Where(v => v.min / v.g >= 30).Select(v => (double)v.g).ToList();
        return new(gp.Values.Count(v => v.g >= 82), gp.Count, heavy.Average(), games.Sum(g => g.Injuries.Count) / (double)league.Teams.Count);
    }

    [Fact]
    public void Few_pros_play_all_82_games_now()
    {
        var old = Season(Old(), 77);
        var now = Season(EngineConfig.Default, 77);
        _out.WriteLine($"old: {old.AtAll82} of {old.Played} at 82; 30+ mpg average {old.HeavyMeanGames:0.0} games; {old.InjuriesAClub:0.0} injuries a club");
        _out.WriteLine($"now: {now.AtAll82} of {now.Played} at 82; 30+ mpg average {now.HeavyMeanGames:0.0} games; {now.InjuriesAClub:0.0} injuries a club");
        Assert.True(old.AtAll82 >= 120, $"the old engine had {old.AtAll82} at 82");
        Assert.InRange(now.AtAll82, 5, 30);          // real: 11 (2024-25) and 18 (2025-26)
        Assert.InRange(now.HeavyMeanGames, 55, 74);  // was 77; D90 (run 427): knocks last longer, 59-62
        Assert.InRange(now.InjuriesAClub, 15, 35);   // was about 7
    }

    /// <summary>A computer club on a night in November with someone sitting, and who sits.</summary>
    private static (Team team, DateOnly day, HashSet<Player> sits) ARestNight(League league, Func<Team, DateOnly, HashSet<Player>, bool> want)
    {
        var cfg = EngineConfig.Default;
        foreach (var team in league.Teams.OrderBy(t => t.Id))
            for (var day = new DateOnly(2026, 11, 1); day < new DateOnly(2026, 12, 31); day = day.AddDays(1))
            {
                var healthy = Lineups.BestFirst(team.Roster.Where(p => p.IsAvailable(day))).ToList();   // run 588 (H998): the engine's own order
                var sits = Lineups.Sits(team, healthy, day, cfg);
                if (sits.Count > 0 && want(team, day, sits)) return (team, day, sits);
            }
        throw new InvalidOperationException("no rest night found");
    }

    [Fact]
    public void A_computer_coach_sits_men_only_where_he_may()
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026);
        var cfg = EngineConfig.Default;
        var (team, day, sits) = ARestNight(league, (_, _, _) => true);
        var healthy = Lineups.BestFirst(team.Roster.Where(p => p.IsAvailable(day))).ToList();   // run 588 (H998): the engine's own order
        _out.WriteLine($"{team.Abbreviation} {day}: {string.Join(", ", sits.Select(p => $"{p.Name} ({p.Age(day)}, #{healthy.IndexOf(p) + 1})"))}");

        // The same night always gives the same answer, and no draw is taken from any stream.
        Assert.Equal(sits, Lineups.Sits(team, healthy, day, cfg));
        Assert.Equal(healthy.Count - sits.Count, Lineups.Dressed(team, day, cfg).Count);
        Assert.Equal(healthy.Count, Lineups.Dressed(team, day).Count);   // the old call: nobody rested
        Assert.All(sits, p => Assert.True(healthy.IndexOf(p) < 10));      // the top ten only

        // H571 (run 508): your club rests by the same rule while the rotation is your assistant's, whoever picks the tactics.
        team.Coach = new Coach();
        Assert.Equal(sits, Lineups.Sits(team, healthy, day, cfg));
        team.Tactic.Auto = false;
        Assert.Equal(sits, Lineups.Sits(team, healthy, day, cfg));
        team.Tactic.Auto = true;
        team.Coach = null;
        // Never: a coach's own rotation (yours included), a computer coach who picks by hand, the spring, a national side,
        // or a side left with nine.
        team.Tactic.Auto = false;
        Assert.Empty(Lineups.Sits(team, healthy, day, cfg));
        team.Tactic.Auto = true;
        team.DepthChart = new DepthChart { Starters = healthy.Take(5).Select(p => p.Id).ToList(), MinutesTargets = healthy.Take(9).ToDictionary(p => p.Id, _ => 26.0) };
        Assert.Empty(Lineups.Sits(team, healthy, day, cfg));
        Assert.False(Lineups.AssistantRests(team));
        team.Coach = new Coach();
        Assert.Empty(Lineups.Sits(team, healthy, day, cfg));   // your own minutes: resting is your call
        team.Coach = null;
        team.DepthChart = null;
        Assert.True(Lineups.AssistantRests(team));
        foreach (var month in new[] { 4, 5, 9 })
            Assert.Empty(Lineups.Sits(team, healthy, new DateOnly(day.Year + (month < 10 ? 1 : 0), month, Math.Min(day.Day, 28)), cfg));
        string division = team.Division;
        team.Division = "FIBA";
        Assert.Empty(Lineups.Sits(team, healthy, day, cfg));
        team.Division = division;
        Assert.Empty(Lineups.Sits(team, healthy.Take(9).ToList(), day, cfg));
        Assert.True(healthy.Count - Lineups.Sits(team, healthy.Take(10).ToList(), day, cfg).Count >= 9);
        Assert.Empty(Lineups.Sits(team, healthy, day, Old()));
    }

    [Fact]
    public void The_engine_starts_the_five_the_page_shows_on_a_rest_night()
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026);
        // A night one of the five who would start sits.
        var (team, day, sits) = ARestNight(league, (t, d, s) => Lineups.StartingFive(t, d).Any(s.Contains));
        var away = league.Teams.First(t => t != team);
        var page = TacticSetups.StartingFive(team, day, EngineConfig.Default);
        var plain = TacticSetups.StartingFive(team, day);
        Assert.NotEqual(plain.Select(p => p.Id).OrderBy(i => i), page.Select(p => p.Id).OrderBy(i => i));
        Assert.DoesNotContain(page, sits.Contains);

        var r = new GameSimulator().Simulate(team, away, league.Rules, 391, false, day);
        Assert.Equal(page.Select(p => p.Id).OrderBy(i => i), r.Home.Lines.Where(l => l.Started).Select(l => l.Player.Id).OrderBy(i => i));
        Assert.All(sits, p => Assert.Equal(0, r.Home.LineFor(p).Seconds));
        _out.WriteLine($"{team.Abbreviation} {day}: rests {string.Join(", ", sits.Select(p => p.Name))}; starts {string.Join(", ", page.Select(p => p.LastName))}");

        // Under college rules nobody rests: the plain five starts.
        foreach (var p in team.Roster) p.Injury = null;
        var c = new GameSimulator().Simulate(team, away, Rules.College, 392, false, day);
        Assert.Equal(plain.Select(p => p.Id).OrderBy(i => i), c.Home.Lines.Where(l => l.Started).Select(l => l.Player.Id).OrderBy(i => i));
    }

    [Fact]
    public void College_and_national_tournaments_keep_their_injury_rate()
    {
        var cfg = EngineConfig.Default;
        Assert.Equal(0.011, new InjuryEngine(cfg, college: true).BaseRate);
        Assert.Equal(0.011, cfg.TournamentInjuryBaseRate);
        Assert.Equal(0.04, new InjuryEngine(cfg).BaseRate);

        // A pro knock costs at least three days; college's shortest stay as they were.
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026);
        var p = league.Teams[0].Roster[0];
        var line = new PlayerLine { Player = p, Seconds = 36 * 60 };
        var day = new DateOnly(2026, 11, 10);
        int proShortest = int.MaxValue, collegeShortest = int.MaxValue;
        var hot = new EngineConfig { InjuryBaseRate = 5, CollegeInjuryBaseRate = 5 };   // every roll lands
        for (int i = 0; i < 400; i++)
        {
            p.Injury = null;
            var pro = new InjuryEngine(hot).Roll(p, line, day, new Rng((ulong)(1000 + i)));
            p.Injury = null;
            var col = new InjuryEngine(hot, college: true).Roll(p, line, day, new Rng((ulong)(1000 + i)));
            proShortest = Math.Min(proShortest, pro!.DaysOut(day));
            collegeShortest = Math.Min(collegeShortest, col!.DaysOut(day));
        }
        p.Injury = null;
        _out.WriteLine($"shortest: pro {proShortest} days, college {collegeShortest}");
        Assert.Equal(3, proShortest);
        Assert.Equal(1, collegeShortest);
    }
}
