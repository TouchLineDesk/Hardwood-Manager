using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 339 (danny-world-rules-dec5 #7, relegation's rest): H343, a relegated club's owner asks for promotion or a top finish;
/// H405, the coach is told the day his lower-tier club's fate is settled; H392, the assistant names the Board's goal.
/// </summary>
public class Run339RelegationTests
{
    private readonly ITestOutputHelper _out;
    public Run339RelegationTests(ITestOutputHelper output) => _out = output;

    private static readonly Dictionary<int, PlayerSeasonStats> None = new();

    private static (League Nabl, GameWorld World) NewWorld(ulong seed = 3)
    {
        var nabl = new WorldGenerator(new Rng(seed)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        var world = GameWorld.Generate(nabl, seed, Array.Empty<string>(), new DateOnly(2026, 10, 1));
        Board.EnsureOwnersAndCoaches(nabl, seed);
        return (nabl, world);
    }

    /// <summary>A tier in the division format, as the session builds it for a pyramid club.</summary>
    private static LeagueContext Tier(GameWorld world, string key) =>
        new(world[key].Profile.Name, world[key].Clubs, 62, 16, false, null, -15, UsaPyramid.Level(key));

    [Fact]
    public void H343_a_relegated_club_is_asked_to_go_straight_back_up_or_finish_near_the_top()
    {
        var (_, world) = NewWorld();
        var ctx = Tier(world, UsaPyramid.Tier2);
        Assert.True(ctx.DivisionFormat);
        var clubs = world[UsaPyramid.Tier2].Clubs;
        foreach (var t in clubs) t.Owner ??= new Owner();
        var division = clubs.GroupBy(t => (t.Conference, t.Division)).First().OrderBy(t => Board.ProjectedRank(ctx, t)).ToList();
        var best = division[0];
        var other = division[^2];
        best.Owner.Ambition = 5; other.Owner.Ambition = 5;
        Expectations Previous(Team t) => new() { TeamId = t.Id, League = "nabl", Goal = SeasonGoal.Playoffs, TargetWins = 41 };

        // The division's strongest squad: promotion, through the promotion playoff in tier 2.
        var up = Board.NextExpectations(ctx, best, 2027, Previous(best), UsaPyramid.Tier2, 2, 1, tier2Playoff: true);
        _out.WriteLine($"{best.FullName}: {Board.GoalText(up, ctx)} ({up.TargetWins})");
        Assert.True(up.PromotionGoal);
        Assert.False(up.Survive);
        Assert.Equal(SeasonGoal.SecondRound, up.Goal);
        Assert.Equal($"win the {best.Division} division, then the promotion playoff, to go straight back up", Board.GoalText(up, ctx));
        Assert.InRange(up.TargetWins, (int)Math.Round(62 * Board.PromotionShare), (int)Math.Round(62 * 0.75));

        // A weaker squad with a modest owner: a top finish.
        var top = Board.NextExpectations(ctx, other, 2027, Previous(other), UsaPyramid.Tier2, 2, 1);
        _out.WriteLine($"{other.FullName}: {Board.GoalText(top, ctx)} ({top.TargetWins})");
        if (!top.Survive)   // projected last in its new division: staying up comes first (K7)
        {
            Assert.False(top.PromotionGoal);
            Assert.Equal(SeasonGoal.Playoffs, top.Goal);
            Assert.Equal($"finish in the {other.Division} division's top two and push for promotion", Board.GoalText(top, ctx));
            Assert.True(top.TargetWins >= (int)Math.Round(62 * Board.TopFinishShare));
        }
        // An ambitious owner wants promotion whatever the squad says.
        other.Owner.Ambition = 15;
        var ambitious = Board.NextExpectations(ctx, other, 2027, Previous(other), UsaPyramid.Tier2, 2, 1);
        Assert.True(ambitious.PromotionGoal || ambitious.Survive);
        // ...without the promotion-level target unless the squad projects first, and without the playoff words when tier 2 has none.
        if (!ambitious.Survive)
        {
            Assert.True(ambitious.TargetWins <= 31, $"target {ambitious.TargetWins}");
            Assert.Equal($"win the {other.Division} division and go straight back up", Board.GoalText(ambitious, ctx));
        }

        // Tier 3 goes up on the division alone; the wording has no playoff.
        var ctx3 = Tier(world, UsaPyramid.Tier3);
        var best3 = world[UsaPyramid.Tier3].Clubs.OrderBy(t => Board.ProjectedRank(ctx3, t)).First();
        best3.Owner ??= new Owner();
        var up3 = Board.NextExpectations(ctx3, best3, 2027, new Expectations { TeamId = best3.Id, League = UsaPyramid.Tier2, Goal = SeasonGoal.Playoffs }, UsaPyramid.Tier3, 3, 2);
        Assert.Equal($"win the {best3.Division} division and go straight back up", Board.GoalText(up3, ctx3));

        // A normal summer (no relegation) has no bounce-back words.
        var normal = Board.NextExpectations(ctx, best, 2027, new Expectations { TeamId = best.Id, League = UsaPyramid.Tier2, Goal = SeasonGoal.Playoffs, TargetWins = 35 }, UsaPyramid.Tier2, 2, 2);
        Assert.Null(normal.PromoteNote);
    }

    [Fact]
    public void H343_the_review_judges_a_bounce_back_season_on_going_up()
    {
        var (_, world) = NewWorld();
        var ctx = Tier(world, UsaPyramid.Tier3);
        var team = world[UsaPyramid.Tier3].Clubs[0];
        team.Owner ??= new Owner();
        Expectations Goal() => new() { Season = 2027, Goal = SeasonGoal.SecondRound, TargetWins = 38, TeamId = team.Id, League = UsaPyramid.Tier3,
            PromoteNote = $"win the {team.Division} division and go straight back up" };
        Assert.True(Board.Judge(Goal(), ctx, SeasonGoal.SecondRound, 45, 17, goingUp: true).Steps >= 1);
        Assert.Equal(-0.5, Board.Judge(Goal(), ctx, SeasonGoal.Playoffs, 40, 22).Steps);   // second in the division: a near miss
        Assert.True(Board.Judge(Goal(), ctx, SeasonGoal.Develop, 28, 34).Steps <= -1);

        var job = new JobState { Confidence = 60, Current = Goal() };
        var (_, body, _) = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.SecondRound, 45, 17, None, new DateOnly(2028, 5, 10), 2027, wonDivision: true, goingUp: true);
        _out.WriteLine(body);
        Assert.Contains($"Goal: win the {team.Division} division and go straight back up.", body);
        Assert.Contains("won your division and go up", body);
        Assert.True(job.Current!.Met);
    }

    [Fact]
    public void H392_one_goal_sentence_for_every_page()
    {
        var (nabl, world) = NewWorld();
        var ctx = Tier(world, UsaPyramid.Tier3);
        var survive = new Expectations { Survive = true, SurviveNote = "finish above last in the Atlantic division", Goal = SeasonGoal.Develop };
        Assert.Equal("stay up: finish above last in the Atlantic division", Board.GoalText(survive, ctx));
        Assert.Equal("make the playoffs", Board.GoalText(new Expectations { Goal = SeasonGoal.Playoffs }, LeagueContext.Nabl(nabl)));
        Assert.Equal("Stay up: finish above last in the Atlantic division", Board.Upper(Board.GoalText(survive, ctx)));
    }

    /// <summary>A division of four playing a double round robin on six days: A beats everyone, B beats C and D, C beats D.</summary>
    private static (List<Team> Div, DateOnly Day1) Script(WorldCompetition c)
    {
        var div = UsaPyramid.Divisions(c.Key, c.Clubs)[0].Teams.Take(4).ToList();
        var (a, b, cc, d) = (div[0], div[1], div[2], div[3]);
        var day1 = new DateOnly(2027, 3, 1);
        var rounds = new[] { new[] { (a, b), (cc, d) }, new[] { (a, cc), (b, d) }, new[] { (a, d), (b, cc) } };
        var fixtures = new List<Fixture>();
        for (int r = 0; r < 6; r++)
            foreach (var (w, l) in rounds[r % 3])
                fixtures.Add(new Fixture { Index = fixtures.Count, Date = day1.AddDays(r), HomeId = r < 3 ? w.Id : l.Id, AwayId = r < 3 ? l.Id : w.Id,
                    HomePts = r < 3 ? 90 : 80, AwayPts = r < 3 ? 80 : 90 });
        c.Season = new CompetitionSeason { Year = 2026, Participants = div.Select(t => t.Id).ToList(), Fixtures = fixtures };
        return (div, day1);
    }

    [Fact]
    public void H405_a_division_fate_is_settled_the_day_nobody_can_change_it()
    {
        var (_, world) = NewWorld();
        var c = world[UsaPyramid.Tier3];
        var (div, day1) = Script(c);
        // Before the season and with two rounds to go everything is open (A 4-0 could still be caught by B on share).
        Assert.All(div, t => Assert.Equal(UsaPyramid.Fate.Open, UsaPyramid.DivisionFate(c, t, day1.AddDays(-1))));
        Assert.All(div, t => Assert.Equal(UsaPyramid.Fate.Open, UsaPyramid.DivisionFate(c, t, day1.AddDays(3))));
        // After round five: A can't be caught, D can't climb off last, B and C are in between.
        var day5 = day1.AddDays(4);
        Assert.Equal(UsaPyramid.Fate.Up, UsaPyramid.DivisionFate(c, div[0], day5));
        Assert.Equal(UsaPyramid.Fate.Stays, UsaPyramid.DivisionFate(c, div[1], day5));
        Assert.Equal(UsaPyramid.Fate.Stays, UsaPyramid.DivisionFate(c, div[2], day5));
        Assert.Equal(UsaPyramid.Fate.Down, UsaPyramid.DivisionFate(c, div[3], day5));
        // A game not yet played (no score) counts as left even when its date has passed.
        c.Season.Fixtures.Last(f => f.HomeId == div[3].Id || f.AwayId == div[3].Id).HomePts = null;
        Assert.Equal(UsaPyramid.Fate.Down, UsaPyramid.DivisionFate(c, div[3], day1.AddDays(10)));

        // Nobody goes down from tier 5: the last club simply stays.
        var c5 = world[UsaPyramid.Tier5];
        var (div5, d5) = Script(c5);
        Assert.Equal(UsaPyramid.Fate.Stays, UsaPyramid.DivisionFate(c5, div5[3], d5.AddDays(4)));
        Assert.Equal(UsaPyramid.Fate.Up, UsaPyramid.DivisionFate(c5, div5[0], d5.AddDays(5)));
    }

    [Fact]
    public void H405_a_tie_is_settled_only_by_the_final_table()
    {
        var (_, world) = NewWorld();
        var c = world[UsaPyramid.Tier3];
        var (div, day1) = Script(c);
        // Make C beat B in the last round: B and C finish 3-3 level; the table's point difference splits them.
        var last = c.Season.Fixtures.Single(f => f.Date == day1.AddDays(5) && (f.HomeId == div[1].Id || f.AwayId == div[1].Id) && (f.HomeId == div[2].Id || f.AwayId == div[2].Id));
        (last.HomePts, last.AwayPts) = last.HomeId == div[2].Id ? (90, 80) : (80, 90);
        Assert.Equal(UsaPyramid.Fate.Stays, UsaPyramid.DivisionFate(c, div[1], day1.AddDays(5)));
        Assert.Equal(UsaPyramid.Fate.Down, UsaPyramid.DivisionFate(c, div[3], day1.AddDays(4)));
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void H405_a_lower_tier_coach_is_told_the_day_it_is_settled()
    {
        var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var tier4 = world[UsaPyramid.Tier4];
        var s = GameSession.NewGame(2026, tier4.Clubs[5].Id, null);
        var c = s.HumanLeague!;
        Assert.Equal(UsaPyramid.Tier4, c.Key);
        var me = s.HumanTeam;
        var div = UsaPyramid.Divisions(c.Key, c.Clubs).First(d => d.Teams.Contains(me)).Teams.Select(t => t.Id).ToHashSet();
        // Script the season: your club loses every game, the rest of the division wins every game it plays outside the division.
        foreach (var f in c.Season.Fixtures.Where(f => f.Stage == CompetitionSeason.RegularSeason && (div.Contains(f.HomeId) || div.Contains(f.AwayId))))
        {
            bool homeWins = f.AwayId == me.Id || (f.HomeId != me.Id && div.Contains(f.HomeId) && !div.Contains(f.AwayId));
            if (!div.Contains(f.HomeId) && div.Contains(f.AwayId) && f.AwayId != me.Id) homeWins = false;
            (f.HomePts, f.AwayPts) = homeWins ? (90, 80) : (80, 90);
        }
        var settleDay = Enumerable.Range(0, 400).Select(i => s.Today.AddDays(i))
            .First(d => UsaPyramid.DivisionFate(c, me, d) != UsaPyramid.Fate.Open);
        Assert.Equal(UsaPyramid.Fate.Down, UsaPyramid.DivisionFate(c, me, settleDay));
        var msg = s.DivisionFateMessage(c, UsaPyramid.Fate.Down)!.Value;
        _out.WriteLine($"{settleDay}: {msg.Title} / {msg.Body}");
        Assert.StartsWith("Relegated: down to ", msg.Title);
        Assert.Contains("game", msg.Body);
        Assert.Contains("at the end of the summer", msg.Body);

        // Played day by day, the message arrives once, on that day.
        for (int i = 0; i < 300 && s.Today <= settleDay; i++) s.AdvanceDay();
        var posted = s.Inbox.Where(m => m.Title.StartsWith("Relegated: down to ")).ToList();
        Assert.Single(posted);
        Assert.Equal(settleDay, posted[0].Date);
        _out.WriteLine(posted[0].Body);
        // The record is the one on that day: games played plus games left make the season.
        var m = System.Text.RegularExpressions.Regex.Match(posted[0].Body, @"^(\d+)-(\d+) with (\d+) games left");
        Assert.True(m.Success, posted[0].Body);
        Assert.Equal(UsaPyramid.DivisionScheduleGames, int.Parse(m.Groups[1].Value) + int.Parse(m.Groups[2].Value) + int.Parse(m.Groups[3].Value));
        Assert.Equal("0", m.Groups[1].Value);
        for (int i = 0; i < 5; i++) s.AdvanceDay();
        Assert.Single(s.Inbox.Where(m => m.Title.StartsWith("Relegated: down to ")));
        // H1059 (bug run B9): and Home's record says so, weeks before the last game; it read "4th · relegation place".
        Assert.NotNull(s.RelegatedTo());
        Assert.Contains(c.Season.Fixtures, f => !f.Played && f.Stage == CompetitionSeason.RegularSeason);
        var shell = new Hardwood.Desktop.ViewModels.MainViewModel(); shell.AttachSession(s);
        var record = ((Hardwood.Desktop.ViewModels.HomeViewModel)shell.CurrentPage!).Tiles.Single(t => t.Key == "RECORD");
        Assert.EndsWith(" · relegated", record.Sub);

        var up = s.DivisionFateMessage(c, UsaPyramid.Fate.Up)!.Value;
        Assert.Equal($"Promoted: up to the {world[UsaPyramid.Tier3].Profile.Name}", up.Title);
        Assert.Equal(c.Key == UsaPyramid.Tier5 ? "Season settled: no promotion this year" : $"Season settled: staying in the {c.Profile.Name}", s.DivisionFateMessage(c, UsaPyramid.Fate.Stays)!.Value.Title);   // H679 (run B6)
    }
}

/// <summary>Run 339's measure (env-gated: HW_RUN339_PROBE=1): real lower-tier seasons played day by day; when the fate message
/// arrives against the club's last game and the season review.</summary>
public class Run339FateProbe
{
    private readonly ITestOutputHelper _out;
    public Run339FateProbe(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Probe()
    {
        if (Environment.GetEnvironmentVariable("HW_RUN339_PROBE") != "1") return;
        foreach (ulong seed in new ulong[] { 2026, 31 })
        foreach (var key in new[] { UsaPyramid.Tier2, UsaPyramid.Tier3, UsaPyramid.Tier4, UsaPyramid.Tier5 })
        {
            var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
            var s = GameSession.NewGame(seed, world[key].Clubs[7].Id, null);
            var c = s.HumanLeague!;
            for (int i = 0; i < 260 && !s.Inbox.Any(m => m.Title.StartsWith("Season review") || m.Title.Contains("season review", StringComparison.OrdinalIgnoreCase)); i++) s.AdvanceDay();
            var mine = c.Season.Fixtures.Where(f => f.Stage == CompetitionSeason.RegularSeason && (f.HomeId == s.HumanTeam.Id || f.AwayId == s.HumanTeam.Id)).ToList();
            var fate = s.Inbox.Where(m => m.Category == "Board" && (m.Title.StartsWith("Relegated:") || m.Title.StartsWith("Promoted:") || m.Title.StartsWith("Season settled") || m.Title.StartsWith("Division won"))).ToList();
            var review = s.Inbox.Where(m => m.Title.Contains("review", StringComparison.OrdinalIgnoreCase)).Select(m => $"{m.Date} {m.Title}").FirstOrDefault();
            _out.WriteLine($"{seed} {key} {s.HumanTeam.FullName}: last game {mine.Where(f => f.Played).Select(f => f.Date).DefaultIfEmpty().Max()}; "
                + $"fate {string.Join(" | ", fate.Select(m => $"{m.Date} {m.Title}: {m.Body[..Math.Min(90, m.Body.Length)]}"))}; review {review}; today {s.Today}");
        }
    }
}
