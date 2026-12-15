using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.CollegeCareer;

/// <summary>
/// K61 C (run 440, Danny's pick): college's big nights know they're big. March is a neutral floor with seeds in the welcome,
/// the stakes and the second half; a rivalry is named with its series; the crowd on a neutral floor is each school's end, not a
/// home crowd; Senior Night introduces the seniors and is no longer against the same program every season.
/// </summary>
public class BigNightsTests
{
    private readonly ITestOutputHelper _out;
    public BigNightsTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void The_conference_rounds_turn_each_season_so_the_last_home_game_moves()
    {
        var rounds = Enumerable.Range(0, 18).ToList();
        Assert.Equal(rounds, CollegeNights.TurnRounds(rounds, 2026));   // the first season keeps its order (and its results)
        Assert.Equal(5, CollegeNights.TurnRounds(rounds, 2027)[0]);
        Assert.Equal(4, CollegeNights.TurnRounds(rounds, 2027)[^1]);
        Assert.Equal(rounds, CollegeNights.TurnRounds(rounds, 2026 + 18));
        Assert.Equal(rounds.OrderBy(x => x), CollegeNights.TurnRounds(rounds, 2031).OrderBy(x => x));   // same rounds, other dates

        // In a world: each program's last home conference game, season one against the next.
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(5, 2026, GameSession.DefaultFullSim);
        var cw = world.College!;
        Dictionary<int, int> LastHomeOpp() => cw.Programs.ToDictionary(t => t.Id, t =>
            cw.Season.Games.Where(g => g.Stage == "Conference" && g.HomeId == t.Id).OrderBy(g => g.Date).LastOrDefault()?.AwayId ?? -1);
        var first = LastHomeOpp();
        var twenty = Enumerable.Range(0, 20).ToList();   // review: a 13-team league's 20 rounds don't come back after 4 seasons
        Assert.NotEqual(CollegeNights.TurnRounds(twenty, 2026), CollegeNights.TurnRounds(twenty, 2030));
        List<string> PairsNow() => cw.Season.Games.Where(g => g.Stage == "Conference").Select(g => CollegeWorld.PairKey(g.HomeId, g.AwayId)).Distinct().OrderBy(x => x).ToList();
        var firstPairs = PairsNow();
        cw.StartSeason(2027, new Rng(1));
        var second = LastHomeOpp();
        var secondPairs = PairsNow();
        // Review: a pair's two meetings stay a full pass apart (no home-and-away within a week).
        int closest = cw.Season.Games.Where(g => g.Stage == "Conference").GroupBy(g => CollegeWorld.PairKey(g.HomeId, g.AwayId)).Where(x => x.Count() == 2)
            .Min(x => x.Max(g => g.Date.DayNumber) - x.Min(g => g.Date.DayNumber));
        _out.WriteLine($"closest home-and-away pair: {closest} days apart");
        Assert.True(closest >= 21, $"a pair met twice {closest} days apart");
        int moved = first.Count(kv => kv.Value != second[kv.Key]);
        _out.WriteLine($"programs whose last home conference opponent changed: {moved} of {first.Count}");
        Assert.True(moved > first.Count * 3 / 4, $"only {moved} of {first.Count} moved");
        Assert.Equal(firstPairs, secondPairs);   // every pair still meets
    }

    [Fact]
    public void March_names_the_seeds_and_stakes_and_a_rivalry_names_its_series()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(5, 2026, GameSession.DefaultFullSim);
        var cw = world.College!;
        var (rv, a, b) = cw.Rivalries.Values.Where(r => r.Name == "Backyard Brawl").Select(r => (r, cw.Program(r.A)!, cw.Program(r.B)!)).First();
        var march = new CollegeGame { HomeId = a.Id, AwayId = b.Id, Event = CollegeWorld.Madness, Stage = "March Madness", Round = 1 };
        cw.Season.Seeds[a.Id] = 4; cw.Season.Seeds[b.Id] = 13;
        string welcome = CollegeNights.Welcome(cw, march, a, b, a.City, b.City, "Panthers", "Mountaineers")!;
        _out.WriteLine(welcome);
        Assert.Contains("the Round of 64", welcome);
        Assert.Contains($"No. 13 seed {b.City} against No. 4 seed {a.City}", welcome);
        Assert.Contains("neutral floor", welcome);
        var stakes = CollegeNights.Stakes(cw, march, a, b, a.City, b.City);
        stakes.ForEach(_out.WriteLine);
        Assert.Contains(stakes, l => l.Contains("on to the Round of 32") && l.Contains("season is over"));
        Assert.Contains(stakes, l => l.Contains($"the 13-seed {b.City} are looking for the upset"));
        Assert.Contains(stakes, l => l.StartsWith("The Backyard Brawl, and bragging rights"));
        Assert.Equal($"Second half of the Round of 64: No. 13 seed {b.City} lead No. 4 seed {a.City} 35-31.",
            CollegeNights.SecondHalf(cw, march, a, b, a.City, b.City, 31, 35));

