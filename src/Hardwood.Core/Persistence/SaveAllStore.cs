using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Core.Persistence;

/// <summary>
/// P1 (run 256, Danny's Nov 29 platform note): the whole save as one SQLite transaction. Each store used to open its own
/// connection and commit on its own, so a crash or power cut between two of them left a file that loaded with no error but
/// mixed today's league with last week's world, people or career. Now the five stores write on one connection inside one
/// transaction and commit together: a failure anywhere rolls the file back to the previous save. What is written, and in
/// what order, is unchanged.
/// </summary>
public static class SaveAllStore
{
    public static void SaveAll(this SaveFile file, GameSession s, IEnumerable<PlayerSeasonStats>? seasonStats, IEnumerable<Player>? prospects,
                               IEnumerable<Player>? overseas, IEnumerable<Team>? worldClubs, IEnumerable<Player>? college)
    {
        using var conn = file.OpenForSave();
        // The tables first, outside the transaction, as each store did on its own.
        SaveFile.CreateSchema(conn);
        SessionStore.CreateSchema(conn);
        WorldStore.CreateSchema(conn);
        PeopleStore.CreateSchema(conn);
        CareerStore.CreateSchema(conn);
        using var tx = conn.BeginTransaction();
        using var rows = SaveRows.Keep(conn);   // run 611: let go of before the transaction and the connection
        SaveFile.WriteLeague(conn, s.League, seasonStats, prospects, overseas, worldClubs, college);
        file.AfterStoreWrite?.Invoke("league");
        SessionStore.WriteSession(conn, s);
        file.AfterStoreWrite?.Invoke("session");
        WorldStore.WriteWorld(conn, s.World);
        file.AfterStoreWrite?.Invoke("world");
        PeopleStore.WritePeople(conn, s);
        file.AfterStoreWrite?.Invoke("people");
        CareerStore.WriteCareer(conn, s);
        SaveCard.Write(conn, s);   // run 369: the start screen's card of this career
        file.AfterStoreWrite?.Invoke("career");
        tx.Commit(); // disposing an uncommitted transaction rolls it back
    }
}
