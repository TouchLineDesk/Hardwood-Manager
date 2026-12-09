using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Graphics;

/// <summary>
/// Run 376 (Danny, Dec 8): the graphics folder on his PC (<c>HW\app\disk\graphics</c>), read where it is and never shipped:
/// <c>logos\RW_NBA_&lt;City&gt;_&lt;Name&gt;.png</c>, <c>logos\RW_NBA_G_League_…</c>, <c>logos\collegelogos\RW_College_…</c>,
/// <c>jerseys\RW_NBA_…_Home|Away|Alternate_1|Alternate_2.png</c>, <c>courts\gamecast\RW_NBA_….jpg</c>, and the competitions'
/// marks (the NBA's, the G League's and the two conferences'). It fills in after the logo pack and the older graphics packs.
/// </summary>
public sealed class RwPack
{
    public string Root { get; }
    private readonly Dictionary<string, string> _logos = new(), _college = new(), _courts = new(), _named = new();
    private readonly Dictionary<string, Dictionary<string, string>> _jerseys = new();
    private RwPack(string root) => Root = root;
    public static RwPack Empty { get; } = new("");

    public bool IsEmpty => _logos.Count + _jerseys.Count + _courts.Count + _college.Count == 0;
    public int Logos => _logos.Count;
    public int Courts => _courts.Count;
    public int Kits => _jerseys.Count;

    /// <summary>The first folder that holds the pack, itself or as <c>app\disk\graphics</c> inside it.</summary>
    public static RwPack Find(params string?[] folders)
    {
        foreach (var f in folders)
        {
            if (string.IsNullOrWhiteSpace(f)) continue;
            foreach (var root in new[] { f, Path.Combine(f, "app", "disk", "graphics"), Path.Combine(f, "graphics") })
                if (Scan(root) is { IsEmpty: false } p) return p;
        }
        return Empty;
    }

    public static RwPack Scan(string root)
    {
        var p = new RwPack(root);
        try
        {
            string logos = Path.Combine(root, "logos");
            foreach (var (f, n) in Files(logos, "RW_NBA_")) p._logos.TryAdd(Key(n.StartsWith("G_League_", StringComparison.OrdinalIgnoreCase) ? n["G_League_".Length..] : n), f);
            foreach (var (f, n) in Files(Path.Combine(logos, "collegelogos"), "RW_College_")) p._college.TryAdd(Key(n), f);
            foreach (var (f, n) in Files(Path.Combine(root, "courts", "gamecast"), "RW_NBA_")) p._courts.TryAdd(Key(n), f);
            foreach (var (f, n) in Files(Path.Combine(root, "jerseys"), "RW_NBA_"))
                foreach (var kind in Kinds)
                    if (n.EndsWith("_" + kind, StringComparison.OrdinalIgnoreCase))
                    {
                        string team = Key(n[..^(kind.Length + 1)]);
                        if (!p._jerseys.TryGetValue(team, out var d)) p._jerseys[team] = d = new();
                        d.TryAdd(kind, f);
                    }
            void Named(string file, params string[] names)
            {
                string path = Path.Combine(logos, file);
                // Only beside the teams' logos: another folder's "conf1logo.png" could be anything.
                if (p._logos.Count > 0 && File.Exists(path)) foreach (var n in names) p._named[LogoPack.Key(n)] = path;
            }
            Named("DDSPB.png", "NBA", "National Basketball Association");
            Named("DDSPBD.png", "NBA G League", "G League");
            Named("conf1logo.png", "Eastern Conference", "East Conference");
            Named("conf2logo.png", "Western Conference", "West Conference");
        }
        catch (Exception e) { Diagnostics.Log.Caught("RwPack.Scan", e); }
        return p;
    }

    /// <summary>Home, road and the two alternates, in the order the Team page shows them.</summary>
    public static readonly string[] Kinds = { "Home", "Away", "Alternate_1", "Alternate_2" };

