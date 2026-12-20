using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.NationalCups;

/// <summary>
/// L11 (run 496, USA depth plan, Danny's answer 1): the National Cup, part 1. Every US club enters; tiers 4 and 5 start, tier 3
/// joins in the second round and the G League in the third; one game a tie at the smaller club's arena, on a night clear of
/// both clubs' league games.
/// </summary>
public class NationalCupTests
{
    private readonly ITestOutputHelper _out;
    public NationalCupTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void The_draw_pairs_everyone_and_the_smaller_club_hosts()
    {
        var pool = Enumerable.Range(1, 32).Select(i => (i, 4)).Concat(Enumerable.Range(101, 32).Select(i => (i, 5))).ToList();
        var a = NationalCup.Draw(0, pool, 42);
        var b = NationalCup.Draw(0, pool.AsEnumerable().Reverse().ToList(), 42);
        Assert.Equal(32, a.Count);
        Assert.Equal(64, a.SelectMany(t => new[] { t.HomeId, t.AwayId }).Distinct().Count());
        Assert.All(a, t => Assert.True(t.HomeTier >= t.AwayTier));
        Assert.Contains(a, t => t.HomeTier == 5 && t.AwayTier == 4);
        // The same pool in any order draws the same ties.
        Assert.Equal(a.Select(t => (t.HomeId, t.AwayId)), b.Select(t => (t.HomeId, t.AwayId)));
        Assert.NotEqual(a.Select(t => (t.HomeId, t.AwayId)), NationalCup.Draw(0, pool, 43).Select(t => (t.HomeId, t.AwayId)));
    }

    [Fact]
    public void A_tie_finds_the_thursday_between_tuesday_and_saturday_games()
    {
        var tue = new DateOnly(2026, 11, 10);
        Assert.Equal(DayOfWeek.Tuesday, tue.DayOfWeek);
        var week = new HashSet<DateOnly>(Enumerable.Range(0, 6).SelectMany(w => new[] { tue.AddDays(7 * w), tue.AddDays(7 * w + 4) }));
        var night = NationalCup.Night(new DateOnly(2026, 11, 9), week, week);
        Assert.Equal(new DateOnly(2026, 11, 12), night);
        Assert.Equal(DayOfWeek.Thursday, night!.Value.DayOfWeek);
        // A Wednesday game for one club pushes the tie a week on.
        var busier = new HashSet<DateOnly>(week) { new DateOnly(2026, 11, 11) };
        Assert.Equal(new DateOnly(2026, 11, 19), NationalCup.Night(new DateOnly(2026, 11, 9), busier, week));
        Assert.Equal(DayOfWeek.Thursday, NationalCup.Nominal(2026, 0).DayOfWeek);
        Assert.True(NationalCup.Nominal(2026, 2) > NationalCup.Nominal(2026, 1));
    }

    [Fact]
    public void A_tier_four_season_plays_the_three_lower_rounds_and_a_save_keeps_them()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        int myId = world[UsaPyramid.Tier4].Clubs[5].Id;
        var path = Path.Combine(Path.GetTempPath(), $"hw-run496-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = GameSession.NewGame(31, myId, path);
            Assert.True(NationalCup.Fits(s.World));
            var midway = new DateOnly(2026, 12, 1);
            int guard = 0;
            while (s.Today < midway && guard++ < 200) s.AdvanceDay();
            var cup = s.NationalCupNow!;
            Assert.NotNull(cup);
            Assert.True(cup.RoundsDrawn >= 2);
            var first = cup.RoundTies(0);
            Assert.Equal(32, first.Count);
            Assert.All(first, t => Assert.True(t.Played));
            Assert.All(first, t => Assert.True(t.HomeTier >= t.AwayTier && t.HomeTier >= 4));
            Assert.All(first, t => Assert.Equal(DayOfWeek.Thursday, t.Date.DayOfWeek));
            Assert.Contains(s.Inbox, m => m.Title.StartsWith("National Cup first round: ") && m.Category == "League");
            Assert.Contains(s.Inbox, m => m.Title.StartsWith("National Cup first round: W ") || m.Title.StartsWith("National Cup first round: L "));
            // The save keeps the cup.
            s.SaveNow();
            var back = GameSession.Load(path);
            Assert.Equal(cup.Ties.Select(t => (t.Round, t.Date, t.HomeId, t.AwayId, t.HomePoints, t.AwayPoints)),
                back.NationalCupNow!.Ties.Select(t => (t.Round, t.Date, t.HomeId, t.AwayId, t.HomePoints, t.AwayPoints)));
            // On to February: the second and third rounds are played, the G League joins, and the limit holds.
            var feb = new DateOnly(2027, 2, 5);
            guard = 0;
            while (s.Today < feb && guard++ < 200) s.AdvanceDay();
            cup = s.NationalCupNow!;
            Assert.Equal(NationalCup.RoundsBuilt, cup.RoundsDrawn);
            Assert.True(cup.RoundDone);
            var second = cup.RoundTies(1); var third = cup.RoundTies(2);
            Assert.Equal(32, second.Count); Assert.Equal(32, third.Count);
            Assert.Equal(32, second.Sum(t => (t.HomeTier == 3 ? 1 : 0) + (t.AwayTier == 3 ? 1 : 0)));
            Assert.Equal(32, third.Sum(t => (t.HomeTier == 2 ? 1 : 0) + (t.AwayTier == 2 ? 1 : 0)));
            Assert.Equal(32, cup.Survivors().Distinct().Count());
            var breaches = CalendarCheck.Breaches(s).Where(b => b.What.Contains("National Cup")).ToList();
            foreach (var b in breaches.Take(10)) _out.WriteLine(b.ToString());
            Assert.Empty(breaches);
            foreach (int r in new[] { 0, 1, 2 })
            {
                var ties = cup.RoundTies(r);
                _out.WriteLine($"{NationalCup.Rounds[r]}: {ties.Min(t => t.Date):ddd MMM d}..{ties.Max(t => t.Date):MMM d}, giant-killings {ties.Count(t => t.GiantKilling)} of {ties.Count}; through by tier: " +
                    string.Join(", ", ties.GroupBy(t => t.WinnerTier).OrderBy(g => g.Key).Select(g => $"T{g.Key} {g.Count()}")));
            }
            foreach (var m in s.Inbox.Where(m => m.Title.Contains("National Cup")).Reverse()) _out.WriteLine($"{m.Date} [{m.Category}] {m.Title}\n  {m.Body.Replace("\n", "\n  ")}");
        }
        finally
        {
            foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileNameWithoutExtension(path) + "*")) File.Delete(f);
        }
    }
}
