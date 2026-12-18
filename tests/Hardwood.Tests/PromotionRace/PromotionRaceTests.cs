using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.PromotionRaces;

/// <summary>
/// Run 476 (USA depth plan L3; the critic's K8): the promotion race. Stories at 10, 5 and 1 league games left while the race
/// is open, what it takes (wins on your own, or the help you need), "if it ended today", a Home race card, the studio's final
/// night, promotion night and the great escape.
/// </summary>
public class PromotionRaceTests
{
    private readonly ITestOutputHelper _out;
    public PromotionRaceTests(ITestOutputHelper output) => _out = output;

    private static GameWorld NewWorld(ulong seed = 3)
    {
        var nabl = new WorldGenerator(new Rng(seed)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        return GameWorld.Generate(nabl, seed, Array.Empty<string>(), new DateOnly(2026, 10, 1));
    }

    /// <summary>A division of four, eight rounds of a round robin, one game a day: the results come from <paramref name="beats"/>.</summary>
    private static (List<Team> Div, DateOnly Day1) Script(WorldCompetition c, Func<int, Team, Team, bool> homeWins)
    {
        var div = UsaPyramid.Divisions(c.Key, c.Clubs)[0].Teams.Take(4).ToList();
        var (a, b, cc, d) = (div[0], div[1], div[2], div[3]);
        var day1 = new DateOnly(2027, 3, 1);
        var rounds = new[] { new[] { (a, b), (cc, d) }, new[] { (a, cc), (b, d) }, new[] { (a, d), (b, cc) } };
        var fixtures = new List<Fixture>();
        for (int r = 0; r < 12; r++)
            foreach (var (x, y) in rounds[r % 3])
            {
                var (home, away) = r % 2 == 0 ? (x, y) : (y, x);
                bool hw = homeWins(r, home, away);
                fixtures.Add(new Fixture { Index = fixtures.Count, Date = day1.AddDays(r), HomeId = home.Id, AwayId = away.Id, HomePts = hw ? 90 : 80, AwayPts = hw ? 80 : 90 });
            }
        c.Season = new CompetitionSeason { Year = 2026, Participants = div.Select(t => t.Id).ToList(), Fixtures = fixtures };
        return (div, day1);
    }

    [Fact]
    public void The_race_says_how_far_back_what_it_takes_and_where_it_would_end()
    {
        var c = NewWorld()[UsaPyramid.Tier3];
        // The table order wins every game: after four rounds A 4-0, B 2-2, C 2-2, D 0-4, eight left each.
        var (div, day1) = Script(c, (r, h, aw) => UsaPyramid.Divisions(c.Key, c.Clubs)[0].Teams.Take(4).ToList() is var l && l.IndexOf(h) < l.IndexOf(aw));
        // After four rounds: A 4-0, B 3-1; eight left each.
        var r4 = PromotionRace.Of(c, div[1], day1.AddDays(3))!;
        _out.WriteLine(string.Join(" | ", r4.Order.Select(o => $"{o.Team.Abbreviation} {o.W}-{o.L} ({o.Left})")));
        Assert.InRange(r4.Place, 2, 3);
        Assert.Equal(2.0, r4.Back);
        Assert.Equal(8, r4.Me.Left);
        Assert.True(r4.UpAlive);
        Assert.True(r4.EvenSchedule);
        Assert.Equal(UsaPyramid.Fate.Stays, PromotionRace.IfItEndedToday(r4));
        // B needs help: A can still reach 12 wins, B at most 11.
        Assert.True(r4.WinsToClinch > r4.Me.Left);
        var a4 = PromotionRace.Of(c, div[0], day1.AddDays(3))!;
        Assert.True(a4.First);
        Assert.Equal(-2.0, a4.Back);
        Assert.Equal(7, a4.WinsToClinch);
        Assert.Equal(UsaPyramid.Fate.Up, PromotionRace.IfItEndedToday(a4));
        Assert.Equal(a4.Order[1].MaxWins - a4.Me.W + 1, a4.WinsToClinch);
        // D is bottom and can still climb (C has lost only to A and B).
        var d4 = PromotionRace.Of(c, div[3], day1.AddDays(3))!;
        Assert.True(d4.Bottom);
        Assert.True(d4.DownAlive);
        Assert.Equal(UsaPyramid.Fate.Down, PromotionRace.IfItEndedToday(d4));
        Assert.True(PromotionRace.Live(d4));
        // Once settled the race isn't live: D at 0-11 can't catch C.
        var d11 = PromotionRace.Of(c, div[3], day1.AddDays(10))!;
        Assert.False(PromotionRace.Live(d11));
        // Tier 5 sends nobody down: no relegation fight there.
        var c5 = NewWorld()[UsaPyramid.Tier5];
        var (div5, d5) = Script(c5, (r, h, aw) => UsaPyramid.Divisions(c5.Key, c5.Clubs)[0].Teams.Take(4).ToList() is var l && l.IndexOf(h) < l.IndexOf(aw));
        Assert.False(PromotionRace.Of(c5, div5[3], d5.AddDays(2))!.DownAlive);
    }

    /// <summary>A real tier-4 career whose division is scripted: you and one rival win everything else; you take the meetings.</summary>
    [Fact]
    public void A_lower_tier_coach_hears_the_race_at_ten_five_and_promotion_night()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var s = GameSession.NewGame(2026, world[UsaPyramid.Tier4].Clubs[5].Id, null);
        var c = s.HumanLeague!;
        var me = s.HumanTeam;
        var div = UsaPyramid.Divisions(c.Key, c.Clubs).First(d => d.Teams.Contains(me)).Teams;
        var rival = div.First(t => t != me);
        var ids = div.Select(t => t.Id).ToHashSet();
        int Power(int id) => id == me.Id ? 3 : id == rival.Id ? 2 : ids.Contains(id) ? 0 : 1;
        // The rival loses its last meeting with you late, so the race goes deep.
        foreach (var f in c.Season.Fixtures.Where(f => f.Stage == CompetitionSeason.RegularSeason && (ids.Contains(f.HomeId) || ids.Contains(f.AwayId))))
        {
            bool homeWins = Power(f.HomeId) > Power(f.AwayId) || Power(f.HomeId) == Power(f.AwayId) && f.Index % 2 == 0;
            (f.HomePts, f.AwayPts) = homeWins ? (90, 80) : (80, 90);
        }
        var mine = c.Season.Fixtures.Where(f => f.Stage == CompetitionSeason.RegularSeason && (f.HomeId == me.Id || f.AwayId == me.Id)).OrderBy(f => f.Date).ToList();
        var settle = Enumerable.Range(0, 400).Select(i => s.Today.AddDays(i)).First(d => UsaPyramid.DivisionFate(c, me, d) != UsaPyramid.Fate.Open);
        _out.WriteLine($"{me.FullName} v {rival.FullName}: settles {settle}, last game {mine[^1].Date}");
        string card = "";
        for (int i = 0; i < 400 && s.Today <= settle; i++)
        {
            s.AdvanceDay();
            var r = PromotionRace.Of(c, me, s.Today);
            if (card == "" && r != null && r.Me.Left <= GameSession.RaceCardFrom) card = s.RaceCard();
        }
        var race = s.Inbox.Where(m => m.Title.StartsWith("The promotion race") || m.Title.StartsWith("The relegation fight")).OrderBy(m => m.Date).ToList();
        foreach (var m in race) _out.WriteLine($"{m.Date} {m.Title}\n{m.Body}\n");
        Assert.InRange(race.Count, 1, 3);
        Assert.All(race, m => Assert.Equal("Board", m.Category));
        Assert.Contains(race, m => m.Body.Contains($"If it ended today, {me.FullName} go up to the ") && m.Body.Contains("first place is yours"));
        var promoted = s.Inbox.Single(m => m.Title.StartsWith("Promoted: up to "));
        _out.WriteLine($"{promoted.Date} {promoted.Title}\n{promoted.Body}\nCard: {card}");
        Assert.Contains("Promotion night", promoted.Body);
        Assert.StartsWith("The race: top by", card);
        Assert.Contains("if it ended today, you'd go up to", card);
        // Played on, nothing repeats.
        for (int i = 0; i < 5; i++) s.AdvanceDay();
        Assert.Equal(race.Count, s.Inbox.Count(m => m.Title.StartsWith("The promotion race") || m.Title.StartsWith("The relegation fight")));
    }

