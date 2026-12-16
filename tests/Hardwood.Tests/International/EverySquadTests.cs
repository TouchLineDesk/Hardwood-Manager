using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.International;

/// <summary>
/// Danny's note `danny-pick-every-squad-dec12`: "Should be able to select the players for all international competitions". The
/// national coach picks the twelve for the events played whole at the summer's jump too: the Olympic qualifying tournaments and
/// the U23 Nations Cup (under-23s only, its own twelve, never the senior picks). The summer waits for the twelve; a career driven
/// without the buttons gets the assistant's.
/// </summary>
/// <remarks>Shares <see cref="Run213InternationalDutyTests"/>' collection: it sets <see cref="U23Cup.EligibleShift"/>.</remarks>
[Collection(nameof(Run213InternationalDutyTests))]
public class EverySquadTests
{
    private readonly ITestOutputHelper _out;
    public EverySquadTests(ITestOutputHelper output) => _out = output;

    private static GameSession NewCareer()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var me = world.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech"));
        return GameSession.NewGame(31, me.Id, null);
    }

    private static void Coach(GameSession s, string code)
    {
        s.NationalJobState.Offers.Clear();
        s.NationalJobState.Offers.Add(new NationalOffer(code, NationalTeams.ByCode(code)!.Name, 1, s.Today, s.Today.AddDays(14)));
        Assert.True(s.AcceptNationalOffer(code));
    }

    /// <summary>The summer of <paramref name="year"/>, its business done (the step's own checks read the date and the season).</summary>
    private static void SummerOf(GameSession s, int year)
    {
        s.League.Season = year;
        typeof(GameSession).GetProperty(nameof(GameSession.Today))!.SetValue(s, new DateOnly(year, 5, 8));
        // Run 430: this summer's youth events count as named (YouthPipelineTests covers them), so the step reaches the event here.
        if (s.NationalJobState.Code != null)
            foreach (var ev in YouthCups.EventsIn(year)) (s.NationalJobState.EventTwelves ??= new())[YouthCups.KeyOf(ev)] = new();
    }

    [Fact]
    public void The_u23_nations_cup_is_picked_by_the_national_coach_from_under_23s_and_played_with_his_twelve()
    {
        U23Cup.EligibleShift = 4; // a new 2026 world has no 2030 under-23s yet: count ages as in 2026
        try
        {
            var s = NewCareer();
            var field = U23Cup.FieldOf(s, 2030);
            Assert.Equal(U23Cup.Teams, field.Count);
            string code = field[0].Nation.Code;
            Coach(s, code);
            var seniors = s.NationalJobState.Picks.ToList();
            SummerOf(s, 2030);

            Assert.True(s.BeforeJumpCallUpStep()); // the call-up opens; the summer holds
            var cu = s.MyCallUp!;
            Assert.True(cu.Youth && cu.Summer && cu.BeforeJump);
            Assert.Equal(CallUps.U23Key(2030), cu.Key);
            var pool = s.CallUpPool()!;
            Assert.All(pool, x => Assert.True(U23Cup.Eligible(x.Player, 2030)));
            Assert.Contains(s.Inbox, m => m.Title.Contains("U23 Nations Cup 2030") && m.Body.Contains("under-23s can be called up"));
            // An over-23 can't be named, and the senior twelve stays the senior twelve.
            var senior = s.AnyPlayer(seniors.First(id => !U23Cup.Eligible(s.AnyPlayer(id)!, 2030)))!;
            Assert.Equal("Over 23", s.CallUpBlocked(senior, null));
            Assert.NotNull(s.ToggleCallUpPick(senior.Id));

            // Pick the twelve the assistant wouldn't: the weakest twelve eligible.
            var mine = pool.OrderBy(x => x.Player.CurrentAbility).ThenBy(x => x.Player.Id).Take(NationalTeams.SquadSize).Select(x => x.Player.Id).ToList();
            foreach (var id in mine) Assert.Null(s.ToggleCallUpPick(id));
            Assert.Equal(seniors, s.NationalJobState.OverridesFor(window: false)![code]); // a U23 call-up never dresses the seniors
            Assert.Null(s.ConfirmCallUp());
            Assert.True(s.CallUpReady);

            Assert.False(s.BeforeJumpCallUpStep()); // named: the summer goes on
            Assert.True(cu.Final);
            Assert.Equal(mine.OrderBy(i => i), s.NationalJobState.U23Picks!.OrderBy(i => i));
            Assert.Equal(mine.OrderBy(i => i), s.NationalJobState.EventTwelves![CallUps.U23Key(2030)].OrderBy(i => i));
            Assert.Equal(seniors, s.NationalJobState.Picks);
            Assert.False(s.BeforeJumpCallUpStep()); // asked once a summer

            s.PlayInternationalOverSummer(new DateOnly(2030, 5, 8), new DateOnly(2030, 10, 14));
            var rec = Assert.Single(s.World.International.U23Cups);
            var ours = rec.Teams.Single(t => t.Code == code);
            Assert.Equal(mine.OrderBy(i => i), ours.Squad.OrderBy(i => i));
            Assert.Null(s.NationalJobState.EventTwelves); // played: in the record now
            _out.WriteLine($"{code} with the weakest twelve: {Placing(rec, code)}; field {string.Join(" ", rec.Teams.Select(t => t.Code))}");
        }
        finally { U23Cup.EligibleShift = 0; }
    }

    [Fact]
    public void A_career_driven_without_the_buttons_gets_the_assistants_u23_twelve()
    {
        U23Cup.EligibleShift = 4;
        try
        {
            var s = NewCareer();
            string code = U23Cup.FieldOf(s, 2030)[1].Nation.Code;
            Coach(s, code);
            SummerOf(s, 2030);
            Assert.True(s.BeforeJumpCallUpStep());
            var pool = s.CallUpPool()!;
            Assert.False(s.BeforeJumpCallUpStep());
            var twelve = s.NationalJobState.EventTwelves![CallUps.U23Key(2030)];
            Assert.Equal(NationalTeams.SquadSize, twelve.Count);
            Assert.Equal(NationalTeams.PickTwelve(pool).Select(x => x.Player.Id).OrderBy(i => i), twelve.OrderBy(i => i));
        }
        finally { U23Cup.EligibleShift = 0; }
    }

    [Fact]
    public void A_nation_in_the_olympic_qualifiers_is_picked_by_its_coach_and_plays_them_with_his_twelve()
    {
        var s = NewCareer();
        var inQualifiers = Olympics.QualifyingNations(s, 2028);
        Assert.NotEmpty(inQualifiers);
        // Run 445 (K53): the best-ranked nation in the qualifiers, well inside the pools. In a new world the ranking reads the
        // twelves' strength, so the coach's weaker twelve (his best man left out) can drop a nation at the pools' edge out of them.
        string code = NationalTeams.Ranked(s).First(t => inQualifiers.Contains(t.Nation.Code)).Nation.Code;
        Coach(s, code);
        SummerOf(s, 2028);
        Assert.True(s.BeforeJumpCallUpStep());
        var cu = s.MyCallUp!;
        Assert.Equal(CallUps.QualifyingKey(2028), cu.Key);
        Assert.False(cu.Youth);
        var pool = s.CallUpPool()!;
        // The assistant's twelve, less its best man, plus the next one.
        Assert.Null(s.AssistantCallUp());
        int best = cu.Twelve.OrderByDescending(id => s.AnyPlayer(id)!.CurrentAbility).First();
        Assert.Null(s.ToggleCallUpPick(best));
        Assert.Null(s.ToggleCallUpPick(pool.First(x => !cu.Twelve.Contains(x.Player.Id) && x.Player.Id != best).Player.Id));
        var mine = cu.Twelve.ToList();
        Assert.Null(s.ConfirmCallUp());
        Assert.False(s.BeforeJumpCallUpStep());
        Assert.Equal(mine.OrderBy(i => i), s.NationalJobState.Picks.OrderBy(i => i));

        var result = Olympics.Play(s, 2028)!;
        var played = result.Qualifiers.Single(q => q.Teams.Any(t => t.Code == code)).Teams.Single(t => t.Code == code);
        Assert.Equal(mine.OrderBy(i => i), played.Squad.OrderBy(i => i));
        Assert.DoesNotContain(best, played.Squad);
    }

    [Fact]
    public void A_nation_with_no_event_at_the_jump_opens_no_call_up_and_an_older_save_has_none()
    {
        var s = NewCareer();
        var qualifiers = Olympics.QualifyingNations(s, 2028);
        string code = NationalTeams.Ranked(s).First(t => t.Rank > 0 && !qualifiers.Contains(t.Nation.Code)).Nation.Code; // straight in, or out
        Coach(s, code);
        SummerOf(s, 2028);
        Assert.False(s.BeforeJumpCallUpStep());
        Assert.Null(s.MyCallUp);
        SummerOf(s, 2027); // a World Cup summer: its call-up is the tournament's own
        Assert.False(s.BeforeJumpCallUpStep());

        s.NationalJobState.EventTwelves = null; // run 430: the youth events' marks SummerOf set (no twelve was named here)
        string json = Hardwood.Core.Persistence.SaveFile.ToJson(s.NationalJobState);
        Assert.DoesNotContain("U23Picks", json);
        Assert.DoesNotContain("EventTwelves", json);
        Assert.DoesNotContain("Youth", Hardwood.Core.Persistence.SaveFile.ToJson(new NationalCallUp { Key = "WC2027" }));
        Assert.DoesNotContain("AgeLimit", Hardwood.Core.Persistence.SaveFile.ToJson(new NationalCallUp { Key = "WC2027" }));
    }

    private static string Placing(WorldCupRecord rec, string code) =>
        rec.Gold == code ? "gold" : rec.Silver == code ? "silver" : rec.Bronze == code ? "bronze" : "no medal";
}
