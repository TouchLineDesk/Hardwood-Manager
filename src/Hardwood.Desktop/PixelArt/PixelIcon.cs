using Hardwood.Core.Graphics;
using Hardwood.Core.Model;
using SkiaSharp;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V5 (PV3): a club's emblem as an icon of a few whole pixels, for the board, the flags, the hoop's stand and the mascot's shirt. It is the game's own drawing (<see cref="ClubIdentity.ArtOf"/>), the one on the
/// club's badge, so every club has one and none is a real logo. Each pixel takes the ink that covers most of it.
/// </summary>
public static class PixelIcon
{
    private static readonly Dictionary<(string, int), byte[]> Shapes = new();

    /// <summary>The shape: 0 clear, 1 the ink, 2 the accent, 3 cut out.</summary>
    public static byte[] Shape(string art, int size)
    {
        lock (Shapes)
        {
            if (Shapes.TryGetValue((art, size), out var made)) return made;
            const int fine = 8; int n = size * fine;
            using var bmp = new SKBitmap(new SKImageInfo(n, n, SKColorType.Bgra8888, SKAlphaType.Premul)); using var c = new SKCanvas(bmp); c.Clear(SKColors.Transparent); c.Scale(n / 100f);
            using var p = new SKPaint { IsAntialias = false, StrokeJoin = SKStrokeJoin.Round };
            foreach (var part in ClubIdentity.Parts(art))
            {
                using var g = SKPath.ParseSvgPathData(part.Path); g.FillType = SKPathFillType.EvenOdd;
                p.Color = part.Ink switch { MarkInk.Accent => new SKColor(0, 255, 0), MarkInk.Body => new SKColor(0, 0, 255), _ => new SKColor(255, 0, 0) };
                p.Style = part.Width > 0 ? SKPaintStyle.Stroke : SKPaintStyle.Fill; p.StrokeWidth = part.Width > 0 ? (float)Math.Max(part.Width, 100.0 / size) : 0;
                c.DrawPath(g, p);
            }
            c.Flush();
            var shape = new byte[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                var votes = new int[4];
                for (int j = 0; j < fine; j++) for (int i = 0; i < fine; i++) { var q = bmp.GetPixel(x * fine + i, y * fine + j); votes[q.Alpha < 128 ? 0 : q.Red > 128 ? 1 : q.Green > 128 ? 2 : 3]++; }
                int best = 1; for (int k = 2; k < 4; k++) if (votes[k] > votes[best]) best = k;
                shape[y * size + x] = votes[0] > fine * fine * 0.55 ? (byte)0 : (byte)best;
            }
            return Shapes[(art, size)] = shape;
        }
    }

    public static void Draw(PixelCanvas to, string art, int x, int y, int size, uint ink, uint accent)
    {
        var s = Shape(art, size);
        for (int j = 0; j < size; j++) for (int i = 0; i < size; i++) { int k = s[j * size + i]; if (k is 1 or 2) to.Set(x + i, y + j, k == 1 ? ink : accent); }
    }

    /// <summary>The two inks that read on a colour: white or near-black, and the club's other colour where it stands out.</summary>
    public static (uint Ink, uint Accent) Inks(uint on, uint other) { uint ink = PixelKit.InkOn(on); return (ink, PixelKit.Contrast(other, on) >= 2.2 ? other : PixelCanvas.Mix(ink, on, 0.3)); }

    /// <summary>The icon on a chip of the club's colour, <paramref name="deep"/> pixels high.</summary>
    public static void Chip(PixelCanvas to, Team t, int x, int y, int deep)
    {
        uint on = PixelCanvas.Hex(t.PrimaryColor); var (ink, accent) = Inks(on, PixelCanvas.Hex(t.SecondaryColor)); int size = deep - 1;
        to.Rect(x, y, size + 4, deep, on); Draw(to, ClubIdentity.ArtOf(t), x + 2, y + (deep - size) / 2, size, ink, accent);
    }
}
