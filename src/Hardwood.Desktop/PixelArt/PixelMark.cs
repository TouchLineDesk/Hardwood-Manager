using Hardwood.Core.Graphics;
using Hardwood.Core.Model;
using SkiaSharp;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V1: a club's mark for half court in whole pixels: the badge the game draws for it (<see cref="ClubIdentity"/>, original art), or the logo file from the player's own pack, made
/// small and hard-edged. Nothing real ships with the game.</summary>
public static class PixelMark
{
    /// <summary>The badge, <paramref name="size"/> pixels across, with the club's letters under the emblem.</summary>
    public static PixelCanvas Badge(Team t, int size = 92)
    {
        using var bmp = new SKBitmap(new SKImageInfo(size, size, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var c = new SKCanvas(bmp);
        c.Clear(SKColors.Transparent); c.Scale(size / 100f);
        var (ink, accent) = ClubIdentity.Inks(t.PrimaryColor, t.SecondaryColor);
        string rim = Math.Abs(ClubIdentity.Luma(t.PrimaryColor) - ClubIdentity.Luma(t.SecondaryColor)) < 0.15 ? ink : t.SecondaryColor;
        using var p = new SKPaint { IsAntialias = false, StrokeJoin = SKStrokeJoin.Round };
        void At(float k, float y, Action draw) { c.Save(); c.Translate(50 - 50 * k, y - 50 * k); c.Scale(k); draw(); c.Restore(); }
        void Fill(string path, string hex) { using var g = SKPath.ParseSvgPathData(path); p.Style = SKPaintStyle.Fill; p.Color = SKColor.Parse(hex); c.DrawPath(g, p); }
        string frame = ClubIdentity.Frame(t);
        Fill(frame, "#15111D"); At(.955f, 50, () => Fill(frame, ClubIdentity.Luma(rim) > 0.4 ? rim : "#F4F1EA")); At(.86f, 50, () =>
        {
            Fill(frame, t.PrimaryColor);
            if (ClubIdentity.Field(t) is not { Length: > 0 } field) return;
            using var clip = SKPath.ParseSvgPathData(frame); c.ClipPath(clip);
            Fill(field, ClubIdentity.Mix(t.PrimaryColor, ClubIdentity.Luma(t.PrimaryColor) > 0.5 ? "#000000" : "#FFFFFF", 0.12));
        });
        At(.46f, 37, () =>
        {
            foreach (var part in ClubIdentity.Parts(ClubIdentity.ArtOf(t)))
            {
                using var g = SKPath.ParseSvgPathData(part.Path); g.FillType = SKPathFillType.EvenOdd;
                p.Color = SKColor.Parse(part.Ink switch { MarkInk.Accent => accent, MarkInk.Body => t.PrimaryColor, _ => ink });
                p.Style = part.Width > 0 ? SKPaintStyle.Stroke : SKPaintStyle.Fill; p.StrokeWidth = (float)part.Width;
                c.DrawPath(g, p);
            }
        });
        c.Flush();
        var o = From(bmp);
        string s = PixelFont.Plain(t.Abbreviation); int z = PixelFont.Width(s, true, 2) <= size * 0.5 ? 2 : 1;
        PixelFont.Draw(o, s, (size - PixelFont.Width(s, true, z)) / 2 + 1, (int)(size * 0.62), PixelCanvas.Hex(ink), true, z);
        return o;
    }

    /// <summary>The player's own logo file, fitted into a box, its edges hard; null when it can't be read.</summary>
    public static PixelCanvas? File(string? path, int w = 128, int h = 96)
    {
        if (path == null || !System.IO.File.Exists(path)) return null;
        try
        {
            using var src = SKBitmap.Decode(path);
            if (src == null || src.Width < 2 || src.Height < 2) return null;
            float k = Math.Min((float)w / src.Width, (float)h / src.Height);
            using var small = src.Resize(new SKImageInfo(Math.Max(1, (int)(src.Width * k)), Math.Max(1, (int)(src.Height * k)), SKColorType.Bgra8888, SKAlphaType.Premul), SKFilterQuality.High);
            if (small == null) return null;
            var mark = From(small);
            var o = new PixelCanvas(mark.W + 4, mark.H + 4); o.Blit(mark, 2, 2);
            o.Outline(PixelHead.White);   // so a dark logo stands off the wood
            return o;
        }
        catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("PixelMark.File", e); return null; }
    }

    private static PixelCanvas From(SKBitmap b)
    {
        var o = new PixelCanvas(b.Width, b.Height);
        for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++) { var c = b.GetPixel(x, y); if (c.Alpha >= 128) o.Px[y * b.Width + x] = PixelCanvas.Rgb(c.Red, c.Green, c.Blue); }
        return o;
    }
}
