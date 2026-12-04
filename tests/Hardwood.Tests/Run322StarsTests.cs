using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Hardwood.Core.Engine;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 322 (H368): on day one at Florida and Clemson the hunter saw "Ride Holmes" / "Ride Greer" at five stars beside an
/// assistant's pick at ★★★½. The cards were ★★☆☆☆: the hollow star read as a filled one at card size, in one colour. The
/// filled stars now take the card's colour and the hollow ones are dimmed; each card shows its points (the number the GAME
/// PLAN box compares), the pick's are the highest, and a card's tooltip says what the pick rates.
/// </summary>
[Collection("SharedUiState")]
public class Run322StarsTests
{
    private readonly ITestOutputHelper _out;
    public Run322StarsTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void A_card_that_wins_the_matchup_but_rates_lower_says_which_side_it_loses()
    {
        TacticSetup Card(string key, double fit, double edge, bool pick) => new(key, key, "", Hardwood.Core.Model.OffensiveSystem.Motion,
            Hardwood.Core.Model.DefensiveScheme.Zone23, 99, 50, 50, 50, 50, fit, fit, edge, pick);
        var pick = Card("plan", 0.60, 0.12, true);
        Assert.Contains("your players suit it less", SetupCard.RatingLine(Card("a", 0.50, 0.06, false), pick));
        // Review (run 322): a better-fitting card that rates lower because the pick's matchup is bigger must not say "suit it less".
        var better = SetupCard.RatingLine(Card("b", 0.70, 0.06, false), pick);
        Assert.DoesNotContain("suit it less", better);
        Assert.Contains("the pick wins it by more", better);
        Assert.Contains("The best of these cards", SetupCard.RatingLine(pick, null));
    }

    [Fact]
    public void Stars_split_into_filled_and_hollow()
    {
        foreach (var v in new[] { 0.0, 0.4, 1.93, 2.5, 3.31, 4.75, 5.0, 6.0 })
        {
            var t = TacticsViewModel.StarText(v);
            var on = TacticsViewModel.StarsOn(t); var off = TacticsViewModel.StarsOff(t);
            Assert.Equal(t, on + off);
            Assert.DoesNotContain('☆', on);
            Assert.True(off.All(c => c == '☆'), off);
        }
        Assert.Equal("★★", TacticsViewModel.StarsOn(TacticsViewModel.StarText(1.93)));
        Assert.Equal("★★★½", TacticsViewModel.StarsOn(TacticsViewModel.StarText(3.31)));
    }

    private static double Filled(string on) => on.Count(c => c == '★') + (on.Contains('½') ? 0.5 : 0);

    [AvaloniaFact]
    public void The_pick_has_the_most_filled_stars_and_points_and_hollow_stars_are_dimmed()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        var problems = new List<string>();
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var w = window;
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            var muted = ((ISolidColorBrush)Avalonia.Application.Current!.FindResource("HwMutedBrush")!).Color;

            foreach (var (school, seed) in new[] { ("Clemson", 2026UL), ("Florida Gators", 2026UL), ("North Carolina", 31UL) })
            {
                var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
                int id = world.College!.Programs.First(t => t.FullName.StartsWith(school)).Id;
                var s = GameSession.NewGame(seed, id, null);
                vm.AttachSession(s);
                Settle();
                vm.Navigate("Tactics"); ((TacticsViewModel)vm.CurrentPage!).SelectedTab = TacticsViewModel.RolesTab; Settle();   // TX1: run 306's page is the Roles & plans tab
                var t = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
                var pick = t.Setups.Single(c => c.Recommended);
                _out.WriteLine($"{school}: " + string.Join(" | ", t.Setups.Select(c => $"{c.Title} {c.StarsOn}{c.StarsOff} {c.PointsText}{(c.Recommended ? " PICK" : "")}{(c.HasEdge ? " " + c.EdgeText : "")}")));
                foreach (var c in t.Setups)
                {
                    Assert.True(c.Points <= pick.Points, $"{school}: {c.Title} {c.Points} above the pick's {pick.Points}");
                    Assert.True(Filled(c.StarsOn) <= Filled(pick.StarsOn), $"{school}: {c.Title} {c.StarsOn} above the pick's {pick.StarsOn}");
                    if (c.Recommended) Assert.Contains("assistant's pick", c.Tip);
                    else if (c.Points == pick.Points) Assert.Contains("Level with the assistant's pick", c.Tip);
                    else Assert.Contains($"rates {pick.Points}.", c.Tip);
                    Assert.Contains($"Rates {c.Points}", c.Tip);
                }
                // A card that wins the matchup but rates below the pick says why in its tooltip.
                foreach (var c in t.Setups.Where(c => !c.Recommended && c.Setup.Edge >= MatchupRead.PlanNotable && c.Points < pick.Points))
                    Assert.Contains("It wins the matchup", c.Tip);

                // On screen: every card's and role row's hollow stars are drawn in the muted colour, the filled ones not.
                var cardBlocks = w.GetVisualDescendants().OfType<TextBlock>().Where(b => b.Name == "SetupStars").ToList();
                Assert.Equal(t.Setups.Select(c => c.StarsOn + "|" + c.StarsOff),
                    cardBlocks.Select(b => string.Join("|", b.Inlines!.OfType<Run>().Select(r => r.Text))));
                var roleBlocks = w.GetVisualDescendants().OfType<TextBlock>().Where(b => b.Name == "RoleFitStars").ToList();
                Assert.Equal(t.RoleRows.Count, roleBlocks.Count);
                Assert.Equal(t.RoleRows.Select(r => r.FitStarsOn + "|" + r.FitStarsOff),
                    roleBlocks.Select(b => string.Join("|", b.Inlines!.OfType<Run>().Select(r => r.Text))));
                var blocks = cardBlocks.Concat(roleBlocks).ToList();
                foreach (var b in blocks)
                {
                    var runs = b.Inlines!.OfType<Run>().ToList();
                    Assert.Equal(2, runs.Count);
                    var on = (ISolidColorBrush?)runs[0].Foreground; var off = (ISolidColorBrush?)runs[1].Foreground;
                    Assert.Equal(muted, off!.Color);
                    if (!string.IsNullOrEmpty(runs[0].Text)) Assert.NotEqual(muted, on!.Color);
                }
                var points = w.GetVisualDescendants().OfType<TextBlock>().Where(b => b.Name == "SetupPoints").Select(b => b.Text).ToList();
                Assert.Equal(t.Setups.Select(c => c.PointsText), points);

                foreach (var x in LayoutCheck.Scan(w)) problems.Add($"{school} 1480 | {x}");
                Snap(w, $"run322-stars-{school.Replace(' ', '-')}-1480");
                w.Width = 1280; w.Height = 800; w.ApplyScale(1.3); Settle();
                foreach (var x in LayoutCheck.Scan(w)) problems.Add($"{school} 1280 at 130% | {x}");
                Snap(w, $"run322-stars-{school.Replace(' ', '-')}-1280-130");
                w.ApplyScale(1.0); w.Width = 1480; w.Height = 900; Settle();
            }
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
        foreach (var x in problems) _out.WriteLine(x);
        Assert.Empty(problems);
    }

    private static void Snap(MainWindow w, string name)
    {
        var dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        Directory.CreateDirectory(dir);
        using (w.CaptureRenderedFrame()) { }
        using var frame = w.CaptureRenderedFrame();
        frame?.Save(Path.Combine(dir, $"{name}.png"));
    }
}
