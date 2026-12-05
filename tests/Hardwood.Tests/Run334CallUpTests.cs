using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// N2 (run 334, `claude/national-team-manager-plan.md`): call-ups as an event. Two weeks before a window your nation plays, the
/// federation names sixteen; you choose the twelve until the day before it opens; a hurt pick withdraws and a standby player
/// takes his place; being called up lifts a player, being cut stings. A window's call-up never touches the summer twelve.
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
    public void A_window_call_up_opens_two_weeks_before_and_fixes_the_twelve_on_the_deadline()
    {
        var s = SpursWithFrance();
        var job = s.NationalJobState;
        var summerPicks = job.Picks.ToList();
        var wemby = s.HumanTeam.Roster.First(p => p.Name.Contains("Wembanyama"));
        Assert.Contains(wemby.Id, summerPicks);
        var window = FibaCalendar.InYear(2026).First(e => e.Kind == FibaEventKind.Window && e.Start.Month == 11);
        var named = window.Start.AddDays(-CallUps.WindowNotice);

        while (s.Today < named.AddDays(-1)) s.AdvanceDay();
        Assert.Null(s.MyCallUp);
        while (s.Today < named) s.AdvanceDay();
        // The day's end opens it (the hook runs after the day is played): step once more if it isn't open yet.
        if (s.MyCallUp == null) s.AdvanceDay();
        var c = s.MyCallUp!;
        _out.WriteLine($"{s.Today}: {s.Inbox[0].Title}\n{s.Inbox[0].Body}");
        Assert.False(c.Summer);
        Assert.Equal("the November window", c.Event);
        Assert.Equal(window.Start.AddDays(-1), c.Deadline);
        Assert.Equal(NationalCallUp.Max, c.Provisional.Count);
        Assert.Equal(NationalTeams.SquadSize, c.Twelve.Count);
        Assert.DoesNotContain(wemby.Id, c.Provisional); // NBA clubs keep their players for the windows
        Assert.StartsWith("France: 16 called up for the November window", s.Inbox.First(m => m.Title.Contains("called up")).Title);
        // The pages show the call-up's twelve; the summer twelve is untouched.
        Assert.Equal(c.Twelve.OrderBy(i => i), s.NationalSide!.Roster.Select(p => p.Id).OrderBy(i => i));
        Assert.Equal(summerPicks, job.Picks);
        Assert.Contains(s.MyNationHeld, x => x.Player == wemby);

        // Called up: a lift.
        var people = s.World.Clubs.SelectMany(t => t.Roster).Concat(s.League.Teams.SelectMany(t => t.Roster)).ToDictionary(p => p.Id);
        var standby = c.Provisional.First(id => !c.Twelve.Contains(id));
        Assert.Equal(CallUps.CalledUpLift, people[standby].International!.Effect);
        Assert.StartsWith("Called up by France", people[standby].International!.Reason);

        // Choose: drop one of the twelve, pick the standby; a full twelve refuses another; release a standby player.
        var dropped = c.Twelve[^1];
        Assert.Equal("Your twelve is full: drop someone first.", s.ToggleCallUpPick(standby));
        Assert.Null(s.ToggleCallUpPick(dropped));
        Assert.Null(s.ToggleCallUpPick(standby));
        Assert.Contains(standby, c.Twelve);
        Assert.DoesNotContain(dropped, c.Twelve);
        Assert.Contains(dropped, c.Provisional);
        Assert.Equal("Drop him from the twelve first.", s.ReleaseFromCallUp(standby));
        var released = c.Provisional.First(id => !c.Twelve.Contains(id) && id != dropped);
        Assert.Null(s.ReleaseFromCallUp(released));
        Assert.Equal(NationalCallUp.Max - 1, c.Provisional.Count);
        Assert.Equal(summerPicks, job.Picks);

        // A pick is hurt before the deadline: he withdraws, a standby player goes.
        var hurt = c.Twelve.First(id => people.ContainsKey(id));
        people[hurt].Injury = new Injury { Name = "Hamstring strain", Severity = InjurySeverity.Moderate, Occurred = s.Today, ReturnDate = window.End.AddDays(10) };
        while (s.Today < c.Deadline) s.AdvanceDay();
        if (!c.Final) s.AdvanceDay();
        Assert.True(c.Final);
        var final = s.Inbox.First(m => m.Title == "France's twelve for the November window");
        _out.WriteLine($"{final.Date}: {final.Title}\n{final.Body}");
        Assert.Equal(NationalTeams.SquadSize, c.Twelve.Count);
        Assert.DoesNotContain(hurt, c.Twelve);
        var w = Assert.Single(c.Withdrawn, x => x.PlayerId == hurt);
        Assert.Contains("hamstring strain", final.Body);
        Assert.Contains($"{w.ReplacedName} takes his place", final.Body);
        Assert.NotEmpty(c.Cut);
        Assert.Contains("Cut: ", final.Body);
        Assert.Equal(CallUps.CutHit, people[c.Cut[0]].International!.Effect);
        // Fixed: no more changes until it's over.
        Assert.Equal("The twelve for the November window are named.", s.ToggleCallUpPick(c.Twelve[0]));

        // The window is played with the twelve; then the call-up is over and the summer twelve still stands.
        var twelve = c.Twelve.ToList();
        while (s.Today <= window.End) s.AdvanceDay();
        Assert.Null(s.MyCallUp);
        Assert.Equal(summerPicks, job.Picks);
        var played = s.Inbox.Where(m => m.Title.StartsWith("France beat") || m.Title.StartsWith("France lost")).ToList();
        _out.WriteLine(string.Join("\n", played.Select(m => m.Title)));
        Assert.NotEmpty(played);
        var rec = s.World.International.Windows.Last();
        Assert.Contains(rec.Games, g => g.Home == "FRA" || g.Away == "FRA");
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
            var standby = c.Provisional.First(id => !c.Twelve.Contains(id));
            Assert.Null(s.ToggleCallUpPick(c.Twelve[^1]));
            Assert.Null(s.ToggleCallUpPick(standby));
            s.SaveNow();
            SqliteConnection.ClearAllPools();
            var copy = Path.Combine(dir, "copy.hwsave");
            File.Copy(path, copy);
            var back = GameSession.Load(copy);
            var b = back.MyCallUp!;
            Assert.Equal(c.Key, b.Key);
            Assert.Equal(c.Provisional, b.Provisional);
            Assert.Equal(c.Twelve, b.Twelve);
            Assert.Equal(c.Deadline, b.Deadline);
            Assert.Equal(s.NationalJobState.CallUpLines, back.NationalJobState.CallUpLines);
            var p = back.World.Clubs.SelectMany(t => t.Roster).Concat(back.League.Teams.SelectMany(t => t.Roster)).First(x => x.Id == standby);
            Assert.StartsWith("Called up by France", p.International!.Reason);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}
