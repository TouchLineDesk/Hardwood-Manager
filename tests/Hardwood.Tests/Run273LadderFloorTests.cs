using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 273, K51's fringe-veteran half (hunt 43): Kansas City Basketball Club (tier 5, seed 2026), May 11 2027: "These 24 would
/// come", led by Caris LeVert (CA 106, 32) at $320K × 2, Kris Dunn at $100K, Andre Drummond at $90K, Max Strus at $120K. They
/// sat just under run 265's −5 foot (#1324), so nothing but tier 5's own scale priced them. A free agent good enough for a
/// higher US tier now asks a lower one the share of that tier's wage the NBA's summer ramp uses (0 five under its average
/// player, 75% at it).
/// </summary>
[Collection(SharedUiState.Name)]
public class Run273LadderFloorTests
{
    private readonly ITestOutputHelper _out;
    public Run273LadderFloorTests(ITestOutputHelper o) => _out = o;

    private static Player FreeUp(GameSession s, Player p)
    {
        s.League.Teams.Concat(s.World.Competitions.SelectMany(c => c.Clubs)).First(t => t.Roster.Contains(p)).Roster.Remove(p);
        p.TeamId = null; p.Contract = null; s.League.FreeAgents.Add(p);
        return p;
    }

    private static GameSession Career(string tier, ulong seed, out Team club)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
        club = world[tier].Clubs.FirstOrDefault(t => t.City == "Kansas City") ?? world[tier].Clubs.OrderBy(t => QuickSim.Strength(t)).First();
        return GameSession.NewGame(seed, club.Id, null);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]   // run 274: it builds a card (UI brushes); off the UI thread it broke Run259 when run first
    public void A_tier_5_club_pays_an_nba_veteran_what_the_g_league_would()
    {
        var s = Career(UsaPyramid.Tier5, 2026, out var club);
        double top = s.World.Options(s.League.Teams[0].Roster[0])[0].Level;
        var g = s.World[UsaPyramid.Tier2];
        double gLevel = s.World.Levels[UsaPyramid.Tier2], t5 = s.World.Levels[UsaPyramid.Tier5];
        _out.WriteLine($"{club.FullName}; NBA level {top:0.0}, G League {gLevel:0.0} (scale {g.Profile.SalaryScale}), tier 5 {t5:0.0} (scale {s.MySalaryScale})");
        // The hunt's LeVert: a real NBA veteran under the NBA's −5 foot, still well above the G League's average player.
        var vets = s.League.Teams.SelectMany(t => t.Roster)
            .Where(p => p.CurrentAbility < top - 5 && p.CurrentAbility >= gLevel + 1 && p.Age(s.Today) >= 30).OrderBy(p => p.Id).Take(4).ToList();
        Assert.NotEmpty(vets);
        foreach (var v in vets) FreeUp(s, v);
        int y = s.World.SummerEnded + 1;
        foreach (bool open in new[] { true, false })
        {
            s.World.SummerStarted = y;
            if (!open) s.World.SummerEnded = y;
            Assert.Equal(open, s.World.TopMarketOpen);
            foreach (var v in vets)
            {
                long usual = (long)(ContractMarket.MarketSalary(v.CurrentAbility, v.Age(s.Today), s.League.Finance) * s.MySalaryScale);
                long gWage = (long)(ContractMarket.MarketSalary(v.CurrentAbility, v.Age(s.Today), Finance.HardCapDefault) * g.Profile.SalaryScale);
                var ask = s.PeekDemand(v).Wage;
                var note = s.AskingFloorNote(v);
                _out.WriteLine($"  market {(open ? "open" : "closed")}: {v.Name} CA {v.CurrentAbility} ({v.Age(s.Today)}): tier-5 wage {Budgets.Money(usual)}, G League {Budgets.Money(gWage)}, asks {Budgets.Money(ask)}; {note}");
                Assert.True(ask >= gWage * 0.75 - 10_000, "he asks most of what the G League pays him");
                Assert.True(ask > usual * 2);
                Assert.NotNull(note);
                Assert.Equal(s.MyLadderFloor(v).Floor, s.MyAskingFloor(v));   // under the NBA's −5 foot, the ladder sets his ask
                Assert.Contains("good enough to play in the " + g.Profile.Name, note);
                var row = SummerCards.FreeAgent(s, v, s.Today, false, s.MyWageRoom);
                // No longer "would come" inside a tier-5 budget at a tier-5 price. Run 338: unless the club's wage room really
                // covers his G League ask (the world's pyramid is rated lower, so Kansas City's budget on seed 2026 now does).
                Assert.True(row.Reach != 0 || ask <= s.MyWageRoom, $"reach {row.Reach}, ask {ask}, room {s.MyWageRoom}");
            }
        }
    }

    [Fact]
    public void The_ladder_ramps_from_five_under_the_tier_and_leaves_its_own_level_alone()
    {
        var s = Career(UsaPyramid.Tier5, 2026, out _);
        double gLevel = s.World.Levels[UsaPyramid.Tier2], t4 = s.World.Levels[UsaPyramid.Tier4];
        var pool = s.World.Competitions.SelectMany(c => c.Clubs).SelectMany(t => t.Roster).Concat(s.League.FreeAgents).ToList();
        // A tier-5 regular (under the bench of tier 4, the tier above) asks nothing extra.
        var regular = FreeUp(s, pool.First(p => p.CurrentAbility < t4 - 5 && p.TeamId != s.HumanTeam.Id));
        Assert.Equal(0, s.MyLadderFloor(regular).Floor);
        // A player under contract elsewhere can't take the higher tier's offers (review): no ladder.
        var contracted = pool.First(p => p.CurrentAbility >= gLevel && p.TeamId != null && p.TeamId != s.HumanTeam.Id);
        Assert.Equal(0, s.MyLadderFloor(contracted).Floor);
        // The ramp: a G League bench player (2 under its average) asks part of its wage; one at its average, 75%.
        var bench = FreeUp(s, pool.First(p => p.CurrentAbility > gLevel - 4 && p.CurrentAbility < gLevel - 1 && p.TeamId != s.HumanTeam.Id));
        var avg = FreeUp(s, pool.First(p => p.CurrentAbility >= gLevel && p.CurrentAbility <= gLevel + 2 && p.TeamId != s.HumanTeam.Id));
        Assert.True(s.MyLadderFloor(bench).Floor > 0);
        Assert.True(s.MyLadderFloor(bench).Floor < s.MyLadderFloor(avg).Floor);
        Assert.Equal(0.75, ContractMarket.TopLeagueShare(avg.CurrentAbility, gLevel), 6);

        // Your own players renew on the usual floor (#1325): no ladder for them.
        var mine = s.HumanTeam.Roster.OrderByDescending(p => p.CurrentAbility).First();
        Assert.Equal(0, s.MyLadderFloor(mine).Floor);
    }

    [Fact]
    public void The_g_league_the_nba_and_clubs_abroad_are_untouched()
    {
        // The G League: no US tier above it but the NBA, whose summer ramp (runs 265, 271) is its own rule.
        var g = Career(UsaPyramid.Tier2, 9, out _);
        var p = FreeUp(g, g.World.Competitions.SelectMany(c => c.Clubs).SelectMany(t => t.Roster).First(x => x.TeamId != g.HumanTeam.Id && x.CurrentAbility > 100));
        Assert.Equal(0, g.MyLadderFloor(p).Floor);

        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var nba = GameSession.NewGame(2026, league.Teams[0].Id, null);
        Assert.Equal(0, nba.MyLadderFloor(FreeUp(nba, nba.League.Teams[1].Roster[0])).Floor);

        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        var acb = world.Competitions.First(c => c.Profile.Name.Contains("ACB"));
        var abroad = GameSession.NewGame(31, acb.Clubs[0].Id, null);
        Assert.Equal(0, abroad.MyLadderFloor(FreeUp(abroad, abroad.League.Teams[1].Roster[0])).Floor);
    }
}
