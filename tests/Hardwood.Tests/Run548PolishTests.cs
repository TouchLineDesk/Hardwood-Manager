using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 548, a bug-fix run on hunt 111: H716, H724, H784, H803, H820, H823, H824, H826 to H829, and K96's first half.</summary>
[Collection(SharedUiState.Name)]
public class Run548PolishTests
{
    private readonly ITestOutputHelper _out;
    public Run548PolishTests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly (double Width, double Height, double Scale)[] Sizes = { (1480, 900, 1.0), (1280, 800, 1.0), (1280, 800, 1.3) };

    private static void Settle(Window w) { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static void Shot(Window w, string name)
    {
        if (Dir is not { } dir) return;
        Directory.CreateDirectory(dir); Settle(w); w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run548-{name}.png"));
    }

    private static void WithWindow(GameSession s, Action<MainWindow, MainViewModel> body)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; bool motion = PlayoffRaceView.Motion;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        PlayoffRaceView.Motion = false;
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show(); vm.AttachSession(s);
            body(window, vm);
        }
        finally
        {
            window?.Close();
            PlayoffRaceView.Motion = motion;
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }

    // ---- H784: a mid-season hire's goal weighs what the club has shown

    [Fact]
    public void A_club_at_the_foot_of_the_table_asks_a_mid_season_hire_for_progress()
    {
        var teams = RealWorldData.NewWorld(31).Item1.Teams;
        SeasonGoal After(int games, int target, int w, int l, bool foot, SeasonGoal goal = SeasonGoal.Playoffs)
        {
            var e = new Expectations { Goal = goal, TargetWins = target }; e.Demands.Add(Demand.MakePlayoffs);
            Board.FitToTable(e, new LeagueContext("L", teams, games, 8, false, null, -10, 0), w, l, foot);
            Assert.Equal(e.Goal == SeasonGoal.Develop, !e.Demands.Contains(Demand.MakePlayoffs));
            Assert.True(e.TargetWins <= target);
            return e.Goal;
        }
        Assert.Equal(SeasonGoal.Develop, After(36, 13, 4, 17, true));    // Juventus Utena, tenth of ten
        Assert.Equal(SeasonGoal.Develop, After(36, 13, 4, 17, false));   // its record alone says it
        Assert.Equal(SeasonGoal.Develop, After(36, 14, 3, 10, true));    // Siauliai, last of ten
        Assert.Equal(SeasonGoal.Develop, After(54, 26, 6, 10, true));    // Seoul, last
        Assert.Equal(SeasonGoal.Develop, After(36, 13, 7, 14, true));    // Utena, last again on another seed, a little behind its pace
        Assert.Equal(SeasonGoal.Develop, After(30, 16, 3, 7, false));    // Manisa: 13 of 20 from a club that has won 3 of 10
        // A club in the pack, near its pace, or at the foot and still on pace, keeps the owner's goal; so does the season's first week.
        Assert.Equal(SeasonGoal.Playoffs, After(54, 26, 6, 10, false));
        Assert.Equal(SeasonGoal.Playoffs, After(82, 43, 20, 22, false));
        Assert.Equal(SeasonGoal.Playoffs, After(36, 10, 6, 10, true));
        Assert.Equal(SeasonGoal.Playoffs, After(82, 43, 1, 4, true));
        Assert.Equal(SeasonGoal.Playoffs, After(36, 19, 4, 4, true));    // a fifth of a win behind
        Assert.Equal(SeasonGoal.Playoffs, After(54, 26, 27, 27, true));  // the table is played out, or the target already reached
        Assert.Equal(SeasonGoal.Playoffs, After(54, 26, 26, 20, false));
        Assert.Equal(SeasonGoal.Title, After(82, 60, 30, 11, false, SeasonGoal.Title));
    }

