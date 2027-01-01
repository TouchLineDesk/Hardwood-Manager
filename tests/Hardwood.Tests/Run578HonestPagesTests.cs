using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 578: a conference title is told and kept (K106), hunt 125's H971, H972 and H974 to H977, and the three Lows left from run 577's review.</summary>
[Collection(SharedUiState.Name)]
public class Run578HonestPagesTests
{
    private readonly ITestOutputHelper _out;
    public Run578HonestPagesTests(ITestOutputHelper o) => _out = o;

    private static GameSession College(string school, ulong seed)
    {
        var (_, world) = RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        return GameSession.NewGame(seed, world.College!.Programs.First(p => p.City == school).Id, null);
    }

    // ---- K106

    private static CollegeWorld FourTeams(out List<int> ids, out string key)
    {
        var (_, world) = RealWorldData.NewWorld(9, 2026, GameSession.DefaultFullSim);
        var c = world.College!; c.Season.Games.Clear();
        key = c.Active.First().Key; ids = c.InConference(key).Take(3).Select(t => t.Id).ToList();
        return c;
    }
    private static CollegeGame Game(int home, int away, int? hp, int? ap, int day) => new() { HomeId = home, AwayId = away, HomePts = hp, AwayPts = ap, Stage = "Conference", Date = new DateOnly(2027, 2, 1).AddDays(day) };

    [Fact]
    public void A_conference_is_won_when_nobody_can_catch_you_and_shared_when_all_have_finished()
    {
        var c = FourTeams(out var t, out var key); var (a, b, d) = (t[0], t[1], t[2]);
        var g = c.Season.Games;
        g.AddRange(new[] { Game(a, b, 70, 60, 0), Game(a, d, 70, 60, 1), Game(b, d, 70, 60, 2), Game(b, a, null, null, 3), Game(d, a, null, null, 4), Game(d, b, null, null, 5) });
        Assert.Empty(c.ConferenceWinners(key));                       // a 2-0, b 1-1 with two to play: b can still reach 3-1
        Assert.True(c.SettlesConference(g[3], a));                    // a win at b's settles it
        Assert.False(c.SettlesConference(g[3], b));
        g[3].HomePts = 60; g[3].AwayPts = 65;
        Assert.Equal(new[] { a }, c.ConferenceWinners(key));          // 3-0 with one to play, b 1-2
        Assert.True(c.SettlesConference(g[3], a));                    // the same asked after it is recorded

        g[3].HomePts = 70; g[3].AwayPts = 65; g[4].HomePts = 60; g[4].AwayPts = 65;   // a 3-1 and finished, b 2-1 with one to play
        Assert.Empty(c.ConferenceWinners(key));                       // level is still open: nobody is told yet
        g[5].HomePts = 60; g[5].AwayPts = 65;
        Assert.Equal(new[] { a, b }.Order(), c.ConferenceWinners(key));
        var h = c.ConferenceHonourOf(a, c.Season.Year);
        Assert.True(h is { Regular: true, Shared: true, Tournament: false });
        Assert.Equal($"shared the {h.Conference} title", h.Line);
        Assert.Equal("won the A-10 and its tournament", new ConferenceHonour("A-10", true, false, true).Line);
        Assert.Equal("won the A-10 tournament", new ConferenceHonour("A-10", false, false, true).Line);
    }

    [Fact]
    public void A_season_kept_before_this_claims_nothing()
    {
        var c = FourTeams(out var t, out _);
        var old = JsonSerializer.Deserialize<CollegeAwards>("{\"Year\":2025}")!;
        Assert.Null(old.ConferenceWinners); c.Awards.Add(old);
        Assert.False(c.ConferenceHonourOf(t[0], 2025).Any);
        Assert.DoesNotContain("LeagueTitleTold", JsonSerializer.Serialize(new CollegeSeason()));
        Assert.DoesNotContain("ConferenceWinners", JsonSerializer.Serialize(new CollegeAwards()));
        var kept = JsonSerializer.Deserialize<CollegeAwards>(JsonSerializer.Serialize(new CollegeAwards { Year = 2026, ConferenceWinners = new() { ["r-a10"] = new() { t[1] } }, TournamentWinners = new() { ["r-a10"] = t[1] } }))!;
        c.Awards.Add(kept);
        Assert.Equal("won the A-10 and its tournament", c.ConferenceHonourOf(t[1], 2026).Line);
    }

