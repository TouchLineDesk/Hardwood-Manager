using Hardwood.Core;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 321 (bug hunt H367, Medium, a dead end; panel: Rook): a fee was agreed for a player whose wage the owner
/// wouldn't fund. Portland Kestrels (G League, seed 2026), Jan 2 2027: four bids accepted, every offer at the player's ask
/// refused ("that would take wages to $11.6M against a $10.8M budget"). Now the market shows "His wage" against your wage
/// room, and a bid for a player whose lowest terms can't fit is refused before any fee is agreed.</summary>
[Collection(SharedUiState.Name)]
public class Run321WageFitTests
{
    [Fact]
    public void Lowest_accepted_is_what_the_talks_take_after_three_rounds()
    {
        foreach (long ask in new long[] { 170_000, 1_250_000, 4_830_000, 31_400_000 })
        {
            var p = new Player { Id = 1, FirstName = "A", LastName = "B" };
            var demand = new ContractDemand(ask, 2);
            long least = ContractTalks.LowestAccepted(demand);
            int round = 0;
            for (int i = 0; i < 3; i++)
                Assert.False(ContractTalks.Respond(p, demand, (long)(ask * 0.85), 2, ref round).Accepted);
            int r1 = round;
            Assert.True(ContractTalks.Respond(p, demand, least, 2, ref r1).Accepted, $"{ask}: {least}");
            int r2 = round;
            var under = ContractTalks.Respond(p, demand, least - 10_000, 2, ref r2);
            Assert.False(under.Accepted, $"{ask}: {least - 10_000} accepted");
            Assert.True(least < ask);
        }
    }

    /// <summary>Rook's club on Jan 2 2027, with a transfer budget big enough that only wages can stop a deal.</summary>
    internal static GameSession RookInJanuary(string path)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var club = world[UsaPyramid.Tier2].Clubs.First(t => t.FullName.Contains("Portland"));
        var s = GameSession.NewGame(2026, club.Id, path);
        int guard = 0;
        while (s.Today < new DateOnly(2027, 1, 2) && guard++ < 200) s.AdvanceDay();
        Assert.True(s.WindowOpen);
        s.HumanTeam.Money.TransferBudget = 50_000_000;
        return s;
    }

    private static List<Player> Candidates(GameSession s) =>
        s.Market().Where(x => s.WontCome(x.player) == null && x.player.Contract is { Years: >= 1 })
            .OrderByDescending(x => x.player.CurrentAbility).Select(x => x.player).Take(120).ToList();

    [Fact]
    public void A_fee_is_never_agreed_for_wages_the_owner_wont_fund()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run321-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = RookInJanuary(path);
            var players = Candidates(s);
            // Rook's case as found: the budget is spent, so nobody who'd come asks a wage that fits.
            var over = players.Where(p => s.WagesWontFit(p) != null).ToList();
            Assert.NotEmpty(over);
            Assert.True(s.MyWageRoom < 500_000, $"room {s.MyWageRoom}");
            var no = over[0];

            // Give the owner $2M more and some players fit while others still don't.
            s.HumanTeam.Money.WageBudget += 2_000_000;
            over = players.Where(p => s.WagesWontFit(p) != null).ToList();
            var fits = players.Where(p => s.WagesWontFit(p) == null).ToList();
            Assert.NotEmpty(over);
            Assert.NotEmpty(fits);

            // The rule is Offer's own: committed + reserved + the roster's minimum deals + his lowest terms against the budget.
            foreach (var p in players)
            {
                var w = s.WageFit(p);
                bool offerFits = s.MyCommittedWages + s.MyReservedWages + s.MyRosterFillReserve + w.Least <= s.MySummerBudget
                                 || (s.MyRosterShort > 0 && w.Least <= s.MyMinimumOffer);
                Assert.Equal(offerFits, w.CanFit);
                Assert.True(w.Least <= w.Ask);
            }

            // A bid for a player who can't fit is refused with the reason, and no fee or bid row is recorded.
            no = over[0];
            int rows = s.MyBids.Count;
            var reply = s.Bid(no, Math.Min(s.AskingPrice(no), s.HumanTeam.Money.TransferBudget));
            Assert.Equal(BidAnswer.Rejected, reply.Answer);
            Assert.StartsWith("The owner won't fund his wages", reply.Text);
            Assert.Contains("your wage room is", reply.Text);
            Assert.False(s.AgreedFees.ContainsKey(no.Id));
            Assert.Equal(rows, s.MyBids.Count);

            // And Offer itself (the rule both read, OwnerAllows) refuses his lowest terms: the bid would have been a dead end.
            Assert.False(s.OwnerAllows(no, s.WageFit(no).Least));

            // A player who fits can be bought end to end: fee, then terms at his lowest.
            Player? bought = null;
            foreach (var p in fits.Take(20))
            {
                if (s.Bid(p, Math.Min(s.AskingPrice(p) * 2, s.HumanTeam.Money.TransferBudget)).Answer != BidAnswer.Accepted) continue;
                var demand = s.DemandOf(p);
                long least = ContractTalks.LowestAccepted(demand);
                TalkReply? r = null;
                for (int i = 0; i < 3; i++) { r = s.Offer(p, (long)(demand.Wage * 0.9) / 10_000 * 10_000, demand.Years); Assert.False(r.Accepted, r.Text); Assert.DoesNotContain("won't sanction", r.Text); }
                r = s.Offer(p, least, demand.Years);
                Assert.True(r.Accepted, r.Text);
                bought = p; break;
            }
            Assert.NotNull(bought);
            Assert.Equal(s.HumanTeam.Id, bought!.TeamId);
        }
        finally { try { File.Delete(path); } catch { } }
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_deal_panel_shows_his_wage_and_greys_Bid_with_the_reason()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run321ui-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        try
        {
            var s = RookInJanuary(path);
            s.HumanTeam.Money.WageBudget += 2_000_000;   // room for some, not all (as in the Core test)
            var vm = new MainViewModel();
            vm.AttachSession(s);
            vm.Navigate("Transactions");
            var tx = Assert.IsType<TransactionsViewModel>(vm.CurrentPage);
            tx.MarketView = "Full table";
            Chip Wage() => tx.DealChips.Single(c => c.Label == "His wage");

            var over = tx.Market.First(r => r.WontCome == null && s.WagesWontFit(r.Player) != null);
            tx.SelectedMarket = over;
            Assert.Equal("bad", Wage().Tone);
            Assert.Equal($"${s.WageFit(over.Player).Ask / 1e6:F2}M", Wage().Value);
            Assert.StartsWith("your room $", Wage().Sub);
            Assert.False(tx.CanBid);
            Assert.Equal(s.WagesWontFit(over.Player), tx.BidTip);
            Assert.Contains("A bid would be wasted.", tx.DealText);

            var ok = tx.Market.First(r => r.WontCome == null && s.WageFit(r.Player).Fits);
            tx.SelectedMarket = ok;
            Assert.Equal("good", Wage().Tone);
            Assert.True(tx.CanBid);
            Assert.DoesNotContain("wage room", tx.DealText);
        }
        finally
        {
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
    }
}
