using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V28 (`claude/danny-pixel-100-ideas-dec28.md`, 53): a game won with a shot at its last horn. The commentary's own rule says which shots those are (<see cref="PossessionChoreographer.AtTheBuzzer"/>); this one also put his
/// side ahead, and nobody scored after it. About one game in thirty-five ends so.
/// </summary>
public static class PixelMob
{
    /// <summary>Who won it at the horn, and for which side; null: it wasn't won like that.</summary>
    public static (Player Who, bool Home)? Winner(IReadOnlyList<PlayEvent> plays, int periods)
    {
        for (int i = plays.Count - 1; i >= 0; i--)
        {
            var e = plays[i]; if (!e.Made || e.Kind is not (PlayKind.Shot or PlayKind.FreeThrow)) continue;
            int now = e.Home ? e.HomeScore - e.AwayScore : e.AwayScore - e.HomeScore, worth = e.Zone.IsThree() ? 3 : 2;
            return e.Kind == PlayKind.Shot && e.Period >= periods && now > 0 && now <= worth && e.Actor is { } who && PossessionChoreographer.AtTheBuzzer(plays, i) ? (who, e.Home) : null;
        }
        return null;
    }

    /// <summary>His side's arms are up from the moment it is in, on their way as the choreography has them walk off. (Not before: until then it is a shot like any other.)</summary>
    public static void Add(Choreography c, List<PixelBeats.Beat> all)
    {
        if (c.HornAt == null || Winner(c.Input.Events, c.Input.Periods) is not { } won) return; double t = 0; foreach (var (at, e) in c.Moments) if (e.Kind == PlayKind.Shot && e.Made) t = at; if (t <= 0) return;
        for (int k = won.Home ? 0 : 5, i = 0; i < 5; i++) if (t + 0.15 + i * 0.07 is var from && from < c.Length) all.Add(new(k + i, Act.Cheer, from, c.Length + 0.1, t, t, 0));
    }
}
