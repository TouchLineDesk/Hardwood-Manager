using Hardwood.Core.Diagnostics;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Microsoft.Data.Sqlite;

namespace Hardwood.Core.Persistence;

/// <summary>
/// Run 369 (`danny-start-settings-mockup-dec5`): what the start screen shows of a career without loading it: the club, the league,
/// the record and place, the next game and what waits in the Inbox. Written with every save as the optional meta value
/// <c>save_card</c>; a save from before v0.356.0 has none, so its card has the club (when its table has it) and the date only.
/// Takes no random numbers and changes nothing in the career.
/// </summary>
public sealed record SaveCard
{
    public int TeamId { get; init; }
    public string City { get; init; } = "";
    public string Name { get; init; } = "";
    public string Abbreviation { get; init; } = "";
    public string Primary { get; init; } = "#3A4250";
    public string Secondary { get; init; } = "#C8CDD6";
    public int LogoStyle { get; init; }
    public bool Employed { get; init; } = true;
    public bool IsCollege { get; init; }
    public string Coach { get; init; } = "";
    /// <summary>"ACC", "NBA", "Liga ACB" ("" in an older save).</summary>
    public string League { get; init; } = "";
    /// <summary>The career's season, counted from its first (0: not known).</summary>
    public int SeasonNo { get; init; }
    public string Record { get; init; } = "";
    /// <summary>"2nd in the ACC" ("" before the first game).</summary>
    public string Place { get; init; } = "";
    /// <summary>"vs Duke, Wed, Feb 26" ("" with no game drawn).</summary>
    public string Next { get; init; } = "";
    /// <summary>The questions that hold the game.</summary>
    public int Waiting { get; init; }
    public DateOnly Today { get; init; }

    public const string Key = "save_card";
    /// <summary>The season every career starts in (the real world's first).</summary>
    public const int FirstSeason = 2026;

    /// <summary>The club as a crest and a name: not one of the career's teams.</summary>
    public Team? Club() => City.Length == 0 && Name.Length == 0 ? null
        : new Team { Id = TeamId, City = City, Name = Name, Abbreviation = Abbreviation, Division = "", PrimaryColor = Primary, SecondaryColor = Secondary, LogoStyle = LogoStyle };

    public static SaveCard Of(GameSession s)
    {
        var t = s.HumanTeam;
        var card = new SaveCard
        {
            TeamId = t.Id, City = t.City, Name = t.Name, Abbreviation = t.Abbreviation, Primary = t.PrimaryColor, Secondary = t.SecondaryColor, LogoStyle = t.LogoStyle,
            Employed = s.Employed, IsCollege = s.InCollege, Coach = s.Coach.Name, Today = s.Today, SeasonNo = Math.Max(1, s.League.Season - FirstSeason + 1),
        };
        if (!s.Employed) return card;
        var rec = s.MyRecord;
        string league = s.InCollege ? s.MyConference?.Short ?? "College basketball" : s.InNabl ? Names.Brand.TopShort : s.HumanLeagueName;
        int rank = rec.Games > 0 ? s.MyRank : 0;
        string table = s.InCollege ? league : s.MyTableName;
        return card with
        {
            League = league, Record = $"{rec.Wins}-{rec.Losses}", Place = rank > 0 ? $"{Ord(rank)} in the {table}" : "",
            Next = s.NextClubGame is { } g ? $"{g.Versus(s.InCollege ? g.Opponent.City : g.Opponent.FullName)}, {g.Date:ddd, MMM d}" : "",
            Waiting = s.WaitingQuestions().Count,
        };
    }

    private static string Ord(int n) => n + ((n % 100) is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

    /// <summary>Written inside the save's transaction. A card that can't be made never stops a save.</summary>
    internal static void Write(SqliteConnection conn, GameSession s)
    {
        SaveCard card;
        try { card = Of(s); }
        catch (Exception e) { Log.Caught("SaveCard.Of", e); return; }
        SaveFile.Exec(conn, "INSERT OR REPLACE INTO meta(key, value) VALUES($k, $v)", ("$k", Key), ("$v", SaveFile.ToJson(card)));
    }

    /// <summary>The card of the save at <paramref name="path"/>, read without changing the file; null when the file can't be read.</summary>
    public static SaveCard? Read(string path)
    {
        if (SaveBackups.InGameDay(path) is not { } day) return null;
        try
        {
            var cs = new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString();
            using var conn = new SqliteConnection(cs);
            conn.Open();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT value FROM meta WHERE key = $k";
                cmd.Parameters.AddWithValue("$k", Key);
                if (cmd.ExecuteScalar() is string json && SaveFile.FromJson<SaveCard>(json) is { } kept) return kept with { Today = day };
            }
            int id;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT human_team_id FROM session WHERE id = 1";
                id = Convert.ToInt32(cmd.ExecuteScalar());
            }
            var card = new SaveCard { TeamId = id, Today = day };
            foreach (var table in new[] { "team", "world_team" })
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = $"SELECT city, name, abbr, primary_color, secondary_color, logo_style FROM {table} WHERE id = $id";
                cmd.Parameters.AddWithValue("$id", id);
                using var r = cmd.ExecuteReader();
                if (r.Read())
                    return card with { City = r.GetString(0), Name = r.GetString(1), Abbreviation = r.GetString(2), Primary = r.GetString(3), Secondary = r.GetString(4), LogoStyle = r.GetInt32(5), League = table == "team" ? Names.Brand.TopShort : "" };
            }
            // A college program isn't in either table; the real ones are numbered in their data's order.
            int n = id - Hardwood.Core.College.CollegeWorld.FirstId;
            if (n >= 0 && n < Hardwood.Core.RealWorld.RealColleges.Programs.Count)
            {
                var p = Hardwood.Core.RealWorld.RealColleges.Programs[n];
                return card with { City = p.School, Name = p.Nickname, Abbreviation = Hardwood.Core.RealWorld.RealColleges.Abbreviations()[p.School], Primary = p.Primary, Secondary = p.Secondary, IsCollege = true };
            }
            return card;
        }
        catch (Exception e) { Log.Caught("SaveCard.Read", e); return new SaveCard { Today = day }; }
    }

    /// <summary>The careers in a folder, newest first by the file's clock: no backups and no damaged copies.</summary>
    public static List<(string Path, DateTime Saved)> Careers(string folder)
    {
        if (!Directory.Exists(folder)) return new();
        return Directory.EnumerateFiles(folder, "*.hwsave").Where(f => !SaveBackups.IsBackup(f) && !Path.GetFileNameWithoutExtension(f).EndsWith(".damaged", StringComparison.OrdinalIgnoreCase))
            .Select(f => (f, File.GetLastWriteTime(f))).OrderByDescending(x => x.Item2).ToList();
    }
}
