using Avalonia.Headless.XUnit;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Guide;
using Hardwood.Core.International;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 584, H997: a career left in the middle of your own live game is saved in the middle of its day. Loaded again, the day's other games
/// are not played a second time, and yours starts at the tip-off.</summary>
public class Run584HalfDayTests
{
    private readonly ITestOutputHelper _out;
    public Run584HalfDayTests(ITestOutputHelper o) => _out = o;

    private static GameSession New(string club, string path)
    {
        var (_, w) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(584, 2026, GameSession.DefaultFullSim);
        var all = w.College!.Programs.Concat(w.Clubs);
        return GameSession.NewGame(584, club == "NBA" ? 5 : all.First(t => t.FullName.StartsWith(club, StringComparison.Ordinal)).Id, path);
    }

    /// <summary>Every game counted once: the table and the season's numbers against the results, and no game of a day gone by left out.</summary>
    private static void Once(GameSession s)
    {
        foreach (var t in s.League.Teams.Where(s.Standings.Has))
            Assert.Equal((t.Abbreviation, s.Results.Values.Count(r => r.Home.Team == t || r.Away.Team == t)), (t.Abbreviation, s.Standings[t].Wins + s.Standings[t].Losses));
        if (s.Phase is SessionPhase.RegularSeason or SessionPhase.Postseason)
            Assert.All(s.Schedule.Where(g => g.Date < s.Today), g => Assert.True(s.Results.ContainsKey(g.Index), $"{g.Date} {g.Away.Abbreviation} at {g.Home.Abbreviation}"));
        var played = s.Results.Values.SelectMany(r => r.Home.Lines.Concat(r.Away.Lines)).Where(l => l.Seconds > 0).GroupBy(l => l.Player.Id).ToDictionary(g => g.Key, g => g.Count());
        foreach (var (id, n) in played) Assert.Equal((id, n), (id, s.Stats[id].Games));
        foreach (var se in s.PlayoffSeries)
        {
            Assert.Equal(se.Games.Count, se.HigherWins + se.LowerWins);
            Assert.Equal(se.Games.Count, se.Games.Select(g => g.Date).Distinct().Count());
        }
        Assert.Equal(s.MyGames().Count, s.MyGames().Select(g => (g.Date, g.Opponent.Id)).Distinct().Count());
    }

    private static string Film(Tactic t) => $"{string.Join(",", t.RecentSystems)}|{string.Join(",", t.RecentSchemes)}|{string.Join(",", t.SystemFamiliarity ?? new double[0])}|{string.Join(",", t.SchemeFamiliarity ?? new double[0])}";

    /// <summary>Your game is under way, the career is saved and opened again: the day is where it was, and is then played to its end.</summary>
    private GameSession LeaveAndComeBack(GameSession s, string path)
    {
        var day = s.Today; int mine = s.MyGames().Count(g => g.Played), nation = s.NationalJobState.Games.Count;
        var others = s.GamesOn(day).ToList();
        string film = Film(s.HumanTeam.Tactic);
        bool national = s.MyNationalGameToday != null && !s.ClubPlaysToday;
        var (live, _) = s.BeginLiveDay();
        Assert.NotNull(live);
        string onFilm = Film(s.HumanTeam.Tactic);
        for (int i = 0; i < 60; i++) live!.Step();
        s.SaveNow();
        Assert.Equal(onFilm, Film(s.HumanTeam.Tactic));   // the game on screen goes on with what it had
        SqliteConnection.ClearAllPools();
        var back = GameSession.Load(path);
        Assert.Equal(day, back.Today);
        if (!national && !back.HumanTeam.Tactic.AssistantPlans) Assert.Equal(film, Film(back.HumanTeam.Tactic));
        Assert.True(back.HumanPlaysToday);
        Assert.Equal(mine, back.MyGames().Count(g => g.Played));
        var kept = others.Where(g => back.Results.ContainsKey(g.Index)).ToDictionary(g => g.Index, g => (back.Results[g.Index].Home.Points, back.Results[g.Index].Away.Points));
        // Once more, as a coach who leaves twice; then he plays it.
        var (_, again) = back.BeginLiveDay(); back.SaveNow(); SqliteConnection.ClearAllPools(); back = GameSession.Load(path);
        Assert.Equal(others.Count(g => kept.ContainsKey(g.Index)), again.Count(r => others.Any(g => g.Home == r.Home.Team || g.Home.Id == r.Home.Team.Id) && r.Date == day));
        var (game, played) = back.BeginLiveDay();
        Assert.NotNull(game);
        back.FinishLiveDay(game, played);
        Assert.Equal(day.AddDays(1), back.Today);
        foreach (var (i, score) in kept) Assert.Equal(score, (back.Results[i].Home.Points, back.Results[i].Away.Points));
        if (national) Assert.Equal(nation + 1, back.NationalJobState.Games.Count); else Assert.Equal(mine + 1, back.MyGames().Count(g => g.Played));
        Once(back);
        _out.WriteLine($"{day}: {kept.Count} other NBA games kept{(national ? ", a national game" : "")}, {back.MyGames().Last(g => g.Played).Competition}");
        return back;
    }

