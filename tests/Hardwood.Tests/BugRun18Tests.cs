using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Core.Guide;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Bug run B18: a career begun without a team. The assistant knows when applications are in and when an offer waits (H1117), an offer
/// taken is no longer "worth reading" (H1118), and a hired college coach's letter has his goal (H1120).</summary>
[Collection(SharedUiState.Name)]
public class BugRun18Tests
{
    private static GameSession OutOfWork(ulong seed, bool college = false)
    {
        var (probe, world) = RealWorldData.NewWorld(seed);
        return GameSession.NewGame(seed, college ? world.College!.Programs[100].Id : probe.Teams.First(t => t.Abbreviation == "DEN").Id, savePath: null, outOfWork: true);
    }

    private static GuideTask Job(GameSession s) => Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()).First(t => t.Key.StartsWith("job"));
    private static string Headline(GameSession s) => Assistant.Advise(s, "Home", GuideLevel.Experienced, new GuideProgress()).Headline;

    private static Vacancy Offered(GameSession s, Vacancy v)
    {
        v.Status = "offered"; v.DecideOn = s.Today.AddDays(7);
        s.Post($"{GameSession.JobOfferTitle}{s.FindTeam(v.TeamId)!.FullName}", "They want you.", "Board");
        return v;
    }

    [Theory]
    [InlineData(2026, false)]
    [InlineData(77, true)]
    public void The_assistant_keeps_up_with_the_search(ulong seed, bool college)
    {
        var s = OutOfWork(seed, college);
        var open = s.Job.Vacancies.Where(v => v.Status == "open").ToList();
        Assert.True(open.Count >= 3);
        Assert.Equal(("job", "Apply for a job", "URGENT"), (Job(s).Key, Job(s).Title, Job(s).Tag));
        Assert.Equal("We need a job, coach.", Headline(s));

        s.Apply(open[0].TeamId);
        Assert.Equal("1 application is out", Job(s).Title);
        Assert.Contains($"{open.Count - 1} more jobs are open", Job(s).Detail);
        foreach (var v in open.Skip(1)) s.Apply(v.TeamId);
        Assert.Equal($"{open.Count} applications are out", Job(s).Title);
        Assert.Contains("press Continue", Job(s).Detail);
        Assert.Contains(open.Min(v => v.DecideOn)!.Value.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture), Job(s).Detail);
        Assert.NotEqual("URGENT", Job(s).Tag);
        Assert.DoesNotContain("need a job", Headline(s));

        var offer = Offered(s, open[1]);
        Assert.Equal("URGENT", Job(s).Tag);
        Assert.StartsWith("Answer ", Job(s).Title);
        Assert.Contains(offer.DecideOn!.Value.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture), Job(s).Detail);
        Assert.Equal("We have a job offer, coach.", Headline(s));
        string key = Job(s).Key; offer.DecideOn = offer.DecideOn!.Value.AddDays(40);
        Assert.NotEqual(key, Job(s).Key);   // another offer from the same club is another card
        offer.Status = "applied"; offer.DecideOn = s.Today.AddDays(-40);
        Assert.Contains("any day now", Job(s).Detail);   // an application carried over from the summer
        Offered(s, open[1]); Offered(s, open[2]);
        Assert.Equal("Answer 2 job offers", Job(s).Title);

        foreach (var v in s.Job.Vacancies) v.Status = "filled";
        Assert.Equal(("job-none", "Wait for a job to open"), (Job(s).Key, Job(s).Title));   // its own key: put away, it doesn't hide "Apply for a job"
        Assert.DoesNotContain("Open jobs are on", Job(s).Detail);
    }

    [Fact]
    public void An_offer_that_is_answered_or_gone_is_not_worth_reading()
    {
        var s = OutOfWork(2026);
        var open = s.Job.Vacancies.Where(v => v.Status == "open").ToList();
        Offered(s, open[0]); Offered(s, open[1]);
        int Offers() => Assistant.WorthReading(s).Count(m => m.Title.StartsWith(GameSession.JobOfferTitle));
        Assert.Equal(2, Offers());
        s.DeclineOffer(open[0].TeamId);
        Assert.Equal(1, Offers());
        // Nobody answers: the club hires another man, and says so.
        var club = s.FindTeam(open[1].TeamId)!;
        for (int i = 0; i < 8; i++) s.AdvanceDay();
        Assert.Equal(0, Offers());
        Assert.Contains(club.CoachName!, Assert.Single(s.Inbox, m => m.Title == $"Offer lapsed: {club.FullName}").Body);
        // Taken: the letter of the job he has is done with.
        var s2 = OutOfWork(2026); var job = Offered(s2, s2.Job.Vacancies.First(v => v.Status == "open"));
        s2.AcceptOffer(job.TeamId);
        Assert.True(s2.Employed);
        Assert.DoesNotContain(Assistant.WorthReading(s2), m => m.Title.StartsWith(GameSession.JobOfferTitle));
    }

    /// <summary>H1120: Home's first step sends a hired coach to his letter for "what your athletic director wants this season", and it wasn't there.</summary>
    [Fact]
    public void A_hired_college_coach_reads_his_goal_in_the_letter()
    {
        var s = OutOfWork(77, college: true);
        Offered(s, s.Job.Vacancies.First(v => v.Status == "open"));
        s.AcceptOffer(s.Job.Vacancies.First(v => v.Status == "offered").TeamId);
        Assert.True(s.InCollege);
        var letter = FirstMonth.LetterOf(s)!;
        Assert.Contains($"{s.HumanTeam.Owner.Name} wants you to ", letter.Body);
        Assert.DoesNotContain(Assistant.WorthReading(s), m => m.Title.StartsWith("Expectations for "));
        Assert.Contains(letter, Assistant.WorthReading(s));
    }

    /// <summary>College programs post their jobs in the spring: the letter a man is sent to in the autumn is that one.</summary>
    [Fact]
    public void A_spring_hire_has_his_goal_in_the_letter_too()
    {
        var s = OutOfWork(77, college: true);
        for (int i = 0; i < 230 && s.World.College!.Season.ChampionId == null; i++) s.AdvanceDay();
        Assert.NotEqual(SessionPhase.Offseason, s.Phase);
        var t = s.World.College!.Programs[150];
        s.Job.Vacancies.Add(new Vacancy { TeamId = t.Id, Status = "offered", Opened = s.Today, DecideOn = s.Today.AddDays(7) });
        s.AcceptOffer(t.Id);
        Assert.True(s.InCollege && s.MyRecord.Games > 0);
        Assert.Contains($"{t.Owner.Name} wants you to ", FirstMonth.LetterOf(s)!.Body);
    }

    /// <summary>Sim week ran on past an offer that stands for a week, and Home said "keep pressing Continue" beside it.</summary>
    [AvaloniaFact]
    public async Task A_week_stops_at_a_job_offer()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        MainWindow? win = null;
        try
        {
            int stopped = 0;
            foreach (ulong seed in new ulong[] { 2026, 31, 77 })
            {
                var s = OutOfWork(seed);
                var vm = new MainViewModel(); win = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
                win.Show(); vm.AttachSession(s);
                foreach (var v in s.Job.Vacancies.Where(v => v.Status == "open").ToList()) s.Apply(v.TeamId);
                for (int week = 0; week < 2; week++)
                {
                    await vm.SimWeek();
                    if (s.Job.Vacancies.FirstOrDefault(v => v.Status == "offered") is not { } offer) continue;
                    stopped++;
                    Assert.Equal(s.Today.AddDays(6), offer.DecideOn);   // the morning after the letter
                    vm.Navigate("Home");
                    for (int i = 0; i < 6; i++) { Dispatcher.UIThread.RunJobs(); win.UpdateLayout(); }
                    var words = win.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? "").ToList();
                    Assert.Contains("An offer stands for a week, then it lapses.", words);
                    Assert.DoesNotContain(words, w => w.StartsWith("Keep pressing Continue"));
                    Assert.Contains("We have a job offer, coach.", words);
                    // Weeks pressed without an answer stop again on the morning of its last day.
                    for (int again = 0; again < 8 && offer.DecideOn > s.Today; again++) await vm.SimWeek();
                    Assert.Equal((offer.DecideOn, "offered"), ((DateOnly?)s.Today, offer.Status));
                    if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } dir) { using var f = win.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"b18-offer-{seed}.png")); }
                    break;
                }
                win.Close(); win = null;
            }
            Assert.True(stopped > 0);
        }
        finally { win?.Close(); AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings); }
    }
}
