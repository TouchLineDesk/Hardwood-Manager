using Hardwood.Core.International;
using Hardwood.Core.Season;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>N3a (run 326, `claude/national-team-manager-plan.md`): a summer tournament your nation plays is played day by day.
/// The summer holds after free agency; each Continue moves the calendar to your next game and plays it with your national
/// setup on its own seed; the tournament is still played whole at the jump from its own stream, with your results in place.</summary>
public class Run326SummerTournamentTests
{
    private readonly ITestOutputHelper _out;
    public Run326SummerTournamentTests(ITestOutputHelper output) => _out = output;

    private static GameSession NewCareer(string? save = null)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var me = world.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech"));
        var s = GameSession.NewGame(31, me.Id, save);
        while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
        Assert.True(s.AcceptNationalOffer(s.NationalJobState.Offers[0].Code));
        return s;
    }

    private static CoachedGame Fake(NationalFixture f, int home, int away) =>
        new(f.Key, f.Group, f.Home, f.Away, home, away, f.Day, Live: false) { Lines = new List<CoachedLine>() };

    [Fact]
    public void A_replay_with_your_results_moves_no_other_game()
    {
        var s = NewCareer();
        var plain = WorldCup.Play(s, 2027)!;
        Assert.Equal(plain.Games, WorldCup.Play(s, 2027)!.Games); // a replay is exact
        string code = plain.Teams[5].Code;
        // No results of yours yet and no stop: exactly the tournament as before.
        Assert.Equal(plain.Games, WorldCup.Play(s, 2027, null, new CoachedPlay { Code = code, Key = "WC2027" })!.Games);

        // The replay stops at your first game, with both sides.
        var stop = new CoachedPlay { Code = code, Key = "WC2027", StopAtNext = true };
        Assert.Throws<CoachedPlay.Stop>(() => WorldCup.Play(s, 2027, null, stop));
        var f = stop.Next!;
        var first = plain.Games.First(g => g.Home == code || g.Away == code);
        Assert.Equal((first.Round, first.Home, first.Away), (f.Group, f.Home, f.Away));
        Assert.Equal(first.Day, f.Day.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(f.Home, stop.NextHome!.Abbreviation);
        Assert.Equal(f.Away, stop.NextAway!.Abbreviation);
        Assert.Equal("World Cup 2027", stop.Title);

        // Your result, the opposite of the engine's: only that pairing changes in the group stage, and what the man-by-man minutes
        // of it carry into: this made-up result has none, so your opponent's men are fresher in their own later games (S3 part 3).
        bool homeWon = first.HomePts > first.AwayPts;
        string opponent = f.Home == code ? f.Away : f.Home;
        int others = 0;
        var mine = Fake(f, homeWon ? 60 : 99, homeWon ? 99 : 60);
        var played = WorldCup.Play(s, 2027, null, new CoachedPlay { Code = code, Key = "WC2027", Games = new[] { mine } })!;
        var groups = played.Games.Where(g => g.Round.StartsWith("Group ")).ToList();
        Assert.Equal(plain.Games.Count(g => g.Round.StartsWith("Group ")), groups.Count);
        foreach (var (a, b) in plain.Games.Where(g => g.Round.StartsWith("Group ")).Zip(groups))
        {
            Assert.Equal((a.Round, a.Home, a.Away), (b.Round, b.Home, b.Away));
            if (a.Home == f.Home && a.Away == f.Away) Assert.Equal((mine.HomePts, mine.AwayPts), (b.HomePts, b.AwayPts));
            else if (a.Home != code && a.Away != code && a.Home != opponent && a.Away != opponent) { Assert.Equal(a, b); others++; }
        }
        Assert.Equal(48 - 5, others); // all 48 but your three games and your opponent's other two

        // With that result kept, the next stop is your second game.
        var stop2 = new CoachedPlay { Code = code, Key = "WC2027", Games = new[] { mine }, StopAtNext = true };
        Assert.Throws<CoachedPlay.Stop>(() => WorldCup.Play(s, 2027, null, stop2));
        Assert.True(stop2.Next!.Day > f.Day);
    }

    [Fact]
    public void The_olympics_and_the_continentals_replay_the_same_way()
    {
        var s = NewCareer();
        var olympics = Olympics.Play(s, 2028)!.Olympics;
        string code = olympics.Teams[4].Code;
        Assert.Equal(olympics.Games, Olympics.Play(s, 2028, null, new CoachedPlay { Code = code, Key = "OLY2028" })!.Olympics.Games);
        var stop = new CoachedPlay { Code = code, Key = "OLY2028", StopAtNext = true };
        Assert.Throws<CoachedPlay.Stop>(() => Olympics.Play(s, 2028, null, stop));
        var first = olympics.Games.First(g => g.Home == code || g.Away == code);
        Assert.Equal((first.Round, first.Home, first.Away), (stop.Next!.Group, stop.Next.Home, stop.Next.Away));
        Assert.Equal("Olympics 2028", stop.Title);

        var conts = Continentals.Play(s, 2029);
        var euro = conts.First(c => c.Short.StartsWith("EuroBasket"));
        string eu = euro.Teams[2].Code;
        Assert.Equal(conts.SelectMany(c => c.Games), Continentals.Play(s, 2029, null, null, new CoachedPlay { Code = eu, Key = "CONT2029" }).SelectMany(c => c.Games));
        var stop2 = new CoachedPlay { Code = eu, Key = "CONT2029", StopAtNext = true };
        Assert.Throws<CoachedPlay.Stop>(() => Continentals.Play(s, 2029, null, null, stop2));
        Assert.StartsWith("EuroBasket", stop2.Title);
        Assert.Contains(eu, new[] { stop2.Next!.Home, stop2.Next.Away });
    }

    [Fact]
    public void Your_world_cup_is_walked_day_by_day_and_kept_through_a_reload()
    {
        var dir = Path.Combine(Path.GetTempPath(), "hw-run326-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "career.hwsave");
            var s = NewCareer(path);
            int guard = 0;
            while (s.Phase != SessionPhase.Offseason && guard++ < 400) s.AdvanceDay();
            while (s.Offseason!.Phase != OffseasonPhase.FreeAgency && guard++ < 1200) s.AdvanceOffseason();
            Assert.Equal(OffseasonPhase.FreeAgency, s.Offseason.Phase);
            var summer = s.Today;
            string leagueBefore = s.HumanLeagueName;

            // Coach a nation in the 2027 field (the job's first offer may not be in it).
            var field = WorldCup.Play(s, 2027)!;
            var nation = field.Teams[3];
            var job = s.NationalJobState;
            job.Code = nation.Code; job.Name = nation.Name; job.Picks.Clear(); job.Setup = null; job.Games.Clear();
            // Run 445 (K53): the rosters abroad move the senior strengths that set the U19 World Cup's field, so this nation can
            // be in 2027's youth event too; count its youth twelve as named (YouthPipelineTests covers that call-up).
            foreach (var ev in YouthCups.EventsIn(2027)) (job.EventTwelves ??= new())[YouthCups.KeyOf(ev)] = new();

            s.AdvanceOffseason(); // the summer's business ends; the World Cup opens
            Assert.Equal(SessionPhase.Offseason, s.Phase);
            Assert.Equal(OffseasonPhase.Complete, s.Offseason!.Phase);
            Assert.True(s.InSummerTournament);
            Assert.Equal(summer, s.Today);
            var open = s.Inbox[0];
            _out.WriteLine($"{open.Date}: {open.Title}\n  {open.Body}");
            Assert.Equal($"{nation.Name} at the World Cup 2027", open.Title);
            // Review (run 326): the summer's "before" is saved (the clubs have moved by now), and so is what the top bar reads.
            Assert.Equal(leagueBefore, job.SummerLeagueBefore);
            Assert.Equal("World Cup 2027", s.SummerTournamentTitle);
            Assert.NotNull(s.SummerNextGameDay);

            var days = new List<DateOnly>();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            string? copy = null;
            GameSession? back = null;
            while (s.Phase == SessionPhase.Offseason && guard++ < 1300)
            {
                int had = job.Games.Count;
                s.AdvanceOffseason();
                if (s.Phase != SessionPhase.Offseason) break;
                Assert.Equal(had + 1, job.Games.Count);
                var g = job.Games[^1];
                Assert.Equal(g.Day, s.Today); // the calendar is on the game's day
                Assert.Equal(g.Day, s.Inbox[0].Date);
                Assert.NotNull(g.Lines);
                Assert.NotEmpty(g.Lines!);
                days.Add(g.Day);
                _out.WriteLine($"{s.Inbox[0].Date}: {s.Inbox[0].Title}\n  {s.Inbox[0].Body}");
                if (job.Games.Count == 2)
                {
                    // Freeze a copy mid-tournament; it carries on from disk exactly as this session does in memory.
                    SqliteConnection.ClearAllPools();
                    copy = Path.Combine(dir, "mid.hwsave");
                    File.Copy(path, copy);
                    back = GameSession.Load(copy);
                    Assert.True(back.InSummerTournament);
                    Assert.Equal(leagueBefore, back.NationalJobState.SummerLeagueBefore);
                    Assert.Equal(s.SummerTournamentTitle, back.SummerTournamentTitle);
                    Assert.Equal(s.SummerNextGameDay, back.SummerNextGameDay);
                    Assert.Equal(s.Today, back.Today);
                    Assert.Equal(job.Games.Select(g => g with { Lines = null }), back.NationalJobState.Games.Select(g => g with { Lines = null }));
                    Assert.Equal(job.Games.SelectMany(g => g.Lines!), back.NationalJobState.Games.SelectMany(g => g.Lines!));
                }
            }
            _out.WriteLine($"{days.Count} games in {clock.Elapsed.TotalSeconds:0.0} s (with the jump and one reload)");
            Assert.True(days.Count >= 3, $"{days.Count} games");
            Assert.Equal(days.OrderBy(d => d), days);
            Assert.True(days[0].Month >= 8 && days[0].Year == 2027);

            // The jump: the season starts from the summer's own day, the tournament whole with your results in it.
            Assert.False(s.InSummerTournament);
            Assert.Null(job.SummerLeagueBefore);
            Assert.Null(job.SummerTitle);
            Assert.DoesNotContain(s.NationalJobState.Games, g => g.Key == "WC2027");
            Assert.Equal(s.CareerYearStart(), s.Today);
            var cup = Assert.Single(s.World.International.WorldCups);
            var mine = cup.Games.Where(g => g.Home == nation.Code || g.Away == nation.Code).ToList();
            Assert.Equal(days.Count, mine.Count);
            Assert.Equal(days.Select(d => d.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)), mine.Select(g => g.Day));
            Assert.Contains(s.Inbox, m => m.Title.StartsWith("World Cup 2027:"));

            Assert.NotNull(back);
            guard = 0;
            while (back!.Phase == SessionPhase.Offseason && guard++ < 50) back.AdvanceOffseason();
            var cup2 = Assert.Single(back.World.International.WorldCups);
            Assert.Equal(cup.Games, cup2.Games);
            Assert.Equal(cup.Gold, cup2.Gold);
            Assert.Equal(cup.TopScorers, cup2.TopScorers);
            Assert.Equal(s.Today, back.Today);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}
