using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.VisualTree;
using Hardwood.Core.Portraits;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// Run 302, Danny's note `danny-playtest-dec3-v0287` (E): "ca and pa on the player cards should reside in one spot not two
/// panels. the ca number should be colored the current tier the player is followed by a divider / and the pa number should be
/// colored the tier the player could achieve at highest potential so something could look like this 82 / 150."
/// </summary>
[Collection(SharedUiState.Name)]
public class Run302AbilityBadgeTests
{
    private static readonly Color Panel = Color.Parse("#161B22");

    [Fact]
    public void Every_tier_ink_reads_on_the_panel_and_no_two_tiers_share_one()
    {
        var tiers = PortraitTiers.Bands.ToList();   // Danny, Dec 3: NBA 2K's eleven tiers, one ladder
        var inks = tiers.Select(t => PortraitTiers.NumberInk(t)).ToList();
        Assert.Equal(inks.Count, inks.Distinct().Count());
        foreach (var t in tiers)
        {
            double c = ThemeService.Contrast(Color.Parse(PortraitTiers.NumberInk(t)), Panel);
            Assert.True(c >= 4.5, $"{t.Name}: {c:F2}:1 on the panel");
        }
        // Danny's example: 82 / 150 is a Bronze CA and an Amethyst PA; 160 is Diamond, 185 Dark Matter.
        Assert.Equal(PortraitTiers.NumberInk(PortraitTiers.For(82)), PortraitTiers.CaInk(82));
        Assert.Equal("Bronze", PortraitTiers.Body(82).Name);
        Assert.Equal(PortraitTiers.NumberInk(PortraitTiers.For(150)), PortraitTiers.PaInk(150));
        Assert.Equal("Amethyst", PortraitTiers.Badge(150).Name);
        Assert.Equal(PortraitTiers.NumberInk(PortraitTiers.Diamond), PortraitTiers.PaInk(160));
        Assert.Equal("Dark Matter", PortraitTiers.Badge(185).Name);
        Assert.Equal(new[] { "Bronze", "Silver", "Gold", "Emerald", "Sapphire", "Ruby", "Amethyst", "Diamond", "Pink Diamond", "Galaxy Opal", "Dark Matter" },
            PortraitTiers.Bands.Select(t => t.Name));
        // The ladder covers 1-200 with no gap.
        for (int i = 1; i < PortraitTiers.Bands.Count; i++) Assert.Equal(PortraitTiers.Bands[i - 1].Hi + 1, PortraitTiers.Bands[i].Lo);
    }