    /// <summary>A season at the best program of a small league: the title is told the day it is certain, once, and kept.</summary>
    [Fact]
    public void Winning_the_conference_is_told_once_and_kept()
    {
        // Logic run L5: the first of a few seasons he wins (on 125 they now finish 9-7): the rule is about how a title is told, not who wins it.
        GameSession s = null!; CollegeWorld c = null!; int me = 0, g = 0; string conf = "", key = ""; DateOnly? sure = null;
        for (ulong seed = 125; seed < 133 && sure == null; seed++)
        {
            s = College("Gonzaga", seed); c = s.World.College!; me = s.HumanTeam.Id; conf = s.MyConference!.Short; key = s.MyConference.Key; g = 0;
            while (!c.Season.Selected && g++ < 260) { s.AdvanceDay(); if (sure == null && c.ConferenceWinners(key).Contains(me)) sure = s.Today; }
        }
        var (w, l) = c.ConferenceRecord(me);
        _out.WriteLine($"{conf}: {w}-{l}, certain on {sure}");
        Assert.NotNull(sure);
        var told = s.Inbox.Where(m => GameSession.IsProudMoment(m) && (m.Title == $"Champions: we win the {conf}" || m.Title == $"Champions: we share the {conf} title")).ToList();
        foreach (var m in told) _out.WriteLine($"{m.Date}: {m.Title}\n{m.Body}");
        Assert.InRange(sure.Value.DayNumber - Assert.Single(told).Date.DayNumber, 0, 1);
        Assert.Contains(s.CoachHonours(), h => h.Text.Contains($"{conf} c") && h.Text.Contains("champions with"));

        while (s.Phase != SessionPhase.Offseason && g++ < 460) s.AdvanceDay();
        var honours = s.CoachHonours().Select(h => h.Text).ToList(); foreach (var h in honours) _out.WriteLine(h);
        Assert.NotNull(c.Awards.Last(a => a.Year == 2026).ConferenceWinners);
        Assert.Contains(honours, h => h.Contains($"{conf} c"));
        string line = c.ConferenceHonourOf(me, 2026).Line;
        Assert.Contains(s.Inbox, m => m.Category == "Board" && m.Body.Contains("Result: ") && m.Body.Contains($"; {line} ("));
        Assert.Contains(line, s.Coach.SeasonLog.Last().Result);
        // Every conference has a winner on record.
        Assert.Equal(c.Active.Count(), c.Awards.Last(a => a.Year == 2026).ConferenceWinners!.Count);
    }

    [Fact]
    public void A_shared_title_names_who_shares_it()
    {
        var s = College("Dayton", 31); var c = s.World.College!; int me = s.HumanTeam.Id; string conf = s.MyConference!.Short;
        var rivals = c.InConference(s.MyConference.Key).Where(t => t.Id != me).Take(2).ToList();
        c.Season.Games.Clear();
        c.Season.Games.AddRange(new[] { Game(me, rivals[0].Id, 70, 60, 0), Game(rivals[0].Id, me, 70, 60, 1), Game(me, rivals[1].Id, 70, 60, 2), Game(rivals[0].Id, rivals[1].Id, null, null, 3) });
        s.TellLeagueTitle(c); Assert.DoesNotContain(s.Inbox, GameSession.IsProudMoment);   // the rival can still draw level, and hasn't yet
        c.Season.Games[3].HomePts = 80; c.Season.Games[3].AwayPts = 60;
        s.TellLeagueTitle(c); s.TellLeagueTitle(c);
        var m = Assert.Single(s.Inbox, GameSession.IsProudMoment); _out.WriteLine($"{m.Title}\n{m.Body}");
        Assert.Equal($"Champions: we share the {conf} title", m.Title);
        Assert.StartsWith($"We finish level at the top with {rivals[0].FullName}: 2-1 in the {conf}.", m.Body);
        s.Job.HiredOn = s.Today.AddDays(-1);   // Home shows what came after his first day
        Assert.Contains(s.ProudMoments(), x => x.Id == m.Id);
    }

    // ---- H975

