using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 390: hunt 70's fixable Mediums and Lows. H529 (the NBA Cup's messages named the next round over the last
/// round's results), H530 (veterans of 33+ read as still growing), H533 (a pyramid champion's verdict repeated the result),
/// H534 and H532 are on the pages (layout gate); H528 is on the Team page (`Run390TeamPayrollTests`).</summary>
public class Run390HuntSeventyTests
{
    private readonly ITestOutputHelper _out;
    public Run390HuntSeventyTests(ITestOutputHelper output) => _out = output;

    private static int Club(ulong seed, int rank)
    {
        var (probe, _) = RealWorldData.NewWorld(seed, 2026);
        return probe.Teams.OrderByDescending(t => QuickSim.Strength(t)).ElementAt(rank).Id;
    }

    /// <summary>H529 (panel: Tyrell): "The NBA Cup: the final — 76ers 117-111 Knicks" was a semi-final. The message now says the
    /// round is set and leads with the next game; the results follow under their own round's name.</summary>
    [Fact]
    public void H529_the_cup_messages_lead_with_the_next_round_and_name_the_round_played()
    {
        var s = GameSession.NewGame(31, Club(31, 2), null);
        s.Job.Current!.TargetWins = 0;
        var (_, _, _, final) = NbaCup.KnockoutNights(2026);
        while (s.Today <= final) s.AdvanceDay();
        var semis = Assert.Single(s.Inbox, m => m.Title == $"The {NbaCup.Name}: the semi-finals are set");
        var fin = Assert.Single(s.Inbox, m => m.Title == $"The {NbaCup.Name}: the final is set");
        _out.WriteLine(semis.Body + "\n\n" + fin.Body);
        Assert.StartsWith($"Next, in {NbaCup.Venue}:", semis.Body);
        Assert.Contains("\n\nThe quarter-finals:\n", semis.Body);
        Assert.StartsWith($"Next, in {NbaCup.Venue}:", fin.Body);
        Assert.Contains("\n\nThe semi-finals:\n", fin.Body);
        // The next game's line is the unplayed tie (no score), the round played has scores.
        var firstNext = fin.Body.Split('\n')[1];
        Assert.Contains(" v ", firstNext);
        Assert.DoesNotContain(s.Inbox, m => m.Title == $"The {NbaCup.Name}: the final" || m.Title == $"The {NbaCup.Name}: the semi-finals");
    }

    /// <summary>H530 (panel: Priya): Durant (38) at 163 / 167, LeBron (41) at 158 / 160. From 33 a player is at his ceiling.</summary>
    [Fact]
    public void H530_real_veterans_of_33_and_over_start_at_their_ceiling()
    {
        var (league, _) = RealWorldData.NewWorld(77, 2026);
        var day = new DateOnly(2026, 10, 1);
        var vets = league.Teams.SelectMany(t => t.Roster).Where(p => p.Age(day) >= DevelopmentEngine.SettledAge).ToList();
        Assert.True(vets.Count > 10, $"{vets.Count} veterans");
        Assert.All(vets, p => Assert.Equal(p.CurrentAbility, p.PotentialAbility));
        // Younger players keep their headroom.
        Assert.Contains(league.Teams.SelectMany(t => t.Roster), p => p.Age(day) <= 24 && p.PotentialAbility > p.CurrentAbility);
        _out.WriteLine(string.Join(", ", vets.OrderByDescending(p => p.CurrentAbility).Take(5).Select(p => $"{p.Name} {p.Age(day)} {p.CurrentAbility}/{p.PotentialAbility}")));
    }

    [Fact]
    public void H530_generated_veterans_have_no_headroom_and_the_stream_does_not_move()
    {
        var day = new DateOnly(2026, 10, 1);
        var a = new PlayerGenerator(new Rng(9));
        var b = new PlayerGenerator(new Rng(9));
        var old = a.Generate(Position.SF, 120, 35, day);
        Assert.Equal(old.CurrentAbility, old.PotentialAbility);
        b.Generate(Position.SF, 120, 30, day);
        // The next player drawn after a 35-year-old and after a 30-year-old is the same player: the headroom draw is still made.
        var na = a.Generate(Position.PG, 100, 20, day); var nb = b.Generate(Position.PG, 100, 20, day);
        Assert.Equal(nb.PotentialAbility, na.PotentialAbility);
        Assert.Equal(nb.Name, na.Name);
    }

    [Fact]
    public void H530_a_summer_settles_a_veteran_at_his_ability()
    {
        var p = new PlayerGenerator(new Rng(3)).Generate(Position.C, 140, 31, new DateOnly(2026, 10, 1));
        p.PotentialAbility = p.CurrentAbility + 6;
        var dev = new DevelopmentEngine(new Rng(5));
        dev.Develop(p, p.BirthDate.AddYears(34).AddDays(10), 30);
        Assert.Equal(p.CurrentAbility, p.PotentialAbility);
        var young = new PlayerGenerator(new Rng(3)).Generate(Position.C, 120, 21, new DateOnly(2026, 10, 1));
        young.PotentialAbility = young.CurrentAbility + 30;
        dev.Develop(young, young.BirthDate.AddYears(22).AddDays(10), 30);
        Assert.True(young.PotentialAbility > young.CurrentAbility);
    }

    /// <summary>H533: "Result: stayed up, won the championship, but only division winners go up … is delighted: the team stayed
    /// up, won the championship, but only division winners go up". The verdict names the title only.</summary>
    [Fact]
    public void H533_a_pyramid_champions_verdict_does_not_repeat_the_result()
    {
        var league = new WorldGenerator(new Rng(77)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        var team = league.Teams[3]; team.Owner.Patience = 10; team.Owner.Ambition = 10;
        var clubs = Enumerable.Range(1, 32).Select(i => new Team { Id = 1000 + i, City = "C" + i, Name = "N" + i, Abbreviation = "A" + i, Conference = Conference.East, Division = "D" + (i % 4) }).ToList();
        var ctx = new LeagueContext("National League Two", clubs, 62, 8, false, null, 0, PyramidLevel: 4);
        Assert.True(ctx.DivisionFormat);
        var job = new JobState
        {
            Confidence = 60, HiredSeason = 2025, SeasonStartSeason = 2026, SeasonStartConfidence = 60,
            Current = new Expectations { Season = 2026, Goal = SeasonGoal.Title, TargetWins = 36, TeamId = team.Id, Survive = true },
        };
        var body = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.Title, 44, 18, new Dictionary<int, PlayerSeasonStats>(), new DateOnly(2027, 6, 20), 2026).body;
        _out.WriteLine(body);
        Assert.Contains("Result: stayed up, won the championship, but only division winners go up", body);
        Assert.Contains("is delighted: the team won the championship.", body);
        Assert.Equal(1, body.Split("only division winners go up").Length - 1);
    }
}
