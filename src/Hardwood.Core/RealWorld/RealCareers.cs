using System.Text.Json;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Core.RealWorld;

/// <summary>
/// The real players' careers before the game starts (R2 part 2b, decisions #223-#226): games, points, rebounds,
/// assists, steals and blocks through 2025-26 (Data/nba_careers.json), plus their MVP and Finals MVP awards from the
/// real history. They seed <see cref="League.Careers"/>, so the records book's career leaders, the milestones and the
/// Hall of Fame start from the real past, and the game's own seasons add on top.
/// </summary>
public static class RealCareers
{
    /// <summary>One player's real totals through 2025-26; null where the source's top-100 list doesn't reach him.</summary>
    public sealed record Line(int? Games, int? Points, int? Rebounds, int? Assists, int? Steals, int? Blocks, int? Seasons = null);

    /// <summary>
    /// H782 (run 540): are his real points on record? For four in ten of these men the source stops short of them, and
    /// <see cref="Totals"/> fills them in from last season's average (Tyus Jones "12 seasons, 3.0 ppg", really 7.3): good enough
    /// for a career list he is nowhere near the top of, not to be printed. True for everyone without a line here, and again
    /// once the seasons played in the game are most of the career.
    /// </summary>
    public static bool PointsKnown(string name, CareerTotals c) => On(name, c, l => l.Points != null);
    /// <summary>H971 (run 578): are his real games on record? Below the games list they are a guess from last season's average, and a man who has got
    /// better comes out short (Maxey 286, really 388): kept for the sums, never printed and never a milestone.</summary>
    public static bool GamesKnown(string name, CareerTotals c) => On(name, c, l => l.Games != null);
    /// <summary>"492 games", or "" when they aren't on record.</summary>
    public static string GamesText(string name, CareerTotals c) => GamesKnown(name, c) ? $"{c.Games.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} games" : "";
    /// <summary>The same for the averages: the games must be on record too (Dončić's points are, his games aren't).</summary>
    public static bool PpgKnown(string name, CareerTotals c) => On(name, c, l => l.Points != null && l.Games != null);
    public static bool RpgKnown(string name, CareerTotals c) => On(name, c, l => l.Rebounds != null && l.Games != null);
    public static bool ApgKnown(string name, CareerTotals c) => On(name, c, l => l.Assists != null && l.Games != null);

