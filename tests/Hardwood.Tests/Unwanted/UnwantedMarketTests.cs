using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Unwanted;

/// <summary>
/// Run 491 (USA depth plan L8): unwanted players and local players. A lower US club's coach hears once a season (on opening
/// night) about the free agents nobody signed who would play for him: undrafted seniors and veterans let go, each labelled
/// on Transactions; a local asks a little less and draws a crowd. The message isn't repeated (a reload included), never
/// reaches an NBA coach, and isn't sent when nobody would play for you.
/// </summary>
public class UnwantedMarketTests
{
    private readonly ITestOutputHelper _out;
    public UnwantedMarketTests(ITestOutputHelper output) => _out = output;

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

    private static List<InboxMessage> Market(GameSession s) => s.Inbox.Where(m => m.Title.StartsWith("The unwanted market")).ToList();

    [Fact]
    public void Season_two_opens_with_the_unwanted_market_once_labelled_and_a_local_draws_the_crowd_across_a_reload()
    {
        string dir = Path.Combine(Path.GetTempPath(), "hw-l8-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "l8.hwsave");
        try
        {
            var s = Career(31, UsaPyramid.Tier4, path);
            Assert.True(s.InUsaLowerLeague);
            // Season one: the pool is empty before any summer, so nothing is told (no filler).
            Until(s, () => s.Today >= new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 2));
            Assert.Empty(Market(s));
            // Through the summer to the second season's opening night.
            Until(s, () => Market(s).Count > 0, new DateOnly(2027, 11, 15));
            var msg = Assert.Single(Market(s));
            _out.WriteLine($"{msg.Date} {msg.Title}\n{msg.Body}");
            Assert.Equal(SessionPhase.RegularSeason, s.Phase);
            Assert.Contains("Undrafted senior (class of 2027)", msg.Body);
            Assert.Contains("eteran", msg.Body);
            Assert.Contains("Transactions", msg.Body);
            // Everyone on the market would talk, fits the owner's wages and would play; and is an unwanted kind.
            var market = s.UnwantedMarket();
            Assert.NotEmpty(market);
            var fit = new TransferFit(s.HumanTeam, s.MyRosterMax, s.Today);
            Assert.All(market, p =>
            {
                Assert.NotEqual(UnwantedKind.None, s.UnwantedKindOf(p));
                Assert.Null(s.CannotTalkWithRoom(p));
                Assert.True(s.WageFit(p).CanFit);
                Assert.True(fit.For(p).Improves);
                Assert.NotEqual("", s.UnwantedLabel(p));
            });
            // A player under contract is never "unwanted".
            Assert.All(s.HumanTeam.Roster, p => Assert.Equal(UnwantedKind.None, s.UnwantedKindOf(p)));

            // A local: his label says so, and signing him lifts the crowd's mood by the draw.
            var local = s.League.FreeAgents.Where(s.IsLocal).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).FirstOrDefault();
            Assert.NotNull(local);
            Assert.Contains("hometown", s.UnwantedLabel(local!), StringComparison.OrdinalIgnoreCase);
            int before = s.MyLocals().Count;
            double moodBefore = s.MyFanMood()!.Value;
            s.League.FreeAgents.Remove(local!);
            local!.TeamId = s.HumanTeam.Id;
            local.Contract = new Contract { Years = 1, Salary = s.League.Finance.MinSalary, StartSeason = s.League.Season };
            s.HumanTeam.Roster.Add(local);
            Assert.Equal(before + 1, s.MyLocals().Count);
            double expected = Math.Round(Math.Clamp(moodBefore + FanCulture.LocalDraw(before + 1) - FanCulture.LocalDraw(before), 0, 100), 1);
            Assert.Equal(expected, s.MyFanMood()!.Value, 1);

            // Told once a season, a reload included.
            s.SaveNow();
            var r = GameSession.Load(path);
            for (int i = 0; i < 4; i++) r.AdvanceDay();
            Assert.Single(Market(r));
            Assert.InRange(r.Inbox.Count(m => m.Title.StartsWith("Let go: ")), 0, GameSession.ReleasedPerSeason);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    [Fact]
    public void The_draw_is_capped_and_an_nba_coach_gets_no_unwanted_market()
    {
        Assert.Equal(0, FanCulture.LocalDraw(0));
        Assert.Equal(3, FanCulture.LocalDraw(1));
        Assert.Equal(6, FanCulture.LocalDraw(2));
        Assert.Equal(6, FanCulture.LocalDraw(5));
        Assert.Equal(100, FanCulture.WithLocals(98, 2));
        var s = GameSession.NewGame(77, humanTeamId: 1, savePath: null);
        Assert.False(s.InUsaLowerLeague);
        Assert.Empty(s.UnwantedMarket());
        Assert.Equal(("", ""), s.UnwantedStory());
        for (int i = 0; i < 20; i++) s.AdvanceDay();
        Assert.Empty(Market(s));
    }
}
