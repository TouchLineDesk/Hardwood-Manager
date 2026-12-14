using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.International;

/// <summary>
/// Danny's note `danny-pick-every-squad-dec12`, part 2: "The U23 side keeps its own saved tactic/rotation/captain, separate from
/// the senior team's, and the Club/Nation switch reaches it (Club / Nation / U23, shown only in a U23 summer or while a U23 call-up
/// is open) … Old saves load with no U23 picks."
/// </summary>
/// <remarks>Shares <see cref="Run213InternationalDutyTests"/>' collection: it sets <see cref="U23Cup.EligibleShift"/>.</remarks>
[Collection(nameof(Run213InternationalDutyTests))]
public class U23SideTests
{
    private readonly ITestOutputHelper _out;
    public U23SideTests(ITestOutputHelper output) => _out = output;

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

    private static void SummerOf(GameSession s, int year)
    {
        s.League.Season = year;
        typeof(GameSession).GetProperty(nameof(GameSession.Today))!.SetValue(s, new DateOnly(year, 5, 8));
        typeof(GameSession).GetProperty(nameof(GameSession.Phase))!.SetValue(s, SessionPhase.Offseason);
        // Run 430: this summer's youth events count as named (YouthPipelineTests covers them).
        if (s.NationalJobState.Code != null)
            foreach (var ev in YouthCups.EventsIn(year)) (s.NationalJobState.EventTwelves ??= new())[YouthCups.KeyOf(ev)] = new();
    }

    [Fact]
    public void The_u23_side_keeps_its_own_tactic_rotation_and_captains_and_the_cup_plays_with_them()
    {
        U23Cup.EligibleShift = 4; // a new 2026 world has no 2030 under-23s yet: count ages as in 2026
        try
        {
            var s = NewCareer();
            string code = U23Cup.FieldOf(s, 2030)[0].Nation.Code;
            Coach(s, code);
            Assert.False(s.U23SwitchOpen); // not a U23 summer: no third side
            Assert.Null(s.U23Side);

            SummerOf(s, 2030);
            Assert.True(s.U23SwitchOpen); // a U23 summer with the nation in the field: the U23 button shows
            var side = s.U23Side!;
            Assert.Equal(GameSession.U23SideId, side.Id);
            Assert.All(side.Roster, p => Assert.True(U23Cup.Eligible(p, 2030)));
            Assert.Null(s.U23SetupNow); // only looked at: nothing saved, the engine's own plan as before

            // The call-up opens; the side shows the twelve named there.
            Assert.True(s.BeforeJumpCallUpStep());
            Assert.True(s.U23SwitchOpen);
            var pool = s.CallUpPool()!;
            var cu = s.MyCallUp!;
            foreach (var id in cu.Twelve.ToList()) s.ToggleCallUpPick(id);
            var mine = pool.OrderBy(x => x.Player.CurrentAbility).ThenBy(x => x.Player.Id).Take(NationalTeams.SquadSize).Select(x => x.Player.Id).ToList();
            foreach (var id in mine) Assert.Null(s.ToggleCallUpPick(id));
            side = s.U23Side!;
            Assert.Equal(mine.OrderBy(i => i), side.Roster.Select(p => p.Id).OrderBy(i => i));

            // Edit the U23 side: system, pace, a captain. The senior side doesn't move.
            var senior = s.NationalSide!;
            var seniorTactic = Hardwood.Core.Persistence.SaveFile.ToJson(senior.Tactic);
            side.Tactic.Pace = 120;
            side.Tactic.System = side.Tactic.System == OffensiveSystem.Motion ? OffensiveSystem.PickAndRoll : OffensiveSystem.Motion;
            var captain = side.Roster[0];
            Assert.Contains("U23", s.ToggleNationalCaptain(captain, side));
            Assert.Contains(captain.Id, side.CaptainIds);
            Assert.DoesNotContain(captain.Id, s.NationalSide!.CaptainIds);
            var u23 = s.U23SetupNow!;
            Assert.Equal(120, u23.Tactic.Pace);
            Assert.Contains(captain.Id, u23.Captains);
            Assert.Equal(seniorTactic, Hardwood.Core.Persistence.SaveFile.ToJson(s.NationalSide!.Tactic));
            Assert.True(s.NationalSetupNow == null || !ReferenceEquals(s.NationalSetupNow, u23));

            // Saved and reloaded with the job's JSON.
            var json = Hardwood.Core.Persistence.SaveFile.ToJson(s.NationalJobState);
            Assert.Contains("U23Setup", json);
            var back = Hardwood.Core.Persistence.SaveFile.FromJson<NationalCoaching>(json)!;
            Assert.Equal(120, back.U23Setup!.Tactic.Pace);
            Assert.Contains(captain.Id, back.U23Setup.Captains);

            // The cup plays the same draw with and without the plan; with it, the coach's side wears it (the games differ).
            var plain = U23Cup.Play(s, 2030, picks: s.NationalJobState.EventPicks(CallUps.U23Key(2030)) ?? new Dictionary<string, IReadOnlyCollection<int>> { [code] = mine })!;
            var dressed = U23Cup.Play(s, 2030, picks: new Dictionary<string, IReadOnlyCollection<int>> { [code] = mine }, setup: u23, setupCode: code)!;
            Assert.Equal(plain.Teams.Select(t => t.Code), dressed.Teams.Select(t => t.Code)); // field and seeding untouched
            Assert.NotEqual(Hardwood.Core.Persistence.SaveFile.ToJson(plain), Hardwood.Core.Persistence.SaveFile.ToJson(dressed));
            _out.WriteLine($"{code}: plain {Placing(plain, code)}, with the U23 plan {Placing(dressed, code)}");

            // Confirmed and played at the jump: the switch closes once the cup is in the record.
            Assert.Null(s.ConfirmCallUp());
            Assert.False(s.BeforeJumpCallUpStep());
            s.PlayInternationalOverSummer(new DateOnly(2030, 5, 8), new DateOnly(2030, 10, 14));
            Assert.Single(s.World.International.U23Cups);
            Assert.False(s.U23SwitchOpen);
            Assert.Null(s.U23Side);
            Assert.NotNull(s.NationalJobState.U23Setup); // kept for the next U23 summer
        }
        finally { U23Cup.EligibleShift = 0; }
    }

    [Fact]
    public void A_nation_out_of_the_field_gets_no_u23_side_and_an_older_save_has_no_u23_setup()
    {
        U23Cup.EligibleShift = 4;
        try
        {
            var s = NewCareer();
            var field = U23Cup.FieldOf(s, 2030).Select(t => t.Nation.Code).ToHashSet();
            string code = NationalTeams.Ranked(s).First(t => t.Rank > 0 && !field.Contains(t.Nation.Code)).Nation.Code;
            Coach(s, code);
            SummerOf(s, 2030);
            Assert.False(s.U23SwitchOpen);
            Assert.Null(s.U23Side);
            SummerOf(s, 2031); // no U23 Nations Cup this summer
            Assert.False(s.U23SwitchOpen);

            Assert.DoesNotContain("U23Setup", Hardwood.Core.Persistence.SaveFile.ToJson(s.NationalJobState));
            var old = Hardwood.Core.Persistence.SaveFile.FromJson<NationalCoaching>("{\"Code\":\"ESP\",\"Name\":\"Spain\"}")!;
            Assert.Null(old.U23Setup);
        }
        finally { U23Cup.EligibleShift = 0; }
    }

    private static string Placing(WorldCupRecord rec, string code) =>
        rec.Gold == code ? "gold" : rec.Silver == code ? "silver" : rec.Bronze == code ? "bronze" : "no medal";
}