    [Fact]
    public void The_foot_of_a_table_is_its_last_sixth_and_at_least_two()
    {
        var ten = Enumerable.Range(1, 10).Select(i => (i, 20 - 2 * i, 2 * i)).ToList();   // club 1 best, club 10 last
        Assert.Equal(new[] { 9, 10 }, ten.Where(r => Board.AtTheFoot(ten, r.i)).Select(r => r.i));
        var big = Enumerable.Range(1, 32).Select(i => (i, 40 - i, 8 + i)).ToList();
        Assert.Equal(5, big.Count(r => Board.AtTheFoot(big, r.i)));
        Assert.False(Board.AtTheFoot(ten, 99));
        var tied = Enumerable.Range(1, 10).Select(i => i <= 4 ? (i, 5, 3) : i <= 9 ? (i, 4, 4) : (i, 0, 8)).ToList();
        Assert.Equal(new[] { 10 }, tied.Where(r => Board.AtTheFoot(tied, r.i)).Select(r => r.i));
        var joint = Enumerable.Range(1, 10).Select(i => i <= 7 ? (i, 8, 5) : (i, 3, 10)).ToList();
        Assert.Equal(new[] { 8, 9, 10 }, joint.Where(r => Board.AtTheFoot(joint, r.i)).Select(r => r.i));
        Assert.DoesNotContain(Enumerable.Range(1, 8), i => Board.AtTheFoot(Enumerable.Range(1, 8).Select(x => (x, 5, 5)), i));   // all level: nobody
    }

    // ---- H803: the same record as the printed pace isn't "just short" of it

