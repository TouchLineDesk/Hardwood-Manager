using System.Globalization;

namespace Hardwood.Core.Presentation;

/// <summary>A holiday's look on a broadcast: the apron, its edge and lettering, the score bug's top line, the centre circle ("" keeps
/// the club's) and the motif (<see cref="Holidays.Motifs"/>). <see cref="Marquee"/>: a national channel takes every game of the day.</summary>
public sealed record HolidayLook(string Name, string Greeting, string Apron, string Edge, string Ink, string Top, string Clock, string Centre, string Motif, bool Marquee = false)
{
    /// <summary>The holiday a home club's country keeps on a day, or null.</summary>
    public static HolidayLook? On(DateOnly d, string country = "USA") => Holidays.On(d, country);
}

/// <summary>
/// Run 358 (queue item 8, part 4; Danny, Dec 5: "usa holidays for usa leagues, and other holidays for their country holidays and
/// leagues too"): each country's days as a table, worked out per year. To add one, add a line. A country's own days come first,
/// then the shared ones. Look only: no random numbers, nothing saved, nothing scheduled by it.
/// </summary>
public static class Holidays
{
    public static readonly string[] Motifs = { "snow", "leaf", "star", "pumpkin", "heart", "clover", "egg", "lantern", "flag", "candle" };

    private sealed record Day(Func<int, DateOnly?> When, HolidayLook Look, int Length = 1);

    // ---------------------------------------------------------------- dates
    private static Func<int, DateOnly?> On(int month, int day) => y => new DateOnly(y, month, day);
    /// <summary>The nth weekday of a month; n = -1 is the last one.</summary>
    private static Func<int, DateOnly?> Nth(int n, DayOfWeek w, int month) => y =>
    {
        if (n < 0) { var last = new DateOnly(y, month, DateTime.DaysInMonth(y, month)); return last.AddDays(-(((int)last.DayOfWeek - (int)w + 7) % 7)); }
        var first = new DateOnly(y, month, 1);
        return first.AddDays(((int)w - (int)first.DayOfWeek + 7) % 7 + 7 * (n - 1));
    };
    /// <summary>Easter Sunday in the western churches.</summary>
    public static DateOnly Easter(int y)
    {
        int a = y % 19, b = y / 100, c = y % 100, h = (19 * a + b - b / 4 - (b - (b + 8) / 25 + 1) / 3 + 15) % 30;
        int l = (32 + 2 * (b % 4) + 2 * (c / 4) - h - c % 4) % 7, m = (a + 11 * h + 22 * l) / 451, n = h + l - 7 * m + 114;
        return new DateOnly(y, n / 31, n % 31 + 1);
    }
    /// <summary>Easter Sunday in the Orthodox churches (the Julian reckoning, on our calendar).</summary>
    public static DateOnly OrthodoxEaster(int y)
    {
        int d = (19 * (y % 19) + 15) % 30, e = (2 * (y % 4) + 4 * (y % 7) - d + 34) % 7, n = d + e + 114;
        return DateOnly.FromDateTime(new JulianCalendar().ToDateTime(y, n / 31, n % 31 + 1, 0, 0, 0, 0));
    }
    /// <summary>The first day of the lunar year, or null past the calendar's table (about 2100 for China's; Korea's stops about 2050, so the Chinese date, nearly always the same one, carries on).</summary>
    private static Func<int, DateOnly?> Lunar(EastAsianLunisolarCalendar c) => y =>
        y > c.MaxSupportedDateTime.Year - 1 ? c is ChineseLunisolarCalendar ? null : Lunar(new ChineseLunisolarCalendar())(y) : DateOnly.FromDateTime(c.ToDateTime(y, 1, 1, 0, 0, 0, 0));
    /// <summary>The evening of the first candle, as games are played at night: the day before 25 Kislev (the Hebrew year's third month).</summary>
    private static DateOnly? Hanukkah(int y) => y > 2200 ? null : DateOnly.FromDateTime(new HebrewCalendar().ToDateTime(y + 3761, 3, 25, 0, 0, 0, 0)).AddDays(-1);

