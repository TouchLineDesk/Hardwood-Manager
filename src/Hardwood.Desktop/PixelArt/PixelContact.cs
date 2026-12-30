using Hardwood.Core.Engine;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V27 (`claude/danny-pixel-100-ideas-dec28.md`, 25 to 27): bodies. A man fouled hard at the rim goes down and gets up; a man who has run to a blocked shot that is loose on the floor goes down on it; and while a shot is up, men
/// between their man and the rim turn their backs to him, hips and elbows out. The foul, who made it and on whom, the loose ball and who got it, and where everybody stands are the game's. Which of those are drawn this way is a look given to
/// them: the engine doesn't say how hard a foul was. Poses only: nobody is moved, so a man goes down only where the choreography leaves him long enough to.
/// </summary>
public static class PixelContact
{
    // ---- falls
    /// <summary>How near the man who fouled him got (ft), how fast he was going (ft/s), how hard the shot was contested (1 to 20), or how much heavier the other man is (kg), for it to be a hard one; how far from the rim (ft); and how many of those go down.</summary>
    public const double Touches = 4, Runs = 6, Hard = 14, Heavier = 5, Inside = 20, Falls = 0.9;
    /// <summary>How long he takes to go down and to get up, and the least and the most he sits there (s).</summary>
    public const double Drops = 0.32, Rises = 0.42, SitsLeast = 0.4, SitsMost = 1;
    /// <summary>How far the game may carry him while he sits there, and while he gets up (ft).</summary>
    public const double Slides = 1.5, Steps = 2.4;

    // ---- dives
    /// <summary>He was going this fast (ft/s) and ran this far for it in the last 0.6 s (ft), with another man this near (ft); and how many of those he dives for.</summary>
    public const double Chases = 7, Ran = 3.8, Near = 6, Dives = 0.9;
    /// <summary>How far the game may carry him from there until he starts to get up (ft); how long he is in the air (s); when, after he has it, he has slid to a stop, and is up on a knee.</summary>
    public const double Slows = 2.3, Leaves = 0.24, Stops = 0.28, Kneels = 0.52;

    // ---- box-outs
    /// <summary>His man is this near him (ft) and this near the rim; neither is going faster than this (ft/s); how long after the release it starts, and the least it lasts (s).</summary>
    public const double Back = 4.5, Paint = 17, Holds = 7, After = 0.35, Shortest = 0.35;

    private static Spot Rim(int slot) => new(slot < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25);
    private static double Speed(Choreography c, int i, double t) { var v = c.VelocityOf(i, Math.Clamp(t, 0, c.Length)); return Math.Sqrt(v.X * v.X + v.Y * v.Y); }
    private static double Smooth(double u) { u = Math.Clamp(u, 0, 1); return u * u * (3 - 2 * u); }
    private static double Lot(Choreography c, int slot, PlayEvent e, int salt) => PixelShots.Lot(c.Players[slot].Id, e.Period, (int)Math.Round(e.Clock * 10), salt);

    /// <summary>Adds a trip's falls, dives and box-outs. (Last, when it is known what everybody does.)</summary>
    public static void Add(Choreography c, List<PixelBeats.Beat> all)
    {
        for (int m = 0; m < c.Moments.Count; m++)
        {
            var (t, e) = c.Moments[m]; var before = m > 0 ? c.Moments[m - 1].E : null;
            if (Fall(c, all, t, e, before) is { } fall) all.Add(fall);
            else if (Dive(c, all, t, e, before) is { } dive)
            {
                // (Nobody jumps for a ball on the floor: the man who went up with him bends to it.)
                for (int k = 0; k < all.Count; k++) if (all[k] is { Act: Act.Rebound } up && up.Slot != dive.Slot && Math.Abs(up.End - dive.At) < 0.01) all[k] = up with { Act = Act.Scoop, Leap = 0 };
                for (int k = 0; k < all.Count; k++) if (all[k] is { Act: Act.Pass } p && p.Slot == dive.Slot && p.At > dive.At && p.At < dive.To) all[k] = p with { Pass = PassKind.Chest, Off = default, Faces = default };
                all.RemoveAll(b => b.Slot == dive.Slot && b.Act is Act.Rebound or Act.Chin or Act.Scoop or Act.Catch && b.To > dive.From && b.From < dive.To); all.Add(dive);
            }
        }
        Boxes(c, all);
    }

