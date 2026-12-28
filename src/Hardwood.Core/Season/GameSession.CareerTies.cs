using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// Career ties, step 2 (`docs/career-ties-plan.md`): stories and labels only, no effect on any result. "Played for you" (a
/// former college player of yours, on his page, the draft board and the free-agent list), the homecoming (a player of yours
/// plays as a visitor where he grew up) and "coming home" (you sign a player from your club's own state or country), plus a
/// reunion when you sign a former player of yours. Each story is told once per player (per club for a signing), kept in the
/// college world's story book (already saved), and draws no random number.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>The college seasons a player spent under you, or null (none on record, or he plays for you now).</summary>
    public PlayedFor? PlayedForYou(Player p)
    {
        if (World.College is not { MyCareer.Seasons.Count: > 0 } c) return null;
        if (Employed && InCollege && HumanTeam.Roster.Contains(p)) return null; // he plays for you now: no label
        return CareerTies.PlayedForYou(RootsOf(p), c.MyCareer);
    }

    /// <summary>
    /// Career ties step 5 (D88 A): how much less a player asks of your pro club because he played for you in college
    /// (<see cref="CareerTies.FormerPlayerShare"/>) or your club plays where he grew up (<see cref="CareerTies.HomeShare"/>),
    /// capped at <see cref="CareerTies.MaxTieShare"/>, with the line the talks show. (0, null) for your own players (their
    /// renewal has its loyalty rule), at college (recruiting has its own home pull) and out of work. Draws nothing.
    /// </summary>
    public (double Share, string? Line) TieShare(Player p)
    {
        if (!Employed || InCollege || p.TeamId == HumanTeam.Id) return (0, null);
        var parts = new List<string>();
        double share = 0;
        if (PlayedForYou(p) is { } pf) { share += CareerTies.FormerPlayerShare; parts.Add($"he played for you at {pf.Program} ({pf.Years})"); }
        var r = RootsOf(p);
        if (IsHome(r, PlaceOf(HumanTeam))) { share += CareerTies.HomeShare; parts.Add($"he grew up in {r.Home}, where {HumanTeam.TheFullName} play"); }
        if (share <= 0) return (0, null);
        share = Math.Min(share, CareerTies.MaxTieShare);
        string why = string.Join(" and ", parts);
        return (share, $"{char.ToUpper(why[0])}{why[1..]}: he asks {share * 100:0}% less of you{(parts.Count > 1 ? " (the most a tie takes off)" : "")}, and he'll be glad to join.");
    }

    /// <summary>Where a club plays: its US state when the game knows it, and its country. (null, null) for a national side.</summary>
    public (string? State, string? Country) PlaceOf(Team club)
    {
        if (club.Division == "FIBA") return (null, null);
        if (IsCollegeProgram(club)) return (CollegeWorld.KnownHomeState(club), "USA");
        bool usa = League.Teams.Contains(club) || World.LeagueOf(club) is { } l && UsaPyramid.IsPyramid(l.Key);
        if (usa) { string country = CountryOf(club, "USA"); return (country == "USA" ? CareerTies.StateOfClub(club) : null, country); }
        return World.LeagueOf(club) is { } comp ? (null, CountryOf(club, comp.Profile.Country)) : (null, null);
    }

    /// <summary>
    /// Whether a place is a player's home: his US state when he has one; for a player from abroad, his country. An American
    /// with no state on record (a real player) has no home the game can name, so nowhere is his home.
    /// </summary>
    internal static bool IsHome(Roots r, (string? State, string? Country) place) => CareerTies.IsHome(r, place.State, place.Country);

    /// <summary>Today's homecomings: a player of yours who played tonight, as a visitor, where he grew up (not where his own
    /// club plays). Called at the end of each day, after the games.</summary>
    internal void HomecomingDay()
    {
        if (!Employed || World.College is not { } c) return;
        var mine = HumanTeam;
        var games = MyGames().Where(g => g.Date == Today && g.Played && !g.Home && !g.Neutral && g.Result != null).ToList();
        if (games.Count == 0) return;
        var own = PlaceOf(mine);
        foreach (var g in games)
        {
            var venue = PlaceOf(g.Opponent);
            if (venue.State == null && venue.Country == null) continue;
            var box = g.Result!.Away.Team == mine ? g.Result.Away : g.Result.Home;
            foreach (var line in box.Lines.Where(l => l.Seconds > 0).OrderBy(l => l.Player.Id))
            {
                var p = line.Player;
                if (c.Stories.Has(p.Id, "homecoming")) continue;
                // Run 484 (K78): a pro season tells at most two homecomings, each a real night (10+ points); Milwaukee United
                // had seven, one for a two-point night. A player passed over keeps his for a later visit.
                if (!InCollege && (line.Points < HomecomingMinPoints || HomecomingsThisSeason(c) >= HomecomingsPerSeason)) continue;
                // H938 (run 570): in college too he has to have played his part (three letters were for men with 0, 1 and 2 points).
                if (InCollege && (line.Points < CollegeHomecomingMinPoints || line.Minutes < CollegeHomecomingMinMinutes)) continue;
                var r = RootsOf(p);
                if (!IsHome(r, venue) || IsHome(r, own)) continue;
                TellTie(c, p, "homecoming", $"Homecoming: {p.Name}",
                    $"{p.Name} grew up in {r.Home}, and tonight he played there as a visitor: {mine.FullName} {g.Us}-{g.Them} at {g.Opponent.TheFullName}"
                    + $" ({line.Points} point{(line.Points == 1 ? "" : "s")}).");
            }
        }
    }

    /// <summary>Run 484 (K78): a pro coach's homecomings a season, and the points a night needs to be one.</summary>
    internal const int HomecomingsPerSeason = 2, HomecomingMinPoints = 10;
    /// <summary>H938 (run 570): a college player's night home needs real minutes and a few points; passed over, he keeps it for a later visit.</summary>
    internal const int CollegeHomecomingMinPoints = 5, CollegeHomecomingMinMinutes = 15;

    private int HomecomingsThisSeason(CollegeWorld c) => c.Stories.Told.Count(t => t.Key == "homecoming" && t.TeamId == HumanTeam.Id && t.Date >= new DateOnly(League.Season, 8, 1));

    /// <summary>A signing's stories: a reunion with a former college player of yours, and "coming home" when your club plays
    /// where he grew up (and his last club on record didn't). Called when a player joins your club by signing or transfer.</summary>
    internal void TieStoriesOnSigning(Player p, Team team, Team? from)
    {
        if (team != HumanTeam || World.College is not { } c) return;
        if (PlayedForYou(p) is { } pf && !c.Stories.Has(p.Id, $"reunion-{team.Id}"))
            TellTie(c, p, $"reunion-{team.Id}", $"Reunion: {p.Name}",
                $"{p.Name} played for you at {pf.Program} ({pf.Years}). Now he joins you again, at {team.TheFullName}.");
        var r = RootsOf(p);
        var here = PlaceOf(team);
        if (!IsHome(r, here) || c.Stories.Has(p.Id, $"home-{team.Id}")) return;
        // His last club (review of PR #476): a free agent's is looked up; with none on record no claim is made.
        var last = from ?? LastClubOf(p) ?? (r.ProgramId is { } pid ? c.Program(pid) : null);
        if (last == null || last == team || IsHome(r, PlaceOf(last))) return;
        TellTie(c, p, $"home-{team.Id}", $"Coming home: {p.Name}",
            $"{p.Name} grew up in {r.Home}, and he signs with {team.TheFullName}: he's coming home.");
    }

    /// <summary>The club a player last played for: his last game this season, else the club he left this summer; null if none on record.</summary>
    private Team? LastClubOf(Player p)
    {
        if (LastClubs().TryGetValue(p.Id, out var id) && FindTeam(id) is { } t) return t;
        return World.LeftClub.LastOrDefault(x => x.player.Id == p.Id).from;
    }

    private void TellTie(CollegeWorld c, Player p, string key, string title, string body)
    {
        c.Stories.Told.Add(new PlayerStory
        {
            PlayerId = p.Id, TeamId = HumanTeam.Id, Key = key, Year = CollegeWorld.SchoolYear(Today), Date = Today, Title = title, Text = body, Posted = true,
        });
        Post(title, body + StoryFooter, "Roster");
    }
}
