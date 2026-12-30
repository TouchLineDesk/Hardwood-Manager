using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.International;

/// <summary>I6b (run 215): one qualifying game of a window, before it is played: its window ("2026-11"), group and day.</summary>
public sealed record NationalFixture(string Key, string Group, string Home, string Away, DateOnly Day);

/// <summary>I6b (run 215): one of your nation's window games, played in the full engine on its day (#109): live, or by your
/// assistant when your club played the same day. The window's record takes this score for the pairing.</summary>
public sealed record CoachedGame(string Key, string Group, string Home, string Away, int HomePts, int AwayPts, DateOnly Day, bool Live)
{
    public bool Won(string code) => code == Home ? HomePts > AwayPts : AwayPts > HomePts;
    /// <summary>N3a (run 326): a summer tournament game's box lines (both sides), so the tournament's leaders, injuries and moods
    /// count it when the tournament is played whole at the summer's jump. Null for window games (optional in the save).</summary>
    public List<CoachedLine>? Lines { get; init; }
}

/// <summary>N3a (run 326): one player's line in a coached tournament game.</summary>
public sealed record CoachedLine(int PlayerId, string Name, string Code, int Pts, int Reb, int Ast, double Minutes);

/// <summary>
/// N3a (run 326): your nation's part in a summer tournament played by replay. A tournament is always played from its own
/// stream; each of its games still draws its seed, so a game whose result is taken from <see cref="Games"/> (one you coached on
/// its day) leaves every other game exactly as it was. With <see cref="StopAtNext"/> the replay stops at your nation's first game
/// with no result yet and hands it back (<see cref="Next"/>, with both sides as the replay built them).
/// </summary>
public sealed class CoachedPlay
{
    public required string Code { get; init; }
    public required string Key { get; init; }
    public IReadOnlyList<CoachedGame> Games { get; init; } = Array.Empty<CoachedGame>();
    public bool StopAtNext { get; init; }
    public NationalFixture? Next { get; private set; }
    public Team? NextHome { get; private set; }
    public Team? NextAway { get; private set; }
    /// <summary>The tournament's name, as the replay built it ("FIBA Basketball World Cup 2027", "EuroBasket 2029", …).</summary>
    public string Title { get; set; } = "";
    /// <summary>N3b (run 327): the tournament as far as the replay got when it stopped at your next game (its draw, its groups and
    /// every game played before; games later in the same day's order are missing). Null unless the replay stopped.</summary>
    public WorldCupRecord? SoFar { get; internal set; }

    public bool Involves(string home, string away) => home == Code || away == Code;

    public CoachedGame? Played(string round, string home, string away) =>
        Games.FirstOrDefault(c => c.Key == Key && c.Group == round && c.Home == home && c.Away == away);

    /// <summary>Called by a tournament's game step for one of your games with no result: stops the replay when asked to.</summary>
    internal void Reached(string round, string home, string away, DateOnly day, Team homeSide, Team awaySide, WorldCupRecord soFar)
    {
        if (!StopAtNext) return;
        Next = new NationalFixture(Key, round, home, away, day);
        NextHome = homeSide; NextAway = awaySide;
        SoFar = soFar;
        throw new Stop();
    }

    /// <summary>Thrown out of a tournament's nested rounds once your next game is found.</summary>
    public sealed class Stop : Exception { }

    /// <summary>Your coached game's result in place of the engine's, with its lines added to the tournament's tallies.</summary>
    /// <param name="cfg">S3 part 3 (run 506): the tournament's engine config; the coached game's minutes carry into the men's
    /// next games as an engine game's would (null: they don't, as for a quick tournament).</param>
    internal static void Count(CoachedGame c, DateOnly day, IReadOnlyDictionary<string, Team> sides,
        Dictionary<int, (string Code, string Name, int G, int Pts, int Reb, int Ast)> lines, List<Callups.Appearance> apps,
        Engine.EngineConfig? cfg = null)
    {
        if (c.Lines == null) return;
        var people = sides.Values.SelectMany(t => t.Roster).GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());
        foreach (var l in c.Lines)
        {
            if (people.TryGetValue(l.PlayerId, out var p))
            {
                apps.Add(new Callups.Appearance(p, l.Code, day, l.Minutes));
                if (cfg != null) Engine.Tiredness.AfterGame(p, l.Minutes, Rules.FibaNational.GameMinutes, day, cfg);
            }
            var was = lines.TryGetValue(l.PlayerId, out var w) ? w : (Code: l.Code, Name: l.Name, G: 0, Pts: 0, Reb: 0, Ast: 0);
            lines[l.PlayerId] = (l.Code, l.Name, was.G + 1, was.Pts + l.Pts, was.Reb + l.Reb, was.Ast + l.Ast);
        }
    }
}