    private static string Kind(GameSession s) => s.MyNationalGameToday != null && !s.ClubPlaysToday ? "a national game"
        : s.MyNationalCupTieToday != null ? "the National Cup" : s.MyCupTieToday != null ? "the NBA Cup" : s.InNabl && s.Phase == SessionPhase.Postseason ? "the playoffs"
        : s.MyGames().FirstOrDefault(g => !g.Played && g.Date == s.Today) is { } g ? $"{g.Competition}{(s.GamesOn(s.Today).Any() ? ", on an NBA night" : "")}" : "?";

    [Theory]
    [InlineData("NBA")]
    [InlineData("Virginia Tech")]
    [InlineData("Real Madrid")]
    public void A_day_left_in_the_middle_is_played_once(string club)
    {
        var dir = Directory.CreateTempSubdirectory("hw-run584-"); string path = Path.Combine(dir.FullName, "a.hwsave");
        try
        {
            var s = New(club, path);
            var seen = new Dictionary<string, int>();
            for (int d = 0; d < 330 && s.Phase != SessionPhase.Offseason; d++)
            {
                foreach (var q in s.OpenDecisions.ToList()) s.Answer(q.Id, q.SafeOption);
                if (club == "Virginia Tech" && s.NationalJobState.Code == null && s.NationalJobState.Offers.Count > 0) Assert.True(s.AcceptNationalOffer(s.NationalJobState.Offers[0].Code));
                if (!s.HumanPlaysToday || !s.Employed) { s.AdvanceDay(); continue; }
                string kind = Kind(s);
                int n = seen[kind] = seen.GetValueOrDefault(kind) + 1;
                if (n == 2 || n == 1 && kind is "the playoffs" or "the NBA Cup" or "the National Cup" or "a national game") s = LeaveAndComeBack(s, path); else s.AdvanceDay();
            }
            _out.WriteLine(string.Join("; ", seen.Select(x => $"{x.Key} {x.Value}")));
            Once(s);
            Assert.True(seen.Count >= 2, "more than one kind of game");
        }
        finally { SqliteConnection.ClearAllPools(); dir.Delete(true); }
    }

