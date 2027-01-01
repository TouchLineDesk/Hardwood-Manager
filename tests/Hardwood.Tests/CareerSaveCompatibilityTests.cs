using System.Globalization;
using System.IO.Compression;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.Season;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// K60 (run 567, `claude/tech-debt-2026-12-23.md`): pro, abroad and national-team careers saved by an older build still load
/// whole. Most of a career is optional JSON read by name, so a renamed or dropped field loads as empty and no error says so.
/// These tests compare save files, not a list of things somebody thought of: every table, row and stored key the old save
/// holds must come back from a load, with the same value (<see cref="SaveDiff"/>). The fixtures are
/// <c>career-*.hwsave.gz</c> (SaveFixtures/README.md); college careers have <see cref="CollegeSaveCompatibilityTests"/>.
/// </summary>
public class CareerSaveCompatibilityTests
{
    private readonly ITestOutputHelper _out;
    public CareerSaveCompatibilityTests(ITestOutputHelper output) => _out = output;

    private static string FixtureDir => Path.Combine(AppContext.BaseDirectory, "SaveFixtures");

    public static IEnumerable<object[]> Fixtures() =>
        Directory.GetFiles(FixtureDir, "career-*.hwsave.gz").OrderBy(f => f, StringComparer.Ordinal).Select(f => new object[] { Path.GetFileName(f) });

    /// <summary>
    /// Values a load and a save change on purpose: a pattern for the path as <see cref="SaveDiff"/> prints it (the whole path;
    /// <c>[0-9]+</c> for any player or club), and why. Add a line only for a deliberate change to what an older save means or is
    /// called, never to get a lost field past the test.
    /// </summary>
    private static readonly (string Pattern, string Why)[] ChangedOnPurpose =
    {
        (Regex.Escape(SavedAt), "the time the file was written"),
        (@"session\[1\]\.rng_seed", "every save restarts the session's random stream"),
        (@"world_meta\[rng_seed\]\.value", "every save restarts the world's random stream"),
        (@"meta\[schema_version\]\.value", "an older save is upgraded to today's format"),
        (@"world_meta\[college_format\]\.value", "the same for the college record"),
        (@"session\[1\]\.next_message_id", "an upgrade posts a message about itself"),
        (@"meta\[save_card\]\.value.*", "the start screen's card: words written again on every save, never read back into the career"),
    };

