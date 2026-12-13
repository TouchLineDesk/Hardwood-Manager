using Hardwood.Core.College;
using Hardwood.Core.Season;
using Xunit;

namespace Hardwood.Tests.CollegeCareer;

/// <summary>
/// Danny's note `danny-college-dynasty-first-dec12`, item 1 (run 416): blue-blood jobs open often enough for a winning
/// mid-major coach to see one in about 4-7 seasons. Coaches age (retirement grows with a long career), big jobs' coaches can be
/// hired by the NBA, and a clearly bigger program is a step up whatever this year's rosters say.
/// </summary>
public class BlueBloodOpeningsTests
{
    private static BenchCoach Career(int seasons) => new() { ProgramId = 1, Name = "Pat Moore", CareerWins = seasons * 20, CareerLosses = seasons * 11 };

    [Fact]
    public void A_coach_retires_more_often_as_his_career_grows()
    {
        Assert.Equal(GameSession.CarouselRetireChance, GameSession.CarouselRetireChanceFor(null));
        Assert.Equal(GameSession.CarouselRetireChance, GameSession.CarouselRetireChanceFor(Career(5)), 6);
        Assert.Equal(GameSession.CarouselRetireChance, GameSession.CarouselRetireChanceFor(Career(14)), 6);
        Assert.Equal(0.112, GameSession.CarouselRetireChanceFor(Career(24)), 3);
        Assert.Equal(GameSession.CarouselRetireMax, GameSession.CarouselRetireChanceFor(Career(40)), 6);
        Assert.True(GameSession.CarouselRetireChanceFor(Career(20)) > GameSession.CarouselRetireChanceFor(Career(16)));
    }

    [Fact]
    public void A_blue_blood_is_a_step_up_from_a_mid_major_and_an_nba_move_reads_as_one()
    {
        var (_, world0) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(9, 2026, GameSession.DefaultFullSim);
        var cw0 = world0.College!;
        var mid = cw0.Programs.Where(p => cw0.Prestige.GetValueOrDefault(p.Id, 50) is >= 50 and < 66)
            .OrderByDescending(p => Hardwood.Core.World.QuickSim.Strength(p)).First();
        var s = GameSession.NewGame(9, mid.Id, null);
        var cw = s.World.College!;
        double mine = cw.Prestige[s.HumanTeam.Id];
        var blue = cw.Programs.Where(p => cw.Prestige.GetValueOrDefault(p.Id, 0) >= mine + GameSession.BiggerProgramMargin).ToList();
        Assert.NotEmpty(blue);
        // Every clearly bigger program is a step up, even the ones whose roster this year ranks below yours.
        Assert.All(blue, p => Assert.True(s.IsStepUp(p), $"{p.FullName} {cw.Prestige[p.Id]:0} v {mine:0}"));
        Assert.Contains(blue, p => s.JobPrestige(p) < s.JobPrestige(s.HumanTeam) + GameSession.StepUpMargin);
        // A program of the same size isn't, unless its roster says so.
        var level = cw.Programs.Where(p => p != s.HumanTeam && Math.Abs(cw.Prestige.GetValueOrDefault(p.Id, 0) - mine) < 2
            && s.JobPrestige(p) < s.JobPrestige(s.HumanTeam)).ToList();
        Assert.All(level, p => Assert.False(s.IsStepUp(p), p.FullName));

        var move = new CarouselMove(2027, blue[0].Id, blue[0].FullName, "Pat Moore", "Dan Hill", "nba", "28-5");
        Assert.Equal($"{blue[0].FullName}: Pat Moore left for the NBA; promoted Dan Hill", s.CarouselLine(move));
    }
}