    /// <summary>Once this many times his real games are in the career, what was filled in hardly shows.</summary>
    private const int Outgrown = 3;
    private static readonly Lazy<Dictionary<string, int>> _seeded = new(() =>
    {
        var by = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var l in RealPlayers.Lines) if (Totals(l, 0) is { } t) by.TryAdd(l.Name, t.Games);
        return by;
    });
    private static bool On(string name, CareerTotals c, Func<Line, bool> recorded) =>
        !Players.TryGetValue(name, out var l) ? !Unrecorded(name) : recorded(l) || (_seeded.Value.TryGetValue(name, out int real) && c.Games >= Outgrown * real);

    /// <summary>H1006 (bug run B1): real men who played before the game starts and have no line at all here (Luke Kennard, in his tenth season, read
    /// "Career: 1 seasons" after his first here), with about how many games they had behind them: from their age, a season at least.</summary>
    private static readonly Lazy<Dictionary<string, int>> _unrecorded = new(() =>
    {
        var by = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var l in RealPlayers.Lines)
            if (!RealPlayers.Rookies.Contains(l.Name) && !Players.ContainsKey(l.Name))
                by.TryAdd(l.Name, Math.Clamp((l.Age - YoungestSeason) * GamesPerSeason, GamesPerSeason, UnlistedGamesMax));
        return by;
    });
    /// <summary>At this age a man has about no full season behind him.</summary>
    private const int YoungestSeason = 20;

    /// <summary>A real man whose seasons before the game aren't on record: his career here is only the part played here, so no page calls it his career.</summary>
    public static bool Unrecorded(string name) => _unrecorded.Value.ContainsKey(name);
    private static bool Grown(string name, CareerTotals c) => _unrecorded.Value.TryGetValue(name, out int real) && c.Games >= Outgrown * real;
    /// <summary>Do his career marks count ("passes 10,000 points")? For a man whose past isn't on record only once the part played here is most of
    /// the career; his seasons and totals are never told as the whole of it.</summary>
    public static bool Counted(string name, CareerTotals? c) => !Unrecorded(name) || c != null && Grown(name, c);
    /// <summary>"14 seasons", or "" for a man whose earlier ones aren't on record.</summary>
    public static string SeasonsText(string name, CareerTotals c) => !Unrecorded(name) ? $"{c.Seasons} season{(c.Seasons == 1 ? "" : "s")}" : "";

    /// <summary>"43,440 pts · 26.8/7.5/7.4", leaving out what isn't on record ("" when nothing is).</summary>
    public static string AveragesLine(string name, CareerTotals c)
    {
        static string N(double v) => v.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
        if (!PointsKnown(name, c)) return "";
        return $"{c.Points:N0} pts" + (!PpgKnown(name, c) ? "" : RpgKnown(name, c) && ApgKnown(name, c) ? $" · {N(c.Ppg)}/{N(c.Rpg)}/{N(c.Apg)}" : $" · {N(c.Ppg)} a game");
    }

    private sealed record Pack(Dictionary<string, Line> Players, Dictionary<string, int> Cutoff, List<(string Name, int Points)> Ladder, string Checked, string Source);
    private static readonly Lazy<Pack> _pack = new(Load);

    public static IReadOnlyDictionary<string, Line> Players => _pack.Value.Players;
    /// <summary>Each stat's top-100 cut-off: a player missing from a list has fewer than this.</summary>
    public static IReadOnlyDictionary<string, int> Cutoff => _pack.Value.Cutoff;
    /// <summary>Retired players high on the all-time scoring list (NBA careers only), highest first.</summary>
    public static IReadOnlyList<(string Name, int Points)> ScoringLadder => _pack.Value.Ladder;
    public static string Checked => _pack.Value.Checked;
    public static string Source => _pack.Value.Source;

    /// <summary>A season's worth of games, for the estimate of how many seasons a career has run when the data doesn't say.</summary>
    public const int GamesPerSeason = 70;
    /// <summary>The most games a player missing from the games list can have (the list stops at 551).</summary>
    public const int UnlistedGamesMax = 550;

    /// <summary>
    /// The career totals for one real player, or null when the source has nothing on him (most players outside the
    /// top 100 in every stat). Where one list stops short of him, the total is estimated from his games and his
    /// per-game numbers (last season's line, else this season's), kept under that list's cut-off; a player missing from
    /// the games list gets his games estimated from his known totals and his per-game numbers (at most 550).
    /// </summary>
    public static CareerTotals? Totals(RealPlayerLine line, int playerId, Func<string, int?>? clubId = null)
    {
        if (!Players.TryGetValue(line.Name, out var c)) return null;
        var row = line.Prev ?? line.Cur;
        double Per(string stat)
        {
            if (row == null) return 0;
            double V(int i) => i < row.Length ? row[i] ?? 0 : 0;
            // Columns: G, MP, FGA, FG%, 3PA, 3P%, FTA, FT%, ORB, DRB, AST, STL, BLK, TOV, PTS.
            return stat switch { "pts" => V(14), "reb" => V(8) + V(9), "ast" => V(10), "stl" => V(11), "blk" => V(12), _ => 0 };
        }
        var known = new (string Stat, int? Total)[] { ("pts", c.Points), ("reb", c.Rebounds), ("ast", c.Assists), ("stl", c.Steals), ("blk", c.Blocks) };
        int games = c.Games ?? (int)Math.Round(Math.Min(UnlistedGamesMax, known
            .Where(k => k.Total is > 0 && Per(k.Stat) > 0.2).Select(k => k.Total!.Value / Per(k.Stat)).DefaultIfEmpty(0).Average()));
        if (games <= 0) return null;
        int Of(string stat, int? total) => total ?? (int)Math.Min(Cutoff.GetValueOrDefault(stat, int.MaxValue) - 1, Math.Round(games * Per(stat)));
        var t = new CareerTotals
        {
            PlayerId = playerId,
            Games = games,
            Seasons = c.Seasons ?? Math.Max(1, (int)Math.Round((double)games / GamesPerSeason)),   // H933 (run 570): the real number (Kawhi Leonard's 798 games are 14 seasons, not 11)
            Points = Of("pts", c.Points), Rebounds = Of("reb", c.Rebounds), Assists = Of("ast", c.Assists),
            Steals = Of("stl", c.Steals), Blocks = Of("blk", c.Blocks),
        };
        // Minutes from his minutes per game, so per-minute views aren't empty.
        if (row is { Length: > 1 } && row[1] is double mp) t.Minutes = Math.Round(games * mp);
        t.Mvps = RealWorldData.Seasons.Count(s => s.Mvp == line.Name);
        t.FinalsMvps = RealWorldData.Seasons.Count(s => s.FinalsMvp == line.Name);
        // H496 (run 372): the rest of his honours and his clubs, so LeBron goes in as a Cavalier and Kawhi Leonard goes in at all.
        t.RealHonours = true;
        if (Honours.TryGetValue(line.Name, out var h))
        {
            t.AllStars = h.AllStars; t.AllLeague = h.AllNba; t.Titles = h.Titles; t.Dpoys = h.Dpoys; t.Roys = h.Roys; t.SixthMen = h.SixthMen;
            foreach (var (abbr, there) in h.Clubs)
                if (clubId?.Invoke(abbr) is { } id) t.GamesByTeam[id] = t.GamesByTeam.GetValueOrDefault(id) + there;
        }
        return t;
    }

    /// <summary>H1034 (bug run B8): 20 men's games were one more than their clubs' games add up to ("1,149 of his 1,150 games" for a man who never left).
    /// The data is right now; a career saved before is put right when it is loaded, for the men whose every club is on record. Safe to repeat.</summary>
    internal static void MendGames(string name, CareerTotals c)
    {
        if (c.RealHonours && Players.TryGetValue(name, out var l) && Honours.TryGetValue(name, out var h) && h.Clubs.Count > 0 && l.Games == h.Clubs.Values.Sum()
            && c.Games == c.GamesByTeam.Values.Sum() + 1) c.Games--;
    }

    /// <summary>A real player's honours and games by club through 2025-26 (Data/nba_honours.json).</summary>
    public sealed record HonourLine(int AllStars, int AllNba, int Titles, int Dpoys, int Roys, int SixthMen, IReadOnlyDictionary<string, int> Clubs);
    private static readonly Lazy<Dictionary<string, HonourLine>> _honours = new(LoadHonours);
    public static IReadOnlyDictionary<string, HonourLine> Honours => _honours.Value;

    private static Dictionary<string, HonourLine> LoadHonours()
    {
        var asm = typeof(RealCareers).Assembly;
        using var stream = asm.GetManifestResourceStream(asm.GetManifestResourceNames().Single(n => n.EndsWith("nba_honours.json", StringComparison.Ordinal)))!;
        using var doc = JsonDocument.Parse(stream);
        static int N(JsonElement e, string k) => e.TryGetProperty(k, out var v) ? v.GetInt32() : 0;
        return doc.RootElement.GetProperty("players").EnumerateObject().ToDictionary(p => p.Name, p => new HonourLine(
            N(p.Value, "as"), N(p.Value, "nba"), N(p.Value, "titles"), N(p.Value, "dpoy"), N(p.Value, "roy"), N(p.Value, "six"),
            p.Value.TryGetProperty("clubs", out var c) ? c.EnumerateObject().ToDictionary(x => x.Name, x => x.Value.GetInt32()) : new Dictionary<string, int>()));
    }

    private static Pack Load()
    {
        var asm = typeof(RealCareers).Assembly;
        string name = asm.GetManifestResourceNames().Single(n => n.EndsWith("nba_careers.json", StringComparison.Ordinal));
        using var stream = asm.GetManifestResourceStream(name)!;
        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;
        int? N(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;
        var players = root.GetProperty("players").EnumerateObject().ToDictionary(p => p.Name,
            p => new Line(N(p.Value, "g"), N(p.Value, "pts"), N(p.Value, "reb"), N(p.Value, "ast"), N(p.Value, "stl"), N(p.Value, "blk"), N(p.Value, "s")));
        var cutoff = root.GetProperty("cutoff").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32());
        var ladder = root.GetProperty("scoringLadder").EnumerateArray()
            .Select(e => (e.GetProperty("name").GetString()!, e.GetProperty("pts").GetInt32())).OrderByDescending(x => x.Item2).ToList();
        return new Pack(players, cutoff, ladder, root.GetProperty("checked").GetString() ?? "", root.GetProperty("source").GetString() ?? "");
    }
}
