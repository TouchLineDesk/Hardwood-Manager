using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 576, a bug-fix run on hunts 123 and 124: letters and pages that said something untrue. H937, H947, H949, H950, H951, H955,
/// H956, H957, H958, H959, H960 and H961.</summary>
[Collection(SharedUiState.Name)]
public class Run576LettersTests
{
    private readonly ITestOutputHelper _out;
    public Run576LettersTests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static void Settle(Window w) { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static void Shot(Window w, string name)
    {
        if (Dir is not { } dir) return;
        Directory.CreateDirectory(dir); Settle(w); w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run576-{name}.png"));
    }
    private static void WithWindow(GameSession s, Action<MainWindow, MainViewModel> body, double scale = 1.3, double width = 1280, double height = 800)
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

    // ---- H957

    [Fact]
    public void A_veteran_below_the_top_league_has_a_past()
    {
        string path = Path.Combine(Path.GetTempPath(), $"hw-576-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = GameSession.NewGame(124, ClubId(124, "South Bay"), path);
            s.AdvanceDay();
            var before = s.LowerCareers.Before!;
            var men = s.World.Competitions.Where(c => UsaPyramid.IsPyramid(c.Key) && c.Profile.Kind == CompetitionKind.Domestic).SelectMany(c => c.Clubs).SelectMany(t => t.Roster).ToList();
            foreach (var g in men.GroupBy(p => Math.Min(38, p.Age(s.Today))).OrderBy(g => g.Key))
                _out.WriteLine($"{g.Key}: {g.Count()} men, {g.Average(p => before.GetValueOrDefault(p.Id)?.Games ?? 0):0} games, points {g.Min(p => before.GetValueOrDefault(p.Id)?.Points ?? 0)} to {g.Max(p => before.GetValueOrDefault(p.Id)?.Points ?? 0)}");
            Assert.All(men.Where(p => p.Age(s.Today) <= 22), p => Assert.False(before.ContainsKey(p.Id)));
            Assert.All(men.Where(p => p.Age(s.Today) >= 32 && !s.League.Careers.ContainsKey(p.Id)), p => Assert.True(before[p.Id].Points >= 1_000, $"{p.Name}, {p.Age(s.Today)}: {before[p.Id].Points}"));
            // What was behind him is not news, and isn't kept as a list of milestones either.
            var old = men.First(p => before.GetValueOrDefault(p.Id) is { Points: >= 2_500 });
            Assert.True(s.LowerCareers.Has(old.Id, "points", 1_000));
            Assert.True(s.LowerCareerOf(old.Id)!.Points >= before[old.Id].Points);
            Assert.True(s.LowerCareers.Milestones.Count < 50, $"{s.LowerCareers.Milestones.Count} kept");
            // The milestone board reads the same book: a man five short of 5,000 is chasing it.
            var chaser = s.HumanTeam.Roster.OrderByDescending(p => p.CurrentAbility).First(p => before.ContainsKey(p.Id) && !p.IsHurt(s.Today));
            var kept = before[chaser.Id];
            before[chaser.Id] = new LowerTotals { Games = 300, Points = 4_995 - (s.LowerCareerOf(chaser.Id)!.Points - kept.Points), Rebounds = 700, Assists = 700 };
            var board = s.MilestoneChase();
            var chases = board.Others.Prepend(board.Lead!).Where(c => c.In == MilestoneChase.Ledger.Lower && c.Player != null).ToList();
            Assert.All(chases, c => Assert.Equal(s.LowerCareerOf(c.Player.Id)!.Of(c.Stat), c.Total));
            Assert.Contains(chases, c => c.Player == chaser && c.Stat == "points" && c.At == 5_000 && c.Total == 4_995);
            before[chaser.Id] = kept;
            // Loaded again, the same; the same man has the same past in a new career.
            s.SaveNow();
            var back = GameSession.Load(path);
            Assert.Equal(before.Count, back.LowerCareers.Before!.Count);
            Assert.Equal(before[old.Id].Points, back.LowerCareers.Before[old.Id].Points);
            Assert.Equal(before[old.Id].Points, Hardwood.Core.Season.LowerCareers.YearsBefore(s.World.Clubs.First(t => t.Roster.Contains(old)).Roster, s.Today).First(x => x.Id == old.Id).Past.Points);
            // A book opened before the field existed goes on as it was.
            back.LowerCareers.Before = null;
            Assert.Null(back.LowerCareers.Past.GetValueOrDefault(old.Id));
            back.AdvanceDay();
            Assert.Null(back.LowerCareers.Before);
        }
        finally { try { File.Delete(path); } catch { } }
    }

    /// <summary>Opt-in (HW_LOWER=days): who passes 1,000 points below the top league, by age.</summary>
    [Fact]
    public void Measure_who_passes_a_thousand()
    {
        if (!int.TryParse(Environment.GetEnvironmentVariable("HW_LOWER"), out int days)) return;
        var s = GameSession.NewGame(124, ClubId(124, "South Bay"), null);
        if (Environment.GetEnvironmentVariable("HW_LOWER_BASE") == "1") { s.AdvanceDay(); s.LowerCareers.Before = null; days--; }   // as it was before
        for (int i = 0; i < days; i++) { if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay(); }
        var told = s.LowerCareers.Milestones.Where(m => m.TeamId != 0).ToList();
        var ages = told.Where(m => m.Stat == "points" && m.Threshold == 1_000).Select(m => (m, age: s.AnyPlayer(m.PlayerId)?.Age(m.Date) ?? 0)).ToList();
        var lines = new List<string> { $"{s.Today}: {told.Count} marks, {ages.Count} men passed 1,000 points; over 30: {ages.Count(a => a.age > 30)}; by age {string.Join(" ", ages.GroupBy(a => a.age).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}"))}" };
        lines.Add("by mark: " + string.Join(", ", told.GroupBy(m => (m.Stat, m.Threshold)).OrderBy(g => g.Key).Select(g => $"{g.Key.Stat} {g.Key.Threshold}: {g.Count()}")));
        lines.AddRange(s.Inbox.Where(m => m.Title.StartsWith("Milestone:")).Select(m => $"{m.Date} {m.Title} | {m.Body}"));
        foreach (var l in lines) _out.WriteLine(l);
        if (Dir is { } dir) File.WriteAllLines(Path.Combine(dir, "lower.txt"), lines);
    }

    // ---- H958

    [Fact]
    public void Nobody_is_at_home_on_a_neutral_floor()
    {
        var s = GameSession.NewGame(31, ClubId(31, "Duke"), null);
        int us = s.HumanTeam.Id;
        s.World.College!.Season.RoundDates["ACC tournament"] = Enumerable.Range(9, 5).Select(d => new DateOnly(2027, 3, d)).ToList();
        CollegeGame G(string? ev, string stage, int round, bool home = true) => new() { HomeId = home ? us : 9, AwayId = home ? 9 : us, Event = ev, Stage = stage, Round = round };
        Assert.Equal("on a neutral court, in the ACC tournament final", s.RivalryPlace(G("ACC tournament", "Conference tournament", 4), us));
        Assert.Equal("on a neutral court, in the ACC tournament", s.RivalryPlace(G("ACC tournament", "Conference tournament", 2, home: false), us));
        Assert.Equal("on a neutral court, in March Madness", s.RivalryPlace(G(CollegeWorld.Madness, "March Madness", 2), us));
        Assert.Equal("at home", s.RivalryPlace(G(null, "Conference", 0), us));
        Assert.Equal("on the road", s.RivalryPlace(G(null, "Conference", 0, home: false), us));
    }

    // ---- H959

    [Fact]
    public void The_last_window_says_who_is_going_to_the_World_Cup()
    {
        var s = GameSession.NewGame(31, 1, null);
        var h = s.World.International; var job = s.NationalJobState;
        var windows = FibaCalendar.InYear(2026).Concat(FibaCalendar.InYear(2027)).Where(e => e.Kind == FibaEventKind.Window && Qualifying.TargetOf(e) == "2027 World Cup" && e.Start >= s.Today).OrderBy(e => e.Start).ToList();
        Assert.True(windows.Count >= 2);
        job.Code = "EGY"; job.Name = "Egypt";
        foreach (var w in windows)
        {
            Assert.Equal(("", ""), s.QualifiedLines("2027 World Cup"));   // nothing is settled yet
            Qualifying.Play(h, w, NationalTeams.For(s, w.Start), s.Seed);
        }
        var ranked = NationalTeams.Ranked(s);
        int going = 0, missing = 0;
        foreach (var (group, codes) in h.Cycles[0].Groups)
            foreach (var code in codes)
            {
                job.Code = code; job.Name = NationalTeams.ByCode(code)!.Name;
                var (title, line) = s.QualifiedLines("2027 World Cup");
                bool inPlace = s.MyQualifyingGroup(ranked)!.Mine!.InPlace;
                Assert.Equal(inPlace ? $"{job.Name} are going to the World Cup" : $"{job.Name} miss the World Cup", title);
                Assert.Contains($" in {group}, ", line);
                Assert.Equal(job.Name == WorldCup.EventIn(2027)!.Where, line.Contains("as its hosts"));
                Assert.Equal(inPlace && !line.Contains("as its hosts"), line.Contains("We've qualified"));
                if (inPlace) going++; else missing++;
                if (code is "EGY" or "GBR" or "QAT") _out.WriteLine(title + "\n" + line);
                Assert.Equal(("", ""), s.QualifiedLines("2029 continental championships"));
            }
        _out.WriteLine($"{going} going, {missing} not");
        Assert.Equal(32, going);
        Assert.True(missing > 5);
    }

    // ---- H960

    [Fact]
    public void Each_tier_says_the_games_it_plays()
    {
        var s = GameSession.NewGame(31, 1, null);
        foreach (var key in new[] { UsaPyramid.Tier2, UsaPyramid.Tier3, UsaPyramid.Tier4, UsaPyramid.Tier5 })
        {
            var c = s.World[key];
            var rules = LeagueBook.WorldRules(c, c.Clubs.Count).ToDictionary(x => x.Item1, x => x.Item2);
            int each = c.Season.Fixtures.Count(f => f.Stage == CompetitionSeason.RegularSeason && (f.HomeId == c.Clubs[0].Id || f.AwayId == c.Clubs[0].Id));
            _out.WriteLine($"{c.Profile.Name}: {rules["Season"]} | {rules["Playoffs"]}");
            Assert.StartsWith($"{each} games, from October 14 to April 8. ", rules["Season"]);
            Assert.StartsWith(key == UsaPyramid.Tier2 ? "The second-placed club in each division (8 clubs)" : "The top two in each division (16 teams)", rules["Playoffs"]);
        }
        // Every other league reads as it did.
        foreach (var c in s.World.Competitions.Where(c => !UsaPyramid.IsPyramid(c.Key) && c.Season.Fixtures.Count > 0))
        {
            string season = LeagueBook.WorldRules(c, c.Clubs.Count).First(x => x.Item1 == "Season").Item2;
            Assert.Contains(" games), from ", season);
        }
    }

    // ---- H961

    [Fact]
    public void More_than_for_anyone_else_only_when_the_book_knows()
    {
        var s = GameSession.NewGame(124, 1, null);
        int us = s.HumanTeam.Id, other = s.League.Teams.First(t => t.Id != us).Id;
        var p = s.HumanTeam.Roster[0];
        string Told(int games, params (int Club, int Games)[] by)
        {
            s.League.Careers[p.Id] = new CareerTotals { PlayerId = p.Id, Seasons = 14, Games = games, RealHonours = true, GamesByTeam = by.ToDictionary(x => x.Club, x => x.Games) };
            return s.LegendFarewells(new[] { p });
        }
        var bridges = Told(923, (us, 373));   // 550 real games, all in Charlotte: the book has no club for them
        _out.WriteLine(bridges);
        Assert.Contains("373 of his 923 games in your colours. ", bridges);
        Assert.Contains("all 1,200 of his games in your colours.", Told(1200, (us, 1200)));   // bug run B8: was "1,200 of his 1,200 ..., more than for anyone else"
        Assert.Contains("more than for anyone else", Told(900, (us, 500), (other, 400)));
        Assert.DoesNotContain("more than for anyone else", Told(900, (us, 400), (other, 500)));
        // The games with no club could have been for the other one: 350 known and 150 not make 500.
        Assert.DoesNotContain("more than for anyone else", Told(900, (us, 400), (other, 350)));
        Assert.DoesNotContain("longest with", Lineage.CareerLine(s.League.Careers[p.Id], _ => "Phoenix Suns"));
        // A real man the book had nothing on before the career.
        s.League.Careers[p.Id] = new CareerTotals { PlayerId = p.Id, Seasons = 7, Games = 480, GamesByTeam = { [us] = 480 } };
        Assert.DoesNotContain("more than for anyone else", s.LegendFarewells(new[] { p }));
        Told(900, (us, 500), (other, 400));
        var line = Lineage.CareerLine(s.League.Careers[p.Id], _ => "Phoenix Suns");
        Assert.EndsWith("mostly with the Phoenix Suns", line);
        Told(923, (us, 373));
        Assert.DoesNotContain("Phoenix", Lineage.CareerLine(s.League.Careers[p.Id], _ => "Phoenix Suns"));
    }

    // ---- H947

    [Fact]
    public void A_safe_team_isnt_told_only_the_title_will_do()
    {
        var c = GameSession.NewGame(31, ClubId(31, "Creighton"), null).World.College!;
        var p = new BracketProjection { Seeds = { [1] = 9, [2] = 11, [3] = 5, [4] = 12 }, LastFourIn = { 2 }, AutoBids = { [4] = "MVC" } };
        Assert.StartsWith("Bracketology has us in as a No. 9 seed: a win makes sure of it", GameSession.MarchStakes(c, p, 1, 4));
        Assert.StartsWith("We're one of the last four in", GameSession.MarchStakes(c, p, 2, 4));
        Assert.StartsWith("Bracketology has us as a No. 5 seed", GameSession.MarchStakes(c, p, 3, 4));
        Assert.Equal("Bracketology has us among the last four in, with nothing left to play.", GameSession.MarchStakes(c, p, 2, 4, plays: false));
        Assert.Equal("Bracketology has us in as a No. 5 seed, with nothing left to play.", GameSession.MarchStakes(c, p, 3, 4, plays: false));
        Assert.StartsWith("Our only way into March Madness is the automatic bid: win four games in four days.", GameSession.MarchStakes(c, p, 5, 4));
        // Bug run B9: Creighton, 17-13 in a league with several bids, got in on two wins. A losing team or a one-bid league has only the title.
        Assert.True(GameSession.CouldDo(17, 13, 4)); Assert.False(GameSession.CouldDo(10, 20, 6)); Assert.False(GameSession.CouldDo(24, 6, 1));
    }

    // ---- H949

    [Fact]
    public void A_senior_was_there_four_years()
    {
        var horn = new LegacyInductee { Name = "Matthew Horn", First = 2026, Last = 2026, G = 34, Pts = 620, Reb = 200, Ast = 90 };
        Assert.Equal("2023-27", horn.Years);
        Assert.Equal("620 points, 200 rebounds, 90 assists in 34 games in 2026-27", horn.Line);
        var brady = new LegacyInductee { First = 2026, Last = 2027, G = 66, Pts = 1_300 };
        Assert.Equal("2024-28", brady.Years);
        Assert.EndsWith("in 66 games since 2026-27", brady.Line);
        var full = new LegacyInductee { First = 2026, Last = 2029, G = 130, Pts = 2_000 };
        Assert.Equal("2026-30", full.Years);
        Assert.EndsWith("in 130 games", full.Line);
        Assert.Equal("2020-27", new LegacyInductee { IsCoach = true, First = 2020, Last = 2026 }.Years);
    }

    // ---- H950, H951

    [Fact]
    public void The_window_letter_names_the_men_who_went()
    {
        var s = GameSession.NewGame(9, ClubId(9, "Baskonia"), null);
        var window = FibaCalendar.InYear(2026).First(e => e.Kind == FibaEventKind.Window && e.Start >= s.Today);
        while (s.World.International.Duty == null) s.AdvanceDay();
        var ids = s.HumanTeam.Roster.Select(p => p.Id).ToHashSet();
        var called = s.World.International.Duty![0].Lines.Where(l => ids.Contains(l.PlayerId)).ToList();
        Assert.NotEmpty(called);
        var hurt = s.HumanTeam.Roster.First(p => p.Id == called[0].PlayerId);
        while (s.Today < window.End.AddDays(-1)) s.AdvanceDay();
        hurt.Injury = new Injury { Name = "Broken hand", Severity = InjurySeverity.Moderate, Occurred = s.Today, ReturnDate = s.Today.AddDays(40) };
        while (!s.Inbox.Any(m => m.Title.StartsWith("FIBA window:"))) s.AdvanceDay();
        var went = s.World.International.Duty?.FirstOrDefault()?.Lines.Where(l => ids.Contains(l.PlayerId)).ToList() ?? called;
        var letter = s.Inbox.First(m => m.Title.StartsWith("FIBA window:")).Body;
        _out.WriteLine(letter);
        var named = letter.Split("\n\n").Where(l => l.Contains(" (with ")).ToList();
        var played = s.World.International.Windows[^1].Games.SelectMany(g => new[] { g.Home, g.Away }).ToHashSet();
        foreach (var l in called.Where(l => played.Contains(NationalTeams.For(s, s.Today).First(t => t.Nation.Name == l.Nation).Nation.Code)))
            Assert.Contains(named, line => line.StartsWith(l.Nation) && line.Contains(s.AnyPlayer(l.PlayerId)!.Name));
        foreach (var p in s.HumanTeam.Roster.Where(p => went.All(l => l.PlayerId != p.Id))) Assert.DoesNotContain(named, line => line.Contains(p.Name));
    }

    [Fact]
    public void A_cup_bulletin_takes_the_place_of_the_last()
    {
        var s = GameSession.NewGame(31, ClubId(31, "Birmingham"), null);
        var post = typeof(GameSession).GetMethod("PostCup", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        s.PostWorld("Another story", "It stays.");
        foreach (var t in new[] { "the semi-finals are set", "the final is set" }) post.Invoke(s, new object[] { $"The {NbaCup.Name}: {t}", "Next, in Las Vegas:\nA v B" });
        var cup = s.WorldDigest.Where(d => d.Title.Contains(NbaCup.Name)).Select(d => d.Title).ToList();
        Assert.Equal(new[] { $"The {NbaCup.Name}: the final is set" }, cup);
        post.Invoke(s, new object[] { $"Detroit Pistons win the {NbaCup.Name}", "They beat somebody." });
        Assert.DoesNotContain(s.WorldDigest, d => d.Title.Contains("is set"));
        Assert.Contains(s.WorldDigest, d => d.Title == "Another story");
    }

    // ---- H956

    [AvaloniaFact]
    public void The_cup_final_is_in_Las_Vegas()
    {
        var s = GameSession.NewGame(31, 1, null);
        while (s.Schedule.Any(g => (g.Home == s.HumanTeam || g.Away == s.HumanTeam) && g.Date == s.Today) || s.Results.Count == 0) s.AdvanceDay();
        var foe = s.League.Teams.First(t => t != s.HumanTeam);
        s.League.Cup.Current!.Ties.Add(new CupTie { Round = NbaCup.Final, Date = s.Today, HomeId = s.HumanTeam.Id, AwayId = foe.Id, Neutral = true });
        WithWindow(s, (win, vm) =>
        {
            foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
            vm.LiveGames = true; vm.Continue().GetAwaiter().GetResult(); Settle(win);
            var start = Assert.IsType<PreGameViewModel>(vm.CurrentPage).Watch();
            for (int i = 0; i < 400 && !start.IsCompleted; i++) { Settle(win); Thread.Sleep(20); }
            var live = win.GetVisualDescendants().OfType<Control>().Select(c => c.DataContext).OfType<LiveGameViewModel>().First();
            _out.WriteLine(live.Commentary);
            Assert.StartsWith($"Welcome to Las Vegas and the {NbaCup.Name} final: ", live.Commentary);
            Assert.True(live.NeutralFloor);
            Assert.True(LiveGameViewModel.DressFor(s, live.HomeTeam, live.AwayTeam, null).Neutral);
            Shot(win, "cup-final");
        });
    }

    // ---- H937

    [AvaloniaFact]
    public void Home_says_when_a_cup_tie_is_among_the_last_five()
    {
        var s = GameSession.NewGame(31, 1, null);
        while (s.MyGames().Count(g => g.Played) < 2) s.AdvanceDay();
        string Sub() { string t = ""; WithWindow(s, (win, vm) => { vm.Navigate("Home"); Settle(win); t = Assert.IsType<HomeViewModel>(vm.CurrentPage).Last5Sub; _out.WriteLine(t); Shot(win, t.EndsWith("all games") ? "home-cup" : "home"); }); return t; }
        Assert.DoesNotContain("all games", Sub());
        // A cup tie, lost the day before.
        s.League.Cup.Current!.Ties.Add(new CupTie { Round = NbaCup.QuarterFinal, Date = s.Today.AddDays(-1), HomeId = s.HumanTeam.Id, AwayId = s.League.Teams.First(t => t != s.HumanTeam).Id, HomePoints = 90, AwayPoints = 99 });
        Assert.EndsWith(" · all games", Sub());
    }

    // ---- H955

    [AvaloniaFact]
    public void Recruiting_opens_on_men_to_call()
    {
        var s = GameSession.NewGame(31, ClubId(31, "Providence Friars"), null);
        WithWindow(s, (win, vm) =>
        {
            vm.Navigate("Recruiting"); Settle(win);
            var page = Assert.IsType<RecruitingViewModel>(vm.CurrentPage);
            Assert.Equal("Best fits", page.View);
            Assert.NotEmpty(page.Board);
            Shot(win, "recruiting");
            // The first man you put on the board doesn't turn the page.
            s.BoardProspect(page.Board[0].Player); page.Refresh();
            Assert.Equal("Best fits", page.View);
            // The next visit opens on the board, now that a man is on it, and lists only him.
            page.Pick(page.Board[3].Player);
            vm.Navigate("Home"); Settle(win); vm.Navigate("Recruiting"); Settle(win);
            Assert.Equal("My board", page.View);
            Assert.Single(page.Board);
            // A list you picked yourself stays.
            page.View = "Committed"; page.Refresh();
            vm.Navigate("Home"); Settle(win); vm.Navigate("Recruiting"); Settle(win);
            Assert.Equal("Committed", page.View);
        });
        // With a man on it, the board is the page.
        WithWindow(s, (win, vm) =>
        {
            vm.Navigate("Recruiting"); Settle(win);
            Assert.Equal("My board", Assert.IsType<RecruitingViewModel>(vm.CurrentPage).View);
        });
    }
}
