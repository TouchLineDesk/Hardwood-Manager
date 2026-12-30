using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.PixelArt;

/// <summary>How a shot is blocked, as drawn.</summary>
public enum BlockKind { None, Swat, Tip, Pin }

/// <summary>
/// Visual run V26 (`claude/danny-pixel-100-ideas-dec28.md`, 19, 23 and 24): what happens above the rim. A lob to a man who catches it in the air and goes straight up with it; a shot blocked by a man who ran it down from behind; and whether a
/// block is swatted away, tipped, or pinned on the glass. The pass, the catch, the shot, who blocked it, where he came from and where the ball ends up are the game's: this only shapes the ball's way between them, and the two men's poses.
/// (Putbacks and tip-ins, 20, aren't here: the engine nearly always has the rebounder's own shot come seconds later, and the choreography brings the ball out first.)
/// </summary>
public static class PixelRim
{
    // ---- lobs
    /// <summary>The longest he has it before the shot (s), the least he is running (ft/s), the shortest pass (ft), and how many of those there are to be had are lobs.</summary>
    public const double Quick = 0.46, Runs = 5, Far = 8, Share = 0.6;
    /// <summary>When he leaves the floor (s before the catch), when he is down again (s after the release), and how high he gets (art pixels).</summary>
    public const double Leaves = 0.16, Lands = 0.72, Leap = 15;
    /// <summary>How far over its plain way a lob goes (art pixels).</summary>
    public const double High = 15;

    /// <summary>The pass that was a lob to him, for a shot at the rim: thrown to a man who dunks, on the run, and gone from his hands almost at once. It never looks at whether the shot went in or was blocked: he goes up for it the same way.</summary>
    public static PixelBeats.Beat? Lob(Choreography c, PixelBeats.Beat shot, PlayEvent e, IReadOnlyList<PixelBeats.Beat> all, PixelBeats.Beat? throwIn)
    {
        int i = shot.Slot; if (c.Drawn is not { } d || e.Zone != ShotZone.Rim || c.Players[i].Attributes[Attr.Dunk] < Choreography.DunkRating) return null;
        PixelBeats.Beat? pass = null; foreach (var b in all) if (b.Act == Act.Pass && b.With == i && b.End <= shot.At && b.End > shot.At - Quick) pass = b;
        if (pass is not { } p || throwIn is { } t && t.Slot == p.Slot && t.End == p.End || c.PositionOf(p.Slot, p.At).DistanceTo(c.PositionOf(i, p.End)) < Far || d.Bounces.Any(b => b.T > p.At && b.T < shot.At && (b.Holder < 0 || b.Holder == i))) return null;
        var v = c.VelocityOf(i, p.End); return v.X * v.X + v.Y * v.Y >= Runs * Runs && PixelShots.Lot(c.Players[i].Id, e.Period, (int)Math.Round(e.Clock * 10), 19) < Share ? p : null;
    }

    /// <summary>How high the ball is on a lob: out of the passer's hands, up over everybody, and down into two hands in the air.</summary>
    /// <param name="plain">How high a plain pass would be then.</param>
    /// <param name="hands">How high his hands are as he catches it.</param>
    public static double Over(PixelBeats.Beat pass, double t, double plain, double hands) { double u = Math.Clamp((t - pass.At) / Math.Max(0.05, pass.End - pass.At), 0, 1); return plain + (hands - plain) * Smooth(u) + High * 16 * u * u * (1 - u) * (1 - u); }

    // ---- blocks
    /// <summary>He ran it down if, <see cref="Before"/> s before the release, he was this much further from the rim than the shooter (ft), then ran this fast (ft/s), and got to within this of the ball's way (ft).</summary>
    public const double Behind = 2.5, Chases = 11, Before = 0.8, There = 5;
    /// <summary>How near the glass the shot is blocked (ft from the rim), and how near it the man himself is, for him to pin it; and how long he holds it there (s).</summary>
    public const double Glass = 3.4, Reaches = 5, Holds = 0.1;
    /// <summary>When the blocked ball is where the choreography lets it drop (s after the block).</summary>
    public const double Drops = 0.6;

