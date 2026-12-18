using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Core.Jobs;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Calendar;

/// <summary>
/// S4 (run 470, Danny's USA depth plan): Danny's limit, checked on every build. A whole season, every pro club in the world:
/// at most three games in any five days, back-to-backs only in the NBA's regular season, never three days running.
/// </summary>
public class ClubCalendarLimitTests
{
    private readonly ITestOutputHelper _out;
    public ClubCalendarLimitTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void The_rules_catch_a_crunch()
    {
        var d = new DateOnly(2027, 1, 4);
        ClubNight N(int day, bool top = false) => new(1, d.AddDays(day), top, "x");
        Assert.Empty(CalendarCheck.Breaches(new[] { N(0), N(2), N(4), N(7) }, _ => "A"));
        Assert.Empty(CalendarCheck.Breaches(new[] { N(0, true), N(1, true), N(3, true) }, _ => "A"));   // an NBA back-to-back
        Assert.Contains(CalendarCheck.Breaches(new[] { N(0), N(1) }, _ => "A"), b => b.Rule == "back-to-back");
        Assert.Contains(CalendarCheck.Breaches(new[] { N(0, true), N(1, true), N(2, true) }, _ => "A"), b => b.Rule == "three days running");
        Assert.Contains(CalendarCheck.Breaches(new[] { N(0, true), N(1, true), N(3, true), N(4, true) }, _ => "A"), b => b.Rule == "four games in five days");
        Assert.Contains(CalendarCheck.Breaches(new[] { N(0), N(0) }, _ => "A"), b => b.Rule == "two games in a day");
    }

    [Theory]
    [InlineData(2026UL, "BOS")]
    [InlineData(77UL, "SAS")]
    [InlineData(31UL, "OKC")]
    public void A_whole_season_keeps_every_club_inside_the_limit(ulong seed, string club)
    {
        var w = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026).League;
        var s = GameSession.NewGame(seed, w.Teams.First(t => t.Abbreviation == club).Id, null);
        var end = new DateOnly(2027, 7, 1);
        int guard = 0;
        while (s.Today < end && guard++ < 400) s.AdvanceDay();
        var breaches = CalendarCheck.Breaches(s);
        var nights = CalendarCheck.Nights(s);
        _out.WriteLine($"seed {seed}: {nights.Count} club nights, {breaches.Count} breaches");
        foreach (var g in breaches.GroupBy(b => b.Rule)) _out.WriteLine($"  {g.Key}: {g.Count()}");
        foreach (var b in breaches.Take(40)) _out.WriteLine("  " + b);
        foreach (var c in s.World.Playing.Where(c => Hardwood.Core.World.UsaPyramid.IsNational(c.Key)))
        {
            var reg = c.Season.Fixtures.Where(f => f.Stage == Hardwood.Core.World.CompetitionSeason.RegularSeason).ToList();
            var po = c.Season.Fixtures.Where(f => f.Stage != Hardwood.Core.World.CompetitionSeason.RegularSeason).ToList();
            _out.WriteLine($"  {c.Key}: {reg.Count * 2 / Math.Max(1, c.Clubs.Count)} games each, {reg.Min(f => f.Date)}..{reg.Max(f => f.Date)}; playoffs {(po.Count > 0 ? $"{po.Min(f => f.Date)}..{po.Max(f => f.Date)}" : "-")}; {string.Join(", ", po.Where(f => Hardwood.Core.World.UsaPyramid.IsPromotion(f.Stage)).Select(f => f.Date.ToString("MMM d")))}");
        }
        Assert.Empty(breaches);
    }
}

/// <summary>S2 (run 470): every 32-club USA tier plays 50 league games, two a week.</summary>
public class LowerDivisionScheduleTests
{
    [Theory]
    [InlineData(2026UL)]
    [InlineData(9UL)]
    public void Every_32_club_tier_plays_50_two_a_week_with_its_rivals_four_times(ulong seed)
    {
        var s = GameSession.NewGame(seed, humanTeamId: 1, savePath: null);
        foreach (var key in new[] { UsaPyramid.Tier2, UsaPyramid.Tier3, UsaPyramid.Tier4, UsaPyramid.Tier5 })
        {
            var c = s.World[key];
            Assert.Equal(32, c.Clubs.Count);
            var reg = c.Season.Fixtures.Where(f => f.Stage == CompetitionSeason.RegularSeason).ToList();
            var divOf = UsaPyramid.Divisions(key, c.Clubs).SelectMany(d => d.Teams.Select(t => (t.Id, d.Name))).ToDictionary(x => x.Id, x => x.Name);
            foreach (var t in c.Clubs)
            {
                var mine = reg.Where(f => f.HomeId == t.Id || f.AwayId == t.Id).ToList();
                Assert.Equal(UsaPyramid.DivisionScheduleGames, mine.Count);
                Assert.Equal(25, mine.Count(f => f.HomeId == t.Id));
                var vs = mine.GroupBy(f => f.HomeId == t.Id ? f.AwayId : f.HomeId).ToDictionary(g => g.Key, g => g.Count());
                string conf(int id) => divOf[id].Split(" · ")[0];
                foreach (var (o, n) in vs)
                    Assert.Equal(divOf[o] == divOf[t.Id] ? 4 : conf(o) == conf(t.Id) ? 2 : 1, n);
                Assert.Equal(3 + 12 + 14, vs.Count);
                // Two a week (Tuesdays and Saturdays), never a back-to-back.
                var days = mine.Select(f => f.Date).OrderBy(d => d).ToList();
                Assert.All(days, d => Assert.Contains(d.DayOfWeek, new[] { DayOfWeek.Tuesday, DayOfWeek.Saturday }));
                for (int i = 1; i < days.Count; i++) Assert.True(days[i].DayNumber - days[i - 1].DayNumber >= 3);
            }
            Assert.Equal(LeagueContext.Of(c).SeasonGames, UsaPyramid.DivisionScheduleGames);
            // Done before the top league's last night (the promotion playoffs start with its playoffs).
            Assert.True(reg.Max(f => f.Date) < s.Schedule.Max(g => g.Date), $"{key} ends {reg.Max(f => f.Date)}");
        }
    }
}
