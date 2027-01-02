using Hardwood.Core.Persistence;
using Microsoft.Data.Sqlite;
using SQLitePCL;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 611: a save gives its rows to SQLite itself (<see cref="SaveRows"/>). What is stored is what SqliteParameter stored,
/// what it refused is still refused, and nothing is left holding the file.</summary>
public class Run611FastSaveTests
{
    private static SqliteConnection Table(string source = ":memory:")
    {
        var conn = new SqliteConnection($"Data Source={source};Pooling=False");
        conn.Open();
        SaveFile.Exec(conn, "CREATE TABLE IF NOT EXISTS t(id INTEGER PRIMARY KEY, plain, whole INTEGER, words TEXT, part REAL);");
        return conn;
    }

    private static List<string> Rows(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, " + string.Join(" || '|' || ", new[] { "plain", "whole", "words", "part" }.Select(c => $"typeof({c}) || ':' || hex(CAST(COALESCE({c}, '') AS BLOB))")) + " FROM t ORDER BY id";
        using var r = cmd.ExecuteReader();
        var rows = new List<string>();
        while (r.Read()) rows.Add(r.GetString(1));
        return rows;
    }

    private const string Insert = "INSERT INTO t(id, plain, whole, words, part) VALUES($i, $v, $v, $v, $v)";

    [Fact]
    public void Every_value_is_stored_as_a_parameter_stored_it()
    {
        object?[] values = { 0, -7, int.MaxValue, long.MinValue, 12_500_000_000L, "", "Dončić", "a\"b'c\n", "42", "4.50", "🏀", "null", 0.1, -0.0, 1e300, 3.0, double.PositiveInfinity, true, false, DBNull.Value, null };
        using var now = Table(); using var then = Table();
        using (SaveRows.Keep(now))
            for (int i = 0; i < values.Length; i++)
            {
                SaveFile.Exec(now, Insert, ("$i", i), ("$v", values[i]!));
                using var cmd = then.CreateCommand();
                cmd.CommandText = Insert;
                cmd.Parameters.AddWithValue("$i", i);
                cmd.Parameters.AddWithValue("$v", values[i] ?? DBNull.Value);
                cmd.ExecuteNonQuery();
            }
        Assert.Equal(values.Length, Rows(now).Count);
        Assert.Equal(Rows(then), Rows(now));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void What_cannot_be_stored_is_refused_and_the_next_row_still_goes_in(bool keep)
    {
        using var conn = Table();
        using var rows = keep ? SaveRows.Keep(conn) : null;
        void Put(int id, object v) => SaveFile.Exec(conn, Insert, ("$i", id), ("$v", v));
        Put(1, "first");
        var twice = Assert.Throws<SqliteException>(() => Put(1, "again"));
        Assert.Equal(raw.SQLITE_CONSTRAINT, twice.SqliteErrorCode);
        Assert.Contains("UNIQUE constraint failed: t.id", twice.Message);
        Assert.Throws<InvalidOperationException>(() => Put(2, double.NaN));
        Assert.Throws<InvalidOperationException>(() => Put(2, new DateOnly(2027, 1, 2)));   // no rule for it: say so, don't guess
        // A value without a place, a place without a value, two values changed round.
        Assert.Throws<InvalidOperationException>(() => SaveFile.Exec(conn, "INSERT INTO t(id) VALUES($i)", ("$i", 2), ("$v", 1)));
        Assert.Throws<InvalidOperationException>(() => SaveFile.Exec(conn, "INSERT INTO t(id, plain) VALUES($i, $v)", ("$i", 2)));
        if (keep) Assert.Throws<InvalidOperationException>(() => SaveFile.Exec(conn, Insert, ("$v", "x"), ("$i", 2)));
        // A second statement in the same text.
        Assert.Throws<InvalidOperationException>(() => SaveFile.Exec(conn, "INSERT INTO t(id) VALUES($i); DELETE FROM t;", ("$i", 2)));
        Put(3, "last");
        Assert.Equal(2, Rows(conn).Count);
    }

    [Fact]
    public void Nothing_is_left_holding_the_file()
    {
        using var conn = Table();
        void Put(int id) => SaveFile.Exec(conn, Insert, ("$i", id), ("$v", "x"));
        conn.Handle!.enable_sqlite3_next_stmt(true);
        bool Held() { var s = raw.sqlite3_next_stmt(conn.Handle, null); return s != null && !s.IsInvalid; }
        Put(1);
        Assert.False(Held());
        using (SaveRows.Keep(conn)) { Put(2); Assert.True(Held()); }
        Assert.False(Held());
        Put(3);
        Assert.False(Held());
    }

    [Fact]
    public async Task A_save_waits_for_somebody_who_is_reading_the_file()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw611-{Guid.NewGuid():N}.db");
        try
        {
            using var ours = Table(path); using var theirs = Table(path);
            SaveFile.Exec(theirs, "BEGIN EXCLUSIVE;");
            var save = Task.Run(() => SaveFile.Exec(ours, Insert, ("$i", 1), ("$v", "x")));
            await Task.Delay(300);
            Assert.False(save.IsCompleted);
            SaveFile.Exec(theirs, "COMMIT;");
            await save.WaitAsync(TimeSpan.FromSeconds(20));
            Assert.Single(Rows(theirs));
        }
        finally { File.Delete(path); }
    }
}