    /// <summary>A shooting foul at the rim that puts him on the floor. <see cref="PixelBeats.Beat.At"/> is when he hits it and <see cref="PixelBeats.Beat.End"/> when he starts to get up; <see cref="PixelBeats.Beat.Faces"/>, the way he faces.</summary>
    public static PixelBeats.Beat? Fall(Choreography c, IReadOnlyList<PixelBeats.Beat> all, double t, PlayEvent e, PlayEvent? before)
    {
        if (e.Kind != PlayKind.Foul || e.Zone != ShotZone.Rim || e.Other == null || e.Actor == null || c.Drawn is not { } d || PixelGestures.OnPurpose(e, c.Input.Periods)) return null;
        int i = Array.IndexOf(c.Players, e.Other), by = Array.IndexOf(c.Players, e.Actor); if (i < 0 || by < 0) return null;
        // (Fouled as he scored: he was hit in the air, and goes down as he lands.)
        double hit = t, from = t - 0.02, contest = 0; if (before is { Kind: PlayKind.Shot, Made: true } shot && shot.Actor == e.Other) { contest = shot.Contest ?? 0; foreach (var b in all) if (b.Slot == i && b.Act is Act.Layup or Act.Dunk or Act.Shoot && !b.Floor && b.At <= t) (hit, from) = (b.At, b.To); }
        if (c.PositionOf(i, hit).DistanceTo(Rim(i)) > Inside) return null;
        double gap = 99; for (double x = hit - 0.15; x <= hit + 0.3; x += 0.05) if (x > 0) gap = Math.Min(gap, c.PositionOf(i, x).DistanceTo(c.PositionOf(by, x)));
        if (gap > Touches || !(Speed(c, i, hit) >= Runs || contest >= Hard || e.Actor.WeightKg >= e.Other.WeightKg + Heavier) || Lot(c, i, e, 25) >= Falls) return null;
        double lands = from + Drops, up = lands; var at = c.PositionOf(i, lands); while (up < lands + SitsMost && c.PositionOf(i, up + 0.02).DistanceTo(at) <= Slides) up += 0.02;
        double to = up + Rises; if (up < lands + SitsLeast || to > c.Length || c.PositionOf(i, up).DistanceTo(c.PositionOf(i, to)) > Steps) return null;
        // (Once he has the ball he keeps it, and does nothing with it before he is up. After a basket it is tossed to him as he sits there.)
        double got = 0; for (double x = from; x < to; x += 0.01) { bool has = d.At(x).Holder == i; if (got > 0 && !has) return null; if (has && got == 0) got = x; }
        foreach (var b in d.Bounces) if (b.Holder == i && b.T > from && b.T < to + 0.1) return null;
        foreach (var b in all) if (b.Slot == i && b.Act is Act.Pass or Act.Shoot or Act.Twirl or Act.Breathe && b.From < to && b.To > from) return null;
        var v = c.VelocityOf(i, from); double way = Math.Abs(v.X) > 3 ? v.X : c.PositionOf(by, hit).X - c.PositionOf(i, hit).X; double face = way < 0 ? -1 : 1;   // (sliding feet first the way he was going, or knocked back from the man who hit him)
        return new(i, Act.Fall, from, to, lands, up, 0, With: by) { Faces = (face, 0), Off = (face, 0), Gathers = got };
    }

    /// <summary>A man on the floor for a loose ball: a blocked shot that came down, and that he ran to with somebody else near it. <see cref="PixelBeats.Beat.At"/> is when he has it, <see cref="PixelBeats.Beat.End"/> when he starts to get up from his knee,
    /// <see cref="PixelBeats.Beat.Faces"/> the way he dives and <see cref="PixelBeats.Beat.Off"/> the way he faces on his knee.</summary>
    public static PixelBeats.Beat? Dive(Choreography c, IReadOnlyList<PixelBeats.Beat> all, double t, PlayEvent e, PlayEvent? before)
    {
        if (e.Kind is not (PlayKind.DefensiveRebound or PlayKind.OffensiveRebound) || before is not { Blocked: true } || c.Drawn is not { } d || Array.IndexOf(c.Players, e.Actor) is not (>= 0 and var i)) return null;
        double got = t - 0.4; while (got < t + 0.6 && d.At(got).Holder != i) got += 0.01; if (d.At(got).Holder != i || got < 1) return null;
        var spot = c.PositionOf(i, got); if (Speed(c, i, got - 0.3) < Chases || c.PositionOf(i, got - 0.6).DistanceTo(spot) < Ran) return null;
        double near = 99; for (int k = 0; k < 10; k++) if (k != i) near = Math.Min(near, c.PositionOf(k, got).DistanceTo(spot)); if (near > Near || Lot(c, i, e, 26) >= Dives) return null;
        // (Across the picture, where it can be seen.)
        var v = c.VelocityOf(i, got - 0.2); if (Math.Abs(v.X * PixelArena.FootX) < Math.Abs(v.Y * PixelArena.FootY) * 0.45) return null; double way = v.X < 0 ? -1 : 1, then = way;
        double up = got + Kneels + 0.06; foreach (var b in all)
        {
            if (b.Slot != i || b.At <= got || b.At > got + 1.6) continue;
            if (b.Act == Act.Pass) { if (b.At < got + Kneels - 0.02) return null; up = Math.Max(up, b.At + 0.1); if (b.With >= 0) then = c.PositionOf(b.With, b.At).X < c.PositionOf(i, b.At).X ? -1 : 1; }
            else if (b.Act is Act.Shoot or Act.Layup or Act.Dunk or Act.Euro or Act.Hop) return null;
        }
        double to = up + Rises; if (to > c.Length) return null; foreach (var b in d.Bounces) if (b.Holder == i && b.T > got && b.T < to + 0.1) return null;
        if (c.PositionOf(i, got + Stops).DistanceTo(c.PositionOf(i, up)) > Slows || c.PositionOf(i, up).DistanceTo(c.PositionOf(i, to)) > Steps) return null;
        return new(i, Act.Dive, got - Leaves, to, got, up, 0) { Faces = (way, 0), Off = (then, 0) };
    }

