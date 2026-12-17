using Avalonia.Controls;
using Hardwood.Core.Season;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.WorldSetup;

/// <summary>Run 460 (`danny-choices-dec16`, world setup options; `danny-world-setup-fm-dec5`): a career can start out of work,
/// with a few jobs open on day one.</summary>
public class OutOfWorkStartTests
{
    private readonly ITestOutputHelper _out;
    public OutOfWorkStartTests(ITestOutputHelper output) => _out = output;

    private static string Path_() => Path.Combine(Path.GetTempPath(), $"hw-460-{Guid.NewGuid():N}.hwsave");

    [Fact]
    public void A_pro_career_starts_out_of_work_with_jobs_it_can_get_and_one_becomes_a_job()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        int bos = probe.Teams.First(t => t.Abbreviation == "BOS").Id;
        var path = Path_();
        try
        {
            var s = GameSession.NewGame(2026, bos, path, outOfWork: true);
            Assert.False(s.Employed);
            Assert.Empty(s.Coach.History);
            Assert.Equal(probe.Teams.First(t => t.Id == bos).CoachName, s.HumanTeam.CoachName);   // Boston keeps its real coach
            Assert.Null(s.HumanTeam.Coach);
            var open = s.Job.Vacancies.Where(v => v.Status == "open").ToList();
            foreach (var v in open) { var t = s.FindTeam(v.TeamId)!; _out.WriteLine($"{t.FullName} ({s.ContextOf(t).Name}) {s.HireChanceFor(t):P0} {t.CoachName}"); }
            _out.WriteLine($"reputation {s.Coach.Reputation}");
            Assert.InRange(open.Count, GameSession.FirstOpeningsMin, GameSession.FirstOpenings);
            Assert.DoesNotContain(open, v => v.TeamId == bos);
            Assert.All(open, v => Assert.False(s.IsCollegeProgram(s.FindTeam(v.TeamId)!)));
            Assert.All(open, v => Assert.Equal("Interim coach", s.FindTeam(v.TeamId)!.CoachName));
            var msg = Assert.Single(s.Inbox, m => m.Title == "You start out of work");
            Assert.All(open, v => Assert.Contains(s.FindTeam(v.TeamId)!.FullName, msg.Body));
            Assert.DoesNotContain(s.Inbox, m => m.Title.StartsWith("Welcome to"));
            Assert.DoesNotContain("above you", s.Inbox.Single(m => m.Title == "About this world").Body);
            // A reload keeps it.
            var again = GameSession.Load(path);
            Assert.False(again.Employed);
            Assert.Equal(open.Select(v => v.TeamId), again.Job.Vacancies.Where(v => v.Status == "open").Select(v => v.TeamId));

            // Apply to the likeliest; the first job taken is a real one.
            var best = open.Select(v => s.FindTeam(v.TeamId)!).OrderByDescending(s.HireChanceFor).First();
            Assert.Null(s.Apply(best.Id));
            for (int i = 0; i < 10 && s.Job.Vacancies.First(v => v.TeamId == best.Id).Status == "applied"; i++) s.AdvanceDay();
            var status = s.Job.Vacancies.First(v => v.TeamId == best.Id).Status;
            _out.WriteLine($"{best.FullName}: {status}");
            Assert.Contains(status, new[] { "offered", "rejected" });
            // Taking a job: force the club's yes, so the hire path always runs, then reload.
            var take = s.Job.Vacancies.First(v => v.Status == "open");
            take.Status = "offered"; take.DecideOn = s.Today.AddDays(7);
            Assert.Null(s.AcceptOffer(take.TeamId));
            Assert.True(s.Employed); Assert.Equal(take.TeamId, s.HumanTeam.Id); Assert.NotNull(s.Job.Current);
            Assert.Contains(s.Inbox, m => m.Title == $"Welcome to {s.HumanTeam.TheFullName}");
            for (int i = 0; i < 5; i++) s.AdvanceDay();
            s.SaveNow();
            var hired = GameSession.Load(path);
            Assert.True(hired.Employed); Assert.Equal(take.TeamId, hired.HumanTeam.Id);
        }
        finally { File.Delete(path); Hardwood.Core.Persistence.SaveBackups.DeleteFor(path); }
    }

    [Fact]
    public void A_college_anchor_opens_college_jobs_and_the_same_seed_builds_the_same_openings()
    {
        var (probe, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        int duke = world.College!.Programs.First(t => t.FullName.Contains("Duke")).Id;
        string a = Path_(), b = Path_();
        try
        {
            var s = GameSession.NewGame(31, duke, a, outOfWork: true);
            Assert.False(s.Employed);
            var open = s.Job.Vacancies.Where(v => v.Status == "open").Select(v => s.FindTeam(v.TeamId)!).ToList();
            foreach (var t in open) _out.WriteLine($"{t.FullName} {s.HireChanceFor(t):P0}");
            Assert.InRange(open.Count, GameSession.FirstOpeningsMin, GameSession.FirstOpenings);
            Assert.All(open, t => Assert.True(s.IsCollegeProgram(t)));
            Assert.DoesNotContain(open, t => t.Id == duke);
            var twin = GameSession.NewGame(31, duke, b, outOfWork: true);
            Assert.Equal(open.Select(t => t.Id), twin.Job.Vacancies.Where(v => v.Status == "open").Select(v => v.TeamId));
        }
        finally { foreach (var p in new[] { a, b }) { File.Delete(p); Hardwood.Core.Persistence.SaveBackups.DeleteFor(p); } }
    }
}

