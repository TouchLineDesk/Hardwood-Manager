using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Milestones and awards night (run 454, `danny-choices-dec16`): a big career step in reach is named before the
/// game (the tip, Home's watch), called in the live game when it falls, and told as the night it was; the season's awards
/// are presented as a night, pro and college, still in one message.</summary>
public class MilestoneNightTests
{
    private readonly ITestOutputHelper _out;
    public MilestoneNightTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void The_watch_finds_the_next_big_step_and_whether_one_night_reaches_it()
    {
        Assert.Equal(10_000, CareerWatch.Next("points", 9_990));
        Assert.Equal(40_000, CareerWatch.Next("points", 39_000));
        Assert.Null(CareerWatch.Next("points", 40_000));
        Assert.Equal(5_000, CareerWatch.Next("rebounds", 3_500));   // 3,000 is the record book's, too small to celebrate
        Assert.Equal(1_000, CareerWatch.Next("games", 999));
        Assert.True(CareerWatch.InReach("points", 30, 25.0));
        Assert.False(CareerWatch.InReach("points", 40, 25.0));
        Assert.True(CareerWatch.InReach("points", 10, 2.0));
        Assert.True(CareerWatch.InReach("games", 1, 1));
        Assert.False(CareerWatch.InReach("games", 2, 1));
        var m = new CareerMark(7, "Lee Mark", "points", 20_000, 19_988);
        Assert.Equal("Milestone watch: Lee Mark needs 12 points for 20,000 in his career.", CareerWatch.TipLine(m));
        Assert.Equal("Milestone watch: tonight is Lee Mark's 1,000th career game.", CareerWatch.TipLine(new CareerMark(7, "Lee Mark", "games", 1000, 999)));
        Assert.Equal("1,001st", CareerWatch.Ordinal(1001));
        Assert.Equal("1,011th", CareerWatch.Ordinal(1011));
    }

    [Fact]
    public void The_live_call_comes_once_when_he_passes_it_and_leads_the_calls()
    {
        var home = new Team { Id = 1, City = "Home", Name = "Hawks", Abbreviation = "HOM", Division = "D" };
        var away = new Team { Id = 2, City = "Away", Name = "Owls", Abbreviation = "AWY", Division = "D" };
        var h = new Player { Id = 11, FirstName = "Hal", LastName = "Hart" };
        var a = new Player { Id = 22, FirstName = "Al", LastName = "Ames" };
        var hb = new TeamBox { Team = home }; hb.Lines.Add(new PlayerLine { Player = h });
        var ab = new TeamBox { Team = away }; ab.Lines.Add(new PlayerLine { Player = a });
        var calls = new GameCalls { Watch = new[] { new CareerMark(h.Id, h.Name, "points", 20_000, 19_995) } };
        PlayEvent Shot(int hs) => new(1, 300, PlayKind.Shot, true, h, null, ShotZone.Rim, true, hs, 0);
        hb.Lines[0].Points = 4;
        Assert.DoesNotContain(calls.For(new[] { Shot(4) }, hb, ab, 2, 0, "Home", "Away", 4, 6), c => c.Contains("career"));
        hb.Lines[0].Points = 6;
        var said = calls.For(new[] { Shot(6) }, hb, ab, 4, 0, "Home", "Away", 4, 6);
        Assert.Equal("That's 20,000 career points for Hal Hart! The building is on its feet.", said[0]);
        hb.Lines[0].Points = 8;
        Assert.DoesNotContain(calls.For(new[] { Shot(8) }, hb, ab, 6, 0, "Home", "Away", 4, 6), c => c.Contains("career"));
    }

    [Fact]
    public void A_player_in_reach_is_watched_on_home_and_his_night_is_told_with_the_game()
    {
        var s = GameSession.NewGame(31, 1, null);
        var me = s.HumanTeam;
        // The club's busiest scorer, two points from 10,000 (his record book had it 10 short a game ago).
        var star = me.Roster.Where(p => !p.IsHurt(s.Today)).OrderByDescending(p => p.CurrentAbility).First();
        if (!s.League.Careers.TryGetValue(star.Id, out var c)) s.League.Careers[star.Id] = c = new CareerTotals { PlayerId = star.Id, Seasons = 8, Games = 600 };
        int season = s.Stats.GetValueOrDefault(star.Id)?.Points ?? 0;
        c.Points = 10_000 - 2 - season;
        c.Games = Math.Max(c.Games, 10);
        if (c.Games + (s.Stats.GetValueOrDefault(star.Id)?.Games ?? 0) is 749 or 999 or 1249 or 1499) c.Games++;   // one mark at a time

        var watch = s.MilestoneWatch();
        Assert.NotNull(watch);
        var mark = Assert.Single(watch!.Value.Marks, m => m.PlayerId == star.Id && m.Stat == "points");
        Assert.Equal(2, mark.Need);
        var g = watch.Value.Game;
        var tonight = s.CareerMarksTonight(g.Home ? me : g.Opponent, g.Home ? g.Opponent : me);
        if (g.Date == s.Today) Assert.Contains(tonight, m => m.PlayerId == star.Id);
        else Assert.Empty(tonight);   // not tonight's game yet

        // Review (PR #535): only tonight's regular-season game is watched: no pairing that isn't on today's schedule.
        var notTonight = s.League.Teams.First(t => t != me && !s.Schedule.Any(x => x.Date == s.Today && (x.Home == t || x.Away == t)));
        Assert.Empty(s.CareerMarksTonight(me, notTonight));

        int guard = 0;
        while (!s.League.Records.Milestones.Any(m => m.PlayerId == star.Id && m.Threshold == 10_000) && guard++ < 60) s.AdvanceDay();
        var msg = s.Inbox.FirstOrDefault(m => m.Title == $"Milestone: {star.Name} passes 10,000 points");
        Assert.NotNull(msg);
        _out.WriteLine(msg!.Body);
        Assert.Contains("passed 10,000 career points tonight against the", msg.Body);
        Assert.Contains("in the game (a ", msg.Body);
        // Passed: no longer watched.
        Assert.DoesNotContain(s.CareerMarksFor(me), m => m.PlayerId == star.Id && m.Stat == "points" && m.Threshold == 10_000);
    }

    [Fact]
    public void The_awards_are_a_night_with_acceptance_lines()
    {
        Assert.Equal(AwardsNight.Speech("A Name", "MVP", 2027, "Boston"), AwardsNight.Speech("A Name", "MVP", 2027, "Boston"));
        int said = Enumerable.Range(0, 40).Select(i => AwardsNight.Speech($"Player {i}", "MVP", 2027, "Boston")).Distinct().Count();
        Assert.True(said >= 4, $"only {said} different lines");
        Assert.EndsWith("; Hall of Famer Ann Legend presented the MVP.", AwardsNight.Opening("The NBA", "Ann Legend"));
        // A champion (or a retired man) never says he still wants the ring.
        Assert.All(Enumerable.Range(0, 60), i => Assert.DoesNotContain("comes with a ring", AwardsNight.Speech($"P {i}", "MVP", 2027, null, noRingLine: true)));
        Assert.EndsWith("on stage tonight.", AwardsNight.Opening("The NBA", null));
        foreach (var award in new[] { "DPOY", "ROY", "Sixth Man", "Coach", "Freshman", "Defensive", "MOP", "Player of the Year" })
            Assert.StartsWith("\"", AwardsNight.Speech("B Name", award, 2028, null));
    }
}