    [Fact]
    public void The_race_story_reads_right_on_the_final_night()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        var s = GameSession.NewGame(31, world[UsaPyramid.Tier3].Clubs[3].Id, null);
        var c = s.HumanLeague!;
        var me = s.HumanTeam;
        // Script a small division where you're bottom with one game left and a win takes you off it.
        var others = UsaPyramid.Divisions(c.Key, c.Clubs).First(d => d.Teams.Contains(me)).Teams.Where(t => t != me).ToList();
        var day1 = s.Today.AddDays(1);
        var fixtures = new List<Fixture>();
        void Game(int day, Team h, Team a, bool hw, bool played = true) =>
            fixtures.Add(new Fixture { Index = fixtures.Count, Date = day1.AddDays(day), HomeId = h.Id, AwayId = a.Id, HomePts = played ? hw ? 90 : 80 : null, AwayPts = played ? hw ? 80 : 90 : null });
        // Everyone 1-1 except you 0-2 after two days; day 3: you v the club you trail, others play each other.
        Game(0, others[0], me, true); Game(0, others[1], others[2], true);
        Game(1, others[1], me, true); Game(1, others[2], others[0], true);
        Game(2, me, others[2], true, played: false); Game(2, others[0], others[1], true, played: false);
        c.Season = new CompetitionSeason { Year = c.Season.Year, Participants = c.Season.Participants, Fixtures = fixtures };
        var r = PromotionRace.Of(c, me, day1.AddDays(1))!;
        Assert.True(r.Bottom);
        Assert.Equal(1, r.Me.Left);
        var (title, body) = s.RaceStory(r, day1.AddDays(1));
        _out.WriteLine($"{title}\n{body}");
        Assert.Equal("The relegation fight: it comes down to the final night", title);
        Assert.Contains("You're bottom", body);
        Assert.Contains($"If it ended today, {me.FullName} ", body);
        Assert.Contains("point difference decides", body);
        Assert.Contains("go down to", body);
        Assert.Contains("point difference", body);
    }
}

