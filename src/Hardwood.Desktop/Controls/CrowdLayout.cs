using Avalonia;

namespace Hardwood.Desktop.Controls;

/// <summary>Who sits where in the stands round the live court (D1, run 300; Danny's `danny-playtest-dec2-match-day`: "the
/// fans in the stands are just green and white dots"). People, not dots: one fan per seat, seen from above as shoulders
/// and a head turned towards the floor, in rows that get smaller and darker towards the back, with cross-aisles between
/// the tiers, stairways between the sections and portals into the concourse. At a college home game the students fill the
/// end behind one basket in the home colour, and the band sits in a block at that end. Presentation only: a fixed seed,
/// never the game's random streams, and nothing here reads a result.</summary>
public static class CrowdLayout
{
    /// <summary>What a seat holds. The first five are shirt colours (the dress's crowd colour, its trim, white, dark, and
    /// the away end's colour).</summary>
    public enum Kind { Home, Trim, White, Dark, Away, Empty, Student, Band, Portal }

    /// <summary>One seat. <paramref name="At"/> is the centre of the fan's shoulders; <paramref name="Size"/> his half-width
    /// in pixels; <paramref name="Facing"/> a unit vector towards the floor; <paramref name="Depth"/> 0 (courtside) to 2
    /// (the back tier); <paramref name="Skin"/> an index into the skin tones; <paramref name="Rises"/> whether he jumps up
    /// on a make; <paramref name="Instrument"/> 0 none, 1 brass, 2 a drum (band members only).</summary>
    public readonly record struct Seat(Point At, double Size, Vector Facing, Kind Kind, int Depth, int Skin, bool Rises, int Instrument);

    /// <summary>The skin tones fans are drawn in.</summary>
    public static readonly string[] SkinTones = { "#F1C9A5", "#E0AC84", "#C68A62", "#8D5A3B", "#5E3A26", "#F6D9C0" };

    /// <summary>Rows (in seats) from the floor's edge between cross-aisles, and seats between stairways.</summary>
    public const int TierRows = 9, SectionSeats = 18;

    /// <summary>The seat pitch for a court drawn at <paramref name="scale"/> pixels per foot: 6 px on a small window, up to 10.</summary>
    public static double Pitch(double scale) => Math.Clamp(scale * 0.62, 6, 10);

    /// <summary>The seats outside <paramref name="floor"/> (the court with its apron and boards) in a control of
    /// <paramref name="size"/>. <paramref name="fill"/> is how full the house is (0.2–1); <paramref name="awayEnd"/> dresses
    /// the stands beyond the left baseline in the away colour; <paramref name="students"/> puts the student section and the
    /// band behind the right basket.</summary>
    public static List<Seat> Build(Size size, Rect floor, double scale, double fill, bool awayEnd, bool students)
    {
        var seats = new List<Seat>();
        var rng = new Random(7);
        double cw = Pitch(scale), ch = cw * 1.12;
        fill = Math.Clamp(fill, 0.2, 1);
        var clear = floor.Inflate(1.5);
        double bandTop = floor.Top + floor.Height * 0.66, bandBottom = floor.Top + floor.Height * 0.9;
        for (double y = ch / 2; y < size.Height; y += ch)
        {
            for (double x = cw / 2; x < size.Width; x += cw)
            {
                // Each grid cell draws its random numbers whether or not it holds a fan, so one seat's look never depends on
                // another's (the house can fill without reshuffling who sits where).
                double jx = (rng.NextDouble() - 0.5) * cw * 0.18, jy = (rng.NextDouble() - 0.5) * ch * 0.14;
                double q = rng.NextDouble(), seatDraw = rng.NextDouble(), rise = rng.NextDouble();
                int skin = rng.Next(SkinTones.Length), instr = rng.Next(3);
                var p = new Point(x + jx, y + jy);
                if (clear.Contains(p)) continue;
                // How far back he sits: whole rows from the floor's nearest edge.
                double dx = p.X < floor.Left ? floor.Left - p.X : p.X > floor.Right ? p.X - floor.Right : 0;
                double dy = p.Y < floor.Top ? floor.Top - p.Y : p.Y > floor.Bottom ? p.Y - floor.Bottom : 0;
                int ring = (int)(Math.Max(dx / cw, dy / ch));
                if (ring % TierRows == TierRows - 1) continue;   // a cross-aisle between the tiers
                // Stairways between the sections: across the sidelines, a gap every SectionSeats seats; down the ends, every
                // two-thirds as many rows. The corners keep their seats.
                bool side = p.X >= floor.Left && p.X <= floor.Right, end = p.Y >= floor.Top && p.Y <= floor.Bottom;
                int lane = side ? (int)Math.Floor((p.X - floor.Left) / cw) : end ? (int)Math.Floor((p.Y - floor.Top) / ch) : -1;
                int every = side ? SectionSeats : SectionSeats * 2 / 3;
                int fromStair = lane < 0 ? int.MaxValue : Math.Min((lane + 1) % every, every - 1 - lane % every);
                // A portal into the concourse, three seats wide, where a stairway meets the first cross-aisle.
                if (fromStair <= 1 && ring >= TierRows && ring < TierRows + 2)
                {
                    seats.Add(new Seat(p, cw * 0.5, default, Kind.Portal, 1, 0, false, 0));
                    continue;
                }
                if (fromStair == 0) continue;   // the stairway
                int depth = ring < 4 ? 0 : ring < TierRows ? 1 : 2;
                double sz = cw * 0.5 * (depth == 0 ? 1 : depth == 1 ? 0.92 : 0.84);
                // Facing the floor: towards the nearest point of it.
                var near = new Point(Math.Clamp(p.X, floor.Left, floor.Right), Math.Clamp(p.Y, floor.Top, floor.Bottom));
                var v = near - p;
                double len = Math.Sqrt(v.X * v.X + v.Y * v.Y);
                var facing = len > 0.01 ? v / len : new Vector(0, 1);
                bool studentEnd = students && p.X > floor.Right && end && ring < TierRows;
                Kind k;
                if (studentEnd && p.Y >= bandTop && p.Y < bandBottom && ring < 4) k = Kind.Band;
                else if (studentEnd) k = Kind.Student;
                // The seats nearest the floor sell first; the back fills last.
                else if (seatDraw > Math.Clamp(fill + (1 - fill) * (0.9 - 0.09 * ring), 0, 1)) k = Kind.Empty;
                else if (awayEnd && p.X < floor.Left) k = q < 0.7 ? Kind.Away : q < 0.85 ? Kind.White : Kind.Dark;
                else k = q < 0.6 ? Kind.Home : q < 0.82 ? Kind.Trim : q < 0.91 ? Kind.White : Kind.Dark;
                bool rises = k is Kind.Student or Kind.Band || (k is not Kind.Empty && rise < 0.4);
                seats.Add(new Seat(p, sz, facing, k, depth, skin, rises, k == Kind.Band ? (instr == 2 ? 2 : 1) : 0));
            }
        }
        return seats;
    }
}
