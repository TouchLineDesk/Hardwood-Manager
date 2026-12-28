using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Career ties, step 2 (`docs/career-ties-plan.md`): stories and labels only. "Played for you" comes from your coaching book
/// and the player's college years; the homecoming and "coming home" stories come from his home and where a club plays, and
/// each is told once. Nothing here changes a result.
/// </summary>
public class CareerTiesStoriesTests
{
    private readonly ITestOutputHelper _out;
    public CareerTiesStoriesTests(ITestOutputHelper output) => _out = output;

    private static CoachBook Book(int programId, params int[] years) =>
        new() { Seasons = years.Select(y => new CoachSeason { Year = y, ProgramId = programId, Program = "Duke" }).ToList() };

    [Fact]
    public void Played_for_you_needs_a_season_of_yours_inside_his_years()
    {
        var book = Book(12, 2026, 2027, 2028, 2031);
        var r = new Roots("OH", "USA", "Duke Blue Devils", 12, 2027, 2031, true); // seasons 2027-28 to 2030-31
        var pf = CareerTies.PlayedForYou(r, book)!;
        Assert.Equal((2027, 2028, 2), (pf.First, pf.Last, pf.Seasons));
        Assert.Equal("Played for you at Duke Blue Devils, 2027-29", pf.Line);
        // Still there: every season of yours from his first.
        Assert.Equal(2031, CareerTies.PlayedForYou(r with { To = null }, book)!.Last);
        // Only the year he left on record (an older save): his last season is proven, nothing earlier.
        Assert.Null(CareerTies.PlayedForYou(r with { From = null }, book));
        Assert.Equal("2028-29", CareerTies.PlayedForYou(r with { From = null, To = 2029 }, book)!.Years);
        // No years at all, another program, or no college: no claim.
        Assert.Null(CareerTies.PlayedForYou(r with { From = null, To = null }, book));
        Assert.Null(CareerTies.PlayedForYou(r with { ProgramId = 13 }, book));
        Assert.Null(CareerTies.PlayedForYou(r with { College = null, ProgramId = null }, book));
        Assert.Null(CareerTies.PlayedForYou(r, new CoachBook()));
    }

    [Fact]
    public void A_home_is_a_state_or_a_country_and_never_a_guess()
    {
        var ohio = new Roots("OH", "USA", null, null, null, null, true);
        Assert.True(GameSession.IsHome(ohio, ("OH", "USA")));
        Assert.False(GameSession.IsHome(ohio, ("PA", "USA")));
        Assert.False(GameSession.IsHome(ohio, (null, "USA"))); // the club's state isn't known: no claim
        var spain = new Roots(null, "Spain", null, null, null, null, false);
        Assert.True(GameSession.IsHome(spain, (null, "Spain")));
        Assert.False(GameSession.IsHome(spain, (null, "Greece")));
        // A real American has no state on record: nowhere in the USA is named his home.
        var real = new Roots(null, "USA", null, null, null, null, false);
        Assert.False(GameSession.IsHome(real, ("MA", "USA")));
        Assert.False(GameSession.IsHome(real, (null, "USA")));
        // Clubs: a known city has its state; a made-up town has none.
        Assert.Equal("MA", CareerTies.StateOfClub(new Team { City = "Boston", Name = "Celtics", Abbreviation = "BOS", Division = "" }));
        Assert.Equal("CA", CareerTies.StateOfClub(new Team { City = "Golden State", Name = "Warriors", Abbreviation = "GSW", Division = "" }));
        Assert.Null(CareerTies.StateOfClub(new Team { City = "Riverbend", Name = "Otters", Abbreviation = "RIV", Division = "" }));
        Assert.Null(CollegeWorld.KnownHomeState(new Team { City = "Riverbend", Name = "Otters", Abbreviation = "RIV", Division = "" }));
        Assert.Equal("OH", CollegeWorld.KnownHomeState(new Team { City = "Northern Ohio", Name = "Owls", Abbreviation = "NOO", Division = "" }));
    }

