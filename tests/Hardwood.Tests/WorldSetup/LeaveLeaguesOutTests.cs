using Avalonia.Controls;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.WorldSetup;

/// <summary>Run 461 (`danny-choices-dec16`, world setup options part 2; `danny-world-setup-fm-dec5`): a new career can leave
/// out the leagues abroad that send no club to a cup. The rest of the world is built exactly as before.</summary>
public class LeaveLeaguesOutTests
{
    private readonly ITestOutputHelper _out;
    public LeaveLeaguesOutTests(ITestOutputHelper output) => _out = output;

    private static string Path_() => Path.Combine(Path.GetTempPath(), $"hw-461-{Guid.NewGuid():N}.hwsave");
    private static CompetitionProfile P(string key) => Competitions.All.Single(p => p.Key == key);

    [Fact]
    public void Only_leagues_that_feed_no_cup_can_be_left_out()
    {
        Assert.True(GameWorld.CanLeaveOut(P(WorldLeagues.Japan)));
        Assert.True(GameWorld.CanLeaveOut(P(Competitions.Australia)));
        Assert.True(GameWorld.CanLeaveOut(P(Competitions.China)));
        Assert.False(GameWorld.CanLeaveOut(P(Competitions.Spain)));        // the EuroLeague and the EuroCup
        Assert.False(GameWorld.CanLeaveOut(P(WorldLeagues.Lithuania)));
        Assert.False(GameWorld.CanLeaveOut(P(WorldLeagues.Brazil)));       // the Americas cup
        Assert.False(GameWorld.CanLeaveOut(P(WorldLeagues.EuroCup)));
        Assert.All(UsaPyramid.LowerTiers, k => Assert.False(GameWorld.CanLeaveOut(P(k))));
        var leaving = Competitions.Current.Where(GameWorld.CanLeaveOut).Select(p => p.Name).ToList();
        _out.WriteLine(string.Join(", ", leaving));
        Assert.InRange(leaving.Count, 5, 15);
    }

    [Fact]
    public void A_world_without_two_leagues_is_otherwise_the_same_world_and_keeps_through_a_reload()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        int bos = probe.Teams.First(t => t.Abbreviation == "BOS").Id;
        string a = Path_(), b = Path_();
        try
        {
            var full = GameSession.NewGame(2026, bos, a);
            var s = GameSession.NewGame(2026, bos, b, leftOut: new[] { WorldLeagues.Japan, Competitions.Australia, Competitions.Spain });
            Assert.Equal(new[] { Competitions.Australia, WorldLeagues.Japan }, s.World.LeftOut.OrderBy(k => k));
            Assert.DoesNotContain(s.World.Competitions, c => c.Key is WorldLeagues.Japan or Competitions.Australia);
            Assert.Contains(s.World.Competitions, c => c.Key == Competitions.Spain);   // feeds a cup: refused
            Assert.DoesNotContain(WorldLeagues.Japan, s.World.Levels.Keys);
            int gone = full.World.Competitions.Where(c => c.Key is WorldLeagues.Japan or Competitions.Australia).Sum(c => c.Clubs.Count);
            Assert.Equal(full.World.Clubs.Count() - gone, s.World.Clubs.Count());
            // Everything else is the same world: every club's roster, the cups' fields and the NBA.
            foreach (var c in s.World.Competitions)
            {
                var twin = full.World.Competitions.Single(x => x.Key == c.Key);
                Assert.Equal(twin.Season.Participants, c.Season.Participants);
                Assert.Equal(twin.Clubs.SelectMany(t => t.Roster).Select(p => (p.Id, p.CurrentAbility)), c.Clubs.SelectMany(t => t.Roster).Select(p => (p.Id, p.CurrentAbility)));
            }
            Assert.Equal(full.League.Teams.SelectMany(t => t.Roster).Select(p => p.Id), s.League.Teams.SelectMany(t => t.Roster).Select(p => p.Id));
            var note = s.Inbox.Single(m => m.Title == "About this world").Body;
            _out.WriteLine(s.LeftOutLine());
            Assert.Contains("Left out of this world", note);
            Assert.Contains("Japan", note);
            Assert.DoesNotContain("Left out", full.Inbox.Single(m => m.Title == "About this world").Body);

            // Two months on (a FIBA window included), saved and loaded: still without them.
            for (int i = 0; i < 60; i++) s.AdvanceDay();
            s.SaveNow();
            var again = GameSession.Load(b);
            Assert.Equal(s.World.LeftOut, again.World.LeftOut);
            Assert.DoesNotContain(again.World.Competitions, c => c.Key == WorldLeagues.Japan);
            Assert.Equal(s.World.Clubs.Count(), again.World.Clubs.Count());
            Assert.Empty(full.World.LeftOut);
        }
        finally { foreach (var p in new[] { a, b }) { File.Delete(p); Hardwood.Core.Persistence.SaveBackups.DeleteFor(p); } }
    }

    [Fact]
    public void The_league_of_the_team_picked_stays_in()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        int club = world.Competitions.Single(c => c.Key == WorldLeagues.Japan).Clubs[0].Id;
        var path = Path_();
        try
        {
            var s = GameSession.NewGame(31, club, path, leftOut: new[] { WorldLeagues.Japan, Competitions.China });
            Assert.Contains(s.World.Competitions, c => c.Key == WorldLeagues.Japan);
            Assert.Equal(new[] { Competitions.China }, s.World.LeftOut);
            Assert.Equal(club, s.HumanTeam.Id);
        }
        finally { File.Delete(path); Hardwood.Core.Persistence.SaveBackups.DeleteFor(path); }
    }
}

