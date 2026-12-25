using System.IO.Compression;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Career ties, step 1 (`docs/career-ties-plan.md`): every player has a home and, if he played college ball, a college;
/// both are kept for his whole career, saved, and shown on his page. Data only: nothing here changes a result.
/// </summary>
public class CareerTiesDataTests
{
    private readonly ITestOutputHelper _out;
    public CareerTiesDataTests(ITestOutputHelper output) => _out = output;

    private static Player P(int id, string nat = "USA", string first = "Jalen", string last = "Storey") =>
        new() { Id = id, FirstName = first, LastName = last, Nationality = nat, BirthDate = new DateOnly(2000, 1, 1) };

    [Fact]
    public void Homes_come_from_what_the_game_knows_and_never_from_a_draw()
    {
        // A player from abroad: his country, no state, no college.
        var es = CareerTies.Of(P(1, "Spain"), null, isReal: false);
        Assert.Null(es.State); Assert.Equal("Spain", es.Home); Assert.Null(es.College); Assert.Equal("", es.Short);
        Assert.Equal("Home: Spain", es.Tip); // no college on record: no line, never a made-up "none"

        // A made-up American with no college past: a state from a fixed hash of his id, the same every time.
        var us = CareerTies.Of(P(4242), null, isReal: false);
        Assert.NotNull(us.State); Assert.False(us.StateKnown);
        Assert.Equal(us, CareerTies.Of(P(4242), null, isReal: false));
        Assert.Equal(CareerTies.HashedState(4242), us.State);
        // Spread over many states, not one.
        Assert.True(Enumerable.Range(1, 400).Select(CareerTies.HashedState).Distinct().Count() > 25);

        // A real American: the real data has no home state, so none is made up.
        var real = CareerTies.Of(P(7, "USA", "Some", "Real"), null, isReal: true);
        Assert.Null(real.State); Assert.Equal("USA", real.Home);
    }

    [Fact]
    public void A_real_player_keeps_his_real_college()
    {
        var (name, school) = Hardwood.Core.RealWorld.RealCollegeHistory.Alumni
            .SelectMany(kv => kv.Value.Select(n => (n, kv.Key))).First(x => CareerTies.RealCollegeOf(x.n) == x.Key);
        var parts = name.Split(' ', 2);
        var r = CareerTies.Of(P(9, "USA", parts[0], parts[1]), null, isReal: true);
        Assert.Equal(school, r.College);
        Assert.Contains($"College: {school}", r.Tip);
        // A made-up namesake is never given it (only a real player is looked up).
        Assert.Null(CareerTies.Of(P(9, "USA", parts[0], parts[1]), null, isReal: false).College);
        // Matched the way real names are matched everywhere (accents, dots and suffixes don't split a man in two).
        Assert.Equal(school, CareerTies.RealCollegeOf(name.ToUpperInvariant()));
    }

    [Fact]
    public void Years_and_lines_read_cleanly()
    {
        var r = new Roots("OH", "USA", "Duke Blue Devils", 12, 2027, 2031, true);
        Assert.Equal("Ohio · Duke Blue Devils", r.Short);
        Assert.Equal("2027-31", r.Years);
        Assert.Equal("Home: Ohio\nCollege: Duke Blue Devils, 2027-31", r.Tip);
        Assert.Equal("since 2027", (r with { To = null }).Years);
        Assert.Equal("until 2031", (r with { From = null }).Years);
        Assert.Equal("", (r with { From = null, To = null }).Years);
        Assert.Equal("Home: Ohio\nCollege: Duke Blue Devils", (r with { From = null, To = null }).Tip);
    }

