using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;
using Microsoft.Data.Sqlite;

namespace Hardwood.Core.Persistence;

/// <summary>
/// Players as people (save format 8): each NABL player's morale state, each team's chemistry and continuity, and the
/// coach's promises. Saves from before format 8 start everyone content (morale 60, chemistry 60).
/// </summary>
public static class PeopleStore
{
    private sealed record PlayerMood(double Morale, int UnhappyWeeks, bool TradeRequested, DateOnly? LastTalk, DateOnly? DistrustUntil,
        double MoodBoost = 0, DateOnly? BoostUntil = null, string? BoostReason = null, DateOnly? LastLeaderTalk = null,
        int ComplaintStage = 0, DateOnly? ComplaintDate = null);
    private sealed record TeamMood(double Chemistry, Dictionary<int, int> WeeksTogether);

    public static void SavePeople(this SaveFile file, GameSession s)
    {
        using var conn = file.OpenConnection();
        CreateSchema(conn);
        using var tx = conn.BeginTransaction();
        WritePeople(conn, s);
        tx.Commit();
    }

    /// <summary>P1 (run 256): the writes of <see cref="SavePeople"/>, inside the caller's transaction, so
    /// <see cref="SaveAllStore.SaveAll"/> can write all five stores as one. The schema must already exist.</summary>
    internal static void WritePeople(SqliteConnection conn, GameSession s)
    {
        SaveFile.Exec(conn, "DELETE FROM people_meta;");
        // Clubs abroad: the one you coach is always written; the rest only where a mood was left behind (Elsewhere, below).
        var abroad = s.Abroad ? new[] { s.HumanTeam } : Array.Empty<Team>();
        // Run 185: kept to the last bit (they were rounded to 2 places), so a reloaded career makes the same mood-driven
        // choices as the career that saved it (the summer market drew differently after a reload).
        // H451 (run 358, High): a player who leaves the NBA (relegated with his club, sold abroad, between college and the
        // draft) keeps the mood he left with, and so does a relegated club its chemistry. They weren't written, so a reload
        // after a summer put them back to 60 and moved transfer fees and later results.
        var players = s.League.AllActivePlayers.Concat(s.League.FreeAgents).Concat(abroad.SelectMany(t => t.Roster)).Concat(Elsewhere(s).Where(HasMood)).DistinctBy(p => p.Id)
            .ToDictionary(p => p.Id, p => new PlayerMood(p.Morale, p.UnhappyWeeks, p.TradeRequested, p.LastTalk, p.DistrustUntil, p.MoodBoost, p.BoostUntil, p.BoostReason, p.LastLeaderTalk,
                p.ComplaintStage, p.ComplaintDate));
        var teams = s.League.Teams.Concat(abroad).Concat(ClubsElsewhere(s).Where(t => t.Chemistry != PeopleEngine.Neutral || t.WeeksTogether.Count > 0)).DistinctBy(t => t.Id).ToDictionary(t => t.Id, t => new TeamMood(t.Chemistry, t.WeeksTogether));
        SaveFile.Exec(conn, "INSERT INTO people_meta(key, value) VALUES('players', $v)", ("$v", SaveFile.ToJson(players)));
        SaveFile.Exec(conn, "INSERT INTO people_meta(key, value) VALUES('teams', $v)", ("$v", SaveFile.ToJson(teams)));
        SaveFile.Exec(conn, "INSERT INTO people_meta(key, value) VALUES('promises', $v)", ("$v", SaveFile.ToJson(s.Promises)));
        SaveFile.Exec(conn, "INSERT INTO people_meta(key, value) VALUES('history', $v)", ("$v", SaveFile.ToJson(s.MoodHistory)));
        // S3 (run 504): each tired man's tiredness after his last game and its date (fresh men aren't written).
        var tired = Everyone(s).Where(p => (p.Tired > 0 || p.TiredTip > 0) && p.TiredOn != null).DistinctBy(p => p.Id)
            .ToDictionary(p => p.Id, p => new PlayerTired(p.Tired, p.TiredOn!.Value, p.TiredTip));
        SaveFile.Exec(conn, "INSERT INTO people_meta(key, value) VALUES('tired', $v)", ("$v", SaveFile.ToJson(tired)));
        // K110 B (run 581): this season's growth so far (nobody in the summer). An array, not names: about 7,000 men in season.
        var growth = Everyone(s).Where(p => p.Growth != null).DistinctBy(p => p.Id)
            .ToDictionary(p => p.Id, p => new[] { p.Growth!.Grown, p.Growth.Done, p.Growth.Earned, p.Growth.Luck, p.Growth.Roll, p.Growth.MentalWork, p.Growth.PhysicalWork });
        SaveFile.Exec(conn, "INSERT INTO people_meta(key, value) VALUES('growth', $v)", ("$v", SaveFile.ToJson(growth)));
    }