    [Fact]
    public void A_record_equal_to_the_printed_pace_matched_it()
    {
        var league = new Hardwood.Core.Generation.WorldGenerator(new Hardwood.Core.Rng(3)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        Board.EnsureOwnersAndCoaches(league, 3);
        var ctx = new LeagueContext("LKL", league.Teams, 36, 8, false, null, -10, 0);
        string Review(SeasonGoal goal)
        {
            var job = new JobState { Current = new Expectations { Season = 2026, Goal = goal, TargetWins = 13 }, Confidence = 70, HiredSeason = 2026, HiredWins = 4, HiredLosses = 17 };
            var body = Board.SeasonReview(job, new Coach(), ctx, league.Teams[0], SeasonGoal.Develop, 9, 27, new Dictionary<int, PlayerSeasonStats>(), new DateOnly(2027, 4, 26), 2026).body;
            _out.WriteLine(body); return body;
        }
        Assert.Contains("is pleased: the goal was met, and your 5-10 matched the target's pace (5-10).", Review(SeasonGoal.Develop));
        Assert.Contains("is encouraged: the goal was missed, but your 5-10 matched the target's pace (5-10).", Review(SeasonGoal.Playoffs));
    }

    // ---- H823: scorers before rebounders on the All-League teams

    [Fact]
    public void A_ten_point_centre_on_a_great_team_is_not_all_league()
    {
        var (league, _) = RealWorldData.NewWorld(31);
        var table = new Standings(league);
        var great = league.Teams[0];
        // His club goes 66-16; the scorers' clubs win about half.
        for (int i = 0; i < 82; i++) { var o = league.Teams[1 + i % 20]; if (i < 66) table.Record(great, o, 110, 100); else table.Record(o, great, 110, 100); }
        for (int i = 0; i < 39; i++) for (int k = 1; k <= 20; k += 2) if (i % 2 == 0) table.Record(league.Teams[k], league.Teams[k + 1], 110, 100); else table.Record(league.Teams[k + 1], league.Teams[k], 110, 100);
        for (int i = 0; i < 20; i++) for (int k = 1; k <= 20; k++) table.Record(league.Teams[k], league.Teams[21 + i % 8], 110, 100);
        var stats = new Dictionary<int, PlayerSeasonStats>();
        void Line(Player p, Team t, double pts, double reb, double ast, double blk, double pm, int fga) => stats[p.Id] = new PlayerSeasonStats
        { PlayerId = p.Id, TeamId = t.Id, Season = 2026, Games = 76, Starts = 76, Points = (int)(pts * 76), DReb = (int)(reb * 76), Assists = (int)(ast * 76), Blocks = (int)(blk * 76), PlusMinus = (int)(pm * 76), FGA = fga * 76, Minutes = 34 * 76 };
        var centre = great.Roster[0];
        Line(centre, great, 10.5, 12.2, 2.8, 1.7, 9, 8);
        var scorers = Enumerable.Range(1, 16).Select(i => (P: league.Teams[i].Roster[0], T: league.Teams[i])).ToList();
        foreach (var (p, t) in scorers) Line(p, t, 25, 5, 6, 0.2, 6, 20);
        Line(scorers[0].P, scorers[0].T, 33, 12, 8, 1, 6, 25);
        var a = new AwardsEngine(league, table, stats, new Hardwood.Core.Rng(5)).EndOfSeason(2026, null);
        Assert.Equal(15, a.AllLeague.SelectMany(t => t).Distinct().Count());
        Assert.DoesNotContain(centre.Id, a.AllLeague.SelectMany(t => t));
        Assert.Equal(a.MvpVoting[0].PlayerId, a.AllLeague[0][0]);
        // The most valuable player is on the first team even when the All-League score alone would leave him off it.
        Line(centre, great, 20.5, 16, 2, 3, 14, 14);   // run 550 (H831): only a 20-point man or a playmaker is on an MVP ballot
        foreach (var (p, t) in scorers.Take(6)) Line(p, t, 33, 4, 6, 0.2, 6, 24);
        a = new AwardsEngine(league, table, stats, new Hardwood.Core.Rng(5)).EndOfSeason(2026, null);
        _out.WriteLine(string.Join(", ", a.MvpVoting.Take(3).Select(v => $"{v.Name} {v.StatLine}")));
        Assert.Equal(centre.Id, a.MvpVoting[0].PlayerId);
        Assert.Equal(centre.Id, a.AllLeague[0][0]);
        foreach (var (p, t) in scorers) Line(p, t, 25, 5, 6, 0.2, 6, 20);
        // With a star's production too, the big man is on the first team.
        Line(centre, great, 24, 12.2, 2.8, 1.7, 9, 16);
        Assert.Contains(centre.Id, new AwardsEngine(league, table, stats, new Hardwood.Core.Rng(5)).EndOfSeason(2026, null).AllLeague[0]);
    }

    // ---- H824: the run is the season's

    [Fact]
    public void A_run_longer_than_the_ten_boxes_is_counted_whole()
    {
        MyGame G(int day, bool won) => new(new DateOnly(2026, 11, day), new Team { City = "Test", Name = $"Club {day}", Abbreviation = "TST", Division = "D" }, true, "NBC", "Regular season", won ? 110 : 98, won ? 100 : 104, null);
        var (text, boxes) = ScheduleViewModel.FormLine(Enumerable.Range(1, 14).Select(d => G(d, d <= 2)).ToList());
        Assert.Equal(10, boxes.Count);
        Assert.Equal("Last 10: 0-10 · lost 12 in a row", text);
    }

    // ---- H724: a college team out of March is asked nothing more

    [Fact]
    public void A_college_team_with_no_game_left_is_asked_nothing()
    {
        var (_, world) = RealWorldData.NewWorld(9);
        var team = world.College!.Programs.OrderByDescending(t => Hardwood.Core.World.QuickSim.Strength(t)).ElementAt(200);
        var s = GameSession.NewGame(9, team.Id, savePath: null);
        var cw = s.World.College!;
        int guard = 0;
        while (!cw.Season.Selected && guard++ < 250) { Assert.DoesNotContain(cw.Programs, t => cw.PlayedOut(t.Id)); Answer(s); s.AdvanceDay(); }
        Assert.True(cw.Season.Selected);
        var outOn = new Dictionary<int, int>();   // program → games played when it was first called done
        int asked = -1;
        while (cw.Season.ChampionId == null && guard++ < 300)
        {
            foreach (var t in cw.Programs.Where(t => !outOn.ContainsKey(t.Id) && cw.PlayedOut(t.Id))) outOn[t.Id] = cw.GamesOf(t.Id).Count;
            if (s.MyGamesDone && asked < 0) { asked = s.Media.Decisions.Count; Assert.False(s.MySeasonDone); }   // the AD's review still waits
            Answer(s); s.AdvanceDay();
        }
        _out.WriteLine($"{team.FullName} done with {outOn.GetValueOrDefault(team.Id)} games; {outOn.Count} of {cw.Programs.Count} before the final; {s.Today}");
        Assert.True(asked >= 0);
        Assert.Equal(asked, s.Media.Decisions.Count);
        // Nobody called done ever played again, and only the two finalists weren't.
        foreach (var (id, n) in outOn) Assert.Equal(n, cw.GamesOf(id).Count);
        Assert.InRange(outOn.Count, cw.Programs.Count - 4, cw.Programs.Count - 2);
    }
    private static void Answer(GameSession s) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); }

    // ---- H716: the playoff race at large text

    [AvaloniaFact]
    public void The_playoff_race_keeps_its_type_readable_on_a_narrow_page()
    {
        var (probe, _) = RealWorldData.NewWorld(9);
        var s = GameSession.NewGame(9, probe.Teams.First(t => t.Abbreviation == "SAS").Id, savePath: null);
        while (s.Today < new DateOnly(2027, 1, 20)) { Answer(s); s.AdvanceDay(); }
        WithWindow(s, (w, vm) =>
        {
            foreach (bool open in new[] { true, false })
                foreach (var (width, height, scale) in Sizes)
                {
                    w.ApplyScale(scale); w.Width = width; w.Height = height; vm.Guide.Collapsed = !open;
                    vm.Navigate("Home"); Settle(w); vm.Navigate(MainViewModel.PlayoffRacePage); Settle(w); Settle(w);
                    string at = $"{width}/{scale * 100:0}{(open ? "" : " shut")}";
                    var view = w.GetVisualDescendants().OfType<PlayoffRaceView>().Last();   // the page before is still leaving
                    Shot(w, $"race-{width}-{scale * 100:0}{(open ? "" : "-shut")}");
                    double least = view.FindControl<ItemsControl>("PrRows")!.GetVisualDescendants().OfType<TextBlock>().Where(t => t.FontSize >= 15 && t.Text is { Length: > 0 })   // the small tags beside them are 13 now, 11 and 12 before (bug run B13)
                       
                        .Min(t => t.FontSize * t.TransformToVisual(w)!.Value.M22);
                    var board = view.FindControl<Canvas>("Board")!;
                    _out.WriteLine($"{at}: smallest row type {least:0.0} px, board {board.Width}x{board.Height:0}");
                    if (scale > 1) Assert.True(least >= 11.5, $"{at}: {least:0.0}");
                    var scroll = view.FindControl<ScrollViewer>("BoardScroll")!;
                    foreach (var name in new[] { "PrEast", "PrWest", "PrFlip" })
                        Assert.True(view.FindControl<Button>(name)!.IsEffectivelyVisible, $"{at}: {name}");
                    // Everything on the board is inside it: nothing is drawn past its foot.
                    foreach (var b in board.GetVisualDescendants().OfType<Button>().Cast<Control>().Append(view.FindControl<TextBlock>("PrSummary")!))
                        Assert.True(b.TranslatePoint(new Point(0, b.Bounds.Height), board)!.Value.Y <= board.Height + 0.5, $"{at}: {b.Name}");
                    if (board.Width < 1280 && open)
                    {
                        scroll.Offset = new Vector(0, 10_000); Settle(w);
                        Shot(w, $"race-{width}-{scale * 100:0}-foot");
                    }
                    var cut = LayoutCheck.Scan(w).ToList();
                    Assert.True(cut.Count == 0, $"{at}: {string.Join("; ", cut)}");
                }
            // The switch still works from its other place.
            var race = (PlayoffRaceViewModel)vm.CurrentPage!;
            race.EastCommand.Execute(null); Assert.StartsWith("EASTERN", race.Heading);
        });
    }

    // ---- H820, H826, H827, H828, H829

    [AvaloniaFact]
    public void Leagues_uses_the_standings_colours_and_its_heading_fits()
    {
        var (_, world) = RealWorldData.NewWorld(2026);
        var club = world[Hardwood.Core.World.UsaPyramid.Tier5].Clubs.OrderBy(t => t.Id).First();
        var s = GameSession.NewGame(2026, club.Id, savePath: null);
        for (int i = 0; i < 45; i++) { Answer(s); s.AdvanceDay(); }
        WithWindow(s, (w, vm) =>
        {
            vm.Navigate("Leagues");
            var page = Assert.IsType<WorldViewModel>(vm.CurrentPage);
            var card = page.LeftCards.First(c => c.Rows.Any(r => r.Zone == "Promotion")).Rows.ToList();
            Assert.Equal(StandingRow.PlayoffBrush, card.First(r => r.Zone == "Promotion").ZoneBrush);
            Assert.Equal(StandingRow.RunnerUpBrush, card.First(r => r.Zone == "Playoffs").ZoneBrush);
            Assert.Equal(StandingRow.ThirdBrush, card.First(r => r.Zone == "Third place").ZoneBrush);
            // The key and the chips are one rule.
            var used = page.LeftCards.Concat(page.RightCards).SelectMany(c => c.Rows).Where(r => r.Zone.Length > 0).Select(r => r.ZoneBrush).Distinct().ToList();
            Assert.Equal(used.Count, page.Keys.Count(k => used.Contains(k.Brush)));
            Assert.EndsWith(" teams", page.Heading);
            Assert.DoesNotContain("National Basketball Conference", page.Heading);
            foreach (var (width, height, scale) in Sizes)
            {
                w.ApplyScale(scale); w.Width = width; w.Height = height; Settle(w); Settle(w);
                Shot(w, $"leagues-{width}-{scale * 100:0}");
                Assert.True(LayoutCheck.Scan(w).ToList() is { Count: 0 }, string.Join("; ", LayoutCheck.Scan(w)));
                vm.Navigate("Offseason"); Settle(w);
                Assert.False(w.GetVisualDescendants().OfType<ItemsControl>().First(c => c.Name == "SummerTabs").IsVisible);
                vm.Navigate("Leagues"); Settle(w);
            }
        });
    }

    [Fact]
    public void A_night_without_games_says_so_and_a_sacked_coach_has_no_next_game()
    {
        var s = GameSession.NewGame(31, 5, savePath: null);
        var vm = new MainViewModel();
        vm.AttachSession(s);
        vm.Navigate("Schedule & Results");
        var page = Assert.IsType<ScheduleViewModel>(vm.CurrentPage);
        Assert.Equal("No games yesterday.", Assert.Single(page.LeagueScores));
        Assert.Contains(page.Games, g => g.IsNext);
        while (s.Today < new DateOnly(2026, 11, 20)) { Answer(s); s.AdvanceDay(); }
        page.Refresh();
        Assert.Contains(page.Games, g => g.IsNext);
        Assert.Null(s.Resign());
        page.Refresh();
        Assert.NotEmpty(page.Games);
        Assert.All(page.Games, g => Assert.True(g.Played));
        Assert.StartsWith("You're between jobs.", page.SeasonOver);
    }

    // ---- K96's first half: nothing beats the plan, said once

    [Fact]
    public void Eight_red_tags_become_one_sentence()
    {
        QuickChoice C(string label, string tag, bool on = false) => new(label, "", tag, Avalonia.Media.Brushes.Red, "What it is.", on ? "" : "Suits the five out there less.", on, true, () => { });
        var rows = new List<QuickChoice> { C("Balanced", "On now", true), C("Motion", "Poor"), C("Isolation", "Poor") };
        Assert.Equal("Balanced is your best choice with these five. Every other one would cost you points.", LiveGameViewModel.NothingBeatsIt(rows));
        Assert.Equal(new[] { "On now", "", "" }, rows.Select(r => r.Tag));
        Assert.All(rows.Skip(1), r => Assert.True(r.HasWhy));
        rows = new() { C("Man-to-man", "On now", true), C("2-3 zone", "OK"), C("Drop coverage", "Poor") };
        Assert.Equal("Nothing here is clearly better than man-to-man right now.", LiveGameViewModel.NothingBeatsIt(rows));
        Assert.Equal(new[] { "On now", "OK", "Poor" }, rows.Select(r => r.Tag));
        rows = new() { C("Man-to-man", "On now", true), C("2-3 zone", "Good"), C("Drop coverage", "Poor") };
        Assert.Equal("", LiveGameViewModel.NothingBeatsIt(rows));
        Assert.Equal("Poor", rows[2].Tag);
    }

    [AvaloniaFact]
    public void When_every_other_plan_is_worse_the_card_says_it_once()
    {
        var (probe, _) = RealWorldData.NewWorld(31);
        var s = GameSession.NewGame(31, probe.Teams.First(t => t.Abbreviation == "BKN").Id, savePath: null);
        WithWindow(s, (w, vm) =>
        {
            var us = s.HumanTeam; var them = s.League.Teams.First(t => t.Abbreviation == "DET");
            var game = new GameSimulator().StartLive(us, them, s.League.Rules, 7, s.Today);
            var page = new LiveGameViewModel(vm, game, new()) { PauseAtBreaks = false };
            vm.InLiveGame = true; vm.CurrentPage = page; Settle(w); page.SkipBoardsCommand.Execute(null); Settle(w);
            while (game.Result.Elapsed < 300) page.Play(0.25);
            int allPoor = 0, some = 0;
            foreach (var what in new[] { "offence", "defence" })
            {
                page.OpenQuick(what); Settle(w);
                foreach (var r in page.QuickRows) _out.WriteLine($"{what} · {r.Label}: [{r.Tag}] {r.Why}");
                _out.WriteLine(page.QuickNote);
                var others = page.QuickRows.Where(r => !r.On).ToList();
                if (page.QuickNote.Contains("is your best choice")) { allPoor++; Assert.All(others, r => Assert.False(r.HasTag)); Assert.All(others, r => Assert.True(r.HasWhy)); }
                else if (others.All(r => r.Tag != "Good")) Assert.StartsWith("Nothing here is clearly better than ", page.QuickNote);
                else some++;
                Shot(w, $"quick-{what}");
                page.CloseQuick();
            }
            _out.WriteLine($"{allPoor} all worse, {some} with a Good one");
        });
    }
}
