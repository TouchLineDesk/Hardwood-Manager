using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Hardwood.Core.College;
using Hardwood.Core.Guide;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 603: the first weeks' surprises say what they are: the booster money, a national team's call on the second day, a recruit's two numbers, the welcome letter.</summary>
[Collection(SharedUiState.Name)]
public class Run603FirstWeeksTests
{
    private static GameSession Oakland() => GameSession.NewGame(2026, RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim).World.College!.Programs.First(p => p.FullName.StartsWith("Oakland")).Id, null, assistantRuns: true);
    private static void Day(GameSession s) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
    private static bool Fund(string key) => key.StartsWith("fund-", StringComparison.Ordinal);

    [Fact]
    public void The_booster_card_says_whether_it_is_a_good_idea()
    {
        var s = Oakland(); var t = s.HumanTeam; var p = new GuideProgress();
        while (s.Today < new DateOnly(2026, 11, 10)) Day(s);
        GuideTask? Card() => Assistant.Tasks(s, GuideStage.Experienced, p).FirstOrDefault(x => Fund(x.Key));
        var books = s.MyProgramBooks; int arena = t.Money.Facilities.Arena.Level, gym = t.Money.Facilities.Practice.Level;
        long both = Math.Max(ProgramBuilding.Cost(FacilityKind.Arena, arena), ProgramBuilding.Cost(FacilityKind.Practice, gym));
        books.Fund = both;
        Assert.Equal("We can afford a better arena or practice gym", Card()!.Title);
        Assert.StartsWith("Worth doing, and there's no hurry: what we order this season opens next summer. ", Card()!.Detail);
        Assert.Contains("players grow faster", Card()!.Detail); Assert.Contains("One project at a time", Card()!.Detail);
        // It is true: ordered in the season, it opens in the summer, and a second one has to wait.
        Assert.False(s.ProgramBuildsNow);
        // After the final both open at once, so the card doesn't ask him to choose.
        var season = s.World.College!.Season; season.ChampionId = t.Id; Assert.True(s.ProgramBuildsNow);
        Assert.StartsWith("Worth doing now", Card()!.Detail); Assert.Contains("practice gym", Card()!.Detail); Assert.DoesNotContain("One project", Card()!.Detail);
        season.ChampionId = null;
        books.Fund = ProgramBuilding.Cost(FacilityKind.Practice, gym);
        Assert.Equal("We can afford a better practice gym", Card()!.Title); Assert.DoesNotContain("arena", Card()!.Detail);
        t.Money.Facilities.Practice.Level = 5; books.Fund = ProgramBuilding.Cost(FacilityKind.Arena, arena);
        Assert.Equal("We can afford a better arena", Card()!.Title); Assert.DoesNotContain("gym", Card()!.Detail);
        // Something is under way: nothing to say.
        books.Pending = FacilityKind.Arena; Assert.Null(Card());
    }

    [AvaloniaFact]
    public void Home_shows_the_booster_card_as_long_as_the_panel_does()
    {
        string? oldPath = AppSettings.FilePath; var oldSettings = AppSettings.Current; MainWindow? win = null;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw603-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings());
        try
        {
            var s = Oakland(); while (s.Today < new DateOnly(2026, 11, 8)) Day(s);
            var vm = new MainViewModel(); win = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; win.Show(); vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 4; i++) { Dispatcher.UIThread.RunJobs(); win.UpdateLayout(); } }
            var home = new List<bool>(); var panel = new List<bool>();
            for (int i = 0; i < 6; i++)
            {
                vm.Navigate("Home"); Settle();
                home.Add(((HomeViewModel)vm.CurrentPage!).Needs.Any(n => n.Title.StartsWith("We can afford a better")));
                panel.Add(vm.Guide.Tasks.Any(x => x.Title.StartsWith("We can afford a better")));
                // Opening it again on the same day doesn't use up another day.
                vm.Navigate("Squad"); vm.Navigate("Home"); Settle();
                Assert.Equal(home[^1], ((HomeViewModel)vm.CurrentPage!).Needs.Any(n => n.Title.StartsWith("We can afford a better")));
                Day(s); vm.AfterTick(); Settle();
            }
            Assert.Equal(Assistant.MaxReminderDays, home.Count(x => x)); Assert.Equal(panel, home);
        }
        finally { win?.Close(); AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings); }
    }

    [AvaloniaFact]
    public void The_first_look_at_the_Inbox_shows_the_welcome_letter()
    {
        string? oldPath = AppSettings.FilePath; var oldSettings = AppSettings.Current; MainWindow? win = null;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw603-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings());
        try
        {
            var s = Oakland(); var vm = new MainViewModel(); win = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; win.Show(); vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 4; i++) { Dispatcher.UIThread.RunJobs(); win.UpdateLayout(); } }
            Settle(); vm.Navigate("Inbox"); Settle();
            Assert.Equal("Welcome to the job", ((InboxViewModel)vm.CurrentPage!).Selected!.Title);
            Assert.False(s.Inbox.Single(m => m.Title.StartsWith("Expectations")).Read);   // not read before it was shown
            // The goal is in the letter, so the other message isn't a second thing to do; the next visit picks afresh.
            Assert.Empty(Assistant.WorthReading(s)); Assert.Contains("wants you to", s.CollegeWelcomeBody());
            var late = s.Inbox.Single(m => m.Title == "Welcome to the job"); late.Read = false; s.Inbox.Single(m => m.Title.StartsWith("Around the world")).Read = true;
            vm.Navigate("Home"); Settle(); ((InboxViewModel)vm.Page("Inbox")).ShowMessage(s.Inbox.Single(m => m.Title.StartsWith("Expectations")).Id); vm.Navigate("Inbox"); Settle();
            Assert.Equal("Welcome to the job", ((InboxViewModel)vm.CurrentPage!).Selected!.Title);
        }
        finally { win?.Close(); AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings); }
    }

    [Fact]
    public void His_assistant_keeps_tired_legs_to_himself_in_college()
    {
        var s = Oakland(); int said = 0, own = 0; GuideTask? Tired() => Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()).FirstOrDefault(x => x.Key.StartsWith("tired-", StringComparison.Ordinal));
        for (; s.Today < new DateOnly(2026, 12, 5); Day(s))
        {
            if (Tired() != null) said++;
            s.HumanTeam.Tactic.AssistantRuns = false; if (Tired() != null) own++; s.HumanTeam.Tactic.AssistantRuns = true;
        }
        Assert.Equal(0, said); Assert.True(own > 0);   // a coach who runs his own games is still told
    }

    [Fact]
    public void A_national_team_calling_on_the_second_day_explains_itself()
    {
        var s = Oakland();
        while (s.Today < new DateOnly(2026, 10, 16)) Day(s);
        var m = s.Inbox.First(x => x.Title.EndsWith("want you as head coach"));
        foreach (var part in new[] { "second job", "Oakland", "pick twelve players", "You don't have to answer", "costs nothing", "in your first season here it's fine to let this one go", "accept on the International page by Nov 5" }) Assert.Contains(part, m.Body);
        // And it does cost nothing.
        double rep = s.Coach.Reputation, trust = s.Job.Confidence; string code = s.NationalJobState.Offers[0].Code;
        Assert.True(s.DeclineNationalOffer(code)); Assert.Equal((rep, trust), (s.Coach.Reputation, s.Job.Confidence));
    }

    [Fact]
    public void The_welcome_letter_ends_in_plain_words()
    {
        string body = Oakland().CollegeWelcomeBody();
        Assert.Contains("The college players and coaches are made up.", body); Assert.DoesNotContain("checked", body);
    }
}
