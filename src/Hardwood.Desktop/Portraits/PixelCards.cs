using System.Collections.Concurrent;
using Hardwood.Core.Portraits;
using Hardwood.Desktop.PixelArt;
using SkiaSharp;

namespace Hardwood.Desktop.Portraits;

/// <summary>
/// Visual run V4 (`claude/danny-pixel-match-view-dec25.md`, slice PVC): the player cards with a pixel player instead of a face. The card is <see cref="CardRenderer"/>'s own (tiers, foils, badge, crest, stamp, plate);
/// the man is <see cref="PixelPortrait"/>, from the same <see cref="PlayerLook"/> as the match. Needs no face pack. Drawn at a size where every art pixel is exactly <see cref="Pixel"/> across, so its edges stay hard.
/// Thread-safe, as the cards are drawn in the background.
/// </summary>
public static class PixelCards
{
    /// <summary>Bump when the pixel man or his card changes, so every pixel card is drawn again once.</summary>
    public const int Version = 1;
    /// <summary>What a pixel card's key in the state file starts with; a card with a face starts with "v".</summary>
    public const string Style = "px";

    public const int Pixel = 4, Width = PixelPortrait.W * Pixel, Height = Width * 3 / 2;
    public const int Sunk = 2;
    private const float Unit = Width / CardRenderer.UW;

    /// <summary>His look, with the tone read from his photo or face when the player's PC has one (<paramref name="faceRoot"/>: the face pack's folder, or null).</summary>
    public static PlayerLook Look(PortraitCard card, string? faceRoot)
    {
        int? tone = card.Photo is { } photo ? PixelTones.ReadNow(photo, true)
            : faceRoot != null && card.FaceFile.Length > 0 ? PixelTones.ReadNow(Path.Combine(faceRoot, card.FaceFile.Replace('/', Path.DirectorySeparatorChar)), false) : null;
        return Of(card, tone);
    }
    private static PlayerLook Of(PortraitCard card, int? tone) { var s = card.Seed!; return PlayerLook.Of(card.PlayerId, s.Group, s.Age, s.HeightCm, s.WeightKg, tone); }

    /// <summary>Changes when his card would look different. It reads no picture: the two looks he can have by tone, and the picture the tone comes from, stand in for it.</summary>
    public static string Key(PortraitCard card, bool pack) =>
        $"{Style}{Version}|{Of(card, null).Key}|{Of(card, PlayerLook.Skins.Length - 1).Key}|{(card with { FaceFile = pack ? card.FaceFile : "" }).Key(0)}";

    public static PixelKit KitOf(JerseySpec? jersey) => jersey is { } j ? PixelKit.Of(PixelCanvas.Hex(j.PrimaryColor), PixelCanvas.Hex(j.SecondaryColor)) : PixelKit.Of(PixelCanvas.Hex("#3A4250"), PixelCanvas.Hex("#9AA3B2"));

    private static readonly ConcurrentDictionary<(string Tier, bool Cut), Lazy<SKImage>> Backs = new();
    /// <summary>A tier's empty card, painted once: the same for every man of that tier. Cut to the card's outline, or whole for the collector card.</summary>
    private static SKImage BackOf(int currentAbility, bool cut) => Backs.GetOrAdd((PortraitTiers.Body(currentAbility).Name, cut), _ => new(() =>
    {
        using var s = Surface(Height); s.Canvas.Scale(Unit);
        using var outline = CardRenderer.Outline(new SKRect(0, 0, CardRenderer.UW, CardRenderer.UH));
        if (cut) s.Canvas.ClipPath(outline, SKClipOperation.Intersect, true);
        CardRenderer.Back(s.Canvas, currentAbility);
        return s.Snapshot();
    })).Value;
    private static SKSurface Surface(int height) { var s = SKSurface.Create(new SKImageInfo(Width, height, SKColorType.Rgba8888, SKAlphaType.Premul)); s.Canvas.Clear(SKColors.Transparent); return s; }

    /// <summary>The man on his tier with nothing round him, for the collector card (its frame, badge, crest and name are its own), and his whole card.</summary>
    public static (SKImage Art, SKImage Card) Render(PortraitCard card, PlayerLook look)
    {
        var kit = KitOf(card.Jersey);
        using var man = PixelCardArt.Bitmap(PixelPortrait.Draw(look, kit, card.Jersey is { } j ? j.Number.ToString(System.Globalization.CultureInfo.InvariantCulture) : "", PixelMan.BandOf(look, kit)));
        using var hard = new SKPaint { FilterQuality = SKFilterQuality.None, IsAntialias = false };
        using var a = Surface(PixelPortrait.H * Pixel);
        a.Canvas.DrawImage(BackOf(card.CurrentAbility, false), 0, 0);
        a.Canvas.DrawBitmap(man, new SKRect(0, 0, Width, PixelPortrait.H * Pixel), hard);

        using var s = Surface(Height); var c = s.Canvas;
        c.DrawImage(BackOf(card.CurrentAbility, true), 0, 0);
        // He stands behind the name plate, two art pixels down, so an afro or a high top clears the card's edge. The plate is glass: he stops at its top
        // edge, which falls between two pixels, so he goes one under it.
        int foot = (int)MathF.Ceiling(CardRenderer.PlateTop * Unit), top = foot - (man.Height - Sunk) * Pixel;
        c.DrawBitmap(man, new SKRect(0, 0, man.Width, man.Height - Sunk), new SKRect(0, top, Width, foot), hard);
        c.Scale(Unit);
        using var outline = CardRenderer.Outline(new SKRect(0, 0, CardRenderer.UW, CardRenderer.UH));
        c.ClipPath(outline, SKClipOperation.Intersect, true);
        CardRenderer.Front(c, card, potBadge: true);
        return (a.Snapshot(), s.Snapshot());
    }

    /// <summary>Draws and writes both pictures, the card last: its presence marks the pair done.</summary>
    public static void RenderPairToFiles(PortraitCard card, string? faceRoot, string outFile, string artFile)
    {
        var (art, whole) = Render(card, Look(card, faceRoot));
        using (art) Write(art, artFile);
        using (whole) Write(whole, outFile);
    }

    private static void Write(SKImage img, string file)
    {
        using var px = img.PeekPixels();
        using var data = px.Encode(new SKPngEncoderOptions(SKPngEncoderFilterFlags.Sub, 4));
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var tmp = file + ".tmp";
        using (var fs = File.Create(tmp)) data.SaveTo(fs);
        File.Move(tmp, file, overwrite: true);
    }
}
