using Avalonia.Headless.XUnit;
using Hardwood.Core.Guide;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Polish;

/// <summary>Run 501 (bug-fix and polish, process §0000000000): K72 (Staff &amp; Training contradicts itself), K77 (the Inbox's
/// badge and header count what the assistant counts; a visit opens on the newest worth reading), K54 (the first playoff
/// morning: a series story and a series card), H638 (a missed goal costs something at the top of the band), H647 (a smaller
/// college program is never "a step up"), H659 (a club legend's retirement says goodbye).</summary>
public class PolishBatch501Tests
{
    private readonly ITestOutputHelper _out;
    public PolishBatch501Tests(ITestOutputHelper o) => _out = o;

    private static GameSession Club(string name, ulong seed = 31)
    {
        var (_, world) = RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        return GameSession.NewGame(seed, world.Competitions.SelectMany(c => c.Clubs).First(t => t.FullName.Contains(name)).Id, null);
    }

    private static GameSession Nba(string abbr, ulong seed = 31)
    {
        var w = RealWorldData.NewWorld(seed, 2026).League;
        return GameSession.NewGame(seed, w.Teams.First(t => t.Abbreviation == abbr).Id, null);
    }

    [Fact]
    public void The_inbox_badge_counts_questions_and_mail_worth_reading_not_world_news()
    {
        var s = Nba("BOS");
        s.MarkAllRead();
        Assert.Equal(0, InboxRules.BadgeCount(s));
        s.PostWorld("Somewhere else", "A story from another league.");
        s.Post("Around the league", "A result elsewhere.", "League");
        Assert.Equal(0, InboxRules.BadgeCount(s));
        s.Post("The board writes", "A note from the owner.", "Board");
        s.Post("Injury", "A sprained ankle.", "Medical");
        Assert.Equal(2, InboxRules.BadgeCount(s));
        Assert.Equal(2, Assistant.WorthReading(s).Count);
        Assert.Equal("Injury", Assistant.WorthReading(s)[0].Title);   // newest first
        // A fortnight on, old unread mail no longer lights the badge (the assistant's rule).
        for (int i = 0; i <= Assistant.WorthReadingDays; i++) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        Assert.DoesNotContain(Assistant.WorthReading(s), m => m.Title is "The board writes" or "Injury");
    }

    [Fact]
    public void Out_of_work_the_board_mail_lights_the_badge_and_the_play_in_reads_right()
    {
        var w = RealWorldData.NewWorld(31, 2026).League;
        var s = GameSession.NewGame(31, w.Teams.First(t => t.Abbreviation == "CHA").Id, null, outOfWork: true);
        s.MarkAllRead();
        s.Post("Job offer: Somewhere", "Accept or decline on the Board page.", "Board");
        Assert.Equal(1, InboxRules.BadgeCount(s));
        // Review: the 7/8 play-in's loser plays again.
        Assert.Equal("win or go home", GameSession.OneGameWords("East Play-In 9/10"));
        Assert.StartsWith("win and you're the 7th seed", GameSession.OneGameWords("East Play-In 7/8"));
    }

    [Fact]
    public void A_missed_goal_costs_something_at_the_top_of_the_band()
    {
        (double Conf, string Body) Review(double start)
        {
            var s = Club("Jonava");
            var job = s.Job; job.Confidence = start; job.SeasonStartConfidence = start; job.SeasonStartSeason = 2026; job.HiredSeason = 2024;
            job.Current = new Expectations { Season = 2026, Goal = SeasonGoal.SecondRound, TargetWins = 18 };
            var (_, body, sacked) = Board.SeasonReview(job, s.Coach, s.ContextOf(s.HumanTeam), s.HumanTeam, SeasonGoal.Playoffs, 23, 13, s.MyStats, s.Today, 2026);
            Assert.False(sacked);
            _out.WriteLine($"{start} → {job.Confidence}: {body}\n");
            return (job.Confidence, body);
        }
        var top = Review(100);
        Assert.True(top.Conf <= 100 - Board.MissedGoalTopCost, $"stayed at {top.Conf}");
        Assert.True(top.Conf >= Board.SatisfiedCeiling);
        // Below the band nothing changes: a "satisfied" season never comes with a fall there (H70).
        Assert.True(Review(60).Conf >= 60);
    }

