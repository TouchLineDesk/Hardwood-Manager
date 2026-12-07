using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// Run 288 (Danny's Dec 1 note `-staff-training`, slice S3): the session card (what a session trains and what it costs, read
/// from the game's own formulas), the day and week intensity bars, and #1371, the one new effect: a day of three loaded
/// sessions in a week you set costs a little happiness, and a day off wins some back. A ready week costs nothing.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run288SessionCardTests
{
    private static PracticeSession[] Week(params (int Day, int Part, PracticeSession S)[] slots)
    {
        var w = new PracticeSession[PracticeWeek.Slots];
        foreach (var (d, p, s) in slots) w[d * PracticeWeek.Parts + p] = s;
        return w;
    }

    [Fact]
    public void Hard_days_cost_a_little_and_days_off_only_win_back_what_they_took()
    {
        var empty = new PracticeSession[PracticeWeek.Slots];
        Assert.Equal(0, PracticeWeek.HardDays(empty));
        Assert.Equal(7, PracticeWeek.DaysOff(empty));
        Assert.Equal(0, PracticeWeek.MoraleEffect(empty));   // a week of rest never lifts the target (days off only win back)

        // Monday: shooting, weights, defence (three loaded) is hard; Tuesday with a film evening isn't.
        var w = Week((0, 0, PracticeSession.Shooting), (0, 1, PracticeSession.Weights), (0, 2, PracticeSession.Defence),
                     (1, 0, PracticeSession.Shooting), (1, 1, PracticeSession.Skills), (1, 2, PracticeSession.Film),
                     (2, 0, PracticeSession.Scrimmage), (2, 1, PracticeSession.Conditioning), (2, 2, PracticeSession.Skills),
                     (3, 0, PracticeSession.Walkthrough), (4, 0, PracticeSession.Walkthrough), (5, 0, PracticeSession.Walkthrough), (6, 0, PracticeSession.Walkthrough));
        Assert.Equal(2, PracticeWeek.HardDays(w));
        Assert.True(PracticeWeek.IsHardDay(w, 0)); Assert.False(PracticeWeek.IsHardDay(w, 1));
        Assert.Equal(0, PracticeWeek.DaysOff(w));
        Assert.Equal(-2 * PracticeWeek.HardDayCost, PracticeWeek.MoraleEffect(w));

        // Take Sunday off: it wins back one.
        w[6 * 3] = PracticeSession.Recovery;
        Assert.Equal(1, PracticeWeek.DaysOff(w));
        Assert.Equal(-(2 * PracticeWeek.HardDayCost - PracticeWeek.DayOffBack), PracticeWeek.MoraleEffect(w));

        // The edge: one hard day and one day off leave 0.5, which still counts.
        var edge = Week((0, 0, PracticeSession.Shooting), (0, 1, PracticeSession.Weights), (0, 2, PracticeSession.Defence),
                        (1, 0, PracticeSession.Walkthrough), (2, 0, PracticeSession.Walkthrough), (3, 0, PracticeSession.Walkthrough),
                        (4, 0, PracticeSession.Walkthrough), (5, 0, PracticeSession.Walkthrough));
        Assert.Equal(-0.5, PracticeWeek.MoraleEffect(edge));
        Assert.NotNull(PracticeWeek.MoraleFactor(new TrainingPlan { Week = PracticeWeek.Encode(edge) }));

        // Every day hard: capped.
        var brutal = Enumerable.Repeat(PracticeSession.Scrimmage, PracticeWeek.Slots).ToArray();
        Assert.Equal(-PracticeWeek.MaxWeekCost, PracticeWeek.MoraleEffect(brutal));
    }

    [Fact]
    public void Only_a_week_you_set_reaches_your_players_morale_and_a_ready_week_costs_nothing()
    {
        // The ready weeks cost nothing at every intensity, whatever hard days they hold.
        for (int i = 0; i <= 100; i += 5) Assert.Null(PracticeWeek.MoraleFactor(new TrainingPlan { Intensity = i }));

        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var team = league.Teams.First(t => t.Abbreviation == "BOS");
        var p = team.Roster.First();
        var today = new DateOnly(2026, 11, 2);
        int Count(Team t) => PeopleEngine.Factors(p, t, 0.5, null, league.Finance, today).Count(f => f.reason.StartsWith("A hard practice week"));

        // A heavy week set on a club with no coach of yours (a computer club, or one you left) changes nothing.
        team.Coach = null;
        team.Training.Week = PracticeWeek.Encode(Enumerable.Repeat(PracticeSession.Scrimmage, PracticeWeek.Slots).ToArray());
        Assert.Equal(0, Count(team));

        // Your club: the line appears with the week's cost.
        team.Coach = new Hardwood.Core.Jobs.Coach();
        var line = PeopleEngine.Factors(p, team, 0.5, null, league.Finance, today).Single(f => f.reason.StartsWith("A hard practice week"));
        Assert.Equal(-PracticeWeek.MaxWeekCost, line.effect);
        Assert.Contains("7 days of three loaded sessions", line.reason);

        // The slider (the ready week) clears it.
        team.Training.SetIntensity(100);
        Assert.Equal(0, Count(team));
    }

    [Fact]
    public void The_intensity_helpers_are_the_old_formulas()
    {
        for (int i = 0; i <= 100; i++)
        {
            Assert.Equal((i - 50) / 50.0 * 2.0, StaffEffects.IntensityQuality(i));
            Assert.Equal(0.85 + i / 330.0, StaffEffects.IntensityRisk(i));
        }
    }
}
