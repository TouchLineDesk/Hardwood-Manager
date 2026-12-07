using Hardwood.Core.International;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// N4 (run 335, `claude/national-team-manager-plan.md`): club and country on the same day. A window game on a day your club plays
/// is a clash: by default you coach the club and your assistant the nation (as before N4); pick the nation and you coach it live
/// while your assistant takes the club's game. The choice is saved per game, left out of the save when there's none, and spent
/// once the window is played.
/// </summary>
public class Run335ClashTests
{
    private readonly ITestOutputHelper _out;
    public Run335ClashTests(ITestOutputHelper output) => _out = output;

    private static GameSession SpursWithFrance(string? save = null)
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var s = GameSession.NewGame(2026, league.Teams.First(t => t.Abbreviation == "SAS").Id, save);
        while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
        var job = s.NationalJobState;
        job.Offers.Clear();
        job.Offers.Add(new NationalOffer("FRA", "France", 1, s.Today, s.Today.AddDays(14)));
        Assert.True(s.AcceptNationalOffer("FRA"));
        return s;
    }

    private static FibaEvent November => FibaCalendar.InYear(2026).First(e => e.Kind == FibaEventKind.Window && e.Start.Month == 11);

    [Fact]
    public void A_clash_is_the_clubs_by_default_and_the_nations_when_you_pick_it()
    {
        var s = SpursWithFrance();
        // The draw holds from the call-up: the games named then are the games played.
        while (s.MyCallUp == null) s.AdvanceDay();
        Assert.Contains(s.World.International.Cycles, c => c.FirstWindow == Qualifying.KeyOf(November));
        var games = s.MyNationalWindowGames;
        foreach (var g in games) _out.WriteLine($"{g.Fixture.Day} {g.Fixture.Home}-{g.Fixture.Away} club: {g.Club?.Opponent.Abbreviation ?? "-"}");
        Assert.NotEmpty(games);
        Assert.All(games, g => Assert.True(g.Fixture.Day >= November.Start && g.Fixture.Day < November.End));
        var clashes = s.MyNationalClashes;
        Assert.True(clashes.Count >= 2, "the Spurs play on at least two of France's window days");
        Assert.All(clashes, g => Assert.False(g.CoachNation)); // the club's, as before N4

        // An idle day can't be chosen; a clash can, both ways.
        if (games.FirstOrDefault(g => !g.Clash) is { } idle)
            Assert.StartsWith("Your club doesn't play", s.ChooseClash(idle.Fixture, nation: true));
        var first = clashes[0]; var second = clashes[1];
        Assert.Contains("you coach France", s.ChooseClash(first.Fixture, nation: true));
        Assert.True(s.MyNationalClashes[0].CoachNation);
        Assert.Contains("you coach San Antonio;", s.ChooseClash(first.Fixture, nation: false));
        Assert.Empty(s.NationalJobState.CoachNation);
        s.ChooseClash(first.Fixture, nation: true);

        // The call-up message lists the clashes; the twelve's message (the day before the window) says who you coach.
        var called = s.Inbox.First(m => m.Title.StartsWith("France: ") && m.Title.Contains("the call-up for"));
        _out.WriteLine(called.Body);
        Assert.Contains("Same day as your club:", called.Body);
        while (s.Today < first.Fixture.Day) s.AdvanceDay();
        var twelve = s.Inbox.First(m => m.Title.StartsWith("France's twelve for"));
        _out.WriteLine(twelve.Body);
        Assert.Contains($"{first.Fixture.Day:MMM d}: {(first.Home ? "v" : "at")} {first.Opponent}", twelve.Body);
        Assert.Contains("you coach France", twelve.Body);
        Assert.Equal(first.Fixture, s.MyNationalGameToday);

        // The first clash: the nation goes live, the club's game is played by your assistant.
        Assert.NotNull(s.ClashToday);
        int before = s.MyRecord.Wins + s.MyRecord.Losses;
        var (live, played) = s.BeginLiveDay();
        Assert.NotNull(live);
        Assert.Equal(first.Fixture.Key, s.LiveNational?.Key);
        Assert.Contains(played, r => r.Home.Team == s.HumanTeam || r.Away.Team == s.HumanTeam);
        live!.Finish();
        s.FinishLiveDay(live, played);
        Assert.Equal(before + 1, s.MyRecord.Wins + s.MyRecord.Losses);
        Assert.Contains(s.NationalJobState.Games, g => g.Home == first.Fixture.Home && g.Away == first.Fixture.Away && g.Live);
        var asst = s.Inbox.First(m => m.Title.EndsWith("(your assistant)"));
        Assert.Contains("You were with France", asst.Body);

        // The second clash, left to the club: the club goes live and the assistant takes France.
        while (s.Today < second.Fixture.Day) s.AdvanceDay();
        (live, played) = s.BeginLiveDay();
        Assert.NotNull(live);
        Assert.Null(s.LiveNational);
        Assert.Contains(s.NationalJobState.Games, g => g.Home == second.Fixture.Home && g.Away == second.Fixture.Away && !g.Live);
        live!.Finish();
        s.FinishLiveDay(live, played);

        // Once the window is played the choice is spent.
        while (s.Today <= November.End) s.AdvanceDay();
        Assert.Empty(s.NationalJobState.CoachNation);
    }

    [Fact]
    public void The_choice_is_saved_and_left_out_when_there_is_none()
    {
        var json = Hardwood.Core.Persistence.SaveFile.ToJson(new NationalCoaching { Code = "FRA", Name = "France" });
        Assert.DoesNotContain("CoachNation", json);
        var dir = Path.Combine(Path.GetTempPath(), "hw-run335-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "career.hwsave");
            var s = SpursWithFrance(path);
            while (s.MyCallUp == null) s.AdvanceDay();
            var clash = s.MyNationalClashes[0];
            s.ChooseClash(clash.Fixture, nation: true);
            s.SaveNow();
            var copy = Path.Combine(dir, "copy.hwsave");
            File.Copy(path, copy);
            var back = GameSession.Load(copy);
            Assert.Equal(new[] { GameSession.ClashId(clash.Fixture) }, back.NationalJobState.CoachNation);
            Assert.True(back.MyNationalClashes[0].CoachNation);
            // Stepping down drops it.
            Assert.True(back.ResignNationalJob());
            Assert.Empty(back.NationalJobState.CoachNation);
            Assert.Empty(back.MyNationalWindowGames);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }
}
