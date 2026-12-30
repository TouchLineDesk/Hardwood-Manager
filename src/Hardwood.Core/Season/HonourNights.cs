namespace Hardwood.Core.Season;

/// <summary>
/// Honours at the arena (Danny's `danny-choices-dec16`, run 453): the nights a legend is honoured. Each summer's Hall of
/// Fame class has an induction night in early September; a franchise that retires a Hall of Famer's jersey raises it at
/// its first home game of the new season; and the very greatest (a Hall score of <see cref="HonourNights.StatueLine"/>)
/// get a statue outside the arena of the club whose jersey he wore, unveiled at a home game after the new year.
/// Saved as optional meta <c>honour_nights</c>; older saves have none (their honours were told in the summer).
/// </summary>
public sealed class HonourNight
{
    /// <summary>"hall", "jersey" or "statue".</summary>
    public string Kind { get; set; } = "";
    /// <summary>The club honouring him (0 for the Hall's class).</summary>
    public int ClubId { get; set; }
    public List<int> PlayerIds { get; set; } = new();
    /// <summary>The Hall class's year (the summer's calendar year).</summary>
    public int Year { get; set; }
    /// <summary>The first day the night may happen: the Hall's Saturday, or the earliest home game for a club's night.</summary>
    public DateOnly From { get; set; }
    /// <summary>The day it happened; null while waiting.</summary>
    public DateOnly? On { get; set; }
    /// <summary>A club's night: the visitors that night (for the story).</summary>
    public int? OpponentId { get; set; }
}

public sealed class HonourBook
{
    public List<HonourNight> Nights { get; set; } = new();
    /// <summary>Statues by club id (player ids), kept for the Team page.</summary>
    public Dictionary<int, List<int>> Statues { get; set; } = new();
    /// <summary>Run 490 (L7): each lower US club's book (founding year, seasons, its men, its retired numbers), by club id.
    /// Optional: an older save has none until its next summer.</summary>
    public Dictionary<int, ClubLegacy> Clubs { get; set; } = new();
    /// <summary>Run 537: the retired numbers of franchises that have gone down the pyramid, by club id (the save's own table holds
    /// the top league's clubs only, so a reload lost these). Written at each save. Optional: an older save has none.</summary>
    public Dictionary<int, List<int>> Outside { get; set; } = new();
    /// <summary>Run 493 (L9): careers in the US lower leagues and the round numbers passed in them. Optional: an older save
    /// starts the book the first day it's played on this build.</summary>
    public LowerCareerBook LowerCareers { get; set; } = new();
}

public static class HonourNights
{
    /// <summary>The Hall score of the very greatest (the Hall's line is <see cref="Offseason.HallLine"/> 60): three MVPs and
    /// a long, decorated career; about LeBron James's half.</summary>
    public const double StatueLine = 120;

    /// <summary>Nights older than this many days are dropped from the book (the story has been told; the statues stay).</summary>
    public const int KeepDays = 800;

    /// <summary>The Hall of Fame's enshrinement: the first Saturday on or after September 6 of the summer's year.</summary>
    public static DateOnly HallDay(int year)
    {
        var d = new DateOnly(year, 9, 6);
        while (d.DayOfWeek != DayOfWeek.Saturday) d = d.AddDays(1);
        return d;
    }

    /// <summary>A statue is unveiled at the club's first home game on or after January 15 of the season.</summary>
    public static DateOnly StatueFrom(int seasonStartYear) => new(seasonStartYear + 1, 1, 15);

    /// <summary>The short speech line each inductee gives, picked by a stable hash of the man and the year (no random draw).</summary>
    public static string Speech(string name, CareerTotals c, string? club, int year)
    {
        var lines = new List<string>
        {
            "\"To every coach who believed in me before anyone else did: this is yours too.\"",
            "\"I wasn't the most talented man in the gym. I just stayed in it longer than anybody.\"",
            "\"My mother drove me to every practice. Mom, this one's for you.\"",
            "\"I've had a lot of nights on that floor. None like this one.\"",
        };
        if (club != null) lines.Add($"\"{club} gave me a home. Every night I played, I played for that city.\"");   // review: no city, no line
        if (c.Titles > 0) lines.Add(c.Titles == 1 ? "\"We won one. You never forget the one.\"" : $"\"{c.Titles} rings, and I still remember every loss that taught us how to win them.\"");
        if (c.Mvps > 0) lines.Add("\"The trophies are nice. The teammates are what I'll miss.\"");
        if (c.Seasons >= 15 && !RealWorld.RealCareers.Unrecorded(name)) lines.Add($"\"{c.Seasons} seasons. My knees would like a word with all of you.\"");
        uint h = 2166136261;
        foreach (char ch in $"{name}:{year}:speech") { h ^= ch; h *= 16777619; }
        return lines[(int)(h % (uint)lines.Count)];
    }
}
