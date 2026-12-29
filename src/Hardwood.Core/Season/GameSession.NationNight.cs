using Hardwood.Core.International;

namespace Hardwood.Core.Season;

public sealed partial class GameSession
{
    /// <summary>Visual run V21: the summer tournament round your nation's live game, as far as it had got before tonight (its host, its teams, the game for third place the day before a final), or null outside one. Read only: the
    /// pixel view's building and its podium.</summary>
    internal WorldCupRecord? LiveTournamentSoFar => _liveTournament?.SoFar;
}
