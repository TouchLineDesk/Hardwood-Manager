using Avalonia.Headless.XUnit;
using Hardwood.Core.Diagnostics;
using Hardwood.Core.Persistence;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// P1b (run 258, Danny's Nov 29 platform note): rolling backups. Next to <c>career.hwsave</c> the game keeps
/// <c>career.bak1.hwsave</c> (the previous save) and <c>career.bak2.hwsave</c> (the one before), rotated at the start of a
/// save on a new in-game day. A file that won't load offers them on the load screen. The note's four tests, plus the
/// load screen's buttons.
/// </summary>
[Collection(SharedUiState.Name)] // the error log's static state (run 256) and the load screen's window
public class Run258BackupSaveTests
{
    private readonly ITestOutputHelper _out;
    public Run258BackupSaveTests(ITestOutputHelper output) => _out = output;

    private static string NewDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run258-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void Clean(string dir)
    {
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(dir, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>A new pro career saved on three different in-game days (any autosave on the way counts too); returns the
    /// distinct days the file was saved on, oldest first.</summary>
    private static (GameSession s, List<DateOnly> days) ThreeDays(string path)
    {
        var s = GameSession.NewGame(31, 1, path);
        var days = new List<DateOnly> { s.Today };
        s.Saved += () => { if (days[^1] != s.Today) days.Add(s.Today); };
        for (int i = 0; i < 2; i++) { s.AdvanceDay(); s.SaveNow(); }
        return (s, days);
    }

    private static DateOnly? Day(string path) { SqliteConnection.ClearAllPools(); return SaveBackups.InGameDay(path); }

    [Fact]
    public void Three_saves_on_three_days_leave_the_main_file_and_two_backups_with_the_right_dates()
    {
        var dir = NewDir();
        try
        {
            var path = Path.Combine(dir, "career.hwsave");
            var (s, days) = ThreeDays(path);
            Assert.True(days.Count >= 3, string.Join(", ", days));
            Assert.Equal(s.Today, Day(path));
            Assert.Equal(days[^2], Day(SaveBackups.PathOf(path, 1)));
            Assert.Equal(days[^3], Day(SaveBackups.PathOf(path, 2)));
            Assert.Equal(Path.Combine(dir, "career.bak1.hwsave"), SaveBackups.PathOf(path, 1));
            Assert.True(SaveBackups.IsBackup(SaveBackups.PathOf(path, 2)));
            Assert.False(SaveBackups.IsBackup(path));
            // Only the save and its two backups: no temporary copy or journal is left behind.
            Assert.Equal(new[] { "career.bak1.hwsave", "career.bak2.hwsave", "career.hwsave" },
                Directory.GetFiles(dir).Select(Path.GetFileName).OrderBy(f => f, StringComparer.Ordinal).ToArray());
            // Each backup is a whole career that loads on its own day.
            var back = GameSession.Load(SaveBackups.PathOf(path, 1));
            Assert.Equal(days[^2], back.Today);
        }
        finally { Clean(dir); }
    }

    [Fact]
    public void Two_saves_on_the_same_day_do_not_rotate()
    {
        var dir = NewDir();
        try
        {
            var path = Path.Combine(dir, "career.hwsave");
            var (s, days) = ThreeDays(path);
            var bak1 = SaveBackups.PathOf(path, 1);
            var written = File.GetLastWriteTimeUtc(bak1);
            s.SaveNow(); s.SaveNow(); // a phase change, then quit: the same in-game day
            Assert.Equal(days[^2], Day(bak1));
            Assert.Equal(days[^3], Day(SaveBackups.PathOf(path, 2)));
            Assert.Equal(written, File.GetLastWriteTimeUtc(bak1));
            Assert.False(SaveBackups.Rotate(path, s.Today));
        }
        finally { Clean(dir); }
    }

    [Fact]
    public void A_damaged_save_loads_from_its_backup_and_is_kept_aside()
    {
        var dir = NewDir();
        try
        {
            var path = Path.Combine(dir, "career.hwsave");
            var (_, days) = ThreeDays(path);
            SqliteConnection.ClearAllPools();
            var bytes = File.ReadAllBytes(path);
            File.WriteAllBytes(path, bytes[..(bytes.Length / 3)]); // a torn file: the first third
            var e = Record.Exception(() => GameSession.Load(path));
            Assert.NotNull(e);
            _out.WriteLine($"main file: {e!.GetType().Name}: {e.Message}");
            var offers = SaveBackups.Offers(path);
            Assert.Equal(new[] { 1, 2 }, offers.Select(o => o.Number).ToArray());
            Assert.Equal(days[^2], offers[0].Day);
            Assert.Equal($"Load the backup from {days[^2]:MMM d, yyyy}", offers[0].Label);
            SaveBackups.Restore(path, offers[0]);
            SqliteConnection.ClearAllPools();
            var s = GameSession.Load(path);
            Assert.Equal(days[^2], s.Today);
            var damaged = Path.Combine(dir, "career.damaged.hwsave");
            Assert.Equal(bytes.Length / 3, new FileInfo(damaged).Length); // nothing is lost
            // The backups are untouched, and the restored career saves and rotates as usual.
            Assert.Equal(days[^2], Day(SaveBackups.PathOf(path, 1)));
            s.AdvanceDay(); s.SaveNow();
            // bak1 already held the restored day, so this save doesn't rotate: bak2 is still the older career (review).
            Assert.Equal(days[^2], Day(SaveBackups.PathOf(path, 1)));
            Assert.Equal(days[^3], Day(SaveBackups.PathOf(path, 2)));
            Assert.Equal(s.Today, Day(path));
            // The next new day rotates as usual.
            var restoredDay = s.Today;
            s.AdvanceDay(); s.SaveNow();
            Assert.Equal(restoredDay, Day(SaveBackups.PathOf(path, 1)));
            Assert.Equal(days[^2], Day(SaveBackups.PathOf(path, 2)));
        }
        finally { Clean(dir); }
    }

    [Fact]
    public void A_rotation_that_fails_is_logged_and_the_save_still_goes_ahead()
    {
        var dir = NewDir();
        var oldLog = Log.FilePath;
        try
        {
            Log.ResetForTests();
            Log.FilePath = Path.Combine(dir, "hardwood.log");
            var path = Path.Combine(dir, "career.hwsave");
            var (s, days) = ThreeDays(path);
            foreach (var step in new[] { "copy", "move", "place" })
            {
                var bak2Before = Day(SaveBackups.PathOf(path, 2));
                SaveBackups.BeforeStep = st => { if (st == step) throw new IOException($"locked ({st})"); };
                s.AdvanceDay();
                s.SaveNow(); // must not throw
                SaveBackups.BeforeStep = null;
                Assert.Equal(s.Today, Day(path));
                Assert.False(File.Exists(SaveBackups.PathOf(path, 1) + ".tmp"));
                // A failed copy or move leaves both old backups where they were; a failed last step has already moved
                // bak1 to bak2, so the older backup is kept there.
                if (step != "place") Assert.True(File.Exists(SaveBackups.PathOf(path, 1)), $"bak1 survives a failed {step}");
                Assert.NotNull(Day(SaveBackups.PathOf(path, 2)));
                if (step != "place") Assert.Equal(bak2Before, Day(SaveBackups.PathOf(path, 2)));
            }
            var lines = File.ReadAllLines(Log.FilePath).Where(l => l.Contains("SaveBackups.Rotate: IOException: locked")).ToList();
            _out.WriteLine(string.Join("\n", lines));
            Assert.Equal(3, lines.Count);
            // The career itself is whole: it loads on today's date.
            SqliteConnection.ClearAllPools();
            Assert.Equal(s.Today, GameSession.Load(path).Today);
        }
        finally { SaveBackups.BeforeStep = null; Log.FilePath = oldLog; Log.ResetForTests(); Clean(dir); }
    }

    [Fact]
    public void A_save_that_fails_and_is_tried_again_does_not_wear_out_the_backups()
    {
        var dir = NewDir();
        try
        {
            var path = Path.Combine(dir, "career.hwsave");
            var (s, days) = ThreeDays(path);
            s.AdvanceDay();
            s.Save!.AfterStoreWrite = name => { if (name == "world") throw new IOException("disk"); };
            Assert.Throws<IOException>(() => s.SaveNow()); // rotates once: bak1 = the main file's day
            Assert.Throws<IOException>(() => s.SaveNow()); // the main file didn't move on: no second rotation
            s.Save.AfterStoreWrite = null;
            Assert.Equal(days[^1], Day(path));
            Assert.Equal(days[^1], Day(SaveBackups.PathOf(path, 1)));
            Assert.Equal(days[^2], Day(SaveBackups.PathOf(path, 2)));
            // An unreadable main file is never pushed into the backups.
            SqliteConnection.ClearAllPools();
            File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
            Assert.False(SaveBackups.Rotate(path, s.Today.AddDays(5)));
            Assert.Equal(days[^1], Day(SaveBackups.PathOf(path, 1)));
            Assert.True(StartViewModel.IsRefusal(new InvalidOperationException(Hardwood.Core.RealWorld.RealWorldData.MadeUpSaveMessage)));
            Assert.True(StartViewModel.IsRefusal(new InvalidOperationException(Hardwood.Core.Persistence.CollegeMigrations.NewerMessage(99))));
            Assert.False(StartViewModel.IsRefusal(new SqliteException("file is not a database", 26)));
        }
        finally { Clean(dir); }
    }

    [AvaloniaFact]
    public void The_load_screen_offers_the_backups_of_a_save_that_will_not_load()
    {
        var dir = NewDir();
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; var oldLog = Log.FilePath;
        AppSettings.FilePath = Path.Combine(dir, "settings.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        try
        {
            Log.ResetForTests();
            Log.FilePath = Path.Combine(dir, "hardwood.log");
            var path = Path.Combine(dir, "career.hwsave");
            var (_, days) = ThreeDays(path);
            SqliteConnection.ClearAllPools();
            File.WriteAllBytes(path, new byte[] { 1, 2, 3, 4 }); // not a database at all
            var vm = new MainViewModel();
            var start = (StartViewModel)vm.CurrentPage!;
            start.LoadPath = path;
            start.LoadGame();
            _out.WriteLine(start.Status);
            Assert.Null(vm.Session);
            Assert.True(start.HasBackups);
            Assert.Equal(new[] { $"Load the backup from {days[^2]:MMM d, yyyy}", $"Load the backup from {days[^3]:MMM d, yyyy}" },
                start.Backups.Select(b => b.Label).ToArray());
            Assert.Contains("career.damaged.hwsave", start.Status);
            start.Backups[1].LoadCommand.Execute(null); // the older one
            Assert.NotNull(vm.Session);
            Assert.Equal(days[^3], vm.Session!.Today);
            Assert.Contains(vm.Session.Inbox, m => m.Title == "Loaded from a backup");
            Assert.True(File.Exists(Path.Combine(dir, "career.damaged.hwsave")));
            // Loading a backup's own path is turned away with a pointer to the career's save.
            var direct = new StartViewModel(vm) { LoadPath = SaveBackups.PathOf(path, 1) };
            direct.LoadGame();
            Assert.Contains("one of a career's backups", direct.Status);
            Assert.False(direct.HasBackups);
            // A missing file with backups left offers them too.
            var gone = Path.Combine(dir, "other.hwsave");
            File.Copy(SaveBackups.PathOf(path, 1), SaveBackups.PathOf(gone, 1));
            var start2 = new StartViewModel(vm) { LoadPath = gone };
            start2.LoadGame();
            Assert.Single(start2.Backups);
        }
        finally
        {
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; Log.FilePath = oldLog; Log.ResetForTests();
            Clean(dir);
        }
    }
}