    /// <summary>
    /// While a shot from the field is up, each man of the defence who is between his man and the rim, and near him, turns and holds him off. It looks only at where they stand, the same for a shot that goes in as for one that doesn't.
    /// </summary>
    private static void Boxes(Choreography c, List<PixelBeats.Beat> all)
    {
        foreach (var s in c.Ball.ToList())
        {
            if (s.Mode != BallMode.Shot || s.Holder < 0 || s.FreeThrow || PixelBeats.ShotOf(c, s) is not { Blocked: false } e) continue;
            var rim = Rim(s.Holder); int off = s.Holder / 5 * 5, def = 5 - off; double from = s.T0 + After, end = s.T1 + 1.2;
            // (A shot at the rim is there before a man could turn: then it starts as the ball comes off, when everybody knows.)
            if (s.T1 - from < Shortest) from = s.T1; if (e.Made) end = s.T1; else foreach (var b in all) if (b.Act is Act.Rebound or Act.Catch && b.At > s.T1 && b.At == b.End) end = Math.Min(end, b.At); if (end <= from || !e.Made && end > s.T1 + 1.19) end = s.T1;
            var taken = new HashSet<int>();
            for (int n = 0; n < 4; n++)
            {
                int man = -1, by = -1; double near = Back, start = from;
                for (int m = off; m < off + 5; m++) for (int k = def; k < def + 5; k++) if (m != s.Holder && !taken.Contains(m) && !taken.Contains(k) && Has(m, k, from) && c.PositionOf(m, from).DistanceTo(c.PositionOf(k, from)) is var g && g < near) (near, man, by) = (g, m, k);
                if (man < 0) break; taken.Add(man); taken.Add(by); double to = start; while (to < end + 0.1 && to < c.Length && Has(man, by, to)) to += 0.05;
                // (It is over for him when one of them goes for the ball, or puts a hand up at the shooter.)
                foreach (var b in all) if ((b.Slot == man || b.Slot == by) && b.Act is Act.Rebound or Act.Catch or Act.Contest or Act.Block && b.To > start) { if (b.From > start) to = Math.Min(to, b.From); else start = Math.Max(start, b.To); }
                // (One that starts with the ball in the air is there or not by what has happened before it is down.)
                if ((start < s.T1 ? Math.Min(to, s.T1) : to) - start < Shortest) continue;
                all.Add(new(by, Act.Box, start, to, start, to, 0, With: man)); all.Add(new(man, Act.Crash, start, to, start, to, 0, With: by));
            }
            bool Has(int m, int k, double t) { var (p, q) = (c.PositionOf(m, t), c.PositionOf(k, t)); double far = p.DistanceTo(rim); return far < Paint && far - q.DistanceTo(rim) > 0.8 && p.DistanceTo(q) < Back + (t > from ? 0.7 : 0) && Speed(c, m, t) < Holds && Speed(c, k, t) < Holds; }
        }
    }

    /// <summary>How far into a box-out he is (0 to 1), in and out of it.</summary>
    public static double Ease(PixelBeats.Beat b, double t) => Smooth(Math.Min((t - b.From) / 0.14, (b.To - t) / 0.1));

