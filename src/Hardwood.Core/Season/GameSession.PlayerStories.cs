using Hardwood.Core.College;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// Slice 11 of the revised launch plan (#1164, run 202): player stories over four years. Each day of your college season, your
/// players' lines are read for a story (<see cref="PlayerStories"/>): the freshman phenom, the hometown hero, the walk-on who
/// earned his minutes (and, the summer after, a scholarship), the senior's breakout, and the overlooked recruit on awards night.
/// Each is told once per player, in the inbox, and kept on his player page. No random draw.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>The stories told about a player (any program you coached him at), oldest first.</summary>
    public IReadOnlyList<PlayerStory> StoriesOf(int playerId) => World.College?.Stories.Of(playerId).ToList() ?? new List<PlayerStory>();

    private void PlayerStoriesCalendar(CollegeWorld c)
    {
        var book = c.Stories;
        // A summer story (the walk-on's scholarship) is told on the first day of the next season.
        // Review (PR #271): one from a program you've since left is marked told without a message.
        foreach (var s in book.Told.Where(s => !s.Posted).ToList())
        {
            s.Posted = true;
            if (s.TeamId == HumanTeam.Id) Post(s.Title, s.Text + StoryFooter, "Roster");
        }
        if (!CoachingThisCollegeSeason || c.Season.Year != CollegeWorld.SchoolYear(Today)) return;
        var t = HumanTeam;
        var lines = t.Roster.Select(p => (p, st: c.Season.Stats.GetValueOrDefault(p.Id)))
                            .Where(x => x.st != null && x.st.TeamId == t.Id).ToList();
        if (lines.Count == 0) return;
        // Review (PR #271): the leader is among players with enough games to count.
        int topScorer = lines.Where(x => x.st!.G >= PlayerStories.MinGames).OrderByDescending(x => x.st!.Ppg).ThenBy(x => x.p.Id).FirstOrDefault().p?.Id ?? -1;
        var legacy = c.LegacyOf(t.Id);
        var home = new List<(Player P, World.StatLine St)>();   // H904 (run 564): today's hometown heroes, told in one letter
        foreach (var (p, st) in lines.OrderBy(x => x.p.Id))
        {
            if (c.ClassYearOf(p, Today) is not { } cy) continue;
            var prior = legacy.Careers.FirstOrDefault(x => x.PlayerId == p.Id && !x.Done && x.Last < c.Season.Year);
            foreach (var (key, title, body) in PlayerStories.InSeason(p, t, st!, cy, c.OriginOf(p.Id), c.WalkOnIds.Contains(p.Id),
                         p.Id == topScorer, prior?.G ?? 0, prior?.Pts ?? 0, prior == null ? 0 : c.Season.Year - prior.First).ToList())
                if (Tell(c, p, key, title, body, post: key != "hometown") && key == "hometown") home.Add((p, st!));
        }
        if (home.Count == 1) { var one = c.Stories.Of(home[0].P.Id).Last(x => x.Key == "hometown"); Post(one.Title, one.Text + StoryFooter, "Roster"); }
        else if (home.Count > 1) { var (title, body) = PlayerStories.Hometown(home, t); Post(title, body + "\n\nEach man's story is kept on his player page.", "Roster"); }
        // Awards night: the season's honours are voted with the title decided.
        if (c.Awards.FirstOrDefault(a => a.Year == c.Season.Year) is { } awards)
            foreach (var (p, _) in lines.OrderBy(x => x.p.Id))
                if (PlayerStories.Overlooked(p, t, c.OriginOf(p.Id), c.WalkOnIds.Contains(p.Id),
                        PlayerStories.HonoursIn(awards, p.Id, CollegeWorld.ConferenceShortName)) is { } o)
                    Tell(c, p, o.Key, o.Title, o.Body);
    }

    private const string StoryFooter = "\n\nHis story is kept on his player page.";

    /// <summary>Keep the story on his page, and post it unless the caller will. False when it has been told.</summary>
    private bool Tell(CollegeWorld c, Player p, string key, string title, string body, bool post = true)
    {
        if (c.Stories.Has(p.Id, key)) return false;
        c.Stories.Told.Add(new PlayerStory
        {
            PlayerId = p.Id, TeamId = HumanTeam.Id, Key = key, Year = c.Season.Year, Date = Today, Title = title, Text = body, Posted = true,
        });
        if (post) Post(title, body + StoryFooter, "Roster");
        return true;
    }
}
