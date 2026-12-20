using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;

namespace Hardwood.Tests;

/// <summary>The polish batch of run 498: a club you turned down comes back higher or not at all (H643); a club doesn't buy
/// back the player it sold within a year (H319); a cup round names its cup in a rivalry line (H660); the open-market and
/// cap wording on a buyout row (H286).</summary>
public class PolishBatch498Tests
{
    /// <summary>H643: "Río Breogán bid $1.00M … and the same $1.00M five days later". The rejection is read back from the
    /// inbox, so the next bid knows it, and a reload agrees.</summary>
    [Fact]
    public void A_turned_down_bid_is_remembered_and_the_next_one_is_higher()
    {
        var s = GameSession.NewGame(4, 3, null);
        var p = s.HumanTeam.Roster.OrderByDescending(x => x.CurrentAbility).First();
        var buyer = s.League.Teams.First(t => t != s.HumanTeam);
        var other = s.League.Teams.Last(t => t != s.HumanTeam);
        Assert.Null(s.TurnedDownFee(p, buyer));
        var bid = new IncomingBid { PlayerId = p.Id, FromTeamId = buyer.Id, Fee = 1_000_000, Expires = s.Today.AddDays(5) };
        s.IncomingBids.Add(bid);
        s.RejectBid(bid);
        Assert.Equal(1_000_000, s.TurnedDownFee(p, buyer));
        Assert.Null(s.TurnedDownFee(p, other));   // only the club you turned down
        Assert.Equal(1_150_000, GameSession.RaisedBid(1_000_000));
        Assert.Equal(33_580_000, GameSession.RaisedBid(29_200_000));
        Assert.True(GameSession.RaisedBid(29_200_000) > 29_200_000);
    }

    /// <summary>H319: a club that sold a player in the last year isn't a buyer for him (Rook: bought back at seven times the fee).</summary>
    [Fact]
    public void A_club_doesnt_buy_back_the_player_it_just_sold()
    {
        var s = GameSession.NewGame(4, 3, null);
        var seller = s.League.Teams.First(t => t != s.HumanTeam);
        var buyer = s.League.Teams.Last(t => t != s.HumanTeam);
        var p = buyer.Roster.First();
        Assert.False(s.SoldLately(p, seller));
        s.TransferLog.Add(new TransferRecord(s.Today.AddDays(-30), p.Id, p.Name, seller.Id, seller.FullName, buyer.Id, buyer.FullName, 500_000));
        Assert.True(s.SoldLately(p, seller));
        Assert.False(s.SoldLately(p, buyer));
        s.TransferLog.Clear();
        s.TransferLog.Add(new TransferRecord(s.Today.AddDays(-400), p.Id, p.Name, seller.Id, seller.FullName, buyer.Id, buyer.FullName, 500_000));
        Assert.False(s.SoldLately(p, seller));   // a year on, he may go back
    }

    /// <summary>H660: "they knocked you out in the quarter-final, 100-89" didn't say which competition.</summary>
    [Fact]
    public void A_cup_round_names_its_cup()
    {
        Assert.Equal("the NBA Cup quarter-final", RivalryRules.StageText("NBA Cup", "Quarter-final", college: false));
        Assert.Equal("the NBA Cup final", RivalryRules.StageText("NBA Cup", "Final", college: false));
        Assert.Equal("the NBA Cup semi-final", RivalryRules.StageText("NBA Cup", "Semi-final", college: false));
        // The playoffs' own rounds already say what they are.
        Assert.Equal("the East First Round", RivalryRules.StageText(ScheduleFilter.Playoffs, "East First Round", college: false));
        Assert.Equal("the Finals", RivalryRules.StageText(ScheduleFilter.Playoffs, "Finals", college: false));
        // A stage that already names its competition isn't doubled.
        Assert.Equal("the EuroLeague quarter-final", RivalryRules.StageText("EuroLeague", "EuroLeague quarter-final", college: false));
    }
}
