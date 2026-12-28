using Hardwood.Core.Engine;
using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Engine;

/// <summary>
/// S3 part 3 (run 506; Danny, Dec 21: "Fatigue needs to be a mechanic throughout the game"): national games are dated for
/// tiredness. A summer tournament starts its players fresh and each game's minutes carry to the next (a semi-final the day after
/// a quarter-final is played on tired legs), yet replaying the tournament (as the national coach's next game is looked up) plays
/// it the same; a window game's twelve carry their clubs' legs in and the night's minutes out. No injury is rolled in a national
/// game (as before).
/// </summary>
public class NationalTirednessTests
{
    private readonly ITestOutputHelper _out;
    public NationalTirednessTests(ITestOutputHelper output) => _out = output;

    private static GameSession NewCareer()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var me = world.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech"));
        return GameSession.NewGame(31, me.Id, null);
    }

    private static List<Player> Squads(GameSession s, WorldCupRecord rec) =>
        rec.Teams.SelectMany(t => t.Squad).Distinct().Select(id => s.AnyPlayer(id)).OfType<Player>().ToList();

    [Fact]
    public void A_world_cup_carries_its_minutes_game_to_game_and_replays_the_same()
    {
        var s = NewCareer();
        int hurt = s.League.Teams.SelectMany(t => t.Roster).Count(p => p.Injury != null);
        var rec = WorldCup.Play(s, 2027)!;
        var men = Squads(s, rec);
        var after = men.ToDictionary(p => p.Id, p => (p.Tired, p.TiredOn, p.TiredTip));
        var again = WorldCup.Play(s, 2027)!;
        Assert.Equal(rec.Games.Select(g => (g.Home, g.Away, g.HomePts, g.AwayPts)), again.Games.Select(g => (g.Home, g.Away, g.HomePts, g.AwayPts)));
        Assert.All(men, p => Assert.Equal(after[p.Id], (p.Tired, p.TiredOn, p.TiredTip)));   // a replay leaves the same legs
        Assert.Equal(hurt, s.League.Teams.SelectMany(t => t.Roster).Count(p => p.Injury != null));   // no injury rolled

        // The finalists' men played on Sep 12, and the ones who played the day before the final carried it in.
        var final = new DateOnly(2027, 9, 12);
        var finalists = rec.Teams.Where(t => t.Code == rec.Gold || t.Code == rec.Silver).SelectMany(t => t.Squad).ToHashSet();
        var played = men.Where(p => finalists.Contains(p.Id) && p.TiredOn == final).ToList();
        Assert.True(played.Count >= 14, $"most of the finalists' men played the final ({played.Count})");
        // An earlier game still in the legs at the tip of a man's last one. (Run 565: of anyone at the tournament, was of a finalist: the two days before the
        // final are enough when the semi-final was won early and the starters sat.)
        Assert.Contains(men, p => p.TiredTip > 0.02);
        _out.WriteLine($"final: {played.Count} men; carried in up to {played.Max(p => p.TiredTip):0.000} ({men.Max(p => p.TiredTip):0.000}, {men.Count(p => p.TiredTip > 0.02)} men over 0.02, at the tournament), left with up to {played.Max(p => p.Tired):0.000}");

        // The carry decides games: with tiredness off, the same draws give a different tournament somewhere.
        var off = EngineConfig.Default; off.TirednessCarries = false;
        var fresh = WorldCup.Play(s, 2027, new GameSimulator(off))!;
        int differ = rec.Games.Zip(fresh.Games).Count(x => (x.First.HomePts, x.First.AwayPts) != (x.Second.HomePts, x.Second.AwayPts));
        _out.WriteLine($"{differ} of {rec.Games.Count} scores differ with tiredness off");
        Assert.True(differ > 0);
    }

    [Fact]
    public void A_window_game_carries_the_twelves_club_legs_in_and_its_minutes_out()
    {
        var s = NewCareer();
        while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
        var job = s.NationalJobState;
        Assert.NotEmpty(job.Offers);
        Assert.True(s.AcceptNationalOffer(job.Offers[0].Code));
        var nov = FibaCalendar.InYear(2026).First(e => e.Kind == FibaEventKind.Window && e.Start.Month == 11);
        int checkedGames = 0;
        while (s.Today <= nov.End && checkedGames == 0)
        {
            if (s.MyNationalGameToday is { } f && !s.ClubPlaysToday)
            {
                var (game, played) = s.BeginLiveDay();
                Assert.NotNull(game);
                var day = s.Today;
                // A man who played for his club in the last days comes in with it (below full energy at the tip).
                var all = game!.Result.Home.Team.Roster.Concat(game.Result.Away.Team.Roster).ToList();
                int carried = all.Count(p => Tiredness.At(p, day, EngineConfig.Default) > 0);
                s.FinishLiveDay(game, played);
                var ran = game.Result.Home.Lines.Concat(game.Result.Away.Lines).Where(l => l.Seconds > 0).ToList();
                Assert.NotEmpty(ran);
                Assert.All(ran, l => Assert.Equal(day, l.Player.TiredOn));
                Assert.All(ran.Where(l => l.Minutes >= 20), l => Assert.True(l.Player.Tired > 0.05, $"{l.Player.Name} {l.Minutes:0} min: {l.Player.Tired:0.000}"));
                Assert.Empty(game.Result.Injuries);
                _out.WriteLine($"{f.Home} v {f.Away} {day}: {carried} of {all.Count} came in tired; {ran.Count} carry it out");
                checkedGames++;
                continue;
            }
            s.AdvanceDay();
        }
        Assert.Equal(1, checkedGames);
    }
}