    // ---------------------------------------------------------------- looks
    private static HolidayLook Christmas(string name = "CHRISTMAS DAY", bool marquee = false) =>
        new(name, name == "CHRISTMAS DAY" ? "HAPPY HOLIDAYS" : "MERRY CHRISTMAS", "#7A1820", "#1F5F3C", "#F3D892", "#B3262E", "#2A0E12", "#B3262E", "snow", marquee);
    private static HolidayLook NewYear(string name, bool marquee = false) => new(name, "HAPPY NEW YEAR", "#1C1540", "#E3B341", "#FFE9A8", "#3A2C7A", "#120E2A", "", "star", marquee);
    private static HolidayLook Thanksgiving(bool marquee = false) => new("THANKSGIVING", "HAPPY THANKSGIVING", "#4A2A12", "#D9822B", "#FFD9A0", "#8A4B14", "#2A1A0E", "", "leaf", marquee);
    private static HolidayLook Easters() => new("EASTER SUNDAY", "HAPPY EASTER", "#3B2A5E", "#F2C94C", "#F7E6FF", "#5B3F91", "#1B1330", "", "egg");
    private static HolidayLook Kings(string name) => new(name, "HAPPY THREE KINGS DAY", "#2B1B52", "#E3B341", "#FFE9A8", "#4B2E83", "#150D2B", "", "star");
    private static HolidayLook Lantern(string name) => new(name, "HAPPY NEW YEAR", "#7A0F14", "#E3B341", "#FFE08A", "#B01E23", "#2B070A", "", "lantern");
    /// <summary>A national day: the flag's two colours, darkened to carry the lettering.</summary>
    private static HolidayLook Nation(string name, string first, string second, string greeting = "", string motif = "flag")
    {
        string top = BroadcastPackage.Deep(first, 5), apron = BroadcastPackage.Deep(first, 8);
        return new(name, greeting.Length > 0 ? greeting : name, apron, second, BroadcastPackage.Mix(second, "#FFFFFF", 0.6), top, BroadcastPackage.Mix(apron, "#0B0D12", 0.6), "", motif);
    }

    private static readonly Day XmasDay = new(On(12, 25), Christmas()), Eve = new(On(12, 31), NewYear("NEW YEAR'S EVE")), Year = new(On(1, 1), NewYear("NEW YEAR'S DAY"));
    private static readonly Day West = new(y => Easter(y), Easters()), East = new(y => OrthodoxEaster(y), Easters()), Jan7 = new(On(1, 7), Christmas("ORTHODOX CHRISTMAS"));
    private static readonly Day Boo = new(On(10, 31), new("HALLOWEEN", "HAPPY HALLOWEEN", "#1A0F24", "#E8731A", "#FFB066", "#A84A06", "#140A1C", "", "pumpkin"));
    private static readonly Day Hearts = new(On(2, 14), new("VALENTINE'S DAY", "HAPPY VALENTINE'S DAY", "#5E1238", "#F27BA5", "#FFD3E2", "#A11D57", "#260817", "", "heart"));
    private static readonly Day Clovers = new(On(3, 17), new("ST. PATRICK'S DAY", "HAPPY ST. PATRICK'S DAY", "#0D4A26", "#8FD694", "#D6F5D8", "#12703A", "#062312", "", "clover"));

    private static readonly Day[] Western = { XmasDay, Eve, Year, West }, Orthodox = { Eve, Year, Jan7, East }, Secular = { Eve, Year };
    /// <summary>Greece and Romania: Christmas on Dec 25, Easter with the Orthodox churches.</summary>
    private static readonly Day[] Mixed = { XmasDay, Eve, Year, East };

