using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// K111 and K108 (run 580): what your assistant says about the next opponent, worked out in one place, so Home, Pre-game,
/// Tactics and the scouting report can't name different men. Reads only.
/// </summary>
/// <param name="System">What he expects them to run (<see cref="CoachAi.TheirPlan"/>).</param>
/// <param name="GoTo">The man the engine's shot weights favour (<see cref="CoachAi.TheirStar"/>): the one your stopper and a
/// double-team are set on. The benches use him; a page names him only for that.</param>
/// <param name="Scorer">Their main scorer as a reader of the box scores knows him: the leading scorer once they have played
/// <see cref="MinGames"/> games, else the best man they'll play.</param>
/// <param name="Ppg">His average, or null when he is named without one (early in the season, or a national side).</param>
public sealed record OpponentRead(OffensiveSystem System, DefensiveScheme Scheme, Player? GoTo, bool WorthDoubling, Player? Scorer, double? Ppg)
{
    /// <summary>Games a side must have played before its averages say who its scorer is.</summary>
    public const int MinGames = 5;

    /// <summary>"their leading scorer (17.6 a game)", or "their best player" while there are no averages to go by.</summary>
    public string ScorerIs => Ppg is { } v ? $"their leading scorer ({v.ToString("0.0", global::System.Globalization.CultureInfo.InvariantCulture)} a game)" : "their best player";

    /// <summary>The read of <paramref name="opp"/> against <paramref name="us"/>. <paramref name="scoring"/>: games and points a game by player id.</summary>
    public static OpponentRead Of(Team us, Team opp, DateOnly on, bool college, IReadOnlyDictionary<int, (int G, double Ppg)> scoring)
    {
        var (sys, sch) = CoachAi.TheirPlan(opp, us, on, college);
        var (goTo, dbl) = CoachAi.TheirStar(opp, on, us, college);
        var (scorer, ppg) = MainScorer(CoachAi.RotationTonight(opp, on, college), scoring);
        return new(sys, sch, goTo, dbl, scorer, ppg);
    }

    /// <summary>Only the man your stopper and a double-team are set on (<see cref="GoTo"/>), for a page that needs no more.</summary>
    public static Player? GoToMan(Team us, Team opp, DateOnly on, bool college) => CoachAi.TheirStar(opp, on, us, college).star;

    /// <summary>The leading scorer among the men who will play. A man with fewer than half the games of the busiest of them
    /// doesn't lead on a hot week.</summary>
    public static (Player? Man, double? Ppg) MainScorer(IReadOnlyList<Player> rotation, IReadOnlyDictionary<int, (int G, double Ppg)> scoring)
    {
        if (rotation.Count == 0) return (null, null);
        int most = rotation.Max(p => scoring.TryGetValue(p.Id, out var x) ? x.G : 0);
        if (most < MinGames) return (rotation.OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).First(), null);
        var man = rotation.Where(p => scoring.TryGetValue(p.Id, out var x) && x.G * 2 >= most)
            .OrderByDescending(p => scoring[p.Id].Ppg).ThenByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).First();
        return (man, scoring[man.Id].Ppg);
    }
}

public sealed partial class GameSession
{
    /// <summary>K112 (run 580): the line of one of your club's games (<see cref="StudioShow.TipLine"/>), with a college arena's own home edge.</summary>
    public (double margin, double sd) TipLine(Team home, Team away, DateOnly on, bool neutral) =>
        StudioShow.TipLine(home, away, on, InCollege, neutral, InCollege && World.College is { } c ? c.HomeCourtPoints(home.Id) / StudioShow.CollegeHomeEdge : 1);

    /// <summary>K111 (run 580): your assistant's read of <paramref name="opp"/> for a game of <paramref name="us"/> (your club, your
    /// program or your nation's side).</summary>
    public OpponentRead ReadOpponent(Team us, Team opp, DateOnly on)
    {
        bool national = us != HumanTeam;
        return OpponentRead.Of(us, opp, on, InCollege && !national, national ? new Dictionary<int, (int, double)>() : ScoringOf(opp));
    }

    /// <summary>Games and points a game this season, in every competition the game keeps a book for, of the men on these sides
    /// (the averages the Pre-game page prints).</summary>
    public Dictionary<int, (int G, double Ppg)> ScoringOf(params Team[] sides)
    {
        var ids = sides.SelectMany(t => t.Roster).Select(p => p.Id).ToHashSet();
        if (InNabl) return Stats.Where(kv => kv.Value.Games > 0 && ids.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => (kv.Value.Games, kv.Value.Ppg));
        var sum = new Dictionary<int, (int G, int Pts)>();
        foreach (var book in InCollege ? new[] { World.College!.Season.Stats } : World.Playing.Select(c => c.Season.Stats))
        foreach (int id in ids)
            if (book.TryGetValue(id, out var l) && l.G > 0) { var o = sum.GetValueOrDefault(id); sum[id] = (o.G + l.G, o.Pts + l.Pts); }
        return sum.ToDictionary(kv => kv.Key, kv => (kv.Value.G, (double)kv.Value.Pts / kv.Value.G));
    }
}
