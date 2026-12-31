using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 595 (H986): about a quarter of the All-Stars were hurt and sat out, because the teams were picked on the day of the game from men who
/// had been out for weeks. Now the injury cutoff is a week before: a man already hurt then who won't be back isn't picked.
/// </summary>
public class Run595AllStarTests
{
    private readonly ITestOutputHelper _out;
    public Run595AllStarTests(ITestOutputHelper o) => _out = o;

    private static Injury Hurt(DateOnly on, DateOnly back) => new() { Name = "Ankle sprain", Severity = InjurySeverity.Moderate, Occurred = on, ReturnDate = back };

    [Fact]
    public void A_man_out_since_before_the_teams_were_named_is_not_picked()
    {
        var s = GameSession.NewGame(595, RealWorldData.NewWorld(595).Item1.Teams.First(t => t.Abbreviation == "DEN").Id, null);
        int guard = 0;
        while (s.Today < s.AllStarDate && guard++ < 250) s.AdvanceDay();
        Assert.Equal(s.AllStarDate, s.Today);
        Assert.Null(s.Midseason);
        var day = s.AllStarDate;
        var named = day.AddDays(-AwardsEngine.AllStarsNamedDaysBefore);
        var all = s.League.AllActivePlayers.ToDictionary(p => p.Id);
        (SeasonAwards a, IReadOnlyList<int> passed) Pick()
        {
            var e = new AwardsEngine(s.League, s.Standings, s.Stats, new Rng(1));
            var a = e.AllStar(s.League.Season, new GameSimulator(), day);
            return (a, e.AllStarsPassedOver);
        }

        // Everybody fit: 12 a side, nobody out, nobody passed over.
        foreach (var p in all.Values) p.Injury = null;
        var (fit, none) = Pick();
        Assert.Equal((12, 12, 0, 0), (fit.AllStarsEast.Count, fit.AllStarsWest.Count, fit.AllStarsOut.Count, none.Count));

        // Four of the West's picks: hurt on the day the teams were named, hurt the day after, back on the day itself, and back a day late.
        var (early, late, back, dayLate) = (all[fit.AllStarsWest[0]], all[fit.AllStarsWest[1]], all[fit.AllStarsWest[5]], all[fit.AllStarsWest[6]]);
        early.Injury = Hurt(named, day.AddDays(30));
        late.Injury = Hurt(named.AddDays(1), day.AddDays(30));
        back.Injury = Hurt(named.AddDays(-20), day);
        dayLate.Injury = Hurt(named.AddDays(-20), day.AddDays(1));
        var (a, passed) = Pick();
        Assert.Equal(new[] { early.Id, dayLate.Id }.Order(), passed.Order());
        Assert.DoesNotContain(early.Id, a.AllStarsWest);
        Assert.DoesNotContain(dayLate.Id, a.AllStarsWest);
        Assert.Contains(late.Id, a.AllStarsWest.Take(12));
        Assert.Contains(back.Id, a.AllStarsWest.Take(12));
        Assert.Equal(new[] { late.Id }, a.AllStarsOut);
        Assert.Equal(13, a.AllStarsWest.Count);                 // twelve picked and one called up
        Assert.Equal(fit.AllStarsEast, a.AllStarsEast);
        // The starter hurt in the last week (H754): a stand-in for him, and he is neither captain nor MVP.
        Assert.Contains(late.Id, a.AllStarsWest.Take(5));
        Assert.DoesNotContain(late.Id, a.AllStarCaptains);
        Assert.NotEqual(late.Id, a.AllStarMvpId);
        Assert.Contains(late.Id, AllStarShow.StandIns(a, a.AllStarsWest, id => all.GetValueOrDefault(id)).Keys);
        // The five are still two guards and three from the frontcourt.
        Assert.Equal(2, a.AllStarsWest.Take(5).Count(id => all[id].PrimaryPosition is Position.PG or Position.SG));

        // Your own man reads why he isn't there.
        foreach (var p in all.Values) p.Injury = null;
        var mine = fit.AllStarsWest.Select(id => all[id]).First(p => p.TeamId == s.HumanTeam.Id);
        mine.Injury = Hurt(named.AddDays(-3), day.AddDays(20));
        s.AdvanceDay();
        Assert.DoesNotContain(mine.Id, s.Midseason!.AllStarsEast.Concat(s.Midseason.AllStarsWest));
        var m = Assert.Single(s.Inbox, x => x.Title == "All-Star Game");
        _out.WriteLine(m.Body);
        Assert.Contains($"Your {mine.Name} would have been picked, but was already out injured when the teams were named.", m.Body);
    }
}
