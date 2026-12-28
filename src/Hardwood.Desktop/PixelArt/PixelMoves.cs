using Hardwood.Core.Engine;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V11 (`claude/danny-pixel-match-view-dec25.md`, PV9): more of what men do on a floor, read from what the choreography already says, like everything in <see cref="PixelBeats"/>: a throw-in from over his head,
/// a man posting up (asking for it, then backing his man in), a rebounder holding it under his chin, a man bending to a ball that is bouncing about, the handler's hand up as the play is called, a finger pointed on a switch.
/// Poses only: nobody is moved for them.
/// </summary>
public static class PixelMoves
{
    /// <summary>The least time a man has it before a throw-in for him to take it over his head (s), and how long that takes.</summary>
    public const double Holds = 0.45, Lifts = 0.28;
    /// <summary>How far from the rim a man can be and still be posting up (ft), and the speed over which he is on his way somewhere else (ft/s).</summary>
    public const double Block = 15, Goes = 8.5;
    /// <summary>The longest a man asks for it, holds it under his chin, keeps his hand up for the play and points (s).</summary>
    public const double Asks = 1.8, Chins = 0.6, HandUp = 1, Finger = 0.7;

    private static double Speed(Choreography c, int i, double t) { var v = c.VelocityOf(i, t); return Math.Sqrt(v.X * v.X + v.Y * v.Y); }
    private static Spot Rim(int slot) => new(slot < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25);

    public static List<PixelBeats.Beat> Of(Choreography c, IReadOnlyList<PixelBeats.Beat> known)
    {
        var all = new List<PixelBeats.Beat>(); if (c.Drawn is not { } d) return all;
        int Has(double t) => d.At(t).Holder;
        ThrowIn(); Posts(); Chin(); Bend();
        return all;

        // The first man to have it, on a line, who throws it in.
        void ThrowIn()
        {
            foreach (var s in c.Ball)
            {
                if (s.Mode == BallMode.Loose || s.Mode == BallMode.Held && s.Holder >= 0) continue;
                if (s.Mode != BallMode.Pass || s.Holder < 0) return;
                var at = c.PositionOf(s.Holder, s.T0); if (at.X is > 1.6 and < 92.4 && at.Y is > 0.8 and < 49.2) return;
                int k = -1; for (int i = 0; i < known.Count && k < 0; i++) if (known[i] is { Act: Act.Pass } p && p.Slot == s.Holder && p.End == s.T1) k = i;
                if (k < 0) return;
                double go = known[k].At, from = go; while (from > 0.02 && go - from < 1.2 && Has(from - 0.02) == s.Holder) from -= 0.02;
                if (go - from >= Holds) all.Add(new(s.Holder, Act.Inbound, go - Lifts - 0.1, go + 0.3, go, s.T1, 0, With: s.To));
                return;
            }
        }

        void Posts()
        {
            foreach (var a in c.Actions)
            {
                if (a.Tag != "post-up" || a.Slot < 0) continue; int p = a.Slot; var rim = Rim(p);
                // He asks for it from when he is there until it is thrown (to him, or to somebody else).
                double t = a.T; while (t < c.Length && t < a.T + 6 && Has(t) != p) t += 0.05; bool got = t < c.Length && t < a.T + 6;
                double thrown = got ? t : a.T + Asks; if (got) foreach (var b in known) if (b.Act == Act.Pass && b.With == p && b.At < t + 0.05 && b.At > a.T - 1) thrown = b.At;
                double ask = Math.Max(a.T, thrown - Asks); while (ask < thrown && Speed(c, p, ask) > 5) ask += 0.05;
                double until = ask; while (until < thrown && Speed(c, p, until) <= 5 && c.PositionOf(p, until).DistanceTo(rim) < Block) until += 0.05;
                if (until - ask > 0.25) all.Add(new(p, Act.Call, ask, Math.Min(until, thrown), ask, thrown, 0));
                if (!got) continue;
                // Then he works his man, his back to the rim, until he goes up, throws it out or faces up and goes.
                double end = t + 0.1; while (end < c.Length && Has(end) == p && Speed(c, p, end) < Goes && c.PositionOf(p, end).DistanceTo(rim) < Block) end += 0.05;
                foreach (var b in known) if (b.Slot == p && b.Act is Act.Shoot or Act.Dunk or Act.Layup or Act.Pass && b.At > t) end = Math.Min(end, b.From);
                if (end - t > 0.5) all.Add(new(p, Act.Post, t + 0.1, end, t, end, 0));
            }
        }

        // Down with the rebound: under his chin, elbows out, until he dribbles or moves it.
        void Chin()
        {
            foreach (var r in known)
            {
                if (r.Act != Act.Rebound || r.At != r.End) continue;   // (the man who got it, not the one who went up with him)
                double from = r.To - 0.02, to = from; if (Has(from + 0.05) != r.Slot) continue;
                foreach (var b in d.Bounces) if (b.Holder == r.Slot && b.T > r.At && b.T - 0.32 < from + Chins) { to = -1; if (b.T - 0.32 > from) to = b.T - 0.32; break; }
                if (to < 0) continue; if (to == from) to = from + Chins;
                double t = from; while (t < to && Has(t + 0.05) == r.Slot && Speed(c, r.Slot, t) < 6) t += 0.05;
                foreach (var b in known) if (b.Slot == r.Slot && b.At > r.At && b.Act is Act.Shoot or Act.Dunk or Act.Layup or Act.Pass) t = Math.Min(t, b.From);
                if (t - from > 0.2) all.Add(new(r.Slot, Act.Chin, from, t, from, t, 0));
            }
        }

        // A ball that has just come up off the floor to him: he gets down to it.
        void Bend()
        {
            foreach (var b in d.Bounces)
            {
                if (b.Holder >= 0) continue; double t = b.T + 0.02; while (t < b.T + 0.7 && t < c.Length && Has(t) < 0) t += 0.02;
                if (Has(t) is not (>= 0 and var who) || c.PositionOf(who, t).DistanceTo(b.At) > 6 || t - b.T < 0.06) continue;
                if (c.Ball.Any(s => s.Mode == BallMode.Pass && b.T > s.T0 - 0.8 && b.T < s.T1) || d.Bounces.Any(o => o.Holder < 0 && o.T > b.T && o.T < t)) continue;   // (a bounce pass is caught like any other)
                all.Add(new(who, Act.Scoop, b.T - 0.12, t + 0.16, t, t, 0));
            }
        }
    }

