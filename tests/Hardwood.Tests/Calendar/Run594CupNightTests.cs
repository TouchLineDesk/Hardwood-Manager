using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Calendar;

/// <summary>Run 594 (H1017): a National Cup tie with a league game beside it. A tie that is drawn comes before a later round the
/// club may never reach, and the last weeks' games make room for each other in longer chains.</summary>
public class Run594CupNightTests
{
    private readonly ITestOutputHelper _out;
    public Run594CupNightTests(ITestOutputHelper output) => _out = output;

    /// <summary>Two seasons on seed 77, the middle NBA club. In the second, Philadelphia played the league on Mar 15 2028 and its
    /// quarter-final on the 16th; with the later nights simply given up, Denver's final (Mar 30) had league games on the two days after.</summary>
    [Fact]
    public void Two_seasons_keep_every_cup_tie_clear_of_the_league()
    {
        const ulong seed = 77;
        var (league, _) = RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        int id = league.Teams.OrderByDescending(t => QuickSim.Strength(t)).ElementAt(14).Id;
        var s = GameSession.NewGame(seed, id, null);
        for (int season = 0; season < 2; season++)
        {
            if (season > 0) while (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason();
            int year = s.League.Season;
            var end = s.Schedule.Max(g => g.Date);   // the season as built: Apr 12 in 2027, Apr 13 in 2028 with 13 games that day (run 597)
            while (s.Today < new DateOnly(year + 1, 4, 11)) s.AdvanceDay();
            Assert.NotNull(s.NationalCupNow!.WinnerId);
            var breaches = CalendarCheck.Breaches(s);
            foreach (var b in breaches) _out.WriteLine(b.ToString());
            Assert.Empty(breaches);
            // The moves lose no game, and none lands after the season's last day.
            foreach (var t in s.League.Teams) Assert.Equal(82, s.Schedule.Count(g => g.Home == t || g.Away == t));
            Assert.True(s.Schedule.Max(g => g.Date) <= end);
            while (s.Phase != SessionPhase.Offseason) s.AdvanceDay();
        }
    }
}
