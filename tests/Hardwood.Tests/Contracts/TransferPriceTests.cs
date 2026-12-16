using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Names;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Xunit;

namespace Hardwood.Tests.Contracts;

/// <summary>H393 + H334 + H406: asking prices follow ability on an uncapped curve, and age and years left move them by
/// steps, not by three to five times.</summary>
[Collection(NamePackCollection.Name)]
public class TransferPriceTests
{
    private static readonly DateOnly On = new(2027, 7, 1);

    private static Player Make(int ca, int pa, int age, int years)
    {
        var p = new PlayerGenerator(new Rng(5), 1).Generate(Position.SF, ca, age, On);
        p.PotentialAbility = pa;
        p.Contract = new Contract { Years = years, Salary = 1_000_000 };
        return p;
    }

    [Fact]
    public void The_best_player_is_worth_more_than_a_younger_lesser_one()
    {
        // H393: the wage curve stops at $45M from about CA 172, so a 23-year-old at 175 with room to grow out-valued the
        // league's best at 190 four times over. A prime star of 190 now beats a 23-year-old of 172 with the same deal.
        var fin = Finance.HardCapDefault;
        long best = TransferMarket.Valuation(Make(190, 192, 29, 3), On, 1, fin);
        long young = TransferMarket.Valuation(Make(172, 195, 23, 3), On, 1, fin);
        Assert.True(best > young, $"best ${best / 1e6:F0}M, young ${young / 1e6:F0}M");
        // Still more for ability at the same age and deal.
        Assert.True(TransferMarket.Valuation(Make(180, 180, 26, 3), On, 1, fin) > TransferMarket.Valuation(Make(172, 180, 26, 3), On, 1, fin));
    }

    [Fact]
    public void A_new_three_year_deal_does_not_triple_his_value()
    {
        // H406: one year left was worth a fifth of three in the ask (years × 0.5 and a further × 0.6); now 0.45 of it,
        // in the value and the ask alike.
        var fin = Finance.HardCapDefault;
        var p = Make(140, 150, 26, 1);
        var club = new Team { Id = 9, City = "C", Name = "N", Abbreviation = "CN", Division = "D" };
        club.Roster.Add(p);
        long one = TransferMarket.Valuation(p, On, 1, fin), askOne = TransferMarket.Ask(p, club, On, 1, fin);
        p.Contract!.Years = 3;
        long three = TransferMarket.Valuation(p, On, 1, fin), askThree = TransferMarket.Ask(p, club, On, 1, fin);
        Assert.InRange(three / (double)one, 2.0, 2.4);
        Assert.InRange(askThree / (double)askOne, 2.0, 2.4);
    }

    [Fact]
    public void A_star_s_price_moves_by_steps_from_one_summer_to_the_next()
    {
        // H334: a birthday across a band and the summer's countdown moved a price up to four times in a year. The
        // biggest step left is a 33-year-old going into his last year (about 1.9×).
        var fin = Finance.HardCapDefault;
        foreach (int age in new[] { 22, 24, 27, 29, 31, 33 })
            foreach (int years in new[] { 2, 3, 4, 5 })
            {
                var p = Make(160, 170, age, years);
                long now = TransferMarket.Valuation(p, On, 1, fin);
                var later = Make(160, 170, age + 1, years - 1);
                long next = TransferMarket.Valuation(later, On, 1, fin);
                double swing = Math.Max(now, next) / (double)Math.Min(now, next);
                Assert.True(swing < 2.0, $"age {age}, {years} years: {now / 1e6:F0}M → {next / 1e6:F0}M");
            }
        // The age factor has no step between neighbouring birthdays bigger than a tenth.
        for (int a = 18; a < 40; a++)
            Assert.True(Math.Abs(TransferMarket.AgeFactor(a + 1) - TransferMarket.AgeFactor(a)) <= 0.1 + 1e-9, $"age {a}");
    }

    [Fact]
    public void Real_asking_prices_rank_the_stars_by_ability()
    {
        try
        {
            var league = RealCheck.Build(2026);
            var on = new DateOnly(2026, 10, 1);
            var rows = league.Teams.SelectMany(t => t.Roster.Select(p => (t, p, ask: TransferMarket.Ask(p, t, on, 1, league.Finance)))).ToList();
            var topCa = rows.OrderByDescending(x => x.p.CurrentAbility).Take(10).ToList();
            int overlap = rows.OrderByDescending(x => x.ask).Take(10).Count(topCa.Contains);
            Assert.True(overlap >= 6, $"{overlap} of the 10 highest asks belong to the top 10 by CA");
            // No one is priced above the league's best player by more than a fifth.
            var best = topCa[0];
            Assert.True(rows.Max(x => x.ask) <= best.ask * 1.2, $"best {best.p.Name} ${best.ask / 1e6:F0}M, top ${rows.Max(x => x.ask) / 1e6:F0}M");
        }
        finally { Brand.Real = false; }
    }
}