/// <summary>Run 461: the "−" on a nation's row and card leaves it out of the new career's world.</summary>
[Collection(SharedUiState.Name)]
public class LeaveLeaguesOutUiTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Leave_a_nation_out_save_the_setup_and_start_without_it()
    {
        using var d = new Run369StartSettingsTests.Desk();
        var vm = d.Open(); var start = (StartViewModel)vm.CurrentPage!;
        start.OpenNewCommand.Execute(null); start.Presets[0].Go.Execute(null); start.Step = 4; d.Settle();
        var japan = start.Nations.Single(n => n.Id == WorldLeagues.Japan);
        var spain = start.Nations.Single(n => n.Id == Competitions.Spain);
        var usa = start.Nations.Single(n => n.IsUsa);
        Assert.True(japan.Removable); Assert.Equal("", japan.RemoveWhy);
        Assert.False(spain.Removable); Assert.Contains("so it stays", spain.RemoveWhy);
        Assert.False(usa.Removable); Assert.Contains("up and down", usa.RemoveWhy);
        Assert.False(usa.ToggleOutCommand.CanExecute(null));
        string before = start.PlayerTotal;

        japan.ToggleOutCommand.Execute(null); d.Settle();
        Assert.True(japan.IsOut);
        Assert.Equal("Left out", japan.Why); Assert.Equal("—", japan.Players); Assert.Equal("+", japan.RemoveGlyph);
        Assert.False(japan.FullCommand.CanExecute(null));
        Assert.Contains("Japan", start.PlayerNote);
        Assert.NotEqual(before, start.PlayerTotal);
        Assert.Contains(WorldLeagues.Japan, start.LeftOutKeys());
        // Review: the tip says which national teams would be left too few players (measured on the preview world).
        var korea = start.Nations.Single(n => n.Id == WorldLeagues.Korea);
        Assert.Contains("Korea", korea.RemoveTip);
        Assert.Contains("drop out of FIBA events", korea.RemoveTip);
        d.Named<ScrollViewer>("NationScroll").ScrollToEnd(); d.Settle();
        d.Sizes("step4-left-out");
        start.OpenLeaguesCommand.Execute(null); d.Settle();
        d.Sizes("step4-left-out-cards");
        start.CloseDialogsCommand.Execute(null); d.Settle();

        // A saved setup keeps it; putting it back and loading leaves it out again.
        start.SaveSetupCommand.Execute(null); d.Settle();
        Assert.Contains("1 league left out", start.SetupNote);
        japan.ToggleOutCommand.Execute(null); d.Settle();
        Assert.False(japan.IsOut); Assert.Empty(start.LeftOutKeys());
        start.LoadSetupCommand.Execute(null); d.Settle();
        Assert.True(start.Nations.Single(n => n.Id == WorldLeagues.Japan).IsOut);

        Assert.True(start.CanStart, start.NotReady);
        start.StartCareerCommand.Execute(null); d.Settle();
        Assert.True(vm.Session != null, start.Status);
        Assert.DoesNotContain(vm.Session!.World.Competitions, c => c.Key == WorldLeagues.Japan);
        Assert.Equal(new[] { WorldLeagues.Japan }, vm.Session.World.LeftOut);
        Assert.True(d.Problems.Count == 0, string.Join("\n", d.Problems));
    }
}

/// <summary>Run 461 (review): every league that can go, gone at once, played to the summer; the national teams it leaves.</summary>
public class LeaveEveryLeagueOutTests
{
    private readonly ITestOutputHelper _out;
    public LeaveEveryLeagueOutTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Every_league_that_can_go_gone_to_the_summer()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        int bos = probe.Teams.First(t => t.Abbreviation == "BOS").Id;
        var all = Competitions.Current.Where(GameWorld.CanLeaveOut).Select(p => p.Key).ToList();
        string a = Path.Combine(Path.GetTempPath(), $"hw-461-{Guid.NewGuid():N}.hwsave"), b = Path.Combine(Path.GetTempPath(), $"hw-461-{Guid.NewGuid():N}.hwsave");
        try
        {
            var full = GameSession.NewGame(2026, bos, a);
            var s = GameSession.NewGame(2026, bos, b, leftOut: all);
            Assert.Equal(all.Count, s.World.LeftOut.Count);
            var before = Hardwood.Core.International.NationalTeams.Build(full).Select(t => t.Nation.Code).ToHashSet();
            var after = Hardwood.Core.International.NationalTeams.Build(s).Select(t => t.Nation.Code).ToHashSet();
            _out.WriteLine($"national teams {before.Count} -> {after.Count}; gone: {string.Join(", ", before.Except(after))}");
            Assert.Contains("drops out of FIBA events", s.LeftOutLine());
            Assert.Contains("KOR", before.Except(after));   // the KBL is nearly all of Korea's players
            int guard = 0;
            while (s.Phase != SessionPhase.Offseason && guard++ < 400) s.AdvanceDay();
            Assert.Equal(SessionPhase.Offseason, s.Phase);
            s.SaveNow();
            var again = GameSession.Load(b);
            Assert.Equal(s.World.LeftOut, again.World.LeftOut);
            Assert.DoesNotContain(again.World.Competitions, c => all.Contains(c.Key));
        }
        finally { foreach (var p in new[] { a, b }) { File.Delete(p); Hardwood.Core.Persistence.SaveBackups.DeleteFor(p); } }
    }
}
