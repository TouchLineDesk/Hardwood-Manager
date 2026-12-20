using System.Text.Json;
using System.Text.Json.Serialization;
using Hardwood.Core.Model;

namespace Hardwood.Core.Presentation;

/// <summary>A TV channel: its name, the letters on its bug, its colours, and the nights it owns with the show's name.</summary>
public sealed record BroadcastOutlet
{
    public string Name { get; init; } = "";
    public string Code { get; init; } = "";
    /// <summary>The bug's background and letters (hex); empty on a regional channel, which wears the home club's colours.</summary>
    public string Back { get; init; } = "";
    public string Ink { get; init; } = "";
    public bool Rounded { get; init; }
    /// <summary>"Fri", "Sat", "Sun" → the show's name.</summary>
    public Dictionary<string, string> Shows { get; init; } = new();

    public string Show(DateOnly d) => Shows.GetValueOrDefault(d.DayOfWeek.ToString()[..3], "");
    public BroadcastOutlet Fill(params (string Key, string Value)[] with)
    {
        string F(string s) { foreach (var (k, v) in with) s = s.Replace("{" + k + "}", v, StringComparison.Ordinal); return s.Trim(); }
        return this with { Name = F(Name), Code = F(Code) };
    }
}

/// <summary>
/// Run 356 (Danny, Dec 5: "unique broadcasts … national broadcasts have multiple outlets … mid week games are covered by
/// local region broadcasts"): the channels, read from <c>broadcasters.json</c>. The game ships made-up ones; a copy in the
/// player's logo folder replaces them on his PC only.
/// </summary>
public sealed class Broadcasters
{
    public const string FileName = "broadcasters.json";
    public Dictionary<string, List<BroadcastOutlet>> Leagues { get; init; } = new();
    public Dictionary<string, BroadcastOutlet> Regional { get; init; } = new();
    public BroadcastOutlet RegionalDefault { get; init; } = new();
    /// <summary>L10 (run 494): a lower US league club's own stream (tiers 3–5). Optional in the file: an older copy gets this one.</summary>
    // Review (run 494): not checked by Parse: a missing or unusable one falls back in LocalOf, the rest of the file still reads.
    public BroadcastOutlet? LocalDefault { get; init; } = new() { Name = "{city} Hoops Stream", Code = "{abbr} TV" };
    public Dictionary<string, BroadcastOutlet> Conferences { get; init; } = new();
    public BroadcastOutlet ConferenceDefault { get; init; } = new();

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private static readonly Lazy<string> ShippedText = new(() =>
    {
        using var st = typeof(Broadcasters).Assembly.GetManifestResourceStream("Hardwood.broadcasters.json")!;
        using var r = new StreamReader(st);
        return r.ReadToEnd();
    });
    public static Broadcasters Shipped { get; } = Parse(ShippedText.Value)!;
    /// <summary>The channels in use: the player's own file when he has one that reads, else the shipped ones.</summary>
    public static Broadcasters Current { get; private set; } = Shipped;

    /// <summary>Reads the text, or null when it isn't a usable file (bad JSON, a colour that isn't #RRGGBB, no channels).</summary>
    public static Broadcasters? Parse(string json)
    {
        try
        {
            var b = JsonSerializer.Deserialize<Broadcasters>(json, Options);
            if (b?.Leagues == null || b.Regional == null || b.Conferences == null || b.RegionalDefault == null || b.ConferenceDefault == null) return null;
            foreach (var key in new[] { "top", "usa", "college", "continental", "international", "default" })
                if (b.Leagues.GetValueOrDefault(key) is not { Count: > 0 }) return null;
            bool national = b.Leagues.Values.All(l => l is { Count: > 0 } && l.All(o => Named(o) && Hex(o.Back) && Hex(o.Ink)));
            bool local = b.Regional.Values.Concat(b.Conferences.Values).Append(b.RegionalDefault).Append(b.ConferenceDefault)
                .All(o => Named(o) && (o.Back is "" || Hex(o.Back)) && (o.Ink is "" || Hex(o.Ink)));
            return national && local ? b : null;
        }
        catch (Exception e) when (e is JsonException or NotSupportedException or ArgumentException) { return null; }
    }
    private static bool Named(BroadcastOutlet? o) => o is { Name.Length: > 0, Code.Length: > 0, Back: not null, Ink: not null, Shows: not null } && o.Shows.Values.All(v => v != null);
    private static bool Hex(string s) => s.Length == 7 && s[0] == '#' && s.Skip(1).All(Uri.IsHexDigit);

    /// <summary>Use the folder's own <see cref="FileName"/> if there is one. Says what happened: null (no file), true (read), false (a file that doesn't read: the shipped channels stay).</summary>
    public static bool? Use(string? folder)
    {
        Current = Shipped;
        try
        {
            if (string.IsNullOrWhiteSpace(folder)) return null;
            var path = Path.Combine(folder, FileName);
            if (!File.Exists(path)) return null;
            if (Parse(File.ReadAllText(path)) is not { } mine) return false;
            Current = mine;
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }

    /// <summary>Puts the shipped file in the folder for the player to edit; never over one that's there.</summary>
    public static bool WriteTo(string folder)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, FileName);
        if (File.Exists(path)) return false;
        File.WriteAllText(path, ShippedText.Value);
        return true;
    }

    /// <summary>The national channels of a league: "top", "usa", "college", "continental", "international" or a country.</summary>
    public IReadOnlyList<BroadcastOutlet> National(string key)
    {
        if (Leagues.TryGetValue(key, out var l) && key != "default") return l;
        string land = new string(key.Where(char.IsLetter).Take(3).ToArray()).ToUpperInvariant();
        return Leagues["default"].Select(o => o.Fill(("country", key), ("land", land))).ToList();
    }
    /// <summary>The channel that owns the night, or the league's lead.</summary>
    public BroadcastOutlet NationalOn(string key, DateOnly d) => National(key) is var l && l.FirstOrDefault(o => o.Show(d).Length > 0) is { } own ? own : l[0];
    public BroadcastOutlet RegionalOf(Team t) => (Regional.GetValueOrDefault(t.FullName) ?? Regional.GetValueOrDefault(t.City) ?? RegionalDefault)
        .Fill(("city", t.City), ("team", t.Name.Length > 0 ? t.Name : t.City), ("abbr", t.Abbreviation));
    /// <summary>L10 (run 494): a lower league club's stream.</summary>
    public BroadcastOutlet LocalOf(Team t) => (LocalDefault is { Name.Length: > 0, Code.Length: > 0 } l ? l : new BroadcastOutlet { Name = "{city} Hoops Stream", Code = "{abbr} TV" })
        .Fill(("city", t.City), ("team", t.Name.Length > 0 ? t.Name : t.City), ("abbr", t.Abbreviation));
    public BroadcastOutlet ConferenceOf(string conf) => (Conferences.GetValueOrDefault(conf) ?? ConferenceDefault).Fill(("conf", conf));
    /// <summary>Every channel, for the logo pack's name list.</summary>
    public IEnumerable<BroadcastOutlet> All => Leagues.Where(x => x.Key != "default").SelectMany(x => x.Value).Concat(Regional.Values).Concat(Conferences.Values).DistinctBy(o => o.Name);
}
