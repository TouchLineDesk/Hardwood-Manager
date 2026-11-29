using System.IO.Compression;
using Hardwood.Core.Diagnostics;
using Hardwood.Core.Season;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// P1 (run 256, Danny's Nov 29 platform note): <c>SaveNow()</c> is one SQLite transaction across its five stores. A crash
/// partway through (stood in for by <c>SaveFile.AfterStoreWrite</c> throwing after a store's writes) leaves the file exactly
/// as the previous save, and the next save goes through. Before, the league and session were already committed when the
/// world store failed, so the file loaded as today's league with the last save's world, people and career.
/// </summary>
[Collection(SharedUiState.Name)] // the Log test shares Log's static state with the sound tests (run 256's review)
public class Run256AtomicSaveTests
{
    private sealed class Crash : Exception { public Crash(string where) : base("crash after " + where) { } }

    private static string Unpack(string fixture, string dir)
    {
        var path = Path.Combine(dir, "career.hwsave");
        using var src = new GZipStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "SaveFixtures", fixture)), CompressionMode.Decompress);
        using var dst = File.Create(path);
        src.CopyTo(dst);
        return path;
    }

    private static string NewDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run256-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void Clean(string dir)
    {
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(dir, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>The college fingerprint plus the pro and abroad worlds, the inbox and the staff (run 198's print).</summary>
    private static string Print(string path)
    {
        SqliteConnection.ClearAllPools();
        return Run198ReloadRolloverTests.Print(GameSession.Load(path));
    }

    /// <summary>Play on a few days, crash the save after <paramref name="store"/>, and check the file is the last save.</summary>
    private static void CrashAfter(GameSession s, string path, string store, int days)
    {
        var before = Print(path);
        var startDay = s.Today;
        for (int i = 0; i < days; i++) s.AdvanceDay();
        Assert.NotEqual(startDay, s.Today);
        s.Save!.AfterStoreWrite = name => { if (name == store) throw new Crash(name); };
        int saved = 0;
        s.Saved += () => saved++;
        Assert.Throws<Crash>(() => s.SaveNow());
        Assert.Equal(0, saved); // Saved fires only after the commit
        Assert.True(File.Exists(path));
        Assert.False(File.Exists(path + "-journal"), "the rollback journal is cleaned up");
        var after = Print(path);
        Assert.True(before == after, $"a save that crashed after '{store}' changed the file");
        // The next save goes through and the file is the new day.
        s.Save.AfterStoreWrite = null;
        s.SaveNow();
        Assert.Equal(1, saved);
        SqliteConnection.ClearAllPools();
        var loaded = GameSession.Load(path);
        Assert.Equal(s.Today, loaded.Today);
        Assert.NotEqual(before, Run198ReloadRolloverTests.Print(loaded));
    }

    [Fact]
    public void A_college_career_that_crashes_mid_save_loads_as_its_last_save()
    {
        var dir = NewDir();
        try
        {
            var path = Unpack(CollegeSaveCompatibilityTests.LaunchFixtureName, dir);
            SqliteConnection.ClearAllPools();
            var s = GameSession.Load(path);
            s.SaveNow(); // the fixture in today's format first
            CrashAfter(s, path, "world", 3);
            CrashAfter(s, path, "career", 2); // the last store: even its writes roll back
        }
        finally { Clean(dir); }
    }

    [Fact]
    public void A_pro_career_that_crashes_mid_save_loads_as_its_last_save()
    {
        var dir = NewDir();
        try
        {
            var path = Path.Combine(dir, "career.hwsave");
            var s = GameSession.NewGame(31, 1, path);
            s.SaveNow();
            CrashAfter(s, path, "league", 2);
            CrashAfter(s, path, "people", 2);
        }
        finally { Clean(dir); }
    }

    [Fact]
    public void The_error_log_writes_one_line_per_error_within_its_limits_and_never_throws()
    {
        var dir = NewDir();
        var old = Log.FilePath;
        try
        {
            Log.ResetForTests();
            Log.FilePath = Path.Combine(dir, "sub", "hardwood.log");
            for (int i = 0; i < 20; i++) Log.Caught("Test.Loop", new InvalidOperationException("line one\nline two"));
            Log.Caught("Test.Other", new IOException("disk"));
            var all = File.ReadAllLines(Log.FilePath);
            var lines = all.Where(l => l.Contains(" Test.Loop: ")).ToList();
            Assert.Equal(Log.PerPlaceLimit, lines.Count);
            Assert.All(lines, l => Assert.Contains("Test.Loop: InvalidOperationException: line one line two", l));
            Assert.Contains("not logged this run", lines[^1]);
            Assert.Single(all, l => l.EndsWith("Test.Other: IOException: disk"));
            // A place it can't write to logs nothing and doesn't throw.
            Log.ResetForTests();
            File.WriteAllText(Path.Combine(dir, "afile"), "");
            Log.FilePath = Path.Combine(dir, "afile", "hardwood.log");
            Log.Caught("Test.Nowhere", new Exception("x"));
            // An old log past the size limit is rolled on the first write.
            Log.ResetForTests();
            var big = Path.Combine(dir, "big.log");
            File.WriteAllText(big, new string('x', (int)Log.MaxBytes + 10));
            Log.FilePath = big;
            Log.Caught("Test.Roll", new Exception("y"));
            Assert.True(File.Exists(big + ".old"));
            Assert.Single(File.ReadAllLines(big), l => l.Contains(" Test.Roll: "));
            Assert.DoesNotContain(File.ReadAllLines(big), l => l.Contains('x' + "xxxx"));
        }
        finally { Log.FilePath = old; Log.ResetForTests(); Clean(dir); }
    }
}