    private static readonly Day[] Usa =
    {
        new(On(12, 25), Christmas(marquee: true)), new(Nth(4, DayOfWeek.Thursday, 11), Thanksgiving(true)), new(On(12, 31), NewYear("NEW YEAR'S EVE", true)), new(On(1, 1), NewYear("NEW YEAR'S DAY", true)),
        new(Nth(3, DayOfWeek.Monday, 1), new("MLK DAY", "HONORING DR. KING", "#10233F", "#E3B341", "#DCEBFF", "#1D4272", "#0B1729", "", "", true)),
        Boo, new(On(11, 11), Nation("VETERANS DAY", "#1B2A4E", "#C23B44", "THANK YOU, VETERANS", "star")), Hearts, Clovers, West,
        new(Nth(-1, DayOfWeek.Monday, 5), Nation("MEMORIAL DAY", "#1B2A4E", "#C23B44", "WE REMEMBER", "star")), new(On(7, 4), Nation("INDEPENDENCE DAY", "#1F3F8F", "#E0454F", "HAPPY FOURTH OF JULY", "star")),
    };

    private static Day N(int m, int d, string name, string first, string second, string greeting = "") => new(On(m, d), Nation(name, first, second, greeting));
    private static Day[] With(Day[] shared, params Day[] own) => own.Concat(shared).ToArray();