    private static IEnumerable<(string File, string Name)> Files(string dir, string prefix) => !Directory.Exists(dir) ? Array.Empty<(string, string)>()
        : Directory.EnumerateFiles(dir).Where(f => Path.GetExtension(f).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg")
            .Select(f => (f, n: Path.GetFileNameWithoutExtension(f))).Where(x => x.n.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Select(x => (x.f, x.n[prefix.Length..])).OrderBy(x => x.f, StringComparer.OrdinalIgnoreCase);

    /// <summary>"Los_Angeles_(C)_Clippers" and "Los_Angeles_C_Clippers" are the Los Angeles Clippers.</summary>
    private static string Key(string n) => LogoPack.Key(n.Replace("(C)", "").Replace("(L)", "").Replace("Angeles_C_", "Angeles_").Replace("Angeles_L_", "Angeles_"));

    /// <summary>The key of a real NBA or G League team, or null: a made-up club never wears a real one's art.</summary>
    private static string? ProKey(Team t) => GraphicsPack.ProKey(t) != null || GLeagueClubs.Of(t) != null ? LogoPack.Key($"{t.City} {t.Name}") : null;

    public string? LogoFor(Team t)
    {
        if (ProKey(t) is { } k) return _logos.GetValueOrDefault(k);
        return GraphicsPack.SchoolKey(t) != null ? _college.GetValueOrDefault(LogoPack.Key($"{t.City} {t.Name}")) : null;
    }
    public string? CourtFor(Team t) => ProKey(t) is { } k ? _courts.GetValueOrDefault(k) : null;
    public string? JerseyFor(Team t, int kind) => ProKey(t) is { } k && _jerseys.TryGetValue(k, out var d) && kind >= 0 && kind < Kinds.Length ? d.GetValueOrDefault(Kinds[kind]) : null;
    /// <summary>A competition's mark by name ("NBA", "G League", "Eastern Conference"), or null.</summary>
    public string? FindName(string name) => _named.GetValueOrDefault(LogoPack.Key(name));

    /// <summary>Where the floor's lines (baselines, sidelines) sit in a court image of 1500 x 675: left, top, right, bottom. Measured
    /// from each image (run 376), so the players stand where the painted lines are.</summary>
    public static (double L, double T, double R, double B) LinesOf(Team t) => Lines.GetValueOrDefault(t.Name, (77, 50, 1423, 623));
    private static readonly Dictionary<string, (double, double, double, double)> Lines = new()
    {
        ["Hawks"] = (80, 43, 1422, 626), ["Celtics"] = (77, 48, 1421, 630), ["Nets"] = (75, 53, 1424, 629), ["Hornets"] = (78, 43, 1417, 617), ["Bulls"] = (80, 42, 1416, 614),
        ["Cavaliers"] = (80, 54, 1416, 631), ["Mavericks"] = (82, 47, 1416, 621), ["Nuggets"] = (83, 53, 1413, 627), ["Pistons"] = (62, 58, 1430, 626), ["Warriors"] = (79, 53, 1418, 622),
        ["Rockets"] = (82, 54, 1416, 617), ["Pacers"] = (76, 53, 1420, 626), ["Clippers"] = (78, 51, 1418, 612), ["Lakers"] = (79, 54, 1419, 621), ["Grizzlies"] = (72, 50, 1430, 625),
        ["Heat"] = (73, 49, 1423, 620), ["Bucks"] = (71, 53, 1429, 620), ["Timberwolves"] = (76, 48, 1420, 618), ["Pelicans"] = (74, 46, 1422, 605), ["Knicks"] = (57, 52, 1437, 627),
        ["Thunder"] = (67, 53, 1424, 620), ["Magic"] = (73, 52, 1424, 616), ["76ers"] = (71, 57, 1436, 624), ["Suns"] = (76, 54, 1422, 621), ["Trail Blazers"] = (71, 44, 1429, 626),
        ["Kings"] = (98, 53, 1401, 625), ["Spurs"] = (71, 55, 1429, 627), ["Raptors"] = (89, 56, 1410, 606), ["Jazz"] = (78, 39, 1421, 626), ["Wizards"] = (62, 42, 1436, 615),
    };
}