    /// <summary>A block with its sort. <see cref="PixelBeats.Beat.Gathers"/> is when the shot was let go.</summary>
    /// <param name="contest">He was going up with the shooter already.</param>
    public static PixelBeats.Beat Of(Choreography c, PixelBeats.Beat b, BallSegment shot, PlayEvent e, PixelBeats.Beat? contest, bool lob)
    {
        double let = shot.T0; int k = b.Slot, i = shot.Holder; var rim = Rim(i); var at = c.PositionOf(i, let); var by = c.PositionOf(k, b.At); var ball = Spot.Lerp(at, rim, 0.15);
        // From behind: he was further from the rim, and ran.
        double fast = 0; for (double t = Math.Max(0, let - 0.6); t < let + 0.1; t += 0.05) { var v = c.VelocityOf(k, t); fast = Math.Max(fast, Math.Sqrt(v.X * v.X + v.Y * v.Y)); }
        double back = Math.Max(0, let - Before); bool chase = contest == null && c.PositionOf(k, back).DistanceTo(rim) - c.PositionOf(i, back).DistanceTo(rim) >= Behind && fast >= Chases && by.DistanceTo(ball) < There;
        double lot = PixelShots.Lot(c.Players[k].Id, e.Period, (int)Math.Round(e.Clock * 10), 26);
        bool glass = !lob && ball.DistanceTo(rim) < Glass && by.DistanceTo(rim) < Reaches;
        // (One who isn't quite there, or no taller than the shooter, gets his fingers to it.)
        var kind = glass && lot < (chase ? 0.55 : 0.3) ? BlockKind.Pin : !chase && (by.DistanceTo(ball) > 2.6 || c.Players[k].HeightCm <= c.Players[i].HeightCm || lot > 0.85) ? BlockKind.Tip : BlockKind.Swat;
        // When it first comes down to the floor: the choreography's own path bounces there.
        double lands = 0; if (c.Drawn is { } d) for (double t = b.At + 0.15; t < b.At + Drops - 0.12; t += 0.01) if (d.At(t) is { Holder: < 0 } q && q.Z < 0.12 && q.Z <= d.At(t + 0.01).Z) { lands = t; break; }
        return b with { Lands = lands, Block = kind, Chases = chase, Gathers = let, Rose = contest?.At ?? 0, Leap = chase ? 15 : kind == BlockKind.Tip ? 12 : 11, Hangs = kind == BlockKind.Pin ? Holds : 0, To = b.To + (kind == BlockKind.Pin ? Holds : 0) };
    }

    /// <summary>Where a blocked ball is, against where the choreography's straight lines have it: the same as it leaves the shooter and as it bounces for the second time. (Art pixels: across, down the picture, and up.)</summary>
    /// <param name="z">The choreography's own height for it.</param>
    /// <param name="away">Which way across the picture is away from the rim (−1 or 1).</param>
    public static (double X, double Y, double High) Carry(PixelBeats.Beat b, double t, double x, double y, double high, double z, int away)
    {
        if (b.Block == BlockKind.None || t <= b.Gathers || t >= b.At + Drops) return (x, y, high);
        double rim = PixelArena.Rim + 3, held = b.Block == BlockKind.Pin ? Holds : 0;
        if (b.Block == BlockKind.Pin)
        {
            // Onto the glass, held there a moment, and down from it.
            double k = t < b.At ? Smooth((t - b.Gathers) / (b.At - b.Gathers)) : 1 - Smooth((t - b.At - Holds) / (Drops - Holds));
            double gx = PixelArena.Sx(away < 0 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft) - away * 4, gy = PixelArena.Sy(25) + 1; rim += 6;
            (x, y) = (x + (gx - x) * k, y + (gy - y) * k); if (t <= b.At) return (x, y, high + 6 * k);
        }
        if (t <= b.At) return (x, y, high);
        // Swatted: hard and out, away from the rim. Tipped: up off his fingers.
        double out1 = b.Block == BlockKind.Pin ? 0 : Math.Sin(Math.PI * Math.Pow((t - b.At) / Drops, 0.62)) * (b.Block == BlockKind.Swat ? 26 : 5);
        // (It comes down to the floor when the choreography bounces it.)
        if (b.Lands <= b.At) return (x + away * out1, y, high + (rim - PixelArena.Rim - 3) * (1 - Smooth((t - b.At - held) / (Drops - held))));
        double v = Math.Clamp((t - b.At - held) / (b.Lands - b.At - held), 0, 1), h = t < b.Lands ? rim + (Floor - rim) * v * v + (b.Block switch { BlockKind.Tip => 15, BlockKind.Swat => 5, _ => 0 }) * 4 * v * (1 - v) : Floor + z * 25;
        return (x + away * out1, y, h);
    }
    private const double Floor = 3;

    /// <summary>How high a man blocking a shot is (art pixels). One who was going up with the shooter goes on up; one who pins it stays there while he holds it.</summary>
    public static double Air(PixelBeats.Beat b, double t)
    {
        double down = b.Chases ? 0.32 : 0.26; if (b.Hangs > 0 && t > b.At) t = Math.Max(b.At, t - b.Hangs);
        if (t >= b.At + down) return 0; if (t >= b.At) return b.Leap * Math.Cos(Math.PI / 2 * (t - b.At) / down);
        if (b.Rose > 0) { double his = PixelBeats.Air(new(b.Slot, Act.Contest, 0, 0, b.Rose, b.Rose, Went), Math.Min(t, b.Rose)); return his + (b.Leap - Went) * Smooth((t - b.Rose) / Math.Max(0.05, b.At - b.Rose)); }
        double up = b.At - 0.26; return t <= up ? 0 : b.Leap * Math.Sin(Math.PI / 2 * (t - up) / 0.26);
    }
    /// <summary>How far a man pinning it has got over to the glass (0 to 1): there as he meets the ball, however high he was already, and back as he comes down.</summary>
    public static double Over(PixelBeats.Beat b, double t, double air) => t < b.At ? Smooth((t - b.Gathers) / Math.Max(0.05, b.At - b.Gathers)) : Math.Min(1, air / 9);
    /// <summary>How high a man goes up with a shooter (art pixels).</summary>
    public const double Went = 8;

    private static Spot Rim(int slot) => new(slot < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25);
    private static double Smooth(double u) { u = Math.Clamp(u, 0, 1); return u * u * (3 - 2 * u); }
}
