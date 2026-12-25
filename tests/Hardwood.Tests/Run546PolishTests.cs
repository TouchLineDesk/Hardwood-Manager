using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Engine;
using Hardwood.Core.Guide;
using Hardwood.Core.International;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.Presentation;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 546, a bug-fix run: critic #42's K95 and K97, and hunts 105 to 110's H759, H791, H794, H797, H798, H814.</summary>
[Collection(SharedUiState.Name)]
public class Run546PolishTests
{
    private readonly ITestOutputHelper _out;
    public Run546PolishTests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static void Settle(Window w) { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static void Shot(Window w, string name)
    {
        if (Dir is not { } dir) return;
        Directory.CreateDirectory(dir); Settle(w); w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run546-{name}.png"));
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

    private static readonly (double Width, double Scale)[] Sizes = { (1480, 1.0), (1280, 1.0), (1280, 1.3) };

    private static GameSession Brooklyn(string? path = null)
    {
        var (l, _) = RealWorldData.NewWorld(31);
        return GameSession.NewGame(31, l.Teams.First(t => t.Abbreviation == "BKN").Id, path);
    }

    // ---- K97: two clubs, one nickname

    [Fact]
    public void Two_clubs_of_one_nickname_are_never_called_the_same()
    {
        var (l, w) = RealWorldData.NewWorld(31);
        var clubs = l.Teams.Concat(w.Clubs).Concat(w.College!.Programs).ToList();
        int pairs = 0;
        foreach (var g in clubs.GroupBy(t => ClubNames.Nick(t), StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
        {
            var list = g.ToList();
            for (int i = 0; i < list.Count; i++)
                for (int j = i + 1; j < list.Count; j++)
                {
                    pairs++;
                    string a = ClubNames.Call(list[i], list[j]), b = ClubNames.Call(list[j], list[i]);
                    Assert.True(a.Length > 0 && b.Length > 0 && !string.Equals(a, b, StringComparison.OrdinalIgnoreCase), $"{list[i].FullName} and {list[j].FullName} are both \"{a}\"");
                }
        }
        _out.WriteLine($"{pairs} pairs share a nickname");
        Assert.True(pairs > 100);
        var bkn = l.Teams.First(t => t.Abbreviation == "BKN"); var bos = l.Teams.First(t => t.Abbreviation == "BOS");
        var island = w.Clubs.First(t => t.FullName == "Long Island Nets");
        Assert.Equal("Brooklyn", ClubNames.Call(bkn, island)); Assert.Equal("Long Island", ClubNames.TheCall(island, bkn));
        Assert.Equal("Nets", ClubNames.Call(bkn, bos)); Assert.Equal("the Nets", ClubNames.TheCall(bkn, bos));
        // Review: two clubs of one city, one with a nickname that says nothing.
        var two = clubs.Where(t => t.Name is "BC" or "FC" or "Basketball Club").Select(t => (t, o: clubs.FirstOrDefault(x => x != t && x.City == t.City))).FirstOrDefault(x => x.o != null);
        if (two.t != null) Assert.Equal(two.t.FullName, ClubNames.Call(two.t, two.o));
        // H684: a nickname that says nothing gives way to the city.
        var tucson = w.Clubs.FirstOrDefault(t => t.Name == "Basketball Club");
        if (tucson != null) Assert.Equal(tucson.City, ClubNames.Call(tucson, bos));
    }

    [AvaloniaFact]
    public void The_nets_at_home_to_the_nets()
    {
        var s = Brooklyn();
        WithWindow(s, (w, vm) =>
        {
            var us = s.HumanTeam; var them = s.World.Clubs.First(t => t.FullName == "Long Island Nets");
            var game = new GameSimulator().StartLive(us, them, s.League.Rules, 99, s.Today);
            var page = new LiveGameViewModel(vm, game, new()) { PauseAtBreaks = false };
            vm.InLiveGame = true; vm.CurrentPage = page; Settle(w);
            page.SkipBoardsCommand.Execute(null);
            Assert.Equal("Brooklyn (home)", page.HomeBoxTitle); Assert.Equal("Long Island (away)", page.AwayBoxTitle);
            for (int i = 0; i < 40000 && !page.Complete; i++) page.Play(0.5);
            Assert.True(page.Complete);
            for (int i = 0; i < 40; i++) page.Play(0.5);
            var said = page.SaidForTest.Select(x => x.Text).ToList();
            var bare = said.Where(t => Regex.IsMatch(t, @"(?<!Brooklyn |Long Island )\bNets\b", RegexOptions.IgnoreCase)).ToList();
            Assert.True(said.Count > 400, $"{said.Count} lines");
            Assert.True(bare.Count == 0, string.Join("\n", bare.Take(10)));
            Assert.Contains(said, t => t.Contains("Brooklyn")); Assert.Contains(said, t => t.Contains("Long Island"));
            Assert.Contains(said, t => t.Contains($"Brooklyn {game.HomeScore}") && t.Contains($"Long Island {game.AwayScore}"));
            var board = GameNightViewModel.FinalBoard(s, game.Result, us, new Dictionary<Player, int>());
            Assert.DoesNotContain(page.Log, t => Regex.IsMatch(t, @">> Nets"));
            Assert.Equal("BROOKLYN", board.Home.Name); Assert.Equal("LONG ISLAND", board.Away.Name);
        });
    }

    [Fact]
    public void The_studio_tells_two_nets_apart()
    {
        var s = Brooklyn();
        var them = s.World.Clubs.First(t => t.FullName == "Long Island Nets");
        foreach (var (h, a) in new[] { (s.HumanTeam, them), (them, s.HumanTeam) })
        {
            var show = s.BuildStudioShow(h, a, s.Today);
            var lines = show.Segments.SelectMany(x => x.Lines).Concat(show.ImpactLines).Select(x => x.Text).Concat(show.Picks.Select(p => p.Why)).Append(show.Stakes)
                .Append(show.Debate?.Question ?? "").Append(show.HotTake?.Take ?? "").ToList();
            Assert.True(lines.Count > 8);
            var bare = lines.Where(t => Regex.IsMatch(t, @"(?<!Brooklyn |Long Island )\bNets\b")).ToList();
            Assert.True(bare.Count == 0, string.Join("\n", bare));
        }
    }

    [Fact]
    public void Two_basketball_clubs_with_no_nickname_go_by_their_cities()
    {
        var (_, w) = RealWorldData.NewWorld(31);
        var clubs = w.Competitions.Where(c => UsaPyramid.IsNational(c.Key)).SelectMany(c => c.Clubs).Where(t => t.Name is "BC" or "FC" or "Basketball Club").Take(2).ToList();
        Assert.Equal(2, clubs.Count);
        var s = GameSession.NewGame(31, clubs[0].Id, null);
        var (us, them) = (s.HumanTeam, s.FindTeam(clubs[1].Id)!);
        Assert.Equal((us.City, us.City, them.City), (s.Nick(us, them), s.The(us, them), s.The(them, us)));
        Assert.Equal(us.City, DeskReelViewModel.Lexicon(them, us).Entries[us.Abbreviation]);
    }

    [AvaloniaFact]
    public void A_long_city_fits_the_boards()
    {
        var s = Brooklyn();
        WithWindow(s, (w, vm) =>
        {
            var cw = s.World.College!;
            var home = cw.Programs.First(t => t.City == "South Carolina State"); var away = cw.Programs.First(t => t.City == "Georgia");
            Assert.True(ClubNames.Clash(home, away));
            var r = new GameSimulator().Simulate(home, away, s.League.Rules, 7, false, s.Today);
            foreach (var board in new[] { GameNightViewModel.FinalBoard(s, r, home, new Dictionary<Player, int>()), GameNightViewModel.HalftimeBoard(r) })
            {
                var host = new Window { Width = 1280, Height = 720, Content = new GameNightBoard { DataContext = board } };
                host.Show(); Settle(host);
                var names = host.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.Text == "SOUTH CAROLINA STATE").ToList();
                Assert.NotEmpty(names);
                foreach (var t in names) Assert.False(t.TextLayout.TextLines.Any(l => l.HasCollapsed), $"cut at {t.FontSize} in {t.Bounds.Width}");
                if (Dir is { } dir) { Directory.CreateDirectory(dir); host.CaptureRenderedFrame()?.Save(Path.Combine(dir, $"run546-board-{(board.IsFinal ? "final" : "half")}.png")); }
                host.Close();
            }
        });
    }

    // ---- K95: a cup you won

    [Fact]
    public void A_national_cup_won_is_told_everywhere()
    {
        var s = Brooklyn();
        while (s.Today < new DateOnly(2027, 4, 3)) s.AdvanceDay();
        Win(s);
        Assert.Contains("National Cup winners with Brooklyn Nets", string.Join("\n", s.CoachHonours().Select(h => h.Text)));
        var proud = s.ProudMoments();
        Assert.Contains(proud, m => s.TitleWon(m) == "we win the National Cup");
        Assert.Contains(ProudCard.Of(s, _ => { }), c => c.Title == "We win the National Cup" && c.Icon == "Trophy");
        int guard = 0;
        while (!s.ReviewedThisSeason && s.Employed && guard++ < 120) s.AdvanceDay();
        var review = s.Inbox.Last(m => m.Category == "Board" && m.Body.Contains("Result: "));
        _out.WriteLine(review.Body);
        Assert.Contains("The National Cup is in the cabinet: 108-107 over the Los Angeles Lakers in the final.", review.Body);
        while (s.League.History.Count == 0 && guard++ < 300) s.AdvanceDay();
        var book = Almanac.Pro(s, s.League.History[^1]);
        string text = string.Join("\n", book.Sections.SelectMany(x => x.Lines));
        _out.WriteLine(text);
        Assert.Contains("The Brooklyn Nets won the National Cup, beating the Los Angeles Lakers 108-107 in the final.", text);
        Assert.Contains("You won the National Cup with Brooklyn Nets, beating the Los Angeles Lakers 108-107 in the final.", text);
    }

    /// <summary>The cup's final, won 108-107 in Los Angeles (the season's real one is taken out of the book).</summary>
    private static void Win(GameSession s)
    {
        s.League.NationalCup.Winners.Clear();
        var lal = s.League.Teams.First(t => t.Abbreviation == "LAL");
        s.CrownNationalCup(new NationalCupSeason
        {
            Season = s.League.Season,
            Ties = { new NationalCupTie { Round = NationalCup.Final, Date = s.Today, HomeId = lal.Id, AwayId = s.HumanTeam.Id, HomeTier = 1, AwayTier = 1, HomePoints = 107, AwayPoints = 108 } },
        });
    }

    [Fact]
    public void Only_the_coach_of_the_night_keeps_the_cup_and_an_older_save_reads_the_book()
    {
        var s = Brooklyn();
        s.League.NationalCup.Winners.Add(new NationalCupWinner(s.League.Season, s.League.Teams.First(t => t != s.HumanTeam).Id, s.HumanTeam.Id, "90-80", 1));
        Assert.Empty(s.CoachCups());
        Win(s);
        Assert.Single(s.CoachCups()); Assert.Single(s.CupsThisSeason());
        // Saved with the coach; a save from before has no list, and the cup's own book answers.
        var back = SaveFile.FromJson<Coach>(SaveFile.ToJson(s.Coach))!;
        Assert.Equal(s.Coach.CupsWon, back.CupsWon);
        var old = SaveFile.FromJson<Coach>(Regex.Replace(SaveFile.ToJson(s.Coach), "\"cupsWon\":\\[[^\\]]*\\],?", "", RegexOptions.IgnoreCase).Replace(",}", "}"))!;
        Assert.Empty(old.CupsWon);
        s.Coach.CupsWon.Clear();
        Assert.Empty(s.CoachCups());   // the book was kept from the season's start: it is believed
        s.Coach.CupsKeptFrom = 0;
        Assert.Equal("108-107", Assert.Single(s.CoachCups()).Score);
        // Hired once the final was played: not his.
        s.Job.HiredSeason = s.League.Season; s.Job.HiredOn = NationalCup.Nominal(s.League.Season, NationalCup.Final).AddDays(3);
        Assert.Empty(s.CoachCups());
    }

    [AvaloniaFact]
    public void The_cup_on_home_the_board_and_the_profile()
    {
        var s = Brooklyn();
        for (int i = 0; i < 3; i++) s.AdvanceDay();   // a day-one message isn't news of yours
        Win(s);
        s.AdvanceDay();
        WithWindow(s, (w, vm) =>
        {
            foreach (var (page, want) in new[] { ("Home", "We win the National Cup"), ("Board", "You won the National Cup this season."), ("Profile", "National Cup winners") })
                foreach (var (width, scale) in Sizes)
                {
                    vm.Navigate(page);
                    w.ApplyScale(scale); w.Width = width; w.Height = width > 1400 ? 900 : 800; Settle(w); Settle(w);
                    Shot(w, $"{page}-{width}-{scale * 100:0}");
                    Assert.True(w.GetVisualDescendants().OfType<TextBlock>().Any(t => t.IsEffectivelyVisible && (t.Text ?? "").Contains(want)), $"{page} {width}/{scale}: no \"{want}\"");
                    var bad = LayoutCheck.Scan(w); Assert.True(bad.Count == 0, $"{page} {width}/{scale}: {string.Join("\n", bad)}");
                }
        });
    }

    // ---- H759: the Squad page's tiles line up

    [AvaloniaFact]
    public void The_squad_tiles_line_up()
    {
        var s = Brooklyn();
        WithWindow(s, (w, vm) =>
        {
            vm.Navigate("Squad");
            foreach (var (width, scale) in Sizes)
            {
                w.ApplyScale(scale); w.Width = width; w.Height = width > 1400 ? 900 : 800; Settle(w); Settle(w);
                var tiles = w.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("squadTile") && b.IsEffectivelyVisible).ToList();
                Assert.True(tiles.Count >= 5);
                var rects = tiles.Select(b => new Rect(b.Bounds.Size).TransformToAABB(b.TransformToVisual(w)!.Value)).ToList();
                foreach (var row in rects.GroupBy(r => (int)(r.Center.Y / 60)))
                {
                    Assert.True(row.Max(r => r.Top) - row.Min(r => r.Top) < 1, $"{width}/{scale}: tops {string.Join(", ", row.Select(r => r.Top))}");
                    Assert.True(row.Max(r => r.Bottom) - row.Min(r => r.Bottom) < 1, $"{width}/{scale}: bottoms {string.Join(", ", row.Select(r => r.Bottom))}");
                }
                Shot(w, $"Squad-{width}-{scale * 100:0}");
            }
        });
    }

    // ---- H814: the pros' next goal after a season short of progress

    [Fact]
    public void A_pro_season_short_of_progress_is_not_followed_by_a_harder_goal()
    {
        var (l, w) = RealWorldData.NewWorld(31);
        var s = GameSession.NewGame(31, w[WorldLeagues.Lithuania].Clubs.OrderBy(t => QuickSim.Strength(t)).First().Id, null);
        var ctx = s.ContextOf(s.HumanTeam);
        int harder = 0, checkedClubs = 0;
        foreach (var t in ctx.Teams)
        {
            Expectations Next(int wins, bool met) => Board.NextExpectations(ctx, t, 2027, new Expectations
            {
                Season = 2026, TeamId = t.Id, League = "lkl", Goal = SeasonGoal.Develop, TargetWins = 12, Wins = wins, Achieved = SeasonGoal.Develop, Met = met,
            }, "lkl", 0, 0);
            if (Next(16, true).Goal > SeasonGoal.Develop) harder++;
            if (Board.ProjectedRank(ctx, t) <= 3) continue;
            checkedClubs++;
            var e = Next(10, false);
            Assert.Equal(SeasonGoal.Develop, e.Goal); Assert.True(e.TargetWins <= 12, $"{t.FullName}: {e.TargetWins}");
            Assert.DoesNotContain(Demand.MakePlayoffs, e.Demands);
        }
        Assert.True(checkedClubs >= 5 && harder > 0, $"{checkedClubs}, {harder}");
    }

    // ---- H791 and H794: the World Cup's field and its MVP

    [Fact]
    public void No_nation_goes_to_the_World_Cup_over_one_that_finished_above_it()
    {
        foreach (ulong seed in new ulong[] { 31, 108, 2026 })
        {
            var s = GameSession.NewGame(seed, RealWorldData.NewWorld(seed).Item1.Teams[0].Id, null);
            var ranked = NationalTeams.Build(WorldCup.Entries(s, new DateOnly(2027, 8, 27)), new DateOnly(2027, 8, 27));
            var rng = new Hardwood.Core.Rng(seed);
            for (int k = 0; k < 20; k++)
            {
                // Qualifying that has nothing to do with the ranking.
                var order = ranked.Where(t => t.Rank > 0).GroupBy(t => t.Nation.Zone)
                    .ToDictionary(g => g.Key, g => g.Select(t => (t.Nation.Code, R: rng.NextDouble())).OrderBy(x => x.R).Select(x => x.Code).ToList());
                var field = WorldCup.Field(ranked, "Qatar", order);
                Assert.Equal(32, field.Count);
                foreach (var (zone, codes) in order)
                {
                    var inIt = codes.Select(c => field.Any(t => t.Nation.Code == c)).ToList();
                    int host = codes.FindIndex(c => ranked.First(t => t.Nation.Code == c).Name == "Qatar");
                    if (host >= 0) inIt.RemoveAt(host);
                    Assert.True(inIt.SkipWhile(x => x).All(x => !x), $"{seed} {zone}: a lower team is in and a higher one is out");
                }
            }
        }
    }

    [Fact]
    public void The_tournament_mvp_is_one_of_the_winners_two_top_scorers()
    {
        var duren = new CupPlayer(1, "Jalen Duren", "USA", 8, 93, 79, 10); var mitchell = new CupPlayer(2, "Donovan Mitchell", "USA", 8, 107, 30, 34);
        var maxey = new CupPlayer(3, "Tyrese Maxey", "USA", 8, 100, 24, 28); var once = new CupPlayer(4, "One Night", "USA", 1, 30, 9, 9);
        var other = new CupPlayer(5, "Best Loser", "FRA", 8, 200, 80, 40);
        Assert.Equal(mitchell, WorldCup.MvpOf(new[] { duren, mitchell, maxey, once, other }, "USA"));
        Assert.Null(WorldCup.MvpOf(new[] { other }, "USA"));
        // A big man who scores still wins it.
        var big = new CupPlayer(6, "Big Scorer", "USA", 8, 160, 90, 20);
        Assert.Equal(big, WorldCup.MvpOf(new[] { duren, mitchell, big }, "USA"));
    }

    // ---- H797 and H798: the assistant abroad, and a bid past its day

    [Fact]
    public void A_club_abroad_under_way_is_told_its_next_game_not_opening_night()
    {
        var (_, w) = RealWorldData.NewWorld(31);
        var s = GameSession.NewGame(31, w[WorldLeagues.Lithuania].Clubs[0].Id, null);
        List<string> Titles() => Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()).Select(t => t.Title).ToList();
        int days = 0, seen = 0;
        while (s.Phase == SessionPhase.Preseason && days++ < 60)
        {
            if (s.MyGames().Any(g => g.Played))
            {
                Assert.DoesNotContain("Get ready for opening night", Titles());
                if (s.NextMyGame is { } next && next.Date <= s.Today.AddDays(1)) { Assert.Contains(Titles(), t => t.StartsWith("Next up: ")); seen++; }
            }
            s.AdvanceDay();
        }
        Assert.True(seen > 0, $"{days} days");
    }

    [Fact]
    public void A_bid_lapses_with_its_last_day()
    {
        var s = Brooklyn();
        var p = s.HumanTeam.Roster.OrderBy(x => x.CurrentAbility).First();
        var bid = new IncomingBid { PlayerId = p.Id, FromTeamId = s.League.Teams.First(t => t != s.HumanTeam).Id, Fee = 1_000_000, Expires = s.Today };
        s.IncomingBids.Add(bid);
        bool Asked() => Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()).Any(t => t.Title == "Answer 1 transfer bid");
        Assert.True(Asked()); Assert.Single(s.OpenBids);
        bid.Expires = s.Today.AddDays(-1);
        Assert.False(Asked()); Assert.Empty(s.OpenBids);
        Assert.Equal("That bid has lapsed.", s.AcceptBid(bid));
        Assert.Contains(p, s.HumanTeam.Roster);
    }
}