    [Fact]
    public void A_range_is_coloured_by_its_high_end()
    {
        Assert.Equal(82, AbilityBadge.HighOf("82"));
        Assert.Equal(93, AbilityBadge.HighOf("75-93"));
        Assert.Null(AbilityBadge.HighOf("-"));
        Assert.Null(AbilityBadge.HighOf(null));
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_badge_draws_82_slash_150_in_two_tier_colours()
    {
        var badge = new AbilityBadge { Ca = "82", Pa = "150", FontSize = 48, ShowLabel = false, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
        var window = new Window { Content = badge, Width = 400, Height = 120, Background = new SolidColorBrush(Panel) };
        window.Show(); window.UpdateLayout();
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        var b = badge.Bounds;
        var ca = Color.Parse(PortraitTiers.CaInk(82)); var pa = Color.Parse(PortraitTiers.PaInk(150));
        var left = new Rect(b.X, b.Y, b.Width * 0.3, b.Height); var right = new Rect(b.X + b.Width * 0.55, b.Y, b.Width * 0.45, b.Height);
        Assert.True(Count(frame!, left, ca) > 30, "the CA number is in its tier's colour");
        Assert.True(Count(frame!, right, pa) > 30, "the PA number is in its tier's colour");
        Assert.True(Count(frame!, left, pa) < 3, "the PA colour stays on the PA number");
        window.Close();
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_collector_card_has_one_badge_in_both_colours()
    {
        var s = GameSession.NewGame(31, 5, null);
        var team = s.HumanTeam;
        var p = team.Roster.Where(x => PortraitTiers.Body(x.CurrentAbility).Name != PortraitTiers.Badge(x.PotentialAbility).Name)
            .OrderBy(x => x.CurrentAbility).First();
        var card = new PlayerCard { Player = p, Team = team, Width = 236, Height = 344 };
        var window = new Window { Content = card, Width = 260, Height = 360, Background = Brushes.Black };
        window.Show(); window.UpdateLayout();
        using var frame = window.CaptureRenderedFrame();
        var o = card.Bounds;
        var (ca, pa) = PlayerCard.Numbers(p, 1.0);
        var (bw, size) = PlayerCard.BadgeLayout(ca.ToString(), pa.ToString(), card.Bounds.Width - 10, small: false);
        var badge = new Rect(o.X + 12, o.Y + 12, bw, size * 1.4);
        Assert.True(Count(frame!, badge, Color.Parse(PortraitTiers.CaInk(ca.High))) > 10, $"CA {ca} in its tier colour");
        Assert.True(Count(frame!, badge, Color.Parse(PortraitTiers.PaInk(pa.High))) > 10, $"PA {pa} in its tier colour");
        // The frame is the CA's tier colour too (run 302's review): one tier scheme on the whole card.
        Assert.Equal(PortraitTiers.CaInk(ca.High), CollectorCard.FrameColor(ca.High));
        window.Close();
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Summer_and_market_cards_show_one_CA_PA_badge_that_matches_the_table()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        var dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR");
        MainWindow? window = null;
        try
        {
            var s = GameSession.NewGame(31, 5, null);
            // A waived player puts one card in the free-agent pool (none exist on Oct 14).
            Assert.Null(s.Waive(s.HumanTeam.Roster.OrderBy(x => x.CurrentAbility).First()));
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
            window.Show();
            vm.AttachSession(s);
            var w = window;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }

            vm.Navigate("Transactions"); Settle();
            var tx = (TransactionsViewModel)vm.CurrentPage!;
            tx.Tab = 0; tx.MarketView = "Cards"; Settle();
            var badges = w.GetVisualDescendants().OfType<AbilityBadge>().Where(x => x.IsEffectivelyVisible && x.DataContext is MarketRow).ToList();
            Assert.NotEmpty(badges);
            foreach (var bd in badges)
            {
                var row = (MarketRow)bd.DataContext!;
                Assert.Equal(row.CA, bd.Ca);
                Assert.Equal(row.PA, bd.Pa);
                Assert.DoesNotContain("PA", row.CardLine);
                Assert.True(bd.Bounds.Width > 20 && bd.Bounds.Height > 15, "the badge has room");
            }
            if (!string.IsNullOrEmpty(dir)) Shot(w, Path.Combine(dir, "run302-market-cards.png"));

            tx.Tab = 3; tx.FaView = "Cards"; Settle();
            var fa = w.GetVisualDescendants().OfType<AbilityBadge>().Where(x => x.IsEffectivelyVisible && x.DataContext is FreeAgentRow).ToList();
            Assert.NotEmpty(fa);
            foreach (var bd in fa)
            {
                var row = (FreeAgentRow)bd.DataContext!;
                Assert.Equal(row.CA, bd.Ca); Assert.Equal(row.PA, bd.Pa);
                Assert.DoesNotContain("PA", row.CardLine);
            }
            if (!string.IsNullOrEmpty(dir)) Shot(w, Path.Combine(dir, "run302-free-agent-cards.png"));

            vm.Navigate("Roster"); Settle();
            if (!string.IsNullOrEmpty(dir)) Shot(w, Path.Combine(dir, "run302-roster-cards.png"));
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }

    private static void Shot(Window w, string path) { using var f = w.CaptureRenderedFrame(); f?.Save(path); }

    private static double Dist(Color a, Color b) => Math.Sqrt(Math.Pow(a.R - b.R, 2) + Math.Pow(a.G - b.G, 2) + Math.Pow(a.B - b.B, 2));

    /// <summary>Pixels in <paramref name="r"/> within a small distance of <paramref name="c"/> (Rgba8888, headless Skia).</summary>
    private static int Count(Avalonia.Media.Imaging.Bitmap bmp, Rect r, Color c)
    {
        int x0 = Math.Max(0, (int)r.X), y0 = Math.Max(0, (int)r.Y);
        int x1 = Math.Min(bmp.PixelSize.Width, (int)r.Right), y1 = Math.Min(bmp.PixelSize.Height, (int)r.Bottom);
        if (x1 <= x0 || y1 <= y0) return 0;
        int wd = x1 - x0, ht = y1 - y0;
        var buf = new byte[wd * ht * 4];
        var mem = System.Runtime.InteropServices.Marshal.AllocHGlobal(buf.Length);
        try { bmp.CopyPixels(new PixelRect(x0, y0, wd, ht), mem, buf.Length, wd * 4); System.Runtime.InteropServices.Marshal.Copy(mem, buf, 0, buf.Length); }
        finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(mem); }
        int n = 0;
        for (int i = 0; i < buf.Length; i += 4)
            if (Dist(Color.FromRgb(buf[i], buf[i + 1], buf[i + 2]), c) < 28) n++;
        return n;
    }
}