        // A rivalry game at home, after two meetings: named in the welcome, the series in the stakes.
        cw.Series[CollegeWorld.PairKey(a.Id, b.Id)] = new RivalrySeries { LoWins = a.Id < b.Id ? 2 : 1, HiWins = a.Id < b.Id ? 1 : 2, Since = 2026 };
        var home = new CollegeGame { HomeId = a.Id, AwayId = b.Id, Stage = "Non-conference" };
        string w2 = CollegeNights.Welcome(cw, home, a, b, a.City, b.City, "Panthers", "Mountaineers")!;
        Assert.Equal($"Welcome to {a.City} for the Backyard Brawl: Mountaineers at Panthers.", w2);
        Assert.Equal($"The Backyard Brawl: {a.City} lead the series 2-1 since 2026-27.", CollegeNights.SeriesWords(cw, rv, a, b, a.City, b.City));
        Assert.Null(CollegeNights.SecondHalf(cw, home, a, b, a.City, b.City, 30, 30));
        // An ordinary home game keeps the caller's own welcome.
        var plain = cw.Season.Games.First(g => g.Event == null && cw.RivalryOf(g.HomeId, g.AwayId) == null);
        Assert.Null(CollegeNights.Welcome(cw, plain, cw.Program(plain.HomeId)!, cw.Program(plain.AwayId)!, "H", "A", "Hn", "An"));
    }

    [Fact]
    public void A_neutral_floor_has_no_home_crowd()
    {
        foreach (CrowdRead read in Enum.GetValues<CrowdRead>())
            for (int i = 0; i < 6; i++)
            {
                string line = CrowdCalls.NeutralLine(read, i, "Duke", "Virginia Tech", i % 2 == 0, i % 3 == 0);
                string clause = CrowdCalls.NeutralClause(read, i, "Duke", "Virginia Tech");
                foreach (var text in new[] { line, clause })
                {
                    Assert.DoesNotContain("building", text);
                    Assert.DoesNotContain("home crowd", text);
                    Assert.DoesNotContain("silences the crowd", text);
                }
                if (read == CrowdRead.Silenced) Assert.Contains("Virginia Tech", line);   // the visitors' end answers its own basket
            }
        Assert.Equal(CrowdCalls.Line(CrowdRead.Erupt, 0, "Duke", false, false), CrowdCalls.Line(CrowdRead.Erupt, 0, "Duke", false, false, neutral: false));
    }

    [Fact]
    public void Senior_Night_introduces_the_seniors_with_their_years_before_the_tip()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(5, 2026, GameSession.DefaultFullSim);
        var cw0 = world.College!;
        int id = cw0.Programs.Where(t => cw0.FinalYear(t).Count >= 2).OrderByDescending(p => cw0.Prestige[p.Id]).First().Id;
        var dir = Path.Combine(Path.GetTempPath(), $"hw-k61-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var s = GameSession.NewGame(5, id, Path.Combine(dir, "career.hwsave"));
            var cw = s.World.College!;
            var last = cw.LastHomeGame(id)!;
            var seniors = cw.FinalYear(s.HumanTeam);
            var starters = new HashSet<int> { seniors[^1].Id };
            var lines = s.SeniorNightTip(last, starters);
            lines.ForEach(_out.WriteLine);
            Assert.StartsWith($"It's Senior Night in {s.HumanTeam.City}", lines[0]);
            Assert.Contains($"{seniors.Count} seniors are introduced for the last time at home", lines[0]);
            Assert.StartsWith($"{seniors[^1].Name}, starting tonight", lines[1]);   // the starters first
            Assert.Equal(Math.Min(4, seniors.Count) + 1 + (seniors.Count > 4 ? 1 : 0), lines.Count);
            // Any other night, and on the road: nothing.
            var other = cw.GamesOf(id).First(g => g.HomeId == id && g != last);
            Assert.Empty(s.SeniorNightTip(other, starters));
            var away = cw.GamesOf(id).First(g => g.AwayId == id);
            Assert.Empty(s.SeniorNightTip(away, starters));
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); try { Directory.Delete(dir, true); } catch { } }
    }
}
