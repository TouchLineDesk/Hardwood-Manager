using Hardwood.Core.Jobs;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.LowerCareers;

/// <summary>
/// Run 493 (USA depth plan L9): milestones in every US league and "the climb". A man's games in the leagues below the top one add
/// up to a lower-league career; your player's round number is watched before the game, told on the night and never twice; the
/// steps already behind a man when the book starts are noted quietly; the summer adds the season once (a reload included); and
/// the climb lists your club's tiers under you and the men who came up with you.
/// </summary>
public class LowerCareerTests
{
    private readonly ITestOutputHelper _out;
    public LowerCareerTests(ITestOutputHelper output) => _out = output;

    private static GameSession Career(ulong seed, string key, string? path = null)
    {
        var world = GameSession.NewGame(seed, humanTeamId: 1, savePath: null).World;
        var club = world.Competitions.First(c => c.Key == key).Clubs.OrderBy(t => t.Id).First();
        return GameSession.NewGame(seed, club.Id, path);
    }

    private static void Until(GameSession s, Func<bool> done, DateOnly by)
    {
        int guard = 0;
        while (!done() && s.Today < by && guard++ < 2000) { if (s.Phase == SessionPhase.Offseason && s.Today.Month >= 7) s.AdvanceOffseason(); else s.AdvanceDay(); }
    }

    private static List<InboxMessage> Miles(GameSession s) => s.Inbox.Where(m => m.Title.StartsWith("Milestone: ")).ToList();

    [Fact]
    public void Your_players_lower_league_milestone_is_watched_told_on_the_night_once_and_old_steps_stay_quiet()
    {
        var s = Career(31, UsaPyramid.Tier4);
        Assert.True(s.InUsaLowerLeague);
        s.AdvanceDay();
        Assert.True(s.LowerCareers.Seeded);
        // Play into the season so every man has a line.
        Until(s, () => s.Today >= new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 21));
        s.LowerCareers.Before!.Clear();   // H957 (run 576): this test gives him a past of its own
        var star = s.HumanTeam.Roster.Where(p => !p.IsHurt(s.Today))
            .OrderByDescending(p => s.LowerCareerOf(p.Id)?.Points ?? 0).ThenBy(p => p.Id).First();
        var now = s.LowerCareerOf(star.Id)!;
        Assert.True(now.Games > 0);
        // Put him 3 points short of 1,000 below the top league (as if he had played seasons here before).
        s.LowerCareers.Past[star.Id] = new LowerTotals { Points = 997 - now.Points, Games = 50, Rebounds = 10, Assists = 10 };
        Assert.Equal(997, s.LowerCareerOf(star.Id)!.Points);

        // Before the game: Home's watch and the tip name him.
        Until(s, () => s.MilestoneWatch() != null, new DateOnly(2026, 12, 10));
        var watch = s.MilestoneWatch();
        Assert.NotNull(watch);
        var mark = Assert.Single(watch!.Value.Marks.Where(m => m.PlayerId == star.Id && m.Stat == "points"));
        Assert.True(mark.Lower);
        Assert.Equal(1000, mark.Threshold);
        _out.WriteLine(CareerWatch.TipLine(mark) + " | " + CareerWatch.WatchLine(mark) + " | " + CareerWatch.Call(mark, true));
        Assert.Contains("below the", CareerWatch.TipLine(mark));

        // The night: told once, with the game.
        int before = Miles(s).Count;
        Until(s, () => Miles(s).Count > before, new DateOnly(2027, 1, 31));
        var msg = Miles(s).First(m => m.Title == $"Milestone: {star.Name} passes 1,000 points");
        _out.WriteLine($"{msg.Date} {msg.Title}\n{msg.Body}");
        Assert.Contains("below the", msg.Body);
        Assert.Contains("in the game", msg.Body);
        Assert.Contains(s.LowerCareers.Milestones, m => m.PlayerId == star.Id && m.Stat == "points" && m.Threshold == 1000);
        for (int i = 0; i < 10; i++) s.AdvanceDay();
        Assert.Single(s.Inbox.Where(m => m.Title == $"Milestone: {star.Name} passes 1,000 points"));

