using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.JobMarket;

/// <summary>U1 (run 477, the USA depth plan's "Gaps added Dec 18"; H651, H645, H594, H652's rest): a fair job market. A coach
/// sacked low down, or a newcomer out of work, hears from clubs at his own level; an NBA bench needs a real reputation; a new
/// NBA coach is judged on his own games.</summary>
public class FairJobMarketTests
{
    private readonly ITestOutputHelper _out;
    public FairJobMarketTests(ITestOutputHelper output) => _out = output;

    private static Team Tier(GameSession s, int level) =>
        s.World.Competitions.First(c => c.Profile.Kind == CompetitionKind.Domestic && UsaPyramid.Level(c.Key) == level).Clubs.OrderBy(t => t.Id).First();

    [Theory]
    [InlineData(2026UL)]
    [InlineData(31UL)]
    [InlineData(77UL)]
    public void A_coach_sacked_in_tier_5_is_a_long_shot_for_every_NBA_bench_and_wanted_at_his_own_level(ulong seed)
    {
        var (league, _) = RealWorldData.NewWorld(seed);
        var probe = GameSession.NewGame(seed, league.Teams[0].Id, null);
        int tier5 = Tier(probe, 5).Id;
        var s = GameSession.NewGame(seed, tier5, null);
        s.Coach.Reputation = 25;   // Sam's Bridgeport coach was 24 when sacked; Dallas's 25
        s.Fire();
        Assert.False(s.Employed);
        Assert.Equal(5, s.SackedFromLevel);

        var nba = s.League.Teams.Select(t => (t, c: s.HireChanceFor(t))).OrderByDescending(x => x.c).ToList();
        _out.WriteLine($"seed {seed}: best NBA chance {nba[0].t.FullName} {nba[0].c:P1}");
        Assert.All(nba, x => Assert.True(x.c < 0.06, $"{x.t.FullName} {x.c:P1}"));
        Assert.All(nba, x => Assert.Equal("long shot", GameSession.HireOdds(x.c)));

        // Clubs at his own level and the weaker leagues abroad still want him.
        var low = s.World.Clubs.Where(t => s.PyramidLevelOf(t) is >= 3 and <= 5).Select(s.HireChanceFor).Count(c => c >= 0.3);
        _out.WriteLine($"tiers 3-5 at 30%+: {low}");
        Assert.True(low >= 20, $"{low}");

        // Rebuilt, the NBA listens again: the bar is reputation, not a ban.
        s.Coach.Reputation = 70;
        Assert.Contains(s.League.Teams, t => s.HireChanceFor(t) >= 0.3);
    }

    [Theory]
    [InlineData(77UL, "CHA")]
    [InlineData(31UL, "MIA")]
    [InlineData(2026UL, "POR")]
    public void An_out_of_work_start_opens_no_NBA_job_at_good_chance(ulong seed, string anchor)
    {
        var (probe, _) = RealWorldData.NewWorld(seed);
        int id = probe.Teams.First(t => t.Abbreviation == anchor).Id;
        var s = GameSession.NewGame(seed, id, null, outOfWork: true);
        var open = s.Job.Vacancies.Where(v => v.Status == "open").Select(v => s.FindTeam(v.TeamId)!).ToList();
        foreach (var t in open) _out.WriteLine($"{t.FullName} ({s.ContextOf(t).Name}) {s.HireChanceFor(t):P0}");
        Assert.InRange(open.Count, GameSession.FirstOpeningsMin, GameSession.FirstOpenings);
        Assert.DoesNotContain(open, t => s.PyramidLevelOf(t) == 1 && s.HireChanceFor(t) >= 0.3);
        Assert.All(s.League.Teams, t => Assert.NotEqual("good chance", GameSession.HireOdds(s.HireChanceFor(t))));
        // The jobs he is offered are ones he could get.
        Assert.Contains(open, t => s.HireChanceFor(t) >= GameSession.FirstOpeningChance);
        Assert.Contains("NBA clubs hire coaches with a name", s.StandingBarNote());

        // H651's case once the sacking rule has lapsed (no SackedFromLevel): reputation 25 is still a long shot for every NBA bench.
        Assert.Null(s.SackedFromLevel);
        s.Coach.Reputation = 25;
        Assert.All(s.League.Teams, t => Assert.True(s.HireChanceFor(t) < 0.06, $"{t.FullName} {s.HireChanceFor(t):P1}"));
    }

