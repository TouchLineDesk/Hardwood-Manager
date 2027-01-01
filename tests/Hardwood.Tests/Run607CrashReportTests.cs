using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Diagnostics;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Xunit;

namespace Hardwood.Tests;

/// <summary>S2 (run 607): a crash leaves a report beside the saves, and the next start screen offers it once.</summary>
[Collection(SharedUiState.Name)]
public class Run607CrashReportTests
{
    private static readonly DateTime At = new(2027, 1, 1, 15, 52, 18);
    private static Exception Thrown(string message) { try { throw new InvalidOperationException(message); } catch (Exception e) { return e; } }

    [AvaloniaFact]
    public void The_report_says_where_the_game_was_and_what_went_wrong()
    {
        using var d = new Run369StartSettingsTests.Desk();
        var vm = d.Open();
        var early = CrashReport.Text(Thrown("no window"), null, At);
        Assert.Contains("the window wasn't open yet", early);
        Assert.Contains("Career:       none open", CrashReport.Text(Thrown("x"), vm, At));

        var save = Path.Combine(d.Dir, "career.hwsave");
        vm.AttachSession(GameSession.NewGame(607, 1, save)); d.Settle();
        vm.Navigate("Tactics"); d.Settle();
        string logWas = Log.FilePath;
        try
        {
            Log.FilePath = Path.Combine(d.Dir, "hardwood.log");
            File.WriteAllLines(Log.FilePath, Enumerable.Range(1, 40).Select(i => $"caught {i:00}"));
            var path = CrashReport.WriteTo(d.Dir, Thrown("the ball left the building"), vm, At);
            Assert.Equal("crash-2027-01-01-155218.txt", Path.GetFileName(path));
            var text = File.ReadAllText(path!);
            var s = vm.Session!;
            foreach (var part in new[] { StartViewModel.VersionNumber, "Jan 1, 2027, 3:52:18 PM", "(TacticsViewModel)", s.HumanTeam.FullName, s.Today.Year.ToString(), "Seed:         607", save,
                         "InvalidOperationException: the ball left the building", nameof(Thrown), "caught 40" })
                Assert.Contains(part, text);
            Assert.DoesNotContain("caught 10", text);   // only the last few
            Assert.DoesNotContain("can't be read", text);
        }
        finally { Log.FilePath = logWas; }
    }

    [Fact]
    public void An_error_nobody_sees_is_logged_with_its_place()
    {
        Assert.Equal($"unseen error in Hardwood.Tests.{nameof(Run607CrashReportTests)}.{nameof(Thrown)}(String message)", CrashReport.Place(Thrown("at home in the paint")));
        Assert.Equal("unseen error", CrashReport.Place(new InvalidOperationException("never thrown")));
    }

    [Fact]
    public void Only_the_newest_reports_are_kept_and_nothing_else_is_touched()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-607-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(dir);
            var mine = new[] { "career.hwsave", "crash-notes.txt", "crash-2027-01-01-155218.txt.bak" }.Select(f => Path.Combine(dir, f)).ToList();
            foreach (var f in mine) File.WriteAllText(f, "mine");
            for (int i = 0; i < CrashReport.Keep + 3; i++)
                CrashReport.WriteTo(dir, "an error", null, At.AddMinutes(i));
            Assert.All(mine, f => Assert.Equal("mine", File.ReadAllText(f)));
            var kept = Directory.GetFiles(dir, "crash-2027-*.txt").Select(Path.GetFileName).Order().ToList();
            Assert.Equal(CrashReport.Keep, kept.Count);
            Assert.Equal("crash-2027-01-01-155518.txt", kept[0]);
            // The PC's clock has been put back: the new report stays, though ten are "newer".
            Assert.True(File.Exists(CrashReport.WriteTo(dir, "an error", null, At.AddDays(-1))));
            // A folder that can't be made is no second crash.
            Assert.Null(CrashReport.WriteTo(Path.Combine(mine[0], "in-a-file"), "an error", null, At));
        }
        finally { Directory.Delete(dir, true); }
    }

    [AvaloniaFact]
    public void The_next_start_offers_the_report_until_it_is_opened_or_dismissed()
    {
        using var d = new Run369StartSettingsTests.Desk();
        var was = StartViewModel.OpenFile;
        try
        {
            Assert.False(new StartViewModel(new MainViewModel()).HasCrash);
            CrashReport.WriteTo(d.Dir, "an error", null, At);
            var opened = new List<string>();
            StartViewModel.OpenFile = opened.Add;

            var vm = d.Open();
            var start = (StartViewModel)vm.CurrentPage!;
            d.Named<Border>("CrashCard");
            d.Sizes("crash");
            Assert.True(d.Problems.Count == 0, string.Join("\n", d.Problems));

            // It can't be opened: the path is said, and it is offered again.
            StartViewModel.OpenFile = _ => throw new System.ComponentModel.Win32Exception("no program");
            d.Named<Button>("OpenCrash").Command!.Execute(null);
            Assert.Contains("crash-2027-01-01-155218.txt", start.Status);
            Assert.True(new StartViewModel(vm).HasCrash);

            StartViewModel.OpenFile = opened.Add;
            d.Named<Button>("OpenCrash").Command!.Execute(null);
            Assert.Equal("crash-2027-01-01-155218.txt", Path.GetFileName(Assert.Single(opened)));
            Assert.True(start.HasCrash);
            Assert.False(new StartViewModel(vm).HasCrash);
            Assert.Equal("crash-2027-01-01-155218.txt", AppSettings.Load().CrashSeen);   // kept for the next start

            // A newer one is offered again, and Dismiss ends it.
            var second = CrashReport.WriteTo(d.Dir, "another", null, At.AddDays(1))!;
            vm.BackToStart(); d.Settle();
            d.Named<Button>("DismissCrash").Command!.Execute(null); d.Settle();
            Assert.DoesNotContain(d.Window!.GetVisualDescendants().OfType<Border>(), b => b.Name == "CrashCard" && b.IsEffectivelyVisible);
            Assert.False(new StartViewModel(vm).HasCrash);

            // Cleared away by hand, or a note added to the old one: an old crash is no news.
            File.Delete(second);
            File.AppendAllText(Path.Combine(d.Dir, "crash-2027-01-01-155218.txt"), "my note");
            Assert.False(new StartViewModel(vm).HasCrash);
        }
        finally { StartViewModel.OpenFile = was; }
    }
}