    [Fact]
    public void The_press_lets_an_old_defeat_go()
    {
        var on = new DateOnly(2026, 11, 25);
        Assert.False(GameSession.OldNews(on, 5, new[] { (on, 5, false) }));
        Assert.False(GameSession.OldNews(on, 5, new[] { (on, 5, false), (on.AddDays(2), 6, true) }));
        Assert.True(GameSession.OldNews(on, 5, new[] { (on, 5, false), (on.AddDays(4), 5, true) }));
        Assert.True(GameSession.OldNews(on, 5, new[] { (on, 5, false), (on.AddDays(2), 6, false), (on.AddDays(4), 7, false) }));
        Assert.Equal(("", "won 2 straight", "lost 3 straight", ""), (GameNightViewModel.StreakWords("W1"), GameNightViewModel.StreakWords("W2"), GameNightViewModel.StreakWords("L3"), GameNightViewModel.StreakWords("L1")));
    }

    // ---- H971

    [Fact]
    public void Guessed_career_games_are_neither_printed_nor_celebrated()
    {
        var s = GameSession.NewGame(125, RealWorldData.NewWorld(125).League.Teams.First(t => t.FullName.StartsWith("Utah")).Id, null);
        var all = s.League.Teams.SelectMany(t => t.Roster).ToList();
        CareerTotals Of(string n) => s.League.Careers[all.First(p => p.Name == n).Id];
        Assert.Equal((492, 388, 514), (Of("Lauri Markkanen").Games, Of("Tyrese Maxey").Games, Of("Luka Dončić").Games));
        Assert.True(RealCareers.GamesKnown("Lauri Markkanen", Of("Lauri Markkanen")));
        Assert.True(RealCareers.GamesKnown("Nobody Real", new CareerTotals { Games = 3 }));
        var guessed = all.Where(p => s.League.Careers.TryGetValue(p.Id, out var c) && !RealCareers.GamesKnown(p.Name, c)).ToList();
        _out.WriteLine($"{guessed.Count} without their real games");
        Assert.InRange(guessed.Count, 40, 62);
        foreach (var p in guessed)
        {
            var c = s.League.Careers[p.Id]; var card = CollectorCard.BackOf(s, p);
            Assert.DoesNotContain($"{c.Games} games", JsonSerializer.Serialize(card));
        }
        int day = 0; while (s.Phase != SessionPhase.RegularSeason && day++ < 60) s.AdvanceDay();
        foreach (var p in guessed) s.League.Careers[p.Id].Games = 499;   // on the edge of a mark
        while (s.MyRecord.Games < 6 && day++ < 90) s.AdvanceDay();
        Assert.DoesNotContain(s.League.Records.Milestones, m => m.Stat == "games" && guessed.Any(p => p.Id == m.PlayerId));
        Assert.DoesNotContain(s.League.Teams.SelectMany(s.CareerMarksFor), m => m.Stat == "games" && guessed.Any(p => p.Id == m.PlayerId));
    }

    // ---- H972

    [Fact]
    public void The_new_arena_counts_a_season_once_it_is_certain_and_says_since_when()
    {
        var s = College("Duke", 31); var c = s.World.College!; var t = s.HumanTeam;
        var needs = NewArena.Needs(c, t);
        Assert.Equal(new[] { "0 since 2026-27", "0 since 2026-27" }, needs.Skip(1).Select(n => n.Now));
        var games = c.GamesOf(t.Id);
        foreach (var g in games) { bool home = g.HomeId == t.Id; (g.HomePts, g.AwayPts) = home ? (80, 60) : (60, 80); }
        Assert.Equal("1 since 2026-27", NewArena.Needs(c, t)[1].Now);
        c.Season.Selected = true;
        Assert.Equal("0 since 2026-27", NewArena.Needs(c, t)[2].Now);
        c.Season.Seeds[t.Id] = 1;
        Assert.Equal(("1 since 2026-27", true), (NewArena.Needs(c, t)[2].Now, NewArena.Needs(c, t)[2].Met));
        // Five seasons on record: no "since", and this one takes the oldest one's place only when that helps.
        for (int y = c.Season.Year - 5; y < c.Season.Year; y++) c.Awards.Add(new CollegeAwards { Year = y, Records = { [t.Id] = new[] { 20, 12, -1 } } });
        Assert.Equal("5", NewArena.Needs(c, t)[1].Now);
        foreach (var g in games) g.HomePts = g.AwayPts = null;
        c.Season.Selected = false; c.Season.Seeds.Clear();
        Assert.Equal(("5", "0"), (NewArena.Needs(c, t)[1].Now, NewArena.Needs(c, t)[2].Now));
    }

