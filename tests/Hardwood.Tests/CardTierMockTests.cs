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
        var ps = team.Roster.Take(4).ToList();
        (ps[0].CurrentAbility, ps[0].PotentialAbility) = (168, 186);
        (ps[1].CurrentAbility, ps[1].PotentialAbility) = (142, 158);
        (ps[2].CurrentAbility, ps[2].PotentialAbility) = (121, 139);
        (ps[3].CurrentAbility, ps[3].PotentialAbility) = (94, 104);

        var save = Path.Combine(dir, "mock.hwsave");
        Directory.CreateDirectory(Portraits.FolderFor(save));
        // A stand-in face (the face pack lives on Danny's PC): the drawn avatar, rendered into a real 2K portrait for the first two.
        foreach (var p in ps.Take(2))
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
            var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 16, Margin = new Thickness(16) };
            foreach (var p in ps) row.Children.Add(new PlayerCard { Player = p, Team = team, Width = 240, Height = 360 });
            var small = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 10, Margin = new Thickness(16, 0) };
            foreach (var p in ps) small.Children.Add(new PlayerCard { Player = p, Team = team, Compact = true, Width = 130, Height = 195 });
            var window = new Window { Content = new StackPanel { Children = { row, small } }, Width = 1056, Height = 620, Background = new SolidColorBrush(Color.Parse("#0D1117")) };
            window.Show(); window.UpdateLayout(); window.CaptureRenderedFrame(); window.UpdateLayout();
            using var frame = window.CaptureRenderedFrame()!;
            frame.Save(Path.Combine(dir, "card-mock.png"));
            window.Close();
        }
        finally { Portraits.UseSave(null); }
    }
}
