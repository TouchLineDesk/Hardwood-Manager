namespace Hardwood.Core.International;

/// <summary>One youth event a player was named to: the record, his nation's code and how it finished, and his own awards.</summary>
public sealed record YouthHonour(WorldCupRecord Rec, string Code, string Placing, bool Mvp, bool AllStar)
{
    /// <summary>"gold", "silver", "bronze" or "" (no medal).</summary>
    public string Medal => Placing is "gold" or "silver" or "bronze" ? Placing : "";

    /// <summary>"USA U18 AmeriCup 2028: gold, MVP" / "Canada U19 World Cup 2029: out in the quarter-finals".</summary>
    public string Line => $"{Rec.NameOf(Code)} {Rec.Short}: {Placing}" + (Mvp ? ", MVP" : AllStar ? ", all-tournament five" : "");

    /// <summary>"USA U18 gold" (the medal, short, for a card) or "USA U19" (named, no medal).</summary>
    public string Short => $"{Rec.NameOf(Code)} U{YouthCups.LimitOf(Rec.Kind)}" + (Medal != "" ? $" {Medal}" : "");
}

/// <summary>
/// The youth pipeline, part 2 (Danny's queue `danny-queue-428-437-dec14`: "a recruit's youth caps and medals show on his card and
/// add a little to his rating buzz/stars; 'USA U18 gold' on the recruit page"). Read from the saved youth records (nothing new is
/// saved for the honours themselves); the buzz is a few points on the services' ranking, kept on the recruit.
/// </summary>
public static class YouthHonours
{
    /// <summary>The most a youth career adds to the services' projection when they rank a class.</summary>
    public const int MaxBuzz = 5;

    /// <summary>Every youth event the player was named to, oldest first.</summary>
    public static List<YouthHonour> Of(InternationalHistory h, int playerId)
    {
        var list = new List<YouthHonour>();
        foreach (var rec in h.YouthCups.Where(r => r.Final != null).OrderBy(r => r.Year).ThenBy(r => r.Name, StringComparer.Ordinal))
            if (rec.Teams.FirstOrDefault(t => t.Squad.Contains(playerId)) is { } team)
                list.Add(new YouthHonour(rec, team.Code, Season.GameSession.Placing(rec, team.Code),
                    rec.Mvp?.PlayerId == playerId, rec.AllStarFive.Any(x => x.PlayerId == playerId)));
        return list;
    }

    /// <summary>Every player named to a youth event, with his honours (one pass over the records).</summary>
    public static Dictionary<int, List<YouthHonour>> All(InternationalHistory h)
    {
        var map = new Dictionary<int, List<YouthHonour>>();
        foreach (var rec in h.YouthCups.Where(r => r.Final != null).OrderBy(r => r.Year).ThenBy(r => r.Name, StringComparer.Ordinal))
            foreach (var team in rec.Teams)
            {
                string placing = Season.GameSession.Placing(rec, team.Code);
                foreach (var id in team.Squad)
                {
                    if (!map.TryGetValue(id, out var l)) map[id] = l = new List<YouthHonour>();
                    l.Add(new YouthHonour(rec, team.Code, placing, rec.Mvp?.PlayerId == id, rec.AllStarFive.Any(x => x.PlayerId == id)));
                }
            }
        return map;
    }

    /// <summary>
    /// What a youth career adds to the services' view of a recruit: 1 for each event he was named to, 3 more for a gold medal, 2
    /// for silver, 1 for bronze, 2 for the MVP or 1 for the all-tournament five; at most <see cref="MaxBuzz"/> (a projection is on
    /// the 200 scale, so it moves a five-star little and a borderline four-star a few places).
    /// </summary>
    public static int Buzz(IEnumerable<YouthHonour> honours)
    {
        int b = 0;
        foreach (var x in honours)
            b += 1 + (x.Medal switch { "gold" => 3, "silver" => 2, "bronze" => 1, _ => 0 }) + (x.Mvp ? 2 : x.AllStar ? 1 : 0);
        return Math.Min(MaxBuzz, b);
    }

    /// <summary>The best of a player's youth honours for a card: his best medal, else the latest event ("USA U18 gold").</summary>
    public static YouthHonour? Best(IReadOnlyList<YouthHonour> honours) =>
        honours.OrderBy(x => x.Medal switch { "gold" => 0, "silver" => 1, "bronze" => 2, _ => 3 }).ThenByDescending(x => x.Rec.Year).FirstOrDefault();

    /// <summary>"USA U18 gold · 2 events" (for a card's value), or "" with none.</summary>
    public static string CardText(IReadOnlyList<YouthHonour> honours) => honours.Count == 0 ? ""
        : Best(honours)!.Short + (honours.Count > 1 ? $" · {honours.Count} events" : "");
}

/// <summary>
/// Run 434 (the medal ceremony and awards): a player's senior tournaments (World Cups, Olympics, continental championships and
/// U23 Nations Cups) with his nation's placing and his own awards, read from the saved records ("Serbia World Cup 2027: gold,
/// MVP"). The Olympic qualifiers are left out (no medals).
/// </summary>
public static class NationalHonours
{
    public static List<YouthHonour> Of(InternationalHistory h, int playerId)
    {
        var list = new List<YouthHonour>();
        foreach (var rec in h.WorldCups.Concat(h.Olympics).Concat(h.Continentals).Concat(h.U23Cups).Where(r => r.Final != null)
                     .OrderBy(r => r.Year).ThenBy(r => Season.GameSession.FinalDay(r)))
            if (rec.Teams.FirstOrDefault(t => t.Squad.Contains(playerId)) is { } team)
                list.Add(new YouthHonour(rec, team.Code, Season.GameSession.Placing(rec, team.Code),
                    rec.Mvp?.PlayerId == playerId, rec.AllStarFive.Any(x => x.PlayerId == playerId)));
        return list;
    }

    /// <summary>"Serbia World Cup 2027: gold, MVP · Serbia EuroBasket 2029: silver, all-tournament five": medals and awards only.</summary>
    public static string Line(IEnumerable<YouthHonour> honours) =>
        string.Join(" · ", honours.Where(x => x.Medal != "" || x.Mvp || x.AllStar).Select(x => x.Line));
}