    /// <summary>H1034 (bug run B8): 20 real men's careers were one game too long; a load takes that one game off (and the averages follow). Any other change
    /// of their games is still a loss.</summary>
    private static List<SaveDiff.Difference> WithoutTheExtraGame(List<SaveDiff.Difference> lost)
    {
        static string Row(string path) => path[..(path.IndexOf(']') + 1)];
        var mended = lost.Where(d => Regex.Match(d.What, @"^was (\d+), now (\d+)$") is { Success: true } m && Regex.IsMatch(d.Path, @"^career\[\d+\]\.json\.Games$")
            && int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) - int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) == 1).Select(d => Row(d.Path)).ToHashSet();
        Assert.True(mended.Count is 0 or 20, $"{mended.Count} careers a game shorter");
        return lost.Where(d => !(mended.Contains(d.Path.Contains(']') ? Row(d.Path) : "") && Regex.IsMatch(d.Path, @"\.json\.(Games|Ppg|Rpg|Apg)$"))).ToList();
    }

    /// <summary>H275 (bug run B14): a club abroad gets its own letters ("Zalgiris" → "Žalgiris"). Only its marks may change.</summary>
    private static List<SaveDiff.Difference> WithoutTheClubsLetters(List<SaveDiff.Difference> lost) =>
        lost.Where(d => !(Regex.IsMatch(d.Path, @"^world_team\[\d+\]\.(city|name)$") && Regex.Match(d.What, "^was (.+), now (.+)$") is { Success: true } m
            && m.Groups[1].Value != m.Groups[2].Value && Hardwood.Core.World.RealClubs.PlainName(m.Groups[2].Value) == m.Groups[1].Value)).ToList();

    private const string SavedAt = "meta[saved_at].value";

    private static string Unpack(string fixture, out string dir)
    {
        dir = Path.Combine(Path.GetTempPath(), $"hw-career-compat-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "career.hwsave");
        using var src = new GZipStream(File.OpenRead(Path.Combine(FixtureDir, fixture)), CompressionMode.Decompress);
        using var dst = File.Create(path);
        src.CopyTo(dst);
        return path;
    }

    private static void Clean(string dir)
    {
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(dir, true); } catch (IOException) { }
    }

    /// <summary>One line for each kind of loss (the same field in 600 players is one kind), so a big one can't hide a small one.</summary>
    private void AssertNone(List<SaveDiff.Difference> found, string what)
    {
        var kinds = found.Distinct().GroupBy(d => Regex.Replace(d.Path, "[0-9]+", "#"), StringComparer.Ordinal)
            .Select(g => $"{g.First().Path}: {g.First().What}{(g.Count() > 1 ? $" (and {g.Count() - 1} like it)" : "")}").ToList();
        foreach (var line in kinds.Take(60)) _out.WriteLine(line);
        Assert.True(kinds.Count == 0, $"{what}, {kinds.Count} kinds: {string.Join(" · ", kinds.Take(8))}");
    }

    [Fact]
    public void There_is_a_fixture_for_every_kind_of_career()
    {
        foreach (var kind in new[] { "pro", "abroad", "summer", "nation" })
            Assert.Contains(Fixtures(), f => ((string)f[0]).StartsWith($"career-{kind}-", StringComparison.Ordinal));
    }

    /// <summary>The fixtures hold what they are here to protect: an empty record would make the tests below pass for nothing.</summary>
    [Theory]
    [MemberData(nameof(Fixtures))]
    public void A_fixture_holds_the_state_it_is_here_to_protect(string fixture)
    {
        var path = Unpack(fixture, out var dir);
        try
        {
            var s = GameSession.Load(path);
            Assert.True(s.Employed);
            Assert.False(s.InCollege);
            Assert.All(s.HumanTeam.Roster, p => Assert.NotNull(p.Contract));
            Assert.NotEmpty(s.TransferTargets);
            Assert.NotEmpty(s.HumanTeam.Tactic.Presets);
            var world = s.League.AllActivePlayers.Concat(s.World.Players).ToList();
            string kind = fixture.Split('-')[1];
            if (kind != "summer") Assert.Contains(world, p => p.Tired > 0);
            switch (kind)
            {
                case "pro":
                    Assert.True(s.InNabl);
                    Assert.NotEmpty(s.Promises);
                    Assert.NotEmpty(s.MyBids);
                    Assert.NotNull(s.HumanTeam.DepthChart);
                    Assert.True(s.Cup!.Ties.Count > 0);
                    break;
                case "abroad":
                    Assert.True(s.Abroad);
                    Assert.NotEmpty(s.Promises);
                    Assert.NotEmpty(s.AbroadResults);
                    break;
                case "summer":
                    Assert.Equal(SessionPhase.Offseason, s.Phase);
                    Assert.NotEmpty(s.Offseason!.Report.Draft);
                    Assert.NotEmpty(s.PlayoffSeries);
                    Assert.Equal("FRA", s.NationalJobState.Code);
                    Assert.NotEmpty(s.World.International.Draws!); // cleared once the tournament is played
                    break;
                case "nation":
                    var job = s.NationalJobState;
                    Assert.Equal("FRA", job.Code);
                    Assert.Equal(NationalTeams.SquadSize, s.MyCallUp!.Twelve.Count);
                    Assert.NotNull(job.Setup);
                    Assert.NotEmpty(job.Caps!);
                    Assert.NotEmpty(job.Verdicts);
                    Assert.NotEmpty(s.World.International.Windows);
                    Assert.NotEmpty(s.League.History);
                    break;
                default: Assert.Fail($"{fixture}: say here what this kind of career protects"); break;
            }
        }
        finally { Clean(dir); }
    }

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Everything_an_old_career_saved_is_still_there_after_a_load(string fixture)
    {
        var path = Unpack(fixture, out var dir);
        try
        {
            var old = Path.Combine(dir, "old.hwsave");
            File.Copy(path, old);
            var s = GameSession.Load(path);
            int season = s.League.Season;
            s.SaveNow();
            var lost = WithoutTheExtraGame(Unexpected(SaveDiff.Lost(old, path)));
            foreach (var (year, rows) in SaveDiff.Count(old, "player_stats", "season"))
                Assert.Equal(rows, s.Save!.LoadStats(int.Parse(year, CultureInfo.InvariantCulture)).Count()); // still read back, last season's too
            // Again into an empty file: a table or row the game no longer writes would still be lying in the old one. Finished
            // seasons' player_stats are the exception: they live only in the file, written once and read from it (checked above).
            SqliteConnection.ClearAllPools();
            File.Delete(path);
            s.SaveNow();
            lost.AddRange(WithoutTheExtraGame(Unexpected(SaveDiff.Lost(old, path))).Where(d => !PastStats(d.Path, season)));
            AssertNone(WithoutTheClubsLetters(lost), "a load lost or changed values the old save holds");
        }
        finally { Clean(dir); }
    }

    private static List<SaveDiff.Difference> Unexpected(IEnumerable<SaveDiff.Difference> found) =>
        found.Where(d => ChangedOnPurpose.All(c => !Regex.IsMatch(d.Path, $"^(?:{c.Pattern})$"))).ToList();

    /// <summary>A whole row of a season before this one: <c>player_stats[287|2026]</c>.</summary>
    private static bool PastStats(string path, int season) =>
        path.StartsWith("player_stats[", StringComparison.Ordinal) && path.EndsWith(']')
        && int.Parse(path[(path.IndexOf('|') + 1)..^1], CultureInfo.InvariantCulture) < season;

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void An_old_career_plays_on_the_same_with_and_without_a_reload(string fixture)
    {
        var path = Unpack(fixture, out var dir);
        try
        {
            var a = GameSession.Load(path);
            a.SaveNow();
            SqliteConnection.ClearAllPools();
            var copy = Path.Combine(dir, "reloaded.hwsave");
            File.Copy(path, copy);
            var b = GameSession.Load(copy);
            var from = a.Today; bool summer = a.Phase == SessionPhase.Offseason;
            for (int i = 0; i < 7; i++) { Step(a); Step(b); }
            if (summer) Assert.True(a.Offseason?.Phase != OffseasonPhase.FreeAgency, "the summer didn't move on");
            else Assert.Equal(from.AddDays(7), a.Today);
            Assert.Equal(a.Today, b.Today);
            a.SaveNow(); b.SaveNow();
            // Both ways, random streams included: the two files are the same career to the last number.
            AssertNone(SaveDiff.Lost(path, copy).Concat(SaveDiff.Lost(copy, path)).Where(d => d.Path != SavedAt).ToList(),
                "playing on and reloading first differ");
        }
        finally { Clean(dir); }
    }

    /// <summary>The comparison itself: each way a save can lose something is found, and an addition isn't a loss.</summary>
    [Fact]
    public void The_comparison_finds_what_a_save_has_lost()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-savediff-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            string Make(string name, string sql)
            {
                var path = Path.Combine(dir, name);
                using var conn = new SqliteConnection($"Data Source={path};Pooling=False");
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = sql;
                cmd.ExecuteNonQuery();
                return path;
            }
            const string rest = """
                CREATE TABLE line(game INTEGER, pts INTEGER); INSERT INTO line VALUES(1, 20), (1, 20), (2, 8);
                CREATE TABLE dropped(id INTEGER PRIMARY KEY); INSERT INTO dropped VALUES(1);
                """;
            var old = Make("old", """
                CREATE TABLE m(key TEXT PRIMARY KEY, value TEXT, note TEXT);
                INSERT INTO m VALUES('job', '{"Code":"FRA","Picks":[1,2],"Setup":"{\"Pace\":96}","None":null,"Map":{"5":1}}', NULL), ('gone', 'x', NULL), ('n', '1.5', 'kept');
                CREATE TABLE empty(id INTEGER PRIMARY KEY);
                """ + rest);
            var more = Make("more", """
                CREATE TABLE m(key TEXT PRIMARY KEY, value TEXT, note TEXT, extra TEXT);
                INSERT INTO m VALUES('n', '1.5', 'kept', 'new'), ('gone', 'x', NULL, NULL), ('job', '{"New":1,"Picks":[1,2,3],"Code":"FRA","None":7,"Map":{"5":1},"Setup":"{\"Pace\":96,\"Press\":true}"}', 'now', NULL);
                CREATE TABLE line(game INTEGER, pts INTEGER, zone INTEGER); INSERT INTO line VALUES(2, 8, 1), (1, 20, 2), (1, 20, 3);
                CREATE TABLE dropped(id INTEGER PRIMARY KEY); INSERT INTO dropped VALUES(1);
                """);
            Assert.Empty(SaveDiff.Lost(old, old));
            Assert.Empty(SaveDiff.Lost(old, more));
            var less = Make("less", """
                CREATE TABLE m(key TEXT PRIMARY KEY, value TEXT);
                INSERT INTO m VALUES('job', '{"Code":null,"Picks":[1],"Map":[{"Id":5}],"Setup":"{\"Pace\":99}"}'), ('n', '1.5');
                CREATE TABLE line(game INTEGER, pts INTEGER); INSERT INTO line VALUES(1, 20), (2, 8);
                """);
            Assert.Equal(new[] { "dropped", "line[1|20]", "m[gone]", "m[job].note", "m[job].value.Code", "m[job].value.Map", "m[job].value.None", "m[job].value.Picks", "m[job].value.Setup.Pace", "m[n].note" },
                SaveDiff.Lost(old, less).Select(d => d.Path).OrderBy(p => p, StringComparer.Ordinal));
            var renamed = Make("renamed", """
                CREATE TABLE m(key TEXT PRIMARY KEY, value TEXT, note TEXT);
                INSERT INTO m VALUES('job', '{"Nation":"FRA","Picks":[1,2],"Setup":"{\"Pace\":96}","None":null,"Map":{"5":1}}', NULL), ('gone', 'x', NULL), ('n', '1.5', 'kept');
                """ + rest);
            Assert.Equal("m[job].value.Code", Assert.Single(SaveDiff.Lost(old, renamed)).Path);
        }
        finally { Clean(dir); }
    }

    /// <summary>One Continue: a day, or the summer's next step.</summary>
    private static void Step(GameSession s) { if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay(); }

    // ---- making the fixtures ---------------------------------------------------------------------------------------

    /// <summary>
    /// Makes the career fixtures with today's code (not a test; it runs only with <c>HW_MAKE_CAREER_FIXTURES=&lt;folder&gt;</c>, a few
    /// minutes in Debug). Named by the VERSION file. When to make new ones: SaveFixtures/README.md.
    /// </summary>
    [Theory]
    [InlineData("pro")]
    [InlineData("abroad")]
    [InlineData("nation")] // and "summer", on its way
    public void Make_the_career_fixtures_when_asked(string kind)
    {
        var folder = Environment.GetEnvironmentVariable("HW_MAKE_CAREER_FIXTURES");
        if (string.IsNullOrEmpty(folder)) return;
        Directory.CreateDirectory(folder);
        var dir = Path.Combine(Path.GetTempPath(), $"hw-make-career-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "career.hwsave");
        const ulong seed = 2026;
        try
        {
            var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
            int club = kind == "abroad" ? world.Competitions.First(c => c.Key == Hardwood.Core.World.Competitions.Spain).Clubs.First(t => t.City.Contains("Madrid")).Id
                : league.Teams.First(t => t.Abbreviation == (kind == "pro" ? "BOS" : "SAS")).Id;
            var s = GameSession.NewGame(seed, club, path);
            if (kind == "nation") { Nation(s, folder); return; }
            // Pro and abroad: the middle of January, the window open, the cup played.
            Until(s, new DateOnly(2027, 1, 12));
            MakeItYours(s);
            Until(s, new DateOnly(2027, 1, 14));
            Pack(s, folder, kind);
        }
        finally { Clean(dir); }
    }

    /// <summary>The Spurs and France, a whole year round: a window, the World Cup, the summer, and the next November's open call-up.</summary>
    private void Nation(GameSession s, string folder)
    {
        Until(s, new DateOnly(2026, 10, 16));
        s.NationalJobState.Offers.Clear();
        s.NationalJobState.Offers.Add(new NationalOffer("FRA", "France", 1, s.Today, s.Today.AddDays(14)));
        Assert.True(s.AcceptNationalOffer("FRA"));
        s.NationalSide!.Tactic.Pace = 96; // your own national plan, not the federation's
        s.ToggleNationalCaptain(s.NationalSide.Roster[0]);
        MakeItYours(s);
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && guard++ < 400) s.AdvanceDay();
        while (s.Offseason!.Phase != OffseasonPhase.FreeAgency && guard++ < 420) s.AdvanceOffseason();
        Pack(s, folder, "summer");
        while (s.Phase == SessionPhase.Offseason && guard++ < 480) s.AdvanceOffseason();
        Assert.True(s.Employed && s.NationalJobState.Code == "FRA", "out of a job: pick another club");
        var window = FibaCalendar.InYear(2027).First(e => e.Kind == FibaEventKind.Window && e.Start.Month == 11);
        Until(s, window.Start.AddDays(-2)); // the test's week fixes the twelve and plays the window's first games
        Assert.Null(s.AssistantCallUp());
        MakeItYours(s);
        Pack(s, folder, "nation");
    }

    private static void Until(GameSession s, DateOnly day) { while (s.Today < day) s.AdvanceDay(); }

    /// <summary>What a coach leaves in a save: a preset, a rotation, a shortlist, a talk, a promise and a bid.</summary>
    private void MakeItYours(GameSession s)
    {
        var team = s.HumanTeam;
        if (team.Tactic.Presets.Count == 0) team.Tactic.Presets.Add(TacticPreset.From(team.Tactic, "Close it out"));
        var five = team.Roster.Where(p => p.Injury == null).OrderByDescending(p => p.CurrentAbility).Take(5).ToList();
        team.DepthChart ??= new DepthChart { Starters = five.Select(p => p.Id).ToList(), MinutesTargets = five.ToDictionary(p => p.Id, _ => 33.3) };
        var others = s.InNabl ? s.League.Teams : s.HumanLeague!.Clubs;
        var wanted = others.Where(t => t != team).SelectMany(t => t.Roster).OrderBy(p => p.CurrentAbility).ThenBy(p => p.Id).ToList();
        if (s.TransferTargets.Count == 0) foreach (var p in wanted.TakeLast(2)) s.ToggleTarget(p);
        var byAbility = team.Roster.OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).ToList();
        _out.WriteLine(s.Talk(byAbility[0], Hardwood.Core.People.TalkTopic.Praise).Reply);
        _out.WriteLine(s.Talk(byAbility[^1], Hardwood.Core.People.TalkTopic.PromiseMinutes).Reply);
        if (s.WindowOpen)
            foreach (var p in wanted.Take(12)) { var r = s.Bid(p, 100_000); _out.WriteLine($"bid {p.Name}: {r.Answer} {r.Text}"); if (s.MyBids.Count >= 2) break; }
    }

    private void Pack(GameSession s, string folder, string kind)
    {
        s.SaveNow();
        SqliteConnection.ClearAllPools();
        var version = File.ReadAllText(Path.Combine(RepoRoot(), "VERSION")).Trim().Split('.');
        var target = Path.Combine(folder, $"career-{kind}-v{version[0]}{int.Parse(version[1], CultureInfo.InvariantCulture):000}.hwsave.gz");
        using (var src = File.OpenRead(s.Save!.Path))
        using (var dst = new GZipStream(File.Create(target), CompressionLevel.SmallestSize))
            src.CopyTo(dst);
        _out.WriteLine($"{target}: {s.HumanTeam.FullName}, {s.Today:yyyy-MM-dd}, {s.Phase}, {new FileInfo(target).Length / 1024.0 / 1024:F1} MB");
    }

    private static string RepoRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, "Hardwood.sln"))) d = d.Parent;
        return d?.FullName ?? throw new DirectoryNotFoundException("the repo's root");
    }
}

