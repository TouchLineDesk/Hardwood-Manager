using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// N2 (run 334): the call-up's pure rules (an older save's open sixteen still works by them) and its reload. Since run 366 you name
/// the twelve from every eligible player: <see cref="Run366InternationalTests"/>.
/// </summary>
public class Run334CallUpTests
{
    private readonly ITestOutputHelper _out;
    public Run334CallUpTests(ITestOutputHelper output) => _out = output;

    private static GameSession SpursWithFrance(string? save = null)
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var s = GameSession.NewGame(2026, league.Teams.First(t => t.Abbreviation == "SAS").Id, save);
        while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
        var job = s.NationalJobState;
        job.Offers.Clear();
        job.Offers.Add(new NationalOffer("FRA", "France", 1, s.Today, s.Today.AddDays(14)));
        Assert.True(s.AcceptNationalOffer("FRA"));
        return s;
    }

    [Fact]
    public void Rules_name_sixteen_with_your_picks_and_fix_twelve_with_a_withdrawal()
    {
        var pool = Enumerable.Range(1, 20).Select(i => new NationalPick(
            new Player { Id = i, FirstName = "P", LastName = $"{i}", CurrentAbility = 200 - i, PrimaryPosition = (Position)(i % 5) }, null, false, 25)).ToList();
        var (prov, twelve) = CallUps.Name(pool, new[] { 18, 3 });
        Assert.Equal(NationalCallUp.Max, prov.Count);
        Assert.Equal(NationalTeams.SquadSize, twelve.Count);
        Assert.Contains(18, twelve); // your pick, though the federation wouldn't
        Assert.All(twelve, id => Assert.Contains(id, prov));
        Assert.Equal(prov.OrderBy(id => id), prov); // best first

        var c = new NationalCallUp { Provisional = prov, Twelve = twelve };
        var hurt = twelve[0];
        var available = pool.Where(x => x.Player.Id != hurt).ToList();
        var (fixedTwelve, withdrawn) = CallUps.Fix(c, available, id => ($"P {id}", "ankle sprain"));
        Assert.Equal(NationalTeams.SquadSize, fixedTwelve.Count);
        var w = Assert.Single(withdrawn);
        Assert.Equal(hurt, w.PlayerId);
        Assert.NotNull(w.ReplacedBy);
        Assert.Contains(w.ReplacedBy!.Value, prov); // a standby player, not a stranger
        Assert.DoesNotContain(hurt, fixedTwelve);

        // Review: a short twelve is previewed from the standby players first, as the deadline will fill it.
        var eleven = twelve.Skip(1).ToList();
        var preview = NationalTeams.Chosen(pool, eleven, prov).Select(x => x.Player.Id).ToList();
        Assert.Equal(NationalTeams.SquadSize, preview.Count);
        Assert.All(preview, id => Assert.Contains(id, prov));

        // Review: a save without a call-up writes no new keys.
        var json = Hardwood.Core.Persistence.SaveFile.ToJson(new NationalCoaching { Code = "FRA", Name = "France" });
        Assert.DoesNotContain("CallUp", json);
        var withLines = new NationalCoaching { Code = "FRA" };
        withLines.CallUpLines.Add(new CallUpLine(7, "Called up", 2, new DateOnly(2026, 11, 9), new DateOnly(2026, 12, 2)));
        var back = Hardwood.Core.Persistence.SaveFile.FromJson<NationalCoaching>(Hardwood.Core.Persistence.SaveFile.ToJson(withLines))!;
        Assert.Equal(withLines.CallUpLines, back.CallUpLines);
    }

    [Fact]
    public void An_open_call_up_survives_a_reload()
    {
        var dir = Path.Combine(Path.GetTempPath(), "hw-run334-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "career.hwsave");
            var s = SpursWithFrance(path);
            var window = FibaCalendar.InYear(2026).First(e => e.Kind == FibaEventKind.Window && e.Start.Month == 11);
            while (s.MyCallUp == null && s.Today < window.Start) s.AdvanceDay();
            var c = s.MyCallUp!;
            Assert.Null(s.AssistantCallUp());
            Assert.Null(s.ToggleCallUpPick(c.Twelve[^1]));
            Assert.Null(s.ToggleCallUpPick(s.CallUpPool()![40].Player.Id));
            Assert.Null(s.ConfirmCallUp());
            s.SaveNow();
            SqliteConnection.ClearAllPools();
            var copy = Path.Combine(dir, "copy.hwsave");
            File.Copy(path, copy);
            var back = GameSession.Load(copy);
            var b = back.MyCallUp!;
            Assert.Equal(c.Key, b.Key);
            Assert.True(b.Confirmed);
            Assert.True(back.CallUpReady);
            Assert.Equal(c.Twelve, b.Twelve);
            Assert.Equal(c.Deadline, b.Deadline);
            Assert.Equal(s.NationalJobState.CallUpLines, back.NationalJobState.CallUpLines);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}
