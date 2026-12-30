using System.Globalization;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>One man whose number a club has retired. <paramref name="Under"/> is the small line at the foot of his banner,
/// <paramref name="Line"/> what he did for the club and <paramref name="When"/> the night it went up, or will (empty when the
/// save no longer keeps the night).</summary>
public sealed record RaisedJersey(int PlayerId, Player? Player, string Name, string LastName, int Number, string Under, string Line, string When,
    bool Waiting, bool Statue, IReadOnlyList<(string Value, string Label)> Stats);

/// <summary>
/// Run 537 (broadcast package item 6, `danny-broadcast-graphics-dec22`, Danny's canvas board "Jersey retirement"): a club's retired
/// numbers, newest first, for the Team page's rafters board. Read only: the summer decides who (<see cref="Offseason"/>, the club
/// books, the college legacy books), the jersey nights say when. Nothing is kept or drawn for the board.
/// </summary>
public sealed record JerseyShow(Team Club, bool College, IReadOnlyList<RaisedJersey> Men)
{
    public static JerseyShow Build(GameSession s, Team t) =>
        s.World.College is { } cw && cw.Programs.Contains(t) ? new(t, true, OfProgram(cw, t)) : new(t, false, OfClub(s, t));

    private static List<RaisedJersey> OfProgram(CollegeWorld cw, Team t) =>
        cw.LegacyOf(t.Id).Rafters.OrderByDescending(h => h.Class).ThenByDescending(h => h.Score).ThenBy(h => h.PlayerId).Select(h =>
        {
            var p = cw.Players.FirstOrDefault(x => x.Id == h.PlayerId);
            return new RaisedJersey(h.PlayerId, p, h.Name, LastOf(h.Name), h.Jersey!.Value, h.Years,
                h.Why.Count > 0 ? string.Join(" · ", h.Why.Take(3)) + "." : "", $"Retired with the program's Hall of Fame class of {h.Class}.", false, false,
                h.G == 0 ? new List<(string, string)>() : new() { (N(h.G), "GAMES"), (N(h.Pts), "POINTS"), (N(h.Reb), "REBOUNDS"), (N(h.Ast), "ASSISTS") });
        }).ToList();

    private static List<RaisedJersey> OfClub(GameSession s, Team t)
    {
        var honours = s.League.Honours;
        var book = honours.Clubs.GetValueOrDefault(t.Id);
        var men = new List<(RaisedJersey Man, int Year, int Order)>();
        int order = 0;
        foreach (var id in s.RetiredNumbersOf(t))
        {
            order++;   // each list has its newest last
            if (s.AnyPlayer(id) is not { } p) continue;
            var night = honours.Nights.LastOrDefault(n => n.Kind == "jersey" && n.ClubId == t.Id && n.PlayerIds.Contains(id));
            var hall = s.League.HallOfFame.FirstOrDefault(h => h.PlayerId == id);
            // A lower club's legend is honoured for what its own book says he did there; a franchise's for his career.
            var man = book != null && book.Retired.Contains(id) ? book.Men.GetValueOrDefault(id) : null;
            var career = book != null && book.Retired.Contains(id) ? null : s.League.Careers.GetValueOrDefault(id);
            int here = man?.Games ?? career?.GamesByTeam.GetValueOrDefault(t.Id) ?? 0;
            // A career begun before v0.359.0 counts a real veteran's clubs, titles and All-Star games from its first day only.
            bool counted = career is { RealHonours: false } && RealWorld.RealCareers.Players.ContainsKey(p.Name);
            bool waiting = night is { On: null };
            var line = new List<string>();
            if (man != null) line.Add(ClubLegacy.SeasonsLine(man));
            else if (here > 0) line.Add(GameSession.GamesLine(here) + (counted ? " in this career." : "."));
            if (career != null && hall != null) line.Add($"Hall of Fame, class of {hall.Year}.");
            bool statue = honours.Statues.TryGetValue(t.Id, out var st) && st.Contains(id);
            if (statue) line.Add("His statue stands outside the arena.");
            men.Add((new RaisedJersey(id, p, p.Name, p.LastName, JerseySpec.NumberFor(id), here > 0 && !counted ? $"{N(here)} GAMES" : "",
                string.Join(" ", line), When(s, t, night), waiting, statue, man != null ? Stats(man) : career != null ? Stats(career, here, p, counted) : new()),
                night?.Year ?? (career != null ? hall?.Year : null) ?? 0, order));
        }
        return men.OrderByDescending(m => m.Man.Waiting).ThenByDescending(m => m.Year).ThenByDescending(m => m.Order).Select(m => m.Man).ToList();
    }

    private static string When(GameSession s, Team t, HonourNight? night)
    {
        if (night == null) return "";
        if (night.On is { } on)
            return $"Raised on {Day(on)}" + (night.OpponentId is { } o && s.FindTeam(o) is { } foe ? $", before the game against {foe.TheFullName}." : ".");
        var from = night.From > s.Today ? night.From : s.Today;
        // The night's own rule (RunHonourNights): the first home game, the league's or a cup's.
        var next = s.Schedule.Where(g => g.Home.Id == t.Id && g.Date >= from && !s.Results.ContainsKey(g.Index)).Select(g => (g.Date, Foe: (Team?)g.Away))
            .Concat(s.World.FixturesOf(t.Id).Where(x => x.fixture.HomeId == t.Id && !x.fixture.Played && x.fixture.Date >= from)
                .Select(x => (x.fixture.Date, Foe: s.FindTeam(x.fixture.AwayId))))
            .OrderBy(x => x.Date).Take(1).ToList();
        return next.Count == 0 ? "It goes up before the first home game of the season."
            : $"It goes up before the next home game: {Day(next[0].Date)}" + (next[0].Foe is { } a ? $", against {a.TheFullName}." : ".");
    }