    // ---- H974

    [Fact]
    public void A_coach_who_walks_out_waits_for_his_plaque_too()
    {
        var s = College("Drake", 9); var cw = s.World.College!; var me = s.HumanTeam;
        for (int y = 2019; y < 2026; y++) cw.MyCareer.Seasons.Add(new CoachSeason { Year = y, ProgramId = me.Id, Program = me.FullName, Wins = 28, Losses = 7, Seed = 3, Reached = y == 2025 ? 7 : 3 });
        Assert.Null(s.Resign());
        Assert.DoesNotContain(cw.LegacyOf(me.Id).Hall, h => h.IsCoach && h.Name == s.Coach.Name);
        Assert.Contains(cw.LegacyOf(me.Id).Waiting, h => h.Name == s.Coach.Name);
        Assert.DoesNotContain(s.Inbox, m => m.Title.Contains("Hall of Fame"));
        Assert.NotNull(s.HallCases().Single().GoesIn);
    }

    // ---- H977

    [Fact]
    public void The_same_mood_is_not_the_same_crowd()
    {
        double fill = 0.58; const int seats = 18_306;
        var nights = Enumerable.Range(0, 40).Select(i => FanCulture.Crowd(seats, fill, 12, new DateOnly(2026, 11, 1).AddDays(i * 3), i % 29)).ToList();
        Assert.True(nights.Distinct().Count() > 25);
        Assert.All(nights, n => Assert.InRange(n, FanCulture.Crowd(seats, fill - 0.021), FanCulture.Crowd(seats, fill + 0.021)));
        Assert.Equal(nights[3], FanCulture.Crowd(seats, fill, 12, new DateOnly(2026, 11, 10), 3));   // the same night, the same house
        Assert.Equal(FanCulture.Crowd(seats, 1.0), FanCulture.Crowd(seats, 1.0, 12, new DateOnly(2026, 11, 1), 4));
        Assert.True(FanCulture.Crowd(seats, 0.96, 12, new DateOnly(2026, 11, 1), 4) < seats * FanCulture.SoldOutFill);
    }

    // ---- the three Lows from run 577's review

    [Fact]
    public void The_assistants_matchups_are_not_the_coachs_and_no_defender_has_two_men()
    {
        var lg = RealWorldData.NewWorld(11).League; var (us, them) = (lg.Teams[0], lg.Teams[1]);
        var his = CoachAi.HisCall(us, them, null).Stopper!.Value;
        us.Tactic = new Tactic { Auto = false, StarStopperId = his, AssistantsMatchups = true };
        Assert.True(us.Tactic.ChoseOwnPlan()); Assert.False(us.Tactic.OwnMatchups);   // left from the assistant's plan
        us.Tactic = new Tactic { Auto = false, StarStopperId = his };
        Assert.True(us.Tactic.ChoseOwnPlan()); Assert.True(us.Tactic.OwnMatchups);    // an older save, or his own

        var star = CoachAi.TheirStar(them, null, us).star!; var others = them.Roster.Where(p => p != star).Take(2).ToList(); var mine = us.Roster.Where(p => p.Id != his).Take(2).ToList();
        us.Tactic = new Tactic { Auto = false, KeepSystem = true, Matchups = new() { [star.Id] = mine[0].Id, [others[0].Id] = his, [others[1].Id] = mine[1].Id } };
        CoachAi.Prepare(us, them, null);
        var m = us.Tactic.Matchups!;
        Assert.Equal(his, us.Tactic.StarStopperId);
        Assert.Equal((his, mine[0].Id, mine[1].Id), (m[star.Id], m[others[0].Id], m[others[1].Id]));
        Assert.DoesNotContain("AssistantsMatchups", JsonSerializer.Serialize(new Tactic()));
        // Another club's matchups are left alone (review).
        var next = lg.Teams[2].Roster.Take(2).ToList();
        us.Tactic.Matchups = new() { [star.Id] = mine[0].Id, [others[0].Id] = his, [next[0].Id] = his, [next[1].Id] = mine[0].Id };
        CoachAi.Prepare(us, them, null);
        Assert.Equal((his, mine[0].Id), (us.Tactic.Matchups[next[0].Id], us.Tactic.Matchups[next[1].Id]));
        Assert.Equal((his, mine[0].Id), (us.Tactic.Matchups[star.Id], us.Tactic.Matchups[others[0].Id]));
        // Handed over and taken back with his plan: his calls, so they are made again for each opponent (review).
        us.Tactic = new Tactic { Auto = false, KeepSystem = true, OwnMatchups = true, StarStopperId = mine[0].Id };
        CoachAi.HandOver(us, them, null); CoachAi.TakeBack(us, them, null, keepHis: true); Assert.True(us.Tactic.AssistantMatches);
        us.Tactic = new Tactic { Auto = false, KeepSystem = true, OwnMatchups = true, StarStopperId = mine[0].Id };
        CoachAi.HandOver(us, them, null); CoachAi.TakeBack(us, them, null, keepHis: false);
        Assert.True(us.Tactic.OwnMatchups); Assert.Equal(mine[0].Id, us.Tactic.StarStopperId);
    }

