using Hardwood.Core.International;
using Hardwood.Core.Season;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>N3b (run 327, `claude/national-team-manager-plan.md`): your nation's summer tournament games can be played live.
/// Once the tournament holds the summer, <see cref="GameSession.BeginTournamentGame"/> starts your next game on its day and seed;
/// finishing it keeps it as a coached game (live, with both sides' lines), saves, and tells you the next game. The International
/// page's card reads your group's table so far, your results and the next game.</summary>
public class Run327TournamentLiveTests
{
    private readonly ITestOutputHelper _out;
    public Run327TournamentLiveTests(ITestOutputHelper output) => _out = output;

    /// <summary>A Virginia Tech career (seed 31) coaching a nation of the 2027 World Cup, held at the tournament's opener.</summary>
    internal static (GameSession S, CupTeam Nation) HeldAtTheOpener(string? save, string? code = null)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var me = world.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech"));
        var s = GameSession.NewGame(31, me.Id, save);
        while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
        Assert.True(s.AcceptNationalOffer(s.NationalJobState.Offers[0].Code));
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && guard++ < 400) s.AdvanceDay();
        while (s.Offseason!.Phase != OffseasonPhase.FreeAgency && guard++ < 1200) s.AdvanceOffseason();
        var field = WorldCup.Play(s, 2027)!.Teams;
        var nation = code == null ? field[3] : field.First(t => t.Code == code);
        var job = s.NationalJobState;
        job.Code = nation.Code; job.Name = nation.Name; job.Picks.Clear(); job.Games.Clear();
        // N1 (run 577): with a plan of its own, so a game teaches the nation the same live, by the assistant and after a reload.
        job.Setup = new NationalSetup { Tactic = new Hardwood.Core.Model.Tactic { Auto = false, KeepSystem = true, System = Hardwood.Core.Model.OffensiveSystem.Motion } };
        s.AdvanceOffseason(); // free agency closes; the World Cup opens and holds the summer
        // Run 430: the U19 World Cup (late June) comes first: its call-up opens, and the next step names the assistant's twelve.
        while (!s.InSummerTournament && guard++ < 1210) s.AdvanceOffseason();
        Assert.True(s.InSummerTournament);
        return (s, nation);
    }

    [Fact]
    public void Your_tournament_game_plays_live_on_its_day_and_is_kept()
    {
        var dir = Path.Combine(Path.GetTempPath(), "hw-run327-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "career.hwsave");
            var (s, nation) = HeldAtTheOpener(path);
            var job = s.NationalJobState;
            var day = s.SummerNextGameDay!.Value;

            // The International card before the first game: the group at 0-0, no results, the next game named.
            var card = s.MySummerTournament!;
            Assert.Equal("World Cup 2027", card.Title);
            Assert.StartsWith("Group ", card.Group);
            Assert.Equal(4, card.Table.Count);
            Assert.Single(card.Table, r => r.Mine && r.Code == nation.Code);
            Assert.All(card.Table, r => Assert.Equal(0, r.Won + r.Lost));
            Assert.Empty(card.Results);
            Assert.Equal(day, card.Next!.Day);
            _out.WriteLine($"{card.Title} {card.Group}: next {card.NextOpponent} {card.Next.Day}");

            // A copy frozen at the opener plays the same game with the assistant (Watch games off).
            SqliteConnection.ClearAllPools();
            var copy = Path.Combine(dir, "assistant.hwsave");
            File.Copy(path, copy);
            var b = GameSession.Load(copy);

            var live = s.BeginTournamentGame();
            Assert.NotNull(live);
            Assert.Equal(day, s.Today);
            Assert.NotNull(s.LiveNational);
            Assert.Equal("World Cup 2027", s.LiveTournamentTitle);
            Assert.Contains(nation.Code, new[] { live!.Result.Home.Team.Abbreviation, live.Result.Away.Team.Abbreviation });
            live.Finish();
            s.FinishLiveDay(live, new());
            Assert.Null(s.LiveNational);
            Assert.Null(s.LiveTournamentTitle);
            var g = Assert.Single(job.Games);
            Assert.True(g.Live);
            Assert.Equal(day, g.Day);
            Assert.NotEmpty(g.Lines!);
            Assert.Equal(live.Result.Home.Points, g.HomePts);
            Assert.Equal(day, s.Inbox[0].Date);
            Assert.Contains(g.Won(nation.Code) ? " beat " : " lost to ", s.Inbox[0].Title);
            _out.WriteLine($"{s.Inbox[0].Title}\n  {s.Inbox[0].Body}");

            // The assistant's game on the same seed, with nobody touching the live one, ends the same.
            b.AdvanceOffseason();
            var bg = Assert.Single(b.NationalJobState.Games);
            _out.WriteLine($"live {g.HomePts}-{g.AwayPts}, assistant {bg.HomePts}-{bg.AwayPts}");
            Assert.Equal((g.HomePts, g.AwayPts), (bg.HomePts, bg.AwayPts));
            Assert.False(bg.Live);
            double[] Known(GameSession x) => x.NationalSetupNow!.Tactic.SystemFamiliarity!;
            Assert.True(Known(s)[(int)Hardwood.Core.Model.OffensiveSystem.Motion] > Hardwood.Core.Engine.Familiarity.OffCentre);
            Assert.Equal(Known(s), Known(b));

            // The card after it: your result, and the group's first day in the table.
            card = s.MySummerTournament!;
            var res = Assert.Single(card.Results);
            Assert.True(res.Live);
            var mine = card.Table.Single(r => r.Mine);
            Assert.Equal(1, mine.Won + mine.Lost);
            Assert.Equal(card.Table.Sum(r => r.Won), card.Table.Sum(r => r.Lost));
            Assert.Equal(card.Table.Count, card.Table.Sum(r => r.Won + r.Lost)); // two games each day of a group of four
            foreach (var r in card.Table) _out.WriteLine($"  {r.Code} {r.Won}-{r.Lost} {r.Diff:+0;-0;0}{(r.Mine ? " *" : "")}");

            // Saved at once: a reload has the live game.
            SqliteConnection.ClearAllPools();
            var after = Path.Combine(dir, "after.hwsave");
            File.Copy(path, after);
            var back = GameSession.Load(after);
            Assert.Equal(job.Games.Select(x => x with { Lines = null }), back.NationalJobState.Games.Select(x => x with { Lines = null }));
            Assert.Equal(s.SummerNextGameDay, back.SummerNextGameDay);
            Assert.Equal(s.Today, back.Today);
            Assert.Equal(Known(s), Known(back));
            back.AdvanceOffseason(); b.AdvanceOffseason();   // the next game, with what the first one taught them
            Assert.Equal((b.NationalJobState.Games[1].HomePts, b.NationalJobState.Games[1].AwayPts), (back.NationalJobState.Games[1].HomePts, back.NationalJobState.Games[1].AwayPts));
            Assert.Equal(Known(b), Known(back));

            // Play the rest with the assistant: the World Cup keeps your live score.
            int guard = 0;
            while (s.Phase == SessionPhase.Offseason && guard++ < 50) s.AdvanceOffseason();
            var cup = Assert.Single(s.World.International.WorldCups);
            var first = cup.Games.First(x => x.Home == nation.Code || x.Away == nation.Code);
            Assert.Equal((g.Home, g.Away, g.HomePts, g.AwayPts), (first.Home, first.Away, first.HomePts, first.AwayPts));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}
