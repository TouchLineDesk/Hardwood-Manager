using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 248, a polish run: hunt 35's new Mediums. H249 (a tier-5 coach's own season isn't "before you came"), H250 (a winning
/// season relegated on a tiebreak in the rebuild year is a final warning, not a sacking), H251 (former stars coach, and the
/// role reads in full and by the club's own titles).
/// </summary>
public class Run248HuntFixesTests
{
    private readonly ITestOutputHelper _out;
    public Run248HuntFixesTests(ITestOutputHelper output) => _out = output;
    private static readonly Dictionary<int, PlayerSeasonStats> None = new();

    [Fact]
    public void H249_a_lower_tier_coach_hired_before_his_season_is_judged_on_it()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var club = world[UsaPyramid.Tier5].Clubs.First();
        var s = GameSession.NewGame(2026, club.Id, null);
        Assert.Equal(5, s.MyLevel);
        // Hired in May, before this season's games (the New Haven case: hired May 8, his own 2028-29 season).
        s.Job.HiredOn = new DateOnly(s.League.Season, 5, 8);
        s.Job.HiredSeason = s.League.Season;
        Assert.False(s.HiredAfterSeason(), "no game of his club's season came before the hire");
        int guard = 0;
        while (s.MyGames().Count(g => g.Played) < 3 && guard++ < 120) s.AdvanceDay();
        Assert.False(s.HiredAfterSeason(), "mid-season, the season is his");

        // Hired after every one of the club's games: the record isn't his.
        var last = s.MyGames().Max(g => g.Date);
        s.Job.HiredOn = last.AddDays(1);
        Assert.True(s.HiredAfterSeason());
    }

    private static (LeagueContext ctx, Team team) GLeague()
    {
        var league = new WorldGenerator(new Rng(3)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        GameWorld.Generate(league, 3, Array.Empty<string>(), new DateOnly(2026, 10, 1));
        Board.EnsureOwnersAndCoaches(league, 3);
        var team = league.Teams.First();
        team.Owner.Patience = 19;
        return (new LeagueContext("NBA G League", league.Teams, 62, 16, false, null, -10, 2), team);
    }

    private static JobState Rebuild(double conf) => new()
    {
        Current = new Expectations { Season = 2027, Goal = SeasonGoal.Playoffs, TargetWins = 31 }, Confidence = conf,
        HiredSeason = 2026, ProtectedSeason = 2027, ProtectedReason = "rebuild", RebuildUsed = true,
    };

    [Fact]
    public void H250_relegated_on_a_tiebreak_after_meeting_the_target_is_a_final_warning()
    {
        var (ctx, team) = GLeague();
        var job = Rebuild(53);
        var (title, body, sacked) = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.Playoffs, 32, 30, None, new DateOnly(2028, 5, 7), 2027, relegated: true);
        _out.WriteLine(body);
        Assert.False(sacked, body);
        Assert.Equal("Season review", title);
        Assert.Contains("gone down again", body);
        Assert.Contains("final warning", body);
        Assert.True(job.Confidence >= 20, $"{job.Confidence}");

        // A board with real faith keeps him without a threat (the review).
        var (_, bodyFaith, sackedFaith) = Board.SeasonReview(Rebuild(95), new Coach(), ctx, team, SeasonGoal.Playoffs, 32, 30, None, new DateOnly(2028, 5, 7), 2027, relegated: true);
        Assert.False(sackedFaith, bodyFaith);
        Assert.DoesNotContain("final warning", bodyFaith);

        // Going down again on a losing record is still the sack (H238).
        var (_, body2, sacked2) = Board.SeasonReview(Rebuild(53), new Coach(), ctx, team, SeasonGoal.Develop, 27, 35, None, new DateOnly(2028, 5, 7), 2027, relegated: true);
        Assert.True(sacked2, body2);
        // ...and so is a winning record that missed the target.
        var high = Rebuild(53); high.Current!.TargetWins = 40;
        var (_, body3, sacked3) = Board.SeasonReview(high, new Coach(), ctx, team, SeasonGoal.Develop, 32, 30, None, new DateOnly(2028, 5, 7), 2027, relegated: true);
        Assert.True(sacked3, body3);
    }

    [Fact]
    public void H251_roles_read_in_full()
    {
        Assert.Equal("strength & conditioning coach", Staff.RoleWords(StaffRole.StrengthCoach));
        Assert.Equal("head scout", Staff.RoleWords(StaffRole.Scout));
        Assert.Equal("recruiting coordinator", Staff.RoleWords(StaffRole.Scout, college: true));
        Assert.Equal("assistant coach", Staff.RoleWords(StaffRole.AssistantCoach));
    }

    [Fact]
    public void H251_a_former_star_coaches_and_never_takes_the_fitness_post_or_the_scouting_desk()
    {
        var durant = new CareerTotals { Seasons = 20, Games = 1200, Points = 30_000, Mvps = 1 };
        var role = new CareerTotals { Seasons = 9, Games = 600, Points = 5_000 };
        Assert.True(SecondCareers.IsStar(durant));
        Assert.True(SecondCareers.IsStar(new CareerTotals { Seasons = 17, Games = 1100, Points = 9_000, Rebounds = 10_000, AllStars = 1 }));
        Assert.False(SecondCareers.IsStar(role));
        Assert.False(SecondCareers.IsStar(null));
        foreach (var r in new[] { StaffRole.StrengthCoach, StaffRole.Scout, StaffRole.Physio })
            Assert.False(SecondCareers.Fits(r, star: true), r.ToString());
        Assert.True(SecondCareers.Fits(StaffRole.AssistantCoach, star: true));
        Assert.True(SecondCareers.Fits(StaffRole.DevelopmentCoach, star: true));
        Assert.True(SecondCareers.Fits(StaffRole.StrengthCoach, star: false));
        Assert.False(SecondCareers.Fits(StaffRole.Physio, star: false));

        // In ToStaff, a star whose age only matches a strength coach on the market stays unplaced; a role player takes the job.
        var league = new WorldGenerator(new Rng(4)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        var today = new DateOnly(2027, 7, 1);
        Player Retiree(string last, CareerTotals c)
        {
            var p = new Player
            {
                Id = league.NextPlayerId++, FirstName = "Test", LastName = last, BirthDate = today.AddYears(-38).AddDays(-10),
                HeightCm = 200, WingspanCm = 210, WeightKg = 100, CurrentAbility = 90, PotentialAbility = 100, RookieSeason = 2010,
            };
            league.Retired.Add(p);
            league.Careers[p.Id] = new CareerTotals { PlayerId = p.Id, Seasons = c.Seasons, Games = c.Games, Points = c.Points, Mvps = c.Mvps };
            return p;
        }
        var star = Retiree("Starman", durant);
        var plain = Retiree("Plainfield", role);
        var book = new SecondCareerBook();
        SecondCareers.Enrol(league, book, 2027, _ => "", _ => null);
        var strength = new Staff { Id = 90_001, FirstName = "Gen", LastName = "Erated", BirthDate = today.AddYears(-38).AddDays(-20), Role = StaffRole.StrengthCoach };
        var placed = SecondCareers.ToStaff(league, book, new[] { strength }, today, id => league.Retired.FirstOrDefault(p => p.Id == id));
        var who = Assert.Single(placed);
        Assert.Equal(plain.Id, who.Who.PlayerId);
        Assert.Null(book.Of(star.Id)!.Job);
    }
}
