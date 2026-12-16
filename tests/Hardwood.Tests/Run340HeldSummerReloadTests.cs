using Hardwood.Core.International;
using Hardwood.Core.Season;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>H413 (run 340, hunt 63's High): a save and reload while your nation's summer tournament holds the summer must leave
/// last season's table exactly as it was. Promotion and relegation are already done by then, and the load used to count only
/// the games between clubs still in the league, so every club lost its games against the relegated (BOS 53 → 42).</summary>
public class Run340HeldSummerReloadTests
{
    private readonly ITestOutputHelper _out;
    public Run340HeldSummerReloadTests(ITestOutputHelper output) => _out = output;

    private static string Table(GameSession s) =>
        string.Join(" ", s.Standings.All().Select(r => $"{r.Team.Abbreviation}:{r.Wins}-{r.Losses}:{r.PointsFor}-{r.PointsAgainst}"));

    [Fact]
    public void A_held_summer_reloads_with_last_seasons_table_unchanged()
    {
        var dir = Path.Combine(Path.GetTempPath(), "hw-run340-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "career.hwsave");
            var (_, w) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
            var me = w.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech"));
            var s = GameSession.NewGame(31, me.Id, path);
            while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
            Assert.True(s.AcceptNationalOffer(s.NationalJobState.Offers[0].Code));

            int guard = 0;
            while (s.Phase != SessionPhase.Offseason && guard++ < 400) s.AdvanceDay();
            while (s.Offseason!.Phase != OffseasonPhase.FreeAgency && guard++ < 1200) s.AdvanceOffseason();
            var field = WorldCup.Play(s, 2027)!;
            var nation = field.Teams[3];
            var job = s.NationalJobState;
            job.Code = nation.Code; job.Name = nation.Name; job.Picks.Clear(); job.Setup = null; job.Games.Clear();
            // Run 445 (K53): the rosters abroad move the senior strengths that set the U19 World Cup's field, so this nation can
            // be in 2027's youth event too; count its youth twelve as named (YouthPipelineTests covers that call-up).
            foreach (var ev in YouthCups.EventsIn(2027)) (job.EventTwelves ??= new())[YouthCups.KeyOf(ev)] = new();
            s.AdvanceOffseason(); // the summer's business ends; the World Cup holds the summer
            Assert.True(s.InSummerTournament);

            // The case the hunt found: the league has changed under last season's results.
            var inLeague = s.League.Teams.Select(t => t.Id).ToHashSet();
            var gone = s.Results.Values.SelectMany(r => new[] { r.Home.Team, r.Away.Team }).Where(t => !inLeague.Contains(t.Id)).Select(t => t.Abbreviation).Distinct().ToList();
            _out.WriteLine($"Gone down: {string.Join(", ", gone)}");
            Assert.NotEmpty(gone);

            string before = Table(s);
            int winsBefore = s.Standings.All().Sum(r => r.Wins);
            s.SaveNow();
            SqliteConnection.ClearAllPools();
            var copy = Path.Combine(dir, "held.hwsave");
            File.Copy(path, copy);
            var back = GameSession.Load(copy);
            Assert.True(back.InSummerTournament);
            _out.WriteLine($"Wins: {winsBefore} in memory, {back.Standings.All().Sum(r => r.Wins)} after the reload");
            Assert.Equal(before, Table(back));
            // Run 367: your staff's deals read the same year before and after the reload.
            Assert.Equal(s.HumanTeam.Staff.Select(x => (x.Id, s.StaffDealEnds(x))), back.HumanTeam.Staff.Select(x => (x.Id, back.StaffDealEnds(x))));
            Assert.All(s.HumanTeam.Staff, x => Assert.Equal(s.InNabl ? s.League.Season + x.ContractYears : null, s.StaffDealEnds(x)));
            Assert.Equal(s.Results.Count, winsBefore); // every result is in the table once
            foreach (var t in s.League.Teams)
                Assert.Equal(s.Standings.Has(t), back.Standings.Has(t)); // the promoted clubs have no row, as in memory

            // And on the next day of the summer too.
            s.AdvanceOffseason(); back.AdvanceOffseason();
            Assert.Equal(s.Today, back.Today);
            if (s.Phase == SessionPhase.Offseason) Assert.Equal(Table(s), Table(back));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}
