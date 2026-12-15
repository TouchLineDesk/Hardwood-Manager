using Hardwood.Core.College;
using Xunit;

namespace Hardwood.Tests.CollegeCareer;

/// <summary>
/// K27 A (Danny, Dec 14: "college prestige moves about ±3 a season", no summer message). Critic #34: Virginia Tech read
/// 69.4 → 70.0 → 69.6 → 68.0 → 67.3 across a No. 9 seed and three missed tournaments. The season just played now moves
/// prestige 1.3 times its mark that summer, and the two before it add a little, so a clearly bad season costs about 3,
/// four bad years cost about a letter grade, and a Cinderella run below prestige 70 earns about one.
/// </summary>
public class PrestigePaceTests
{
    /// <summary>The summers' prestige for a run of marks, from a start at its own baseline (as `Summer` does it).</summary>
    private static List<double> Arc(double start, double baseline, params double[] marks)
    {
        var form = new List<double>();
        var arc = new List<double> { start };
        double p = start;
        foreach (var m in marks)
        {
            form.Add(m);
            if (form.Count > CollegeWorld.PrestigeMemory) form.RemoveAt(0);
            p = CollegeWorld.PrestigeAfter(p, CollegeWorld.FormOfMarks(form), baseline);
            arc.Add(p);
        }
        return arc;
    }

    [Fact]
    public void A_bad_season_costs_about_three_and_four_cost_a_letter()
    {
        // Virginia Tech's 2029: 12-18 overall, 3-16 in the ACC.
        double bad = CollegeWorld.SeasonMark(12, 18, 3, 16, 0, champion: false);
        var one = Arc(69.4, 69.4, bad);
        Assert.InRange(one[1] - one[0], -3.6, -2.4);
        // Four straight 11-19 / 5-14 seasons: about a letter (B 62-70 → B-).
        double poor = CollegeWorld.SeasonMark(11, 19, 5, 14, 0, champion: false);
        var four = Arc(69.4, 69.4, poor, poor, poor, poor);
        Assert.InRange(four[4] - four[0], -14, -6);
        Assert.Equal("B", CollegeWorld.PrestigeLetter(four[0]));
        Assert.Equal("B-", CollegeWorld.PrestigeLetter(four[4]));
        // What run 180's weights did with the same four seasons: about half as far.
        double old = 69.4; var oldForm = new List<double>();
        double[] oldW = { 0.40, 0.25, 0.15, 0.12, 0.08 };
        for (int i = 0; i < 4; i++)
        {
            oldForm.Add(poor);
            double f = 0; for (int k = 0; k < oldForm.Count; k++) f += oldForm[oldForm.Count - 1 - k] * oldW[k];
            old = CollegeWorld.PrestigeAfter(old, f, 69.4);
        }
        Assert.True(four[4] - four[0] < 1.5 * (old - 69.4), $"new {four[4] - four[0]:0.0} v old {old - 69.4:0.0}");
    }

    [Fact]
    public void A_good_season_lifts_a_mid_program_and_the_top_is_still_damped()
    {
        // A 6-seed from a prestige-55 program that reaches the Sweet 16 (two wins against an expected 1.1).
        double sweet = CollegeWorld.SeasonMark(25, 9, 13, 7, 2, champion: false, seed: 6);
        var mid = Arc(55, 55, sweet);
        Assert.InRange(mid[1] - mid[0], 3, 8);
        // The same season at prestige 88 moves it far less: gains shrink near 100, so the elite tier doesn't swell.
        var top = Arc(88, 88, sweet);
        Assert.True(top[1] - top[0] < (mid[1] - mid[0]) / 3, $"top {top[1] - top[0]:0.0} v mid {mid[1] - mid[0]:0.0}");
        // A season with nothing in it (a .500 record, no March) leaves it where it was.
        var flat = Arc(60, 60, CollegeWorld.SeasonMark(15, 15, 9, 9, 0, champion: false));
        Assert.Equal(60, flat[1], 6);
    }

    [Fact]
    public void An_older_saves_five_marks_read_as_three()
    {
        var cw = new CollegeWorld();
        cw.Form[1] = new List<double> { 5, 5, -1, 0, 2 }; // a v0.426 save, oldest first
        Assert.Equal(2 * 1.30 + 0 * 0.15 + -1 * 0.05, cw.FormOf(1), 9);
    }
}
