using Hardwood.Core.Engine;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V1: what each man does in one trip, read from what the choreography already says: a shot leaving his hands, a pass, a rebound, a block, a screen. The simulation's
/// times are the truth and a pose is timed to meet them; nothing here moves anybody or decides anything.
/// </summary>
public sealed class PixelBeats
{
    /// <summary>One man's act over [From, To]; <see cref="At"/> is the moment it turns on (the release, the catch, the block) and <see cref="End"/> when a dunk's ball reaches the rim.</summary>
    public readonly record struct Beat(int Slot, Act Act, double From, double To, double At, double End, double Leap, bool Floor = false);

    private readonly List<Beat> _all = new();
    public Choreography Script { get; }
    public IReadOnlyList<Beat> All => _all;

    public PixelBeats(Choreography c)
    {
        Script = c;
        foreach (var s in c.Ball)
        {
            if (s.Holder < 0) continue;
            if (s.Mode == BallMode.Pass) { _all.Add(new(s.Holder, Act.Pass, s.T0, s.T0 + 0.24, s.T0, s.T1, 0)); continue; }
            if (s.Mode != BallMode.Shot) continue;
            var shot = ShotOf(c, s);
            if (s.FreeThrow) _all.Add(new(s.Holder, Act.Shoot, s.T0 - 0.45, s.T0 + 0.5, s.T0, s.T1, 0, true));
            else if (shot is { } d && Choreography.IsDunk(d)) _all.Add(new(s.Holder, Act.Dunk, s.T0 - 0.3, s.T1 + 0.32, s.T0, s.T1, 13));
            else if (shot is { Zone: ShotZone.Rim }) _all.Add(new(s.Holder, Act.Layup, s.T0 - 0.32, s.T0 + 0.42, s.T0, s.T1, 10));
            else _all.Add(new(s.Holder, Act.Shoot, s.T0 - 0.42, s.T0 + 0.5, s.T0, s.T1, 8));
            // A three or a dunk that goes in: his arms go up for a moment, if he isn't already running back.
            if (shot is { Made: true } m && (m.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree || Choreography.IsDunk(m)))
                _all.Add(new(s.Holder, Act.Cheer, s.T1 + 0.4, s.T1 + 1.2, s.T1, s.T1, 0));
        }
        foreach (var f in c.Flashes) if (f.Kind == FlashKind.Block) _all.Add(new(f.Slot, Act.Block, f.T - 0.28, f.T + 0.36, f.T, f.T, 11));
        foreach (var (t, e) in c.Moments)
            if (e.Kind is PlayKind.DefensiveRebound or PlayKind.OffensiveRebound && e.Actor is { } who && Array.IndexOf(c.Players, who) is >= 0 and var r)
                _all.Add(new(r, Act.Rebound, t - 0.22, t + 0.3, t + 0.05, t, 10));
        foreach (var a in c.Actions) if (a.Tag == "screen" && a.Slot >= 0) _all.Add(new(a.Slot, Act.Screen, a.T - 0.1, a.T + 0.7, a.T, a.T, 0));
    }

    /// <summary>The engine's shot a flight of the ball belongs to.</summary>
    public static PlayEvent? ShotOf(Choreography c, BallSegment s)
    {
        foreach (var (t, e) in c.Moments) if (e.Kind == PlayKind.Shot && t >= s.T0 - 0.01) return e;
        return null;
    }

    /// <summary>What a man is doing at <paramref name="t"/>: the act that comes first in this order when two overlap (a shot, a block, a rebound, a pass, the rest).</summary>
    public Beat? Of(int slot, double t)
    {
        Beat? best = null; int rank = 99;
        foreach (var b in _all)
        {
            if (b.Slot != slot || t < b.From || t > b.To) continue;
            int r = b.Act switch { Act.Shoot or Act.Dunk or Act.Layup => 0, Act.Block => 1, Act.Rebound => 2, Act.Pass => 3, Act.Cheer => 4, _ => 5 };
            if (r < rank) (best, rank) = (b, r);
        }
        return best;
    }

    /// <summary>How high a man is off the floor in his act (art pixels): up before the moment it turns on, down after.</summary>
    public static double Air(Beat b, double t)
    {
        if (b.Leap <= 0) return 0;
        var (up, down) = b.Act switch
        {
            Act.Dunk => (b.At - 0.1, b.End + 0.3),
            Act.Layup => (b.At - 0.2, b.At + 0.4),
            Act.Shoot => (b.At - 0.24, b.At + 0.3),
            _ => (b.At - 0.26, b.At + 0.26),
        };
        double u = (t - up) / (down - up);
        if (u is <= 0 or >= 1) return 0;
        double h = Math.Sin(Math.PI * u);
        return b.Leap * (b.Act == Act.Dunk ? Math.Pow(h, 0.7) : h);
    }

    /// <summary>Visual run V2: play has stopped and the sides are in their huddles, which is when the cheerleaders are up.</summary>
    public bool Stops(double t) { foreach (var a in Script.Actions) if (a.Tag == "huddle" && t >= a.T) return true; return false; }

    /// <summary>He has the ball on the bounce about now.</summary>
    public bool Dribbles(int slot, double t)
    {
        if (Script.Drawn is not { } d) return false;
        foreach (var b in d.Bounces) if (b.Holder == slot && Math.Abs(b.T - t) < 0.32) return true;
        return false;
    }
}
