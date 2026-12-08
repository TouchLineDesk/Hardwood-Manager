using Avalonia.Headless.XUnit;
using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Guide;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 374: the fourth bug-fix batch (pace by league, the board after a drop, the nation out of work, the assistant's words).</summary>
[Collection(SharedUiState.Name)]
public class Run374BugBatchTests
{
    private readonly ITestOutputHelper _out;
    public Run374BugBatchTests(ITestOutputHelper o) => _out = o;

    /// <summary>H437: every league's clubs sit around their own Normal.</summary>
    [Fact]
    public void Pace_is_named_against_the_clubs_own_league()
    {
        var (league, world) = RealWorldData.NewWorld(31, 2026, Array.Empty<string>());
        var s = new GameSession(league, league.Teams[0], 31, world: world);
        void Check(string name, IReadOnlyCollection<Team> teams)
        {
            var words = teams.GroupBy(t => Paces.Word(t.Tactic.Pace, s.PaceNormalOf(t))).ToDictionary(g => g.Key, g => g.Count());
            _out.WriteLine($"{name}: avg {teams.Average(t => t.Tactic.Pace):0.0}, {string.Join(", ", words.Select(w => $"{w.Key} {w.Value}"))}");
            Assert.True(words.GetValueOrDefault("Normal") >= teams.Count * 0.4, name);
            Assert.True(words.GetValueOrDefault("Crawl") <= teams.Count * 0.1 + 1, name);
        }
        Check("NBA", league.Teams);
        Check("college", world.College!.Programs.ToList());
        Check("G League", world[UsaPyramid.Tier2].Clubs);
        Check("abroad", world.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic && UsaPyramid.Level(c.Key) == 0).SelectMany(c => c.Clubs).ToList());
    }

    /// <summary>H437: at 86, "Slow it down" slows down, and a cancelled shout puts the pace back exactly.</summary>
    [Theory]
    [InlineData(86.3, Paces.Elsewhere)]
    [InlineData(99, Paces.Elsewhere)]
    [InlineData(75, Paces.Elsewhere)]
    [InlineData(90, Paces.College)]
    [InlineData(99, Paces.Nba)]
    [InlineData(109, Paces.Nba)]
    public void A_pace_shout_moves_the_right_way_and_comes_back(double pace, double normal)
    {
        foreach (var shout in new[] { Shout.SlowDown, Shout.PushPace })
        {
            var t = new Tactic { Pace = pace }; var on = new List<ActiveShout>();
            Shouts.Toggle(t, on, shout, normal);
            Assert.True(shout == Shout.SlowDown ? t.Pace <= pace : t.Pace >= pace);
            Shouts.Toggle(t, on, shout, normal);
            Assert.Equal(pace, t.Pace, 6);
        }
        Assert.Equal("Normal", Paces.Word(normal, normal));
        Assert.Equal("Fast", Paces.Word(normal + 5, normal));
    }

    /// <summary>H437: the hand-over, the cards and the default play the league's normal; a moved club keeps its steps.</summary>
    [Fact]
    public void The_assistants_normal_is_the_leagues()
    {
        var (league, _) = RealWorldData.NewWorld(31, 2026, Array.Empty<string>());
        var us = league.Teams[0];
        us.Tactic.Pace = 84;
        CoachAi.HandOver(us, league.Teams[1], null, paceNormal: Paces.Elsewhere);
        Assert.Equal(86, us.Tactic.Pace);
        Assert.Equal(90, TacticProjection.SystemDefault(us.Tactic, Paces.College).Pace);
        Assert.Equal(91, TacticSetups.Suggest(us, league.Teams[1], null, false, Paces.Elsewhere).Single(x => x.Key == "threes").Pace);
        us.Tactic.Presets.Add(new TacticPreset { Pace = 91 });
        us.Tactic.Presets.Add(new TacticPreset());   // an old 99: nobody's step in an 86 league
        Paces.Move(us.Tactic, Paces.Elsewhere, Paces.Elsewhere);   // a load: only the 99 moves
        Assert.Equal((95, 91, 86), (Paces.Carry(108, 86, 86), Paces.Carry(104, 86, 86), Paces.Carry(99, 86, 86)));   // an old save keeps Run, Fast and Normal
        Assert.Equal((86, 84, 91, 86), (us.Tactic.Pace, us.Tactic.Own!.Pace, us.Tactic.Presets[0].Pace, us.Tactic.Presets[1].Pace));
        Paces.Move(us.Tactic, Paces.Elsewhere, Paces.Nba);
        Assert.Equal((99, 97, 104, 99), (us.Tactic.Pace, us.Tactic.Own!.Pace, us.Tactic.Presets[0].Pace, us.Tactic.Presets[1].Pace));
    }

    /// <summary>H427: a coach hired by a club that has just gone down gets its bounce-back goal.</summary>
    [Fact]
    public void A_new_coach_at_a_relegated_club_is_asked_to_bounce_back()
    {
        var nabl = new WorldGenerator(new Rng(7)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        var world = GameWorld.Generate(nabl, 7, Array.Empty<string>(), new DateOnly(2026, 10, 1));
        var ctx = new LeagueContext(world[UsaPyramid.Tier5].Profile.Name, world[UsaPyramid.Tier5].Clubs, 62, 16, false, null, -15, 5);
        var team = ctx.Teams.First(); team.Owner ??= new Owner(); team.Owner.Ambition = 15;
        Assert.False(Board.NextExpectations(ctx, team, 2027, null, UsaPyramid.Tier5, 0, 0).PromotionGoal);
        var e = Board.NextExpectations(ctx, team, 2027, null, UsaPyramid.Tier5, 0, 0, justDown: true);
        _out.WriteLine($"{Board.GoalText(e, ctx)} ({e.TargetWins})");
        Assert.True(e.PromotionGoal);
        team.Money.SeasonsAtLevel = 0; team.Money.ParachuteYears = 3;
        Assert.True(GameSession.JustWentDown(team));
        team.Money.SeasonsAtLevel = 1;
        Assert.False(GameSession.JustWentDown(team));
    }

    /// <summary>H385: last in the division and saved by the promotion playoff: relief, never "pleased".</summary>
    [Fact]
    public void A_season_saved_by_the_playoff_is_not_a_success()
    {
        var league = new WorldGenerator(new Rng(7)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        Board.EnsureOwnersAndCoaches(league, 7);
        (string Body, double Confidence, JobState Job) Review(bool saved)
        {
            var job = new JobState { Confidence = 50, Current = new Expectations { TeamId = league.Teams[0].Id, Goal = SeasonGoal.Develop, TargetWins = 22 } };
            var r = Board.SeasonReview(job, new Coach(), LeagueContext.Nabl(league), league.Teams[0], SeasonGoal.Develop, 30, 52, new Dictionary<int, PlayerSeasonStats>(),
                new DateOnly(2027, 5, 10), 2026, savedByPlayoff: saved);
            return (r.body, job.Confidence, job);
        }
        var plain = Review(false); var kept = Review(true);
        _out.WriteLine(kept.Body);
        Assert.Contains("relieved, not pleased", kept.Body);
        Assert.False(kept.Job.Current!.Met);
        Assert.True(kept.Confidence <= 50 + Board.SavedByPlayoffRise && kept.Confidence < plain.Confidence);
    }

    /// <summary>H415: a group night's winner "win"; only a game with nothing more to say is "won it".</summary>
    [Fact]
    public void A_group_night_is_not_called_like_a_title()
    {
        var plays = Array.Empty<PlayEvent>();
        Assert.StartsWith("GREECE WIN! Final", GameCalls.Final(plays, "Greece", "Japan", 90, 80, 4, new GameCalls.Occasion(Cup: "Greece are 1-0 in Group D"))[0]);
        Assert.StartsWith("GREECE WIN GOLD!", GameCalls.Final(plays, "Greece", "Japan", 90, 80, 4, new GameCalls.Occasion(Cup: "Japan take silver", Crown: "win gold"))[0]);
    }

    /// <summary>H389 and H388: out of work, the nation's pages open and change the nation's plan, never the old club's; with
    /// nothing holding the game, the assistant doesn't say something is.</summary>
    [AvaloniaFact]
    public void A_sacked_coach_keeps_his_national_team()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        string save = Path.Combine(Path.GetTempPath(), $"hw-run374-{Guid.NewGuid():N}.hwsave");
        MainWindow? window = null;
        void Settle() { for (int i = 0; i < 3; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window!.UpdateLayout(); } }
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = save; start.SeedText = "31"; start.PlayLeague = StartViewModel.CollegeChoice; start.SelectedTeam = start.Teams[1];
            start.NewGame();
            var s = vm.Session!;
            while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
            string headline = Assistant.Advise(s, "Home", GuideLevel.Experienced, new GuideProgress()).Headline;
            _out.WriteLine(headline);
            Assert.Equal(s.WaitingQuestions().Count > 0 || s.CallUpStopDue, headline.Contains("before we play on"));
            vm.Navigate("Tactics"); Settle();
            var club = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
            Assert.Equal(90, club.PaceNormal);
            Assert.Equal(95, club.PaceSteps[3].Value);
            double was = s.HumanTeam.Tactic.Pace;
            Assert.Equal(was - 90, club.PaceOffset, 6);   // the slider hasn't moved it

            Assert.True(s.AcceptNationalOffer(s.NationalJobState.Offers[0].Code));
            s.Resign();
            vm.AfterTick(); Settle();
            Assert.False(s.Employed);
            Assert.True(vm.HasNation);
            Assert.True(vm.IsClosed("Tactics"));
            vm.SetNationActive(true); Settle();
            var t = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
            Assert.True(t.ForNation);
            Assert.True(vm.Nav.Single(n => n.Name == "Tactics").IsVisible);
            Assert.True(t.CanPickPlan);
            t.PaceSteps[3].PickCommand.Execute(null); Settle();
            Assert.Equal(104, s.NationalSide!.Tactic.Pace);
            Assert.Equal(was, s.HumanTeam.Tactic.Pace);
            foreach (var page in new[] { "Squad", "Rotation" })
            {
                vm.Navigate(page); Settle();
                Assert.Equal(page, ((PageViewModel)vm.CurrentPage!).Title);
                var bad = LayoutCheck.Scan(window).ToList();
                Assert.True(bad.Count == 0, page + ": " + string.Join("\n", bad));
            }
            vm.SetNationActive(false); Settle();
            Assert.Equal("Board", ((PageViewModel)vm.CurrentPage!).Title);
            Assert.False(vm.Nav.Single(n => n.Name == "Tactics").IsVisible);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { File.Delete(save); } catch { }
        }
    }
}
