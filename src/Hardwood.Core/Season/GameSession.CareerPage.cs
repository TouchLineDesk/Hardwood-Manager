using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.People;

namespace Hardwood.Core.Season;

/// <summary>A former college player of yours, where he is now (career ties step 4, the Legacy tab).</summary>
/// <param name="Club">His club or program now; null when he's a free agent or retired.</param>
/// <param name="Level">Where he plays: 0 your top league (the NBA), 1 elsewhere in the pros, 2 still in college, 3 a free
/// agent, 4 retired.</param>
/// <param name="Now">"Boston Celtics · NBA", "Free agent", "Retired"…</param>
/// <param name="Drafted">"Pick 12, 2029", "Undrafted", or "" for a player still in college.</param>
/// <param name="After">What a retired player does now ("After playing: …"), or null.</param>
/// <param name="Hall">"League Hall of Fame", "Duke Hall of Fame" or "".</param>
public sealed record FormerPlayer(Player Player, PlayedFor For, Team? Club, int Level, string Now, string Drafted, string? After, string Hall);

/// <summary>Your case for a program's Hall of Fame, by the coaches' rule (<see cref="CoachingLegacy.HallWorthy"/>), read from
/// your finished seasons there.</summary>
/// <param name="In">You are in its Hall already.</param>
/// <param name="Earned">The rule is met: you go in when you leave.</param>
/// <param name="GoesIn">H919 (run 568): the program let you go with the rule met: the year you go in.</param>
public sealed record HallCase(Team Program, int Seasons, int Wins, int Losses, int Bids, int Titles, bool In, bool Earned, int? GoesIn = null)
{
    public double Pct => Wins + Losses == 0 ? 0 : Wins / (double)(Wins + Losses);
}

/// <summary>
/// Career ties, step 4 (`docs/career-ties-plan.md`): Legacy mode, read-only. The players you coached in college and where they
/// are now, the ones in a Hall of Fame and the ones coaching, and your own case for each program's Hall. Built only from what
/// the save already keeps (your coaching book, the players' ties, the second-career book and the halls); nothing is saved
/// and no random number is drawn.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>Every player who played for you in college (not the ones on your roster now), best known first: the top league,
    /// then the rest of the pros, college, free agents and the retired; inside each, the most seasons with you, then name.</summary>
    public IReadOnlyList<FormerPlayer> FormerPlayers()
    {
        if (World.College is not { MyCareer.Seasons.Count: > 0 } cw) return Array.Empty<FormerPlayer>();
        var mine = cw.MyCareer.Seasons.Select(x => x.ProgramId).ToHashSet();
        // Only the players whose kept college is one of yours can have played for you: their ties and the alumni list.
        var ids = cw.Ties.Where(kv => mine.Contains(kv.Value.ProgramId)).Select(kv => kv.Key)
            .Concat(cw.Alumni.Where(kv => mine.Contains(kv.Value.ProgramId)).Select(kv => kv.Key)).ToHashSet();
        if (ids.Count == 0) return Array.Empty<FormerPlayer>();

        var clubOf = new Dictionary<int, (Team Team, int Level)>();
        foreach (var t in League.Teams) foreach (var p in t.Roster) clubOf.TryAdd(p.Id, (t, 0));
        foreach (var t in World.Clubs) foreach (var p in t.Roster) clubOf.TryAdd(p.Id, (t, 1));
        foreach (var t in cw.Programs) foreach (var p in t.Roster) clubOf.TryAdd(p.Id, (t, 2));
        var free = League.FreeAgents.Select(p => p.Id).ToHashSet();
        var retired = League.Retired.Select(p => p.Id).ToHashSet();
        var pool = League.Teams.SelectMany(t => t.Roster).Concat(World.Clubs.SelectMany(t => t.Roster)).Concat(cw.Programs.SelectMany(t => t.Roster))
            .Concat(League.FreeAgents).Concat(League.Retired).Concat(World.Players).Concat(Offseason?.Prospects ?? Enumerable.Empty<Player>())
            .Where(p => ids.Contains(p.Id)).GroupBy(p => p.Id).Select(g => g.First());
        var league = League.HallOfFame.Select(h => h.PlayerId).ToHashSet();

        var list = new List<FormerPlayer>();
        var yours = Employed ? HumanTeam.Roster.Select(p => p.Id).ToHashSet() : new HashSet<int>(); // your roster today: not a former player
        foreach (var p in pool)
        {
            if (yours.Contains(p.Id) || PlayedForYou(p) is not { } pf) continue;
            Team? club = null; int level; string now;
            if (clubOf.TryGetValue(p.Id, out var c))
            {
                club = c.Team; level = c.Level;
                now = level switch
                {
                    0 => $"{club.FullName} · {Hardwood.Core.Names.Brand.TopShort}",
                    2 => $"{club.FullName} · college",
                    _ => World.LeagueOf(club) is { } comp ? $"{club.FullName} · {comp.Profile.Name}" : club.FullName,
                };
            }
            else if (retired.Contains(p.Id)) { level = 4; now = "Retired"; }
            else if (free.Contains(p.Id)) { level = 3; now = "Free agent"; }
            else if (Offseason?.Prospects.Contains(p) == true) { level = 3; now = "In this draft"; }
            else { level = 3; now = "Not on a roster"; }
            // "Undrafted" only once a draft he was in is over: not for a man still in college or in this summer's draft.
            string drafted = p.Draft is { } d ? $"Pick {d.Pick}, {d.Year}" : level == 2 || now == "In this draft" ? "" : "Undrafted";
            string hall = league.Contains(p.Id) ? "League Hall of Fame"
                : cw.LegacyOf(pf.ProgramId).Hall.Any(h => !h.IsCoach && h.PlayerId == p.Id) ? $"{pf.Program} Hall of Fame" : "";
            list.Add(new FormerPlayer(p, pf, club, level, now, drafted, level == 4 ? SecondCareerLine(p) : null, hall));
        }
        return list.OrderBy(x => x.Level).ThenByDescending(x => x.For.Seasons).ThenBy(x => x.Player.Name, StringComparer.Ordinal).ThenBy(x => x.Player.Id).ToList();
    }

    /// <summary>Your case for each program you coached (newest first), from your finished seasons there.</summary>
    public IReadOnlyList<HallCase> HallCases()
    {
        if (World.College is not { } cw) return Array.Empty<HallCase>();
        var list = new List<HallCase>();
        foreach (var g in cw.MyCareer.Seasons.GroupBy(x => x.ProgramId).OrderByDescending(g => g.Max(x => x.Year)))
        {
            if (cw.Program(g.Key) is not { } t) continue;
            int n = g.Count(), w = g.Sum(x => x.Wins), l = g.Sum(x => x.Losses), bids = g.Count(x => x.Seed > 0), titles = g.Count(x => x.Reached >= 7);
            bool inHall = cw.LegacyOf(t.Id).Hall.Any(h => h.IsCoach && h.Name == Coach.Name);
            list.Add(new HallCase(t, n, w, l, bids, titles, inHall, !inHall && CoachingLegacy.HallWorthy(n, w, l, bids, titles),
                inHall || (Employed && t.Id == HumanTeam.Id) ? null :   // back there: this spell decides
                    cw.LegacyOf(t.Id).Waiting.FirstOrDefault(h => h.Name == Coach.Name)?.Class));
        }
        return list;
    }
}
