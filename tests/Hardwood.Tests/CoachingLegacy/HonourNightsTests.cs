using Hardwood.Core.Persistence;
using Hardwood.Core.Season;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Honours at the arena (run 453): the Hall's induction night, a jersey raised at the club's first home game, a
/// statue unveiled after the new year; told on the night, in the inbox only when it's yours.</summary>
public class HonourNightsTests
{
    [Fact]
    public void The_hall_night_is_an_early_september_saturday_and_speeches_are_stable()
    {
        for (int y = 2027; y < 2040; y++)
        {
            var d = HonourNights.HallDay(y);
            Assert.Equal(DayOfWeek.Saturday, d.DayOfWeek);
            Assert.InRange(d.Day, 6, 12);
            Assert.Equal(9, d.Month);
        }
        var c = new CareerTotals { Seasons = 17, Titles = 3, Mvps = 2 };
        Assert.Equal(HonourNights.Speech("A Name", c, "Boston", 2031), HonourNights.Speech("A Name", c, "Boston", 2031));
        var said = Enumerable.Range(0, 40).Select(i => HonourNights.Speech($"Player {i}", c, "Boston", 2031)).Distinct().Count();
        Assert.True(said >= 4, $"only {said} different speech lines");
        Assert.Equal(DateOnly.Parse("2032-01-15"), HonourNights.StatueFrom(2031));
    }

    [Fact]
    public void A_jersey_night_waits_for_the_home_game_a_statue_lands_on_yours_and_the_hall_class_is_told()
    {
        var s = GameSession.NewGame(31, 1, null);
        var me = s.HumanTeam;
        var other = s.Schedule.Where(g => g.Home != me && g.Away != me && g.Date >= s.Today).OrderBy(g => g.Date).First().Home;
        var otherHome = s.Schedule.Where(g => g.Home == other && g.Date >= s.Today).OrderBy(g => g.Date).First();
        var myHome = s.Schedule.Where(g => g.Home == me && g.Date > s.Today).OrderBy(g => g.Date).First();
        var legend = s.League.AllActivePlayers.First(p => p.TeamId != me.Id);
        var mine = me.Roster.First();
        if (!s.League.Careers.ContainsKey(legend.Id)) s.League.Careers[legend.Id] = new CareerTotals { PlayerId = legend.Id, Seasons = 12, Games = 900, Points = 20000 };
        s.League.Careers[legend.Id].GamesByTeam[other.Id] = 700;
        s.League.Honours.Nights.Add(new HonourNight { Kind = "jersey", ClubId = other.Id, PlayerIds = { legend.Id }, Year = 2026, From = s.Today });
        s.League.Honours.Nights.Add(new HonourNight { Kind = "statue", ClubId = me.Id, PlayerIds = { mine.Id }, Year = 2026, From = s.Today });
        s.League.Honours.Nights.Add(new HonourNight { Kind = "hall", PlayerIds = { legend.Id }, Year = 2026, From = s.Today });

        var last = new[] { otherHome.Date, myHome.Date }.Max();
        int guard = 0;
        while (s.Today < myHome.Date && guard++ < 200) s.AdvanceDay();
        // The night of your home game: the tip names the statue before the game is played.
        var tip = s.HonourNightTip(myHome.Home, myHome.Away);
        Assert.Contains(tip, l => l.Contains($"statue of {mine.Name}"));
        while (s.Today <= last && guard++ < 400) s.AdvanceDay();

        var jersey = s.League.Honours.Nights.Single(n => n.Kind == "jersey");
        Assert.Equal(otherHome.Date, jersey.On);
        Assert.Equal(otherHome.Away.Id, jersey.OpponentId);
        var statue = s.League.Honours.Nights.Single(n => n.Kind == "statue");
        Assert.Equal(myHome.Date, statue.On);
        Assert.Contains(mine.Id, s.League.Honours.Statues[me.Id]);
        Assert.Contains(s.Inbox, m => m.Title == $"{me.FullName} unveil a statue of {mine.Name}");
        Assert.NotNull(s.League.Honours.Nights.Single(n => n.Kind == "hall").On);
        // Not yours: the jersey and the Hall class are world news, not inbox messages (news budget).
        bool againstUs = otherHome.Away == me;
        if (!againstUs)
            Assert.DoesNotContain(s.Inbox, m => m.Title.Contains($"raise {legend.Name}'s jersey"));
        Assert.DoesNotContain(s.Inbox, m => m.Title.StartsWith("Hall of Fame night"));
        // Each night is told once.
        Assert.Single(s.Inbox, m => m.Title.Contains("unveil a statue"));
        // The Team page marks the statue (only on a retired number) and the book round-trips through the save's JSON.
        var back = SaveFile.FromJson<HonourBook>(SaveFile.ToJson(s.League.Honours))!;
        Assert.Equal(3, back.Nights.Count);
        Assert.Contains(mine.Id, back.Statues[me.Id]);
        Assert.Empty(SaveFile.FromJson<HonourBook>("{}")!.Nights);
    }
}
