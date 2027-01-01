using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Guide;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 602: something to look forward to from mid-November to January, and a badly hurt man who can't play isn't said to want more minutes.</summary>
[Collection(SharedUiState.Name)]
public class Run602WinterTests
{
    private static int Id(string name) => RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim).World.College!.Programs.First(p => p.FullName.StartsWith(name)).Id;
    private static GameSession Oakland() => GameSession.NewGame(2026, Id("Oakland"), null, assistantRuns: true);
    private static void Play(GameSession s, DateOnly until) { while (s.Today < until) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); } foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); }

    [Fact]
    public void The_winter_has_steps_and_every_day_without_one_says_what_is_coming()
    {
        var s = Oakland(); var p = new GuideProgress();
        Assert.Empty(ComingUp.For(s, p, GuideLevel.Auto));   // day one: the first steps, nothing else
        Play(s, s.NextMyGame!.Date.AddDays(1));
        var steps = new List<(DateOnly Day, FirstMonthStep Step)>();
        for (; s.Today < new DateOnly(2027, 2, 1); Play(s, s.Today.AddDays(1)))
        {
            for (int k = 0; k < 9 && FirstMonth.Current(s, p, GuideLevel.Auto) is { } step; k++) { steps.Add((s.Today, step)); FirstMonth.Finish(s, step.Key, p); }
            var next = ComingUp.For(s, p, GuideLevel.Auto);
            Assert.Equal(ComingUp.Shown, next.Count);
            Assert.All(next, x => Assert.True(x.Date > s.Today)); Assert.Equal(next.OrderBy(x => x.Date), next);
        }
        Assert.Equal(new[] { FirstMonth.Class, FirstMonth.GrownDecember, FirstMonth.Conference, FirstMonth.GrownJanuary, FirstMonth.Rival }.Order(), steps.Select(x => x.Step.Key).Where(k => k is not (FirstMonth.Boss or FirstMonth.Signing or FirstMonth.Grown or FirstMonth.Recruit or FirstMonth.Grow)).Order());
        FirstMonthStep At(string key) => steps.First(x => x.Step.Key == key).Step;
        Assert.Contains("Horizon", At(FirstMonth.Conference).Why); Assert.Contains("March Madness", At(FirstMonth.Conference).Why);
        Assert.Contains("Detroit", At(FirstMonth.Rival).Title);
        Assert.Contains("April 15", At(FirstMonth.Class).Why);
        Assert.Contains("everyone starts level", At(FirstMonth.Conference).Why);
        // February and March: always something, and from Selection Sunday the bracket tells the rest.
        var sunday = MarchCalendar.SelectionSunday(2026);
        while (s.Today < sunday && !s.MyGamesDone) { Assert.NotEmpty(ComingUp.For(s, p, GuideLevel.Auto)); Play(s, s.Today.AddDays(1)); }
        Assert.Empty(ComingUp.For(s, p, GuideLevel.Auto));
    }

    [Fact]
    public void The_steps_are_true_for_every_program()
    {
        // Kentucky has three rivals: the step is about the one the welcome letter names.
        var s = GameSession.NewGame(2026, Id("Kentucky"), null, assistantRuns: true); var c = s.World.College!;
        Assert.Equal("Louisville", c.Program(FirstMonth.RivalId(s)!.Value)!.City); Assert.Contains("Louisville", s.RivalLine());
        // A conference of odd size gives a team a day off each round: the one that sits out the first isn't told that everybody starts level.
        var odd = c.Season.Games.Where(g => g.Stage == "Conference").GroupBy(g => c.ConferenceOf[g.HomeId]).Select(g => (Key: g.Key, First: g.Min(x => x.Date), Teams: c.InConference(g.Key).ToList(), Games: g.ToList()))
            .First(x => x.Teams.Any(t => !x.Games.Any(g => g.Date == x.First && (g.HomeId == t.Id || g.AwayId == t.Id))));
        int late = odd.Teams.First(t => !odd.Games.Any(g => g.Date == odd.First && (g.HomeId == t.Id || g.AwayId == t.Id))).Id;
        var w = GameSession.NewGame(2026, late, null, assistantRuns: true); var q = new GuideProgress();
        Play(w, FirstMonth.FirstConferenceGame(w.MyGames())!.Date.AddDays(-2));
        FirstMonthStep? step = null; for (int i = 0; i < 12 && FirstMonth.Current(w, q, GuideLevel.Auto) is { } x; i++) { if (x.Key == FirstMonth.Conference) step = x; FirstMonth.Finish(w, x.Key, q); }
        Assert.StartsWith("Our first conference game is", step!.Title); Assert.DoesNotContain("starts level", step.Why);
    }

    [Fact]
    public void A_recruit_who_has_not_signed_can_still_change_his_mind()
    {
        var s = Oakland(); var p = new GuideProgress(); Play(s, new DateOnly(2026, 11, 25)); var c = s.World.College!; int cls = c.RecruitingClass(s.Today);
        string Class() { for (int i = 0; i < 12 && FirstMonth.Current(s, p, GuideLevel.Auto) is { } x; i++) { if (x.Key == FirstMonth.Class) return x.Title + " " + x.Why; FirstMonth.Finish(s, x.Key, p); } return ""; }
        foreach (var r in c.Recruits.Values.Where(r => r.CourtedBy == s.HumanTeam.Id)) r.Offered = false;
        foreach (var r in c.Recruits.Values.Where(r => r.CommittedTo == s.HumanTeam.Id)) r.CommittedTo = null;
        Assert.Contains("nobody can pick us without one", Class());
        var man = c.ClassOf(cls).First(x => c.Recruits[x.Id].CommittedTo == null); var rec = c.Recruits[man.Id];
        rec.CommittedTo = s.HumanTeam.Id; rec.CommittedOn = new DateOnly(2026, 11, 20); Assert.DoesNotContain("change his mind", Class()); Assert.Contains(man.Name, Class());
        rec.CommittedOn = new DateOnly(2026, 11, 23); Assert.Contains("He hasn't signed yet, so he can still change his mind until April 15", Class());
        // Opened from the sidebar, the step is done.
        Assert.True(FirstMonth.Visited(s, "Recruiting", p)); Assert.DoesNotContain("signed", Class());
    }

    [Fact]
    public void Hidden_steps_hide_the_dates_too()
    {
        var s = Oakland(); var p = new GuideProgress(); Play(s, new DateOnly(2026, 11, 24)); Assert.NotEmpty(ComingUp.For(s, p, GuideLevel.Auto));
        // Hidden is hidden, and a coach who asked for less help gets neither.
        Assert.Empty(ComingUp.For(s, p, GuideLevel.StrategyOnly));
        FirstMonth.Hide(s, p); Assert.Empty(ComingUp.For(s, p, GuideLevel.Auto));
    }

    [AvaloniaFact]
    public void Home_shows_the_next_dates_on_a_day_without_a_step()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, SoundOn = false });
        MainWindow? win = null;
        try
        {
            var s = Oakland(); Play(s, new DateOnly(2026, 11, 24));
            var vm = new MainViewModel(); win = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; win.Show(); vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 4; i++) { Dispatcher.UIThread.RunJobs(); win.UpdateLayout(); } }
            Control? Part(string n) => win.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c.Name == n && c.IsEffectivelyVisible);
            Settle(); var home = (HomeViewModel)vm.CurrentPage!;
            Assert.True(home.HasStep); Assert.Null(Part("ComingPanel"));   // one thing at a time
            for (int i = 0; i < 9 && home.HasStep; i++) { home.SkipStepCommand.Execute(null); Settle(); }
            Assert.NotNull(Part("ComingPanel")); Assert.Null(Part("StepPanel"));
            Assert.Contains(Part("ComingPanel")!.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Your players improve");
            home.Coming.First(x => x.Title == "Your players improve").Open.Execute(null); Settle();
            var squad = Assert.IsType<RosterViewModel>(vm.CurrentPage); Assert.Equal("Development", squad.ViewName);
            Assert.Contains(win.GetVisualDescendants().OfType<DataGridColumnHeader>(), h => h.IsEffectivelyVisible && h.Content as string == "THIS SEASON");
            var up = s.HumanTeam.Roster.First(x => GameSession.GrownThisSeason(x) > 0);
            Assert.Equal($"+{GameSession.GrownThisSeason(up)}", squad.Rows.First(r => r.Player == up).Squad!.Grown);
            // The rival: the button goes on to the morning of his game, then opens it, and on that page the panel tells what to press.
            Play(s, new DateOnly(2027, 1, 12)); vm.AfterTick(); vm.Navigate("Home"); Settle(); home = (HomeViewModel)vm.CurrentPage!;
            for (int i = 0; i < 9 && home.NextStep is { Key: not FirstMonth.Rival }; i++) { home.SkipStepCommand.Execute(null); Settle(); }
            Assert.Equal("Today: our rival, Detroit Mercy", home.NextStep!.Title); Assert.Equal("Open the game", home.NextStep.Button);
            vm.ContinueCommand.Execute(null); Settle(); Assert.IsType<PreGameViewModel>(vm.CurrentPage);
            Assert.False(vm.Guide.Tasks[0].HasGo); Assert.Contains("Watch live", vm.Guide.Tasks[0].Detail);
            vm.Navigate("Home"); Settle(); ((HomeViewModel)vm.CurrentPage!).DoStepCommand.Execute(null); Settle(); Assert.IsType<PreGameViewModel>(vm.CurrentPage);
            vm.Navigate("Home"); Settle(); Assert.NotEqual(FirstMonth.Rival, ((HomeViewModel)vm.CurrentPage!).NextStep?.Key);
            vm.Navigate("Home"); Settle(); ((HomeViewModel)vm.CurrentPage!).HideStepsCommand.Execute(null); Settle();
            Assert.Null(Part("ComingPanel"));
        }
        finally { win?.Close(); AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings); }
    }

    /// <summary>H775 (hunt 131): a man out for the season "wants more minutes", was told his time would come, and could be promised 22 a game.</summary>
    [Fact]
    public void A_man_who_is_out_for_weeks_misses_playing()
    {
        var s = Oakland(); Play(s, new DateOnly(2026, 11, 28));
        var p = s.HumanTeam.Roster.First(x => PeopleEngine.Factors(x, s.HumanTeam, 0.5, s.MoodStats(x), s.League.Finance, s.Today, 1, true).Any(f => f.reason.StartsWith("Wants more minutes") || f.reason.StartsWith("A senior who wants")));
        List<(string reason, double effect)> Mood() => PeopleEngine.Factors(p, s.HumanTeam, 0.5, s.MoodStats(p), s.League.Finance, s.Today, 1, true);
        Injury Out(int days) => new() { Name = "ACL tear", Severity = InjurySeverity.SeasonEnding, Occurred = s.Today.AddDays(-2), ReturnDate = s.Today.AddDays(days) };
        p.Injury = Out(5); double before = PeopleEngine.Target(Mood());
        Assert.DoesNotContain(Mood(), f => f.reason == PeopleEngine.MissesPlaying); Assert.Null(Talks.Unavailable(p, TalkTopic.PromiseMinutes, s.Today));   // a knock: he'll be back
        p.Injury = Out(200);
        Assert.Contains(Mood(), f => f.reason == PeopleEngine.MissesPlaying); Assert.DoesNotContain(Mood(), f => f.reason.Contains("minutes")); Assert.Equal(before, PeopleEngine.Target(Mood()));   // words only
        // No promise he can't keep; the other talks are open, and the assistant doesn't tell him to wait his turn.
        int promises = s.Promises.Count; p.LastTalk = null;
        Assert.StartsWith("He can't play until", s.Talk(p, TalkTopic.PromiseMinutes).Reply); Assert.Equal(promises, s.Promises.Count); Assert.Null(p.LastTalk);
        Assert.Contains(s.SuggestedTalk(p).Topic, new[] { TalkTopic.DiscussRole, TalkTopic.AskWhatsWrong });
        Assert.DoesNotContain("minutes", PeopleEngine.EscalationText(p, PeopleEngine.MissesPlaying, 40)); Assert.Contains("minutes", PeopleEngine.EscalationText(p, "Frustrated by losing", 40));
        // The card.
        foreach (var x in s.HumanTeam.Roster) { x.ComplaintStage = 0; x.ComplaintDate = null; }
        p.ComplaintStage = 1; p.ComplaintDate = s.Today; p.UnhappyWeeks = 1; p.Morale = 20;
        var card = RoomTalk.Now(s)!.Card; Assert.Contains(p.Name, card.Title); Assert.DoesNotContain("wants to play more", card.Detail);
    }
}
