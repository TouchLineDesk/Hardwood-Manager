using System.IO.Compression;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// Run 245 (the rest of Danny's `danny-world-leagues-nov26`): the ABA League's six left-out 2025-26 clubs (20 in all, with
/// two recent members in the Croatian and Macedonian slots, on Saturdays and Mondays to mid-April), VTB's 2026-27 clubs
/// (Avtodor and Dynamo Vladivostok added) and the BAL's Stade Malien in Bamako's made-up slot.
/// </summary>
public class Run245RealClubsTests
{
    private static readonly string[] AbaAdded = { "Bosna", "Ilirija", "Spartak", "Dubai Basketball", "BC Vienna", "U-BT" };

    [Theory]
    [InlineData(31ul)]
    [InlineData(2026ul)]
    public void The_aba_vtb_and_bal_have_their_real_clubs(ulong seed)
    {
        var (league, world) = RealWorldData.NewWorld(seed, players: false);
        var aba = world.Competitions.First(c => c.Key == WorldLeagues.Aba);
        Assert.Equal(20, aba.Clubs.Count);
        foreach (var name in AbaAdded) Assert.Contains(aba.Clubs, t => t.Name == name);
        Assert.Equal(17000, aba.Clubs.Single(t => t.Name == "Dubai Basketball").ArenaCapacity);
        Assert.Equal("BTarena", RealClubs.ArenaOf(aba.Clubs.Single(t => t.Name == "U-BT")));
        // Each club brings its own country's players: Cluj's Romanians have Romanian names, Vienna's are Austrian.
        var cluj = aba.Clubs.Single(t => t.Name == "U-BT");
        Assert.Contains(cluj.Roster, p => p.Nationality == "Romania");
        Assert.All(cluj.Roster.Where(p => p.Nationality == "Romania"), p => Assert.DoesNotContain(p.LastName, new[] { "Johnson", "Williams", "Smith" }));
        Assert.Contains(aba.Clubs.Single(t => t.Name == "BC Vienna").Roster, p => p.Nationality == "Austria");
        // 38 rounds on Saturdays and Mondays, everyone home and away, no club twice on a day, done by mid-April.
        var games = aba.Season.Fixtures.SelectMany(f => new[] { f.HomeId, f.AwayId }).GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());
        Assert.All(aba.Clubs, t => Assert.Equal(38, games[t.Id]));
        // Run 373 (H455): a EuroLeague or EuroCup club's game may move to another day to leave a rest day; every other game keeps its weekday.
        var cup = world.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Continental).SelectMany(c => c.Season.Participants).ToHashSet();
        Assert.All(aba.Season.Fixtures.Where(f => !cup.Contains(f.HomeId) && !cup.Contains(f.AwayId)), f => Assert.Contains(f.Date.DayOfWeek, new[] { DayOfWeek.Saturday, DayOfWeek.Monday }));
        Assert.True(aba.Season.Fixtures.Max(f => f.Date) <= new DateOnly(league.Season + 1, 4, 13));
        Assert.All(aba.Season.Fixtures.SelectMany(f => new[] { (f.Date, f.HomeId), (f.Date, f.AwayId) }).GroupBy(x => x).Where(g => g.Count() > 1), g => Assert.Fail($"{g.Key} plays twice"));

        var vtb = world.Competitions.First(c => c.Key == WorldLeagues.Vtb);
        Assert.Equal(14, vtb.Clubs.Count);
        Assert.Contains(vtb.Clubs, t => t.City == "Saratov" && t.Name == "Avtodor");
        Assert.Contains(vtb.Clubs, t => t.City == "Vladivostok" && t.Name == "Dynamo");
        // Review: the slotted clubs stay, so a save's Nizhny Novgorod keeps its seed (country, arena) by abbreviation.
        Assert.Contains(vtb.Clubs, t => t.City == "Nizhny Novgorod" && RealClubs.Of(t) != null);

        var bal = world.Competitions.First(c => c.Key == WorldLeagues.Africa);
        Assert.Contains(bal.Clubs, t => t.City == "Bamako" && t.Name == "Stade Malien");
        Assert.Single(bal.Clubs, t => RealClubs.Of(t)?.Was == null);

        // No abbreviation is used twice anywhere in the world.
        var abbrs = world.Clubs.Select(t => t.Abbreviation).Concat(league.Teams.Select(t => t.Abbreviation)).ToList();
        Assert.Empty(abbrs.GroupBy(a => a).Where(g => g.Count() > 1).Select(g => g.Key));
        var ids = world.Clubs.Concat(league.Teams).Select(t => t.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void An_older_save_keeps_its_club_count_and_its_made_up_names_turn_real()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"hw-run245-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var old = Path.Combine(dir, "old.hwsave");
            using (var src = new GZipStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "SaveFixtures", CollegeSaveCompatibilityTests.LaunchFixtureName)), CompressionMode.Decompress))
            using (var dst = File.Create(old)) src.CopyTo(dst);
            var launch = GameSession.Load(old);
            Assert.Equal(14, launch.World.Competitions.First(c => c.Key == WorldLeagues.Aba).Clubs.Count);
            var vtb = launch.World.Competitions.First(c => c.Key == WorldLeagues.Vtb).Clubs;
            Assert.Equal(12, vtb.Count);
            // The launch fixture (v0.194) predates the real clubs, so its made-up slots are renamed, as before.
            Assert.Contains(vtb, t => t.City == "Nizhny Novgorod" && RealClubs.Of(t) != null);
            var bal = launch.World.Competitions.First(c => c.Key == WorldLeagues.Africa).Clubs;
            Assert.Contains(bal, t => t.City == "Bamako" && t.Name == "Stade Malien");
            Assert.DoesNotContain(bal, t => t.City == "Bamako" && t.Name == "Stade");
            for (int i = 0; i < 3; i++) launch.AdvanceDay();

            // A new career keeps the added clubs through a save.
            var (probe, _) = RealWorldData.NewWorld(31, 2026);
            var path = Path.Combine(dir, "new.hwsave");
            var s = GameSession.NewGame(31, probe.Teams[0].Id, path);
            for (int i = 0; i < 5; i++) s.AdvanceDay();
            s.SaveNow();
            var reloaded = GameSession.Load(path);
            Assert.Equal(20, reloaded.World.Competitions.First(c => c.Key == WorldLeagues.Aba).Clubs.Count);
            Assert.Equal(14, reloaded.World.Competitions.First(c => c.Key == WorldLeagues.Vtb).Clubs.Count);
            Assert.Equal(0, RealClubs.Rename(reloaded.World, reloaded.League.Teams));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}