    // ---- the pages

    private static void Settle(Window w) { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static void Shot(Window w, string name)
    {
        if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is not { Length: > 0 } dir) return;
        Directory.CreateDirectory(dir); var px = new PixelSize((int)w.Bounds.Width, (int)w.Bounds.Height);
        using var bmp = new RenderTargetBitmap(px); bmp.Render(w); bmp.Save(Path.Combine(dir, name + ".png"));
    }
    private static void Show(GameSession s, Action<MainWindow, MainViewModel> body, double scale = 1.3, double width = 1280, double height = 800)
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

    [AvaloniaFact]
    public void Pressing_No_twice_makes_the_double_yours()
    {
        var s = GameSession.NewGame(11, RealWorldData.NewWorld(11).League.Teams[0].Id, null);
        var tac = s.HumanTeam.Tactic; int g = 0; while (s.NextMyGame == null && g++ < 60) s.AdvanceDay();
        Show(s, (w, vm) =>
        {
            vm.Navigate("Tactics"); var t = (TacticsViewModel)vm.CurrentPage!;
            tac.DoubleStar = false; tac.KeepSystem = true; tac.OwnMatchups = false; t.Refresh(); t.SelectedTab = TacticsViewModel.DefenceTab; Settle(w);
            t.StepRows.Single(r => r.Ask == "Double their star?").Choices.Single(c => c.Label == "No").PickCommand.Execute(null); Settle(w);
            Assert.True(tac.OwnMatchups); Assert.False(tac.DoubleStar); Assert.StartsWith("Your call now", t.Status);
            Shot(w, "tactics-no");
        });
    }

    [AvaloniaFact]
    public void A_held_season_says_so_in_a_line_and_takes_you_there()
    {
        var s = GameSession.NewGame(125, RealWorldData.NewWorld(125).League.Teams.First(t => t.FullName.StartsWith("San Antonio")).Id, null);
        int g = 0; while (s.Phase != SessionPhase.Offseason && g++ < 420) s.AdvanceDay();
        while (s.Offseason!.Phase != OffseasonPhase.FreeAgency && g++ < 480) s.AdvanceOffseason();
        while (s.HumanTeam.Roster.Count > 9) s.HumanTeam.Roster.RemoveAt(s.HumanTeam.Roster.Count - 1);
        Assert.NotNull(s.SeasonStartHold());
        Show(s, (w, vm) =>
        {
            vm.Navigate("Offseason"); var page = (OffseasonViewModel)vm.CurrentPage!; page.Tab = OffseasonViewModel.DraftTab; page.Refresh(); Settle(w);
            var line = w.GetVisualDescendants().OfType<TextBlock>().Single(x => x.Name == "SeasonHoldLine" && x.IsEffectivelyVisible);
            _out.WriteLine(line.Text); Assert.StartsWith("The season is held: sign ", line.Text);
            var go = w.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "SeasonHoldGo"); Assert.True(go.IsEffectivelyVisible); Shot(w, "hold-draft");
            go.Command!.Execute(null); Settle(w);
            Assert.True(page.IsFreeAgents); Assert.False(page.CanGoToSeasonHold); Shot(w, "hold-agents");
        });
    }
}
