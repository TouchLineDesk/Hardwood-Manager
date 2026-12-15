using Hardwood.Core.Audit;
using Hardwood.Core.RealWorld;
using Hardwood.Core.World;
using Xunit;

namespace Hardwood.Tests.World;

/// <summary>
/// K53 (Danny's approval, `danny-choices-dec14-evening`; with H361, H337, H266): Europe's real powers keep lasting strength tied
/// to their real standing. Before, the standing added a few points to a roster drawn with as much luck (day one's rank r of
/// standing with strength about 0.29), and the summers let it fade: Real Madrid won 2 of 12 ACB titles, Zalgiris 2 of 12 LKLs.
/// </summary>
public class EuroGiantsTests
{
    [Fact]
    public void Real_Madrid_and_Barcelona_open_among_the_ACBs_strongest()
    {
        foreach (ulong seed in new ulong[] { 31, 2026, 77 })
        {
            var (_, world) = RealWorldData.NewWorld(seed, 2026);
            var acb = world.Competitions.First(c => c.Key == Competitions.Spain).Clubs
                .OrderByDescending(t => GameWorld.Strength(t)).Select(t => t.Abbreviation).Take(4).ToList();
            Assert.Contains("RMA", acb);
            Assert.Contains("BCN", acb);
            var lkl = world.Competitions.SelectMany(c => c.Clubs).Where(t => t.Abbreviation == "ZAL").ToList();
            Assert.Single(lkl);
            Assert.True(world.StandingOf(lkl[0]) > 0);
        }
    }

    [Fact]
    public void A_club_outside_the_leagues_of_real_clubs_has_no_standing()
    {
        var (league, world) = RealWorldData.NewWorld(31, 2026);
        Assert.Equal(0, world.StandingOf(league.Teams[0]));
    }

    [Fact]
    public void The_giants_stay_strong_through_the_summers()
    {
        var report = BalanceAudit.Run(77, 3);
        var g = report.Giants;
        Assert.Equal(3, g.Seasons);
        // Each league's top-two standing clubs: well above their league after three summers, and standing still orders the
        // leagues' rosters (main: +3.2 → +2.8 over the mean, rank r 0.29).
        Assert.True(g.GiantGap[^1] >= 5, $"gap {string.Join(", ", g.GiantGap.Select(x => x.ToString("0.0")))}");
        Assert.True(g.StrengthR[^1] >= 0.6, $"r {string.Join(", ", g.StrengthR.Select(x => x.ToString("0.00")))}");
        Assert.True(g.GiantTitleShare >= 0.4, $"titles {g.GiantTitles} of {g.Titles}");
    }
}
