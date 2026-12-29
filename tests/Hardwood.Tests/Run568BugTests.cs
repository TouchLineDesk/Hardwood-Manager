using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Generation;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 568, a bug-fix run on hunt 120: H918 (relegated clubs' star bids), H919 (sacked, then honoured), H920 (a title moves the
/// owner), H923 (the booster fund), H924 to H929.</summary>
[Collection(SharedUiState.Name)]
public class Run568BugTests
{
    private readonly ITestOutputHelper _out;
    public Run568BugTests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly Dictionary<int, PlayerSeasonStats> None = new();

    private static void Settle(Window w) { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static void Shot(Window w, string name)
    {
        if (Dir is not { } dir) return;
        Directory.CreateDirectory(dir); Settle(w); w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run568-{name}.png"));
    }
    private static void WithWindow(GameSession s, Action<MainWindow, MainViewModel> body, double scale = 1, double width = 1480, double height = 900)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = width, Height = height };
            window.Show(); vm.AttachSession(s); window.ApplyScale(scale); window.Width = width; window.Height = height; Settle(window);
            body(window, vm);
        }
        finally
        {
            window?.Close();
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }

    private static int ClubId(ulong seed, string name)
    {
        var probe = GameSession.NewGame(seed, 1, null);
        return probe.League.Teams.Concat(probe.World.Competitions.SelectMany(c => c.Clubs)).Concat(probe.World.College!.Programs).First(t => t.FullName.StartsWith(name)).Id;
    }

    // ---- H918 and H919, in the hunter's worlds

    /// <summary>The hunter's three Julys: no star bid from a club going down, and nobody sacked and honoured in one spring.</summary>
    [Theory]
    [InlineData(120UL, "Osceola")]
    [InlineData(31UL, "Sioux Falls")]
    [InlineData(77UL, "South Bay")]
    public void A_relegated_club_does_not_shop_and_a_sacked_coach_is_not_honoured(ulong seed, string club)
    {
        var s = GameSession.NewGame(seed, ClubId(seed, club), null);
        int g = 0;
        while (s.Phase != SessionPhase.Offseason && g++ < 420) s.AdvanceDay();
        int year = s.League.Season + 1;

        var cw = s.World.College!;
        var fired = s.LatestCarousel.Where(m => m.Why == "fired").ToList();
        var hall = cw.Legacy.SelectMany(l => l.Hall.Where(h => h.IsCoach).Select(h => (l.TeamId, h.Name, h.Class))).ToList();
        int waiting = cw.Legacy.Sum(l => l.Waiting.Count);
        _out.WriteLine($"{s.HumanTeam.FullName}: {s.LatestCarousel.Count} changes, {fired.Count} fired; {hall.Count} coaches in a Hall, {waiting} waiting");
        Assert.NotEmpty(fired);
        Assert.DoesNotContain(hall, h => fired.Any(f => f.ProgramId == h.TeamId && f.Out == h.Name));
        Assert.All(cw.Legacy.SelectMany(l => l.Waiting), w => Assert.Equal(year + CoachingLegacy.LetGoWait, w.Class));

        while (s.Phase == SessionPhase.Offseason && s.Today < SummerCalendar.FreeAgencyOpens(year) && g++ < 460) s.AdvanceOffseason();
        var clubs = s.League.Teams.Concat(s.World.Competitions.SelectMany(c => c.Clubs)).ToList();
        var bids = s.Inbox.Where(m => m.Title.StartsWith("Bid for ") && m.Body.Contains("a step up for him") && m.Date.Month >= 5).ToList();
        _out.WriteLine($"{s.Today}: {bids.Count} star bids; going down from the top: {string.Join(", ", s.League.Teams.Where(s.GoesDown).Select(t => t.FullName))}");
        foreach (var m in bids)
        {
            _out.WriteLine(m.Body);
            var buyer = clubs.First(t => m.Body.StartsWith(t.FullName + " ("));
            Assert.False(s.GoesDown(buyer) || s.SummerGoingDown(buyer), buyer.FullName);
        }
        // Run 572: some springs every NBA club wins its promotion playoff, and there is nobody to get wrong (seed 77 now).
        if (!s.League.Teams.Any(t => s.GoesDown(t))) { Assert.NotEqual(120UL, seed); return; }

        // Most Julys nobody has the wages left, so the rule is asked directly: money for a club going down brings no bid, money for one
        // that stays up does (unless you are going up to its league yourself, and it is no step up).
        void Rich(Team t) { t.Money.TransferBudget = 200_000_000; t.Money.WageBudget += 200_000_000; while (t.Roster.Count > 10) t.Roster.Remove(t.Roster.MinBy(p => p.CurrentAbility)!); }
        int Bids() => s.IncomingBids.Count(b => b.WageThere > 0);
        int had = Bids();
        static int Eighth(Team t) => t.Roster.OrderByDescending(p => p.CurrentAbility).ElementAt(7).CurrentAbility;
        var down = s.League.Teams.Where(s.GoesDown).OrderBy(Eighth).ThenBy(t => t.Id).First();
        Assert.True(Eighth(down) <= s.StarsOnShow().Max(p => p.CurrentAbility), "he'd play there: only the rule stops the bid");
        Rich(down);
        s.StarBidsSummerDay();
        Assert.Equal(had, Bids());
        // As few good men as it takes for a G League star to be its eighth man.
        var stays = s.League.Teams.Where(t => !s.GoesDown(t) && !s.SummerGoingDown(t)).OrderBy(Eighth).ThenBy(t => t.Id).First();
        Rich(stays);
        s.StarBidsSummerDay();
        _out.WriteLine($"going up: {s.MyPromotion() != null}; {stays.FullName} with money: {Bids() - had} bids");
        if (s.MyPromotion() != null) Assert.Equal(had, Bids()); else Assert.True(Bids() > had);
    }

    [Fact]
    public void A_coach_let_go_waits_for_his_plaque()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(9, 2026, GameSession.DefaultFullSim);
        var cw = world.College!;
        var p = cw.Programs[3];
        Assert.Null(cw.InductCoach(p.Id, "Pat Long", 2015, 2027, 13, 280, 130, 8, 1, 2028, letGo: true));
        Assert.DoesNotContain(cw.LegacyOf(p.Id).Hall, h => h.IsCoach);
        Assert.Empty(cw.WaitingCoachesIn(2030));
        // The wait is saved with the record book.
        var back = System.Text.Json.JsonSerializer.Deserialize<ProgramLegacy>(System.Text.Json.JsonSerializer.Serialize(cw.LegacyOf(p.Id)))!;
        Assert.Equal(2031, Assert.Single(back.Waiting).Class);
        // An older save has no such list.
        Assert.Empty(System.Text.Json.JsonSerializer.Deserialize<ProgramLegacy>("{\"TeamId\":3}")!.Waiting);
        var (team, who) = Assert.Single(cw.WaitingCoachesIn(2031));
        Assert.Equal((p.Id, "Pat Long", 2031), (team.Id, who.Name, who.Class));
        Assert.Contains(cw.LegacyOf(p.Id).Hall, h => h.Name == "Pat Long");
        Assert.Empty(cw.WaitingCoachesIn(2032));
        // Never honoured while he coaches there again.
        Assert.Null(cw.InductCoach(p.Id, p.CoachName, 2015, 2027, 13, 280, 130, 8, 1, 2028, letGo: true));
        Assert.Empty(cw.WaitingCoachesIn(2040));
    }

    /// <summary>You, let go by a program you took to the title: no plaque that spring, and a line that says when.</summary>
    [Fact]
    public void You_wait_too_when_they_let_you_go()
    {
        var s = GameSession.NewGame(9, ClubId(9, "Drake"), null);
        var cw = s.World.College!; var me = s.HumanTeam;
        for (int y = 2019; y < 2026; y++)
            cw.MyCareer.Seasons.Add(new CoachSeason { Year = y, ProgramId = me.Id, Program = me.FullName, Wins = 28, Losses = 7, Seed = 3, Reached = y == 2025 ? 7 : 3 });
        Assert.True(s.HallCases().Single().Earned);
        s.Fire();
        var c = s.HallCases().Single();
        Assert.False(c.In);
        Assert.Equal(cw.MyCareer.Seasons.Max(x => x.Year) + 1 + CoachingLegacy.LetGoWait, c.GoesIn);
        Assert.DoesNotContain(s.Inbox, m => m.Title.Contains("Hall of Fame"));
        s.Job.Employed = true;   // hired back: this spell decides, so no year is promised
        Assert.Null(s.HallCases().Single().GoesIn);
        s.Job.Employed = false;
        Assert.Single(cw.WaitingCoachesIn(c.GoesIn!.Value));
        Assert.True(s.HallCases().Single().In);
        // A poor second spell takes the old wait with it: he isn't honoured the spring he's let go again.
        cw.InductCoach(me.Id, "Pat Long", 2015, 2027, 13, 280, 130, 8, 1, 2028, letGo: true);
        Assert.Null(cw.InductCoach(me.Id, "Pat Long", 2015, 2031, 17, 290, 230, 8, 0, 2032, letGo: true));
        Assert.Empty(cw.WaitingCoachesIn(2040));
    }

    [Fact]
    public void A_long_good_record_outlasts_one_poor_season()
    {
        var kansas = new BenchCoach { ProgramId = 1, Name = "Jay Ogden", Seasons = 9, BidsHere = 9 };
        Assert.True(GameSession.LongCredit(kansas));
        Assert.False(GameSession.LongCredit(new BenchCoach { Seasons = 9, BidsHere = 5 }));
        Assert.False(GameSession.LongCredit(new BenchCoach { Seasons = 4, BidsHere = 4 }));
        Assert.False(GameSession.LongCredit(null));
        double Chance(int run, bool credit) => GameSession.CarouselFireChance(10, 17, 14, false, 15, run, 10, credit);
        Assert.True(Chance(1, false) > 0.2);
        Assert.Equal(0, Chance(1, true));
        Assert.Equal(Chance(1, false), Chance(2, true));   // the second in a row counts as a first
        Assert.Equal(Chance(2, false), Chance(3, true));
    }

    // ---- H920

    private static (LeagueContext, Team) Nba()
    {
        var league = new WorldGenerator(new Rng(77)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        var team = league.Teams[3]; team.Owner.Patience = 10; team.Owner.Ambition = 10;
        return (LeagueContext.Nabl(league), team);
    }

    [Theory]
    [InlineData(80, 80, 88)]
    [InlineData(68, 80, 88)]    // the weekly drift took some of it back
    [InlineData(97, 97, 100)]
    public void A_title_lifts_the_owner_above_where_the_season_began(double now, double start, double least)
    {
        var (ctx, team) = Nba();
        JobState Job() => new()
        {
            Confidence = now, HiredSeason = 2024, SeasonStartSeason = 2026, SeasonStartConfidence = start,
            Current = new Expectations { Season = 2026, Goal = SeasonGoal.Title, TargetWins = 60, TeamId = team.Id },
        };
        var won = Job(); var lost = Job();
        var body = Board.SeasonReview(won, new Coach(), ctx, team, SeasonGoal.Title, 60, 22, None, new DateOnly(2027, 6, 20), 2026).body;
        Board.SeasonReview(lost, new Coach(), ctx, team, SeasonGoal.Finals, 60, 22, None, new DateOnly(2027, 6, 20), 2026);
        Assert.True(won.Confidence >= least, $"{won.Confidence}");
        Assert.True(won.Confidence > lost.Confidence);
        Assert.Contains($"Board confidence: {won.Confidence:0}/100", body);
    }

    [Fact]
    public void Going_up_lifts_the_owner_too()
    {
        var s = GameSession.NewGame(31, ClubId(31, "Sioux Falls"), null);
        var ctx = s.ContextOf(s.HumanTeam);
        JobState Job() => new()
        {
            Confidence = 65, HiredSeason = 2024, SeasonStartSeason = 2026, SeasonStartConfidence = 65,
            Current = new Expectations { Season = 2026, Goal = SeasonGoal.SecondRound, TargetWins = 28, TeamId = s.HumanTeam.Id },
        };
        var up = Job();
        Board.SeasonReview(up, new Coach(), ctx, s.HumanTeam, SeasonGoal.SecondRound, 28, 22, None, new DateOnly(2027, 5, 1), 2026, wonDivision: true, goingUp: true);
        Assert.True(up.Confidence >= 65 + Board.PromotionLift, $"{up.Confidence}");
        // A club that goes down gets no such lift.
        var down = Job();
        Board.SeasonReview(down, new Coach(), ctx, s.HumanTeam, SeasonGoal.Develop, 15, 35, None, new DateOnly(2027, 5, 1), 2026, relegated: true);
        Assert.True(down.Confidence < 65);
    }

    // ---- H923

    [AvaloniaFact]
    public void Invitationals_shows_the_fund_before_the_program_page_is_opened()
    {
        var s = GameSession.NewGame(77, ClubId(77, "UIC"), null);
        Assert.False(s.HumanTeam.Money.Program.Ready);
        WithWindow(s, (win, vm) =>
        {
            vm.Navigate("Invitationals"); Settle(win);
            var page = (InvitationalsViewModel)vm.CurrentPage!;
            string first = page.HostFund;
            Assert.DoesNotContain("$0 ", first);
            Assert.DoesNotContain("(now $0)", s.World.College!.HostBlock(s.HumanTeam.Id) ?? "");
            Assert.False(s.HumanTeam.Money.Program.Ready);   // looking sets nothing up
            Assert.Equal($"{CollegeWorld.Money(s.MyProgramBooks.Fund)} in the fund", first);
            Shot(win, "invitationals");
        });
    }

    /// <summary>Review: an appearance fee paid before the books were ever opened stays in the fund.</summary>
    [Fact]
    public void An_appearance_fee_is_not_lost_to_books_opened_later()
    {
        var s = GameSession.NewGame(77, ClubId(77, "Duke"), null);
        long seeded = ProgramBuilding.FundOf(s.HumanTeam, s.World.College!.Prestige[s.HumanTeam.Id]);
        int g = 0;
        bool Paid() => s.Inbox.Any(m => m.Body.Contains("appearance fee into the program fund"));
        while (!Paid() && g++ < 90) s.AdvanceDay();
        Assert.True(Paid(), "no fee paid by January");
        Assert.True(s.MyProgramBooks.Fund > seeded, $"{s.MyProgramBooks.Fund} v {seeded}");
    }

    // ---- H924 to H926, one NBA season

    [AvaloniaFact]
    public void The_leaders_name_a_star_who_has_missed_too_many_games_and_the_summer_follows_the_draft()
    {
        var s = GameSession.NewGame(31, ClubId(31, "San Antonio"), null);
        int g = 0;
        while (s.MyRecord.Games < 14 && g++ < 90) s.AdvanceDay();
        var star = s.HumanTeam.Roster.Where(p => s.MyStats.TryGetValue(p.Id, out var st) && st.Games >= 10).OrderByDescending(p => s.MyStats[p.Id].Ppg).First();
        star.Injury = new Injury { Name = "Stress fracture", Severity = InjurySeverity.Severe, Occurred = s.Today, ReturnDate = s.Today.AddDays(120) };
        while (s.MyRecord.Games < 30 && g++ < 150) s.AdvanceDay();
        WithWindow(s, (win, vm) =>
        {
            vm.Navigate(MainViewModel.LeadersPage); Settle(win);
            var card = ((LeadersViewModel)vm.CurrentPage!).Cards.First(c => c.Category == "Points");
            _out.WriteLine(card.Foot);
            Assert.StartsWith(star.Name, card.Foot);
            Assert.Contains("(too few games to be ranked)", card.Foot);
            Shot(win, "leaders");
        }, scale: 1.3, width: 1280, height: 800);

        while (s.Phase != SessionPhase.Offseason && g++ < 420) s.AdvanceDay();
        WithWindow(s, (win, vm) =>
        {
            vm.Navigate("Offseason"); Settle(win);
            var page = (OffseasonViewModel)vm.CurrentPage!;
            while (s.Offseason!.Phase != OffseasonPhase.FreeAgency && g++ < 460)
            {
                page.Tab = OffseasonViewModel.DraftTab;
                s.AdvanceOffseason();
                page.Refresh(); Settle(win);
            }
            Assert.Equal(OffseasonPhase.FreeAgency, s.Offseason!.Phase);
            // You drafted a man: the page stays on "PICK IN", and is where the work is the next time you come to it.
            Assert.Contains(s.Offseason!.Report.Draft, d => d.Team == s.HumanTeam);
            Assert.True(page.IsDraft);
            Assert.Equal("PICK IN", page.ClockKicker);
            vm.Navigate("Home"); vm.Navigate("Offseason"); Settle(win);
            Assert.True(page.IsFreeAgents, $"tab {page.Tab}");
            if (page.SeasonHoldText.Length > 0) Assert.Contains("to start it in the ", page.SeasonHoldText);
            // You can still go back and read the draft: only a new visit moves the page.
            page.Tab = OffseasonViewModel.DraftTab; page.Refresh();
            Assert.True(page.IsDraft);
            page.Tab = OffseasonViewModel.FreeAgentsTab;
            Shot(win, "summer");
        }, scale: 1.3, width: 1280, height: 800);

        // H924: this summer's graduate comes from a school, not from "0 minutes a game".
        var cw = s.World.College!;
        var fresh = s.League.AllActivePlayers.Where(p => s.FreshFromCollege(p) != null).OrderByDescending(p => p.PotentialAbility).ToList();
        Assert.NotEmpty(fresh);
        _out.WriteLine(string.Join("\n", fresh.Take(5).Select(p => $"{p.Name}: {s.FreshFromCollege(p)}")));
        Assert.Contains(fresh, p => s.FreshFromCollege(p)!.Contains(" points a game)"));
        Assert.DoesNotContain(s.League.AllActivePlayers.Where(p => p.RookieSeason <= s.League.Season), p => s.FreshFromCollege(p) != null);
    }

    // ---- H927 to H929

    [Fact]
    public void The_words()
    {
        Assert.Contains("Is this the year?", GameSession.StreakQuestion(5, 1, 32, 0, favourite: true));
        Assert.Contains("contenders now", GameSession.StreakQuestion(5, 1, 32, 0));
        var p = new WorldGenerator(new Rng(77)).Generate("NABL", 2026, new DateOnly(2026, 10, 1)).Teams[0].Roster[0];
        Injury Hurt(string name) => new() { Name = name, Severity = InjurySeverity.Minor, Occurred = new DateOnly(2027, 1, 1), ReturnDate = new DateOnly(2027, 1, 5) };
        Assert.Equal($"{p.Name} is ill", GameSession.InjuryTitle(p, Hurt("Illness")));
        Assert.Equal($"{p.Name} injured: Bruised knee", GameSession.InjuryTitle(p, Hurt("Bruised knee")));

        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(9, 2026, GameSession.DefaultFullSim);
        var programs = world.College!.Programs;
        Assert.Equal(7, programs.Count(t => CollegeWorld.ArenaOf(t)?.Contains(" / ") == true));
        Assert.DoesNotContain(programs, t => CollegeWorld.ArenaInWords(t)?.Contains('/') == true);
        string? In(string school) => CollegeWorld.ArenaInWords(programs.First(t => t.City == school));
        Assert.Equal("Finneran Pavilion", In("Villanova"));
        Assert.Equal("Carnesecca Arena", In("St. John's"));
        Assert.Equal("Redhawk Center", In("Seattle U"));
        Assert.Equal("Cameron Indoor Stadium", In("Duke"));
    }
}
