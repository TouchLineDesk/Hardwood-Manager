using System.Globalization;
using Hardwood.Core.International;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// N6b (run 433, <c>claude/national-team-manager-plan.md</c>): your nation on the Schedule page. While you coach a nation the
/// page gets a chip with its name: its games of the last year of your spell (the qualifying windows, the summer tournaments and
/// this summer's games so far) and the ones to come (the next window's games, the tournament's next game). They are never mixed
/// into the club's games, its records or its filters. Built from the saved results; reads only.
/// </summary>
public sealed partial class GameSession
{
    private (DateOnly Day, string Code, int Played, int Windows, IReadOnlyList<MyGame> Games)? _nationalGamesCache;
    private readonly Dictionary<string, Team> _nationSides = new();

    /// <summary>N6b: your nation's games for the Schedule page, oldest first (empty without a national job). Each opponent is a
    /// stand-in side carrying the nation's name and code (no players); a tournament game is on a neutral floor.</summary>
    public IReadOnlyList<MyGame> MyNationalGames()
    {
        var job = NationalJobState;
        if (job.Code is not { } code) return Array.Empty<MyGame>();
        var h = World.International;
        if (_nationalGamesCache is { } c && c.Day == Today && c.Code == code && c.Played == job.Games.Count && c.Windows == h.Windows.Count)
            return c.Games;
        var inv = CultureInfo.InvariantCulture;
        DateOnly from = job.Since ?? Today;
        if (from < Today.AddDays(-365)) from = Today.AddDays(-365);
        var names = new Dictionary<string, string>();
        foreach (var t in NationalTeams.Ranked(this)) names.TryAdd(t.Nation.Code, t.Name);
        var list = new List<MyGame>();
        var seen = new HashSet<(DateOnly, string, string)>();

        void Add(DateOnly day, string home, string away, int? homePts, int? awayPts, string comp, string stage, bool neutral)
        {
            if (day < from || !seen.Add((day, home, away))) return;
            string opp = home == code ? away : home;
            bool us = home == code;
            list.Add(new MyGame(day, NationSide(opp, names.GetValueOrDefault(opp, opp)), us && !neutral, comp, stage,
                    homePts == null ? null : us ? homePts : awayPts, awayPts == null ? null : us ? awayPts : homePts, null)
                { Neutral = neutral, Group = job.Name });
        }
        bool Day(string md, int year, out DateOnly d) => DateOnly.TryParseExact($"{md} {year}", "MMM d yyyy", inv, DateTimeStyles.None, out d);

        // The qualifying windows played (their saved records).
        foreach (var w in h.Windows)
        {
            if (!DateOnly.TryParseExact(w.Key + "-01", "yyyy-MM-dd", inv, DateTimeStyles.None, out var month)) continue;
            foreach (var g in w.Games.Where(g => g.Home == code || g.Away == code))
                if (Day(g.Day, month.Year, out var d)) Add(d, g.Home, g.Away, g.HomePts, g.AwayPts, $"{w.Target} qualifiers", g.Round, false);
        }
        // The summer tournaments played (World Cups, Olympics and their qualifiers, the continental championships).
        foreach (var rec in h.WorldCups.Concat(h.Olympics).Concat(h.OlympicQualifiers).Concat(h.Continentals))
        {
            if (rec.Teams.All(t => t.Code != code)) continue;
            foreach (var g in rec.Games.Where(g => g.Home == code || g.Away == code))
                if (Day(g.Day, rec.Year, out var d)) Add(d, g.Home, g.Away, g.HomePts, g.AwayPts, rec.Short, g.Round, true);
        }
        // Games kept on the job until their window or tournament is in the records: a window under way, this summer's tournament.
        foreach (var g in job.Games)
        {
            if (IsTournamentKey(g.Key))
                Add(g.Day, g.Home, g.Away, g.HomePts, g.AwayPts, TitleShort(job.SummerTitle ?? "Tournament"), g.Group, true);
            else
                Add(g.Day, g.Home, g.Away, g.HomePts, g.AwayPts, $"{WindowTarget(g.Key, g.Day)} qualifiers", g.Group, false);
        }
        // To come: the next window's games and the summer tournament's next game.
        foreach (var w in MyNationalWindowGames)
            Add(w.Fixture.Day, w.Fixture.Home, w.Fixture.Away, null, null, $"{WindowTarget(w.Fixture.Key, w.Fixture.Day)} qualifiers", w.Fixture.Group, false);
        if (InSummerTournament && MyTournamentNext is { Next: { } n } p)
            Add(n.Day, n.Home, n.Away, null, null, TitleShort(p.Title), n.Group, true);
        // H1001 (run 586): or, once it is drawn, its first game, as Tactics and Squad have it.
        else if (DrawnFirstGame(code) is { } opener)
            Add(opener.Date, code, opener.Opponent.Abbreviation, null, null, opener.Competition, opener.Stage, true);

        var games = list.OrderBy(g => g.Date).ToList();
        _nationalGamesCache = (Today, code, job.Games.Count, h.Windows.Count, games);
        return games;
    }

    /// <summary>N6b: what a window qualifies for ("2027 World Cup"), from its key ("2026-11").</summary>
    private static string WindowTarget(string key, DateOnly day)
    {
        var w = FibaCalendar.InYear(day.Year).Concat(FibaCalendar.InYear(day.Year - 1))
            .FirstOrDefault(e => e.Kind == FibaEventKind.Window && Qualifying.KeyOf(e) == key);
        return w != null ? Qualifying.TargetOf(w) : "FIBA";
    }

    /// <summary>N6b: a stand-in side for a nation on the Schedule page (its name and code only; never in a game).</summary>
    private Team NationSide(string code, string name)
    {
        if (_nationSides.TryGetValue(code, out var t)) return t;
        t = new Team { Id = -940_000 - _nationSides.Count, City = name, Name = "", Abbreviation = code, Division = "FIBA" };
        _nationSides[code] = t;
        return t;
    }
}