    [Fact]
    public void The_other_game_you_asked_for_and_those_after_it_go_in_before_the_save()
    {
        var dir = Directory.CreateTempSubdirectory("hw-run584-"); string path = Path.Combine(dir.FullName, "a.hwsave");
        try
        {
            var s = New("NBA", path);
            while (!(s.GamesToWatch.Count >= 6 && s.HumanPlaysToday && s.GamesOn(s.Today).Count() >= 7)) s.AdvanceDay();
            s.AskToWatch(s.GamesToWatch[0]);
            var (live, day) = (s.BeginLiveDay().live!, s.Today);
            Assert.NotNull(s.WatchedGame);
            for (int i = 0; i < 40; i++) live.Step();
            s.SaveNow(); SqliteConnection.ClearAllPools();
            var back = GameSession.Load(path);
            Assert.Equal(day, back.Today);
            Assert.All(back.GamesOn(day), g => Assert.Equal(g.Home != back.HumanTeam && g.Away != back.HumanTeam, back.Results.ContainsKey(g.Index)));
            int hurt = back.League.Teams.Where(t => back.GamesOn(day).Any(g => (g.Home == t || g.Away == t) && back.Results.ContainsKey(g.Index))).SelectMany(t => t.Roster).Sum(p => p.InjuryHistory.Count);
            var (own, played) = back.BeginLiveDay(); back.FinishLiveDay(own, played);
            Assert.Equal(hurt, back.League.Teams.Where(t => back.GamesOn(day).Any(g => (g.Home == t || g.Away == t) && g.Home != back.HumanTeam && g.Away != back.HumanTeam)).SelectMany(t => t.Roster).Sum(p => p.InjuryHistory.Count));
            Once(back);
            // A day is closed once, whoever asks.
            Assert.Equal(day.AddDays(1), back.Today); back.FinishLiveDay(own, played); Assert.Equal(day.AddDays(1), back.Today);
        }
        finally { SqliteConnection.ClearAllPools(); dir.Delete(true); }
    }

    [Fact]
    public void A_tournament_game_left_in_the_middle_waits_for_you()
    {
        var dir = Directory.CreateTempSubdirectory("hw-run584-"); string path = Path.Combine(dir.FullName, "a.hwsave");
        try
        {
            var s = Run584SummerJobTests.HeldSummer(path);
            var (live, day) = (s.BeginTournamentGame(), s.Today);
            Assert.NotNull(live);
            for (int i = 0; i < 40; i++) live!.Step();
            s.SaveNow(); SqliteConnection.ClearAllPools();
            var back = GameSession.Load(path);
            Assert.Equal((day, 0), (back.Today, back.NationalJobState.Games.Count));
            var again = back.BeginTournamentGame();
            Assert.Equal((live!.Result.Home.Team.Abbreviation, live.Result.Away.Team.Abbreviation), (again!.Result.Home.Team.Abbreviation, again.Result.Away.Team.Abbreviation));
            back.FinishLiveDay(again, new());
            Assert.Single(back.NationalJobState.Games);
        }
        finally { SqliteConnection.ClearAllPools(); dir.Delete(true); }
    }
}

/// <summary>H997 on the match page: a game that is over when you leave is kept, and the day is closed once.</summary>
[Collection(SharedUiState.Name)]
public class Run584LeaveTests
{
    private static void With(Action<GameSession, MainViewModel, Action, string> body, bool show = false)
    {
        var (old, oldPath) = (AppSettings.Current, AppSettings.FilePath);
        string path = Path.Combine(Path.GetTempPath(), $"hw-run584-{Guid.NewGuid():N}.hwsave");
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        MainWindow? window = null;
        try
        {
            var s = GameSession.NewGame(584, 5, path);
            while (!(s.Today >= s.OpeningNight.AddDays(5) && s.HumanPlaysToday)) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
            foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
            var vm = new MainViewModel();
            var w = window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            w.Show(); vm.AttachSession(s); vm.LiveGames = true;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            Settle();
            var t = vm.StartMatch(show);
            for (int i = 0; i < 600 && !t.IsCompleted; i++) { Thread.Sleep(10); Settle(); }
            body(s, vm, Settle, path);
        }
        finally
        {
            window?.Close();
            try { File.Delete(AppSettings.FilePath); File.Delete(path); } catch { }
            AppSettings.Use(old); AppSettings.FilePath = oldPath;
        }
    }