    [Fact]
    public void The_bar_follows_the_league_and_a_top_club_and_lets_a_name_through()
    {
        var (league, world) = RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var s = GameSession.NewGame(31, league.Teams.First(t => t.Abbreviation == "PHX").Id, null);
        var nba = s.League.Teams.Where(t => !s.IsTopClub(t)).First();
        Assert.Equal(GameSession.NbaBenchReputation, s.StandingBar(nba));
        // In work at an NBA club, another NBA bench isn't held to the bar (it's for the climb).
        s.Coach.Reputation = 30;
        Assert.Equal(1, s.StandingBarFactor(nba), 9);
        s.Fire();
        var t2 = Tier(s, 2); var t5 = Tier(s, 5);
        Assert.True(s.StandingBar(t2) < s.StandingBar(nba));
        Assert.True(s.StandingBar(t5) < s.StandingBar(t2));
        s.Coach.Reputation = GameSession.NbaBenchReputation;
        Assert.Equal(1, s.StandingBarFactor(nba), 9);
        s.Coach.Reputation = GameSession.NbaBenchReputation - 10;
        Assert.Equal(2 / (1 + Math.Exp(2)), s.StandingBarFactor(nba), 9);   // 10 below: about a quarter
        s.Coach.Reputation = GameSession.NbaBenchReputation - 20;
        Assert.Equal(2 / (1 + Math.Exp(4)), s.StandingBarFactor(nba), 9);   // 20 below: under 4%
        s.Coach.Reputation = 25;
        Assert.Equal(1, s.StandingBarFactor(t5), 9);
        // A top club wants more than a weak one in the same league.
        var top = s.League.Teams.First(s.IsTopClub);
        Assert.Equal(GameSession.NbaBenchReputation + GameSession.TopClubStandingBar, s.StandingBar(top));
        Assert.True(s.StandingBarFactor(top) < s.StandingBarFactor(nba));
        // At the bar the note is empty.
        s.Coach.Reputation = GameSession.NbaBenchReputation;
        Assert.Equal("", s.StandingBarNote());
    }

    [Fact]
    public void A_new_NBA_coach_is_judged_on_his_own_games()
    {
        var (league, _) = RealWorldData.NewWorld(9);
        var s = GameSession.NewGame(9, league.Teams.First(t => t.Abbreviation == "IND").Id, null);
        for (int i = 0; i < 60 && s.Phase != SessionPhase.RegularSeason; i++) s.AdvanceDay();
        for (int i = 0; i < 40; i++) s.AdvanceDay();
        var club = s.League.Teams.First(t => t != s.HumanTeam);
        var rec = s.Standings[club];
        Assert.Equal((rec.Wins, rec.Losses), s.RecordUnderCoach(club));   // no hire this season: the season's record

        // Hired three weeks ago: only the games since count.
        var since = s.Today.AddDays(-21);
        s.Job.CoachSince[club.Id] = since;
        var games = s.Schedule.Where(g => g.Date > since && (g.Home == club || g.Away == club) && s.Results.ContainsKey(g.Index)).ToList();
        int w = games.Count(g => g.Home == club ? s.Results[g.Index].Home.Points > s.Results[g.Index].Away.Points
                                                 : s.Results[g.Index].Away.Points > s.Results[g.Index].Home.Points);
        var mine = s.RecordUnderCoach(club);
        _out.WriteLine($"{club.FullName}: season {rec.Wins}-{rec.Losses}, under the new coach {mine.Wins}-{mine.Losses}");
        Assert.Equal((w, games.Count - w), mine);
        Assert.True(mine.Wins + mine.Losses < rec.Wins + rec.Losses);

        // A hire before opening night is the season's record again.
        s.Job.CoachSince[club.Id] = s.Schedule.Min(g => g.Date).AddDays(-3);
        Assert.Equal((rec.Wins, rec.Losses), s.RecordUnderCoach(club));
    }

    /// <summary>Probe for the run file: a tier-5 coach sacked at reputation 25 plays the market until hired. Set HW_U1_PROBE=1.</summary>
    [Fact]
    public void Probe_first_job_after_a_tier_5_sacking()
    {
        if (Environment.GetEnvironmentVariable("HW_U1_PROBE") != "1") return;
        foreach (var seed in new ulong[] { 2026, 31, 77 })
        {
            var (league, _) = RealWorldData.NewWorld(seed);
            var probe = GameSession.NewGame(seed, league.Teams[0].Id, null);
            var s = GameSession.NewGame(seed, Tier(probe, 5).Id, null);
            for (int i = 0; i < 70; i++) s.AdvanceDay();
            s.Coach.Reputation = 25;
            s.Fire();
            string first = "none";
            for (int d = 0; d < 400 && !s.Employed; d++)
            {
                foreach (var v in s.Job.Vacancies.Where(v => v.Status == "open").ToList())
                    s.Apply(v.TeamId);
                if (s.Job.Vacancies.FirstOrDefault(v => v.Status == "offered") is { } o && first == "none")
                {
                    var t = s.FindTeam(o.TeamId)!;
                    first = $"{t.FullName} ({s.ContextOf(t).Name}, level {s.PyramidLevelOf(t)}) on {s.Today}";
                    s.AcceptOffer(o.TeamId);
                }
                if (!s.Employed) s.AdvanceDay();
            }
            _out.WriteLine($"seed {seed}: first offer {first}");
        }
    }
}
