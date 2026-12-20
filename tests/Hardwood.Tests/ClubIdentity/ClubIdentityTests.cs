using Hardwood.Core.Persistence;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.ClubIdentity;

/// <summary>
/// Run 490 (USA depth plan L7): club identity for every lower US club. A made-up club has a founding year (a real G League club
/// doesn't: the game doesn't hold its history); each summer its season goes into its book (record, league, place, its men);
/// a retired club legend's number is raised at its first home game; your club's 25th season is marked; and it all survives a
/// reload.
/// </summary>
public class ClubIdentityTests
{
    private readonly ITestOutputHelper _out;
    public ClubIdentityTests(ITestOutputHelper output) => _out = output;

    private static GameSession Career(ulong seed, string key, string? path = null)
    {
        var world = GameSession.NewGame(seed, humanTeamId: 1, savePath: null).World;
        var club = world.Competitions.First(c => c.Key == key).Clubs.OrderBy(t => t.Id).First();
        return GameSession.NewGame(seed, club.Id, path);
    }

    private static void Until(GameSession s, Func<bool> done, DateOnly by)
    {
        int guard = 0;
        while (!done() && s.Today < by && guard++ < 2000) { if (s.Phase == SessionPhase.Offseason && s.Today.Month >= 7) s.AdvanceOffseason(); else s.AdvanceDay(); }
    }

    [Fact]
    public void A_made_up_club_has_a_stable_founding_year_and_a_real_one_has_none()
    {
        var s = Career(31, UsaPyramid.Tier4);
        var me = s.HumanTeam;
        var founded = Assert.IsType<int>(s.FoundedOf(me));
        Assert.InRange(founded, 1946, 2016);
        Assert.Equal(founded, s.FoundedOf(me));
        Assert.Equal(ClubLegacy.FoundedFor(me), founded);
        // Founding years spread across the tier (not one year for everybody).
        var tier = s.World.Competitions.First(c => c.Key == UsaPyramid.Tier4).Clubs;
        Assert.True(tier.Select(t => s.FoundedOf(t)).Distinct().Count() >= 15, "founding years should vary");
        // A real G League club and an NBA franchise: no made-up year.
        var real = s.World.Competitions.First(c => c.Key == UsaPyramid.Tier2).Clubs.First(t => GLeagueClubs.Of(t) != null);
        Assert.Null(s.FoundedOf(real));
        Assert.Null(s.FoundedOf(s.League.Teams[0]));
        // The Team page's facts name it on day one.
        var o = TeamOverview.Build(s, me);
        Assert.Contains(o.Info, i => i.Label == "Founded" && i.Value == founded.ToString());
        Assert.DoesNotContain(TeamOverview.Build(s, real).Info, i => i.Label == "Founded");
        Assert.Contains(o.Numbers, n => n.Label == "Record (this season)");   // no season kept yet
        // The book rides in the save's honours JSON; an older save's has none.
        var back = SaveFile.FromJson<HonourBook>(SaveFile.ToJson(s.League.Honours))!;
        Assert.Equal(founded, back.Clubs[me.Id].Founded);
        Assert.Empty(SaveFile.FromJson<HonourBook>("{\"Nights\":[]}")!.Clubs);
        // The legend line.
        Assert.True(ClubLegacy.IsLegend(new ClubMan { Seasons = 7, Games = 300, Points = 5000 }));
        Assert.False(ClubLegacy.IsLegend(new ClubMan { Seasons = 7, Games = 397, Points = 5912 }));   // 14.9 a game
        Assert.False(ClubLegacy.IsLegend(new ClubMan { Seasons = 5, Games = 300, Points = 5000 }));   // too few seasons
        Assert.False(ClubLegacy.IsLegend(new ClubMan { Seasons = 7, Games = 358, Points = 3478 }));   // a role player (9.7 a game)
    }

