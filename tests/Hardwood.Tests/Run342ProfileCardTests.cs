using System.IO.Compression;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 342 (queue item 1, Danny's `danny-build-the-mockups-first-dec5`): the shared pieces. Every player name is a gold
/// link that opens the profile card over the page; CA / PA are tier-coloured numbers whose tooltip names the tiers; every
/// 1–20 rating uses the five rating tiers; a greyed action's tooltip is its reason.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run342ProfileCardTests
{
    private readonly ITestOutputHelper _out;
    public Run342ProfileCardTests(ITestOutputHelper output) => _out = output;

    [Theory]
    [InlineData(20, RatingTiers.Tier.Elite)]
    [InlineData(17, RatingTiers.Tier.Elite)]
    [InlineData(16, RatingTiers.Tier.Good)]
    [InlineData(14, RatingTiers.Tier.Good)]
    [InlineData(13, RatingTiers.Tier.Average)]
    [InlineData(10, RatingTiers.Tier.Average)]
    [InlineData(9, RatingTiers.Tier.Weak)]
    [InlineData(7, RatingTiers.Tier.Weak)]
    [InlineData(6, RatingTiers.Tier.Poor)]
    [InlineData(1, RatingTiers.Tier.Poor)]
    public void Ratings_fall_in_Dannys_five_tiers(int value, RatingTiers.Tier tier)
    {
        Assert.Equal(tier, RatingTiers.Of(value));
        // Only the extremes are filled.
        bool filled = tier is RatingTiers.Tier.Elite or RatingTiers.Tier.Weak or RatingTiers.Tier.Poor;
        Assert.Equal(filled, RatingTiers.Fill(value) != "#00000000");
    }

    [Fact]
    public void Ability_badge_tooltip_names_the_tiers()
    {
        Assert.Equal("Now: Gold (118) · could reach: Diamond (160) · ability out of 200", AbilityBadge.TierTip("118", "160"));
        Assert.Equal("Now: Gold (95-110) · could reach: Gold (120) · ability out of 200", AbilityBadge.TierTip("95-110", "120"));   // a range is coloured by its high end, as the badge is
        Assert.Equal("", AbilityBadge.TierTip(null, null));
        // The page's note stays, with the tiers under it (review, run 342).
        Assert.Equal("As your scouts see them\nNow: Gold (118) · could reach: Diamond (160) · ability out of 200", AbilityBadge.TipFor("As your scouts see them", "118", "160"));
        Assert.Null(AbilityBadge.TipFor(null, null, null));
    }

    [AvaloniaFact]
    public void A_name_opens_the_card_over_the_page_in_a_college_career()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run342-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "career.hwsave");
        using (var src = new GZipStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "SaveFixtures", CollegeSaveCompatibilityTests.LaunchFixtureName)), CompressionMode.Decompress))
        using (var dst = File.Create(path)) src.CopyTo(dst);
        Run(window =>
        {
            var vm = (MainViewModel)window.DataContext!;
            vm.AttachSession(GameSession.Load(path));
            Settle(window);
            vm.Navigate("Roster"); Settle(window);
            var roster = Assert.IsType<RosterViewModel>(vm.CurrentPage);
            roster.CardView = false; Settle(window);
            var link = window.GetVisualDescendants().OfType<PlayerLink>().FirstOrDefault(l => l.IsEffectivelyVisible && l.Player != null);
            Assert.NotNull(link);
            Assert.Contains(PlayerLink.Gold, new[] { link!.Foreground });
            Click(link);
            Settle(window);
            Assert.Same(roster, vm.CurrentPage);   // your place is kept
            var card = Assert.IsType<PlayerCardViewModel>(vm.PlayerCard);
            Assert.Same(link.Player, card.Player);
            CheckCard(vm.Session!, card);
            Shots(window, "college");

            // Back closes it; "Open his full profile" goes on to the Player page.
            card.BackCommand.Execute(null); Settle(window);
            Assert.Null(vm.PlayerCard);
            vm.ShowPlayerCard(link.Player!); Settle(window);
            vm.PlayerCard!.OpenFullCommand.Execute(null); Settle(window);
            Assert.Null(vm.PlayerCard);
            Assert.Same(link.Player, Assert.IsType<PlayerViewModel>(vm.CurrentPage).Player);
        });
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(dir, true); } catch (IOException) { }
    }

    [AvaloniaFact]
    public void Box_scores_and_leaders_link_their_names_in_a_pro_career()
    {
        Run(window =>
        {
            var vm = (MainViewModel)window.DataContext!;
            var start = (StartViewModel)vm.CurrentPage!;
            start.SeedText = "2026";
            start.SelectedTeam = start.Teams.First(t => t.Team.Abbreviation == "BOS");
            start.NewGame();
            var s = vm.Session!;
            vm.LiveGames = false;
            while (!s.MyGames().Any(g => g.Played && g.Result != null) && s.Today < new DateOnly(2026, 12, 1))
                s.AdvanceDay();
            vm.AfterTick();
            vm.Navigate("League Leaders"); Settle(window);
            Assert.Contains(window.GetVisualDescendants().OfType<PlayerLink>(), l => l.IsEffectivelyVisible && l.Player != null);
            var game = s.MyGames().First(g => g.Played && g.Result != null);
            vm.ShowBoxScore(game.Result!); Settle(window);
            var links = window.GetVisualDescendants().OfType<PlayerLink>().Where(l => l.IsEffectivelyVisible && l.Player != null).ToList();
            Assert.NotEmpty(links);
            Click(links[0]); Settle(window);
            Assert.IsType<BoxScoreViewModel>(vm.CurrentPage);
            CheckCard(s, Assert.IsType<PlayerCardViewModel>(vm.PlayerCard));
            Shots(window, "pro");
            // Changing page closes the card.
            vm.Navigate("Home"); Settle(window);
            Assert.Null(vm.PlayerCard);
        });
    }

    [AvaloniaFact]
    public void A_greyed_button_shows_its_reason_and_its_own_tip_otherwise()
    {
        var b = new Button { Content = "Draft" };
        var w = new Window { Content = b };
        w.Show();
        Greyed.SetTip(b, "Pick him");
        Greyed.SetReason(b, "Your turn comes in the lottery's order");
        Assert.Equal("Pick him", ToolTip.GetTip(b));
        b.IsEnabled = false;
        Assert.Equal("Your turn comes in the lottery's order", ToolTip.GetTip(b));
        Assert.True(ToolTip.GetShowOnDisabled(b));
        b.IsEnabled = true;
        Assert.Equal("Pick him", ToolTip.GetTip(b));
        w.Close();
    }

    private void CheckCard(GameSession s, PlayerCardViewModel card)
    {
        var p = card.Player;
        _out.WriteLine($"{card.Name} | {card.Sub} | {card.Contract} | {card.Ca} / {card.Pa} | {card.TiersLine}");
        foreach (var f in card.Facts) _out.WriteLine($"  {f.Key}: {f.Value}");
        _out.WriteLine($"  {card.StaffNote}");
        Assert.Equal(4, card.Facts.Count);
        Assert.Equal(new[] { "PERSONALITY", "MORALE", "FITS YOU?" }, card.Facts.Skip(1).Select(f => f.Key));
        Assert.Equal(5, card.Groups.Count);
        Assert.Equal(AttrInfo.Count, card.Groups.Sum(g => g.Attrs.Count));
        Assert.All(card.Groups.SelectMany(g => g.Attrs), a => Assert.InRange(a.Value, 1, 20));
        // CA / PA as tier-coloured numbers, never stars.
        int ca = AbilityBadge.HighOf(card.Ca)!.Value, pa = AbilityBadge.HighOf(card.Pa)!.Value;
        Assert.Equal(PortraitTiers.CaInk(ca), card.CaInk);
        Assert.Equal(PortraitTiers.PaInk(pa), card.PaInk);
        Assert.Equal($"{PortraitTiers.Body(ca).Name.ToUpperInvariant()} NOW · {PortraitTiers.Badge(pa).Name.ToUpperInvariant()} CEILING", card.TiersLine);
        Assert.DoesNotContain('★', card.Sub + card.TiersLine + string.Concat(card.Facts.Select(f => f.Value)));
        Assert.StartsWith(p.Name, card.Name);
    }

    private static void Click(Button b) =>
        typeof(Button).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(b, null);

    private void Shots(MainWindow window, string tag)
    {
        var problems = new List<string>();
        var host = window.FindControl<PlayerCardView>("PlayerCardHost")!;
        foreach (var (width, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
        {
            window.Width = width; window.ApplyScale(scale); Settle(window);
            Assert.True(host.IsEffectivelyVisible);
            // The card fits the window and its buttons are on screen.
            var open = host.FindControl<Button>("OpenFull")!;
            var bottom = open.TranslatePoint(new Point(0, open.Bounds.Height), window);
            var top = host.TranslatePoint(new Point(0, 0), window);
            Assert.True(top is { } t && t.Y >= 0, $"{width}/{scale}: the card starts at {top}");
            var layer = window.FindControl<Border>("PlayerCardLayer")!;
            _out.WriteLine($"{tag} {width}/{scale}: card {host.Bounds.Width:0}x{host.Bounds.Height:0} at {top}, Open button bottom {bottom}, layer {layer.Bounds}, window {window.Bounds}");
            Assert.True(bottom is { } b && b.Y <= window.Bounds.Height + 1, $"{width}/{scale}: the card's buttons end at {bottom}, below the window");
            if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } dir)
            {
                Directory.CreateDirectory(dir);
                using var frame = window.CaptureRenderedFrame();
                frame?.Save(Path.Combine(dir, $"run342-card-{tag}-{width}-{scale * 100:0}.png"));
            }
            foreach (var pr in LayoutCheck.Scan(window).Where(x => x.Kind is not ("overlaps" or "on a chart") && IsInCard(host, x))) problems.Add($"{width}px {scale:P0} | {pr}");
        }
        window.ApplyScale(1.0); window.Width = 1480; Settle(window);
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    /// <summary>A layout problem inside the card (its text is one of the card's own text blocks).</summary>
    private static bool IsInCard(PlayerCardView host, LayoutCheck.Problem p) =>
        host.GetVisualDescendants().OfType<TextBlock>().Any(t => !string.IsNullOrEmpty(t.Text) && t.Text == p.Text);

    private static void Run(Action<MainWindow> body)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            body(window);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        }
    }

    private static void Settle(MainWindow window)
    {
        for (int i = 0; i < 4; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }
}
