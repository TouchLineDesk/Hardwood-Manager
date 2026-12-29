using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Guide;
using Hardwood.Core.Jobs;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 572 (hunt 122): who plays when a club is short of eight fit men (H940), the First Four line on Selection Sunday (H941),
/// and bids for men who are out, just bought, or wanted by a club going down (H942, H943, H918).</summary>
[Collection(SharedUiState.Name)]
public class Run572ShortHandedTests
{
    private readonly ITestOutputHelper _out;
    public Run572ShortHandedTests(ITestOutputHelper output) => _out = output;

    private static readonly DateOnly Day = new(2026, 12, 2);

    private static Injury Hurt(DateOnly today, int days, InjurySeverity how = InjurySeverity.Moderate, string name = "Calf strain") =>
        new() { Name = name, Severity = how, Occurred = today.AddDays(-3), ReturnDate = today.AddDays(days) };

    /// <summary>The league's first club with only <paramref name="fit"/> fit men: its best is out for the season, its second best is five days
    /// from fit, its third ten, and the rest of the missing are weeks away.</summary>
    private static (League League, Team Club, List<Player> Out) Short(int fit)
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026);
        var club = league.Teams[0];
        foreach (var p in league.Teams.SelectMany(t => t.Roster)) p.Injury = null;
        return (league, club, Hobble(club, Day, fit));
    }

    private static List<Player> Hobble(Team club, DateOnly on, int fit)
    {
        var best = club.Roster.OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).ToList();
        var hurt = best.Take(club.Roster.Count - fit).ToList();
        for (int i = 0; i < hurt.Count; i++)
            hurt[i].Injury = i == 0 ? Hurt(on, 200, InjurySeverity.SeasonEnding, "ACL tear") : i == 1 ? Hurt(on, 5) : i == 2 ? Hurt(on, 10) : Hurt(on, 20 + i);
        return hurt;
    }

    [Fact]
    public void Only_as_many_as_it_takes_to_make_eight_nearest_to_fit_first()
    {
        var (_, club, hurt) = Short(7);
        var dressed = Lineups.Dressed(club, Day);
        Assert.Equal(8, dressed.Count);
        Assert.Same(hurt[1], dressed[^1]);   // five days from fit, at the end of the bench though he is the second best
        Assert.Equal(new[] { hurt[1] }, Lineups.PlayHurt(club, Day));
        Assert.DoesNotContain(hurt[1], Lineups.StartingFive(club, Day));

        (_, club, hurt) = Short(5);
        Assert.Equal(7, Lineups.Dressed(club, Day).Count);   // the ones weeks away never make up the numbers
        Assert.Equal(new[] { hurt[1], hurt[2] }, Lineups.PlayHurt(club, Day));

        (_, club, hurt) = Short(4);
        Assert.Equal(6, Lineups.Dressed(club, Day).Count);
        Assert.DoesNotContain(hurt[0], Lineups.Dressed(club, Day));

        // Three fit and nobody near: the game still needs five, so the nearest to fit play.
        (_, club, hurt) = Short(3);
        hurt[1].Injury = Hurt(Day, 40); hurt[2].Injury = Hurt(Day, 50);
        var five = Lineups.Dressed(club, Day);
        Assert.Equal(5, five.Count);
        Assert.DoesNotContain(hurt[0], five);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_short_side_plays_its_fit_men_and_a_man_who_plays_hurt_gets_the_fewest(bool ownRotation)
    {
        var (league, club, hurt) = Short(7);
        if (ownRotation) club.DepthChart = RotationViewModel.Suggest(club);   // written when all were fit: the hurt men have the most minutes in it
        var ill = club.Roster.Where(p => p.Injury != null).ToDictionary(p => p, p => p.Injury);
        double limp = 0; int games = 40;
        for (int i = 0; i < games; i++)
        {
            foreach (var p in league.Teams.SelectMany(t => t.Roster)) { p.Injury = ill.GetValueOrDefault(p); }
            var r = new GameSimulator().Simulate(club, league.Teams[1 + i % 20], league.Rules, 500UL + (ulong)i, keepLog: false, date: Day);
            Assert.Equal(0, r.Home.LineFor(hurt[0]).Seconds);
            Assert.All(hurt.Skip(2), p => Assert.Equal(0, r.Home.LineFor(p).Seconds));
            limp += r.Home.LineFor(hurt[1]).Minutes;
            Assert.False(r.Home.LineFor(hurt[1]).Started);
        }
        _out.WriteLine($"plays hurt: {limp / games:0.0} minutes a game");
        Assert.InRange(limp / games, 4, 16);
    }

    /// <summary>Review: with fewer than five fit men, every fit man starts and only the nearest to fit join them, in the projection too.</summary>
    [Theory]
    [InlineData(4, false)]
    [InlineData(4, true)]
    [InlineData(5, false)]
    [InlineData(6, true)]
    public void With_fewer_fit_men_the_fit_still_start_and_play_the_most(int fit, bool ownRotation)
    {
        var (league, club, hurt) = Short(fit);
        if (fit == 4) foreach (var p in hurt.Skip(3)) p.Injury = Hurt(Day, 12);   // plenty with a knock
        if (ownRotation) club.DepthChart = RotationViewModel.Suggest(club);
        var ill = club.Roster.Where(p => p.Injury != null).ToDictionary(p => p, p => p.Injury!);
        var fitMen = club.Roster.Where(p => p.Injury == null).ToList(); var limp = Lineups.PlayHurt(club, Day);
        var tip = Lineups.StartingFive(club, Day);
        var snap = TacticProjection.Take(club, club.Tactic, league.Teams[1], Day)!;
        Assert.Equal(tip.Select(p => p.Id).Order(), Lineups.StartingFive(snap.Us, null).Select(p => p.Id).Order());
        double fitMinutes = 0, limpMinutes = 0;
        for (int i = 0; i < 30; i++)
        {
            foreach (var p in league.Teams.SelectMany(t => t.Roster)) p.Injury = ill.GetValueOrDefault(p);
            var r = new GameSimulator().Simulate(club, league.Teams[1 + i % 20], league.Rules, 900UL + (ulong)i, keepLog: false, date: Day);
            var started = r.Home.Lines.Where(l => l.Started).Select(l => l.Player).ToList();
            Assert.Equal(tip.Select(p => p.Id).Order(), started.Select(p => p.Id).Order());
            Assert.Equal(Math.Min(5, fit), started.Count(fitMen.Contains));
            fitMinutes += fitMen.Average(p => r.Home.LineFor(p).Minutes); limpMinutes += limp.Average(p => r.Home.LineFor(p).Minutes);
        }
        _out.WriteLine($"{fit} fit + {limp.Count} hurt: {fitMinutes / 30:0.0} minutes a fit man, {limpMinutes / 30:0.0} a hurt one");
        Assert.True(fitMinutes > limpMinutes * 1.4);
    }

    /// <summary>H942's summer half and H918: a man who misses the start of the season draws a lower bid that says so; nobody else does.</summary>
    [Fact]
    public void A_summer_bid_for_a_man_who_misses_the_autumn_is_lower()
    {
        var s = GameSession.NewGame(31, 1, null);
        while (s.Phase != SessionPhase.Offseason) s.AdvanceDay();
        var bid = typeof(GameSession).GetMethod("HurtBid", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var p = s.HumanTeam.Roster[0];
        p.Injury = null;
        Assert.Equal((10_000_000L, ""), ((long, string))bid.Invoke(s, new object[] { p, 10_000_000L })!);
        p.Injury = new Injury { Name = "ACL tear", Severity = InjurySeverity.SeasonEnding, Occurred = s.Today, ReturnDate = new DateOnly(s.Today.Year, 12, 20) };
        var (fee, says) = ((long, string))bid.Invoke(s, new object[] { p, 10_000_000L })!;
        Assert.Equal(7_000_000L, fee);
        Assert.Contains("out until about Dec 20 (ACL tear)", says);
    }

    [Fact]
    public void A_projection_leaves_the_same_men_out_and_a_short_club_loses_fewer_men()
    {
        var (league, club, hurt) = Short(7);
        var snap = TacticProjection.Take(club, club.Tactic, league.Teams[1], Day)!;
        Assert.Equal(Lineups.Dressed(club, Day), snap.Us.Roster);
        Assert.Equal(new[] { hurt[1].Id }, snap.Us.PlayingHurt!);
        Assert.Empty(snap.Them.PlayingHurt!);
        Assert.Equal(1, InjuryEngine.ShortBenchRisk(league.Teams[1], Day));
        Assert.Equal(0.75, InjuryEngine.ShortBenchRisk(club, Day));
    }

    [Fact]
    public void The_assistants_rotation_for_a_short_night_has_fit_men_only_and_every_minute()
    {
        var (_, club, hurt) = Short(7);
        var chart = RotationViewModel.Suggest(club, Day);
        Assert.Equal(7, chart.MinutesTargets.Count);
        Assert.Equal(240, chart.MinutesTargets.Values.Sum());
        Assert.DoesNotContain(chart.MinutesTargets.Keys, id => hurt.Any(p => p.Id == id));
        Assert.All(chart.MinutesTargets.Values, m => Assert.InRange(m, 1, 48));
    }

    /// <summary>H940's other half: Match day said "You: all fit" and Squad "Squad ready for tonight" with seven men hurt.</summary>
    [AvaloniaFact]
    public async Task Match_day_Squad_and_the_assistant_say_who_plays_hurt()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var window = new MainWindow { DataContext = new MainViewModel(), Width = 1480, Height = 900 };
        window.Show();
        try
        {
            var vm = (MainViewModel)window.DataContext!;
            var start = (StartViewModel)vm.CurrentPage!;
            start.SeedText = "122"; start.SelectedTeam = start.Teams.First(t => t.Team.Abbreviation == "GSW");
            start.NewGame();
            var s = vm.Session!; vm.LiveGames = true;
            for (int i = 0; i < 60 && !(s.ClubPlaysToday && s.Today >= new DateOnly(2026, 11, 1)); i++) s.AdvanceDay();
            foreach (var p in s.HumanTeam.Roster) p.Injury = null;
            var hurt = Hobble(s.HumanTeam, s.Today, 7);
            vm.AfterTick(); BugFinderTests.AnswerQuestions(vm); Settle(window);

            var card = Assert.Single(Assistant.Advise(s, "Home", GuideLevel.Experienced, new GuideProgress()).Tasks, t => t.Key.StartsWith("plays-hurt-"));
            Assert.Equal($"7 fit men for tonight: {hurt[1].Name} plays hurt", card.Title);
            var squad = SquadHeaderModel.Build(vm, "Players", false);
            Assert.Equal($"Ready for tonight, short-handed: 7 fit, {hurt[1].LastName} plays hurt.", squad.Headline);
            vm.Navigate("Rotation"); Settle(window); Shoot(window, "squad-1480");

            await vm.Continue(); Settle(window);
            var page = Assert.IsType<PreGameViewModel>(vm.CurrentPage);
            var news = page.Tiles.First(t => t.Label == "TEAM NEWS");
            _out.WriteLine($"{news.Value} | {news.Sub}\n{news.Tip}");
            Assert.StartsWith($"7 fit: {Lineups.Label(hurt[1], s.HumanTeam.Roster)} plays hurt", news.Sub);
            Assert.StartsWith($"{hurt.Count - 1} out", news.Value);
            Assert.Contains($"{hurt[1].Name} (GSW): plays hurt (Out 5d)", news.Tip);
            Assert.Contains(page.Bench, b => b.Name.EndsWith("· plays hurt"));
            foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
            { window.Width = w; window.ApplyScale(scale); Settle(window); Shoot(window, $"pregame-{w}-{scale * 100:0}"); }

            await page.Watch(); Settle(window);
            var live = Assert.IsType<LiveGameViewModel>(vm.CurrentPage);
            Assert.Contains(live.OurPlayers, r => r.Player == hurt[1]);
            Assert.DoesNotContain(live.OurPlayers, r => r.Player == hurt[0]);
        }
        finally { window.ApplyScale(1.0); window.Close(); AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); }
    }

    private static void Settle(Window w) { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }

    private static void Shoot(Window w, string name)
    {
        if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is not { Length: > 0 } dir) return;
        Directory.CreateDirectory(dir);
        w.CaptureRenderedFrame(); w.CaptureRenderedFrame()?.Save(Path.Combine(dir, $"run572-{name}.png"));
    }

    [Fact]
    public void H941_a_seed_drawn_against_a_First_Four_pair_is_told_the_right_seed()
    {
        var s = GameSession.NewGame(31, 1, null);
        var c = s.World.College!;
        for (int i = 0; i < 250 && !c.Season.Selected; i++) s.AdvanceDay();
        Assert.True(c.Season.Selected);
        var say = typeof(CollegeWorld).GetMethod("SelectionNews", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var bracket = c.Season.Bracket; var told = new List<int>();
        var firstFour = c.Season.Games.Where(g => g.Event == CollegeWorld.Madness && g.Round == 0).ToList();
        Assert.Equal(4, firstFour.Count);
        foreach (var g in firstFour)
        {
            int me = bracket[g.Slot ^ 1], seed = c.Season.Seeds[me];
            c.ManagedProgramId = me; c.CoachNews.Clear();
            say.Invoke(c, new object[] { c.Bracketology() });
            string body = Assert.Single(c.CoachNews).Item2;
            _out.WriteLine(body.Split('\n')[2]);
            Assert.Contains($"First Four game (No. {c.Season.Seeds[g.HomeId]}: {c.Program(g.HomeId)!.FullName} or {c.Program(g.AwayId)!.FullName}).", body);
            Assert.Equal(17 - seed, c.Season.Seeds[g.HomeId]);
            told.Add(seed);
        }
        Assert.Contains(told, x => x > 1);   // not only the No. 1 seeds, whose line was always right
    }

    [Fact]
    public void H942_nobody_bids_in_January_for_a_man_who_is_out_or_one_you_just_bought()
    {
        int id = GameSession.NewGame(77, 1, null).World.Competitions.First(c => c.Key == UsaPyramid.Tier2).Clubs.OrderByDescending(t => QuickSim.Strength(t)).ThenBy(t => t.Id).ElementAt(1).Id;
        List<string> Bids(Action<GameSession>? first)
        {
            var s = GameSession.NewGame(77, id, null);
            while (s.Today < new DateOnly(2027, 1, 4)) s.AdvanceDay();
            first?.Invoke(s);
            while (s.Today < new DateOnly(2027, 1, 7)) s.AdvanceDay();
            return s.Inbox.Where(m => m.Title.StartsWith("Bid for ") && m.Date.Year == 2027).Select(m => m.Title["Bid for ".Length..]).ToList();
        }
        var plain = Bids(null);
        Assert.NotEmpty(plain);
        string star = plain[0];
        Assert.DoesNotContain(star, Bids(s => s.HumanTeam.Roster.First(p => p.Name == star).Injury = Hurt(s.Today, 90, InjurySeverity.Severe, "Stress fracture (foot)")));
        Assert.DoesNotContain(star, Bids(s =>
        {
            var p = s.HumanTeam.Roster.First(p => p.Name == star);
            s.TransferLog.Add(new TransferRecord(s.Today, p.Id, p.Name, 1, "Boston", s.HumanTeam.Id, s.HumanTeam.FullName, 100_000));
        }));
    }

    [Theory]
    [InlineData("ACL tear", "ACL tear")]
    [InlineData("Achilles rupture", "Achilles rupture")]
    [InlineData("Groin strain", "groin strain")]
    public void H944_an_injury_in_a_sentence(string name, string words) => Assert.Equal(words, new Injury { Name = name }.InWords);

    [Fact]
    public void H944_a_club_that_goes_up_did_not_stay_up()
    {
        var team = new WorldGenerator(new Rng(77)).Generate("NABL", 2026, new DateOnly(2026, 10, 1)).Teams[3];
        var clubs = Enumerable.Range(1, 32).Select(i => new Team { Id = 1000 + i, City = "C" + i, Name = "N" + i, Abbreviation = "A" + i, Conference = Conference.East, Division = "D" + (i % 4) }).ToList();
        var ctx = new LeagueContext("National League Two", clubs, 62, 8, false, null, 0, PyramidLevel: 4);
        string Body(bool up) => Board.SeasonReview(new JobState { Confidence = 60, HiredSeason = 2025, SeasonStartSeason = 2026, SeasonStartConfidence = 60,
            Current = new Expectations { Season = 2026, Goal = SeasonGoal.Playoffs, TargetWins = 30, TeamId = team.Id, Survive = true } }, new Coach(), ctx, team, SeasonGoal.Playoffs, 40, 22,
            new Dictionary<int, PlayerSeasonStats>(), new DateOnly(2027, 6, 20), 2026, wonDivision: up).body;
        Assert.Contains("Result: won your division and go up", Body(true));
        Assert.Contains("Result: stayed up, ", Body(false));
    }
}
