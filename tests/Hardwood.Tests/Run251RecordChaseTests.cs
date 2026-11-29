using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 251, W7 of the world stories plan: record chases followed in the inbox (your program's records in college,
/// the real NBA's single-season records in a real-world career). Read-only: no draw, nothing in the sim changes.</summary>
public class Run251RecordChaseTests
{
    private readonly ITestOutputHelper _out;
    public Run251RecordChaseTests(ITestOutputHelper output) => _out = output;

    private static Team Program(params (int Id, string First, string Last)[] players)
    {
        var t = new Team { Id = 500, City = "Test", Name = "Owls", Abbreviation = "TST", Division = "D" };
        foreach (var (id, f, l) in players) t.Roster.Add(new Player { Id = id, FirstName = f, LastName = l, TeamId = 500 });
        return t;
    }

    /// <summary>A book with one finished 1,500-point career (2026-29) and a current junior on 1,300 after two seasons.</summary>
    private static ProgramLegacy Book() => new()
    {
        TeamId = 500, FirstYear = 2026, LastYear = 2029,
        Careers =
        {
            new LegacyCareer { PlayerId = 1, Name = "Old Legend", First = 2026, Last = 2029, G = 130, Pts = 1500, Reb = 400, Ast = 200, Done = true },
            new LegacyCareer { PlayerId = 2, Name = "Jay Chase", First = 2028, Last = 2029, G = 64, Pts = 1300, Reb = 200, Ast = 100 },
        },
        Seasons = { new LegacySeason { Year = 2028, PlayerId = 1, Name = "Old Legend", G = 34, Pts = 640 } },
    };

    private static readonly DateOnly Day = new(2030, 2, 1);

    private static CollegeSeason Season(params (int Id, int Pts)[] lines)
    {
        var s = new CollegeSeason { Year = 2030 };
        foreach (var (id, pts) in lines) s.Stats[id] = new StatLine { TeamId = 500, G = 20, Pts = pts };
        s.Games.Add(new CollegeGame { Date = Day.AddDays(-1), HomeId = 500, AwayId = 600, HomePts = 70, AwayPts = 60 });
        s.Games.Add(new CollegeGame { Date = Day.AddDays(3), HomeId = 600, AwayId = 500 }); // still to play
        return s;
    }

    [Fact]
    public void A_program_record_is_watched_then_broken_and_each_is_told_once()
    {
        var book = Book(); var t = Program((2, "Jay", "Chase"), (3, "Bo", "Bench")); var told = new List<string>();
        // 1,300 + 90 = 1,390: not yet in reach (100 short is the line).
        Assert.Empty(ProgramRecordChase.Check(book, Season((2, 90)), t, told, Day));
        // 1,300 + 120 = 1,420: 80 short.
        var watch = Assert.Single(ProgramRecordChase.Check(book, Season((2, 120)), t, told, Day));
        _out.WriteLine($"{watch.Title}\n{watch.Body}");
        Assert.Equal("Record watch: Jay Chase closes in on the program's scoring record", watch.Title);
        Assert.Contains("1,420 career points for Test Owls, 80 short of Old Legend's program record of 1,500 (2026-30", watch.Body);
        Assert.Empty(ProgramRecordChase.Check(book, Season((2, 150)), t, told, Day)); // told once
        // 1,300 + 201 = 1,501: the record.
        var broken = Assert.Single(ProgramRecordChase.Check(book, Season((2, 201)), t, told, Day));
        _out.WriteLine($"{broken.Title}\n{broken.Body}");
        Assert.Equal("Program record: Jay Chase tops the program's career points list", broken.Title);
        Assert.Contains("1,501 career points", broken.Body);
        Assert.Contains("past Old Legend's 1,500 (2026-30)", broken.Body);
        Assert.Empty(ProgramRecordChase.Check(book, Season((2, 260)), t, told, Day));
    }

    [Fact]
    public void The_single_season_record_is_followed_and_a_teammate_past_it_is_the_mark_to_beat()
    {
        var book = Book(); var t = Program((2, "Jay", "Chase"), (3, "Max", "Buckets")); var told = new List<string>();
        // Max: 590 is 50 short of 640. Jay's career is far from the career record here (1,300 + 10).
        var watch = Assert.Single(ProgramRecordChase.Check(book, Season((2, 10), (3, 590)), t, told, Day));
        Assert.Equal("Record watch: Max Buckets chases the program's single-season scoring record", watch.Title);
        Assert.Contains("50 short of Old Legend's program record of 640 (2028-29", watch.Body);
        var broken = Assert.Single(ProgramRecordChase.Check(book, Season((2, 10), (3, 641)), t, told, Day));
        Assert.Equal("Program record: Max Buckets sets the single-season scoring mark (641 points)", broken.Title);
        Assert.Contains("And the season isn't over.", broken.Body);
        // Jay passes 640 too, but Max (700) is ahead: no record for Jay yet, and no watch (a teammate holds the mark).
        // Jay's career also passes 1,500 today (1,300 + 650 = 1,950).
        var stories = ProgramRecordChase.Check(book, Season((2, 650), (3, 700)), t, told, Day);
        Assert.DoesNotContain(stories, s => s.Title.Contains("single-season scoring mark"));
        Assert.Contains(stories, s => s.Title == "Program record: Jay Chase tops the program's career points list");
        var later = Assert.Single(ProgramRecordChase.Check(book, Season((2, 720), (3, 700)), t, told, Day));
        Assert.Equal("Program record: Jay Chase sets the single-season scoring mark (720 points)", later.Title);
        Assert.Contains("past teammate Max Buckets (700), who had already passed Old Legend's 640 (2028-29)", later.Body);
    }

    [Fact]
    public void A_player_chasing_his_own_season_record_reads_his_own()
    {
        // Run 251's probe: Duke's Donte Turner chased his own 600 from 2026-27.
        var book = Book(); book.Careers[0].Pts = 5000; // the career record is far away
        book.Seasons[0] = new LegacySeason { Year = 2028, PlayerId = 2, Name = "Jay Chase", G = 34, Pts = 640 };
        var t = Program((2, "Jay", "Chase")); var told = new List<string>();
        Assert.Contains("short of his own program record of 640", Assert.Single(ProgramRecordChase.Check(book, Season((2, 600)), t, told, Day)).Body);
        Assert.Contains("past his own 640 (2028-29)", Assert.Single(ProgramRecordChase.Check(book, Season((2, 641)), t, told, Day)).Body);
    }

    [Fact]
    public void A_record_set_in_the_final_game_is_told_the_night_the_book_counts_it()
    {
        // Review (run 251): the national final closes the book before the day's checks. The book now holds this season
        // (Jay: 1,300 + 210 = 1,510, past the finished 1,500), and the program's last game was today.
        var book = Book(); book.LastYear = 2030; book.Careers[1].Pts = 1510; book.Careers[1].Last = 2030; book.Careers[1].Done = true;
        var season = Season((2, 210));
        season.Games.RemoveAll(g => !g.Played);
        season.Games.Add(new CollegeGame { Date = Day, HomeId = 500, AwayId = 700, HomePts = 80, AwayPts = 75, Stage = "Final" });
        var t = Program((2, "Jay", "Chase")); var told = new List<string>();
        var story = Assert.Single(ProgramRecordChase.Check(book, season, t, told, Day));
        Assert.Contains("1,510 career points", story.Body);
        Assert.Contains("past Old Legend's 1,500", story.Body);
        // A day later (or on a reload in the summer) the counted season tells nothing.
        Assert.Empty(ProgramRecordChase.Check(book, season, t, new List<string>(), Day.AddDays(1)));
    }

    [Fact]
    public void Passing_a_teammate_who_held_the_mark_from_last_season_is_told()
    {
        // Review (run 251): finished record 1,200; senior A had 1,600 and junior B 1,300 before this season.
        var book = Book(); book.Careers[0].Pts = 1200;
        book.Careers.Add(new LegacyCareer { PlayerId = 3, Name = "Al Senior", First = 2027, Last = 2029, G = 96, Pts = 1600 });
        var t = Program((2, "Jay", "Chase"), (3, "Al", "Senior")); var told = new List<string>();
        // A was already the leader before this season: no story for him.
        Assert.Empty(ProgramRecordChase.Check(book, Season((2, 100), (3, 50)), t, told, Day));
        Assert.Contains("pts-3-broken", told);
        var story = Assert.Single(ProgramRecordChase.Check(book, Season((2, 400), (3, 60)), t, told, Day));
        Assert.Equal("Program record: Jay Chase tops the program's career points list", story.Title);
        Assert.Contains("past teammate Al Senior (1,660), who passed Old Legend's 1,200 (2026-30) in an earlier season", story.Body);
    }

    [Fact]
    public void The_season_isnt_over_only_while_games_are_left()
    {
        var book = Book(); book.Careers[0].Pts = 5000; var t = Program((2, "Jay", "Chase"));
        var season = Season((2, 700)); season.Games.RemoveAll(g => !g.Played);
        var story = Assert.Single(ProgramRecordChase.Check(book, season, t, new List<string>(), Day));
        Assert.DoesNotContain("isn't over", story.Body);
    }

    [Fact]
    public void No_chase_without_a_record_worth_chasing_or_after_the_season_is_counted()
    {
        var t = Program((2, "Jay", "Chase")); var told = new List<string>();
        // The only finished career has 900 points (under the 1,000 floor) and no past season reaches 500.
        var small = new ProgramLegacy
        {
            TeamId = 500, FirstYear = 2028, LastYear = 2029,
            Careers = { new LegacyCareer { PlayerId = 1, Name = "Short Career", First = 2028, Last = 2029, Pts = 900, Reb = 300, Ast = 100, Done = true } },
            Seasons = { new LegacySeason { Year = 2029, PlayerId = 1, Name = "Short Career", Pts = 480 } },
        };
        Assert.Empty(ProgramRecordChase.Check(small, Season((2, 950)), t, told, Day));
        // The night of the national final counts the season into the book: no more chases until the next season.
        var book = Book(); book.LastYear = 2030;
        Assert.Empty(ProgramRecordChase.Check(book, Season((2, 300)), t, told, Day));
        Assert.Empty(told);
    }

    [Fact]
    public void A_record_passed_before_this_season_is_marked_told_without_a_story()
    {
        // An older save: the current senior already had 1,600 before this season, past the finished 1,500.
        var book = Book(); book.Careers[1].Pts = 1600; var t = Program((2, "Jay", "Chase")); var told = new List<string>();
        Assert.Empty(ProgramRecordChase.Check(book, Season((2, 40)), t, told, Day));
        Assert.Contains("pts-2-broken", told);
    }

    private static (Player P, Team T) Shooter()
    {
        var league = new WorldGenerator(new Rng(5)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        return (new Player { Id = 91_001, FirstName = "Sky", LastName = "Shooter" }, league.Teams[0]);
    }

    [Fact]
    public void An_NBA_season_record_is_followed_on_pace_then_close_then_left_to_the_break()
    {
        var book = new RecordBook(); RealRecordChase.Seed(book, new Dictionary<string, int>());
        var (p, t) = Shooter();
        Dictionary<string, int> Tot(int pts, int threes) => new() { ["pts"] = pts, ["3pm"] = threes };
        // Before the club's 41st game: nothing, however hot.
        Assert.Empty(RealRecordChase.Pace(book, p, t, 2027, 40, 40, Tot(1200, 230)));
        // 41 games, 210 threes (5.1 a game): pace 420, past Curry's 402.
        var pace = Assert.Single(RealRecordChase.Pace(book, p, t, 2027, 41, 41, Tot(1100, 210)));
        _out.WriteLine($"{pace.Title}\n{pace.Body}");
        Assert.Equal("Record watch: Sky Shooter on pace for 420 threes", pace.Title);
        Assert.Contains("past Stephen Curry's NBA record of 402", pace.Body);
        Assert.False(pace.Broken);
        Assert.Empty(RealRecordChase.Pace(book, p, t, 2027, 50, 50, Tot(1300, 255))); // told once
        // 390 after 76 games: 13 to go with 6 left (5.1 a game): close.
        var close = Assert.Single(RealRecordChase.Pace(book, p, t, 2027, 76, 76, Tot(2000, 390)));
        _out.WriteLine($"{close.Title}\n{close.Body}");
        Assert.Equal("Record watch: Sky Shooter needs 13 threes for the NBA record", close.Title);
        Assert.Contains("have 6 games left", close.Body);
        Assert.Empty(RealRecordChase.Pace(book, p, t, 2027, 78, 78, Tot(2050, 398)));
        // A new season starts the watch again; a pace below the mark is no news.
        Assert.Empty(RealRecordChase.Pace(book, p, t, 2028, 41, 41, Tot(800, 150)));
        Assert.Single(RealRecordChase.Pace(book, p, t, 2028, 50, 50, Tot(900, 260)));
    }

    [Fact]
    public void A_college_career_runs_its_first_season_with_no_false_chase()
    {
        // The first season's book is empty, so nothing can be chased (and nothing invents a record).
        var (_, world) = RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var me = world.College!.Programs.First(t => t.FullName.StartsWith("Duke"));
        var s = GameSession.NewGame(31, me.Id, null);
        var end = new DateOnly(2027, 3, 1);
        while (s.Today < end && s.Employed) s.AdvanceDay();
        Assert.DoesNotContain(s.Inbox, m => m.Title.StartsWith("Record watch") || m.Title.StartsWith("Program record"));
        Assert.Empty(s.HumanTeam.Money.Program.Chases);
    }

    /// <summary>The measure (env-gated, about 15-20 min): a four-season Duke career, counting the chases told.</summary>
    [Fact]
    public void Probe_four_college_seasons()
    {
        if (Environment.GetEnvironmentVariable("HW_RUN251_PROBE") != "1") return;
        var (_, world) = RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var me = world.College!.Programs.First(t => t.FullName.StartsWith("Duke"));
        var s = GameSession.NewGame(31, me.Id, null);
        var end = new DateOnly(2030, 4, 20);
        while (s.Today < end && s.Employed) { if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay(); }
        foreach (var m in s.Inbox.Where(m => m.Title.StartsWith("Record watch") || m.Title.StartsWith("Program record")).OrderBy(m => m.Date))
            _out.WriteLine($"{m.Date}  {m.Title}\n      {m.Body.Replace("\n", " ")}");
        var book = s.World.College!.LegacyOf(s.HumanTeam.Id);
        foreach (var c in book.Leaders(c => c.Pts, 3)) _out.WriteLine($"book: {c.Name} {c.Pts} ({c.Years}) done={c.Done}");
        _out.WriteLine($"told keys: {string.Join(", ", s.HumanTeam.Money.Program.Chases)}");
    }

    /// <summary>The measure (env-gated): one real NBA season at Golden State, counting the pace watches (inbox and digest).</summary>
    [Fact]
    public void Probe_one_nba_season()
    {
        if (Environment.GetEnvironmentVariable("HW_RUN251_PROBE") != "1") return;
        var (league, _) = RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var gsw = league.Teams.First(t => t.Abbreviation == "GSW");
        var s = GameSession.NewGame(31, gsw.Id, null);
        var end = new DateOnly(2027, 4, 20);
        while (s.Today < end && s.Employed && s.Phase != SessionPhase.Offseason) s.AdvanceDay();
        foreach (var m in s.Inbox.Where(m => m.Title.Contains("Record watch") || m.Body.Contains("Record watch") || m.Title.StartsWith("NBA record")).OrderBy(m => m.Date))
            _out.WriteLine($"{m.Date}  {m.Title}\n      {m.Body.Replace("\n", " ")[..Math.Min(400, m.Body.Length)]}");
        _out.WriteLine($"watched: {string.Join(", ", s.League.Records.Watched)}; today {s.Today}, phase {s.Phase}, marks {s.League.Records.RealMarks.Count}");
        foreach (var x in s.Stats.Values.OrderByDescending(x => x.ThreePM).Take(3)) _out.WriteLine($"3PM {x.ThreePM} in {x.Games}; pts {x.Points}");
    }
}
