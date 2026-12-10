using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 386, bug batch 10 (Danny's Dec 9 order): H339 (the sporting director signs at the rotation's level), H341
/// (the season asks you to release when the draft took you over the maximum; a probe that no computer club starts a season over it),
/// H390 (negative money reads "-$40K") and H395 (a record set in overtime says so).</summary>
public class Run386BugBatchTests
{
    private readonly ITestOutputHelper _out;
    public Run386BugBatchTests(ITestOutputHelper output) => _out = output;

    private static int ClubIn(string key, ulong seed, int index = 3)
    {
        var league = new WorldGenerator(new Rng(seed)).Generate("North American Basketball League", 2026, new DateOnly(2026, 10, 1));
        var world = GameWorld.Generate(league, seed, GameSession.DefaultFullSim, new DateOnly(2026, 10, 1));
        return world[key].Clubs[index].Id;
    }

    private static void ToFreeAgency(GameSession s)
    {
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && guard++ < 700) s.AdvanceDay();
        Assert.Equal(SessionPhase.Offseason, s.Phase);
        guard = 0;
        while (s.Offseason!.Phase != OffseasonPhase.FreeAgency && s.Phase == SessionPhase.Offseason && guard++ < 40) s.AdvanceOffseason();
        Assert.Equal(OffseasonPhase.FreeAgency, s.Offseason.Phase);
    }

    [Fact]
    public void H390_negative_money_reads_minus_dollars()
    {
        Assert.Equal("-$40K", Budgets.Money(-40_000));
        Assert.Equal("-$5.0M", Budgets.Money(-5_000_000));
        Assert.Equal("-$120M", Budgets.Money(-120_000_000));
        Assert.Equal("$40K", Budgets.Money(40_000));
        Assert.Equal("$0.0M", Budgets.Money(0));
        Assert.Equal("$12.5M", Budgets.Money(12_500_000));
    }

    [Fact]
    public void H395_a_team_record_in_overtime_says_so()
    {
        Assert.Equal("in overtime", RealRecordChase.OvertimeWords(1));
        Assert.Equal("in triple overtime", RealRecordChase.OvertimeWords(3));
        Assert.Equal("in 4 overtimes", RealRecordChase.OvertimeWords(4));
        var book = new RecordBook();
        book.RealMarks["game-team-pts"] = new RealMark { Value = 186, Holder = "Detroit Pistons", When = "1983" };
        var team = new Team { Id = 1, City = "Milwaukee", Name = "Bucks", Abbreviation = "MIL", Division = "Central" };
        var n = RealRecordChase.CheckTeam(book, team, "PHX", 195, 188, new DateOnly(2027, 1, 5), overtimes: 4);
        Assert.NotNull(n);
        _out.WriteLine(n!.Title + " | " + n.Body);
        Assert.Contains("in 4 overtimes", n.Title);
        Assert.Contains("195-188, in 4 overtimes", n.Body);
        var plain = RealRecordChase.CheckTeam(book, team, "PHX", 200, 150, new DateOnly(2027, 1, 6));
        Assert.DoesNotContain("overtime", plain!.Title);
    }

    /// <summary>H341: a pyramid club over the maximum is asked to release before the season starts, delegated or not.</summary>
    [Fact]
    public void H341_over_the_maximum_holds_the_season_with_a_release_line()
    {
        var s = GameSession.NewGame(9, ClubIn(UsaPyramid.Tier2, 9), null);
        s.Job.Current!.TargetWins = 0;
        ToFreeAgency(s);
        var waiting = s.MyExpiring.ToHashSet();
        foreach (var p in s.League.FreeAgents.OrderByDescending(p => p.CurrentAbility).Take(40).ToList())
        {
            if (s.HumanTeam.Roster.Count(x => !waiting.Contains(x)) >= s.NextSeasonRosterMax + 2) break;
            s.League.FreeAgents.Remove(p); p.TeamId = s.HumanTeam.Id; p.Contract = new Contract { Years = 2, Salary = 100_000, StartSeason = s.League.Season + 1 };
            s.HumanTeam.Roster.Add(p);
        }
        Assert.Equal(2, s.OverRosterMax);
        var hold = s.SeasonStartHold();
        _out.WriteLine(hold);
        Assert.NotNull(hold);
        Assert.Contains("2 over the maximum of " + GameWorld.RosterMaximum, hold);
        Assert.Contains("Release 2 on the Your roster tab", hold);
        s.Delegated.Signings = true;
        Assert.NotNull(s.SeasonStartHold());   // releasing is yours whoever signs
        s.PostSeasonStartHold(hold!);
        Assert.Contains(s.Inbox, m => m.Title == "Release 2 before the season");
        var cut = s.HumanTeam.Roster.Where(p => !waiting.Contains(p)).OrderBy(p => p.CurrentAbility).Take(2).ToList();
        foreach (var p in cut) { s.HumanTeam.Roster.Remove(p); p.TeamId = null; p.Contract = null; s.League.FreeAgents.Add(p); }
        Assert.Equal(0, s.OverRosterMax);
        Assert.Null(s.SeasonStartHold());
    }

    /// <summary>H341, computer clubs (a guard, no code change: none was found over the maximum): no club anywhere starts the season over it.</summary>
    [Fact]
    public void H341_no_club_starts_a_season_over_the_maximum()
    {
        var s = GameSession.NewGame(77, ClubIn(UsaPyramid.Tier3, 77), null);
        s.Job.Current!.TargetWins = 0;
        ToFreeAgency(s);
        int guard = 0;
        while (s.Phase == SessionPhase.Offseason && guard++ < 20) s.AdvanceOffseason();
        var over = s.World.Clubs.Where(t => t.Roster.Count > GameWorld.RosterMaximum).ToList();
        foreach (var t in over) _out.WriteLine($"{t.FullName}: {t.Roster.Count}");
        Assert.Empty(over);
    }

    /// <summary>H339: delegated end-of-summer signings at a tier-3 club come at the rotation's level, not the twelfth man's.</summary>
    [Fact]
    public void H339_the_sporting_director_signs_at_the_rotations_level()
    {
        var s = GameSession.NewGame(9, ClubIn(UsaPyramid.Tier3, 9), null);
        s.Job.Current!.TargetWins = 0;
        ToFreeAgency(s);
        s.Delegated.Signings = true;
        // Sam's case: nine left (his expiring players gone), the best of them kept.
        var waiting = s.MyExpiring.ToHashSet();
        foreach (var p in s.HumanTeam.Roster.Where(p => !waiting.Contains(p)).OrderByDescending(p => p.CurrentAbility).Skip(9).ToList())
        {
            s.HumanTeam.Roster.Remove(p); p.TeamId = null; p.Contract = null; s.League.FreeAgents.Add(p);
        }
        var kept = s.HumanTeam.Roster.Where(p => !waiting.Contains(p)).OrderByDescending(p => p.CurrentAbility).ToList();
        var before = kept.Select(p => p.Id).ToHashSet();
        int eighth = kept[GameWorld.DirectorSlot].CurrentAbility;
        var league = s.World.Competitions.First(c => c.Clubs.Contains(s.HumanTeam));
        double leagueTop8 = league.Clubs.Where(t => t != s.HumanTeam).Average(t => t.Roster.OrderByDescending(p => p.CurrentAbility).Take(8).Average(p => p.CurrentAbility));
        int guard = 0;
        while (s.Phase == SessionPhase.Offseason && guard++ < 20) s.AdvanceOffseason();
        var joined = s.HumanTeam.Roster.Where(p => !before.Contains(p.Id)).ToList();
        foreach (var p in joined) _out.WriteLine($"joined {p.Name} CA {p.CurrentAbility} {Budgets.Money(p.Contract!.Salary)} x{p.Contract.Years}");
        _out.WriteLine($"kept: {string.Join(", ", kept.Select(p => p.CurrentAbility))}; the eighth man {eighth}; league top-8 average {leagueTop8:F1}");
        Assert.True(s.HumanTeam.Roster.Count >= GameWorld.RosterMinimum);
        var director = joined.Where(p => p.Contract!.Years > 1 || p.Contract.Salary > s.League.Finance.MinSalary).ToList();
        Assert.NotEmpty(joined);
        double avg = joined.Average(p => p.CurrentAbility);
        Assert.True(avg >= eighth - 12, $"the director's signings average CA {avg:F1}, the kept eighth man {eighth}");
        var msg = s.Inbox.FirstOrDefault(m => m.Title.Contains("your sporting director's summer signings"));
        Assert.NotNull(msg);
        Assert.Contains("at the level of your rotation", msg!.Body);
    }
}