    // ---- a body going down, and up again
    /// <summary>A body from the side, from his spot on the floor: x the way he faces, y up (art pixels). Hips, how far his back is off upright (degrees, forward is +), knees and feet (the near leg first), hands, and the ball if he has it.</summary>
    public readonly record struct Body(double HipX, double HipY, double Back, double Knee1X, double Knee1Y, double Foot1X, double Foot1Y, double Knee2X, double Knee2Y, double Foot2X, double Foot2Y, double Hand1X, double Hand1Y, double Hand2X, double Hand2Y, double BallX, double BallY)
    {
        public static Body Lerp(in Body a, in Body b, double u)
        {
            double F(double x, double y) => x + (y - x) * u;
            return new(F(a.HipX, b.HipX), F(a.HipY, b.HipY), F(a.Back, b.Back), F(a.Knee1X, b.Knee1X), F(a.Knee1Y, b.Knee1Y), F(a.Foot1X, b.Foot1X), F(a.Foot1Y, b.Foot1Y), F(a.Knee2X, b.Knee2X), F(a.Knee2Y, b.Knee2Y), F(a.Foot2X, b.Foot2X), F(a.Foot2Y, b.Foot2Y), F(a.Hand1X, b.Hand1X), F(a.Hand1Y, b.Hand1Y), F(a.Hand2X, b.Hand2X), F(a.Hand2Y, b.Hand2Y), F(a.BallX, b.BallX), F(a.BallY, b.BallY));
        }
    }

    /// <summary>His body at <paramref name="t"/> in a fall or a dive, and which way he faces (−1 to 1: he turns through 0).</summary>
    /// <param name="l">How long his legs are.</param><param name="b">How long his back is.</param>
    public static (Body Is, double Way) At(PixelBeats.Beat beat, double t, double l, double b)
    {
        Body stands = new(0, l, 0, 0.8, l / 2, 0.8, 0, 0, l / 2, -0.8, 0, 5, l + b - 5, 4, l + b - 6, 6, l + b - 5); double f = beat.From;
        if (beat.Act == Act.Fall)
        {
            Body reels = new(-2, l * 0.85, -18, 2, l * 0.5, 4, 1.5, 0, l * 0.45, 0, 0, 6, l + b, -5, l + b - 3, 5, l + b - 3), hits = new(-4, 2.5, -32, 1, 6, 6, 3, 0, 5, 4, 0, 4, b + 5, -9, 1, 1, 10), rocks = new(-4.5, 2.5, -46, 1, 7, 6, 5, 0, 6, 5, 3, 4, b + 4, -11, 1, 0, 11), sits = new(-4, 2.5, -12, 1, 6.5, 5, 0, 0, 5, 3, 0, 1, 7, -8, 1, 1, 10),
                 gets = new(-2, l * 0.6, 32, 3, l * 0.55, 2, 0, -1, 3, -4, 0, 5, l * 0.6 + 1, -2, 2, 5, l * 0.6 + b - 3);
            return (Run(t, (f, stands), (f + 0.13, reels), (beat.At, hits), (beat.At + 0.12, rocks), (beat.At + 0.3, sits), (beat.End, sits), (beat.End + Rises / 2, gets), (beat.To, stands)), beat.Faces.X);
        }
        Body goes = new(0, l - 1, 28, 3, l * 0.6, 2, 1, -2, l * 0.5, -4, 1, 9, l + 2, 8, l + 1, b + 8, 5), flies = new(-1, l * 0.8, 62, -4, l * 0.7, -9, l * 0.6, -3, l * 0.4, -8, 1.5, b + 9, 5, b + 8, 4, b + 9, 4), lies = new(-3, 3, 84, -8, 2.5, -13, 4, -8, 2, -13, 1, b + 5, 4, b + 4, 3, b + 7, 4), slid = lies with { Foot1Y = 6, Hand1X = b + 3, Hand2X = b + 2, BallX = b + 5 },
             kneels = new(-1, l * 0.62, 8, 3.5, l * 0.6, 3.5, 0, -1.5, 1, -6.5, 1, 5, l * 0.62 + b * 0.5, 4, l * 0.62 + b * 0.4, 6.5, l * 0.62 + b * 0.5);
        double turn = Smooth((t - beat.At - Stops) / (Kneels - Stops)); return (Run(t, (f, goes), (f + 0.12, flies), (beat.At, lies), (beat.At + Stops, slid), (beat.At + Kneels, kneels), (beat.End, kneels), (beat.To, stands)), beat.Faces.X + (beat.Off.X - beat.Faces.X) * turn);
    }
    private static Body Run(double t, params ReadOnlySpan<(double T, Body Is)> keys)
    {
        if (t <= keys[0].T) return keys[0].Is;
        for (int i = 1; i < keys.Length; i++) if (t < keys[i].T) return Body.Lerp(keys[i - 1].Is, keys[i].Is, Smooth((t - keys[i - 1].T) / (keys[i].T - keys[i - 1].T)));
        return keys[^1].Is;
    }

    /// <summary>How much of the ball's place is his body's rather than a standing man's (0 to 1).</summary>
    public static double Carries(PixelBeats.Beat b, double t) => (b.Act == Act.Dive ? 1 : Smooth((t - Math.Max(b.From, b.Gathers)) / 0.16)) * (1 - Smooth((t - b.End) / (b.To - b.End)));
}
