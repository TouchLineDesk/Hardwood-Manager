using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 490 (USA depth plan L7): club identity for every lower US club. Each summer the pyramid's leagues write their season into
/// each club's book (record, league, place, the men who played and their games and points); a club legend who has retired gets
/// his number retired, raised at the club's first home game (run 453's jersey night, now on a lower club's floor too); and the
/// club's 25th, 50th and 75th seasons are marked at your club's first home game. News budget: a lower club's night reaches your
/// inbox only when it's your club, your opponent or a man who played for you; the rest ride in the digest.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>A lower US club's book, or null for a club the pyramid's books don't cover (the NBA's own franchises, clubs
    /// abroad, college). A club in the pyramid gets its book (and its founding year) the first time it's asked for.</summary>
    public ClubLegacy? ClubBookOf(Team t)
    {
        if (League.Honours.Clubs.TryGetValue(t.Id, out var book)) return book;
        if (World.LeagueOf(t) is not { } c || !UsaPyramid.IsPyramid(c.Key)) return null;
        book = new ClubLegacy { Founded = GLeagueClubs.Of(t) == null && !RealFranchise(t) ? ClubLegacy.FoundedFor(t) : 0 };
        League.Honours.Clubs[t.Id] = book;
        return book;
    }

    /// <summary>Review (run 490): a real NBA franchise relegated into the pyramid keeps its real (unknown here) history: no made-up
    /// year. A franchise keeps the slot it was made in (as the Team page's real titles read it).</summary>
    private bool RealFranchise(Team t) =>
        Hardwood.Core.RealWorld.RealWorldData.IsReal(League) && t.Id >= 1 && t.Id - 1 < Hardwood.Core.RealWorld.RealWorldData.Teams.Count;

    /// <summary>The club's founding year, or null when the game doesn't know it (a real club: the G League's, the NBA's, abroad).</summary>
    public int? FoundedOf(Team t) => ClubBookOf(t) is { Founded: > 0 } b ? b.Founded : null;

    /// <summary>The numbers a club has retired: the top league's Hall of Famers (<see cref="Team.RetiredNumbers"/>) and a lower
    /// club's own legends (its book).</summary>
    public List<int> RetiredNumbersOf(Team t) =>
        t.RetiredNumbers.Concat(League.Honours.Clubs.TryGetValue(t.Id, out var b) ? b.Retired : new List<int>()).Distinct().ToList();

    /// <summary>The summer (before the honours are planned): every pyramid league writes the season just played into its clubs'
    /// books, and a club whose legend has retired since retires his number. Reads no random numbers.</summary>
    internal void KeepClubBooks()
    {
        int season = Offseason!.Season;
        var retired = League.Retired.Select(p => p.Id).ToHashSet();
        // Review: one lookup of every player's name for the whole summer (AnyPlayer scans every list).
        var names = League.Teams.SelectMany(t => t.Roster).Concat(League.FreeAgents).Concat(League.Retired).Concat(World.Players)
            .GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First().Name);
        foreach (var c in World.Competitions.Where(c => UsaPyramid.IsPyramid(c.Key) && c.Profile.Kind == CompetitionKind.Domestic))
        {
            if (c.Season.Year != season || c.Season.Fixtures.All(f => !f.Played)) continue;
            var table = c.Season.Table();
            var champ = c.History.LastOrDefault(h => h.Season == season);
            foreach (var t in c.Clubs)
            {
                if (ClubBookOf(t) is not { } book || book.Years.Any(y => y.Season == season)) continue;
                int i = table.FindIndex(r => r.TeamId == t.Id);
                var row = i >= 0 ? table[i] : null;
                book.Years.Add(new ClubYear
                {
                    Season = season, League = c.Profile.Short, Wins = row?.Wins ?? 0, Losses = row?.Losses ?? 0, Place = i + 1,
                    Result = champ?.ChampionId == t.Id ? "Champions" : champ?.RunnerUpId == t.Id ? "Lost the final" : "",
                });
                foreach (var (pid, line) in c.Season.Stats.Where(kv => kv.Value.TeamId == t.Id && kv.Value.G > 0))
                {
                    if (!book.Men.TryGetValue(pid, out var m)) book.Men[pid] = m = new ClubMan();
                    if (names.TryGetValue(pid, out var name)) m.Name = name;
                    if (m.LastSeason != season) m.Seasons++;
                    m.LastSeason = season; m.Games += line.G; m.Points += line.Pts; m.Rebounds += line.Reb; m.Assists += line.Ast;
                }
                // The book keeps the men with the most games; anyone who played this season stays.
                if (book.Men.Count > ClubLegacy.KeepMen)
                    foreach (var id in book.Men.Where(kv => kv.Value.LastSeason != season).OrderBy(kv => kv.Value.Games).ThenBy(kv => kv.Key)
                                 .Take(book.Men.Count - ClubLegacy.KeepMen).Select(kv => kv.Key).ToList())
                        book.Men.Remove(id);
                RetireLegends(t, book, retired, season + 1);
            }
        }
    }

    /// <summary>A club's legends who have retired: the greatest (by points for the club) gets his number retired and a night.</summary>
    private void RetireLegends(Team t, ClubLegacy book, HashSet<int> retired, int year)
    {
        var due = book.Men.Where(kv => retired.Contains(kv.Key) && !book.Judged.Contains(kv.Key)).ToList();
        foreach (var (id, _) in due) book.Judged.Add(id);
        // A club that retired a number lately waits (a legend retiring in the gap is judged, and passed over, once).
        if (book.LastRetired > 0 && year - book.LastRetired < ClubLegacy.RetireGap) return;
        foreach (var (id, m) in due.Where(kv => ClubLegacy.IsLegend(kv.Value) && !book.Retired.Contains(kv.Key) && !t.RetiredNumbers.Contains(kv.Key))
                     .OrderByDescending(kv => kv.Value.Points).ThenBy(kv => kv.Key).Take(ClubLegacy.RetiresPerSummer))
        {
            book.Retired.Add(id); book.LastRetired = year;
            League.Honours.Nights.Add(new HonourNight { Kind = "jersey", ClubId = t.Id, PlayerIds = { id }, Year = year, From = new DateOnly(year, 9, 1) });
        }
    }

    /// <summary>Your club's 25th, 50th or 75th season (its founding year counts as the first), marked at its first home game.</summary>
    internal void PlanAnniversary()
    {
        if (!Employed || InCollege || ClubBookOf(HumanTeam) is not { Founded: > 0 } book) return;
        int year = Offseason!.Season + 1;
        int seasons = year - book.Founded + 1;
        if (seasons <= 1 || seasons % 25 != 0) return;
        if (League.Honours.Nights.Any(n => n.Kind == "anniversary" && n.ClubId == HumanTeam.Id && n.Year == year)) return;
        League.Honours.Nights.Add(new HonourNight { Kind = "anniversary", ClubId = HumanTeam.Id, Year = year, From = new DateOnly(year, 9, 1) });
    }

    /// <summary>A world club's home game today: played (for the night's story) or still to play (for the tip).</summary>
    private Fixture? WorldHomeGameToday(int clubId, bool played) =>
        World.FixturesOf(clubId).Select(x => x.fixture).FirstOrDefault(f => f.Date == Today && f.HomeId == clubId && f.Played == played);

    /// <summary>The ceremony line before the tip for a club's anniversary.</summary>
    private static string AnniversaryTip(Team home, HonourNight n, int founded) =>
        $"Before the tip, {home.TheFullName} mark their {Ordinal(n.Year - founded + 1)} season: founded in {founded}, and the old-timers are courtside tonight.";

    /// <summary>Your club's anniversary night, told after its first home game of the season (your inbox: it's your club).</summary>
    private bool TellAnniversary(HonourNight n, Team home, Team away)
    {
        if (FoundedOf(home) is not { } founded || ClubBookOf(home) is not { } book) return false;
        int nth = n.Year - founded + 1;
        var best = book.Men.Values.OrderByDescending(m => m.Games).ThenByDescending(m => m.Points).FirstOrDefault();
        var titles = book.Years.Where(y => y.Result == "Champions").OrderBy(y => y.Season).ToList();
        var lines = new List<string>
        {
            $"Before tonight's game against {away.TheFullName}, {home.TheFullName} marked their {Ordinal(nth)} season. The club was founded in {founded}.",
        };
        if (book.Years.Count > 0)
            lines.Add($"In the seasons this career has seen, they're {book.Wins}-{book.Losses}"
                + (titles.Count > 0 ? $", with {(titles.Count == 1 ? "a title" : $"{titles.Count} titles")} ({string.Join(", ", titles.Select(y => $"{y.League} {y.Season}-{(y.Season + 1) % 100:00}"))})." : "."));
        if (best is { Games: > 0, Name.Length: > 0 }) lines.Add($"The most games for the club in that time: {best.Name}, {best.Games:N0}.");
        if (book.Retired.Count > 0 && book.Retired.Select(id => AnyPlayer(id)?.Name).Where(x => x != null).ToList() is { Count: > 0 } names)
            lines.Add($"Their retired numbers hang above the floor: {NameList(names!)}.");
        string title = $"{home.FullName}: the {Ordinal(nth)} season";
        if (Employed && home == HumanTeam) Post(title, string.Join(" ", lines), "Club");
        else PostWorld(title, string.Join(" ", lines));
        return true;
    }

    /// <summary>A man's games for a lower club, from its book ("He played 212 games for them over 5 seasons, with 2,940 points.").</summary>
    private string? BookSeasonsAt(int id, Team club) =>
        !League.Teams.Contains(club) && League.Honours.Clubs.TryGetValue(club.Id, out var b) && b.Men.TryGetValue(id, out var m) ? ClubLegacy.SeasonsLine(m) : null;
}
