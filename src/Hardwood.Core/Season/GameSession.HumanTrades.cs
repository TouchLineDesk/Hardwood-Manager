using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>Trades the human proposes. (Moved out of GameSession.cs; no logic changes.)</summary>
public sealed partial class GameSession
{
    // ------------------------------------------------------------------------------------------
    // Human trades
    // ------------------------------------------------------------------------------------------
    public TradeEngine Trades => new(League, Today, Phase is SessionPhase.RegularSeason or SessionPhase.Postseason ? Standings : null);

    public TradeEvaluation ProposeTrade(TradeProposal proposal)
    {
        // H43 (run 81): out of work (or at a college program) there is no club of yours to trade from.
        if (RosterMovesClosed is { } closed) return new TradeEvaluation(false, closed, 0, 0, 0, false, closed);
        if (Abroad || League.Finance.OpenMarket)
            return new TradeEvaluation(false, "There are no trades on the open market: players move by transfer.", 0, 0, 0, false, "There are no trades on the open market: players move by transfer.");
        if (TradeDeadlinePassed && Phase != SessionPhase.Offseason && Phase != SessionPhase.Preseason)
            return new TradeEvaluation(false, "The trade deadline has passed.", 0, 0, 0, false, "The trade deadline has passed.");
        var eval = Trades.Evaluate(proposal);
        if (eval.Accepted)
        {
            Trades.Execute(proposal);
            TradesThisSeason.Add(proposal);
            Post($"Trade completed with {proposal.To.Abbreviation}",
                $"You send {DescribeSide(proposal.FromPlayers, proposal.FromPicks)} for {DescribeSide(proposal.ToPlayers, proposal.ToPicks)}.", "Transactions");
            SaveNow();
        }
        return eval;
    }
}