    [Fact]
    public void A_smaller_college_program_is_never_a_step_up()
    {
        var (league, world) = RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var portland = world.College!.Programs.First(t => t.FullName.Contains("Portland Pilots"));
        var s = GameSession.NewGame(31, portland.Id, null);
        var cw = s.World.College!;
        double mine = cw.Prestige.GetValueOrDefault(s.HumanTeam.Id, 50);
        var smaller = cw.Programs.Where(t => t != s.HumanTeam && cw.Prestige.GetValueOrDefault(t.Id, 50) < mine).ToList();
        Assert.NotEmpty(smaller);
        Assert.DoesNotContain(smaller, t => s.IsStepUp(t));
        var bigger = cw.Programs.Where(t => cw.Prestige.GetValueOrDefault(t.Id, 50) >= mine + GameSession.BiggerProgramMargin).ToList();
        Assert.Contains(bigger, t => s.IsStepUp(t));
        _out.WriteLine($"Portland {mine:0.0}: {smaller.Count} smaller programs, none a step up; {bigger.Count(t => s.IsStepUp(t))} of {bigger.Count} bigger ones are");
    }

    [Fact]
    public void A_club_legends_retirement_says_goodbye()
    {
        var s = Nba("PHX");
        var p = s.HumanTeam.Roster.OrderByDescending(x => x.CurrentAbility).First();
        var c = s.League.Careers.TryGetValue(p.Id, out var have) ? have : s.League.Careers[p.Id] = new CareerTotals { PlayerId = p.Id };
        c.Seasons = 19; c.Games = 1300; c.Points = 28607; c.Rebounds = 5000; c.Assists = 6000;
        c.GamesByTeam.Clear(); c.GamesByTeam[s.HumanTeam.Id] = 1200; c.GamesByTeam[999] = 100;
        string line = s.LegendFarewells(new[] { p });
        _out.WriteLine(line);
        Assert.Contains($"{p.Name} leaves the game after 19 seasons, 1,200 of his 1,300 games in your colours", line);
        Assert.Contains("28,607 points", line);
        Assert.Contains("his number goes up in your rafters", line);
        // A short stay gets a few words if he was one of the greats (H981, run B2), and no farewell if he wasn't.
        c.GamesByTeam[s.HumanTeam.Id] = 120;
        Assert.Contains($"{p.Name} ({p.PrimaryPosition}, {p.Age(s.Today)}) retires after 19 seasons, the last of them with you", s.LegendFarewells(new[] { p }));
        c.Seasons = 6; c.Points = 5000; c.Mvps = c.AllStars = c.AllLeague = c.Titles = 0;
        Assert.Equal("", s.LegendFarewells(new[] { p }));
    }

    [Fact]
    public void The_first_playoff_morning_tells_the_series()
    {
        foreach (var abbr in new[] { "OKC", "CLE", "BOS" })
        {
            var s = Nba(abbr);
            for (int i = 0; i < 400 && s.Phase != SessionPhase.Postseason; i++)
            {
                foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
                s.AdvanceDay();
            }
            Assert.Equal(SessionPhase.Postseason, s.Phase);
            if (s.HumanSeries is not { Complete: false } hs) { _out.WriteLine($"{abbr}: not in the playoffs"); continue; }
            var opp = hs.Higher == s.HumanTeam ? hs.Lower : hs.Higher;
            var eve = s.Inbox.FirstOrDefault(m => m.Title.Contains(opp.FullName) && m.Date.DayNumber >= s.Today.DayNumber - 1);
            Assert.NotNull(eve);
            _out.WriteLine($"{abbr}: {eve!.Title}\n{eve.Body}");
            Assert.Contains(hs.WinsNeeded == 1 ? "win or go home" : $"Best of {hs.WinsNeeded * 2 - 1}", eve.Body, StringComparison.OrdinalIgnoreCase);
            if (hs.NextOn is { } g1) Assert.Contains($"{g1:ddd, MMM d}", eve.Body);
            Assert.Contains("Leagues page", eve.Body);
            var tag = HomeViewModel.SeriesTag(s, s.HumanTeam);
            Assert.NotNull(tag);
            Assert.StartsWith(hs.Round, tag);
            _out.WriteLine(tag);
            return;
        }
        Assert.Fail("no club reached the playoffs");
    }
}

/// <summary>Run 501's Staff &amp; Training and Inbox pages on screen.</summary>
[Collection(SharedUiState.Name)]
public class PolishBatch501UiTests
{
    private readonly ITestOutputHelper _out;
    public PolishBatch501UiTests(ITestOutputHelper o) => _out = o;

