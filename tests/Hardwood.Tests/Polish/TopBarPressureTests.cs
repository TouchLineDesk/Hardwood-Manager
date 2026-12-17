using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// H396 (seen 3×): at 1280 px and 130% with the assistant open, Wake Forest's bar dropped the date, Week, Next and Continue to a
/// second row once the AD's mood read "Under pressure" beside "Answer 1 first" (left 375 + right 584 of 957). At big text the
/// mood is one word ("Pressure"); the tooltip keeps "AD confidence: Under pressure".
/// </summary>
[Collection(SharedUiState.Name)]
public class TopBarPressureTests
{
    private readonly ITestOutputHelper _out;
    public TopBarPressureTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void The_short_mood_is_one_word()
    {
        Assert.Equal("Pressure", MainViewModel.ShortMood("Under pressure"));
        Assert.Equal("Stable", MainViewModel.ShortMood("Stable"));
        Assert.Equal("Critical", MainViewModel.ShortMood("Critical"));
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void H396_the_bar_keeps_one_row_under_pressure_at_1280_and_130_with_the_assistant_open()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        try
        {
            var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
            var s = GameSession.NewGame(2026, world.College!.Programs.First(t => t.City == "Wake Forest").Id, null);
            var vm = new MainViewModel();
            var window = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
            window.Show();
            vm.AttachSession(s);
            vm.Guide.On = true;
            window.ApplyScale(1.3);
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
            // The AD's confidence is held at 40 ("Under pressure"); the days a question waits ("Answer 1 first") are the widest.
            int pressured = 0;
            for (int day = 0; day < 150 && pressured < 3; day++)
            {
                s.AdvanceDay();
                s.Job.Confidence = 40;
                s.Job.HiredSeason = s.Job.Current!.Season - 1;   // H631 (run 462): a coach with a season here (a new hire reads "New")
                vm.AfterTick();
                if (!vm.ContinueShort.StartsWith("Answer") && day % 10 != 0) continue;
                if (vm.ContinueShort.StartsWith("Answer")) pressured++;
                Settle();
                var (l, r, bar) = window.TopBarWidths;
                _out.WriteLine($"{s.Today:MMM d}: {vm.JobShort} / {vm.ContinueShort}; left {l:0} + right {r:0} of {bar:0}; stacked {window.TopBarStacked}");
                Assert.False(window.TopBarStacked, $"{s.Today:MMM d}: left {l:0} + right {r:0} of {bar:0}");
            }
            Assert.True(pressured > 0, "no question waited: pick another seed");
            Assert.Equal("Pressure", vm.JobShort);
            Assert.Contains("Under pressure", vm.JobTip);
            window.Close();
        }
        finally { AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
}
