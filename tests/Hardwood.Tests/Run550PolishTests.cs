using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Engine;
using Hardwood.Core.Guide;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 550, a bug-fix run on hunt 112: H727, H762, H812, H831 to H836, H838, H839, H841 to H843.</summary>
[Collection(SharedUiState.Name)]
public class Run550PolishTests
{
    private readonly ITestOutputHelper _out;
    public Run550PolishTests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly (double Width, double Height, double Scale)[] Sizes = { (1480, 900, 1.0), (1280, 800, 1.0), (1280, 800, 1.3) };

    private static void Settle(Window w) { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static void Shot(Window w, string name)
    {
        if (Dir is not { } dir) return;
        Directory.CreateDirectory(dir); Settle(w); w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run550-{name}.png"));
    }

    private static void WithWindow(GameSession s, Action<MainWindow, MainViewModel> body)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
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
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }
    private static GameSession Nba(ulong seed, string club, bool outOfWork = false) =>
        GameSession.NewGame(seed, RealWorldData.NewWorld(seed).Item1.Teams.First(t => t.Abbreviation == club).Id, savePath: null, outOfWork: outOfWork);
    private static void Answer(GameSession s) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); }

    // ---- H831

    [Fact]
    public void The_sixth_man_and_the_mvp_ballot_are_not_a_rebounding_prize()
    {
        var (league, _) = RealWorldData.NewWorld(31);
        var table = new Standings(league);
        for (int i = 0; i < 82; i++) for (int k = 0; k < 30; k += 2) if (i % 2 == 0) table.Record(league.Teams[k], league.Teams[k + 1], 110, 100); else table.Record(league.Teams[k + 1], league.Teams[k], 110, 100);
        var stats = new Dictionary<int, PlayerSeasonStats>();
        void Line(Player p, Team t, int starts, double pts, double reb, double ast) => stats[p.Id] = new PlayerSeasonStats
        { PlayerId = p.Id, TeamId = t.Id, Season = 2026, Games = 76, Starts = starts, Points = (int)(pts * 76), DReb = (int)(reb * 76), Assists = (int)(ast * 76), FGA = (int)(pts * 0.75) * 76, Minutes = 30 * 76 };
        var t = league.Teams;
        for (int i = 0; i < 14; i++) Line(t[i].Roster[0], t[i], 76, 23 + i * 0.5, 5, 5);
        var big = t[20].Roster[0]; Line(big, t[20], 76, 15.1, 24, 2);       // on rebounds alone he was among the leaders
        var maker = t[21].Roster[0]; Line(maker, t[21], 76, 18, 16, 12);    // a playmaker's line gets him in
        var bench = t[22].Roster[0]; Line(bench, t[22], 5, 16.5, 4, 3);
        var reed = t[23].Roster[0]; Line(reed, t[23], 5, 9.8, 9.6, 1.5);
        var a = new AwardsEngine(league, table, stats, new Hardwood.Core.Rng(5)).EndOfSeason(2026, null);
        _out.WriteLine(string.Join("\n", a.MvpVoting.Concat(a.SixthManVoting).Select(v => $"{v.Name} {v.Points} {v.StatLine}")));
        Assert.DoesNotContain(a.MvpVoting, v => v.PlayerId == big.Id);
        Assert.Contains(a.MvpVoting, v => v.PlayerId == maker.Id);
        Assert.Equal(bench.Id, a.SixthManVoting[0].PlayerId);
        // With too few such men to fill a ballot everyone is on it, as before.
        foreach (var id in stats.Keys.Take(8).ToList()) stats.Remove(id);
        Assert.Contains(new AwardsEngine(league, table, stats, new Hardwood.Core.Rng(5)).EndOfSeason(2026, null).MvpVoting, v => v.PlayerId == big.Id);
    }

    // ---- H833, H839

    [Fact]
    public void A_starter_back_for_the_next_game_is_not_called_out()
    {
        var s = Nba(2026, "BOS");
        var team = s.HumanTeam;
        var next = s.NextClubGame!.Date;
        var five = Lineups.StartingFive(team, s.Today);
        team.DepthChart = new DepthChart { Starters = five.Select(p => p.Id).ToList(), MinutesTargets = five.ToDictionary(p => p.Id, _ => 30.0) };
        five[0].Injury = new Injury { Name = "Sprained ankle", Occurred = s.Today, ReturnDate = next };             // back that day
        five[1].Injury = new Injury { Name = "Sprained ankle", Occurred = s.Today, ReturnDate = next.AddDays(1) };  // a day late
        var task = Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()).Single(t => t.Key.StartsWith("hurt-", StringComparison.Ordinal));
        _out.WriteLine(task.Title);
        Assert.StartsWith($"{five[1].Name} is hurt: ", task.Title);
        Assert.DoesNotContain(five[0].Name, task.Title);
        Assert.Equal(new[] { five[1] }, SquadRules.HurtAllInChart(s));   // the Squad page's line
    }

    [Fact]
    public void The_scouting_card_knows_who_sets_the_plan()
    {
        var s = Nba(2026, "BOS");
        while (s.Phase != SessionPhase.RegularSeason || s.NextMyGame!.Date > s.Today.AddDays(1)) { Answer(s); s.AdvanceDay(); }
        string Card() => Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()).Single(t => t.Key.StartsWith("scout-", StringComparison.Ordinal)).Detail;
        s.HumanTeam.Tactic.Auto = true;
        Assert.StartsWith("Your assistant sets the plan", Card());
        s.HumanTeam.Tactic.Auto = false; s.HumanTeam.Tactic.AssistantPlans = true;    // "Assistant decides" on the Tactics page
        Assert.StartsWith("Your assistant sets the plan", Card());
        s.HumanTeam.Tactic.AssistantPlans = false;
        Assert.Contains("Fill it in for me", Card());
    }

    // ---- H834

    [AvaloniaFact]
    public void Hired_after_the_season_nothing_of_it_is_judged()
    {
        var s = Nba(31, "PHX", outOfWork: true);
        int guard = 0;
        Team? done = null;
        while (done == null && guard++ < 230)
        {
            s.AdvanceDay();
            done = s.World.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic).SelectMany(c => c.Clubs).OrderBy(t => t.Id)
                .FirstOrDefault(t => s.World.FixturesOf(t.Id).ToList() is { Count: > 0 } f && f.All(x => x.fixture.Played) && !s.World.StillInAny(t.Id)
                    && !s.World.Playing.Any(c => c.Season.Series.Any(x => !x.Complete && (x.HighId == t.Id || x.LowId == t.Id))));
        }
        s.Job.Vacancies.RemoveAll(v => v.TeamId == done!.Id);
        s.Job.Vacancies.Add(new Vacancy { TeamId = done!.Id, Opened = s.Today, Status = "offered", DecideOn = s.Today.AddDays(5) });
        s.AcceptOffer(done.Id);
        Assert.True(s.HiredAfterSeason());
        Assert.True(s.HiredForNextSeason);
        Assert.True(s.NotYetJudged);
        s.Job.Current!.Demands.Clear(); s.Job.Current.Demands.Add(Demand.MakePlayoffs);
        var progress = new GuideProgress();
        Assert.False(FirstWeek.Shows(s, progress));
        Assert.True(FirstWeek.Owns(s, progress));
        WithWindow(s, (w, vm) =>
        {
            foreach (var (width, height, scale) in Sizes)
            {
                w.ApplyScale(scale); w.Width = width; w.Height = height;
                vm.Navigate("Board"); Settle(w); Shot(w, $"hired-board-{width}-{scale * 100:0}");
                var board = Assert.IsType<BoardViewModel>(vm.CurrentPage);
                _out.WriteLine(board.BoardLine);
                Assert.Contains("starts judging you next season", board.BoardLine);
                Assert.DoesNotContain("Missed", board.BoardLine);
                Assert.DoesNotContain("wants more", board.BoardLine);
                Assert.All(board.Demands, d => Assert.Equal("Not started", d.State));   // H1115 (bug run B17): it was "Not yet", with a warning mark, for a season that hasn't begun
                Assert.EndsWith("New", board.BoardTiles[0].Value);
                Assert.Equal("BOARD APPROVAL RATING", board.BoardTiles[0].Key);   // H762
                Assert.Equal("BOARD APPROVAL RATING", board.HsYours);
                Assert.DoesNotContain(w.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.FindAncestorOfType<BoardView>() != null),
                    t => t.Text is { } x && (x == "Board confidence" || x.Contains("CONFIDENCE")));
                vm.Navigate("Home"); Settle(w); Shot(w, $"hired-home-{width}-{scale * 100:0}");
                var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
                var tile = home.Tiles.Single(t => t.Key == "BOARD APPROVAL RATING");
                Assert.Equal($"New · next season's target {s.Job.Current!.TargetWins}", tile.Sub);
                Assert.Empty(LayoutCheck.Scan(w));
            }
        });
    }

    // ---- H727

    [Fact]
    public void A_short_roster_does_not_make_everyone_a_rotation_man()
    {
        var s = Nba(31, "LVA");
        var team = s.HumanTeam;
        var pool = s.League.Teams.Where(t => t != team).SelectMany(t => t.Roster).Concat(s.World.Competitions.SelectMany(c => c.Clubs).Distinct().SelectMany(t => t.Roster)).Distinct().ToList();
        int Improve(TransferFit f) => pool.Count(p => f.For(p).Improves);
        int full = Improve(TransferFit.Of(s));
        foreach (var p in team.Roster.OrderByDescending(p => p.CurrentAbility).Skip(4).ToList()) team.Roster.Remove(p);
        int before = Improve(new TransferFit(team, s.MyRosterMax, s.Today)), now = Improve(TransferFit.Of(s));
        _out.WriteLine($"{pool.Count} players: {full} improve a full roster, {before} a roster of four before, {now} now");
        Assert.True(before > pool.Count * 0.9);
        Assert.InRange(now, full / 2, full * 1.25);   // as a full squad would have it
        var star = pool.MaxBy(p => p.CurrentAbility)!;
        Assert.Equal(FitKind.Starts, TransferFit.Of(s).For(star).Kind);
        // A weak club's own starter is still beaten by a better man, however far below the league both are.
        foreach (var p in team.Roster) p.CurrentAbility = 40;
        var poor = pool.Where(p => p.CurrentAbility is > 45 and < 60).OrderBy(p => p.Id).First();
        var five = team.Roster[0]; five.PrimaryPosition = poor.PrimaryPosition;
        var small = TransferFit.Of(s);
        _out.WriteLine($"{poor.CurrentAbility}: {small.For(poor).Text}");
        Assert.True(small.StarterAt(poor.PrimaryPosition) == null || small.For(poor).Kind == FitKind.Starts);
        // Everyone gets an answer, also with nobody at his position.
        Assert.All(pool, p => Assert.NotEqual("", TransferFit.Of(s).For(p).Text));
    }

    // ---- H812

    [AvaloniaFact]
    public void The_schedule_shows_its_games_and_the_head_to_head_at_large_text()
    {
        var s = Nba(77, "LVA");
        while (s.Today < new DateOnly(2026, 12, 31)) { Answer(s); s.AdvanceDay(); }
        WithWindow(s, (w, vm) =>
        {
            foreach (bool open in new[] { true, false })
                foreach (var (width, height, scale) in Sizes)
                {
                    w.ApplyScale(scale); w.Width = width; w.Height = height; vm.Guide.Collapsed = !open;
                    vm.Navigate("Home"); Settle(w); vm.Navigate("Schedule & Results"); Settle(w); Settle(w);
                    Shot(w, $"schedule-{width}-{scale * 100:0}{(open ? "" : "-shut")}");
                    string at = $"{width}/{scale * 100:0}{(open ? "" : " shut")}";
                    var view = w.GetVisualDescendants().OfType<ScheduleView>().Last();
                    var scroll = w.FindControl<ScrollViewer>("PageScroll")!;
                    double fold = scroll.Viewport.Height;
                    // Two whole rows of games, and his record against the next opponent above the fold.
                    var tiles = view.FindControl<ListBox>("GameTiles")!;
                    var side = view.FindControl<ScrollViewer>("SideScroll")!;
                    double y = view.FindControl<Border>("Rival")!.TranslatePoint(default, scroll)!.Value.Y;
                    _out.WriteLine($"{at}: games {tiles.Bounds.Height:0} px, head-to-head from {y:0}, fold {fold:0}, side {side.Bounds.Height:0} of {side.Extent.Height:0}");
                    Assert.True(tiles.Bounds.Height >= 2 * 128, $"{at}: {tiles.Bounds.Height:0}");
                    Assert.True(y + 65 <= fold, $"{at}: {y:0} of {fold:0}");
                    Assert.True(view.FindControl<Button>("OpenBoxButton")!.IsEffectivelyVisible);
                    Assert.Empty(LayoutCheck.Scan(w));
                }
        });
        // H832: the window's last evening names only what he can do.
        foreach (var p in s.HumanTeam.Roster.Where(p => p.Contract != null).OrderByDescending(p => p.Age(s.Today)).Take(5)) p.Contract!.Years = 1;
        while (s.Today < new DateOnly(2027, 2, 1)) { if (s.Today.Day >= 30) s.IncomingBids.Clear(); Answer(s); s.AdvanceDay(); }
        var eve = s.Inbox.First(m => m.Title == "The window closes on January 31").Body;
        _out.WriteLine(eve);
        Assert.Contains("Expiring and 30 or over", eve);
        Assert.DoesNotContain("on the Transactions page", eve);
    }

    // ---- H842

    [AvaloniaFact]
    public void A_school_he_has_no_offer_from_is_tagged_and_not_numbered()
    {
        var world = RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim).Item2;
        var s = GameSession.NewGame(31, world.College!.Programs.First(t => t.FullName == "North Carolina Tar Heels").Id, null);
        WithWindow(s, (w, vm) =>
        {
            foreach (var (width, height, scale) in Sizes)
            {
                w.ApplyScale(scale); w.Width = width; w.Height = height;
                vm.Navigate("Home"); Settle(w); vm.Navigate("Recruiting"); Settle(w);
                var rp = Assert.IsType<RecruitingViewModel>(vm.CurrentPage);
                rp.Filters.First(f => f.Label == "Best fits").Go.Execute(null); Settle(w);
                foreach (var row in rp.Board.ToList()) { row.Pick.Execute(null); Settle(w); if (rp.Schools.Any(x => x.HasNote)) break; }
                var mine = rp.Schools.Single(x => x.HasNote);
                Assert.Equal(("North Carolina Tar Heels", "No offer yet", "–"), (mine.Name, mine.Note, mine.PlaceText));
                Assert.Single(rp.Schools, x => x.PlaceText == "1");
                Shot(w, $"recruit-{width}-{scale * 100:0}");
                Assert.Empty(LayoutCheck.Scan(w));
            }
        });
    }

    // ---- H841

    [AvaloniaFact]
    public void After_the_final_the_quick_controls_are_grey()
    {
        var s = Nba(2026, "BOS");
        WithWindow(s, (w, vm) =>
        {
            var game = new GameSimulator().StartLive(s.HumanTeam, s.League.Teams.First(t => t.Abbreviation == "DAL"), s.League.Rules, 5, s.Today);
            var page = new LiveGameViewModel(vm, game, new()) { PauseAtBreaks = false };
            vm.InLiveGame = true; vm.CurrentPage = page; Settle(w); page.SkipBoardsCommand.Execute(null); Settle(w);
            var view = w.GetVisualDescendants().OfType<LiveGameView>().Last();
            var names = new[] { "DockSub", "DockCallPlay", "DockPlan", "DockOffence", "DockDefence", "DockMatchups" };
            Assert.All(names, n => Assert.True(view.FindControl<Button>(n)!.IsEffectivelyEnabled, n));
            page.SimToEndCommand.Execute(null); Settle(w);
            Assert.True(page.Complete);
            Shot(w, "final");
            Assert.All(names, n => Assert.False(view.FindControl<Button>(n)!.IsEffectivelyEnabled, n));
            Assert.True(view.FindControl<Button>("DockBox")!.IsEffectivelyEnabled);
        });
    }
}