    private static void WithWindow(GameSession s, Action<MainViewModel, Action> body)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            var w = window = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
            w.Show(); vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            body(vm, Settle);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }

    [AvaloniaFact]
    public void Staff_and_Training_abroad_never_contradicts_itself()
    {
        var (_, world) = RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var s = GameSession.NewGame(31, world.Competitions.SelectMany(c => c.Clubs).First(t => t.FullName == "Real Madrid").Id, null);
        foreach (var st in s.HumanTeam.Staff) { st.Coaching = 15; st.Development = 15; st.Fitness = 15; st.Medical = 15; st.Scouting = 15; }
        var assistant = s.HumanTeam.Staff.FirstOrDefault(x => x.Role == StaffRole.AssistantCoach);
        Assert.NotNull(assistant);
        WithWindow(s, (vm, settle) =>
        {
            vm.Navigate("Staff & Training"); settle();
            var page = Assert.IsType<StaffViewModel>(vm.CurrentPage);
            if (s.HumanTeam.Staff.Count == Enum.GetValues<StaffRole>().Length) Assert.Equal("Every post filled. No weak spot.", page.HeadLine);
            // An assistant at Coaching 11 reads "patchy, often misreads" on his row: the line names him.
            assistant!.Coaching = 11;
            page.Refresh(); settle();
            _out.WriteLine(page.HeadLine);
            Assert.DoesNotContain("No weak spot", page.HeadLine);
            Assert.Contains("assistant", page.HeadLine, StringComparison.OrdinalIgnoreCase);
            // The week says a day's work doesn't change growth here; the physio's row has no second percentage.
            Assert.True(page.HasWeekGrowthNote);
            var physio = page.Lines.FirstOrDefault(l => l.Who?.Role == StaffRole.Physio);
            if (physio != null) Assert.DoesNotContain("%", physio.Effect);
        });
    }

    [AvaloniaFact]
    public void Staff_in_the_NBA_names_the_weakest_post_when_it_is_only_average()
    {
        var w0 = RealWorldData.NewWorld(31, 2026).League;
        var s = GameSession.NewGame(31, w0.Teams.First(t => t.Abbreviation == "BOS").Id, null);
        foreach (var st in s.HumanTeam.Staff) { st.Coaching = 16; st.Development = 16; st.Fitness = 16; st.Medical = 16; st.Scouting = 16; }
        foreach (var t in s.League.Teams.Where(t => t != s.HumanTeam)) foreach (var st in t.Staff) { st.Coaching = 8; st.Development = 8; st.Fitness = 8; st.Medical = 8; st.Scouting = 8; }
        var physio = s.HumanTeam.Staff.FirstOrDefault(x => x.Role == StaffRole.Physio);
        if (physio == null) return;
        physio.Medical = 11;
        WithWindow(s, (vm, settle) =>
        {
            vm.Navigate("Staff & Training"); settle();
            var page = Assert.IsType<StaffViewModel>(vm.CurrentPage);
            _out.WriteLine(page.HeadLine);
            if (s.HumanTeam.Staff.Count == Enum.GetValues<StaffRole>().Length)
                Assert.Contains("weakest: your physio (Medical 11, average)", page.HeadLine, StringComparison.OrdinalIgnoreCase);
            Assert.False(page.HasWeekGrowthNote);
        });
    }

    [AvaloniaFact]
    public void The_inbox_header_names_mail_worth_reading_and_a_visit_opens_on_the_newest()
    {
        var w0 = RealWorldData.NewWorld(31, 2026).League;
        var s = GameSession.NewGame(31, w0.Teams.First(t => t.Abbreviation == "BOS").Id, null);
        s.MarkAllRead();
        WithWindow(s, (vm, settle) =>
        {
            vm.Navigate("Inbox"); settle();
            var inbox = Assert.IsType<InboxViewModel>(vm.CurrentPage);
            Assert.StartsWith("Nothing waiting on you", inbox.Headline);
            s.Post("Old board note", "An older note.", "Board");
            s.Post("Newest board note", "The newest note.", "Board");
            s.Post("Unread world story", "Elsewhere.", "World");
            vm.Navigate("Home"); settle();
            vm.Navigate("Inbox"); settle();
            inbox = Assert.IsType<InboxViewModel>(vm.CurrentPage);
            _out.WriteLine(inbox.Headline);
            Assert.Equal("Newest board note", inbox.Selected?.Message.Title);
            // Opening it read it: one is left, and the header says so instead of "Nothing waiting on you".
            Assert.StartsWith("Nothing to answer. 1 unread message worth reading", inbox.Headline);
            Assert.Equal("1", vm.Nav.First(n => n.Name == "Inbox").Badge);
        });
    }
}