/// <summary>
/// I6b (run 215, #108, #109): the national coach's games and the federation's judgement.
/// <list type="bullet">
/// <item>A window game of your nation is played in the full engine on <see cref="Rules.FibaNational"/> from your picks, on its own
/// stream (the seed, the day and the pairing), so no shared stream moves and the club's day is unchanged.</item>
/// <item>Reputation: each window moves it by how your results beat the ranking's expectation; a summer tournament by where you
/// finished against where you were seeded, plus a medal's lift.</item>
/// <item>The sack: a federation ends the job after a tournament that finished far below the seeding (a top-quarter seed out in
/// the group, or half the field below its seed).</item>
/// </list>
/// </summary>
public static class NationalGames
{
    /// <summary>A window's reputation swing: this much per win above the ranking's expectation, capped either way.</summary>
    public const double WindowRepPerWin = 1.5, WindowRepCap = 3.0;
    /// <summary>A tournament: this much per place above the seeding, capped either way; then the medal's lift.</summary>
    public const double TournamentRepPerPlace = 0.4, TournamentRepCap = 4.0;

    /// <summary>The game's own seed: the career's seed, the day and both codes (FNV-1a, the same in every process; review, run 215).</summary>
    public static ulong GameSeed(ulong seed, NationalFixture f)
    {
        ulong h = 14695981039346656037UL;
        void Mix(int v) { unchecked { h ^= (uint)v; h *= 1099511628211UL; } }
        Mix(f.Day.DayNumber);
        foreach (char c in f.Home) Mix(c);
        Mix('|');
        foreach (char c in f.Away) Mix(c);
        return seed ^ h ^ 0x4E41_5447_414D_4542UL;
    }

    /// <summary>A temporary side for one national game: the twelve on the floor, the nation's code on the scoreboard.
    /// The court puts the away side in white, so the dots differ (H416, run 375: in the nation's own colours).</summary>
    public static Team TeamOf(NationalTeam n, int id) => n.Side(id); // N1 (run 323): with your setup when it's yours

    /// <summary>The reputation a window's games are worth: the wins above what the ranking expected, ±<see cref="WindowRepCap"/>.</summary>
    public static double WindowReputation(IEnumerable<CoachedGame> games, string code, IReadOnlyDictionary<string, double> pointsBefore)
    {
        double sum = 0;
        foreach (var g in games)
        {
            string opp = g.Home == code ? g.Away : g.Home;
            double us = pointsBefore.GetValueOrDefault(code, FibaRanking.Top / 2), them = pointsBefore.GetValueOrDefault(opp, FibaRanking.Top / 2);
            sum += (g.Won(code) ? 1 : 0) - FibaRanking.Expected(us, them);
        }
        return Math.Round(Math.Clamp(sum * WindowRepPerWin, -WindowRepCap, WindowRepCap), 1);
    }

    /// <summary>Where a team finished, as a place (1 gold … the field's size), from the rounds it reached.</summary>
    public static double FinishPlace(WorldCupRecord rec, string code)
    {
        if (code == rec.Gold) return 1;
        if (code == rec.Silver) return 2;
        if (code == rec.Bronze) return 3;
        if (code == rec.Fourth) return 4;
        bool Reached(string round) => rec.Games.Any(g => g.Round == round && (g.Home == code || g.Away == code));
        int n = rec.Teams.Count;
        if (Reached(WorldCup.SemiRound)) return 3.5;
        if (Reached(WorldCup.QuarterRound)) return 6.5;
        if (Reached(Tournament.RoundOf16) || Reached(WorldCup.SecondRound)) return 12.5;
        // Out in the group: the places below the knockouts' (the field's lower part).
        int knock = rec.Games.Any(g => g.Round == Tournament.RoundOf16 || g.Round == WorldCup.SecondRound) ? 16 : 8;
        return (Math.Min(knock, n) + 1 + n) / 2.0;
    }

    /// <summary>Where a team was seeded in the field: its place among the field by world rank (1 the best).</summary>
    public static int SeedPlace(WorldCupRecord rec, string code)
    {
        var order = rec.Teams.OrderBy(t => t.Rank <= 0 ? 999 : t.Rank).ThenBy(t => t.Code, StringComparer.Ordinal).Select(t => t.Code).ToList();
        int i = order.IndexOf(code);
        return i < 0 ? rec.Teams.Count : i + 1;
    }

    /// <summary>The federation's verdict on a tournament: the reputation it's worth and whether it ends the job.</summary>
    public static (double Reputation, bool Sacked, string Verdict) Review(WorldCupRecord rec, string code, bool major)
    {
        double finish = FinishPlace(rec, code);
        int seed = SeedPlace(rec, code), n = Math.Max(1, rec.Teams.Count);
        double rep = Math.Clamp((seed - finish) * TournamentRepPerPlace, -TournamentRepCap, TournamentRepCap);
        double medal = code == rec.Gold ? 6 : code == rec.Silver ? 4 : code == rec.Bronze ? 3 : 0;
        rep += major ? medal : medal * 0.6;
        string[] knockouts = { WorldCup.SecondRound, Tournament.RoundOf16, WorldCup.QuarterRound, WorldCup.SemiRound, WorldCup.BronzeRound, WorldCup.FinalRound };
        bool groupOut = !rec.Games.Any(g => (g.Home == code || g.Away == code) && knockouts.Contains(g.Round));
        bool sacked = (groupOut && seed <= Math.Max(2, n / 4)) || finish - seed >= n / 2.0;
        string verdict = medal > 0 ? "delighted" : finish <= seed - 2 ? "pleased" : finish <= seed + 2 ? "satisfied" : sacked ? "has seen enough" : "disappointed";
        return (Math.Round(rep, 1), sacked, verdict);
    }
}