    private sealed record PlayerTired(double Tired, DateOnly On, double Tip = 0);

    /// <summary>S3 (run 504): every player the session can reach (the top league, its free agents, the club abroad, and everyone elsewhere).</summary>
    private static IEnumerable<Player> Everyone(GameSession s) =>
        s.League.AllActivePlayers.Concat(s.League.FreeAgents).Concat(s.Abroad ? s.HumanTeam.Roster : Enumerable.Empty<Player>()).Concat(Elsewhere(s));

    /// <summary>Everyone outside the top league and its free agents: the pyramid, abroad, college, and the summer's draft class.</summary>
    private static IEnumerable<Player> Elsewhere(GameSession s) =>
        s.World.Players.Concat(s.World.College?.Players ?? Enumerable.Empty<Player>()).Concat(s.Offseason?.Prospects ?? Enumerable.Empty<Player>());
    private static IEnumerable<Team> ClubsElsewhere(GameSession s) => s.World.Clubs.Concat(s.World.College?.Programs ?? Enumerable.Empty<Team>());

    /// <summary>Anything but a new player's mood, which a load gives him anyway.</summary>
    private static bool HasMood(Player p) => p.Morale != PeopleEngine.Neutral || p.UnhappyWeeks != 0 || p.TradeRequested || p.LastTalk != null || p.DistrustUntil != null
        || p.MoodBoost != 0 || p.BoostUntil != null || p.BoostReason != null || p.LastLeaderTalk != null || p.ComplaintStage != 0;

    public static void LoadPeople(this SaveFile file, GameSession s)
    {
        using var conn = file.OpenConnection();
        CreateSchema(conn);
        string? Get(string key)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT value FROM people_meta WHERE key = $k";
            cmd.Parameters.AddWithValue("$k", key);
            return cmd.ExecuteScalar() as string;
        }
        if (Get("players") is { } pj && SaveFile.FromJson<Dictionary<int, PlayerMood>>(pj) is { } players)
            // Run 185 (High): the program you coach is saved above (Abroad is true in college) but its players live in the
            // college world, not World.Players, so their morale, unhappy weeks and mood boosts were reset to 60 on every load.
            foreach (var p in s.League.AllActivePlayers.Concat(s.League.FreeAgents).Concat(Elsewhere(s)))
                if (players.TryGetValue(p.Id, out var m))
                {
                    p.Morale = m.Morale; p.UnhappyWeeks = m.UnhappyWeeks; p.TradeRequested = m.TradeRequested;
                    p.LastTalk = m.LastTalk; p.DistrustUntil = m.DistrustUntil;
                    p.MoodBoost = m.MoodBoost; p.BoostUntil = m.BoostUntil; p.BoostReason = m.BoostReason;
                    p.LastLeaderTalk = m.LastLeaderTalk;
                    p.ComplaintStage = m.ComplaintStage; p.ComplaintDate = m.ComplaintDate; // K37 A (run 442); older saves: none
                }
        if (Get("teams") is { } tj && SaveFile.FromJson<Dictionary<int, TeamMood>>(tj) is { } teams)
            foreach (var t in s.League.Teams.Concat(ClubsElsewhere(s)))
                if (teams.TryGetValue(t.Id, out var m)) { t.Chemistry = m.Chemistry; t.WeeksTogether = m.WeeksTogether ?? new(); }
        // S3 (run 504): older saves have no key, and everyone starts fresh.
        if (Get("tired") is { } tdj && SaveFile.FromJson<Dictionary<int, PlayerTired>>(tdj) is { } tired)
            foreach (var p in Everyone(s))
                if (tired.TryGetValue(p.Id, out var t)) { p.Tired = t.Tired; p.TiredOn = t.On; p.TiredTip = t.Tip; }
        // K110 B (run 581): older saves have no key; what is left of the year is spread over the months left.
        if (Get("growth") is { } gj && SaveFile.FromJson<Dictionary<int, double[]>>(gj) is { } growth)
            foreach (var p in Everyone(s))
                if (growth.TryGetValue(p.Id, out var g) && g.Length >= 7) p.Growth = new((int)g[0], g[1], g[2], g[3], g[4]) { MentalWork = g[5], PhysicalWork = g[6] };
        if (Get("promises") is { } prj && SaveFile.FromJson<List<Promise>>(prj) is { } promises)
        {
            s.Promises.Clear();
            s.Promises.AddRange(promises);
        }
        if (Get("history") is { } hj && SaveFile.FromJson<List<MoodSnapshot>>(hj) is { } history)
        {
            s.MoodHistory.Clear();
            s.MoodHistory.AddRange(history);
        }
    }

    internal static void CreateSchema(SqliteConnection conn) =>
        SaveFile.Exec(conn, "CREATE TABLE IF NOT EXISTS people_meta(key TEXT PRIMARY KEY, value TEXT);");
}