    /// <summary>A Boston career: a made-up player from Massachusetts who signs is "coming home", once; a player from elsewhere
    /// isn't; one whose last club also played in Massachusetts isn't either.</summary>
    [Fact]
    public void Coming_home_is_told_once_and_only_when_it_is_true()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, null);
        Assert.Equal(("MA", "USA"), s.PlaceOf(s.HumanTeam));
        var pool = s.League.FreeAgents.Concat(s.World.Players).Where(p => !SecondCareers.IsReal(p)).DistinctBy(p => p.Id).ToList();
        var local = pool.First(p => s.RootsOf(p).State == "MA");
        var other = pool.First(p => s.RootsOf(p).State is { } st && st != "MA");
        var away = s.World.Clubs.First(t => s.PlaceOf(t).State is { } st && st != "MA");
        int before = s.Inbox.Count;
        s.TieStoriesOnSigning(other, s.HumanTeam, away);
        Assert.Equal(before, s.Inbox.Count);
        s.TieStoriesOnSigning(local, s.HumanTeam, s.HumanTeam); // his last club played in Massachusetts too: not "coming home"
        Assert.Equal(before, s.Inbox.Count);
        // A free agent with no last club on record: no claim either way (review of PR #476).
        var unknown = pool.First(p => p != local && s.RootsOf(p).State == "MA" && !s.LastClubs().ContainsKey(p.Id) && !s.World.LeftClub.Any(x => x.player.Id == p.Id));
        s.TieStoriesOnSigning(unknown, s.HumanTeam, null);
        Assert.Equal(before, s.Inbox.Count);
        s.TieStoriesOnSigning(local, s.HumanTeam, away);
        Assert.Equal(before + 1, s.Inbox.Count);
        Assert.Equal($"Coming home: {local.Name}", s.Inbox[0].Title);
        Assert.Contains("grew up in Massachusetts", s.Inbox[0].Body);
        s.TieStoriesOnSigning(local, s.HumanTeam, away);
        Assert.Equal(before + 1, s.Inbox.Count); // once
        Assert.Contains(s.StoriesOf(local.Id), st => st.Key == $"home-{s.HumanTeam.Id}");
        Assert.Null(s.PlayedForYou(local)); // a pro coach with no college book: no label
    }

    /// <summary>A real college career (seed 77, Appalachian State; run 570: George Mason's only homecoming on seed 9 was a night without a point) through its first season and graduation: every homecoming told
    /// is true (a player of yours, as a visitor, in his home state, which isn't your program's), and once the seniors have
    /// left they read "Played for you" while the players still on your roster don't. Seeded results don't move (stories only).</summary>
    [Fact]
    public void A_college_season_tells_true_homecomings_and_its_graduates_played_for_you()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(77, 2026, GameSession.DefaultFullSim);
        var me = world.College!.Programs.First(t => t.FullName.StartsWith("Appalachian State"));
        var dir = Path.Combine(Path.GetTempPath(), $"hw-ties2-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var s = GameSession.NewGame(77, me.Id, Path.Combine(dir, "career.hwsave"));
            s.Job.Current!.TargetWins = 0;
            var cw = s.World.College!;
            var seniors = s.HumanTeam.Roster.Where(p => cw.ClassYearOf(p, s.Today)?.Final == true).ToList();
            Assert.NotEmpty(seniors);
            Assert.All(s.HumanTeam.Roster, p => Assert.Null(s.PlayedForYou(p))); // on your roster now: no label
            var end = new DateOnly(2027, 7, 15);
            var own = s.PlaceOf(s.HumanTeam);
            int seen = 0;
            while (s.Today < end && s.Employed)
            {
                var day = s.Today;
                if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay();
                // Each homecoming is checked the day it is told, against that day's game.
                foreach (var h in cw.Stories.Told.Where(t => t.Key == "homecoming").Skip(seen).ToList())
                {
                    seen++;
                    Assert.Single(cw.Stories.Told, t => t.PlayerId == h.PlayerId && t.Key == "homecoming");
                    var g = s.MyGames().Single(x => x.Date == h.Date && x.Played && !x.Home && !x.Neutral);
                    var line = g.Result!.Away.Lines.Concat(g.Result.Home.Lines).Single(l => l.Player.Id == h.PlayerId);
                    Assert.True(line.Points >= GameSession.CollegeHomecomingMinPoints && line.Minutes >= GameSession.CollegeHomecomingMinMinutes);
                    var r = s.RootsOf(line.Player);
                    Assert.True(GameSession.IsHome(r, s.PlaceOf(g.Opponent)));
                    Assert.False(GameSession.IsHome(r, own));
                    Assert.Contains($"grew up in {r.Home}", h.Text);
                    Assert.Contains(s.Inbox, m => m.Title == h.Title);
                }
            }
            Assert.True(s.Employed);
            var home = cw.Stories.Told.Where(t => t.Key == "homecoming").ToList();
            _out.WriteLine($"{home.Count} homecomings: " + string.Join("; ", home.Select(h => h.Text)));
            Assert.NotEmpty(home);
            Assert.Contains(cw.MyCareer.Seasons, x => x.Year == 2026 && x.ProgramId == me.Id);
            var gone = seniors.Where(p => !s.HumanTeam.Roster.Contains(p)).ToList();
            Assert.NotEmpty(gone);
            foreach (var p in gone)
            {
                var pf = s.PlayedForYou(p);
                Assert.NotNull(pf);
                Assert.Equal($"Played for you at {me.FullName}, 2026-27", pf!.Line);
            }
            Assert.All(s.HumanTeam.Roster, p => Assert.Null(s.PlayedForYou(p)));
        }
        finally { SqliteConnection.ClearAllPools(); try { Directory.Delete(dir, true); } catch { } }
    }
}