    [AvaloniaFact]
    public void Leaving_at_the_final_board_keeps_the_result() => With((s, vm, settle, path) =>
    {
        var day = s.Today; int scheduled = s.GamesOn(day).Count();
        var page = Assert.IsType<LiveGameViewModel>(vm.CurrentPage);
        page.SimToEnd(); settle();
        var score = new[] { page.HomeScore, page.AwayScore }.Order().ToArray();
        Assert.True(vm.SaveOnLeave());
        Assert.True(vm.SaveOnLeave());   // the main menu, then the window: once
        SqliteConnection.ClearAllPools();
        var back = GameSession.Load(path);
        Assert.Equal(day.AddDays(1), back.Today);
        Assert.Equal(scheduled, back.GamesOn(day).Count(g => back.Results.ContainsKey(g.Index)));
        var mine = back.MyGames().Last(g => g.Played);
        Assert.Equal(day, mine.Date); Assert.Equal(score, new[] { mine.Us!.Value, mine.Them!.Value }.Order());
    });

    [AvaloniaFact]
    public void Back_from_the_box_score_and_Continue_again_doesnt_close_a_second_day() => With((s, vm, settle, path) =>
    {
        var day = s.Today;
        var page = Assert.IsType<LiveGameViewModel>(vm.CurrentPage);
        page.SimToEnd(); page.Continue(); settle();
        Assert.Equal(day.AddDays(1), s.Today);
        vm.GoBack(); settle();
        Assert.Same(page, vm.CurrentPage);
        page.Continue(); settle();
        Assert.Equal(day.AddDays(1), s.Today);
        Assert.IsType<HomeViewModel>(vm.CurrentPage);
    });

    [AvaloniaFact]
    public void Back_to_the_pre_game_show_doesnt_play_the_game_again() => With((s, vm, settle, path) =>
    {
        var day = s.Today;
        var show = Assert.IsType<StudioShowViewModel>(vm.CurrentPage);
        Assert.Equal("Tip off", show.GoText);
        show.SimGame(); settle();
        vm.GoBack(); settle();
        Assert.Same(show, vm.CurrentPage); Assert.Equal("Back", show.GoText);
        show.TipOff(); settle();
        Assert.IsNotType<LiveGameViewModel>(vm.CurrentPage);
        Assert.True(vm.SaveOnLeave());
        Assert.Equal(day.AddDays(1), s.Today);
    }, show: true);
}

/// <summary>H987: a club taken while your country's World Cup holds the summer is yours from the season about to start.</summary>
public class Run584SummerJobTests
{
    private readonly ITestOutputHelper _out;
    public Run584SummerJobTests(ITestOutputHelper o) => _out = o;

    /// <summary>A college coach with a country at the 2027 World Cup, in the summer it holds (as Run 340's).</summary>
    internal static GameSession HeldSummer(string? path)
    {
        var (_, w) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var s = GameSession.NewGame(31, w.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech")).Id, path);
        while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
        Assert.True(s.AcceptNationalOffer(s.NationalJobState.Offers[0].Code));
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && guard++ < 400) s.AdvanceDay();
        while (s.Offseason!.Phase != OffseasonPhase.FreeAgency && guard++ < 1200) s.AdvanceOffseason();
        var nation = WorldCup.Play(s, 2027)!.Teams[3];
        var job = s.NationalJobState;
        job.Code = nation.Code; job.Name = nation.Name; job.Picks.Clear(); job.Setup = null; job.Games.Clear();
        foreach (var ev in YouthCups.EventsIn(2027)) (job.EventTwelves ??= new())[YouthCups.KeyOf(ev)] = new();
        s.AdvanceOffseason();
        Assert.True(s.InSummerTournament);
        return s;
    }

