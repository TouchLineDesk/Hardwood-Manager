using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V28: the ball in the stands (<see cref="PixelThrowback"/>), and the hands it is in.</summary>
public sealed partial class PixelMatch
{
    /// <summary>The ball that came into this trip in somebody's hands, and the one that leaves it so.</summary>
    private PixelThrowback.Toss? _tossed, _toss; private Choreography? _tossOf;
    /// <summary>The one going on at a moment of this trip (tests read it).</summary>
    public PixelThrowback.Toss? InTheCrowd(double t) => _tossed is { } a && t < a.Lands + 0.9 ? a : _toss is { } b && t >= b.Crossed ? b : null;

    /// <summary>A new trip: the one before it is over, or (when this one follows straight on) its ball comes back in this one.</summary>
    private void Toss(ChoreoFrame f)
    {
        // (A view made again in the middle of a trip has them already.)
        if (_tossOf != null && ReferenceEquals(_tossOf, f.Script)) return; var was = _toss; (_toss, _tossed, _tossOf) = (null, null, f.Script); if (f.Script is not { Input.Events.Count: > 0 } s) return;   // (a still at a timeout has the ball in a man's hands: it is back)
        if (was != null && _beats?.Script is { } last && s.Input.Index == last.Input.Index + 1 && s.Input.Seed == last.Input.Seed && _last > last.Length - 0.3) _tossed = PixelThrowback.Next(was, last.Length, s);
        _toss = PixelThrowback.Of(s, _arena, Crowd.Covers(s.Input.Index));
    }

    /// <summary>Beyond the painted floor: the stands have no shadow of it.</summary>
    private static bool OffTheFloor(double x) => x < PixelArena.X0 - PixelArena.ApronX || x > PixelArena.X0 + PixelArena.CourtW + PixelArena.ApronX;

    /// <summary>Where the ball is drawn: where the choreography has it lie, until it is on its way up to him, in his hands and back.</summary>
    private ((double X, double Y) At, double High) InTheStands(ChoreoFrame f, (double X, double Y) at, double high)
    {
        double t = f.Time; if (InTheCrowd(t) is not { } k || t >= k.Lands) return (at, high);
        var (on, up) = PixelThrowback.Hands(k, Math.Clamp(t, k.Caught, k.Leaves)); double x = k.Who.X + (PixelThrowback.Out + on) * k.Who.Dir, y = k.Who.Y, u = t < k.Caught ? (t - k.Crossed) / PixelThrowback.Flies : t < k.Leaves ? 1 : 1 - (t - k.Leaves) / k.Takes, arc = t < k.Caught ? PixelThrowback.Up : t < k.Leaves ? 0 : PixelThrowback.Over;
        return ((at.X + (x - at.X) * u, at.Y + (y - at.Y) * u), high + (up - high) * u + 4 * arc * u * (1 - u));
    }

    /// <summary>Who in the stands has it, before they are drawn.</summary>
    private void Catching(double t) => Crowd.Catch = InTheCrowd(t) is { } k ? (k.Who, t > k.Lands - 0.35, t > k.Caught && t < k.Caught + 1.4) : null;
    /// <summary>His arms: up for it as it comes, on it while he has it, and after it as it goes.</summary>
    private void Reach(PixelCanvas to, double t)
    {
        if (Crowd.Catch is not { Done: false } || InTheCrowd(t) is not { } k) return;
        var (on, up) = PixelThrowback.Hands(k, Math.Clamp(t, k.Caught, k.Leaves)); double come = Math.Clamp((t - k.Crossed - 0.1) / 0.35, 0, 1), after = Math.Clamp((t - k.Leaves) / 0.35, 0, 1);
        // (From his sides up to it; then down again in front of him.)
        on = 6 + (on - 6) * come; up = 15 + (up - 15) * come; k.Who.Hold(to, PixelThrowback.Step(k, t), on + (11 - on) * after, up + (20 - up) * after);
    }

    /// <summary>A card held up in front of him comes down while he has it.</summary>
    private bool Before(PixelSign sign) => _beats != null && InTheCrowd(_last) is { } k && Math.Abs(sign.X - k.Who.X) < 60 && Math.Abs(sign.Y - k.Who.Y + 20) < 52;
}
