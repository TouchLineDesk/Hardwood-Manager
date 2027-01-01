using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Core.Guide;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 598: a college coach's first month shows one next step at a time.</summary>
[Collection(SharedUiState.Name)]
public class Run598NextStepTests
{
    private static int Id(string name) => RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim).World.College!.Programs.First(p => p.FullName.StartsWith(name)).Id;
    private static GameSession Oakland(bool assistant = true) => GameSession.NewGame(2026, Id("Oakland"), null, assistantRuns: assistant);
    private static string? At(GameSession s, GuideProgress p, GuideLevel level = GuideLevel.Auto) => FirstMonth.Current(s, p, level)?.Key;
    private static void Answer(GameSession s) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); }

    [Fact]
    public void One_step_at_a_time_from_the_letter_to_the_first_game()
    {
        var s = Oakland(); var p = new GuideProgress();
        Assert.Equal(FirstMonth.Letter, At(s, p));
        Assert.Equal("Step 1 of 5", FirstMonth.Current(s, p, GuideLevel.Auto)!.Count);
        // The panel has the one card: no tour, no second copy of the mail, no first-week strip.
        var advice = Assistant.Advise(s, "Home", GuideLevel.Auto, p);
        Assert.Equal("month-letter", Assert.Single(advice.Tasks).Key);
        Assert.Equal("INFO", advice.Tasks[0].Tag);
        Assert.False(FirstWeek.Shows(s, p)); Assert.True(FirstWeek.Owns(s, p));
        Assert.True(FirstMonth.Visited(s, "Inbox", p)); Assert.Equal(FirstMonth.Squad, At(s, p));
        Assert.True(FirstMonth.Visited(s, "Roster", p)); Assert.Equal(FirstMonth.Recruit, At(s, p));
        // Looking at the page isn't doing it: the step stays until he has called somebody, or leaves it to the staff.
        FirstMonth.Visited(s, "Recruiting", p); Assert.Equal(FirstMonth.Recruit, At(s, p));
        var c = s.World.College!; int cls = c.RecruitingClass(s.Today);
        Assert.StartsWith("You offered", s.OfferProspect(c.Fits(s.HumanTeam, cls, c.BoardFor(cls), 10).First().Item1));
        Assert.Equal(FirstMonth.Grow, At(s, p));
        FirstMonth.GiveToStaff(s, FirstMonth.Grow, p);
        Assert.True(s.Delegated.Training); Assert.Equal(FirstMonth.Play, At(s, p));
        for (int i = 0; i < 40 && !s.HumanPlaysToday; i++) { Answer(s); s.AdvanceDay(); }
        Answer(s);
        Assert.Equal(FirstMonth.GameDay, At(s, p));
        Assert.DoesNotContain(Assistant.Advise(s, "Home", GuideLevel.Auto, p).Tasks, t => t.Key.StartsWith("scout-"));   // run 600: none while the assistant runs the games
        // The later ones, each when it matters, then nothing.
        var seen = new List<string>();
        for (int i = 0; i < 45; i++)
        {
            s.AdvanceDay(); Answer(s);
            for (int k = 0; k < 9 && At(s, p) is { } key; k++) { seen.Add(key); FirstMonth.Finish(s, key, p); }
        }
        Assert.Equal(new[] { FirstMonth.Signing, FirstMonth.Grown, FirstMonth.Boss, FirstMonth.Class, FirstMonth.GrownDecember }, seen);   // run 602: the last two
        // Left alone, the steps of autumn go by New Year, and the winter's (run 602) by February: none speaks of November in the spring.
        var q = new GuideProgress(); Assert.Equal(FirstMonth.Boss, At(s, q));
        while (s.Today < new DateOnly(2027, 1, 1)) { Answer(s); s.AdvanceDay(); }
        Answer(s); Assert.NotEqual(FirstMonth.Boss, At(s, q));
        while (s.Today < new DateOnly(2027, 2, 1)) { Answer(s); s.AdvanceDay(); }
        Answer(s); Assert.Null(At(s, q));
    }

    [Fact]
    public void It_can_be_skipped_hidden_and_brought_back_and_only_shows_where_it_belongs()
    {
        var s = Oakland(); var p = new GuideProgress();
        FirstMonth.Finish(s, FirstMonth.Letter, p); Assert.Equal(FirstMonth.Squad, At(s, p));
        FirstMonth.Hide(s, p); Assert.Null(At(s, p));
        var advice = Assistant.Advise(s, "Home", GuideLevel.Auto, p);
        Assert.DoesNotContain(advice.Tasks, t => t.Key.StartsWith("month-") || t.Key.StartsWith("visit-"));   // hidden is hidden: no tour instead
        Assert.False(FirstWeek.Shows(s, p));
        Assert.True(FirstMonth.Unhide(s, p)); Assert.False(FirstMonth.Unhide(s, p)); Assert.Equal(FirstMonth.Squad, At(s, p));
        Assert.Null(At(s, p, GuideLevel.Experienced)); Assert.Null(At(s, p, GuideLevel.StrategyOnly));
        // A coach who runs his own bench, and a pro club, keep the first-week strip.
        foreach (var other in new[] { Oakland(assistant: false), GameSession.NewGame(2026, 5, null, assistantRuns: true) })
        {
            Assert.False(FirstMonth.Applies(other)); Assert.Null(At(other, new())); Assert.True(FirstWeek.Shows(other, new()));
        }
    }

    [Fact]
    public void A_page_he_has_opened_leaves_the_tour()
    {
        var s = Oakland(assistant: false); var p = new GuideProgress();
        string[] Cards() => Assistant.Advise(s, "Home", GuideLevel.Beginner, p).Tasks.Select(t => t.Key).ToArray();
        Assert.Contains("visit-Squad", Cards()); Assert.Contains("visit-Board", Cards());
        p.PagesSeen.Add("Roster"); p.PagesSeen.Add("Program");   // where the sidebar's Squad and Program go
        Assert.DoesNotContain("visit-Squad", Cards()); Assert.DoesNotContain("visit-Board", Cards());
        // The assistant's games: no tour of his two pages.
        var pro = GameSession.NewGame(2026, 5, null, assistantRuns: true); var q = new GuideProgress(); FirstWeek.Marks(pro, q).Add(FirstWeek.Hidden);
        Assert.DoesNotContain(Assistant.Advise(pro, "Home", GuideLevel.Auto, q).Tasks, t => t.Key is "visit-Rotation" or "visit-Tactics");
    }

    [AvaloniaFact]
    public async Task The_buttons_on_Home_do_what_they_say()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, SoundOn = false });
        MainWindow? win = null;
        try
        {
            var vm = new MainViewModel(); win = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; win.Show();
            void Settle() { for (int i = 0; i < 4; i++) { Dispatcher.UIThread.RunJobs(); win.UpdateLayout(); } }
            Control? Part(string n) => win.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c.Name == n && c.IsEffectivelyVisible);
            var s = Oakland(); vm.AttachSession(s); Settle();
            HomeViewModel Home() => (HomeViewModel)vm.CurrentPage!;
            Assert.NotNull(Part("StepPanel")); Assert.Null(Part("FirstWeekPanel"));
            Assert.Equal("Read your welcome letter", ((TextBlock)Part("StepTitle")!).Text);
            Assert.Equal("Your next step is below.", Home().HomeHeadline);
            Assert.Empty(vm.Guide.Tasks);   // Home says it; the panel doesn't repeat it
            Home().DoStepCommand.Execute(null); Settle();
            var inbox = Assert.IsType<InboxViewModel>(vm.CurrentPage); Assert.Equal("Welcome to the job", inbox.Selected!.Message.Title);
            Assert.Equal("Meet your players", Assert.Single(vm.Guide.Tasks).Title);
            vm.Guide.Tasks[0].Go.Execute(null); Settle();
            Assert.IsType<RosterViewModel>(vm.CurrentPage); Assert.True(vm.Guide.Expanded);   // room for it at 1480: the next step stays in view
            vm.Guide.Tasks[0].Go.Execute(null); Settle();
            Assert.IsType<RecruitingViewModel>(vm.CurrentPage);
            Assert.False(vm.Guide.Tasks[0].HasGo); Assert.Contains("Recruit him", vm.Guide.Tasks[0].Detail);
            Assert.NotNull(Part("RecruitActions"));   // the words name a card that is there
            Assert.Contains(win.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "RECRUIT HIM");
            Assert.Contains(((RecruitingViewModel)vm.CurrentPage!).Actions, a => a.Label == "Offer a scholarship"); Assert.Contains(((RecruitingViewModel)vm.CurrentPage!).Actions, a => a.Label == "Call him");
            vm.Guide.Tasks[0].Hand!.Execute(null); Settle();
            Assert.Equal("Choose what your players work on", vm.Guide.Tasks[0].Title);
            vm.Navigate("Staff & Training"); Settle(); Assert.True(vm.Guide.Tasks[0].HasGo);   // its Overview isn't the players' focus yet
            vm.Guide.Tasks[0].Go.Execute(null); Settle();
            Assert.Equal(StaffViewModel.FocusView, Assert.IsType<StaffViewModel>(vm.CurrentPage).TrainingSub);
            vm.Navigate("Home"); Settle();
            Assert.Equal(FirstMonth.Play, Home().NextStep!.Key);
            for (int i = 0; i < 6 && !s.HumanPlaysToday; i++) { Answer(s); await vm.SimToGameDay(); Settle(); }
            // It stops on the morning of the game, with nothing of it played.
            Assert.True(s.HumanPlaysToday); Assert.Equal(0, s.MyRecord.Games); Answer(s); vm.AfterTick(); Settle();
            Assert.Equal(FirstMonth.GameDay, Home().NextStep!.Key);
            Home().DoStepCommand.Execute(null); Settle();
            Assert.IsType<PreGameViewModel>(vm.CurrentPage); Assert.Contains("Watch live", vm.Guide.Tasks[0].Detail); Assert.False(vm.Guide.Tasks[0].HasGo);
            vm.GoBack(); Settle(); Assert.IsType<HomeViewModel>(vm.CurrentPage); Assert.DoesNotContain(vm.Guide.Tasks, t => t.Task.Step != null);   // Home says it again, so the panel doesn't
            vm.Navigate("Home"); Settle(); Home().HideStepsCommand.Execute(null); Settle();
            Assert.Null(Part("StepPanel")); Assert.Null(Part("FirstWeekPanel"));
        }
        finally { win?.Close(); AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings); }
    }

    [AvaloniaFact]
    public void A_new_coach_can_start_without_touching_his_ratings()
    {
        var start = new StartViewModel(new MainViewModel());
        Assert.Equal(0, start.PointsLeft);
        start.CoachLicence = Hardwood.Core.Jobs.CoachLicence.Pro; Assert.Equal(0, start.PointsLeft);
        start.CoachLicence = Hardwood.Core.Jobs.CoachLicence.C; Assert.Equal(0, start.PointsLeft);
        // Once he sets one himself, his ratings are left alone.
        start.CoachAttrs[0].DownCommand.Execute(null); int mine = start.CoachAttrs[0].Value; Assert.Equal(1, start.PointsLeft);
        start.CoachLicence = Hardwood.Core.Jobs.CoachLicence.B; Assert.Equal(mine, start.CoachAttrs[0].Value); Assert.Equal(5, start.PointsLeft);
    }
}
