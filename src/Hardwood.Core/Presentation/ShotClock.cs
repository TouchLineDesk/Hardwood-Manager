using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Presentation;

/// <summary>Run 542 (Danny's match screen, slice 1): a league's shot clock: the full count, and what an offensive rebound
/// (or a foul with less than that left) puts back on it: 14 in the NBA and under FIBA rules, 20 in college.</summary>
public sealed record ShotClockRules(int Full, int Reset)
{
    public static readonly ShotClockRules Nba = new(24, 14);
    public static ShotClockRules For(Rules r) => new(r.ShotClockSeconds, Math.Min(r.ShotClockSeconds, r.Periods == 2 ? 20 : 14));
}

/// <summary>
/// The shot clock for one possession, worked out from what is on screen: the possession's own plays, at the moments they are
/// drawn, against the game clock beside it. Presentation only: the engine has no shot clock of its own beyond the longest trip.
/// </summary>
public sealed class ShotClock
{
    /// <summary>From <paramref name="T"/> on: <paramref name="Left"/> seconds, counting down with the game clock from
    /// <paramref name="From"/> when <paramref name="Runs"/>; null is stopped (a ball on the rim). Not <paramref name="On"/>: it
    /// would show more than the period has left, so it is dark, but the count is kept for the next foul or rebound.</summary>
    private readonly record struct Stretch(double T, double? Left, double From, bool Runs, bool On);
    private readonly List<Stretch> _all = new();
    private readonly Choreography _c;

    public ShotClock(Choreography c)
    {
        _c = c;
        var (full, reset) = c.Input.ShotClock;
        // As in an arena, it is off once the game clock has less left than it would show.
        void Set(double t, double left, bool runs) { double at = c.ClockAt(t); _all.Add(new(t, left, at, runs, at >= left - 0.05)); }
        void Off(double t) => _all.Add(new(t, null, 0, false, false));
        Set(0, full, true);
        var m = c.Moments.OrderBy(x => x.T).ToList();   // stable: the engine's order at one moment
        for (int i = 0; i < m.Count; i++)
        {
            var (t, e) = m[i];
            switch (e.Kind)
            {
                case PlayKind.Shot when e.Made: Set(t, full, false); break;
                // It runs on through a block or an airball; the rim stops it until someone has the ball.
                case PlayKind.Shot: if (!e.Blocked && !c.Airballs.Contains(e)) Off(t); break;
                case PlayKind.OffensiveRebound:
                {
                    // Off no rim there is no reset; if the time the second chance takes says there must have been one, there was.
                    double next = i + 1 < m.Count ? m[i + 1].T : c.Length;
                    if (_all[^1].Runs && Count(t) is { } left && left - (c.ClockAt(t) - c.ClockAt(next)) >= 0) break;
                    Set(t, reset, true);
                    break;
                }
                case PlayKind.Foul:
                    if (i + 1 < m.Count && m[i + 1].E.Kind == PlayKind.FreeThrow) Set(t, full, false);
                    else Set(t, Math.Max(Count(t) ?? 0, reset), true);
                    break;
                case PlayKind.DefensiveRebound or PlayKind.Steal or PlayKind.Turnover: Set(t, full, false); break;
                case PlayKind.PeriodEnd: Off(t); break;
            }
        }
    }

    /// <summary>Seconds left at <paramref name="t"/>, or null while it is switched off.</summary>
    public double? At(double t) => Now(t).On ? Count(t) : null;
    private Stretch Now(double t)
    {
        var s = _all[0];
        foreach (var x in _all) if (x.T <= t + 1e-9) s = x;
        return s;
    }
    private double? Count(double t)
    {
        var s = Now(t);
        return s.Left is not { } left ? null : s.Runs ? Math.Max(0, left - (s.From - _c.ClockAt(t))) : left;
    }
}