/// <summary>Compares two save files by content: what the first one holds that the second doesn't (or holds differently).</summary>
public static class SaveDiff
{
    public readonly record struct Difference(string Path, string What);

    /// <summary>Every table, row, column and JSON key of <paramref name="oldPath"/> that is missing or different in
    /// <paramref name="newPath"/>. What only the new file has (a new table, column or optional field) isn't a difference.</summary>
    public static List<Difference> Lost(string oldPath, string newPath)
    {
        var found = new List<Difference>();
        using var a = Open(oldPath);
        using var b = Open(newPath);
        var there = Tables(b);
        foreach (var table in Tables(a))
        {
            if (!there.Contains(table)) { if (Rows(a, table).Any()) found.Add(new(table, "the table is gone")); continue; }
            var keys = KeyColumns(a, table);
            if (keys.Count == 0) Unkeyed(a, b, table, found);
            else Keyed(a, b, table, keys, found);
        }
        return found;
    }

    private static SqliteConnection Open(string path)
    {
        var c = new SqliteConnection($"Data Source={path};Pooling=False;Mode=ReadOnly");
        c.Open();
        return c;
    }

    private static List<string> Tables(SqliteConnection c)
    {
        var names = new List<string>();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name";
        using var r = cmd.ExecuteReader();
        while (r.Read()) names.Add(r.GetString(0));
        return names;
    }

