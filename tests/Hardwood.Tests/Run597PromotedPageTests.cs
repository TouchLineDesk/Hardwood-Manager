using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 597, H804 (review of #729): the summer page of a club going up into the NBA says when its free agents will talk, before and after free agency opens.</summary>
[Collection(SharedUiState.Name)]   // it swaps AppSettings, app-wide state
public class Run597PromotedPageTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_offseason_page_of_a_promoted_club_waits_for_the_nbas_free_agency_and_then_shops()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        string? dir = Environment.GetEnvironmentVariable("HW_SHOTS") is { Length: > 0 } d ? d : null;
        MainWindow? window = null;
        try
        {
            var s = Run597PromotedMarketTests.Promoted();
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 2; i++) { window!.UpdateLayout(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); } window!.UpdateLayout(); }
            void Look(string name)
            {
                foreach (var (w, h, scale) in new[] { (1480, 900, 1.0), (1280, 800, 1.3) })
                {
                    window!.Width = w; window.Height = h; window.ApplyScale(scale); Settle();
                    var cut = LayoutCheck.Scan(window);
                    Assert.True(cut.Count == 0, name + "\n" + string.Join("\n", cut));
                    if (dir != null) { window.CaptureRenderedFrame()?.Dispose(); Settle(); using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run597-{name}-{w}-{scale * 100:0}.png")); }
                }
            }
            string Words() => string.Join("\n", window!.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? t.Inlines?.Text));
            vm.Navigate("Offseason"); Settle();
            var off = Assert.IsType<OffseasonViewModel>(vm.CurrentPage);
            Assert.Contains("its free agents will talk to you once free agency opens", off.Instructions);
            Assert.DoesNotContain("wait for its offers", Words());
            Look("before");

            Run597PromotedMarketTests.ToFreeAgency(s); vm.AfterTick(); vm.Navigate("Offseason"); Settle();
            off = Assert.IsType<OffseasonViewModel>(vm.CurrentPage);
            Assert.Contains("make offers to free agents", off.Instructions);
            Assert.DoesNotContain("Waits for", Words());
            Look("open");
        }
        finally { window?.Close(); AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings); }
    }
}
