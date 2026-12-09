using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 274, H303 and H304 (hunt 44; Houston Mustangs, finder `gleague` 9, May 2027):
/// H303: run 271's "waits for NBA offers" line read the NBA's live level, which moved inside the summer as clubs let their
/// expiring players go and refilled (113.6 in re-signing, 110.0 in free agency), so Jalen Smith (CA 111) "Asks $2.79M × 3 ·
/// Fits your budget" in re-signing and waited in free agency. The level is now read once as the summer starts and kept (saved).
/// H304: with a full roster the talks panel said "Your roster is full (15/15). Release someone first." of Ajay Mitchell, who
/// waits for the NBA: a release (which can't be undone) wouldn't have helped. The reason a free place wouldn't fix comes first.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run274SummerLevelTests
{
    private readonly ITestOutputHelper _out;
    public Run274SummerLevelTests(ITestOutputHelper o) => _out = o;

    private static GameSession Houston(string? path)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(9);
        var club = world[UsaPyramid.Tier2].Clubs.First(t => t.Id == 5018)   /* Houston's club, a G League team since run 376 */;
        var s = GameSession.NewGame(9, club.Id, path);
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && guard++ < 700) s.AdvanceDay();
        Assert.Equal(OffseasonPhase.ReSigning, s.Offseason!.Phase);
        return s;
    }

    private static double Live(GameSession s) => s.World.Options(s.League.Teams[0].Roster[0])[0].Level;

    [Fact]
    public void The_nbas_level_holds_from_re_signing_to_free_agency_and_through_a_save()
    {
        var dir = Path.Combine(Path.GetTempPath(), "hw-run274-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "houston.hwsave");
            var s = Houston(path);
            double level = s.World.SummerTopLevel;
            double liveReSigning = Live(s);
            Assert.True(s.World.TopMarketOpen);
            Assert.InRange(level, 100, 125);
            // The hunt's player: at the summer's level, a free agent in the pool in re-signing.
            double line = level + ContractMarket.TopLeagueRampTo;   // review: the waiting line, whatever the ramp's end
            var waits = s.League.FreeAgents.Where(p => p.CurrentAbility >= line && p.CurrentAbility < line + 6).OrderBy(p => p.CurrentAbility).ThenBy(p => p.Id).ToList();
            var under = s.League.FreeAgents.Where(p => p.CurrentAbility >= line - 4 && p.CurrentAbility < line - 1).OrderBy(p => p.Id).ToList();
            _out.WriteLine($"summer level {level:0.0}, live in re-signing {liveReSigning:0.0}; waiting {waits.Count}, just under {under.Count}");
            Assert.NotEmpty(waits);
            Assert.All(waits, p => Assert.NotNull(s.WaitsForTopOffers(p)));
            Assert.All(under, p => Assert.Null(s.WaitsForTopOffers(p)));

            s.SaveNow();
            var r = GameSession.Load(path);
            Assert.Equal(level, r.World.SummerTopLevel);

            int guard = 0;
            while (s.Offseason!.Phase != OffseasonPhase.FreeAgency && guard++ < 10) s.AdvanceOffseason();
            double liveFreeAgency = Live(s);
            _out.WriteLine($"live in free agency {liveFreeAgency:0.0}");
            Assert.NotEqual(liveReSigning, liveFreeAgency, 1);   // the live level moved: the case this test is about
            Assert.Equal(level, s.World.SummerTopLevel);
            foreach (var p in s.League.FreeAgents.Where(p => p.CurrentAbility >= level - 4 && p.CurrentAbility < level + 6))
                Assert.Equal(p.CurrentAbility >= level + ContractMarket.TopLeagueRampTo, s.WaitsForTopOffers(p) != null);
            // Nothing in a step decides who waits but his ability: the same player waits in both steps.
            Assert.All(waits.Where(s.League.FreeAgents.Contains), p => Assert.NotNull(s.WaitsForTopOffers(p)));
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    // Review of the first CI run: a card (SummerCards' brushes) must be built on the UI thread (run 239's lesson).
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void A_full_roster_isnt_told_to_release_someone_for_a_player_who_wont_sign()
    {
        var s = Houston(null);
        int guard = 0;
        while (s.Offseason!.Phase != OffseasonPhase.FreeAgency && guard++ < 10) s.AdvanceOffseason();
        // Fill the roster to its maximum with free agents who'd come.
        var spare = s.League.FreeAgents.Where(p => p.CurrentAbility < 80).OrderBy(p => p.Id).ToList();
        int i = 0;
        while (!s.RosterFull && i < spare.Count)
        {
            var p = spare[i++];
            s.League.FreeAgents.Remove(p); p.TeamId = s.HumanTeam.Id; s.HumanTeam.Roster.Add(p);
            p.Contract = new Contract { Salary = s.League.Finance.MinSalary, Years = 1 };
        }
        Assert.True(s.RosterFull);
        // The hunt's Ajay Mitchell (CA 147): aiming higher than the G League.
        // Run 380: whether anyone in this summer's pool aims higher than your level follows the season the engine played
        // (after D83 A nobody does on this seed); when someone does, his reason is that, not the roster.
        var top = s.League.FreeAgents.Where(p => s.AimsHigher(p) != null).OrderByDescending(p => p.CurrentAbility).FirstOrDefault();
        _out.WriteLine(top == null ? "nobody aims higher this summer" : $"{top.Name} (CA {top.CurrentAbility}): {s.CannotTalk(top)}");
        if (top != null) Assert.Equal(s.AimsHigher(top), s.CannotTalk(top));
        // One who only waits for the NBA's offers.
        var star = s.League.FreeAgents.Where(p => s.World.WaitsForTopOffers(p) && s.AimsHigher(p) == null).OrderByDescending(p => p.CurrentAbility).First();
        string? why = s.CannotTalk(star);
        _out.WriteLine($"{star.Name} (CA {star.CurrentAbility}): {why}");
        Assert.NotNull(why);
        Assert.Contains("waiting for its offers", why);
        Assert.DoesNotContain("Release someone", why);
        // A player a free place would let you sign still gets the roster's reason.
        var fringe = s.League.FreeAgents.FirstOrDefault(p => s.CannotTalkWithRoom(p) == null);
        if (fringe != null) Assert.Equal(s.RosterFullReason, s.CannotTalk(fringe));
        // The card agrees: its chip names the deeper reason, not "Roster full".
        var card = Hardwood.Desktop.ViewModels.SummerCards.FreeAgent(s, star, s.Today, false, 0);
        Assert.Equal("Waits for " + Hardwood.Core.Names.Brand.TopShort, card.FitText);
    }
}
