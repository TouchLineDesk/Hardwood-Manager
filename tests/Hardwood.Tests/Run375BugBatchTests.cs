using Avalonia.Headless.XUnit;
using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Guide;
using Hardwood.Core.International;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop.Controls;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 375: the fifth bug-fix batch (national names, colours and flags, the board's words, a mid-season hire, summer news).</summary>
[Collection(SharedUiState.Name)]
public class Run375BugBatchTests
{
    private readonly ITestOutputHelper _out;
    public Run375BugBatchTests(ITestOutputHelper o) => _out = o;
    private static readonly Dictionary<int, PlayerSeasonStats> None = new();

    /// <summary>H399, H407: a made-up player is named from his own country, and no twelve is full of one family.</summary>
    [Theory]
    [InlineData(31)]
    [InlineData(2026)]
    public void A_national_twelve_has_its_own_countrys_names(int seed)
    {
        var (league, world) = RealWorldData.NewWorld((ulong)seed, 2026, Array.Empty<string>());
        var s = new GameSession(league, league.Teams[0], (ulong)seed, world: world);
        var real = league.Teams.SelectMany(t => t.Roster).Concat(league.FreeAgents).Select(p => p.Id).ToHashSet();
        int checkedPlayers = 0;
        foreach (var p in world.Players.Where(p => !real.Contains(p.Id) && !RealNames.IsReal(p.FirstName, p.LastName)))
            if (CountryNames.For(p.Nationality) is { } own)
            {
                checkedPlayers++;
                Assert.True(own.Last.Contains(Hardwood.Core.Names.Written.Plain(p.LastName)) && own.First.Contains(Hardwood.Core.Names.Written.Plain(p.FirstName)), $"{p.Name} ({p.Nationality})");
            }
        Assert.True(checkedPlayers > 500, $"{checkedPlayers}");
        int worst = 0, families = 0, twelves = 0; string where = "";
        foreach (var t in NationalTeams.Build(s).Where(t => t.Nation.Code != "USA"))
        {
            var made = t.Squad.Where(x => !real.Contains(x.Player.Id)).GroupBy(x => x.Player.LastName).OrderByDescending(g => g.Count()).FirstOrDefault();
            twelves++;
            if (made?.Count() >= 3) families++;
            if (made != null && made.Count() > worst) { worst = made.Count(); where = $"{t.Name}: {made.Key}"; }
        }
        _out.WriteLine($"{checkedPlayers} players, most of one surname in a twelve: {worst} ({where}); twelves with three or more: {families} of {twelves}");
        Assert.True(worst <= 3 && families <= 4, $"{families} twelves, {where}");
    }

    [Fact]
    public void Country_lists_are_big_enough_and_belong_to_a_heritage()
    {
        foreach (var c in CountryNames.Countries)
        {
            var own = CountryNames.For(c)!;
            Assert.True(own.First.Length >= 18 && own.Last.Length >= 18, c);
            Assert.Equal(own.Last.Length, own.Last.Distinct().Count());
            Assert.Contains(Heritages.All, h => h.Nationalities.Contains(c));
            Assert.NotNull(NationalTeams.NationOf(c));
        }
    }

    /// <summary>H416: nations play in their own colours, dark enough for white text, and their crest is the flag.</summary>
    [AvaloniaFact]
    public void Every_nation_has_a_colour_white_text_reads_on()
    {
        static double Lum(string hex)
        {
            var c = Avalonia.Media.Color.Parse(hex);
            static double L(byte v) { double x = v / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
            return 0.2126 * L(c.R) + 0.7152 * L(c.G) + 0.0722 * L(c.B);
        }
        foreach (var n in NationalTeams.All)
            Assert.True(1.05 / (Lum(NationColours.Of(n.Code).Primary) + 0.05) >= 3.9, n.Name);
        Assert.True(NationalTeams.All.Select(n => NationColours.Of(n.Code)).Distinct().Count() >= 12);
        Assert.NotEqual(NationColours.Of("CRO"), NationColours.Of("GRE"));
        Assert.True(FlagMark.HasImage("CRO"));
    }

    private static (LeagueContext, Team) Nba(int patience = 10)
    {
        var league = new WorldGenerator(new Rng(77)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        var team = league.Teams[3]; team.Owner.Patience = patience; team.Owner.Ambition = 10;
        return (LeagueContext.Nabl(league), team);
    }

    private static JobState Job(Team t, SeasonGoal goal, int target, double confidence, double start) => new()
    {
        Confidence = confidence, HiredSeason = 2024, SeasonStartSeason = 2026, SeasonStartConfidence = start,
        Current = new Expectations { Season = 2026, Goal = goal, TargetWins = target, TeamId = t.Id },
    };

    /// <summary>H346: the Spurs, 73-9 and champions, read "satisfied"; another champion ended at 46.</summary>
    [Fact]
    public void A_champions_owner_is_delighted_and_the_job_is_secure()
    {
        var (ctx, team) = Nba();
        var job = Job(team, SeasonGoal.Title, 60, 30, 35);
        var body = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.Title, 58, 24, None, new DateOnly(2027, 6, 20), 2026).body;
        Assert.Contains("is delighted: the team won", body);
        Assert.DoesNotContain("satisfied", body);
        Assert.True(job.Confidence >= Board.TitleFloor);
        Assert.Contains($"Board confidence: {job.Confidence:0}/100", body);
    }

    /// <summary>Review: a champion with a thin record and little credit is neither sacked nor warned.</summary>
    [Theory]
    [InlineData(15, 15)]
    [InlineData(15, 85)]
    public void A_champion_is_never_sacked_or_warned(double confidence, double start)
    {
        var (ctx, team) = Nba();
        var job = Job(team, SeasonGoal.Title, 60, confidence, start);
        var (_, body, sacked) = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.Title, 45, 37, None, new DateOnly(2027, 6, 20), 2026);
        Assert.False(sacked);
        Assert.DoesNotContain("warning", body);
        Assert.Equal(0, job.WarnedSeason);
    }

    /// <summary>H324: "delighted" never comes with a fall over the season, and "disappointed" never with 100.</summary>
    [Fact]
    public void The_verdicts_words_and_the_number_agree()
    {
        var (ctx, team) = Nba();
        var up = Job(team, SeasonGoal.Develop, 25, 62, 80);
        Assert.Contains("is delighted", Board.SeasonReview(up, new Coach(), ctx, team, SeasonGoal.Playoffs, 43, 39, None, new DateOnly(2027, 6, 20), 2026).body);
        Assert.True(up.Confidence >= 80, $"{up.Confidence}");
        var down = Job(team, SeasonGoal.Title, 55, 100, 100);
        Assert.Contains("is disappointed", Board.SeasonReview(down, new Coach(), ctx, team, SeasonGoal.Playoffs, 56, 26, None, new DateOnly(2027, 6, 20), 2026).body);
        Assert.True(down.Confidence <= Board.DisappointedCap, $"{down.Confidence}");
    }

    /// <summary>H265: hired at 4-35, judged on his own games from the first day to the review.</summary>
    [Fact]
    public void A_mid_season_hire_is_judged_on_his_own_games()
    {
        var (ctx, team) = Nba();
        JobState Hire() => new()
        {
            Confidence = 70, HiredSeason = 2026, HiredWins = 4, HiredLosses = 35, HiredOn = new DateOnly(2027, 1, 9),
            Current = new Expectations { Season = 2026, Goal = SeasonGoal.Playoffs, TargetWins = 41, TeamId = team.Id },
        };
        var job = Hire();
        Assert.Null(Board.Outlook(job, ctx, team, 4, 35, None, new DateOnly(2027, 1, 9)));
        Board.Weekly(job, ctx, team, 14, 35, None, new DateOnly(2027, 2, 1), 2026);   // 10-0 under him
        Assert.True(job.Confidence > 70, $"{job.Confidence}");
        // 25-18 under him, 29-53 in all: ahead of the target's pace.
        var review = Hire();
        var body = Board.SeasonReview(review, new Coach(), ctx, team, SeasonGoal.Develop, 29, 53, None, new DateOnly(2027, 6, 20), 2026).body;
        Assert.Contains("29-53, 25-18 under you", body);
        Assert.Contains("is encouraged: the goal was missed, but your 25-18 kept up with the target's pace (22-21)", body);
        Assert.DoesNotContain("on target", body);
        // Hired for the last three games: not judged on the season.
        var late = Hire(); late.HiredWins = 10; late.HiredLosses = 69;
        Assert.Contains("you came too late (0-3)", Board.SeasonReview(late, new Coach(), ctx, team, SeasonGoal.Develop, 10, 72, None, new DateOnly(2027, 6, 20), 2026).body);
        Assert.Equal(70, late.Confidence);
        var whole = Hire(); whole.HiredWins = null; whole.HiredLosses = null;
        Board.SeasonReview(whole, new Coach(), ctx, team, SeasonGoal.Develop, 29, 53, None, new DateOnly(2027, 6, 20), 2026);
        Assert.True(review.Confidence > whole.Confidence, $"{review.Confidence} / {whole.Confidence}");
    }

    /// <summary>H300: one vacancy is one reminder a season, not one a phase.</summary>
    [Fact]
    public void A_vacancys_reminder_is_the_same_in_every_phase()
    {
        var (league, world) = RealWorldData.NewWorld(31, 2026, Array.Empty<string>());
        var s = new GameSession(league, league.Teams[0], 31, world: world);
        var slot = Assistant.ReminderSlot(s, new GuideTask("staff-AssistantCoach", 25, "", "", ""));
        Assert.DoesNotContain(s.Phase.ToString(), slot);
        Assert.NotEqual(slot, Assistant.ReminderSlot(s, new GuideTask("staff-Physio", 25, "", "", "")));
    }

    /// <summary>H402: the World Cup's news is dated the day it ended, not the new season's first day.</summary>
    [Fact]
    public void Summer_tournament_news_is_dated_when_it_happened()
    {
        var (league, world) = RealWorldData.NewWorld(31, 2026, Array.Empty<string>());
        var s = new GameSession(league, league.Teams[0], 31, world: world);
        s.Post("Later", "", "World", s.Today.AddDays(3));
        Assert.Equal(s.Today, s.Inbox[0].Date);
        s.Post("Earlier", "", "World", s.Today.AddDays(-30));
        // H765 (run 560): among that day's messages, not on top of today's.
        Assert.Equal("Later", s.Inbox[0].Title);
        Assert.Equal(s.Today.AddDays(-30), Assert.Single(s.Inbox, m => m.Title == "Earlier").Date);
    }
}
