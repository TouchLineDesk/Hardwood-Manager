using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 599: on Recruiting the man you pick, and what you can do with him, are in sight wherever he is in the list.</summary>
[Collection(SharedUiState.Name)]
public class Run599RecruitFirstTests
{
    [AvaloniaTheory]
    [InlineData(1480, 900, 1.0, true)]
    [InlineData(1280, 800, 1.0, true)]
    [InlineData(1280, 800, 1.3, true)]
    [InlineData(1280, 800, 1.3, false)]
    [InlineData(1100, 700, 1.0, false)]
    public void The_offer_and_the_call_are_in_sight_after_any_pick(double width, double height, double scale, bool assistantOpen)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, SoundOn = false });
        MainWindow? win = null;
        try
        {
            int id = RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim).World.College!.Programs.First(p => p.FullName.StartsWith("Oakland")).Id;
            var s = GameSession.NewGame(2026, id, null, assistantRuns: true);
            var vm = new MainViewModel(); win = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; win.Show();
            void Settle() { for (int i = 0; i < 6; i++) { Dispatcher.UIThread.RunJobs(); win.UpdateLayout(); } }
            vm.AttachSession(s); win.ApplyScale(scale); win.Width = width; win.Height = height; Settle();
            vm.Navigate("Recruiting"); Settle(); vm.Guide.Collapsed = !assistantOpen; Settle(); Assert.Equal(assistantOpen, vm.Guide.Expanded);
            var page = win.GetVisualDescendants().OfType<RecruitingView>().Single(v => v.IsEffectivelyVisible); var rp = (RecruitingViewModel)vm.CurrentPage!;
            T Part<T>(string n) where T : Control => page.GetVisualDescendants().OfType<T>().First(c => c.Name == n);
            var scroll = Part<ScrollViewer>("RecruitScroll"); var list = Part<ScrollViewer>("RecruitList");
            Assert.Equal(scale > 1 && assistantOpen, page.Stacked);
            // Wholly inside what the page shows now.
            void InSight(Control c)
            {
                double top = c.TranslatePoint(default, scroll)!.Value.Y;
                Assert.True(top >= -1 && top + c.Bounds.Height <= scroll.Viewport.Height + 1, $"{c.Name ?? c.DataContext?.ToString()}: {top:0} to {top + c.Bounds.Height:0} of {scroll.Viewport.Height:0}");
            }
            Button Action(string label) => Part<ItemsControl>("RecruitButtons").GetVisualDescendants().OfType<Button>().First(b => b.DataContext is RecruitActionButton a && a.Label == label);

            Assert.True(rp.Board.Count > 30);   // "Best fits" on day one
            Assert.Equal(0, scroll.Offset.Y);   // opening the page moves nothing
            if (height == 900) { InSight(Action("Offer a scholarship")); InSight(Action("Call him")); }
            Assert.Contains("once he has your offer", Part<TextBlock>("RecruitReply").Text);

            // A name far down the list: it scrolls by itself, and the man opens in sight.
            var far = rp.Board[30]; list.Offset = new Vector(0, 30 * list.Extent.Height / rp.Board.Count); Settle();
            double at = list.Offset.Y; Assert.True(at > 500);
            far.Pick.Execute(null); Settle();
            Assert.Equal(far.Player, rp.Picked); Assert.Equal(at, list.Offset.Y, 1.0);   // the list stays where he was found
            InSight(Part<Control>("RecruitName")); InSight(Action("Offer a scholarship")); InSight(Action("Call him"));

            // And from further down his page.
            scroll.Offset = new Vector(0, 600); Settle(); rp.Board[31].Pick.Execute(null); Settle();
            InSight(Part<Control>("RecruitName")); InSight(Action("Offer a scholarship")); InSight(Action("Call him"));
            far = rp.Board[30]; far.Pick.Execute(null); Settle();

            // The answer takes the hint's place over the buttons.
            rp.Actions.First(a => a.Label == "Call him").Go.Execute(null); Settle();
            Assert.Contains("You called", Part<TextBlock>("RecruitReply").Text); InSight(Part<TextBlock>("RecruitReply"));
            Assert.Equal(at, list.Offset.Y, 1.0);
            rp.Actions.First(a => a.Label == "Offer a scholarship").Go.Execute(null); Settle();
            InSight(Action("Offered ✓")); Assert.Contains("You offered", rp.Answer);
            vm.Navigate("Home"); Settle(); vm.Navigate("Recruiting"); Settle(); Assert.DoesNotContain("You offered", rp.Answer);   // another visit: that was said
            page = win.GetVisualDescendants().OfType<RecruitingView>().Single(v => v.IsEffectivelyVisible); scroll = Part<ScrollViewer>("RecruitScroll"); list = Part<ScrollViewer>("RecruitList");
            Assert.Equal("My board", rp.View); rp.Filters.First(f => f.Label == "Best fits").Go.Execute(null); Settle(); list.Offset = new Vector(0, 900); Settle();
            rp.Board[29].Pick.Execute(null); Settle(); far = rp.Board.First(r => r.Player == far.Player); far.Pick.Execute(null); Settle();
            Assert.Contains("He has your offer", Part<TextBlock>("RecruitReply").Text);

            // Another list starts at its top.
            rp.Filters.First(f => f.Label == "My board").Go.Execute(null); Settle();
            Assert.Equal(0, list.Offset.Y); Assert.Contains(rp.Board, r => r.Player == far.Player);
        }
        finally { win?.Close(); AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings); }
    }
}
