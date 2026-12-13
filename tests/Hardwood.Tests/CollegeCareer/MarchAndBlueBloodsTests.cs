using Hardwood.Core.Audit;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.CollegeCareer;

/// <summary>
/// K64/H417 (run 418, Danny's dynasty item 3): a less predictable March ("but blue bloods are still blue bloods") and an elite
/// tier that doesn't swell. A tournament win counts against the seed's usual run, prestige above its tradition drifts back
/// faster, and gains near the top shrink as the square of the room left.
/// </summary>
public class MarchAndBlueBloodsTests
{
    private readonly ITestOutputHelper _out;
    public MarchAndBlueBloodsTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void A_tournament_win_counts_against_the_seed()
    {
        // The record part is the same as a season out of the field.
        double record = CollegeWorld.SeasonMark(28, 5, 16, 4, 0, false);
        // A 1-seed's Sweet 16 (two wins) is less than it was expected to do: the bid, minus 1.95.
        Assert.Equal(record + CollegeWorld.FieldMark + 1.5 * (2 - 3.3), CollegeWorld.SeasonMark(28, 5, 16, 4, 2, false, seed: 1), 9);
        // An 11-seed's Final Four lifts it far more than a 1-seed's.
        double cinderella = CollegeWorld.SeasonMark(24, 10, 12, 6, 4, false, seed: 11) - CollegeWorld.SeasonMark(24, 10, 12, 6, 0, false);
        double favourite = CollegeWorld.SeasonMark(30, 3, 17, 3, 4, false, seed: 1) - CollegeWorld.SeasonMark(30, 3, 17, 3, 0, false);
        Assert.True(cinderella > favourite + 4, $"11-seed's Final Four {cinderella:0.00} v 1-seed's {favourite:0.00}");
        // The title still counts +4 on top.
        Assert.Equal(4, CollegeWorld.SeasonMark(30, 3, 17, 3, 6, true, 1) - (CollegeWorld.SeasonMark(30, 3, 17, 3, 6, false, 1)), 9);
        // While a team is still alive only the wins it has had are expected (the March page's projection doesn't drop).
        Assert.Equal(record + CollegeWorld.FieldMark, CollegeWorld.SeasonMark(28, 5, 16, 4, 2, false, 1, expected: 2), 9);
        // The usual run falls with the seed line.
        for (int s = 1; s < 16; s++) Assert.True(CollegeWorld.ExpectedMadnessWins(s) >= CollegeWorld.ExpectedMadnessWins(s + 1), $"seed {s}");
    }

    [Fact]
    public void Prestige_above_its_tradition_drifts_back_faster_and_March_is_looser()
    {
        Assert.True(CollegeWorld.DriftAboveBaseline > CollegeWorld.DriftBelowBaseline);
        Assert.Equal(0.08, CollegeWorld.DriftBelowBaseline); // a fallen program recovers as before
        Assert.True(Rules.CollegeMadness.TalentScale < Rules.College.TalentScale);
        Assert.Equal(0.30, Rules.CollegeMadness.TeamFormSd, 9);
        Assert.Equal(1.45, Rules.CollegeMadness.TalentScale, 9);
    }

    [Fact]
    public void The_elite_tier_doesnt_swell_and_the_blue_bloods_stay()
    {
        // Ten seasons of the real Division I on its own (seed 31). Before run 418: 6 programs at prestige 85+ → 25 after ten
        // seasons, the tenth-best at about 95. Now about 16, with most of the first season's top ten still there.
        var (t, _) = MadnessAudit.Run(31, 10);
        _out.WriteLine(MadnessAudit.Report(t, 31, TimeSpan.Zero));
        Assert.Equal(10, t.Tournaments);
        Assert.True(t.ProgramsAt85[^1] <= 20, $"85+ after ten seasons: {t.ProgramsAt85[^1]}");
        Assert.True(t.FirstTopTenKept[^1] >= 6, $"first top ten kept: {t.FirstTopTenKept[^1]}");
        Assert.True(t.LastLadder[2] < 93, $"tenth-best prestige {t.LastLadder[2]:0.0}");
    }
}
