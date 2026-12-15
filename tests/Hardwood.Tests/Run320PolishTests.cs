using Hardwood.Core.Guide;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 320, the polish run. H366 (panel: Sam): a lower-tier coach's Welcome and "About this world" told the NBA's story as
/// his own ("the rosters, contracts and history are real; the league isn't quite: 32 clubs …"); they now lead with his own
/// league's format and say its clubs and players are made up. H296: abroad, the Welcome no longer names the NBA champions or
/// calls the rosters real. H369: the assistant's first-steps card no longer sends a coach looking for trades in a league
/// without them.
/// </summary>
public class Run320PolishTests
{
    private readonly ITestOutputHelper _out;
    public Run320PolishTests(ITestOutputHelper output) => _out = output;

    private static int Words(string s) => s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

    private static GameSession Career(ulong seed, Func<Hardwood.Core.Model.League, GameWorld, int> pick)
    {
        var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
        return GameSession.NewGame(seed, pick(league, world), null);
    }

    [Theory]
    [InlineData(UsaPyramid.Tier2, 9)]
    [InlineData(UsaPyramid.Tier3, 31)]
    [InlineData(UsaPyramid.Tier5, 2026)]
    public void H366_a_lower_tier_coach_reads_his_own_league_first(string tier, ulong seed)
    {
        var s = Career(seed, (l, w) => w.Competitions.First(c => c.Key == tier).Clubs[0].Id);
        int level = UsaPyramid.Level(tier);
        Assert.Equal(level, s.MyLevel);
        var welcome = s.Inbox.First(m => m.Title == "Welcome to the job").Body;
        var about = s.Inbox.First(m => m.Title == "About this world").Body;
        _out.WriteLine(welcome); _out.WriteLine("----"); _out.WriteLine(about);

        Assert.DoesNotContain("The rosters, contracts and history are real", welcome);
        Assert.DoesNotContain("the league isn't quite", welcome);
        Assert.Contains($"The {s.HumanLeagueName} is tier {level} of 5", welcome);
        Assert.Contains(tier == UsaPyramid.Tier2   // H593 (run 444): the G League's clubs are the real ones
            ? $"Its clubs are the real {s.HumanLeagueName}'s; the players are made up, and the NBA above it is the real one."
            : "Its clubs and players are made up; the NBA above it is the real one.", welcome);
        Assert.True(Words(welcome) < 120, $"{Words(welcome)} words");   // K45's limit

        Assert.StartsWith($"How the {s.HumanLeagueName} works:", about);
        Assert.Contains($"• Tier {level} of 5: 32 clubs", about);
        Assert.Contains("How the NBA above you differs from the real one:", about);
        Assert.Contains("The NBA's rosters are the real ones", about);
        Assert.DoesNotContain("How this NBA differs", about);
        if (level == 5) { Assert.Contains("Down: nobody; this is the bottom tier.", about); Assert.DoesNotContain("relegation places", about); }
        else Assert.Contains("Down: the last club in each division drops to", about);
        if (level == 2) Assert.Contains("promotion playoff", about);

        // The claim is true on day one: the league's players are made up.
        var club = s.HumanLeague!;
        int real = club.Clubs.SelectMany(t => t.Roster).Count(p => Hardwood.Core.RealWorld.RealNames.IsReal(p.Name));
        int all = club.Clubs.Sum(t => t.Roster.Count);
        _out.WriteLine($"{real} of {all} players with a real name");
        Assert.True(real <= all / 50, $"{real} of {all} real names");
    }

    [Fact]
    public void H366_the_NBA_and_college_welcomes_are_unchanged_and_abroad_drops_the_NBA_story()
    {
        var nba = Career(2026, (l, w) => l.Teams.First(t => t.Abbreviation == "SAS").Id);
        Assert.Empty(nba.MyLeagueFormat());
        var welcome = nba.Inbox.First(m => m.Title == "Welcome to the job").Body;
        Assert.Contains("The rosters, contracts and history are real; the league isn't quite: 32 clubs, relegation and no trades.", welcome);
        Assert.StartsWith("How this NBA differs from the real one:", nba.Inbox.First(m => m.Title == "About this world").Body);

        var abroad = Career(31, (l, w) => w.Competitions.SelectMany(c => c.Clubs).First(t => t.FullName.Contains("Real Madrid")).Id);
        Assert.Empty(abroad.MyLeagueFormat());
        var aw = abroad.Inbox.First(m => m.Title == "Welcome to the job").Body;
        _out.WriteLine(aw);
        Assert.DoesNotContain("NBA champions", aw);
        Assert.DoesNotContain("rosters, contracts and history are real", aw);
        Assert.Contains("'s players are made up", aw);

        var college = Career(2026, (l, w) => w.College!.Programs.First().Id);
        Assert.Empty(college.MyLeagueFormat());
        Assert.Null(college.MyLeagueFormatShort());
    }

    [Fact]
    public void H369_no_trades_in_the_assistants_first_steps_where_there_are_none()
    {
        var s = Career(31, (l, w) => l.Teams.First(t => t.Abbreviation == "SAS").Id);
        Assert.False(Assistant.TradesOpen(s));   // the real-world NBA is an open market (#80)
        var advice = Assistant.Advise(s, "Transactions", GuideLevel.Auto, new GuideProgress());
        var card = Assert.Single(advice.Tasks, t => t.Key == "visit-Transactions");
        _out.WriteLine(card.Detail); _out.WriteLine(advice.PageTip);
        Assert.DoesNotContain("and trades", card.Detail);
        Assert.Contains("no trades", card.Detail);
        Assert.DoesNotContain("propose trades", advice.PageTip);
    }
}