    /// <summary>A real college world (seed 9, George Mason) from day one to the summer after the first graduation and a reload:
    /// every college player has a tie from day one; a graduate keeps his home state and college once he has left (his
    /// origin and roster spot are gone); the ties survive a save and reload unchanged.</summary>
    [Fact]
    public void A_graduate_keeps_his_home_and_college_after_he_leaves()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(9, 2026, GameSession.DefaultFullSim);
        var me = world.College!.Programs.First(t => t.FullName.StartsWith("George Mason"));
        var dir = Path.Combine(Path.GetTempPath(), $"hw-ties-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "career.hwsave");
        try
        {
            var s = GameSession.NewGame(9, me.Id, path);
            s.Job.Current!.TargetWins = 0;
            var cw = s.World.College!;
            var rostered = cw.Programs.SelectMany(t => t.Roster.Select(p => (p, t))).ToList();
            Assert.All(rostered, x =>
            {
                var tie = cw.Ties[x.p.Id];
                Assert.Equal(x.t.Id, tie.ProgramId);
                Assert.Equal(cw.OriginOf(x.p.Id)!.State, tie.State);
                Assert.Null(tie.To);
            });
            // H813: Americans only: a player from abroad keeps his country as his home, not a state.
            var seniors = rostered.Where(x => x.p.Nationality == "USA" && cw.ClassYearOf(x.p, s.Today)?.Final == true).ToList();
            Assert.NotEmpty(seniors);
            var watched = seniors.Take(40).ToDictionary(x => x.p.Id, x => (State: cw.OriginOf(x.p.Id)!.State, Program: x.t));

            // A college player's page today: his state and his program, "since" his class.
            var (p0, t0) = seniors[0];
            var r0 = s.RootsOf(p0);
            Assert.Equal(cw.OriginOf(p0.Id)!.State, r0.State); Assert.True(r0.StateKnown);
            Assert.Equal(t0.FullName, r0.College); Assert.StartsWith("since ", r0.Years);

            var end = new DateOnly(2027, 7, 15);
            while (s.Today < end && s.Employed)
            {
                if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay();
            }
            Assert.True(s.Employed);
            foreach (var (id, w) in watched)
            {
                Assert.Null(cw.OriginOf(id)); // the origin went with his roster spot
                Assert.DoesNotContain(cw.Programs.SelectMany(t => t.Roster), p => p.Id == id);
                var tie = cw.Ties.GetValueOrDefault(id);
                var p = s.League.AllActivePlayers.Concat(s.League.FreeAgents).Concat(s.League.Retired).Concat(s.World.Players)
                    .Concat(s.Offseason?.Prospects ?? new List<Player>()).FirstOrDefault(x => x.Id == id);
                if (p == null) { Assert.Null(tie); continue; } // left the game entirely: pruned
                Assert.NotNull(tie);
                Assert.Equal(w.State, tie!.State); Assert.Equal(w.Program.Id, tie.ProgramId); Assert.Equal(2027, tie.To);
                var r = s.RootsOf(p);
                Assert.Equal(w.State, r.State); Assert.True(r.StateKnown);
                Assert.Equal(w.Program.FullName, r.College); Assert.EndsWith("-27", r.Years);
                _out.WriteLine($"{p.Name}: {r.Short} ({r.Years}), now {(p.TeamId is { } tid ? s.FindTeam(tid)?.FullName : "no club")}");
            }
            Assert.Contains(watched.Keys, id => cw.Ties.ContainsKey(id));
            // The new class has its ties too.
            Assert.All(cw.Programs.SelectMany(t => t.Roster), p => Assert.True(cw.Ties.ContainsKey(p.Id)));

            s.SaveNow();
            string before = System.Text.Json.JsonSerializer.Serialize(cw.Ties.OrderBy(kv => kv.Key));
            var back = GameSession.Load(path);
            Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(back.World.College!.Ties.OrderBy(kv => kv.Key)));
        }
        finally { SqliteConnection.ClearAllPools(); try { Directory.Delete(dir, true); } catch { } }
    }

    /// <summary>The launch fixture (v0.194.0) has no ties: its college players get theirs from their origins on load, and its
    /// graduates in the pros read their college from the alumni list.</summary>
    [Fact]
    public void An_old_save_fills_its_ties_on_load()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-ties-old-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "career.hwsave");
        try
        {
            using (var src = new GZipStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "SaveFixtures", CollegeSaveCompatibilityTests.LaunchFixtureName)), CompressionMode.Decompress))
            using (var dst = File.Create(path)) src.CopyTo(dst);
            var s = GameSession.Load(path);
            var cw = s.World.College!;
            Assert.All(cw.Programs.SelectMany(t => t.Roster), p => Assert.True(cw.Ties.ContainsKey(p.Id)));
            var grads = cw.Alumni.Where(kv => kv.Value.Year > 0).Select(kv => kv.Key).ToHashSet();
            var pro = s.League.AllActivePlayers.Concat(s.World.Players).FirstOrDefault(p => grads.Contains(p.Id) && !cw.Ties.ContainsKey(p.Id));
            if (pro != null)
            {
                var r = s.RootsOf(pro);
                Assert.Equal(cw.Program(cw.Alumni[pro.Id].ProgramId)!.FullName, r.College);
                _out.WriteLine($"{pro.Name}: {r.Short} ({r.Years})");
            }
        }
        finally { SqliteConnection.ClearAllPools(); try { Directory.Delete(dir, true); } catch { } }
    }
}
