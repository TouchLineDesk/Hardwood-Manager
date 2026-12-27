using SkiaSharp;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V1: the pixel portrait on a player card's own canvas (sample sheet only, see <see cref="PixelPortrait"/>).</summary>
public static class PixelCardArt
{
    /// <summary>Three card units to each pixel, standing on the name plate.</summary>
    public static Action<SKCanvas> For(Hardwood.Core.Portraits.PlayerLook look, PixelKit kit, string number) => c =>
    {
        var p = PixelPortrait.Draw(look, kit, number, PixelMan.BandOf(look, kit));
        using var b = new SKBitmap(new SKImageInfo(p.W, p.H, SKColorType.Bgra8888, SKAlphaType.Premul));
        for (int y = 0; y < p.H; y++) for (int x = 0; x < p.W; x++) b.SetPixel(x, y, new SKColor(p.Px[y * p.W + x]));
        using var paint = new SKPaint { FilterQuality = SKFilterQuality.None, IsAntialias = false };
        c.DrawBitmap(b, new SKRect(0, Portraits.CardRenderer.PlateTop - p.H * 3, p.W * 3, Portraits.CardRenderer.PlateTop), paint);
    };
}
