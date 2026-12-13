using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// H465 (Coach Dale: "I told a boy from Georgia that Des Moines was close to home, and the pitch landed"): a pitch he
/// cares about lands only as well as it is true here. A false one backfires like a wrong pitch; half true lands as usual.
/// With H362: a recruit who cares most about staying close to home signs closer to home.
/// </summary>
public class HonestPitchTests(ITestOutputHelper output)
{
    private static GameSession Career(string name, ulong seed = 77)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        int id = world.College!.Programs.First(p => p.FullName.StartsWith(name)).Id;
        return GameSession.NewGame(seed, id, Path.Combine(Path.GetTempPath(), $"hw426-{Guid.NewGuid():N}.hwsave"));
    }

    /// <summary>An uncommitted prospect who cares most about <paramref name="k"/> and passes <paramref name="where"/>.</summary>
    private static (Player p, Recruit r) Prospect(CollegeWorld c, DateOnly today, RecruitPriority k, Func<Recruit, bool> where)
    {
        int cls = c.RecruitingClass(today);
        return c.ClassOf(cls).Select(x => (x, c.Recruits[x.Id]))
                .First(x => x.Item2.CommittedTo == null && CollegeWorld.PriorityOf(x.x) == k && where(x.Item2));
    }

    [Fact]
    public void Close_to_home_is_true_in_his_state_half_true_in_his_region_and_backfires_far_away()
    {
        var s = Career("Drake");
        var c = s.TrailWorld!; var me = s.HumanTeam;
        string home = CollegeWorld.HomeState(me);
        Assert.Equal("IA", home);
        var board = c.BoardFor(c.RecruitingClass(s.Today));
        foreach (var (where, truth, factor) in new (Func<Recruit, bool>, double, double)[]
        {
            (r => r.State == home, 1, CollegeWorld.PitchMatch),
            (r => r.State != home && CollegeWorld.RegionOf(r.State) == CollegeWorld.RegionOf(home), 0.5, 1.0),
            (r => r.State == "GA", 0, CollegeWorld.PitchMiss),
        })
        {
            var (p, r) = Prospect(c, s.Today, RecruitPriority.Home, where);
            CollegeWorld.Courting(r, me);
            r.Pitch = RecruitPriority.Home;
            Assert.Equal(truth, c.PitchTruth(RecruitPriority.Home, me, p, r, board), 3);
            Assert.Equal(factor, c.PitchFactor(me, p, r, board), 3);
            output.WriteLine($"{p.Name} ({r.State}): {CollegeWorld.TruthWord(truth)}, {c.TruthReason(RecruitPriority.Home, me, p, r, board)}");
        }
    }

    [Fact]
    public void The_Georgia_boy_hears_a_false_pitch_and_it_backfires_on_the_call_and_the_appeal()
    {
        var s = Career("Drake");
        var c = s.TrailWorld!; var me = s.HumanTeam;
        var (p, r) = Prospect(c, s.Today, RecruitPriority.Home, x => x.State == "GA" && x.CourtedBy == null);
        string said = s.PitchProspect(p, RecruitPriority.Home);
        Assert.Contains("isn't true", said);
        Assert.Contains("Iowa is a long way from Georgia", said);
        c.TrailWeek = CollegeWorld.MondayOf(s.Today); c.TrailHours = CollegeWorld.WeeklyHours;
        double before = r.Interest;
        string call = s.CallProspect(p);
        output.WriteLine(said + "\n" + call);
        Assert.Contains("The pitch backfired", call);
        Assert.DoesNotContain("The pitch landed", call);
        // A false pitch costs as much as a wrong one: the interest gained is 0.6× a plain call, and the appeal −2.
        double gain = r.Interest - before, plain = 5 * CollegeWorld.ContactScale(r);
        Assert.Equal(plain * CollegeWorld.PitchMiss, gain, 2);
        var parts = c.AppealBreakdown(me, p, r, c.BoardFor(r.ClassOf));
        Assert.Equal(CollegeWorld.PitchMissAppeal, parts.Single(x => x.Factor == "pitch").Value, 3);
    }

    [Fact]
    public void A_big_name_and_a_winning_team_are_true_only_where_they_are()
    {
        var s = Career("Drake");
        var c = s.TrailWorld!;
        int cls = c.RecruitingClass(s.Today);
        var board = c.BoardFor(cls);
        var (p, r) = Prospect(c, s.Today, RecruitPriority.Prestige, _ => true);
        var top = c.Programs.OrderByDescending(t => c.Prestige[t.Id]).First();
        var bottom = c.Programs.OrderBy(t => c.Prestige[t.Id]).First();
        Assert.Equal(1, c.PitchTruth(RecruitPriority.Prestige, top, p, r, board), 3);
        Assert.Equal(0, c.PitchTruth(RecruitPriority.Prestige, bottom, p, r, board), 3);
        // Winning reads the program's rating: well above average is true, well below is not.
        var t0 = c.Programs[0];
        c.Season.Elo[t0.Id] = 1600;
        Assert.Equal(1, c.PitchTruth(RecruitPriority.Winning, t0, p, r, board), 3);
        c.Season.Elo[t0.Id] = 1400;
        Assert.Equal(0, c.PitchTruth(RecruitPriority.Winning, t0, p, r, board), 3);
        c.Season.Elo[t0.Id] = 1500;
        Assert.Equal(0.5, c.PitchTruth(RecruitPriority.Winning, t0, p, r, board), 3);
    }

    [Fact]
    public void Early_playing_time_is_false_behind_a_crowd_at_his_position()
    {
        var s = Career("Drake");
        var c = s.TrailWorld!; var me = s.HumanTeam;
        int cls = c.RecruitingClass(s.Today);
        var board = c.BoardFor(cls);
        var (p, r) = Prospect(c, s.Today, RecruitPriority.PlayingTime, x => x.Stars <= 3);
        board.AtPosition[(me.Id, p.PrimaryPosition)] = 1;
        Assert.Equal(1, c.PitchTruth(RecruitPriority.PlayingTime, me, p, r, board), 3);
        board.AtPosition[(me.Id, p.PrimaryPosition)] = 5;
        Assert.Equal(0, c.PitchTruth(RecruitPriority.PlayingTime, me, p, r, board), 3);
        Assert.Contains("5 at his position", c.TruthReason(RecruitPriority.PlayingTime, me, p, r, board));
    }

    [Fact]
    public void The_assistant_pitches_only_what_is_at_least_half_true()
    {
        var s = Career("Drake");
        var c = s.TrailWorld!; var me = s.HumanTeam;
        c.TrailWeek = CollegeWorld.MondayOf(s.Today); c.TrailHours = CollegeWorld.WeeklyHours;
        c.AutoRecruit(me, CollegeWorld.MondayOf(s.Today));
        int cls = c.RecruitingClass(s.Today);
        var board = c.BoardFor(cls);
        var pitched = c.ClassOf(cls).Concat(c.ClassOf(cls + 1)).Select(x => (x, c.Recruits[x.Id]))
                       .Where(x => x.Item2.CourtedBy == me.Id && x.Item2.Pitch != null).ToList();
        Assert.NotEmpty(pitched);
        Assert.All(pitched, x => Assert.True(c.PitchTruth(x.Item2.Pitch!.Value, me, x.x, x.Item2, c.BoardFor(x.Item2.ClassOf)) >= 0.5));
    }

    [Fact]
    public void Recruits_who_care_about_home_sign_closer_to_home_than_the_rest()
    {
        foreach (ulong seed in new ulong[] { 9, 31 })
        {
            var nabl = new Hardwood.Core.Generation.WorldGenerator(new Rng(seed)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
            var world = Hardwood.Core.World.GameWorld.Generate(nabl, seed, Array.Empty<string>(), new DateOnly(2026, 10, 1));
            var c = world.College!;
            c.RecruitingThrough(new DateOnly(2027, 4, 20), new Rng(1));
            var rows = HomeLean.Of(c, 2027);
            var home = rows.Single(x => x.Key == nameof(RecruitPriority.Home));
            double restAway = rows.Where(x => x.Key != nameof(RecruitPriority.Home)).Average(x => x.Away);
            output.WriteLine($"seed {seed}: home kids away {home.Away:P0}, in-state {home.InState:P0}; the rest away {restAway:P0}");
            Assert.True(home.Away <= 0.3, $"seed {seed}: {home.Away:P0} of home kids signed outside their region");
            Assert.True(home.Away < restAway - 0.2, $"seed {seed}: {home.Away:P0} v {restAway:P0}");
            Assert.True(home.InState >= 0.2, $"seed {seed}: {home.InState:P0} in-state");
        }
    }
}