    private static List<(string, string)> Stats(ClubMan m) =>
        new() { (N(m.Seasons), m.Seasons == 1 ? "SEASON" : "SEASONS"), (N(m.Games), "GAMES"), (N(m.Points), "POINTS"), (N(m.Rebounds), "REBOUNDS"), (N(m.Assists), "ASSISTS") };

    /// <summary>The career book keeps games by club and everything else for the whole career, so those tiles say so.</summary>
    private static List<(string, string)> Stats(CareerTotals c, int here, Player p, bool counted)
    {
        var tiles = new List<(string, string)>();
        if (here > 0 && !counted) tiles.Add((N(here), "GAMES HERE"));
        // H1006 (bug run B1): a real man whose earlier seasons aren't on record.
        bool whole = !RealWorld.RealCareers.Unrecorded(p.Name); string since = $" SINCE {RealWorld.RealPlayers.RookieYear}";
        tiles.Add((N(c.Points), whole ? "CAREER POINTS" : "PTS" + since));
        tiles.Add(p.PrimaryPosition is Position.PG or Position.SG ? (N(c.Assists), whole ? "CAREER ASSISTS" : "AST" + since) : (N(c.Rebounds), whole ? "CAREER REBOUNDS" : "REB" + since));
        tiles.AddRange(new[] { (c.Mvps, "MVP AWARD", "MVP AWARDS"), (counted ? 0 : c.Titles, "CAREER TITLE", "CAREER TITLES"), (counted ? 0 : c.AllStars, "ALL-STAR PICK", "ALL-STAR PICKS"), (whole ? c.Seasons : 0, "CAREER SEASON", "CAREER SEASONS") }
            .Where(x => x.Item1 > 0).Take(Tiles - tiles.Count).Select(x => (N(x.Item1), x.Item1 == 1 ? x.Item2 : x.Item3)));
        return tiles;
    }

    public const int Tiles = 5;
    private static string N(int n) => n.ToString("N0", CultureInfo.InvariantCulture);
    private static string Day(DateOnly d) => d.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture);
    /// <summary>A graduate's name is kept whole: everything after the first word ("St. John", "Whitfield-Oyelaran").</summary>
    private static string LastOf(string name) => name.IndexOf(' ') is > 0 and var i ? name[(i + 1)..] : name;

    /// <summary>The club and the man a jersey message is about, or null for any other message.</summary>
    public static (Team Club, int PlayerId)? Story(GameSession s, InboxMessage m)
    {
        if (m.Category == "Roster" && s.InCollege && m.Title.StartsWith(GameSession.RaftersLead, StringComparison.Ordinal) && s.World.College is { } cw)
            return cw.LegacyOf(s.HumanTeam.Id).Rafters.FirstOrDefault(h => m.Title == GameSession.RaftersTitle(h)) is { } h ? (s.HumanTeam, h.PlayerId) : null;
        if (m.Category != "Awards") return null;
        foreach (var n in s.League.Honours.Nights.Where(n => n.Kind == "jersey" && n.On == m.Date && n.PlayerIds.Count > 0))
            if (s.FindTeam(n.ClubId) is { } t && s.AnyPlayer(n.PlayerIds[0]) is { } p && m.Title == GameSession.JerseyNightTitle(t, p)
                && s.RetiredNumbersOf(t).Contains(p.Id)) return (t, p.Id);
        return null;
    }
}

public sealed partial class GameSession
{
    private void KeepOutsideNumbers() =>
        League.Honours.Outside = World.Clubs.Where(t => t.RetiredNumbers.Count > 0 && !League.Teams.Contains(t)).DistinctBy(t => t.Id).ToDictionary(t => t.Id, t => t.RetiredNumbers.ToList());

    private void RestoreOutsideNumbers()
    {
        foreach (var (id, men) in League.Honours.Outside)
            if (World.TeamById(id) is { } t) t.RetiredNumbers.AddRange(men.Where(p => !t.RetiredNumbers.Contains(p)));
    }

    internal const string RaftersLead = "Into the rafters: ";
    internal static string RaftersTitle(LegacyInductee h) => $"{RaftersLead}No. {h.Jersey}, {h.Name}";
    internal static string JerseyNightTitle(Team club, Player p) => $"{club.FullName} raise {p.Name}'s jersey to the rafters";

    /// <summary>The numbers nobody at this club is given on the court any more (presentation only: <see cref="Presentation.ShirtNumbers"/>).</summary>
    public IReadOnlySet<int> RetiredShirtsOf(Team t) =>
        (World.College is { } cw && cw.Programs.Contains(t) ? cw.LegacyOf(t.Id).Rafters.Select(h => h.Jersey!.Value) : RetiredNumbersOf(t).Select(JerseySpec.NumberFor)).ToHashSet();
}