    [Fact]
    public void The_summer_keeps_the_season_a_retired_legend_gets_his_night_and_the_25th_season_is_marked_across_a_reload()
    {
        string dir = Path.Combine(Path.GetTempPath(), "hw-l7-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "l7.hwsave");
        try
        {
            var s = Career(77, UsaPyramid.Tier4, path);
            var me = s.HumanTeam;
            var book = s.ClubBookOf(me)!;
            // A club legend who has already retired (seven seasons here before this career), and a club 25 seasons old next autumn.
            var far = s.World.Competitions.First(x => x.Key == UsaPyramid.Tier5).Clubs.OrderBy(t => t.Id).Last();
            var legend = far.Roster.OrderBy(p => p.CurrentAbility).ThenBy(p => p.Id).First();
            far.Roster.Remove(legend); legend.TeamId = null; legend.Contract = null; s.League.Retired.Add(legend);
            book.Men[legend.Id] = new ClubMan { Name = legend.Name, Seasons = 7, Games = 352, Points = 5600, LastSeason = 2025 };
            book.Founded = 2003;   // 2027-28 is its 25th season

            Until(s, () => book.Years.Count > 0, new DateOnly(2027, 8, 1));
            var y = Assert.Single(book.Years);
            var c = s.World.Competitions.First(x => x.Season.Year == 2026 && x.Clubs.Contains(me) && UsaPyramid.IsPyramid(x.Key));
            var row = c.Season.Table().First(r => r.TeamId == me.Id);
            _out.WriteLine($"{me.FullName} {y.Season} {y.League} {y.Wins}-{y.Losses} place {y.Place} '{y.Result}'; men {book.Men.Count}");
            Assert.Equal((row.Wins, row.Losses), (y.Wins, y.Losses));
            Assert.Equal(c.Profile.Short, y.League);
            Assert.True(y.Place >= 1);
            Assert.True(book.Men.Count >= 10, "the season's men are in the book");
            Assert.All(book.Men.Values.Where(m => m.LastSeason == 2026), m => Assert.Equal(1, m.Seasons));
            Assert.Contains(legend.Id, book.Retired);
            Assert.Contains(legend.Id, book.Judged);
            Assert.Single(s.League.Honours.Nights, n => n.Kind == "jersey" && n.ClubId == me.Id && n.PlayerIds[0] == legend.Id);
            Assert.Single(s.League.Honours.Nights, n => n.Kind == "anniversary" && n.ClubId == me.Id && n.Year == 2027);
            // Every pyramid club kept its season.
            foreach (var t in c.Clubs) Assert.Single(s.League.Honours.Clubs[t.Id].Years);

            // The new season: the first home game.
            Until(s, () => s.World.FixturesOf(me.Id).Any(x => x.fixture.HomeId == me.Id && x.fixture.Date >= new DateOnly(2027, 9, 1)), new DateOnly(2027, 12, 1));
            var first = s.World.FixturesOf(me.Id).Select(x => x.fixture).Where(f => f.HomeId == me.Id && f.Date >= new DateOnly(2027, 9, 1)).OrderBy(f => f.Date).First();
            Until(s, () => s.Today >= first.Date, first.Date);
            Assert.Equal(first.Date, s.Today);
            s.SaveNow();
            var tip = s.HonourNightTip(me, s.World.TeamById(first.AwayId)!);
            foreach (var l in tip) _out.WriteLine(l);
            Assert.Contains(tip, l => l.Contains($"{legend.Name}'s jersey"));
            Assert.Contains(tip, l => l.Contains("25th season") && l.Contains("2003"));

            // A reload keeps the book, the retired number and the nights waiting.
            var r = GameSession.Load(path);
            var rb = r.League.Honours.Clubs[me.Id];
            Assert.Equal(2003, rb.Founded);
            Assert.Contains(legend.Id, rb.Retired);
            Assert.Equal(2, r.League.Honours.Nights.Count(n => n.ClubId == me.Id && n.On == null && n.Kind is "jersey" or "anniversary"));

            s.AdvanceDay();
            var jersey = s.Inbox.Single(m => m.Title == $"{me.FullName} raise {legend.Name}'s jersey to the rafters");
            _out.WriteLine($"{jersey.Title}\n{jersey.Body}");
            Assert.Contains("352 games for them over 7 seasons, with 5,600 points", jersey.Body);
            var party = s.Inbox.Single(m => m.Title == $"{me.FullName}: the 25th season");
            _out.WriteLine($"{party.Title}\n{party.Body}");
            Assert.Contains("founded in 2003", party.Body);
            Assert.Contains($"they're {y.Wins}-{y.Losses}", party.Body);
            Assert.All(s.League.Honours.Nights.Where(n => n.ClubId == me.Id), n => Assert.Equal(first.Date, n.On));

            // The Team page: the all-time record, the seasons, the retired number.
            var o = TeamOverview.Build(s, me);
            Assert.Contains(o.Numbers, n => n.Label == "Record");
            Assert.Contains(o.Numbers, n => n.Label == "Seasons" && n.Value == "2");
            Assert.Contains(o.Numbers, n => n.Label == "Promotions");
            Assert.Contains(o.Retired, x => x.Name.StartsWith(legend.Name));
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }
}
