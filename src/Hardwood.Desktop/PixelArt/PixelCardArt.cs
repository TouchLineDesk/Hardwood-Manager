using SkiaSharp;

namespace Hardwood.Desktop.PixelArt;

/// <summary>The pixel portrait (<see cref="PixelPortrait"/>) as a picture, and on a player card's own canvas (the sample sheets). The game's cards are <see cref="Portraits.PixelCards"/>.</summary>
public static class PixelCardArt
{
    public static SKBitmap Bitmap(PixelCanvas p)
    {
        var b = new SKBitmap(new SKImageInfo(p.W, p.H, SKColorType.Bgra8888, SKAlphaType.Premul));
        System.Runtime.InteropServices.Marshal.Copy((int[])(object)p.Px, 0, b.GetPixels(), p.Px.Length);   // (every pixel is clear or solid, so nothing to premultiply)
        return b;
    }

    /// <summary>Three card units to each pixel, standing on the name plate.</summary>
    public static Action<SKCanvas> For(Hardwood.Core.Portraits.PlayerLook look, PixelKit kit, string number) => c =>
    {
        using var b = Bitmap(PixelPortrait.Draw(look, kit, number, PixelMan.BandOf(look, kit)));
        using var paint = new SKPaint { FilterQuality = SKFilterQuality.None, IsAntialias = false };
        c.DrawBitmap(b, new SKRect(0, Portraits.CardRenderer.PlateTop - b.Height * 3, b.Width * 3, Portraits.CardRenderer.PlateTop), paint);
    };
}
