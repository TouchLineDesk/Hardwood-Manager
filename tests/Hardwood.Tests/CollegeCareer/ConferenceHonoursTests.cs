using Hardwood.Core.College;
using Hardwood.Core.Season;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.CollegeCareer;

/// <summary>
/// K74 B (run 437, Danny's pick): conference honours voted the day the regular season ends (three all-conference teams, the
/// conference Player, Defensive Player and Freshman of the Year), your players' milestones (first start, career high, 1,000
/// points) and a Senior Night that names each senior's years, all told without new inbox messages.
/// </summary>
public class ConferenceHonoursTests
{
    private readonly ITestOutputHelper _out;
    public ConferenceHonoursTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void A_season_votes_conference_honours_tells_milestones_and_keeps_both_through_a_reload()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(5, 2026, GameSession.DefaultFullSim);
        var cw0 = world.College!;
        int id = cw0.Programs.OrderByDescending(p => cw0.Prestige[p.Id]).First().Id;
        var dir = Path.Combine(Path.GetTempPath(), $"hw-k74-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "career.hwsave");
        try
        {
            var s = GameSession.NewGame(5, id, path);
            var cw = s.World.College!;
            int year = cw.Season.Year;
            int before = s.Inbox.Count;
            int guard = 0;
            while (cw.ConferenceHonoursList.Count == 0 && guard++ < 250) s.AdvanceDay();
            Assert.NotEmpty(cw.ConferenceHonoursList);
            // Voted the day every conference game is played: no conference game is still to come.
            Assert.All(cw.Season.Games.Where(g => g.Stage == "Conference"), g => Assert.True(g.Played));
            Assert.Equal(cw.Active.Count(), cw.ConferenceHonoursList.Count);
            foreach (var h in cw.ConferenceHonoursList)
            {
                Assert.Equal(year, h.Year);
                Assert.Equal(3, h.Teams.Count);
                Assert.All(h.Teams, t => Assert.Equal(5, t.Count));
                var all = h.Teams.SelectMany(t => t).ToList();
                Assert.Equal(all.Count, all.Distinct().Count());
                Assert.All(all, pid => Assert.Equal(h.Conference, cw.ConferenceOf[h.ProgramOf[pid]]));
                Assert.Contains(h.PlayerId!.Value, h.Teams[0]); // the Player of the Year is on the first team
                Assert.NotNull(h.DefensiveId);
                if (h.FreshmanId is { } f)
                    Assert.Equal(1, CollegeWorld.ClassYearOf(cw.Programs.SelectMany(t => t.Roster).First(p => p.Id == f), year)!.Year);
            }
            var mine = s.MyConference!;
            var myHonours = cw.HonoursOf(year, mine.Key)!;
            _out.WriteLine(s.ConferenceHonoursText(cw, myHonours, mine.Short));

            // A reload keeps the honours and the milestone memory.
            s.SaveNow();
            SqliteConnection.ClearAllPools();
            var copy = Path.Combine(dir, "copy.hwsave");
            File.Copy(path, copy, true);
            var back = GameSession.Load(copy);
            var bw = back.World.College!;
            Assert.Equal(cw.ConferenceHonoursList.Count, bw.ConferenceHonoursList.Count);
            Assert.Equal(myHonours.Teams.SelectMany(t => t), bw.HonoursOf(year, mine.Key)!.Teams.SelectMany(t => t));
            Assert.Equal(myHonours.FreshmanId, bw.HonoursOf(year, mine.Key)!.FreshmanId);
            Assert.Equal(cw.Stories.Followed.OrderBy(x => x), bw.Stories.Followed.OrderBy(x => x));
            Assert.Equal(cw.Stories.Highs.OrderBy(x => x.Key), bw.Stories.Highs.OrderBy(x => x.Key));

            guard = 0;
            while (s.Phase != SessionPhase.Offseason && guard++ < 200) s.AdvanceDay();
            Assert.NotNull(cw.Season.ChampionId);

            // The season's awards keep the honours the news named.
            var aw = cw.Awards.Single(a => a.Year == year);
            foreach (var h in cw.ConferenceHonoursList)
            {
                Assert.Equal(h.Teams[0], aw.AllConference[h.Conference]);
                Assert.Equal(h.PlayerId, aw.ConferencePlayer[h.Conference]);
            }
            Assert.True(myHonours.Told);

            // Told once, inside a results message: no message of its own.
            var told = s.Inbox.Where(m => m.Body.Contains($"{mine.Short} honours, ")).ToList();
            Assert.Single(told);
            Assert.True(GameSession.IsResultsTitle(told[0].Title) || told[0].Title == $"{mine.Short} honours"
                || told[0].Title.StartsWith("Honours: ") && s.HumanTeam.Roster.Any(p => told[0].Title.Contains(p.Name)), told[0].Title);   // run 588: your own man won one, so the message is his
            Assert.DoesNotContain(s.Inbox, m => m.Title.Contains("first college start") || m.Title.Contains("career-high") || m.Title.Contains("1,000 college points"));

            // Milestones: kept on the player page, listed in a results message, none left waiting.
            var stones = cw.Stories.Told.Where(x => x.Key is "firststart" or "careerhigh" or "1000points").ToList();
            _out.WriteLine($"{stones.Count} milestones: " + string.Join(" | ", stones.Select(x => x.Text)));
            Assert.NotEmpty(stones);
            Assert.All(stones, x => Assert.False(x.Pending));
            Assert.All(stones.Where(x => x.Key == "firststart"), x => Assert.Contains(x.PlayerId, cw.Stories.Followed));
            Assert.Contains(s.Inbox, m => GameSession.IsResultsTitle(m.Title) && m.Body.Contains("Milestones:\n• "));
            Assert.All(stones.GroupBy(x => (x.PlayerId, x.Key)), g => Assert.Single(g)); // one of each a player (one career high: the latest)
            Assert.All(stones.Where(x => x.Key == "careerhigh"), x => Assert.Matches(
                cw.Stories.Followed.Contains(x.PlayerId) ? @"career-high (2\d|[3-9]\d) points" : @"scored (2\d|[3-9]\d) points .*, his (best for you|most for you since [A-Z][a-z]+ \d{4})", x.Text));

            // Senior Night names each senior's years.
            var night = s.Inbox.FirstOrDefault(m => m.Title.StartsWith("Senior Night tomorrow"));
            if (night != null && cw.FinalYear(s.HumanTeam).Count > 0)
            {
                _out.WriteLine(night.Body);
                Assert.Contains("\n• ", night.Body);
                Assert.Matches(@"(season here|seasons here|since \d{4}-\d\d)", night.Body);
            }
            _out.WriteLine($"Inbox: {s.Inbox.Count - before} messages this season");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }

    [Fact]
    public void A_players_conference_honours_read_biggest_first_and_skip_the_first_team_line_for_the_player_of_the_year()
    {
        var h = new ConferenceHonours
        {
            Year = 2028, Conference = "acc", Teams = new() { new() { 1, 2, 3, 4, 5 }, new() { 6, 7, 8, 9, 10 }, new() { 11, 12, 13, 14, 15 } },
            PlayerId = 1, DefensiveId = 7, FreshmanId = 12,
        };
        Assert.Equal(new[] { "ACC Player of the Year", "All-ACC first team" }, h.Of(1, "ACC"));
        Assert.Equal(new[] { "ACC Defensive Player of the Year", "All-ACC second team" }, h.Of(7, "ACC"));
        Assert.Equal(new[] { "ACC Freshman of the Year", "All-ACC third team" }, h.Of(12, "ACC"));
        Assert.Empty(h.Of(99, "ACC"));
        Assert.Equal(2, h.TeamOf(13));
    }
}