    private static HashSet<string> Columns(SqliteConnection c, string table)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        using var cmd = c.CreateCommand();
        cmd.CommandText = $"PRAGMA table_info(\"{table}\")";
        using var r = cmd.ExecuteReader();
        while (r.Read()) names.Add(r.GetString(1));
        return names;
    }

    /// <summary>How many rows a table has for each value of a column.</summary>
    public static Dictionary<string, int> Count(string path, string table, string column)
    {
        using var c = Open(path);
        return Rows(c, table).GroupBy(row => row[column] ?? "", StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
    }

    private static List<string> KeyColumns(SqliteConnection c, string table)
    {
        var keys = new List<(int Order, string Name)>();
        using var cmd = c.CreateCommand();
        cmd.CommandText = $"PRAGMA table_info(\"{table}\")";
        using var r = cmd.ExecuteReader();
        while (r.Read()) if (r.GetInt32(5) > 0) keys.Add((r.GetInt32(5), r.GetString(1)));
        return keys.OrderBy(k => k.Order).Select(k => k.Name).ToList();
    }

    /// <summary>A table's rows in the order written, each as column → value (null for NULL).</summary>
    private static IEnumerable<Dictionary<string, string?>> Rows(SqliteConnection c, string table)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = $"SELECT * FROM \"{table}\" ORDER BY rowid";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var row = new Dictionary<string, string?>(StringComparer.Ordinal);
            for (int i = 0; i < r.FieldCount; i++)
                row[r.GetName(i)] = r.IsDBNull(i) ? null : Convert.ToString(r.GetValue(i), CultureInfo.InvariantCulture);
            yield return row;
        }
    }

    private static void Keyed(SqliteConnection a, SqliteConnection b, string table, List<string> keys, List<Difference> found)
    {
        string Key(Dictionary<string, string?> row) => string.Join("|", keys.Select(k => row.GetValueOrDefault(k)));
        var now = Rows(b, table).ToDictionary(Key, StringComparer.Ordinal);
        foreach (var row in Rows(a, table))
        {
            string at = $"{table}[{Key(row)}]";
            if (!now.TryGetValue(Key(row), out var other)) { found.Add(new(at, "the row is gone")); continue; }
            foreach (var (column, value) in row)
            {
                if (!other.TryGetValue(column, out var v)) { found.Add(new($"{at}.{column}", "the column is gone")); continue; }
                if (value != null && value != v) Cell($"{at}.{column}", value, v, found);
            }
        }
    }

    /// <summary>Tables with no key (box lines, playoff games): the same rows, whatever their order.</summary>
    private static void Unkeyed(SqliteConnection a, SqliteConnection b, string table, List<Difference> found)
    {
        var old = Rows(a, table).ToList();
        if (old.Count == 0) return;
        var kept = Columns(b, table);
        foreach (var gone in old[0].Keys.Where(c => !kept.Contains(c))) found.Add(new($"{table}.{gone}", "the column is gone"));
        // A column with nothing in it may be filled now; one that is gone is told once, not once a row.
        var columns = old[0].Keys.Where(c => kept.Contains(c) && old.Any(row => row[c] != null)).ToList();
        string Text(Dictionary<string, string?> row) => string.Join("|", columns.Select(c => row.GetValueOrDefault(c) ?? "null"));
        var left = Rows(b, table).GroupBy(Text, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        foreach (var row in old.Select(Text))
            if (left.GetValueOrDefault(row) > 0) left[row]--;
            else found.Add(new($"{table}[{row}]", "the row is gone"));
    }

    private static void Cell(string at, string old, string? now, List<Difference> found)
    {
        if (now == null) { found.Add(new(at, $"was {Short(old)}, now nothing")); return; }
        if (Json(old) is { } was && Json(now) is { } @is) Walk(at, was, @is, found);
        else found.Add(new(at, $"was {Short(old)}, now {Short(now)}"));
    }

    private static JsonNode? Json(string text)
    {
        if (text.Length == 0 || text[0] is not ('{' or '[')) return null;
        try { return JsonNode.Parse(text); } catch (System.Text.Json.JsonException) { return null; }
    }

    private static void Walk(string at, JsonNode? old, JsonNode? now, List<Difference> found)
    {
        if (old is null) return; // nothing was saved
        if (now is null) { found.Add(new(at, $"was {Short(old.ToJsonString())}, now nothing")); return; }
        if (old is JsonObject o && now is JsonObject n)
        {
            foreach (var (key, value) in o)
                // An empty field is written as null, so its key says the field was there: a missing one is a loss too.
                if (!n.ContainsKey(key)) found.Add(new($"{at}.{key}", $"was {Short(value?.ToJsonString() ?? "null")}, no longer kept"));
                else Walk($"{at}.{key}", value, n[key], found);
        }
        else if (old is JsonArray x && now is JsonArray y)
        {
            // A row of plain numbers may grow at the end (a box line's zones did); any other list keeps its length.
            bool grew = y.Count > x.Count && y.All(v => v?.GetValueKind() == System.Text.Json.JsonValueKind.Number);
            if (x.Count != y.Count && !grew) { found.Add(new(at, $"had {x.Count} entries, now {y.Count}")); return; }
            for (int i = 0; i < x.Count; i++) Walk($"{at}[{i}]", x[i], y[i], found);
        }
        else if (old.ToJsonString() is var was && now.ToJsonString() is var @is && was != @is)
        {
            // Only a string can hold JSON of its own (a program's tactic). Anything else, or a changed kind, is a difference as it is.
            if (old is JsonValue ov && ov.TryGetValue<string>(out var os) && now is JsonValue nv && nv.TryGetValue<string>(out var ns)) Cell(at, os, ns, found);
            else found.Add(new(at, $"was {Short(was)}, now {Short(@is)}"));
        }
    }

    private static string Short(string s) => s.Length <= 60 ? s : s[..57] + "...";
}
