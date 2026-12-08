using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 370 (queue item 17, part 2, `danny-world-setup-fm-dec5`): the new career's world setup and team picker.</summary>
[Collection(SharedUiState.Name)]
public class Run370WorldSetupTests
{
    private readonly ITestOutputHelper _out;
    public Run370WorldSetupTests(ITestOutputHelper output) => _out = output;

    private static StartViewModel Step4(Run369StartSettingsTests.Desk d, out MainViewModel vm)
    {
        vm = d.Open(); var start = (StartViewModel)vm.CurrentPage!;
        start.OpenNewCommand.Execute(null); start.Presets[0].Go.Execute(null); start.Step = 4; d.Settle();
        return start;
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_world_setup_as_drawn()
    {
        using var d = new Run369StartSettingsTests.Desk();
        var start = Step4(d, out var vm);
        foreach (var n in start.Nations) _out.WriteLine($"{n.Depth} | {n.Players} | {n.Why} | {n.FullLabel}/{n.QuickLabel} full={n.IsFull}");
        _out.WriteLine($"{start.PlayerTotal} | {start.Speed:F2} | {start.SpeedText} | {string.Join(", ", start.Sees.Select(x => $"{x.Key} {x.Value}"))} | {start.StartDay} | {start.WorldTeamTitle} | {start.WorldTeamSub}");
        _out.WriteLine("future: " + string.Join(", ", start.Addable.Select(a => a.Label)));
        // Every competition has exactly one row: college, the USA's five tiers, the leagues abroad and the cups.
        Assert.Equal(Competitions.Current.Count(c => c.Kind != CompetitionKind.GuestPool) - UsaPyramid.LowerTiers.Length + 2, start.Nations.Count);
        Assert.True(start.Nations[0].IsCollege && start.Nations[0].Mine);
        Assert.Single(start.Nations, n => n.Mine);
        Assert.Contains("Oct 14, 2026", start.StartDay);
        Assert.Equal(new[] { Competitions.Elite }, start.FullDetail());   // the default world, as before
        d.Sizes("step4-world");

        // College can't go to full detail, and the list keeps its rows while a switch moves.
        Assert.False(start.Nations[0].FullCommand.CanExecute(null)); Assert.False(start.Nations[0].IsFull);
        var spain = start.Nations.Single(n => n.Id == Competitions.Spain); double before = start.Speed;
        spain.FullCommand.Execute(null); d.Settle();
        Assert.Same(spain, start.Nations.Single(n => n.Id == Competitions.Spain));
        Assert.True(spain.IsFull); Assert.True(start.Speed < before); Assert.Contains(Competitions.Spain, start.FullDetail());
        spain.QuickCommand.Execute(null); Assert.Equal(before, start.Speed);
        foreach (var n in start.Nations.Where(n => !n.IsCollege)) n.FullCommand.Execute(null);
        _out.WriteLine($"all in full: {start.Speed:F2} {start.SpeedText}");
        Assert.Equal(start.Leagues.Count, start.FullDetail().Count);
        foreach (var n in start.Nations.Where(n => n.Id != Competitions.Elite)) n.QuickCommand.Execute(null);

        d.Named<Button>("EditLeagues").Command!.Execute(null); d.Settle();
        Assert.Equal("LeaguesDone", (d.Window!.FocusManager!.GetFocusedElement() as Control)?.Name);
        d.Sizes("leagues");
        d.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); d.Settle();
        Assert.False(start.LeaguesOpen);
        Assert.True(d.Problems.Count == 0, string.Join("\n", d.Problems));
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_picker_changes_the_team_and_its_league_plays_in_full()
    {
        using var d = new Run369StartSettingsTests.Desk();
        var start = Step4(d, out var vm);
        d.Named<Button>("ChangeTeam").Command!.Execute(null); d.Settle();
        Assert.Contains(start.PickCards, c => c.On && c.Team == start.SelectedTeam!.Team || c.On);
        d.Sizes("picker-college");
        start.PickGroups[^1].Go.Execute(null); d.Settle();
        Assert.True(start.PickGroups.Count > 30); d.Sizes("picker-conferences");
        // Esc still closes after a pill was pressed, and the keyboard goes back to the button that opened it.
        var pill = d.Window!.GetVisualDescendants().OfType<Button>().First(b => b.Content as string == "Spain" && b.IsEffectivelyVisible);
        pill.Focus(); pill.Command!.Execute(null); d.Settle();
        d.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); d.Settle();
        Assert.False(start.PickerOpen); Assert.Equal("ChangeTeam", (d.Window.FocusManager!.GetFocusedElement() as Control)?.Name);
        start.OpenPickerCommand.Execute(null);
        start.PickLeagues[1].Go.Execute(null); d.Settle();
        Assert.Equal(new[] { "East", "West" }, start.PickGroups.Select(g => g.Label)); Assert.Equal(16, start.PickCards.Count);
        d.Sizes("picker-nba");
        start.PickLeagues[2].Go.Execute(null); d.Settle(); Assert.Equal(16, start.PickCards.Count); d.Sizes("picker-gleague");
        // The search reads every league.
        start.PickQuery = "a"; d.Settle(); Assert.Equal(StartViewModel.PickMost, start.PickCards.Count); Assert.Contains("type more", start.PickNote);
        start.PickQuery = "zzz"; Assert.Empty(start.PickCards); Assert.Equal("No team matches.", start.PickNote);
        start.PickQuery = "fenerbahce"; Assert.Single(start.PickCards);
        start.PickQuery = "real madrid"; d.Settle(); d.Sizes("picker-search");
        var real = Assert.Single(start.PickCards); _out.WriteLine(real.Line);
        real.Go.Execute(null); d.Settle();
        Assert.False(start.PickerOpen); Assert.Equal("Real Madrid", start.SelectedTeam!.Name); Assert.Contains("ACB", start.PlayLeague);
        Assert.True(start.Nations[0].Mine && start.Nations[0].Id == Competitions.Spain && start.Nations[0].IsFull);
        Assert.False(start.Nations[0].QuickCommand.CanExecute(null));
        Assert.Contains(start.Nations, n => n.IsCup && n.Mine && n.Id == Competitions.Elite);
        _out.WriteLine(start.StartDay);
        d.Sizes("step4-madrid");

        // A tier-5 club: its own tier in full, the other lower tiers quick.
        start.OpenPickerCommand.Execute(null); start.PickLeagues[5].Go.Execute(null); start.PickCards[0].Go.Execute(null); d.Settle();
        Assert.Equal(new[] { Competitions.Elite, UsaPyramid.Tier5 }, start.FullDetail().OrderBy(k => k));
        Assert.Equal("NBA + yours", start.Nations[0].QuickLabel); Assert.True(start.Nations[0].QuickCommand.CanExecute(null));
        d.Sizes("step4-tier5");
        Assert.True(d.Problems.Count == 0, string.Join("\n", d.Problems));

        start.OpenPickerCommand.Execute(null); start.PickQuery = "real madrid"; start.PickCards[0].Go.Execute(null); d.Settle();
        Assert.True(start.CanStart, start.NotReady);
        string day = start.StartDay;
        start.StartCareerCommand.Execute(null); d.Settle();
        Assert.True(vm.Session != null, start.Status);
        Assert.Equal("Real Madrid", vm.Session!.HumanTeam.FullName);
        Assert.StartsWith(vm.Session.Today.ToString("MMM d, yyyy"), day);
        Assert.Equal(new[] { Competitions.Elite, Competitions.Spain }, vm.Session.World.Competitions.Where(c => c.FullSim).Select(c => c.Key).OrderBy(k => k));
        // The club's own league plays on and survives a reload.
        for (int i = 0; i < 40; i++) vm.Session.AdvanceDay();
        vm.Session.SaveNow();
        var again = GameSession.Load(vm.Session.Save!.Path);
        Assert.True(again.World[Competitions.Spain].FullSim);
        Assert.Equal((vm.Session.MyRecord.Wins, vm.Session.MyRecord.Losses), (again.MyRecord.Wins, again.MyRecord.Losses));
    }
}
