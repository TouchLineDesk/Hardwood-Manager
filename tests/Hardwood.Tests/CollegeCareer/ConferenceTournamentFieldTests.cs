using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// H382 (run 468): each conference's tournament takes its real field (everyone, up to 16, unless the real league leaves
/// teams out: the ACC and the Big Ten 15 of 18, the Ivy League four), laid in a power-of-two bracket with first-round
/// byes for the top seeds, over as many days as its rounds need, the final on Selection Sunday.
/// </summary>
public class ConferenceTournamentFieldTests
{
    [Fact]
    public void Field_sizes_follow_the_real_tournaments()
    {
        var c = CollegeWorld.Generate(new PlayerGenerator(new Rng(7 ^ 0x51), 2_000_000), new Rng(7), new DateOnly(2026, 10, 1), real: true);
        Assert.Equal(15, c.TournamentPlaces("r-acc"));
        Assert.Equal(15, c.TournamentPlaces("r-b1g"));
        Assert.Equal(16, c.TournamentPlaces("r-sec"));
        Assert.Equal(4, c.TournamentPlaces("r-ivy"));
        Assert.Equal(c.InConference("r-sbc").Count(), c.TournamentPlaces("r-sbc"));   // the Sun Belt takes all 14
        Assert.Equal(5, c.TournamentRounds("r-acc"));
        Assert.Equal(2, c.TournamentRounds("r-ivy"));
        var days = MarchCalendar.ConferenceTournament(2026, true, 5);
        Assert.Equal(MarchCalendar.SelectionSunday(2026), days[^1]);
        Assert.Equal(DayOfWeek.Wednesday, days[0].DayOfWeek);
        // The real formats' shape: 15 teams, the top four wait two rounds, 5-8 one, 9-12 meet 16-13 (no 16th: 9 waits too).
        var b = CollegeWorld.TournamentBracket(Enumerable.Range(1, 15).ToList());
        Assert.Equal(32, b.Count);
        Assert.Equal(new[] { 1, 0, 0, 0, 8, 0, 9, 0 }, b.Take(8));
        Assert.Equal(new[] { 2, 0, 0, 0, 7, 0, 10, 15, 3, 0, 0, 0, 6, 0, 11, 14 }, b.Skip(16));
        Assert.Equal(new[] { 1, 0, 8, 9, 4, 0, 5, 12 }, CollegeWorld.TournamentBracket(Enumerable.Range(1, 12).ToList()).Take(8));
        Assert.Equal(new[] { 1, 8, 4, 5, 2, 7, 3, 6 }, CollegeWorld.TournamentBracket(Enumerable.Range(1, 8).ToList()));
        Assert.Equal(MarchCalendar.ConferenceTournament(2026, true), MarchCalendar.ConferenceTournament(2026, true, 3)); // the old eight-team days
    }

    [Fact]
    public void A_season_plays_every_field_with_byes_and_crowns_each_champion()
    {
        var rng = new Rng(31);
        var c = CollegeWorld.Generate(new PlayerGenerator(new Rng(31 ^ 0x51), 2_000_000), rng, new DateOnly(2026, 10, 1), real: true);
        c.PlayThrough(MarchCalendar.SelectionSunday(2026), new GameSimulator(), rng);
        var s = c.Season;
        var sel = MarchCalendar.SelectionSunday(2026);
        foreach (var conf in c.Active)
        {
            string ev = $"{conf.Short} tournament";
            var games = s.Games.Where(g => g.Event == ev).ToList();
            int places = c.TournamentPlaces(conf.Key);
            // The field is the conference's places, and nobody who waits has a worse conference record than anyone in round 0
            // (the table's tiebreaks read ratings that move with the tournament, so compare conference records).
            var table = c.ConferenceTable(conf.Key).ToDictionary(r => r.TeamId, r => r.Wins - r.Losses);
            var field = table.Keys.Where(id => c.FirstRoundOf(ev, id) >= 0).ToList();
            Assert.Equal(places, field.Count);
            var byes = field.Where(id => c.FirstRoundOf(ev, id) > 0).ToList();
            var openers = field.Where(id => c.FirstRoundOf(ev, id) == 0).ToList();
            if (byes.Count > 0) Assert.True(byes.Min(id => table[id]) >= openers.Max(id => table[id]), $"{ev}: byes go to the top seeds");
            if (places < table.Count) Assert.True(field.Min(id => table[id]) >= table.Where(kv => !field.Contains(kv.Key)).Max(kv => kv.Value), $"{ev}: the best records play");
            // The top seeds never play more than three games (the real double bye).
            Assert.True(games.Count(g => g.HomeId == field.OrderByDescending(id => table[id]).First() || g.AwayId == field.OrderByDescending(id => table[id]).First()) <= 3, $"{ev}: top seed");
            // Every bye team plays in round 1, the champion is crowned on Selection Sunday, and nobody plays twice a day.
            Assert.All(byes, id => Assert.Contains(games, g => g.Round == c.FirstRoundOf(ev, id) && (g.HomeId == id || g.AwayId == id)));
            Assert.True(s.EventWinners.ContainsKey(ev), $"{ev}: champion");
            var final = games.Single(g => c.IsKnockoutFinal(g));
            Assert.Equal(sel, final.Date);
            Assert.Equal(games.Count, places - 1);
            foreach (var day in games.GroupBy(g => g.Date))
                Assert.Equal(day.Count() * 2, day.SelectMany(g => new[] { g.HomeId, g.AwayId }).Distinct().Count());
        }
        Assert.Contains(c.Active, conf => s.Brackets.ContainsKey($"{conf.Short} tournament"));
    }
}
