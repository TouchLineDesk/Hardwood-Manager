using Hardwood.Core.Diagnostics;
using Microsoft.Data.Sqlite;

namespace Hardwood.Core.Persistence;

/// <summary>
/// P1b (run 258, Danny's Nov 29 platform note): rolling backups, Football Manager style. Next to <c>career.hwsave</c> the
/// game keeps <c>career.bak1.hwsave</c> (the previous save) and <c>career.bak2.hwsave</c> (the one before). At the start of
/// every save <see cref="Rotate"/> drops bak2, moves bak1 to bak2 and copies the main file to bak1, so a save that goes
/// wrong (or a file damaged later) still leaves two good careers to go back to. The load screen offers them when the main
/// file won't load (<see cref="Offers"/>, <see cref="Restore"/>).
/// <list type="bullet">
/// <item>No rotation when the main file was saved on the same in-game day, so a burst of saves (a phase change, then quit)
/// doesn't push out a useful backup.</item>
/// <item>The copy is taken with no connection left open on the file (the pool is cleared) and never while a rollback
/// journal sits next to it (that file would be torn without it).</item>
/// <item>A rotation that fails (disk full, a file locked) is logged and the save goes ahead: a backup never blocks a save.</item>
/// </list>
/// Takes no random numbers and touches no game state; the disk cost is about three saves.
/// </summary>
public static class SaveBackups
{
    /// <summary>A test seam: called before each file step of a rotation ("copy", "move", "place"). A test throws from it
    /// to stand in for a locked file or a full disk. Never set in the game. Run 294: flow-local (AsyncLocal), so a test that
    /// sets it doesn't fail the saves of tests running alongside it (Run258's log count read their failures too).</summary>
    public static Action<string>? BeforeStep { get => _beforeStep.Value; set => _beforeStep.Value = value; }
    private static readonly AsyncLocal<Action<string>?> _beforeStep = new();

    /// <summary><c>career.hwsave</c> → <c>career.bak1.hwsave</c> (<paramref name="n"/> = 1 or 2).</summary>
    public static string PathOf(string savePath, int n)
    {
        var full = System.IO.Path.GetFullPath(savePath);
        var dir = System.IO.Path.GetDirectoryName(full)!;
        return System.IO.Path.Combine(dir, $"{System.IO.Path.GetFileNameWithoutExtension(full)}.bak{n}{System.IO.Path.GetExtension(full)}");
    }

