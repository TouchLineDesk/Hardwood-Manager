using Avalonia.Headless.XUnit;
using Hardwood.Core.Engine;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 580, one truth on a game night: K112 (the live win chance starts from the Pre-game page's), K108 and K111 (one read of the
/// opponent, with the man who really scores), H978 to H980 (the national pages in the summer) and H982 (a met goal at 28-54).</summary>
[Collection(SharedUiState.Name)]
public class Run580OneTruthTests
{
    private readonly ITestOutputHelper _out;
    public Run580OneTruthTests(ITestOutputHelper o) => _out = o;

    /// <summary>Plays the club's games live from today, comparing the page's chance with the bar's at the tip.</summary>
    private void Compare(GameSession s, int games, Action<GameSession>? before = null)
    {
        int seen = 0, noted = 0;
        for (int i = 0; i < 200 && seen < games; i++)
        {
            foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
            if (s.NextClubGame is not { } g || g.Date != s.Today) { s.AdvanceDay(); continue; }
            before?.Invoke(s);
            double page = HomeViewModel.WinChance(s, g);
            var (live, played) = s.BeginLiveDay();
            Assert.NotNull(live);
            var r = live!.Result;
            double home = GameFlow.HomeWinProbability(r, 0, r.Periods * r.PeriodSeconds), bar = g.Home ? home : 1 - home;
            if (noted++ < 6) _out.WriteLine($"{s.Today} {g.Versus(g.Opponent.FullName)}: page {page:0.000}, bar {bar:0.000}");
            Assert.InRange(Math.Abs(page - bar), 0, 0.0201);   // the page stops at 3 and 97%, the bar at 1 and 99%
            live.Finish(); s.FinishLiveDay(live, played);
            seen++;
        }
        Assert.Equal(games, seen);
    }

    [Fact]
    public void The_live_win_chance_starts_where_the_page_left_it_with_stars_out()
    {
        var s = GameSession.NewGame(31, RealWorldData.NewWorld(31).League.Teams.First(t => t.FullName.StartsWith("San Antonio")).Id, null);
        var top = s.HumanTeam.Roster.OrderByDescending(p => p.CurrentAbility).Take(3).ToList();
        double fit = StudioShow.StrengthTonight(s.HumanTeam, s.Today, false);
        Compare(s, 8, x => { foreach (var p in top) p.Injury = new Injury { Name = "Knee", Severity = InjurySeverity.Severe, Occurred = x.Today, ReturnDate = x.Today.AddDays(30) }; });
        Assert.True(StudioShow.StrengthTonight(s.HumanTeam, s.Today, false) < fit - 10);
    }

    [Fact]
    public void In_college_too_with_the_arenas_own_edge()
    {
        var c = RealWorldData.NewWorld(31).World.College!;
        Compare(GameSession.NewGame(31, c.Programs.First(p => p.City == "Dayton").Id, null), 8);
    }

    /// <summary>A neutral floor takes the home edge off, and a national side (no date) counts its whole twelve.</summary>
    [Fact]
    public void A_neutral_floor_has_no_home_edge()
    {
        var league = RealWorldData.NewWorld(31).League; var (a, b) = (league.Teams[0], league.Teams[1]);
        double At(Team h, Team w, Rules rules, DateOnly? on) { var r = new GameSimulator().StartLive(h, w, rules, 7, on).Result; return GameFlow.HomeWinProbability(r, 0, r.Periods * r.PeriodSeconds); }
        foreach (var (on, rules) in new (DateOnly?, Rules)[] { (new(2026, 12, 15), league.Rules), (null, Rules.FibaNational) })
        {
            var neutral = rules with { NeutralSite = true };
            Assert.Equal(1, At(a, b, neutral, on) + At(b, a, neutral, on), 6);
            Assert.True(At(a, b, rules with { NeutralSite = false }, on) > At(a, b, neutral, on));
        }
    }

    [Fact]
    public void The_leading_scorer_is_the_man_with_the_points()
    {
        Player Man(int id, int ca) => new() { Id = id, FirstName = "T", LastName = $"P{id}", CurrentAbility = ca };
        var rot = new List<Player> { Man(1, 101), Man(2, 95), Man(3, 79) };
        Assert.Equal((rot[0], null), OpponentRead.MainScorer(rot, new Dictionary<int, (int, double)>()));                                  // day one: the best man
        Assert.Equal((rot[0], null), OpponentRead.MainScorer(rot, new Dictionary<int, (int, double)> { [2] = (4, 30) }));                    // four games say little
        var book = new Dictionary<int, (int, double)> { [1] = (20, 14.0), [2] = (20, 17.6), [3] = (3, 28) };
        Assert.Equal((rot[1], 17.6), OpponentRead.MainScorer(rot, book));                                                                 // not a man with three games
        Assert.Equal((null, null), OpponentRead.MainScorer(new List<Player>(), book));
    }

    [AvaloniaFact]
    public void Home_Pre_game_and_the_report_name_one_man()
    {
        var c = RealWorldData.NewWorld(31).World.College!;
        var s = GameSession.NewGame(31, c.Programs.First(p => p.City == "Dayton").Id, null);
        int apart = 0, games = 0;
        var vm = new MainViewModel(); vm.AttachSession(s);
        for (int i = 0; i < 200 && games < 14; i++)
        {
            foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
            if (!s.ClubPlaysToday) { s.AdvanceDay(); continue; }
            var g = s.NextClubGame!; var read = s.ReadOpponent(s.HumanTeam, g.Opponent, g.Date);
            Assert.NotNull(read.Scorer);
            var home = new HomeViewModel(vm); home.Refresh();
            Assert.Contains($"Watch: {read.Scorer!.Name}", home.LikelyText);
            var pre = new PreGameViewModel(vm); pre.Refresh();
            var key = Assert.Single(pre.Keys, k => k.Icon == "!");
            _out.WriteLine($"{s.Today}: {home.LikelyText} | {string.Join(" | ", pre.Keys.Select(k => k.Icon + k.Text))} | {pre.MismatchLine}");
            Assert.Contains(read.Scorer.LastName, key.Text); Assert.Contains(read.Ppg != null ? "leading scorer (" : "best player", key.Text);
            Assert.DoesNotContain(pre.Keys, k => k.Text.StartsWith("Go at ") && k.Text.Contains(read.Scorer.LastName + ":"));
            var report = CoachAi.ScoutingReport(s.HumanTeam, g.Opponent, g.Date, true, read);
            Assert.Contains($"{read.Scorer.Name} (", report);
            if (read.GoTo != read.Scorer) { apart++; Assert.Contains($"run through {read.GoTo!.Name}", report); }
            games++; s.AdvanceDay();
        }
        _out.WriteLine($"the plan's man is another one in {apart} of {games}");
        Assert.Equal(14, games);
        Assert.NotNull(s.ReadOpponent(s.HumanTeam, s.NextClubGame!.Opponent, s.NextClubGame.Date).Ppg);
    }

    [AvaloniaFact]
    public void While_your_nation_plays_the_World_Cup()
    {
        var (s, _) = Run327TournamentLiveTests.HeldAtTheOpener(null);
        var card = s.MySummerTournament!;
        var next = s.MyNationalNextGame!;
        _out.WriteLine($"{next.Date} {next.Opponent.FullName} {next.Competition}; the card says {card.NextOpponent} {card.Next!.Day}");
        Assert.Equal(card.Next.Day, next.Date); Assert.Equal(card.NextOpponent, next.Opponent.FullName); Assert.True(next.Neutral);   // H980

        var vm = new MainViewModel(); vm.AttachSession(s);
        var profile = new ProfileViewModel(vm); profile.Refresh();
        foreach (var r in profile.CareerRows) _out.WriteLine($"{r}");
        Assert.Equal(1, s.SeasonsCoached());
        Assert.Single(profile.CareerRows);                                                                                             // H979
        var log = Assert.Single(s.Coach.SeasonLog);
        Assert.Equal($"{log.Wins}-{log.Losses}", profile.CareerRows[0].Record);
        Assert.Contains(profile.JobRows, j => j.Sub == $"{log.Wins}-{log.Losses} · current job · your first head job");

        var tactics = new TacticsViewModel(vm); tactics.Refresh();
        vm.ShowNationCommand.Execute(null); tactics.Refresh();
        _out.WriteLine(tactics.ExpectedTitle);
        Assert.Contains(next.Opponent.FullName.ToUpperInvariant(), tactics.ExpectedTitle);                                                // H978
        Assert.Equal(5, tactics.Pairs.Count);

        s.AdvanceOffseason();   // the opener is played: the page moves on to the next one
        var second = s.MySummerTournament!.Next!;
        Assert.True(second.Day > next.Date);
        Assert.Equal(second.Day, s.MyNationalNextGame!.Date);

        // Resigning now keeps last season's record under last season, once.
        s.Resign();
        var job = Assert.Single(s.Coach.History);
        Assert.Equal((2026, log.Wins, log.Losses), (job.ToSeason, job.Wins, job.Losses));
        profile.Refresh();
        Assert.Single(profile.CareerRows); Assert.Equal(1, s.SeasonsCoached());
    }

    [Fact]
    public void A_goal_met_far_below_the_target_says_so()
    {
        var (body, _) = Review(SeasonGoal.Playoffs, 44, 28, 54);
        Assert.Contains("accepts that the goal was met, but 28-54 is 16 wins short of the target", body);
        (body, _) = Review(SeasonGoal.Playoffs, 44, 41, 41);
        Assert.Contains("is satisfied", body);
        (string Body, double After) Review(SeasonGoal goal, int target, int w, int l)
        {
            var league = RealWorldData.NewWorld(5).League; var team = league.Teams[5];
            Board.EnsureOwnersAndCoaches(league, 3); team.Owner.Patience = 10; team.Owner.Ambition = 10;
            var job = new JobState { Confidence = 60, HiredSeason = 2024, SeasonStartSeason = 2027, SeasonStartConfidence = 60, Current = new Expectations { Season = 2027, Goal = goal, TargetWins = target, TeamId = team.Id } };
            var b = Board.SeasonReview(job, new Coach(), LeagueContext.Nabl(league), team, goal, w, l, new Dictionary<int, PlayerSeasonStats>(), new DateOnly(2028, 5, 8), 2027).body;
            _out.WriteLine(b);
            return (b, job.Confidence);
        }
    }
}
