using System.Runtime.CompilerServices;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace Hardwood.Core.Persistence;

/// <summary>
/// Run 611: how a save hands its rows to SQLite. A save writes about 28,000 rows, 18,000 of them players with 41 values each, and
/// 40% of its time went into <see cref="SqliteParameter"/>, which looks each value's type and place up again for every row.
/// This gives the values to SQLite itself. What is stored is the same: whole numbers, decimals, text or nothing.
/// <para>While <see cref="Keep"/> is open on a connection, each statement is read by SQLite once and used again for every row.
/// Close it before the connection: a statement left behind would keep the file open.</para>
/// </summary>
internal sealed class SaveRows : IDisposable
{
    private static readonly ConditionalWeakTable<SqliteConnection, SaveRows> Open = new();
    /// <summary>As long as a <see cref="SqliteCommand"/> waits for somebody else who is reading the file.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly SqliteConnection _conn;
    private readonly Dictionary<string, Statement> _kept = new();

    private SaveRows(SqliteConnection conn) => _conn = conn;

    /// <summary>Keep the statements run on <paramref name="conn"/> until this is disposed.</summary>
    public static SaveRows Keep(SqliteConnection conn)
    {
        var rows = new SaveRows(conn);
        Open.Add(conn, rows);
        return rows;
    }

    public void Dispose()
    {
        Open.Remove(_conn);
        foreach (var s in _kept.Values) s.Dispose();
        _kept.Clear();
    }

    /// <summary>Run one statement with its values.</summary>
    public static void Run(SqliteConnection conn, string sql, (string name, object value)[] args)
    {
        if (!Open.TryGetValue(conn, out var rows))
        {
            using var once = new Statement(conn, sql, args);
            once.Run(args);
            return;
        }
        if (!rows._kept.TryGetValue(sql, out var statement)) rows._kept[sql] = statement = new Statement(conn, sql, args);
        statement.Run(args);
    }

    private sealed class Statement : IDisposable
    {
        private readonly sqlite3 _db;
        private readonly sqlite3_stmt _stmt;
        private readonly string[] _names;
        private readonly int[] _places;

        public Statement(SqliteConnection conn, string sql, (string name, object value)[] args)
        {
            _db = conn.Handle!;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int rc; sqlite3_stmt stmt; string rest;
            while (Busy(rc = raw.sqlite3_prepare_v2(_db, sql, out stmt, out rest)) && clock.Elapsed < Patience) { stmt?.Dispose(); Thread.Sleep(50); }
            SqliteException.ThrowExceptionForRC(rc, _db);
            _stmt = stmt;
            // SQLite reads one statement at a time: a second one in the same text would be dropped without a word (review of #756).
            if (!string.IsNullOrWhiteSpace(rest))
            {
                Dispose();
                throw new InvalidOperationException($"One statement at a time: {sql}");
            }
            _names = args.Select(a => a.name).ToArray();
            _places = _names.Select(n => raw.sqlite3_bind_parameter_index(_stmt, n)).ToArray();
            // A value with no place, or a place with no value, would be stored as nothing without a word.
            if (_places.Contains(0) || _places.Distinct().Count() != raw.sqlite3_bind_parameter_count(_stmt))
            {
                Dispose();
                throw new InvalidOperationException($"The values don't match the statement: {sql}");
            }
        }

        public void Run((string name, object value)[] args)
        {
            if (args.Length != _places.Length) throw new InvalidOperationException($"{args.Length} values for a statement with {_places.Length}.");
            try
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i].name != _names[i]) throw new InvalidOperationException($"{args[i].name} is where {_names[i]} was.");
                    SqliteException.ThrowExceptionForRC(Bind(_places[i], args[i].value), _db);
                }
                var clock = System.Diagnostics.Stopwatch.StartNew();
                int rc;
                while (Busy(rc = raw.sqlite3_step(_stmt)) && clock.Elapsed < Patience) { raw.sqlite3_reset(_stmt); Thread.Sleep(50); }
                if (rc != raw.SQLITE_DONE && rc != raw.SQLITE_ROW) SqliteException.ThrowExceptionForRC(rc, _db);
            }
            finally
            {
                raw.sqlite3_reset(_stmt);
                raw.sqlite3_clear_bindings(_stmt);   // a long text isn't kept until the end of the save
            }
        }

        private int Bind(int place, object? value) => value switch
        {
            null or DBNull => raw.sqlite3_bind_null(_stmt, place),
            int i => raw.sqlite3_bind_int64(_stmt, place, i),
            long l => raw.sqlite3_bind_int64(_stmt, place, l),
            string s => raw.sqlite3_bind_text(_stmt, place, s),
            // SQLite would store "not a number" as nothing; SqliteParameter refuses it, and so does this.
            double d => double.IsNaN(d) ? throw new InvalidOperationException("Not a number can't be saved.") : raw.sqlite3_bind_double(_stmt, place, d),
            bool b => raw.sqlite3_bind_int64(_stmt, place, b ? 1 : 0),
            _ => throw new InvalidOperationException($"A save has no way to store a {value.GetType().Name}."),
        };

        private static bool Busy(int rc) => (rc & 0xFF) is raw.SQLITE_BUSY or raw.SQLITE_LOCKED;

        public void Dispose() => _stmt.Dispose();
    }
}