    /// <summary>Whether a path is one of the rolling backups (kept out of anything that lists saves).</summary>
    public static bool IsBackup(string path)
    {
        var stem = System.IO.Path.GetFileNameWithoutExtension(path);
        return stem.EndsWith(".bak1", StringComparison.OrdinalIgnoreCase) || stem.EndsWith(".bak2", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The in-game day a save was made on, read without changing the file (null if it can't be read).</summary>
    public static DateOnly? InGameDay(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var cs = new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString();
            using var conn = new SqliteConnection(cs);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT today FROM session WHERE id = 1";
            return cmd.ExecuteScalar() is string s && DateOnly.TryParse(s, out var d) ? d : null;
        }
        catch (Exception) { return null; } // a damaged or headless file: no date (not an error worth logging)
    }

    /// <summary>
    /// Before a save of the career at <paramref name="savePath"/> on in-game day <paramref name="today"/>: bak1 → bak2,
    /// the main file → bak1. Returns true when it rotated. Never throws.
    /// </summary>
    public static bool Rotate(string savePath, DateOnly today)
    {
        try
        {
            if (!File.Exists(savePath)) return false;           // a new career's first save: nothing to keep yet
            if (File.Exists(savePath + "-journal")) { Log.Caught("SaveBackups.Rotate", new IOException("a rollback journal is next to the save; no backup taken")); return false; }
            // An unreadable main file is never pushed into the backups (it would replace a good one with a bad one).
            if (InGameDay(savePath) is not { } mainDay || mainDay == today) return false; // the same in-game day: keep them
            string bak1 = PathOf(savePath, 1), bak2 = PathOf(savePath, 2), tmp = bak1 + ".tmp";
            // bak1 already holds the main file's day: a save that failed and is tried again (the file didn't move on), or
            // the first save after loading a backup. Rotating would only turn bak2 into a second copy of bak1.
            if (InGameDay(bak1) == mainDay) return false;
            // A pooled connection from the last save or load may still hold the file open: close it before copying.
            using (var c = new SqliteConnection($"Data Source={savePath}")) SqliteConnection.ClearPool(c);
            // Copy first, to a temporary name, so a failed copy leaves the old backups as they were.
            BeforeStep?.Invoke("copy");
            File.Copy(savePath, tmp, overwrite: true);
            try
            {
                // bak1 → bak2 in one step (replacing it), so a failed move leaves both old backups in place.
                BeforeStep?.Invoke("move");
                if (File.Exists(bak1)) File.Move(bak1, bak2, overwrite: true);
                BeforeStep?.Invoke("place");
                File.Move(tmp, bak1, overwrite: true);
            }
            finally { if (File.Exists(tmp)) TryDelete(tmp); }
            return true;
        }
        catch (Exception e)
        {
            Log.Caught("SaveBackups.Rotate", e);
            return false;
        }
    }

    /// <summary>A backup the load screen can offer: which one, where it is and the in-game day it was saved.</summary>
    public sealed record Offer(int Number, string Path, DateOnly Day)
    {
        public string Label => $"Load the backup from {Day:MMM d, yyyy}";
    }

    /// <summary>The backups of <paramref name="savePath"/> that can be read, bak1 first.</summary>
    public static List<Offer> Offers(string savePath)
    {
        var list = new List<Offer>();
        for (int n = 1; n <= 2; n++)
        {
            var p = PathOf(savePath, n);
            if (InGameDay(p) is { } d) list.Add(new Offer(n, p, d));
        }
        return list;
    }

    /// <summary>The file a damaged save is kept as while one of its backups takes its place.</summary>
    public static string DamagedPathOf(string savePath)
    {
        var full = System.IO.Path.GetFullPath(savePath);
        return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(full)!,
            $"{System.IO.Path.GetFileNameWithoutExtension(full)}.damaged{System.IO.Path.GetExtension(full)}");
    }

    /// <summary>
    /// The player chose a backup: the damaged main file is kept as <c>career.damaged.hwsave</c> (replacing an older one),
    /// the backup is copied over the main file, and the main file's path is returned to load. The backups stay as they are.
    /// When this throws, the main file is as it was. If the load after it fails, <see cref="PutBack"/> undoes this, so a second choice starts from the same damaged file.
    /// </summary>
    public static string Restore(string savePath, Offer offer)
    {
        using (var c = new SqliteConnection($"Data Source={savePath}")) SqliteConnection.ClearPool(c);
        var damaged = DamagedPathOf(savePath);
        // Run 369 (review, High): until the player's file is safely kept, nothing else is touched. A copy that fails here (the
        // file is in use, not on this PC yet, or the disk is full) used to be "undone" by deleting that very file.
        BeforeStep?.Invoke("keep");
        if (File.Exists(savePath))
        {
            // To a temporary name first, so a copy that fails half-way leaves an older kept file whole.
            string tmp = damaged + ".tmp";
            try { File.Copy(savePath, tmp, overwrite: true); File.Move(tmp, damaged, overwrite: true); }
            finally { TryDelete(tmp); }
        }
        else TryDelete(damaged); // a missing main file: no stale damaged copy to put back later
        if (File.Exists(damaged + "-journal")) File.Delete(damaged + "-journal"); // an older incident's journal never joins this file (stop if it can't go)
        try
        {
            if (File.Exists(savePath + "-journal")) File.Move(savePath + "-journal", damaged + "-journal", overwrite: true);
            BeforeStep?.Invoke("restore");
            File.Copy(offer.Path, savePath, overwrite: true);
        }
        catch (Exception e)
        {
            if (!PutBack(savePath)) throw new IOException($"{e.Message} Your save is kept as {System.IO.Path.GetFileName(damaged)}.", e);
            throw;
        }
        return savePath;
    }

    /// <summary>A restored backup that wouldn't load either: the damaged file (and its journal) go back where they were.</summary>
    /// <returns>False when that failed too: the player's file is then the kept one (<see cref="DamagedPathOf"/>).</returns>
    public static bool PutBack(string savePath)
    {
        try
        {
            using (var c = new SqliteConnection($"Data Source={savePath}")) SqliteConnection.ClearPool(c);
            var damaged = DamagedPathOf(savePath);
            if (File.Exists(damaged)) File.Copy(damaged, savePath, overwrite: true);
            else TryDelete(savePath);
            if (File.Exists(damaged + "-journal")) File.Move(damaged + "-journal", savePath + "-journal", overwrite: true);
            return true;
        }
        catch (Exception e) { Log.Caught("SaveBackups.PutBack", e); return false; }
    }

    /// <summary>A new career over an old save path: its backups belong to the old career, so they go with it.</summary>
    public static void DeleteFor(string savePath)
    {
        for (int n = 1; n <= 2; n++) TryDelete(PathOf(savePath, n));
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (Exception e) { Log.Caught("SaveBackups.Delete", e); }
    }
}
