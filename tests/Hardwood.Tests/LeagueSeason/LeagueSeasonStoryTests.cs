using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.LeagueSeason;

/// <summary>
/// Run 472 (USA depth plan L1, part 1; critic K80): a coach outside the NBA hears his own league's season. His league's champion
/// and its awards (MVP, Coach of the Year, All-league fives, leaders) are messages of their own; the NBA's All-Star Game, awards
/// night, third-place tournament and champions ride in his world digest.
/// </summary>
public class LeagueSeasonStoryTests
{
    private readonly ITestOutputHelper _out;
    public LeagueSeasonStoryTests(ITestOutputHelper output) => _out = output;

    private static GameSession Career(ulong seed, string key, string? path = null)
    {
        var world = GameSession.NewGame(seed, humanTeamId: 1, savePath: null).World;
        var club = world.Competitions.First(c => c.Key == key).Clubs.OrderBy(t => t.Id).First();
        return GameSession.NewGame(seed, club.Id, path);
    }

    /// <summary>Play until the coach's league has crowned its champion (at most to the end of June).</summary>
    private static void ToLeagueChampion(GameSession s)
    {
        var c = s.HumanLeague!;
        int guard = 0;
        while (!(c.Season.IsComplete && c.Season.ChampionId != null) && s.Today < new DateOnly(2027, 6, 30) && guard++ < 400) s.AdvanceDay();
        s.AdvanceDay(); // the day's world headlines are posted
        Assert.True(c.Season.IsComplete, "the league crowned its champion");
    }

    private static readonly string[] NbaOwn = { "All-Star Game", "Awards night:", "The draft lottery" };

    [Theory]
    [InlineData(31UL, UsaPyramid.Tier3)]
    [InlineData(2026UL, UsaPyramid.Tier2)]
    public void A_pyramid_coach_hears_his_leagues_champion_and_awards_not_the_NBAs(ulong seed, string key)
    {
        var s = Career(seed, key);
        Assert.True(s.OutsideTopLeague);
        ToLeagueChampion(s);
        var c = s.HumanLeague!;
        string league = c.Profile.Name;
        var champ = s.World.TeamById(c.Season.ChampionId!.Value)!;

        var champMsg = s.Inbox.SingleOrDefault(m => m.Title == $"{champ.FullName} win the {league}");
        Assert.NotNull(champMsg);
        Assert.Equal("League", champMsg!.Category);
        _out.WriteLine($"{s.Today:MMM d}: {champMsg.Title}\n{champMsg.Body}\n");
        Assert.Contains("Going", champMsg.Body.Replace("Division winners", "Going"));   // tier 2 names its division winners; 3-5 who goes up

        var awards = s.Inbox.SingleOrDefault(m => m.Title.StartsWith($"{league} awards 2026-27: "));
        Assert.NotNull(awards);
        Assert.Equal("Awards", awards!.Category);
        _out.WriteLine($"{awards.Title}\n{awards.Body}");
        foreach (var part in new[] { "MVP: ", "Coach of the Year: ", "All-league first team: ", "All-league second team: ", "Leaders: points" })
            Assert.Contains(part, awards.Body);

        // The NBA's nights so far (the All-Star Game, its third-place tournament if it's done) are digest lines, never his own.
        Assert.DoesNotContain(s.Inbox, m => NbaOwn.Any(t => m.Title.StartsWith(t)));
        Assert.DoesNotContain(s.Inbox, m => m.Title.EndsWith("are champions") && m.Category != "World");
        Assert.Contains(s.Inbox, m => m.Body.Contains("All-Star Game:"));   // the digest's bullet
        // Told once, also after more days.
        for (int i = 0; i < 5; i++) s.AdvanceDay();
        Assert.Single(s.Inbox, m => m.Title == champMsg.Title);
        Assert.Single(s.Inbox, m => m.Title == awards.Title);
        // And nobody's world headline for it is left waiting in the digest.
        Assert.DoesNotContain(s.WorldDigest, d => d.Title == champMsg.Title);
    }

    [Fact]
    public void An_NBA_coach_keeps_the_All_Star_Game_and_gets_no_league_story_of_this_kind()
    {
        var s = GameSession.NewGame(31, humanTeamId: 1, savePath: null);
        Assert.False(s.OutsideTopLeague);
        while (s.Today < new DateOnly(2027, 2, 20)) s.AdvanceDay();
        Assert.Contains(s.Inbox, m => m.Title == "All-Star Game");
        Assert.DoesNotContain(s.Inbox, m => m.Title.Contains(" awards 2026-27: "));
    }

    [Fact]
    public void A_reload_after_the_story_does_not_tell_it_again()
    {
        string dir = Path.Combine(Path.GetTempPath(), "hw-l1-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "l1.hwsave");
        try
        {
            var s = Career(77, UsaPyramid.Tier4, path);
            ToLeagueChampion(s);
            int before = s.Inbox.Count(m => m.Title.Contains(" awards 2026-27: ") || m.Title.Contains($" win the {s.HumanLeague!.Profile.Name}"));
            Assert.Equal(2, before);
            s.SaveNow();
            var again = GameSession.Load(path);
            for (int i = 0; i < 3; i++) again.AdvanceDay();
            Assert.Equal(2, again.Inbox.Count(m => m.Title.Contains(" awards 2026-27: ") || m.Title.Contains($" win the {again.HumanLeague!.Profile.Name}")));
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    [Fact]
    public void A_coach_abroad_reads_his_own_league_first_in_About_this_world()
    {
        var world = GameSession.NewGame(31, humanTeamId: 1, savePath: null).World;
        var spain = world.Competitions.First(c => c.Key == Competitions.Spain);
        var s = GameSession.NewGame(31, spain.Clubs.OrderBy(t => t.Id).First().Id, null);
        var note = s.Inbox.First(m => m.Title == "About this world");
        Assert.StartsWith($"Your league: the {spain.Profile.Name}", note.Body);
    }
}
