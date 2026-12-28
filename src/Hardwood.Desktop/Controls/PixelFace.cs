using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Desktop.PixelArt;
using Hardwood.Desktop.Portraits;

namespace Hardwood.Desktop.Controls;

/// <summary>Visual run V4: the pixel man without a card, for whoever has none: a recruit, or a player whose card is still being drawn. The same man as on the card and in the match.</summary>
public static class PixelFace
{
    private static readonly Dictionary<string, Bitmap> Drawn = new();
    /// <summary>The square of the portrait a small slot shows: as much of him as <see cref="CardRenderer.HeadSquare"/> shows of a card.</summary>
    private static readonly Rect Square = new(2, 1, 72, 72);

    public static void Draw(DrawingContext ctx, Player p, Team? team, Size slot, bool ground)
    {
        var bmp = Of(p, team);
        double s = Math.Min(slot.Width, slot.Height);
        var dst = new Rect((slot.Width - s) / 2, (slot.Height - s) / 2, s, s);
        using (ctx.PushClip(new RoundedRect(dst, s * 0.08)))
        using (ctx.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = s > Square.Width * 1.5 ? BitmapInterpolationMode.None : BitmapInterpolationMode.HighQuality }))
        {
            if (ground) ctx.FillRectangle(Ground, dst);
            ctx.DrawImage(bmp, Square, dst);
        }
    }
    /// <summary>The collector card's photo area: his picture's full width, from the hair down. The man alone (the card's own glow behind him) until his picture is drawn.</summary>
    public static void DrawArt(DrawingContext ctx, Player p, Team? team, Rect area)
    {
        var art = Portraits.GetArt(p.Id); IImage picture = art ?? Of(p, team);
        double rows = Math.Min(PixelPortrait.H, PixelPortrait.W * area.Height / area.Width), k = picture.Size.Width / PixelPortrait.W;
        using (ctx.PushClip(area))
        using (ctx.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality }))
            ctx.DrawImage(picture, new Rect(0, 0, PixelPortrait.W * k, rows * k), new Rect(area.X, area.Y, area.Width, area.Width * rows / PixelPortrait.W));
    }

    private static readonly IBrush Ground = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Color.Parse("#2A3140"));

    private static Bitmap Of(Player p, Team? team)
    {
        var look = PlayerLook.Of(p, PlayerCard.Today?.Invoke() ?? DateOnly.FromDateTime(DateTime.Today), PixelTones.For(p));
        var jersey = team != null && AppSettings.Current.CardJerseys ? JerseySpec.Of(team, p.Id) : null;
        string key = $"{p.Id}|{look.Key}|{jersey}";
        if (Drawn.TryGetValue(key, out var b)) return b;
        if (Drawn.Count > 600) Drawn.Clear();   // (not disposed: one may be in the frame being shown)
        var kit = PixelCards.KitOf(jersey);
        var art = PixelPortrait.Draw(look, kit, jersey is { } j ? j.Number.ToString(System.Globalization.CultureInfo.InvariantCulture) : "", PixelMan.BandOf(look, kit));
        var w = new WriteableBitmap(new PixelSize(art.W, art.H), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using (var f = w.Lock())
            for (int y = 0; y < art.H; y++) System.Runtime.InteropServices.Marshal.Copy((int[])(object)art.Px, y * art.W, f.Address + y * f.RowBytes, art.W);
        return Drawn[key] = w;
    }
}
