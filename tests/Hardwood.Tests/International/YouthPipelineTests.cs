using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.International;

/// <summary>
/// The youth pipeline, part 1 (Danny's queue `danny-queue-428-437-dec14`): the U19 World Cup (odd summers) and the U18 continental
/// championships (even summers), with national youth twelves from the high-school prospects, college players and young pros under
/// the limit by birth year, a federation's academy filling the pools of nations whose teenagers play in academies the game doesn't
/// model; played at the summer's jump on their own streams, nothing carried to the world; the national coach picks his nation's
/// twelve, as for the U23 Nations Cup.
/// </summary>
/// <remarks>Shares <see cref="Run213InternationalDutyTests"/>' collection: one test sets <see cref="U23Cup.EligibleShift"/>.</remarks>
[Collection(nameof(Run213InternationalDutyTests))]
public class YouthPipelineTests
{
    private readonly ITestOutputHelper _out;
    public YouthPipelineTests(ITestOutputHelper output) => _out = output;

    private static GameSession NewCareer(ulong seed = 31)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        var me = world.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech"));
        return GameSession.NewGame(seed, me.Id, null);
    }

    private static void Coach(GameSession s, string code)
    {
        s.NationalJobState.Offers.Clear();
        s.NationalJobState.Offers.Add(new NationalOffer(code, NationalTeams.ByCode(code)!.Name, 1, s.Today, s.Today.AddDays(14)));
        Assert.True(s.AcceptNationalOffer(code));
    }

    private static void SummerOf(GameSession s, int year)
    {
        s.League.Season = year;
        typeof(GameSession).GetProperty(nameof(GameSession.Today))!.SetValue(s, new DateOnly(year, 5, 8));
    }

    [Fact]
    public void The_calendar_has_the_u19_world_cup_in_odd_summers_and_four_u18_championships_in_even_ones()
    {
        var u19 = YouthCups.EventsIn(2027).ToList();
        Assert.Single(u19);
        Assert.Equal("FIBA U19 Basketball World Cup 2027", u19[0].Name);
        Assert.Equal(19, YouthCups.LimitOf(u19[0]));
        Assert.Null(YouthCups.ZoneOf(u19[0]));
        Assert.Equal("U192027", YouthCups.KeyOf(u19[0]));
        var u18 = YouthCups.EventsIn(2028).ToList();
        Assert.Equal(4, u18.Count);
        Assert.All(u18, e => Assert.Equal(18, YouthCups.LimitOf(e)));
        Assert.Equal(4, u18.Select(YouthCups.ZoneOf).Distinct().Count());
        Assert.Equal("U18EU2028", YouthCups.KeyOf(u18.First(e => e.Name.Contains("EuroBasket"))));
        Assert.Empty(YouthCups.EventsIn(2026)); // the first summer of a career has none before 2027
        Assert.All(u19.Concat(u18), e => Assert.True(e.Start.Month is >= 6 and <= 8));
        Assert.True(CallUps.IsBeforeJumpKey("U192027") && CallUps.IsBeforeJumpKey("U18AM2028"));
        Assert.Equal("U19 World Cup 2027", YouthCups.ShortName(u19[0].Name));
    }

    [Fact]
    public void The_u19_field_is_sixteen_twelves_under_the_limit_from_prospects_college_and_academies_and_the_same_on_every_look()
    {
        var s = NewCareer();
        var ev = YouthCups.EventsIn(2027).Single();
        var field = YouthCups.FieldOf(s, ev);
        Assert.Equal(YouthCups.U19Teams, field.Count);
        foreach (var (zone, quota) in YouthCups.U19Quota) Assert.True(field.Count(t => t.Nation.Zone == zone) >= Math.Min(quota, 1));
        Assert.All(field.SelectMany(t => t.Squad), x => Assert.True(YouthCups.Eligible(x.Player, 2027, 19), $"{x.Player.Name} born {x.Player.BirthDate.Year}"));
        // The USA's twelve is real: high-school prospects and college players, no academy.
        var usa = field.Single(t => t.Nation.Code == "USA");
        Assert.DoesNotContain(usa.Squad, x => YouthCups.IsAcademy(x.Player.Id));
        var hs = s.World.College!.Prospects.Select(p => p.Id).ToHashSet();
        Assert.Contains(usa.Pool, x => hs.Contains(x.Player.Id));
        // A small basketball nation's pool is made up by its federation's academy, named for the nation.
        var academy = field.SelectMany(t => t.Squad.Where(x => YouthCups.IsAcademy(x.Player.Id)).Select(x => (t, x))).ToList();
        Assert.NotEmpty(academy);
        Assert.All(academy, a => Assert.Equal(a.t.Nation.Code, NationalTeams.NationOf(a.x.Player.Nationality)?.Code));
        // Nothing joins the world, and the same field comes back.
        Assert.All(academy, a => Assert.Null(s.AnyPlayer(a.x.Player.Id)));
        var again = YouthCups.FieldOf(s, ev);
        Assert.Equal(field.Select(t => t.Nation.Code + ":" + string.Join(",", t.Squad.Select(x => x.Player.Id))),
            again.Select(t => t.Nation.Code + ":" + string.Join(",", t.Squad.Select(x => x.Player.Id))));
        _out.WriteLine(string.Join(", ", field.Select(t => $"{t.Nation.Code} {t.Strength:0}")));
    }

    [Fact]
    public void A_youth_event_is_played_on_its_own_stream_and_writes_nothing_to_the_world()
    {
        var s = NewCareer();
        string Snapshot() => string.Join(";", s.World.College!.Players.Concat(s.League.Teams.SelectMany(t => t.Roster)).Concat(s.World.Clubs.SelectMany(t => t.Roster))
            .OrderBy(p => p.Id).Select(p => $"{p.Id}:{p.CurrentAbility}:{p.Morale}:{p.Injury?.Name}:{p.InjuryHistory.Count}:{p.International?.Reason}"));
        var before = Snapshot();
        var ev = YouthCups.EventsIn(2027).Single();
        var a = YouthCups.Play(s, ev)!;
        var b = YouthCups.Play(s, ev)!;
        Assert.Equal(before, Snapshot());
        Assert.Equal(YouthCups.U19Kind, a.Kind);
        Assert.NotNull(a.Final);
        Assert.Equal(a.Games.Select(g => $"{g.Home}{g.HomePts}-{g.AwayPts}{g.Away}"), b.Games.Select(g => $"{g.Home}{g.HomePts}-{g.AwayPts}{g.Away}"));
        Assert.Equal("U19 World Cup 2027", a.Short);
        // The U18 championships: every zone with six nations plays, each its own zone's teams only.
        var u18 = YouthCups.EventsIn(2028).Select(e => (e, rec: YouthCups.Play(s, e))).ToList();
        Assert.Contains(u18, x => x.rec != null);
        foreach (var (e, rec) in u18.Where(x => x.rec != null))
            Assert.All(rec!.Teams, t => Assert.Equal(YouthCups.ZoneOf(e), NationalTeams.ByCode(t.Code)!.Zone));
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void The_summer_jump_plays_the_youth_event_keeps_its_record_and_posts_the_story()
    {
        var s = NewCareer();
        s.PlayInternationalOverSummer(new DateOnly(2027, 5, 8), new DateOnly(2027, 10, 14));
        var rec = Assert.Single(s.World.International.YouthCups);
        Assert.Equal(2027, rec.Year);
        Assert.Empty(rec.Injuries);
        Assert.Contains(s.Inbox, m => m.Title.StartsWith("U19 World Cup 2027:") && m.Body.Contains("under-19 twelves") && m.Body.Contains("born in 2008 or later"));
        // Played once: a second jump over the same summer adds nothing.
        s.PlayInternationalOverSummer(new DateOnly(2027, 5, 8), new DateOnly(2027, 10, 14));
        Assert.Single(s.World.International.YouthCups);
    }

    [Fact]
    public void The_national_coach_picks_the_u19_twelve_from_under_19s_prospects_included_and_it_plays_as_named()
    {
        var s = NewCareer();
        Coach(s, "USA");
        var seniors = s.NationalJobState.Picks.ToList();
        SummerOf(s, 2027);

        Assert.True(s.BeforeJumpCallUpStep());
        var cu = s.MyCallUp!;
        Assert.Equal(19, cu.AgeLimit);
        Assert.False(cu.Youth); // not the U23 side
        Assert.True(cu.BeforeJump && cu.Summer);
        Assert.Equal("U192027", cu.Key);
        var pool = s.CallUpPool()!;
        Assert.All(pool, x => Assert.True(YouthCups.Eligible(x.Player, 2027, 19)));
        var hs = s.World.College!.Prospects.Select(p => p.Id).ToHashSet();
        Assert.Contains(pool, x => hs.Contains(x.Player.Id));
        Assert.Contains(s.Inbox, m => m.Title.Contains("U19 World Cup 2027") && m.Body.Contains("under-19s can be called up"));
        var senior = s.AnyPlayer(seniors.First(id => !YouthCups.Eligible(s.AnyPlayer(id)!, 2027, 19)))!;
        Assert.Equal("Over 19", s.CallUpBlocked(senior, null));

        // The coach names a twelve the federation wouldn't: the twelve best high-school prospects only.
        var mine = pool.Where(x => hs.Contains(x.Player.Id)).Take(NationalTeams.SquadSize).Select(x => x.Player.Id).ToList();
        foreach (var id in mine) Assert.Null(s.ToggleCallUpPick(id));
        // Review: a youth twelve never dresses the senior nation (its picks, the federation's view of the seniors).
        Assert.Equal(seniors, s.NationalJobState.OverridesFor(window: false)!["USA"]);
        Assert.Null(s.NationalJobState.StandbyFor(window: false));
        Assert.Null(s.ConfirmCallUp());
        int lines = s.NationalJobState.CallUpLines.Count;
        Assert.False(s.BeforeJumpCallUpStep()); // named, and nothing else this summer: the summer goes on
        Assert.True(cu.Final);
        Assert.Equal(lines, s.NationalJobState.CallUpLines.Count); // a youth call-up moves no morale
        Assert.Equal(seniors, s.NationalJobState.Picks); // the senior twelve stands
        Assert.Null(s.NationalJobState.U23Picks);
        Assert.Equal(mine.OrderBy(i => i), s.NationalJobState.EventTwelves!["U192027"].OrderBy(i => i));

        var rec = YouthCups.Play(s, YouthCups.EventsIn(2027).Single(), picks: s.NationalJobState.EventPicks("U192027"))!;
        Assert.Equal(mine.OrderBy(i => i), rec.Teams.Single(t => t.Code == "USA").Squad.OrderBy(i => i));
    }

    [Fact]
    public void A_european_coach_gets_the_u23_nations_cup_then_the_u18_eurobasket_in_one_summer()
    {
        U23Cup.EligibleShift = 4; // a new 2026 world has no 2030 under-23s yet
        try
        {
            var s = NewCareer();
            var u23 = U23Cup.FieldOf(s, 2030).Select(t => t.Nation.Code).ToHashSet();
            var eu = YouthCups.EventsIn(2030).Single(e => e.Name.Contains("EuroBasket"));
            var code = YouthCups.FieldOf(s, eu).Select(t => t.Nation.Code).First(u23.Contains);
            Coach(s, code);
            SummerOf(s, 2030);

            Assert.True(s.BeforeJumpCallUpStep());
            Assert.Equal(CallUps.U23Key(2030), s.MyCallUp!.Key); // the U23 Nations Cup (mid-July) comes first...
            Assert.True(s.MyCallUp.Youth);
            Assert.True(s.BeforeJumpCallUpStep()); // ...named by the assistant, then the U18 EuroBasket (late July) opens
            Assert.Equal(YouthCups.KeyOf(eu), s.MyCallUp!.Key);
            Assert.Equal(18, s.MyCallUp.AgeLimit);
            Assert.False(s.BeforeJumpCallUpStep()); // both named: the summer goes on
            Assert.Equal(NationalTeams.SquadSize, s.NationalJobState.EventTwelves![YouthCups.KeyOf(eu)].Count);
            Assert.Equal(NationalTeams.SquadSize, s.NationalJobState.EventTwelves[CallUps.U23Key(2030)].Count);
            // Never the Americas' or Asia's championship for a European nation.
            Assert.DoesNotContain(s.Inbox, m => m.Title.Contains("U18 AmeriCup") || m.Title.Contains("U18 Asia Cup"));
        }
        finally { U23Cup.EligibleShift = 0; }
    }
}
