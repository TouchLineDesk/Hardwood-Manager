using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;

namespace Hardwood.Tests;

/// <summary>H279 + H338 (D87 B): releasing a player under contract costs half of what's left on his deal (plus the wages
/// he has already earned this season, which the books still owe), and he can't sign straight back.</summary>
public class ReleaseCostTests
{
    private static GameSession Boston(string path)
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        return GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
    }

    private static Player BenchWithYears(GameSession s, int years, int skip = 0)
    {
        var p = s.HumanTeam.Roster.Where(p => !s.MyExpiring.Contains(p)).OrderBy(p => p.CurrentAbility).Skip(skip).First();
        p.Contract = new Contract { Salary = 8_000_000, Years = years, StartSeason = s.League.Season };
        return p;
    }

    [Fact]
    public void Before_the_opener_a_release_costs_half_the_deal_and_he_cant_sign_back_even_after_a_reload()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-release-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = Boston(path);
            Assert.True(s.MyGames().All(g => !g.Played));
            var p = BenchWithYears(s, 3);
            var cost = s.ReleaseCostOf(p);
            Assert.Equal(0, cost.Earned);
            Assert.Equal(24_000_000, cost.Left);
            Assert.Equal(12_000_000, cost.Charge);
            Assert.Equal(12_000_000, cost.Saved);
            Assert.Contains("$12M", s.ReleaseCostLine(p));

            long bank = s.HumanTeam.Money.Balance;
            Assert.Null(s.Waive(p));
            Assert.Equal(bank - 12_000_000, s.HumanTeam.Money.Balance);
            Assert.Contains(p, s.League.FreeAgents);
            Assert.Contains("It cost the club $12M", s.Inbox.First(m => m.Title == $"Released {p.Name}").Body);

            // H338: he can't sign straight back, whatever you offer.
            Assert.StartsWith($"You released {p.Name}", s.CannotTalk(p));
            var reply = s.Offer(p, 30_000_000, 1);
            Assert.False(reply.Accepted);
            Assert.DoesNotContain(p, s.HumanTeam.Roster);
            // Nor bought back for a fee within the year (review), nor signed for you by the summer's fill or your director.
            s.AgreedFees[p.Id] = 1_000_000;
            Assert.StartsWith($"You released {p.Name}", s.CannotTalk(p));
            s.AgreedFees.Remove(p.Id);
            Assert.NotNull(s.World.BarredFromManaged);
            Assert.True(s.World.BarredFromManaged!(p));

            // The bar and the bank survive a reload.
            s.SaveNow();
            var l = GameSession.Load(path);
            var again = l.League.FreeAgents.Single(x => x.Id == p.Id);
            Assert.StartsWith($"You released {p.Name}", l.CannotTalk(again));
            Assert.Equal(bank - 12_000_000, l.HumanTeam.Money.Balance);

            // A year on, he may come back.
            var bar = l.WaivedPlayers.Single(w => w.PlayerId == p.Id);
            Assert.Equal(l.Today.AddDays(GameSession.WaiverBarDays), bar.Until);
            l.WaivedPlayers[0] = bar with { Until = l.Today };
            Assert.Null(l.WaiverBar(again));
        }
        finally { try { File.Delete(path); } catch { } }
    }

    [Fact]
    public void Halfway_through_the_season_he_keeps_what_he_earned_and_half_of_what_is_left()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-release-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = Boston(path);
            while (s.Today < new DateOnly(2027, 1, 20)) s.AdvanceDay();
            var games = s.MyGames();
            double left = games.Count(g => !g.Played) / (double)games.Count;
            Assert.InRange(left, 0.2, 0.8);

            var p = BenchWithYears(s, 2);
            var cost = s.ReleaseCostOf(p);
            // He earned the played share of this season; what's left is the rest of it plus next season.
            Assert.InRange(cost.Earned, 8_000_000 * (1 - left) - 10_000, 8_000_000 * (1 - left) + 10_000);
            Assert.InRange(cost.Left, 8_000_000 * (1 + left) - 10_000, 8_000_000 * (1 + left) + 10_000);
            Assert.Equal(cost.Earned + cost.Left / 2, cost.Charge);
            // Against keeping him (two seasons' pay), the release saves exactly the other half of what's left.
            Assert.InRange(16_000_000 - cost.Charge - cost.Saved, -20_000, 20_000);

            // A final-year deal costs only this season's share.
            var last = BenchWithYears(s, 1, skip: 1);
            Assert.NotSame(p, last);
            Assert.InRange(s.ReleaseCostOf(last).Left, 8_000_000 * left - 10_000, 8_000_000 * left + 10_000);

            long bank = s.HumanTeam.Money.Balance;
            Assert.Null(s.Waive(p));
            Assert.Equal(bank - cost.Charge, s.HumanTeam.Money.Balance);
        }
        finally { try { File.Delete(path); } catch { } }
    }

    [Fact]
    public void A_deal_that_is_up_costs_nothing_and_bars_nothing()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-release-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = Boston(path);
            var p = s.HumanTeam.Roster.OrderBy(p => p.CurrentAbility).First();
            p.Contract = null;
            Assert.Equal(ReleaseCost.None, s.ReleaseCostOf(p));
            Assert.Equal("", s.ReleaseCostLine(p));
        }
        finally { try { File.Delete(path); } catch { } }
    }
}