    /// <summary>The hand with nothing in it is up for the play: whoever brings the ball up as it is called.</summary>
    public static (int Slot, double From, double To)? Caller(Choreography c)
    {
        if (c.Call == null || c.Drawn is not { } d || c.CallFrom <= 0 || c.CallTo - c.CallFrom < 0.5) return null;
        // (Not every trip: when his coach called it, coming out of a stoppage, or with the game on the line.)
        if (c.Input.Called == null && c.InboundCaught == null && !c.Input.LateAndClose) return null;
        double from = c.CallFrom + 0.05; int who = d.At(from).Holder; if (who < 0 || who < 5 != c.HomeOffense) return null;
        double to = from; while (to < from + HandUp && d.At(to).Holder == who) to += 0.05;
        return to - from < 0.4 ? null : (who, from, to);
    }

    /// <summary>Who points on a switch, when, and the man he takes now.</summary>
    public static List<(int Slot, double From, double To, int At)> Pointers(Choreography c)
    {
        var all = new List<(int, double, double, int)>();
        foreach (var a in c.Actions)
            if (a.Tag == "switch" && a.Slot >= 0 && c.GuardsAt(a.T + 0.05) is { } g) all.Add((a.Slot, a.T - 0.15, a.T - 0.15 + Finger, a.Slot < 5 ? 5 + g[a.Slot] : g[a.Slot - 5]));
        return all;
    }

    /// <summary>How far up over his head the ball of a throw-in is (0 at his hands' usual place, 1 all the way): it goes up, he throws it, and it comes down to the other man.</summary>
    public static double Over(PixelBeats.Beat b, double t)
    {
        double u = t <= b.At ? Math.Clamp((t - (b.At - Lifts - 0.1)) / Lifts, 0, 1) : Math.Clamp(1 - (t - b.At) / Math.Max(0.05, (b.End - b.At) * 0.85), 0, 1);
        return u * u * (3 - 2 * u);
    }

    /// <summary>How far a man backing in has turned the ball away from the rim (0 to 1).</summary>
    public static double Shield(PixelBeats.Beat b, double t) { double u = Math.Clamp(Math.Min((t - b.From) / 0.22, (b.To - t) / 0.16), 0, 1); return u * u * (3 - 2 * u); }
}