    private static readonly Dictionary<string, Day[]> ByCountry = new()
    {
        ["USA"] = Usa,
        // Toronto keeps the league's days and adds its own country's.
        ["Canada"] = With(Usa.Where(x => x.Look.Name is not ("VETERANS DAY" or "MEMORIAL DAY" or "INDEPENDENCE DAY")).ToArray(),
            new(Nth(2, DayOfWeek.Monday, 10), Thanksgiving()), N(11, 11, "REMEMBRANCE DAY", "#8A1C22", "#FFFFFF", "LEST WE FORGET"), N(7, 1, "CANADA DAY", "#C8232C", "#FFFFFF")),
        ["Spain"] = With(Western, N(10, 12, "HISPANIC DAY", "#AA151B", "#F1BF00"), N(12, 6, "CONSTITUTION DAY", "#AA151B", "#F1BF00"), new(On(1, 6), Kings("DÍA DE REYES"))),
        ["Turkey"] = With(Secular, N(10, 29, "REPUBLIC DAY", "#C8102E", "#FFFFFF"), N(4, 23, "CHILDREN'S DAY", "#C8102E", "#FFFFFF"), N(5, 19, "YOUTH AND SPORTS DAY", "#C8102E", "#FFFFFF")),
        ["Germany"] = With(Western, N(10, 3, "UNITY DAY", "#1A1A1A", "#FFCC00")),
        ["France"] = With(Western, N(11, 11, "ARMISTICE DAY", "#1F3A8F", "#E1303B", "WE REMEMBER"), N(5, 8, "VICTORY DAY", "#1F3A8F", "#E1303B"), N(7, 14, "BASTILLE DAY", "#1F3A8F", "#E1303B")),
        ["Monaco"] = With(Western, N(11, 19, "MONACO'S NATIONAL DAY", "#CE1126", "#FFFFFF")),
        ["Italy"] = With(Western, new(On(1, 6), Kings("EPIPHANY") with { Greeting = "BUONA BEFANA" }), N(4, 25, "LIBERATION DAY", "#00753A", "#E1303B"), N(6, 2, "REPUBLIC DAY", "#00753A", "#E1303B")),
        ["Greece"] = With(Mixed, N(10, 28, "OHI DAY", "#0D5EAF", "#FFFFFF"), N(3, 25, "INDEPENDENCE DAY", "#0D5EAF", "#FFFFFF")),
        ["Israel"] = new[] { new Day(Hanukkah, new("HANUKKAH", "HAPPY HANUKKAH", "#12315F", "#8FB8F0", "#E3EEFF", "#1F4E94", "#0A1A33", "", "candle"), 8) },
        ["Lithuania"] = With(Western, N(2, 16, "RESTORATION DAY", "#00663F", "#FDB913"), N(3, 11, "INDEPENDENCE DAY", "#00663F", "#FDB913")),
        ["Latvia"] = With(Western, N(11, 18, "PROCLAMATION DAY", "#9E1B32", "#FFFFFF")),
        ["Estonia"] = With(Western, N(2, 24, "INDEPENDENCE DAY", "#0059A8", "#FFFFFF")),
        ["Poland"] = With(Western, N(11, 11, "INDEPENDENCE DAY", "#C8143C", "#FFFFFF"), N(5, 3, "CONSTITUTION DAY", "#C8143C", "#FFFFFF")),
        ["Czechia"] = With(Western, N(10, 28, "INDEPENDENCE DAY", "#11457E", "#E1303B"), N(11, 17, "FREEDOM DAY", "#11457E", "#E1303B")),
        ["Belgium"] = With(Western, N(7, 21, "NATIONAL DAY", "#1A1A1A", "#FDDA24")),
        // King's Day moves to the Saturday when the 27th is a Sunday.
        ["Netherlands"] = With(Western, new Day(y => new DateOnly(y, 4, 27) is { DayOfWeek: DayOfWeek.Sunday } s ? s.AddDays(-1) : new DateOnly(y, 4, 27), Nation("KING'S DAY", "#B84A00", "#FFFFFF"))),
        ["Serbia"] = With(Orthodox, N(2, 15, "STATEHOOD DAY", "#0C4076", "#E1303B")),
        ["Montenegro"] = With(Orthodox, N(5, 21, "INDEPENDENCE DAY", "#B8232F", "#E3B341")),
        ["North Macedonia"] = Orthodox,
        ["Croatia"] = With(Western, N(5, 30, "STATEHOOD DAY", "#171796", "#E1303B")),
        ["Slovenia"] = With(Western, N(12, 26, "INDEPENDENCE DAY", "#005DA4", "#E1303B"), N(2, 8, "PREŠEREN DAY", "#005DA4", "#E1303B")),
        ["Austria"] = With(Western, N(10, 26, "NATIONAL DAY", "#B8232F", "#FFFFFF")),
        ["Romania"] = With(Mixed, N(12, 1, "NATIONAL DAY", "#002B7F", "#FCD116")),
        ["United Arab Emirates"] = With(Secular, N(12, 2, "NATIONAL DAY", "#00632B", "#FFFFFF")),
        ["Russia"] = Orthodox,
        ["Belarus"] = Orthodox,
        ["Kazakhstan"] = With(Secular, N(10, 25, "REPUBLIC DAY", "#00778B", "#FEC50C"), N(3, 22, "NAURYZ", "#00778B", "#FEC50C", "HAPPY NAURYZ")),
        ["Argentina"] = With(Western, N(5, 25, "MAY REVOLUTION DAY", "#2F6FA8", "#FFFFFF"), N(7, 9, "INDEPENDENCE DAY", "#2F6FA8", "#FFFFFF")),
        ["Brazil"] = With(Western, N(11, 15, "REPUBLIC DAY", "#00762F", "#FFDF00"), new Day(y => Easter(y).AddDays(-47), Nation("CARNIVAL", "#6A1B8A", "#FFDF00", "HAPPY CARNIVAL", "star"))),
        ["Puerto Rico"] = With(Western, new(On(1, 6), Kings("THREE KINGS DAY")), new(Nth(4, DayOfWeek.Thursday, 11), Thanksgiving()), N(7, 25, "CONSTITUTION DAY", "#0050A0", "#E1303B")),
        ["Mexico"] = With(Western, N(11, 2, "DAY OF THE DEAD", "#5B2A86", "#F28C28"), new Day(Nth(1, DayOfWeek.Monday, 2), Nation("CONSTITUTION DAY", "#006341", "#E1303B")),
            new Day(Nth(3, DayOfWeek.Monday, 11), Nation("REVOLUTION DAY", "#006341", "#E1303B")), N(9, 16, "INDEPENDENCE DAY", "#006341", "#E1303B")),
        ["Japan"] = With(new[] { XmasDay, Eve, Year }, N(11, 3, "CULTURE DAY", "#B0132F", "#FFFFFF"), new Day(Nth(2, DayOfWeek.Monday, 1), Nation("COMING OF AGE DAY", "#B0132F", "#FFFFFF")), N(2, 11, "FOUNDATION DAY", "#B0132F", "#FFFFFF")),
        ["Korea"] = With(new[] { XmasDay, Eve, Year }, new Day(Lunar(new KoreanLunisolarCalendar()), Lantern("SEOLLAL")), N(3, 1, "INDEPENDENCE MOVEMENT DAY", "#0F3D87", "#E1303B"), N(5, 5, "CHILDREN'S DAY", "#0F3D87", "#E1303B")),
        ["China"] = With(Secular, new Day(Lunar(new ChineseLunisolarCalendar()), Lantern("LUNAR NEW YEAR")), N(10, 1, "NATIONAL DAY", "#C8102E", "#FFDE00")),
        ["Philippines"] = With(Western, N(11, 30, "BONIFACIO DAY", "#0038A8", "#FCD116"), N(12, 30, "RIZAL DAY", "#0038A8", "#FCD116"), N(6, 12, "INDEPENDENCE DAY", "#0038A8", "#FCD116")),
        ["Australia"] = With(Western, N(1, 26, "AUSTRALIA DAY", "#00573F", "#FFCD00"), N(4, 25, "ANZAC DAY", "#3A2A1A", "#C23B44", "LEST WE FORGET")),
        ["New Zealand"] = With(Western, N(2, 6, "WAITANGI DAY", "#1A1A1A", "#FFFFFF"), N(4, 25, "ANZAC DAY", "#3A2A1A", "#C23B44", "LEST WE FORGET")),
        ["Senegal"] = With(Secular, N(4, 4, "INDEPENDENCE DAY", "#00753A", "#FDEF42")),
        ["Nigeria"] = With(Western, N(10, 1, "INDEPENDENCE DAY", "#00753A", "#FFFFFF")),
        ["Tunisia"] = With(Secular, N(3, 20, "INDEPENDENCE DAY", "#C8102E", "#FFFFFF")),
        ["Morocco"] = With(Secular, N(11, 18, "INDEPENDENCE DAY", "#A8202E", "#3FA66B")),
        ["Angola"] = With(Western, N(11, 11, "INDEPENDENCE DAY", "#B8132A", "#FFCB00")),
        ["Cameroon"] = With(Western, N(5, 20, "NATIONAL DAY", "#00704F", "#FCD116")),
        ["South Africa"] = With(Western, N(4, 27, "FREEDOM DAY", "#00704A", "#FFB612")),
        ["Ivory Coast"] = With(Western, N(8, 7, "INDEPENDENCE DAY", "#B85600", "#FFFFFF")),
        ["Rwanda"] = With(Western, N(2, 1, "HEROES' DAY", "#00698C", "#FAD201")),
        ["Egypt"] = Secular, ["Mali"] = Secular,
        ["Bosnia and Herzegovina"] = Secular,   // three communities, three calendars: only the shared days
    };

    /// <summary>The countries with days of their own in the table.</summary>
    public static IReadOnlyCollection<string> Countries => ByCountry.Keys;

    /// <summary>The holiday a country keeps on a day, or null. A country not in the table keeps Christmas and New Year.</summary>
    public static HolidayLook? On(DateOnly d, string country) =>
        (ByCountry.GetValueOrDefault(country) ?? Western).FirstOrDefault(x => x.When(d.Year) is { } w && d >= w && d < w.AddDays(x.Length)
            || x.Length > 1 && x.When(d.Year - 1) is { } before && d >= before && d < before.AddDays(x.Length))?.Look;
}