    [Theory]
    [InlineData("NBA")]
    [InlineData("college")]
    public void A_club_taken_during_your_World_Cup_starts_with_the_season_ahead(string where)
    {
        var s = HeldSummer(null);
        var last = s.Results.Values.SelectMany(r => new[] { r.Home.Team, r.Away.Team }).ToHashSet();
        var club = where == "NBA" ? s.League.Teams.First(t => !last.Contains(t)) : s.World.College!.Programs.First(t => t.FullName.StartsWith("Georgetown"));   // NBA: one just promoted
        s.Job.Vacancies.Add(new Vacancy { TeamId = club.Id, Opened = s.Today, Status = "offered", DecideOn = s.Today.AddDays(30) });
        Assert.Null(s.AcceptOffer(club.Id));
        Assert.Equal((2027, 2027), (s.Job.HiredSeason, s.Job.Current!.Season));
        Assert.Contains(s.Inbox, m => m.Title == "Expectations for 2027-28");
        Assert.True(s.HiredForNextSeason); Assert.Equal((0, 0), s.OwnSeasonRecord()); Assert.Equal(1, s.SeasonsCoached());
        while (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason();
        Assert.False(s.HiredForNextSeason); Assert.False(s.HiredAfterSeason());
        Assert.Equal((2027, 2027, 2027), (s.League.Season, s.Job.HiredSeason, s.Job.Current!.Season));
        foreach (var m in s.Inbox.Where(m => m.Title.StartsWith("Relegated") || m.Title.StartsWith("Promoted"))) _out.WriteLine($"{m.Date} [{m.Category}] {m.Title}: {m.Body}");
        Assert.DoesNotContain(s.Inbox, m => m.Category == "Board" && (m.Title.StartsWith("Relegated") || m.Title.StartsWith("Promoted to")));
        Assert.Single(s.Inbox, m => m.Title == "Expectations for 2027-28");
        while (s.Today < new DateOnly(2028, 2, 15)) { foreach (var q in s.OpenDecisions.ToList()) s.Answer(q.Id, q.SafeOption); s.AdvanceDay(); }
        Assert.True(s.Employed);
        Assert.Equal((s.MyRecord.Wins, s.MyRecord.Losses), s.OwnSeasonRecord());
        Assert.True(s.MyRecord.Games > 15); Assert.Equal(2, s.SeasonsCoached());
        Assert.NotEmpty(s.Job.History);   // the owner has judged him, week by week
        _out.WriteLine($"{club.FullName} {s.MyRecord.Wins}-{s.MyRecord.Losses}, approval {s.Job.Confidence:0}");
    }
}

/// <summary>H988: the third-place tournament is told, and kept, the night it is won. H990: a promised freshman's season counts the games he sat.</summary>
public class Run584TrophyAndPromiseTests
{
    private readonly ITestOutputHelper _out;
    public Run584TrophyAndPromiseTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void The_third_place_trophy_comes_before_the_review()
    {
        string path = Path.Combine(Path.GetTempPath(), $"hw-run584-{Guid.NewGuid():N}.hwsave");
        var s = GameSession.NewGame(584, 5, path);
        while (s.Postseason?.Series.FirstOrDefault(x => x.Round == Postseason.ThirdFinal) == null) { foreach (var q in s.OpenDecisions.ToList()) s.Answer(q.Id, q.SafeOption); s.AdvanceDay(); }
        var final = s.Postseason!.Series.First(x => x.Round == Postseason.ThirdFinal);
        // The final's better seed hires you, and has won it tonight.
        if (s.HumanTeam != final.Higher)
        {
            s.Job.Vacancies.Add(new Vacancy { TeamId = final.Higher.Id, Opened = s.Today, Status = "offered", DecideOn = s.Today.AddDays(7) });
            Assert.Null(s.AcceptOffer(final.Higher.Id));
        }
        // The stage's first night, left in the middle of your game: no series has moved to another day.
        while (!s.HumanPlaysToday) s.AdvanceDay();
        var (first, played) = s.BeginLiveDay();
        first!.Step(); s.SaveNow(); SqliteConnection.ClearAllPools();
        var back = GameSession.Load(path);
        Assert.Equal(s.Postseason!.Series.Where(x => !x.Complete).Select(x => (x.Round, x.NextOn)), back.Postseason!.Series.Where(x => !x.Complete).Select(x => (x.Round, x.NextOn)));
        Assert.True(back.HumanPlaysToday);
        s.FinishLiveDay(first, played);
        var night = s.Today;
        final.Games.Add(new GameSimulator().Simulate(final.Higher, final.Lower, s.League.Rules, 7, date: night));
        final.HigherWins = 2; final.LowerWins = 1; final.NextOn = null;
        s.AdvanceDay();
        string title = $"{s.HumanTeam.FullName} win the Third-place tournament";
        var told = Assert.Single(s.Inbox, m => m.Title == title);
        Assert.Equal(night, told.Date); Assert.Contains("2-1", told.Body);
        var review = Assert.Single(s.Inbox, m => m.Date == night && m.Category == "Board" && m.Body.Contains("Result: "));
        _out.WriteLine(told.Body + "\n" + review.Body);
        Assert.Equal(night, review.Date);
        Assert.Contains($"The Third-place tournament is in the cabinet: 2-1 over {final.Lower.TheFullName} in the final.", review.Body);
        Assert.Contains(s.CoachHonours(), h => h.Text.Contains("Third-place tournament winners with"));
        Assert.Equal("we win the Third-place tournament", s.TitleWon(told));
        long before = s.HumanTeam.Money.Balance;
        while (s.Postseason!.Stage == "Conference Finals") s.AdvanceDay();
        Assert.Single(s.Inbox, m => m.Title == title);   // once
        Assert.True(s.HumanTeam.Money.Balance > before);
    }

