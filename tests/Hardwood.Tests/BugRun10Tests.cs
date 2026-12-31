using Avalonia.Headless.XUnit;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Guide;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Presentation;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Core;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Bug run B10: a trophy below the NBA told on its night (H1045), the AD's word for a program past its target (H1047), and the
/// smaller things beside them.</summary>
[Collection(SharedUiState.Name)]
public class BugRun10Tests
{
    /// <summary>H1045: Houston FC won their league's third-place tournament, and neither the review that day nor Year in review had it.</summary>
    [Fact]
    public void A_third_place_trophy_below_the_nba_is_yours_on_the_night()
    {
        var (_, world) = RealWorldData.NewWorld(2026);
        var s = GameSession.NewGame(2026, world[UsaPyramid.Tier4].Clubs[5].Id, savePath: null);
        for (int i = 0; i < 30; i++) { foreach (var d in s.OpenDecisions.ToList()) if (d.Options.Count > 0) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        var cs = s.HumanLeague!.Season; int me = s.HumanTeam.Id; var other = s.HumanLeague.Clubs.First(t => t.Id != me);
        Assert.Equal(SessionPhase.RegularSeason, s.Phase);
        cs.Fixtures.Add(new Fixture { Index = cs.Fixtures.Max(f => f.Index) + 1, Date = s.Today, HomeId = me, AwayId = other.Id, Stage = Postseason.ThirdFinal, HomePts = 90, AwayPts = 80 });
        cs.Series.Add(new SeriesState { Id = 1, Round = Postseason.ThirdFinal, HighId = me, LowId = other.Id, BestOf = 3, HighWins = 1 });
        s.PlayWorld(s.Today);
        Assert.Empty(s.CoachCups());   // one win up isn't a trophy
        cs.Series[^1].HighWins = 2;
        s.PlayWorld(s.Today); s.PlayWorld(s.Today);
        var cup = Assert.Single(s.CoachCups());
        Assert.Equal((Postseason.ThirdPlaceName, "2-0", me), (cup.Cup, cup.Score, cup.TeamId));
        var letter = Assert.Single(s.Inbox, m => m.Title == $"{s.HumanTeam.FullName} win the {Postseason.ThirdPlaceName}");
        Assert.Contains("is paid when the round is over", letter.Body);
        Assert.Equal("we win the third-place tournament", s.TitleWon(letter));
        // The world's own story of it, ten days later, isn't told a second time.
        s.World.News.Add((GameWorld.ThirdPlaceTitle(s.HumanTeam, s.HumanLeague), "told twice"));
        s.PlayWorld(s.Today);
        Assert.DoesNotContain(s.Inbox, m => m.Body.Contains("told twice")); Assert.DoesNotContain(s.WorldDigest, d => d.Title.Contains(Postseason.ThirdPlaceName));
    }

    private static string Review(int target, int wins, int losses, double confidence) => Judged(target, wins, losses, confidence).Body;
    private static (string Body, double Confidence) Judged(int target, int wins, int losses, double confidence)
    {
        var league = new WorldGenerator(new Rng(3)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        var ctx = new LeagueContext("College basketball", league.Teams, 31, 68, false, null, -10, 0, true);
        var job = new JobState { Confidence = confidence, HiredSeason = 2025, LastSeasonPct = 20 / 30.0, LastConferencePlace = 2, LastMadnessRound = -1,
            Current = new Expectations { Season = 2027, League = "College basketball", Goal = SeasonGoal.Playoffs, TargetWins = target } };
        string body = Board.SeasonReview(job, new Coach(), ctx, league.Teams[0], SeasonGoal.Develop, wins, losses, new Dictionary<int, PlayerSeasonStats>(), new DateOnly(2028, 4, 9), 2027,
            madnessRound: -1, seed: 0, conferencePlace: 3).body;
        return (body, job.Confidence);
    }

    /// <summary>H1047: 18-12 against 15, third after second: "the program went backwards".</summary>
    [Fact]
    public void A_target_beaten_is_not_a_program_going_backwards()
    {
        string past = Review(15, 18, 12, 85);
        Assert.DoesNotContain("went backwards", past);
        Assert.Contains("is content with 3 wins past the target, though the goal was missed and the record slipped: 18-12, 3rd in the conference after 2nd last season.", past);
        Assert.DoesNotContain("went backwards", Review(18, 18, 12, 85)); Assert.DoesNotContain("past the target", Review(18, 18, 12, 85));   // on the target
        // The words are new, the number isn't: a missed goal still ends no higher than 85, as it did before.
        foreach (var (target, start) in new[] { (15, 90), (15, 100), (17, 95) }) Assert.Equal(85, Judged(target, 18, 12, start).Confidence);
        Assert.Contains("is content with 1 win past", Review(17, 18, 12, 85));
        Assert.Contains("went backwards", Review(22, 18, 12, 85));
    }

    /// <summary>H1049: "I have Houston Rockets 3rd".</summary>
    [Fact]
    public void The_columnists_say_the_rockets()
    {
        var (league, _) = RealWorldData.NewWorld(130);
        var s = GameSession.NewGame(130, league.Teams.First(t => t.Name == "Rockets").Id, savePath: null);
        for (int i = 0; i < 60 && !s.Inbox.Any(m => m.Title.StartsWith(SeasonPreview.PicksTitle)); i++) { foreach (var d in s.OpenDecisions.ToList()) if (d.Options.Count > 0) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        var body = s.Inbox.First(m => m.Title.StartsWith(SeasonPreview.PicksTitle)).Body;
        Assert.DoesNotMatch(@"(?<![Tt]he |\d\. )Houston Rockets", body);
        for (int y = 0; y < 3; y++)
        {
            string line = MediaCast.PreseasonLine(MediaCast.OldSchool, 1, 30, "the Houston Rockets", "West", y);
            Assert.DoesNotContain("\"the ", line);
        }
    }

    /// <summary>H1053: "All square at 2-2. The crowd is on its feet!", 28 seconds in.</summary>
    [Fact]
    public void The_building_waits_for_the_finish_to_erupt()
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var h = l.Teams[0]; var a = l.Teams[1]; h.Tactic = new Tactic(); a.Tactic = new Tactic();
        List<Player> Five(Team t) => t.Roster.OrderByDescending(p => p.Overall).Take(5).OrderBy(p => (int)p.PrimaryPosition).ToList();
        var hf = Five(h); var af = Five(a);
        hf[4].Attributes[Attr.Dunk] = 18;
        string Said(int index, int period, double clock, int home, int away)
        {
            var ev = new List<PlayEvent> { new(period, clock, PlayKind.Shot, true, hf[4], null, ShotZone.Rim, true, home, away) };
            var c = PossessionChoreographer.Build(new PossessionInput(index, 2026, ev, clock + 18, clock, hf, af,
                hf.Concat(af).Select((p, i) => (p, i)).ToDictionary(x => x.p, x => new Spot(47 + (x.i < 5 ? -4 : 4), 10 + (x.i % 5) * 7)),
                home - 2, away, true, "Duke", "Kansas", DefensiveScheme.Man, DefensiveScheme.Man, PossessionStart.DeadBall, 2, false) { HomeSystem = OffensiveSystem.Motion });
            Assert.Contains(CrowdCalls.Reads(c), r => r.Read == CrowdRead.Erupt);   // the sound's cheer is as it was
            return string.Join(" | ", c.Lines.Select(x => x.Text));
        }
        string[] wild = { "erupts", "on its feet", "roof", "Listen to this place" };
        for (int i = 0; i < 12; i++)
        {
            string early = Said(i, 1, 1172, 2, 2), rout = Said(i, 2, 300, 80, 60), close = Said(i, 2, 60, 70, 69);
            Assert.DoesNotContain(wild, early.Contains); Assert.DoesNotContain(wild, rout.Contains);
            Assert.Contains(wild, close.Contains);
        }
    }

    /// <summary>H1057: a job put away in the assistant's panel is gone from Home too, and one thing isn't "a couple".</summary>
    [AvaloniaFact]
    public void Home_and_the_assistant_agree_when_a_job_is_put_away()
    {
        var old = AppSettings.Current; var path = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        try
        {
            var (league, _) = RealWorldData.NewWorld(9);
            var s = GameSession.NewGame(9, league.Teams[4].Id, savePath: null);
            for (int i = 0; i < 45; i++) { foreach (var d in s.OpenDecisions.ToList()) if (d.Options.Count > 0) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
            var vm = new MainViewModel(); vm.AttachSession(s); vm.Navigate("Home"); vm.AfterTick();
            var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
            var row = vm.Guide.Tasks.First(t => home.Needs.Any(n => n.Title == t.Task.Title));
            int open = home.Needs.Count(n => !n.Done);
            row.Dismiss.Execute(null);
            Assert.DoesNotContain(home.Needs, n => n.Title == row.Task.Title);
            Assert.True(home.Needs.Count(n => !n.Done) <= open);
        }
        finally { AppSettings.FilePath = path; AppSettings.Use(old); }
    }

    /// <summary>H578: "ABA" is a US league too.</summary>
    [Fact]
    public void The_adriatic_league_keeps_its_word()
    {
        var (_, w) = RealWorldData.NewWorld(1);
        var names = w.Competitions.Select(c => WorldLeagues.ShortAlone(c.Profile)).ToList();
        Assert.Contains("ABA", names); Assert.Contains("ABA League", names); Assert.Single(names, "ABA");
    }
    /// <summary>H885: a 5-45 season's review read "Season review: +7": a final warning lifts a man below its line.</summary>
    [AvaloniaFact]
    public void A_final_warning_is_not_a_rise()
    {
        var (_, world) = RealWorldData.NewWorld(2026);
        var s = GameSession.NewGame(2026, world[UsaPyramid.Tier4].Clubs[5].Id, savePath: null);
        s.Job.Current!.Achieved = SeasonGoal.Develop; s.Job.History.Add(new(s.Today, 13)); s.Job.Confidence = 20;
        BoardViewModel Board() { var vm = new MainViewModel(); vm.AttachSession(s); var b = new BoardViewModel(vm); b.Refresh(); return b; }
        Assert.True(s.ReviewedThisSeason);
        Assert.Contains(Board().BoardTiles, t => t.Sub.Contains("Season review: +7"));
        s.Job.WarnedSeason = s.League.Season;
        var board = Board();
        Assert.Contains(board.BoardTiles, t => t.Sub.Contains("Final warning")); Assert.DoesNotContain(board.BoardTiles, t => t.Sub.Contains("+7"));
        Assert.False(BoardViewModel.WarnedRise(s, -10));
    }

    /// <summary>H1051: "World Cup 2027 · USA 41-41" was the club's season.</summary>
    [AvaloniaFact]
    public void The_bar_and_home_count_the_nations_games_while_its_tournament_is_on()
    {
        var s = Run584SummerJobTests.HeldSummer(null);
        for (int i = 0; i < 6 && s.InSummerTournament && s.MySummerGames().Count(g => g.Played) < 2; i++) s.AdvanceOffseason();
        Assert.True(s.InSummerTournament);
        var games = s.MySummerGames(); int won = games.Count(g => g.Played && g.Won), lost = games.Count(g => g.Played && !g.Won);
        Assert.True(won + lost >= 1);
        Assert.NotEqual((s.MyRecord.Wins, s.MyRecord.Losses), (won, lost));
        var vm = new MainViewModel(); vm.AttachSession(s); vm.RefreshHeader();
        Assert.Equal($"{won}-{lost}", vm.RecordText);
        var home = new HomeViewModel(vm); home.Refresh();
        Assert.Contains(home.Tiles, t => t.Key == $"{s.NationalJobState.Code} RECORD" && t.Value == $"{won}-{lost}"); Assert.DoesNotContain(home.Tiles, t => t.Key == "RECORD");
        Assert.Equal(Math.Min(5, won + lost), home.Last5.Count);
        if (games.FirstOrDefault(g => !g.Played) is { } next) Assert.StartsWith($"Next: v {next.Opponent.Abbreviation}", vm.NextGameText);
    }

    /// <summary>H1048: a freshman who enrolled this week "played no games for us last season".</summary>
    [Fact]
    public void A_new_freshman_comes_from_high_school()
    {
        var (_, w) = RealWorldData.NewWorld(31);
        var s = GameSession.NewGame(31, w.College!.Programs.First(t => t.City == "Virginia Tech").Id, savePath: null);
        void Answer() { foreach (var d in s.OpenDecisions.ToList()) if (d.Options.Count > 0) s.Answer(d.Id, d.SafeOption); if (s.CallUpStopDue) s.ConfirmCallUp(); }
        for (int i = 0; i < 400 && s.Phase != SessionPhase.Offseason; i++) { Answer(); s.AdvanceDay(); }
        List<Player> Fresh() => s.HumanTeam.Roster.Where(p => Hardwood.Core.College.CollegeWorld.ClassYearOf(p, s.League.Season) == null).ToList();
        for (int i = 0; i < 20 && s.Phase == SessionPhase.Offseason && Fresh().Count == 0; i++) { Answer(); s.AdvanceOffseason(); }
        Assert.Equal(SessionPhase.Offseason, s.Phase);
        var man = Fresh().First(p => p.IsAvailable(s.Today)); man.PotentialAbility = 190;
        var tip = Assert.Single(Assistant.Strategy(s, GuideStage.Strategy), t => t.Contains(man.Name));
        Assert.Contains("He has just arrived from high school. Plan real minutes for him in his first year.", tip);
    }
}
