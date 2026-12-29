using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Presentation;

/// <summary>One of the night's other games: its two sides and their points.</summary>
public sealed record NightScore(Team Home, Team Away, int HomePts, int AwayPts);

/// <summary>
/// Visual run V19 (`claude/danny-pixel-100-ideas-dec28.md`, 93): the scores of the night's other games in your league, for the pixel arena's board. The day has already played them, and the engine keeps their points by the period (not by
/// the minute), so each is given as it stood at the end of the last period your own game has finished: the page's own line of scores says the same. Nothing is made up, drawn at random or saved.
/// </summary>
public sealed class NightScores
{
    private readonly IReadOnlyList<GameResult> _games;
    public NightScores(IReadOnlyList<GameResult> games) => _games = games;
    public int Count => _games.Count;

    /// <summary>The other games after this many periods of yours, and what the board calls them; none before the first is over.</summary>
    public (string Heading, IReadOnlyList<NightScore> Games) After(int periodsDone)
    {
        if (periodsDone < 1 || _games.Count == 0) return ("", Array.Empty<NightScore>()); int periods = _games[0].Periods;
        var all = _games.Select(r => { bool over = periodsDone >= r.Periods; int Of(TeamBox b) => over ? b.Points : b.PointsByPeriod.Take(periodsDone).Sum(); return new NightScore(r.Home.Team, r.Away.Team, Of(r.Home), Of(r.Away)); }).ToList();
        return (periodsDone >= periods ? "FINAL SCORES" : periodsDone * 2 == periods ? "HALFTIME SCORES" : $"SCORES AFTER Q{periodsDone}", all);
    }
}