    private static GameSession Providence()
    {
        var (_, w) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(77, 2026, GameSession.DefaultFullSim);
        return GameSession.NewGame(77, w.College!.Programs.First(p => p.FullName.StartsWith("Providence")).Id, null);
    }

    [Fact]
    public void A_promised_man_left_on_the_bench_doesnt_let_you_off_and_a_hurt_one_does()
    {
        var s = Providence(); var c = s.TrailWorld!;
        void To(DateOnly d) { while (s.Today < d) { foreach (var q in s.OpenDecisions.ToList()) s.Answer(q.Id, q.SafeOption); s.AdvanceDay(); } }
        To(new DateOnly(2026, 12, 14));
        var order = s.HumanTeam.Roster.Where(p => p.IsAvailable(s.Today)).OrderByDescending(p => s.MyStats.GetValueOrDefault(p.Id)?.Minutes ?? 0).ToList();
        var (star, sat, hurt) = (order[0], order[^1], order[^2]);
        foreach (var p in new[] { star, sat, hurt }) c.Pledges.Add(new RecruitPledge { PlayerId = p.Id, ProgramId = s.HumanTeam.Id, Season = c.Season.Year });
        // One has not been used; the other was hurt from the first week.
        s.MyStats.Remove(sat.Id); s.MyStats.Remove(hurt.Id);
        // Run 594: out for real, not only in his history (he could play, and on another run of results played seven games).
        hurt.Injury = new Injury { Name = "Sprained ankle", Occurred = new DateOnly(2026, 11, 1), ReturnDate = new DateOnly(2027, 2, 20) };
        hurt.InjuryHistory.Add(hurt.Injury);
        Assert.Equal(new[] { sat }, s.PromisesSlipping());
        var card = Assert.Single(Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()), t => t.Key == $"promise-{sat.Id}");
        _out.WriteLine($"{card.Title}. {card.Detail}");
        Assert.Contains("played in 0 and started 0", card.Detail);
        Assert.True(s.PromiseSoFar(sat).Fit >= 6); Assert.True(s.PromiseSoFar(star).Held);
        To(new DateOnly(2027, 1, 19));
        string Status(Player p) => c.Pledges.First(x => x.PlayerId == p.Id).Status;
        Assert.Equal(("kept", "broken", "pending"), (Status(star), Status(sat), Status(hurt)));
        _out.WriteLine(s.Inbox.First(m => m.Title == $"Promise broken: {sat.Name}").Body);
        Assert.Empty(s.PromisesSlipping());
        To(new DateOnly(2027, 2, 17));
        Assert.Equal("lapsed", Status(hurt));
        Assert.Contains(s.Inbox, m => m.Title == $"Promise on hold: {hurt.Name}" && m.Body.Contains("fit for only"));
    }
}
