using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;
using Xunit;

namespace Hardwood.Tests;

/// <summary>H775 (run L7): a man who is out for weeks isn't unhappy about minutes he can't play, and his complaint waits until he is back.</summary>
public class LogicL7HurtMoodTests
{
    private static readonly DateOnly On = new(2026, 12, 7);

    private static (League league, Team team, Player man, Dictionary<int, PlayerSeasonStats> stats) Benched(ulong seed, double mpg = 5)
    {
        var league = new WorldGenerator(new Rng(seed)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        var team = league.Teams[0];
        var man = team.Roster.MaxBy(p => p.CurrentAbility)!;
        man.Hidden.Ego = 17; man.Hidden.Ambition = 17; man.Hidden.Professionalism = 8;
        return (league, team, man, new() { [man.Id] = new() { PlayerId = man.Id, TeamId = team.Id, Season = 2026, Games = 15, Minutes = 15 * mpg } });
    }

    private static Injury Out(DateOnly from, int days) => new() { Name = "ACL tear", Severity = InjurySeverity.SeasonEnding, Occurred = from, ReturnDate = from.AddDays(days) };

    private static List<PeopleEvent> Weeks(League league, Team team, Player man, Dictionary<int, PlayerSeasonStats> stats, int from, int to, bool college)
    {
        var all = new List<PeopleEvent>();
        for (int w = from; w < to; w++)
            all.AddRange(PeopleEngine.Weekly(new[] { team }, league.Finance, 1, id => league.Teams.FirstOrDefault(t => t.Id == id), On.AddDays(7 * w), _ => 0.3, stats, team.Id,
                new List<Promise>(), allowRequests: !college, college: college).Where(e => e.Player == man));
        return all;
    }

    [Theory] [InlineData(5)] [InlineData(38)]
    public void Minutes_say_nothing_while_he_is_out_for_weeks(double mpg)
    {
        var (league, team, man, stats) = Benched(3, mpg);
        List<(string reason, double effect)> Mood(DateOnly day) => PeopleEngine.Factors(man, team, 0.5, stats[man.Id], league.Finance, day);
        bool Minutes(DateOnly day) => Mood(day).Any(f => f.reason.Contains("minutes", StringComparison.Ordinal));
        Assert.True(Minutes(On));
        man.Injury = Out(On.AddDays(-2), 10);   // a knock: as before
        Assert.True(Minutes(On)); Assert.Contains(Mood(On), f => f.reason == "Frustrated by his injury" && f.effect == -3);
        man.Injury = Out(On.AddDays(-2), 60);
        Assert.False(Minutes(On)); Assert.Single(Mood(On), f => f.reason == PeopleEngine.MissesPlaying && f.effect == -3);
        Assert.DoesNotContain(Mood(On), f => f.reason == "Frustrated by his injury");   // one line for it, not two
        Assert.True(Minutes(On.AddDays(58)));   // back
    }

    [Theory] [InlineData(3, true)] [InlineData(11, true)] [InlineData(3, false)] [InlineData(11, false)]
    public void His_complaint_waits_until_he_is_back(ulong seed, bool college)
    {
        var fit = Benched(seed);
        Assert.Contains(Weeks(fit.league, fit.team, fit.man, fit.stats, 0, 12, college), e => e.Kind is PeopleEventKind.Escalated or PeopleEventKind.TradeRequest);

        var (league, team, man, stats) = Benched(seed);
        man.Morale = 20; man.UnhappyWeeks = 3; man.Injury = Out(On.AddDays(-1), 12 * 7);
        Assert.Empty(Weeks(league, team, man, stats, 0, 1, college)); Assert.Equal(PeopleEngine.WaitingWeeks, man.UnhappyWeeks);   // still unhappy: the count waits
        Assert.Empty(Weeks(league, team, man, stats, 1, 12, college));
        Assert.False(man.TradeRequested); Assert.True(man.Morale > 20);
        Assert.Empty(Weeks(league, team, man, stats, 12, 13, college).Where(e => e.Kind != PeopleEventKind.WantsTalk));   // back: nothing is decided in his first week
        Assert.NotEmpty(Weeks(league, team, man, stats, 13, 26, college));   // and still on the bench: he says so
    }

    [Theory] [InlineData(3)] [InlineData(11)] [InlineData(31)]
    public void The_time_he_gave_you_waits_too(ulong seed)
    {
        foreach (bool talked in new[] { false, true })
        {
            var (league, team, man, stats) = Benched(seed);
            man.Morale = 15; man.UnhappyWeeks = 5; man.ComplaintStage = 2; man.ComplaintDate = On.AddDays(-7); man.Injury = Out(On.AddDays(-1), 3 * 7);
            man.LastTalk = talked ? On.AddDays(-3) : null;
            Assert.Empty(Weeks(league, team, man, stats, 0, 3, college: true)); Assert.Equal(2, man.ComplaintStage);
            Assert.Equal(talked ? On.AddDays(-7) : On.AddDays(14), man.ComplaintDate);   // a talk still counts when he is back
            Assert.DoesNotContain(Weeks(league, team, man, stats, 3, 5, college: true), e => e.Kind == PeopleEventKind.Soured);
        }
    }

    [Fact]
    public void Winning_lifts_a_hurt_reserve_as_it_lifts_a_hurt_starter()
    {
        double Lift(double mpg, bool hurt)
        {
            var (league, team, man, stats) = Benched(3, mpg); man.Injury = hurt ? Out(On.AddDays(-2), 200) : null;
            return PeopleEngine.Factors(man, team, 0.8, stats[man.Id], league.Finance, On, college: true).Where(f => f.reason is "Enjoying winning" or "Winning, but he isn't part of it").Sum(f => f.effect);
        }
        Assert.True(Lift(5, false) < Lift(38, false)); Assert.Equal(Lift(38, true), Lift(5, true));
    }

    [Fact]
    public void A_request_he_made_before_he_was_hurt_still_runs_its_course()
    {
        var (league, team, man, stats) = Benched(3);
        man.Morale = 20; man.TradeRequested = true; man.UnhappyWeeks = PeopleEngine.DecideWeeks; man.Injury = Out(On.AddDays(-1), 200);
        Assert.Contains(Weeks(league, team, man, stats, 0, PeopleEngine.RequestWeeks + 2, college: false), e => e.Kind == PeopleEventKind.Settled);
        Assert.False(man.TradeRequested);
    }

    [Theory] [InlineData(31)] [InlineData(77)]
    public void The_press_does_not_ask_about_him(ulong seed)
    {
        bool Asked(bool hurt)
        {
            var s = GameSession.NewGame(seed, Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim).Item1.Teams[0].Id, null);
            var man = s.HumanTeam.Roster.MaxBy(p => p.CurrentAbility)!;
            man.Morale = 10; man.Injury = hurt ? Out(s.Today.AddDays(-1), 200) : null;
            s.Media.LastPress = s.Today.AddDays(-60); s.WeeklyMedia();   // no game played yet: nothing else to ask about
            return s.Media.Decisions.Any(d => d.PlayerIds.Contains(man.Id) && d.Title == $"Press conference: Questions about {man.Name}");
        }
        Assert.True(Asked(false)); Assert.False(Asked(true));
    }
}
