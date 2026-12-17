using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Polish;

/// <summary>Run 462 (polish, every 6th run; hunt 86's Mediums by player impact): H640, H639, H641, H631, H642.</summary>
public class PolishBatch462Tests
{
    private readonly ITestOutputHelper _out;
    public PolishBatch462Tests(ITestOutputHelper output) => _out = output;

    private static string Path_() => Path.Combine(Path.GetTempPath(), $"hw-462-{Guid.NewGuid():N}.hwsave");

    /// <summary>H640: an out-of-work start (Charlotte, seed 77) opened Indiana's and New Orleans' jobs on day one, so Rick
    /// Carlisle and Jamahl Mosley were gone before opening night. No club led by its real coach opens; the NBA keeps them.</summary>
    [Fact]
    public void H640_an_out_of_work_start_never_pushes_out_a_real_NBA_coach()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(77);
        int cha = probe.Teams.First(t => t.Abbreviation == "CHA").Id;
        var real = probe.Teams.ToDictionary(t => t.Id, t => t.CoachName);
        var path = Path_();
        try
        {
            var s = GameSession.NewGame(77, cha, path, outOfWork: true);
            var open = s.Job.Vacancies.Where(v => v.Status == "open").Select(v => s.FindTeam(v.TeamId)!).ToList();
            foreach (var t in open) _out.WriteLine($"{t.FullName} ({s.ContextOf(t).Name}) {s.HireChanceFor(t):P0}");
            Assert.InRange(open.Count, GameSession.FirstOpeningsMin, GameSession.FirstOpenings);
            foreach (var t in s.League.Teams.Where(t => Hardwood.Core.RealWorld.RealPlayers.CoachesByTeam.TryGetValue(t.Abbreviation, out var c) && c == real[t.Id]))
            {
                Assert.DoesNotContain(t, open);
                Assert.Equal(real[t.Id], t.CoachName);
            }
            Assert.Equal(real[probe.Teams.First(t => t.Abbreviation == "IND").Id], s.League.Teams.First(t => t.Abbreviation == "IND").CoachName);
        }
        finally { File.Delete(path); }
    }

    /// <summary>H639: a "stay up" goal is met by the table. Memphis BC was told 25 wins would do, won 28, sat last in its
    /// division and kept 69. Last in the division now costs the weekly mood, and the goal's words don't promise the number.</summary>
    [Fact]
    public void H639_last_in_the_division_costs_a_stay_up_club_whatever_the_win_pace()
    {
        var team = new Team { Id = 7, City = "Memphis", Name = "BC", Abbreviation = "MEM", Division = "Gulf", Owner = new Owner { Name = "O", Patience = 20 } };
        var ctx = LeagueContext.Nabl(new League { Name = "t", Season = 2028 });
        var e = new Expectations { Season = 2028, TeamId = 7, Survive = true, Goal = SeasonGoal.Develop, TargetWins = 25, SurviveNote = "newly promoted: finish above last in the Gulf division" };
        var job = new JobState { Current = e, Confidence = 60 };
        var stats = new Dictionary<int, PlayerSeasonStats>();
        var today = new DateOnly(2029, 3, 1);
        var clear = Board.Outlook(job, ctx, team, 20, 20, stats, today)!;
        var last = Board.Outlook(job, ctx, team, 20, 20, stats, today, "Gulf")!;
        _out.WriteLine($"clear {clear.Level:0.0}, last {last.Level:0.0}");
        Assert.True(last.Level <= clear.Level - Board.StayUpPlaceCost + 0.01);
        Assert.Contains(last.Drivers, d => d.Label == "Relegation place" && d.Text.Contains("Gulf") && d.Points < 0);
        Assert.True(last.Level < Board.BaseLevel);   // ahead of the 25-win pace, but in the place that goes down
        // A goal that isn't "stay up" ignores the place.
        e.Survive = false;
        Assert.Equal(clear.Level, Board.Outlook(job, ctx, team, 20, 20, stats, today, "Gulf")!.Level, 3);
        // The words: a hope, not "that takes".
        e.Survive = true;
        Assert.Contains("only the table decides", Board.TargetClause(e, "the owner"));
        Assert.DoesNotContain("takes about", Board.TargetClause(e, "the owner"));
        e.Survive = false;
        Assert.Contains("takes about 25 wins", Board.TargetClause(e, "the owner"));
    }

    /// <summary>H641: every pick read "A, a steal" (OKC's 25th, the board's 16th). The best man left is a B+; passing over men
    /// the board had higher costs the grade.</summary>
    [Fact]
    public void H641_draft_grades_read_who_was_still_there()
    {
        Player P(int id) => new() { Id = id, FirstName = "P", LastName = $"{id}" };
        var board = Enumerable.Range(1, 30).Select(P).ToList();
        var club = new Team { Id = 1, City = "A", Name = "B", Abbreviation = "AB", Division = "D" };
        // Picks 1-24 took the board's 1st-8th and 17th-32nd... simulate: the first 24 picks took board 1-8 and 17-30 (+ two).
        var taken = board.Take(8).Concat(board.Skip(16)).Take(24).ToList();
        var picks = taken.Select((p, i) => new DraftPick(1, i + 1, club, p)).ToList();
        var mine = new DraftPick(1, 25, club, board[15]);   // board 16th at 25, with 9th-15th still there
        picks.Add(mine);
        int over = DraftNight.PassedOver(board, picks, mine);
        Assert.Equal(7, over);
        Assert.Equal("C", DraftNight.Grade(16, 25, over));
        var best = new DraftPick(1, 25, club, board[8]);   // the 9th, the best man left on the board
        Assert.Equal(0, DraftNight.PassedOver(board, picks.Take(24).Append(best).ToList(), best));
        Assert.Equal("A", DraftNight.Grade(9, 25, 0));   // the board's 9th fell to 25: a steal
        Assert.Equal("B+", DraftNight.Grade(16, 25, 0));
        Assert.Equal("A", DraftNight.Grade(5, 25, 0));
    }

    /// <summary>H631: a new hire read "70 Secure" on his first morning, before the board had judged a game. Now "New" until
    /// five of his games are played.</summary>
    [Fact]
    public void H631_a_new_hire_reads_New_until_the_board_has_judged_him()
    {
        var path = Path_();
        try
        {
            var s = GameSession.NewGame(2026, 1, path);
            _out.WriteLine($"hired {s.Job.HiredSeason}, season {s.Job.Current?.Season}, conf {s.Job.Confidence}");
            Assert.True(s.NotYetJudged);
            Assert.Equal("New", BoardViewModel.MoodNow(s).Label);
            for (int i = 0; i < 60 && s.MyJudgedRecord is var r && r.Wins + r.Losses < 5; i++) s.AdvanceDay();
            Assert.False(s.NotYetJudged);
            Assert.NotEqual("New", BoardViewModel.MoodNow(s).Label);

            // H644: the first-week strip belongs to the job's first season. A coach in his second season at the club (hired
            // the season before) doesn't get it back with this season's zero games.
            var progress = new Hardwood.Core.Guide.GuideProgress();
            int hired = s.Job.HiredSeason;
            Assert.True(Hardwood.Core.Guide.FirstWeek.GamesCoached(s) < int.MaxValue);
            s.Job.HiredSeason = s.Job.Current!.Season - 1;
            Assert.Equal(int.MaxValue, Hardwood.Core.Guide.FirstWeek.GamesCoached(s));
            Assert.False(Hardwood.Core.Guide.FirstWeek.Shows(s, progress));
            Assert.False(s.NotYetJudged);
            s.Job.HiredSeason = hired;
        }
        finally { File.Delete(path); }
    }
}