/// <summary>Run 476's measure (env-gated: HW_RUN476_PROBE=1): real lower-tier seasons played day by day; the race messages and
/// the season's message count with and without them.</summary>
public class PromotionRaceProbe
{
    private readonly ITestOutputHelper _out;
    public PromotionRaceProbe(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Probe()
    {
        if (Environment.GetEnvironmentVariable("HW_RUN476_PROBE") != "1") return;
        foreach (ulong seed in new ulong[] { 2026, 31 })
        foreach (var key in new[] { UsaPyramid.Tier2, UsaPyramid.Tier3, UsaPyramid.Tier4, UsaPyramid.Tier5 })
        {
            var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
            var s = GameSession.NewGame(seed, world[key].Clubs[9].Id, null);
            var c = s.HumanLeague!;
            var last = c.Season.Fixtures.Where(f => f.Stage == CompetitionSeason.RegularSeason && (f.HomeId == s.HumanTeam.Id || f.AwayId == s.HumanTeam.Id)).Max(f => f.Date);
            int total = 0; var seen = new HashSet<int>(); string card = "";
            for (int i = 0; i < 260 && s.Today <= last.AddDays(2); i++)
            {
                s.AdvanceDay();
                foreach (var m in s.Inbox) if (seen.Add(m.Id)) total++;
                if (card == "" && s.RaceCard() is { Length: > 0 } rc) card = $"{s.Today} {rc}";
            }
            var race = s.Inbox.Where(m => m.Title.StartsWith("The promotion race") || m.Title.StartsWith("The relegation fight")).ToList();
            var fate = s.Inbox.Where(m => m.Category == "Board" && (m.Title.StartsWith("Relegated:") || m.Title.StartsWith("Promoted:") || m.Title.StartsWith("Season settled") || m.Title.StartsWith("Division won") || m.Title.StartsWith("The great escape"))).ToList();
            var r = PromotionRace.Of(c, s.HumanTeam, s.Today);
            _out.WriteLine($"== {seed} {key} {s.HumanTeam.FullName}: {r?.Me.W}-{r?.Me.L} place {r?.Place}; messages to {s.Today}: {total} (without the race: {total - race.Count}); race {race.Count}");
            foreach (var m in race.Concat(fate).OrderBy(m => m.Date)) _out.WriteLine($"  {m.Date} {m.Title} | {m.Body.Replace("\n\n", " / ")}");
            _out.WriteLine($"  card: {card}");
        }
    }
}