        // An older save's first day: steps already behind a man are noted, not told.
        var other = s.HumanTeam.Roster.Where(p => p.Id != star.Id).OrderBy(p => p.Id).First();
        s.LowerCareers.Past[other.Id] = new LowerTotals { Points = 6000, Games = 450, Rebounds = 3000, Assists = 2500 };
        s.LowerCareers.Seeded = false;
        int count = s.Inbox.Count;
        s.AdvanceDay();
        Assert.True(s.LowerCareers.Seeded);
        Assert.DoesNotContain(s.Inbox.Skip(count), m => m.Title.StartsWith($"Milestone: {other.Name}"));
        Assert.Contains(s.LowerCareers.Milestones, m => m.PlayerId == other.Id && m.Stat == "points" && m.Threshold == 5000);
        // An NBA game isn't a lower-league one.
        var nba = s.League.Teams.OrderBy(t => t.Id).Take(2).ToList();
        Assert.Empty(s.LowerMarksFor(nba[0]));
    }

    [Fact]
    public void The_summer_adds_each_season_once_across_a_reload_and_the_climb_lists_the_tiers_and_who_came_up()
    {
        string dir = Path.Combine(Path.GetTempPath(), "hw-l9-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "l9.hwsave");
        try
        {
            var s = Career(77, UsaPyramid.Tier4, path);
            var club = s.HumanTeam;
            Assert.True(s.InUsaLowerLeague);
            var climb0 = s.TheClimb();
            Assert.NotNull(climb0);
            var now0 = Assert.Single(climb0!.Steps);
            Assert.True(now0.Now);
            Assert.Equal(4, now0.Tier);

            // Through the summer into season two.
            Until(s, () => s.League.Season == 2027 && s.Phase == SessionPhase.RegularSeason, new DateOnly(2027, 11, 30));
            Assert.Equal(2026, s.LowerCareers.Through);
            Assert.NotEmpty(s.LowerCareers.Past);
            // The book's totals equal the season's lines, every pyramid league added up.
            var anyMan = s.LowerCareers.Past.OrderByDescending(kv => kv.Value.Games).First();
            Assert.InRange(anyMan.Value.Games, 1, 120);
            var log = s.Coach.SeasonLog.Last(x => x.TeamId == club.Id);
            Assert.NotNull(log.Roster);
            Assert.NotEmpty(log.Roster!);

            s.SaveNow();
            var r = GameSession.Load(path);
            Assert.Equal(2026, r.LowerCareers.Through);
            Assert.Equal(s.LowerCareers.Past.Count, r.LowerCareers.Past.Count);
            Assert.Equal(anyMan.Value.Points, r.LowerCareers.Past[anyMan.Key].Points);
            Assert.True(r.LowerCareers.Seeded);
            int miles = r.LowerCareers.Milestones.Count;
            r.AdvanceDay();
            Assert.True(r.LowerCareers.Milestones.Count >= miles);
            // No step told twice after the reload.
            Assert.Equal(r.LowerCareers.Milestones.Count, r.LowerCareers.Milestones.Select(m => (m.PlayerId, m.Stat, m.Threshold)).Distinct().Count());

            // The climb: last season's tier and this one's; a man on today's roster who was here a tier lower came up with you.
            var climb = r.TheClimb()!;
            foreach (var st in climb.Steps) _out.WriteLine($"{st.Season} {st.League} tier {st.Tier} {st.Wins}-{st.Losses} {st.Result} {(st.Now ? "(now)" : "")}");
            Assert.True(climb.Steps.Count >= 2);
            Assert.True(climb.Steps[^1].Now);
            Assert.Equal(r.League.Season, climb.Steps[^1].Season);
            // As if the club had come up from a tier lower: a log line a tier below today's, with today's men on it.
            int tierNow = climb.NowTier;
            Assert.True(tierNow is >= 3 and <= 5);
            Assert.Equal(1, r.UsTierOf(r.League.Name));
            Assert.Equal(0, r.UsTierOf("Atlantic Coast Conference"));
            bool wentUp = climb.Steps[0].Tier > tierNow;
            if (wentUp)
            {
                // Run 504 (S3): on this seed the club now wins its tier-4 division and goes up, so today's men who played
                // last season's lower tier came up with you, since that season.
                var lastRoster = r.Coach.SeasonLog.Last(x => x.TeamId == r.HumanTeam.Id && x.Season == 2026).Roster!;
                var expected = r.HumanTeam.Roster.Where(p => lastRoster.Contains(p.Id)).Select(p => p.Id).OrderBy(x => x);
                Assert.Equal(expected, climb.CameUp.Select(m => m.Player.Id).OrderBy(x => x));
                Assert.All(climb.CameUp, m => Assert.Equal(2026, m.Since));
                Assert.StartsWith($"Up from tier {climb.Steps[0].Tier}", climb.Headline);
            }
            else Assert.Empty(climb.CameUp);   // nobody yet: the club hasn't been lower under you
            if (wentUp) { }
            else if (tierNow < 5)
            {
                var lowerKey = UsaPyramid.LowerTiers[tierNow - 1];   // tier (tierNow + 1)
                var lowerName = r.World.Competitions.First(c => c.Key == lowerKey).Profile.Name;
                Assert.Equal(tierNow + 1, r.UsTierOf(lowerName));
                var men = r.HumanTeam.Roster.OrderBy(p => p.Id).Take(3).Select(p => p.Id).ToList();
                r.Coach.SeasonLog.Insert(0, new CoachLogSeason(2025, r.HumanTeam.Id, r.HumanTeam.FullName, false, lowerName, 30, 20, 1, "t", SeasonGoal.Title, "promoted", 30, true, men));
                var c2 = r.TheClimb()!;
                _out.WriteLine(c2.Headline + ": " + string.Join(", ", c2.CameUp.Select(m => $"{m.Player.Name} since {m.Since} ({m.League})")));
                Assert.Equal(men.OrderBy(x => x), c2.CameUp.Select(m => m.Player.Id).OrderBy(x => x));
                Assert.All(c2.CameUp, m => Assert.Equal(2025, m.Since));
                Assert.StartsWith($"Up from tier {tierNow + 1}", c2.Headline);
            }
            else Assert.StartsWith("Down from tier 4 to tier 5", climb.Headline);
            Assert.NotEqual("", r.UsTierShort(1));
            Assert.NotEqual("", r.UsTierShort(5));
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }
}
