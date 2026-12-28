using Hardwood.Core.International;
using Hardwood.Core.Jobs;
using Hardwood.Desktop.ViewModels;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 332 (polish): H383, the national pages show the twelve the next window can call on (NBA clubs keep their players, K42)
/// and say who is kept; a saved plan the day's twelve can't use is reported. H384, the window's inbox story names only players
/// who went, says who stayed with you, and no longer claims club players stayed home.
/// </summary>
public class Run332PolishTests
{
    private readonly ITestOutputHelper _out;
    public Run332PolishTests(ITestOutputHelper output) => _out = output;

    /// <summary>San Antonio (2026) with France's job taken on Oct 16: Wembanyama is in France's full twelve.</summary>
    private static GameSession SpursWithFrance()
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var s = GameSession.NewGame(2026, league.Teams.First(t => t.Abbreviation == "SAS").Id, null);
        while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
        var job = s.NationalJobState;
        job.Offers.Clear();
        job.Offers.Add(new NationalOffer("FRA", "France", 1, s.Today, s.Today.AddDays(14)));
        Assert.True(s.AcceptNationalOffer("FRA"));
        return s;
    }

    [Fact]
    public void The_national_pages_show_the_windows_twelve_and_the_story_names_only_who_went()
    {
        var s = SpursWithFrance();
        var wemby = s.HumanTeam.Roster.First(p => p.Name.Contains("Wembanyama"));

        // H383: a window is next, so the side is the window's twelve: no NBA player, and Wembanyama among those kept.
        Assert.True(s.NationalWindowAhead);
        var full = s.MyNation!;
        Assert.Contains(full.Squad, x => x.Player == wemby);
        var now = s.MyNationNow!;
        var side = s.NationalSide!;
        Assert.Equal(now.Squad.Select(x => x.Player.Id).OrderBy(i => i), side.Roster.Select(p => p.Id).OrderBy(i => i));
        Assert.Equal(NationalTeams.SquadSize, side.Roster.Count);
        Assert.DoesNotContain(side.Roster, p => p == wemby);
        Assert.Contains(s.MyNationHeld, x => x.Player == wemby);
        Assert.All(s.MyNationHeld, x => Assert.True(NationalTeams.HeldForWindows(s, x.Club)));
        _out.WriteLine($"FRA window twelve: {string.Join(", ", side.Roster.Select(p => p.LastName))}; kept: {string.Join(", ", s.MyNationHeld.Select(x => x.Player.LastName))}");

        // A plan built on a player who won't come (as one saved before this fix could be) is reported.
        var others = side.Roster.Take(4).Select(p => p.Id).ToList();
        side.DepthChart = new DepthChart { Starters = others.Prepend(wemby.Id).ToList(), MinutesTargets = side.Roster.ToDictionary(p => p.Id, _ => 20.0) };
        side.CaptainIds.Clear();
        side.CaptainIds.Add(wemby.Id);
        Assert.Contains(wemby.Id, s.NationalSetupNow!.Depth!.Starters);

        // H384: play through the November window.
        var end = new DateOnly(2026, 12, 4);
        // Run 380: after D83 A's engine change he takes a knock in a Spurs game the week of the window, and a man hurt on the
        // story's day isn't in France's squad, so the story can't name him; keep him fit (the story is what's tested).
        while (s.Today < end) { s.AdvanceDay(); wemby.Injury = null; }
        var story = s.Inbox.First(m => m.Title.StartsWith("FIBA window: qualifiers")).Body;
        _out.WriteLine(story);
        Assert.DoesNotContain("with Victor Wembanyama", story);
        // Run 427 (D90): knocks last longer, so on the story's day the USA's twelve holds Stephon Castle too, named first.
        var stayed = story.Split('\n').Single(l => l.StartsWith("Stayed with you: "));
        Assert.Contains("Victor Wembanyama (France)", stayed);
        Assert.Contains("NBA clubs keep their players through the windows, unless a nation is short of twelve.", story);
        Assert.DoesNotContain("Club players stay with their clubs", story);

        var games = s.Inbox.Where(m => m.Title.StartsWith("France beat") || m.Title.StartsWith("France lost")).ToList();
        Assert.NotEmpty(games);
        foreach (var g in games) _out.WriteLine($"{g.Title}: {g.Body}");
        // Run 445 (K53): with the rosters abroad moved, another of the plan's starters can be missing on a game day too, so the
        // note may name both; Wembanyama is named first (he was put first).
        Assert.Contains(games, g => g.Body.Contains("Your rotation wasn't used: Victor Wembanyama"));
        // H906 (run 564): the captain left out is named, once.
        Assert.Single(games, g => g.Body.Contains("Victor Wembanyama is a captain but isn't in the twelve"));
    }

    [Fact]
    public void Out_of_a_window_season_the_side_is_the_full_twelve()
    {
        // A college coach's nation (Virginia Tech, as run 325) in the summer hold or with no window ahead keeps the full twelve;
        // with a window ahead and no NBA player in the twelve, the two are the same and no one is kept.
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var me = world.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech"));
        var s = GameSession.NewGame(31, me.Id, null);
        Assert.Null(s.MyNationNow);
        Assert.Empty(s.MyNationHeld);
        while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
        Assert.True(s.AcceptNationalOffer(s.NationalJobState.Offers[0].Code));
        var full = s.MyNation!;
        var now = s.MyNationNow!;
        bool anyNba = full.Squad.Any(x => NationalTeams.HeldForWindows(s, x.Club));
        _out.WriteLine($"{full.Name}: NBA players in the full twelve: {anyNba}; kept: {s.MyNationHeld.Count}");
        if (!anyNba)
        {
            Assert.Empty(s.MyNationHeld);
            Assert.Equal(full.Squad.Select(x => x.Player.Id).OrderBy(i => i), now.Squad.Select(x => x.Player.Id).OrderBy(i => i));
        }
        Assert.Equal(now.Squad.Select(x => x.Player.Id).OrderBy(i => i), s.NationalSide!.Roster.Select(p => p.Id).OrderBy(i => i));
    }

    [Fact]
    public void H342_H381_the_confidence_chart_reaches_today_and_its_axis_fits_the_line()
    {
        var job = new JobState { Confidence = 21 };
        job.History.Add(new ConfidencePoint(new DateOnly(2026, 10, 27), 62));
        job.History.Add(new ConfidencePoint(new DateOnly(2027, 4, 12), 43));
        // May 9: four weeks past the last weekly review, today's number closes the line and the caption dates it.
        var (values, caption) = BoardViewModel.TrendFor(job, new DateOnly(2027, 5, 9));
        Assert.Equal(new[] { 62.0, 43.0, 21.0 }, values);
        Assert.Equal("Weekly, Oct 27, 2026 to Apr 12, 2027; the last point is today's 21 (May 9).", caption);
        // Even when today's number equals the last review's, the line reaches today.
        job.Confidence = 43;
        (values, caption) = BoardViewModel.TrendFor(job, new DateOnly(2027, 5, 9));
        Assert.Equal(new[] { 62.0, 43.0, 43.0 }, values);
        Assert.EndsWith("today's 43 (May 9).", caption);
        // Within the week: as before.
        (values, _) = BoardViewModel.TrendFor(job, new DateOnly(2027, 4, 15));
        Assert.Equal(new[] { 62.0, 43.0 }, values);

        Assert.Equal((11.0, 72.0), BoardViewModel.AxisFor(new[] { 62.0, 43.0, 21.0 }));
        Assert.Equal((45.0, 75.0), BoardViewModel.AxisFor(new[] { 60.0, 60.0 }));   // a flat line still gets 30 points
        Assert.Equal((0.0, 30.0), BoardViewModel.AxisFor(new[] { 3.0, 5.0 }));
        Assert.Equal((70.0, 100.0), BoardViewModel.AxisFor(new[] { 98.0, 99.0 }));
        Assert.Equal((0.0, 100.0), BoardViewModel.AxisFor(Array.Empty<double>()));
    }
}
