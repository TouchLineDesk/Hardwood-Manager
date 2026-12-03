using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Season;
using Hardwood.Desktop.Controls;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Danny, Dec 3 ("the player cards are confusing"): one tier system on the card. Env-gated mock (HW_CARD_MOCK=dir).</summary>
[Collection(SharedUiState.Name)]
public class CardTierMockTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Mock()
    {
        var dir = Environment.GetEnvironmentVariable("HW_CARD_MOCK");
        if (string.IsNullOrEmpty(dir)) return;
        var league = new WorldGenerator(new Rng(2026)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        var team = league.Teams[0];
        var cas = new[] { (181, 183), (174, 176), (168, 186), (161, 170), (153, 160), (145, 152), (137, 146), (129, 140), (117, 131), (102, 118), (88, 112) };
        var ps = league.Teams.SelectMany(t => t.Roster).Take(cas.Length).ToList();
        for (int i = 0; i < cas.Length; i++) (ps[i].CurrentAbility, ps[i].PotentialAbility) = cas[i];
        var save = Path.Combine(dir, "mock.hwsave");
        Directory.CreateDirectory(Portraits.FolderFor(save));
        // A stand-in face (the face pack lives on Danny's PC): the drawn avatar, rendered into a real 2K portrait for the first two.
        foreach (var p in ps)
        {
            var facePng = Path.Combine(dir, $"face-{p.Id}.png");
            using (var bmp = new RenderTargetBitmap(new PixelSize(256, 256)))
            {
                var av = new Avatar { Player = p, Team = team, Width = 256, Height = 256 };
                av.Measure(new Size(256, 256)); av.Arrange(new Rect(0, 0, 256, 256));
                using (var ctx = bmp.CreateDrawingContext()) av.Render(ctx);
                bmp.Save(facePng);
            }
            var card = new PortraitCard(p.Id, p.CurrentAbility, p.PotentialAbility,
                new CrestSpec(team.Abbreviation, team.PrimaryColor, team.SecondaryColor, team.LogoStyle, null), null, facePng,
                JerseySpec.Of(team, p.Id), null, p.FirstName, p.LastName, p.PrimaryPosition.ToString());
            Hardwood.Desktop.Portraits.CardRenderer.RenderToFile(card, facePng, Path.Combine(Portraits.FolderFor(save), p.Id + ".png"));
            Hardwood.Desktop.Portraits.CardRenderer.RenderToFile(card, facePng, Path.Combine(Portraits.FolderFor(save), Portraits.ArtFile(p.Id)), potBadge: false);
        }
        Portraits.UseSave(save);
        try
        {
            var wrap = new WrapPanel { Margin = new Thickness(12) };
            foreach (var p in ps) wrap.Children.Add(new PlayerCard { Player = p, Team = team, Width = 200, Height = 300, Margin = new Thickness(6) });
            var window = new Window { Content = wrap, Width = 1300, Height = 660, Background = new SolidColorBrush(Color.Parse("#0D1117")) };
            window.Show(); window.UpdateLayout(); window.CaptureRenderedFrame(); window.UpdateLayout();
            using var frame = window.CaptureRenderedFrame()!;
            frame.Save(Path.Combine(dir, "card-mock.png"));
            window.Close();
        }
        finally { Portraits.UseSave(null); }
    }
}

public class CardTierProbe
{
    [Fact]
    public void Probe()
    {
        var dir = Environment.GetEnvironmentVariable("HW_CARD_MOCK");
        if (string.IsNullOrEmpty(dir)) return;
        var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var nba = league.Teams.SelectMany(t => t.Roster).Select(p => p.CurrentAbility).OrderByDescending(x => x).ToList();
        var lines = new List<string> { $"NBA n={nba.Count}" };
        foreach (var k in new[] { 1, 3, 5, 10, 15, 20, 30, 45, 60, 90, 120, 180, 240, 300, 360, 420 }) if (k <= nba.Count) lines.Add($"#{k}: {nba[k - 1]}");
        foreach (var t in league.Teams.SelectMany(t => t.Roster).OrderByDescending(p => p.CurrentAbility).Take(12)) lines.Add($"{t.Name} {t.CurrentAbility}/{t.PotentialAbility}");
        File.WriteAllLines(Path.Combine(dir, "ca.txt"), lines);
    }
}
