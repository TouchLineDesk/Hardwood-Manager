using Avalonia.Media;
using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Desktop;
using Hardwood.Desktop.Portraits;
using SkiaSharp;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Danny, Dec 3: NBA 2K's tiers on CA, one ladder for the cards and the roster's tier chip; the collector card's
/// art is a badge-free copy, so the potential shows once.</summary>
[Collection(SharedUiState.Name)]
public class CardTiersDec3Tests
{
    [Fact]
    public void The_roster_chip_uses_the_same_ladder_and_its_text_reads()
    {
        Assert.Equal(PortraitTiers.Bands.Select(t => t.Name), Tier.All.Select(t => t.Name));
        foreach (var ca in new[] { 60, 100, 115, 128, 137, 145, 153, 160, 168, 175, 185 })
        {
            Assert.Equal(PortraitTiers.Body(ca).Name, Tier.ForCa(ca).Name);
            double c = ThemeService.Contrast(Color.Parse("#111111"), Color.Parse(Tier.ForCa(ca).Light));
            Assert.True(c >= 4.5, $"{Tier.ForCa(ca).Name}: #111 on its chip {c:F2}:1");
        }
    }

    [Fact]
    public void The_art_copy_has_no_potential_badge_and_the_pair_comes_from_one_face()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-dec3-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            using (var face = new SKBitmap(256, 256))
            {
                face.Erase(new SKColor(150, 100, 75));
                using var fs = File.Create(Path.Combine(dir, "face.png"));
                face.Encode(fs, SKEncodedImageFormat.Png, 100);
            }
            var card = new PortraitCard(9, 140, 160, null, null, "face.png");
            CardRenderer.RenderPairToFiles(card, Path.Combine(dir, "face.png"), Path.Combine(dir, "9.png"), Path.Combine(dir, "9.art.png"), 512);
            using var full = SKBitmap.Decode(Path.Combine(dir, "9.png"));
            using var art = SKBitmap.Decode(Path.Combine(dir, "9.art.png"));
            // The Diamond hex (PA 160) sits top left on the full card; the art copy shows the Sapphire body there.
            var hex = full.GetPixel(60, 130); var body = art.GetPixel(60, 130);   // inside the hex box (units 12-68 at 2.25x)
            Assert.True(hex.Green > 120 && hex.Blue > 120 && hex.Red > 100, $"hex {hex}");
            Assert.True(body.Blue > body.Red + 40, $"art body {body}");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void A_card_with_no_art_copy_draws_no_old_portrait()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-dec3b-{Guid.NewGuid():N}");
        var save = Path.Combine(dir, "c.hwsave");
        Directory.CreateDirectory(Hardwood.Desktop.Controls.Portraits.FolderFor(save));
        try
        {
            File.WriteAllBytes(Path.Combine(Hardwood.Desktop.Controls.Portraits.FolderFor(save), "5.png"), new byte[] { 1, 2, 3 });
            Hardwood.Desktop.Controls.Portraits.UseSave(save);
            Assert.Null(Hardwood.Desktop.Controls.Portraits.GetArt(5));   // a retired player's older portrait isn't used on the card
        }
        finally { Hardwood.Desktop.Controls.Portraits.UseSave(null); Directory.Delete(dir, true); }
    }
}
