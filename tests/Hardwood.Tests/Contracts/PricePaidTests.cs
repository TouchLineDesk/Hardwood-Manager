using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Contracts;

/// <summary>H627 + H598: a player's value is held near the fee his club just paid. Before, a $0.54M buy from Franca read
/// $29.73M the day he signed (the NBA's money and a four-year deal), and Kyle Anderson's $0.70M fee read $0.07M.</summary>
public class PricePaidTests
{
    private readonly ITestOutputHelper _out;
    public PricePaidTests(ITestOutputHelper output) => _out = output;

    private static readonly DateOnly On = new(2027, 1, 2);

    [Fact]
    public void The_band_holds_for_a_year_then_eases_to_the_market_over_another()
    {
        var paid = new TransferMarket.Paid(540_000, On);
        Assert.Equal(29_730_000, TransferMarket.Anchored(29_730_000, null, On));                       // no fee: no anchor
        Assert.Equal(29_730_000, TransferMarket.Anchored(29_730_000, paid with { Fee = 0 }, On));       // a free signing
        Assert.Equal(1_080_000, TransferMarket.Anchored(29_730_000, paid, On), 0);                      // H627: 2× the fee
        Assert.Equal(1_080_000, TransferMarket.Anchored(29_730_000, paid, On.AddDays(364)), 0);         // through the summer and January
        Assert.Equal(270_000, TransferMarket.Anchored(70_000, paid, On), 0);                            // H598: half the fee
        Assert.Equal(700_000, TransferMarket.Anchored(700_000, paid, On), 0);                           // inside the band: unchanged
        double mid = TransferMarket.Anchored(29_730_000, paid, On.AddDays(365 + 182));
        Assert.InRange(mid, 14_000_000, 16_000_000);                                                     // halfway through the fade
        Assert.Equal(29_730_000, TransferMarket.Anchored(29_730_000, paid, On.AddDays(730)), 0);        // two years on: the market
        // No cliff: a day never moves the value by more than a day's share of the gap.
        double step = Enumerable.Range(0, 800).Max(d => Math.Abs(TransferMarket.Anchored(29_730_000, paid, On.AddDays(d + 1)) - TransferMarket.Anchored(29_730_000, paid, On.AddDays(d))));
        Assert.True(step <= (29_730_000 - 1_080_000) / 365.0 + 1, $"step {step}");
    }

    [Fact]
    public void A_new_signing_asks_near_his_fee_and_a_later_move_drops_the_anchor()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var path = Path.Combine(Path.GetTempPath(), $"hw-paid-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
            var p = s.HumanTeam.Roster.OrderByDescending(x => x.CurrentAbility).First();
            long market = s.AskingPrice(p);
            Assert.True(market > 10_000_000, $"market {market}");
            Assert.Null(s.PaidFor(p));

            s.TransferLog.Add(new TransferRecord(s.Today, p.Id, p.Name, 999, "Franca", s.HumanTeam.Id, s.HumanTeam.FullName, 540_000));
            Assert.Equal(new TransferMarket.Paid(540_000, s.Today), s.PaidFor(p));
            Assert.InRange(s.AskingPrice(p), 270_000, 1_080_000);
            Assert.InRange(s.ValueOf(p, s.MySalaryScale), 270_000, 1_080_000);

            // The anchor survives a reload (the transfer log is saved).
            s.SaveNow();
            var l = GameSession.Load(path);
            var again = l.HumanTeam.Roster.First(x => x.Id == p.Id);
            Assert.InRange(l.AskingPrice(again), 270_000, 1_080_000);

            // A computer club's paid signing keeps his market price: an anchor there would be a bargain for you (review High).
            var theirs = s.League.Teams.First(t => t != s.HumanTeam).Roster.OrderByDescending(x => x.CurrentAbility).First();
            long theirAsk = s.AskingPrice(theirs);
            s.TransferLog.Add(new TransferRecord(s.Today, theirs.Id, theirs.Name, 999, "Franca", theirs.TeamId!.Value, "Them", 540_000));
            Assert.Null(s.PaidFor(theirs));
            Assert.Equal(theirAsk, s.AskingPrice(theirs));

            // He moves on: the record no longer names his club, so the fee no longer holds his price.
            s.TransferLog.Add(new TransferRecord(s.Today, p.Id, p.Name, s.HumanTeam.Id, s.HumanTeam.FullName, 998, "Elsewhere", 900_000));
            Assert.Null(s.PaidFor(p));
            Assert.Equal(market, s.AskingPrice(p));
        }
        finally { foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*")) File.Delete(f); }
    }

    /// <summary>Rook's flip (hunt 82), played: Phoenix on seed 2026 on Jan 2 2027 buys the cheapest CA 118+ player abroad on
    /// his release clause, and reads his value. Env-gated (<c>HW_FLIPPROBE=1</c>): about a minute of season.</summary>
    [Fact]
    public void Flip_probe()
    {
        if (Environment.GetEnvironmentVariable("HW_FLIPPROBE") != "1") return;
        foreach (var seed in new[] { 2026UL, 77UL })
        {
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
            var path = Path.Combine(Path.GetTempPath(), $"hw-flip-{Guid.NewGuid():N}.hwsave");
            var s = GameSession.NewGame(seed, probe.Teams.First(t => t.Abbreviation == "PHX").Id, path);
            while (s.Today < new DateOnly(2027, 1, 2)) s.AdvanceDay();
            var buys = s.Market().Where(x => !s.League.Teams.Contains(x.club) && x.player.CurrentAbility >= 118 && x.player.Age(s.Today) <= 22
                                             && x.player.Contract is { Buyout: > 0 } && s.WontCome(x.player) == null)
                .OrderBy(x => x.player.Contract!.Buyout).Take(3).ToList();
            foreach (var (p, club) in buys)
            {
                long fee = p.Contract!.Buyout;
                var r = s.Bid(p, fee);
                if (r.Answer != BidAnswer.Accepted) { _out.WriteLine($"{seed} {p.Name}: {r.Text}"); continue; }
                var t = s.Offer(p, s.WageFit(p).Ask, 4);
                long value = s.ValueOf(p, s.MySalaryScale), ask = s.AskingPrice(p);
                long market = TransferMarket.Valuation(p, s.Today, s.MySalaryScale, s.League.Finance);   // what it read before the anchor
                _out.WriteLine($"{seed} {p.Name} (CA {p.CurrentAbility}, {p.Age(s.Today)}) from {club.FullName}: fee {fee / 1e6:F2}M, joined {p.TeamId == s.HumanTeam.Id} ({t.Text}), value {value / 1e6:F2}M (unanchored {market / 1e6:F2}M), ask {ask / 1e6:F2}M");
                if (p.TeamId == s.HumanTeam.Id) Assert.True(value <= fee * 2 + 10_000, $"value {value} for fee {fee}");
            }
            foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*")) File.Delete(f);
        }
    }
}