/// <summary>Run 460: "Start without a team" on new-career step 4, and the career it starts.</summary>
[Collection(SharedUiState.Name)]
public class OutOfWorkStartUiTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Start_without_a_team_from_the_picker_and_back()
    {
        using var d = new Run369StartSettingsTests.Desk();
        var vm = d.Open(); var start = (StartViewModel)vm.CurrentPage!;
        start.OpenNewCommand.Execute(null); start.Presets[0].Go.Execute(null); start.Step = 4; d.Settle();
        d.Named<Button>("ChangeTeam").Command!.Execute(null); d.Settle();
        var noTeam = d.Named<Button>("NoTeam");
        Assert.True(noTeam.IsEffectivelyEnabled);
        noTeam.Command!.Execute(null); d.Settle();
        Assert.False(start.PickerOpen);
        Assert.True(start.OutOfWork);
        Assert.StartsWith("No team", start.WorldTeamTitle);
        Assert.Equal("Pick a team", start.ChangeTeamLabel);
        Assert.True(d.Named<CheckBox>("OutOfWorkBox").IsChecked);
        Assert.DoesNotContain(start.Nations, n => n.Mine);
        Assert.Contains("out of work", start.StartDay);
        d.Sizes("step4-out-of-work");
        // Picking a team turns it off; the box turns it back on.
        start.OpenPickerCommand.Execute(null); d.Settle();
        Assert.DoesNotContain(start.PickCards, c => c.On);
        start.PickCards[0].Go.Execute(null); d.Settle();
        Assert.False(start.OutOfWork);
        Assert.Single(start.Nations, n => n.Mine);
        start.OutOfWork = true; d.Settle();
        Assert.True(start.CanStart, start.NotReady);
        start.StartCareerCommand.Execute(null); d.Settle();
        Assert.True(vm.Session != null, start.Status);
        Assert.False(vm.Session!.Employed);
        Assert.Contains(vm.Session.Inbox, m => m.Title == "You start out of work");
        Assert.True(d.Problems.Count == 0, string.Join("\n", d.Problems));
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void A_saved_setup_comes_back_for_the_next_career()
    {
        using var d = new Run369StartSettingsTests.Desk();
        var vm = d.Open(); var start = (StartViewModel)vm.CurrentPage!;
        start.OpenNewCommand.Execute(null); start.Presets[0].Go.Execute(null); start.Step = 4; d.Settle();
        Assert.False(start.LoadSetupCommand.CanExecute(null));
        Assert.Contains("no setup saved yet", start.LoadSetupWhy);
        var spain = start.Nations.Single(n => n.Id == Hardwood.Core.World.Competitions.Spain);
        spain.FullCommand.Execute(null); start.OutOfWork = true; d.Settle();
        d.Named<Button>("SaveSetup").Command!.Execute(null); d.Settle();
        Assert.Contains("2 leagues", start.SetupNote); Assert.Contains("out of work", start.SetupNote);
        Assert.True(start.LoadSetupCommand.CanExecute(null));
        d.Sizes("step4-setup-saved");
        // Undo both, then load: they come back.
        start.Nations.Single(n => n.Id == Hardwood.Core.World.Competitions.Spain).QuickCommand.Execute(null); start.OutOfWork = false; d.Settle();
        Assert.DoesNotContain(Hardwood.Core.World.Competitions.Spain, start.FullDetail());
        d.Named<Button>("LoadSetup").Command!.Execute(null); d.Settle();
        Assert.True(start.OutOfWork);
        Assert.Contains(Hardwood.Core.World.Competitions.Spain, start.FullDetail());
        Assert.True(start.Nations.Single(n => n.Id == Hardwood.Core.World.Competitions.Spain).IsFull);
        // A file that can't be read greys Load out, with the reason.
        File.WriteAllText(StartViewModel.SetupPath, "{ not json");
        start.SaveSetupCommand.Execute(null); Assert.True(start.LoadSetupCommand.CanExecute(null));   // saving writes a good one again
        File.WriteAllText(StartViewModel.SetupPath, "{ not json");
        Assert.False(start.HasSetup); Assert.Contains("can't be read", start.LoadSetupWhy);
        Assert.True(d.Problems.Count == 0, string.Join("\n", d.Problems));
    }
}
