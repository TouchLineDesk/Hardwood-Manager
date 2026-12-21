using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.NationalCups;

/// <summary>
/// L11 part 3 (run 499): your National Cup tie is a game day like any other: on the Schedule page (and the next-game card), dressed
/// as the cup's, and played live when the day is played live. Watching it moves no other random number: the other ties of the
/// round are the same whether yours was watched or simulated.
/// </summary>
public class NationalCupLiveTests
{
    private readonly ITestOutputHelper _out;
    public NationalCupLiveTests(ITestOutputHelper output) => _out = output;

    /// <summary>A tier-4 career on seed 31 run to the morning of its first cup tie.</summary>
    private static GameSession ToTieMorning(string path)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        int myId = world[UsaPyramid.Tier4].Clubs[5].Id;
        var s = GameSession.NewGame(31, myId, path);
        int guard = 0;
        while (s.MyNationalCupTieToday == null && guard++ < 120) s.AdvanceDay();
        Assert.NotNull(s.MyNationalCupTieToday);
        return s;
    }

    [Fact]
    public void Your_tie_is_on_the_schedule_and_plays_live_without_moving_the_other_ties()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run499-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var live = ToTieMorning(Path.Combine(dir, "live.hwsave"));
            var tie = live.MyNationalCupTieToday!;
            _out.WriteLine($"{live.Today:yyyy-MM-dd} {NationalCup.Rounds[tie.Round]}: {tie.HomeId} v {tie.AwayId}");

            // The Schedule page and the next-game card know it.
            Assert.True(live.HumanPlaysToday);
            var next = live.NextMyGame!;
            Assert.Equal(live.Today, next.Date);
            Assert.Equal(NationalCup.Name, next.Competition);
            Assert.Equal(NationalCup.Rounds[tie.Round], next.Stage);
            Assert.Equal(NationalCup.Name, next.Group);
            Assert.Equal("NAT CUP", live.BrandFor(next).Small);
            // The lower rounds are the home club's local broadcast (review); the cup's slot from the NBA's rounds.
            Assert.NotEqual(Hardwood.Core.Presentation.BroadcastKind.Cup, live.BroadcastFor(next).Kind);

            // The same morning on a twin that never watches.
            var sim = ToTieMorning(Path.Combine(dir, "sim.hwsave"));
            Assert.Equal(live.Today, sim.Today);

            // Played live: the cup's brand, the tip line, then the result and its message.
            var (game, played) = live.BeginLiveDay();
            Assert.NotNull(game);
            Assert.Same(tie, live.LiveNationalCup);
            var home = live.FindTeam(tie.HomeId)!; var away = live.FindTeam(tie.AwayId)!;
            Assert.Equal("NAT CUP", live.BrandTonight(home, away).Small);
            Assert.StartsWith($"{NationalCup.Name}, the {NationalCup.Word(tie.Round)}.", live.NationalCupTip(live.HumanTeam));
            game!.Finish();
            live.FinishLiveDay(game, played);
            Assert.True(tie.Played);
            Assert.Null(live.LiveNationalCup);
            Assert.NotNull(tie.Result);
            Assert.NotNull(tie.TopScorer);
            Assert.Contains(live.Inbox, m => m.Title.StartsWith($"{NationalCup.Name} {NationalCup.Word(tie.Round)}: W ") || m.Title.StartsWith($"{NationalCup.Name} {NationalCup.Word(tie.Round)}: L "));
            var mine = live.MyGames().Single(g => g.Competition == NationalCup.Name && g.Date == tie.Date);
            Assert.True(mine.Played);
            Assert.Same(tie.Result, mine.Result);

            // The twin plays its day without watching.
            sim.AdvanceDay();
            var a = live.NationalCupNow!; var b = sim.NationalCupNow!;
            var others = a.RoundTies(tie.Round).Where(t => !t.Has(live.HumanTeam.Id) && t.Played).ToList();
            Assert.NotEmpty(others);
            foreach (var t in others)
            {
                var u = b.Ties.Single(x => x.Round == t.Round && x.HomeId == t.HomeId && x.AwayId == t.AwayId);
                Assert.Equal((t.HomePoints, t.AwayPoints), (u.HomePoints, u.AwayPoints));
            }
            // The round settles the same way on both: told once, and the next round drawn once it's all played.
            Assert.Equal(b.RoundDone, a.RoundDone);
            Assert.Equal(b.RoundsDrawn, a.RoundsDrawn);
            Assert.Equal(sim.Inbox.Count(m => m.Title.StartsWith($"The {NationalCup.Name}: the {NationalCup.Word(tie.Round)}")),
                live.Inbox.Count(m => m.Title.StartsWith($"The {NationalCup.Name}: the {NationalCup.Word(tie.Round)}")));

            // A save keeps the score and the box score.
            live.SaveNow();
            var back = GameSession.Load(Path.Combine(dir, "live.hwsave"));
            var again = back.MyGames().Single(g => g.Competition == NationalCup.Name && g.Date == tie.Date);
            Assert.Equal((mine.Us, mine.Them), (again.Us, again.Them));
            // ... and the box score (the bug finder's reload found it gone before the fix).
            Assert.NotNull(again.Result);
            Assert.Equal(mine.Result!.Home.Lines.Sum(l => l.Points), again.Result!.Home.Lines.Sum(l => l.Points));
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    [Fact]
    public void A_cup_final_reaches_the_brand_names_and_the_round_logo_names()
    {
        var b = Hardwood.Core.Presentation.CompetitionBrand.NationalCup();
        Assert.Equal(NationalCup.Name, b.Title);
        Assert.Contains(NationalCup.Name, b.Names.Split('|'));
        Assert.Contains(Hardwood.Core.Presentation.CompetitionBrand.Files().SelectMany(f => f.Names), n => n.Contains(NationalCup.Name));
    }
}
