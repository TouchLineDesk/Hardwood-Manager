using Hardwood.Core.Model;

namespace Hardwood.Core.College;

/// <summary>
/// How the floor of a college game is dressed (B2a, run 140; broadcast-presentation-design.md): the home program's own
/// floor for a campus game, and an event floor for a neutral site (an invitational or showcase, a conference tournament,
/// March Madness and the Final Four). Pure presentation: it reads the game and never draws a random number.
/// </summary>
/// <param name="Paint">The keys, the centre circle and the apron (hex).</param>
/// <param name="Trim">The thin line inside the apron and the lettering's outline (hex).</param>
/// <param name="Lettering">The baseline lettering's colour (hex).</param>
/// <param name="LeftBaseline">Painted along the left baseline (the away side's basket end).</param>
/// <param name="RightBaseline">Painted along the right baseline.</param>
/// <param name="Sideline">Painted along the far sideline's apron, or empty.</param>
/// <param name="CrestTeam">The program whose crest sits at centre court, or null for an event floor (the HSN mark and
/// <see cref="CentreText"/>).</param>
public sealed record ArenaDress(string Paint, string Trim, string Lettering, string LeftBaseline, string RightBaseline,
    string Sideline, Team? CrestTeam, string CentreText, bool Neutral)
{
    /// <summary>The ribbon boards and the crowd wear the home side's colours on campus, and the event's elsewhere.</summary>
    public string CrowdColour { get; init; } = Paint;

    // M4 (run 151, match-engine-2d-design.md §D): the rest of the arena. All of it reads the game; nothing draws a number.
    /// <summary>How full the stands are, 0.35 (a thin house) to 1 (a sell-out).</summary>
    public double Crowd { get; init; } = 0.8;
    /// <summary>The away side's colour for its end of the stands at a big game (an event, the playoffs), or null.</summary>
    public string? AwayCrowdColour { get; init; }
    /// <summary>The panels of the ad and ribbon boards, in turn round the floor (the game's own marks only, no real logos).</summary>
    /// <remarks>Kept as one string so two dresses for the same game compare equal (a record compares lists by reference).</remarks>
    public string BoardLine { get; init; } = "";
    public IReadOnlyList<string> Boards => BoardLine.Length == 0 ? Array.Empty<string>() : BoardLine.Split(" | ");
    private static string Join(params string[] panels) => string.Join(" | ", panels.Where(p => p.Length > 0));
    /// <summary>C1 (run 297): a campus floor's own look (wood, paint, centre mark, arena and court names), or null for the
    /// template floor (the pros, and every event floor).</summary>
    public CourtStyle? Court { get; init; }
    /// <summary>Run 376: a pro club's own floor (its wood, the pattern in it, its lanes, its arena), or null on a campus or event floor.</summary>
    public Graphics.FloorLook? Look { get; init; }
    /// <summary>Run 298 (Danny: "competition specific logos on the court - tourneys, conferences, league logos"): the names
    /// the event's own logo file may have, best first, "|"-separated ("March Madness|NCAA Tournament"); drawn at centre
    /// court and on the event's board panels when the player's logo pack has one. Empty on a home floor.</summary>
    public string EventLogo { get; init; } = "";
    /// <summary>Run 298: the names the competition's mark may have (the home side's conference on a campus floor, the league
    /// or the cup on a pro floor, the NCAA at March Madness), drawn on the floor's wings when the logo pack has one.</summary>
    public string Marks { get; init; } = "";
    /// <summary>The scorer's table's front, e.g. "HSN COLLEGE HOOPS".</summary>
    public string TableText { get; init; } = "HSN LIVE";
    /// <summary>Run 356: the broadcast showing the game (the apron's dressing and the network's bug), or null for the bare floor.</summary>
    public Hardwood.Core.Presentation.BroadcastPackage? Broadcast { get; init; }

    public const string PlayoffTrim = "#F2F4F7", FinalsPaint = "#101318", FinalsTrim = "#D9B44A";

    /// <summary>A pro game: the home club's floor, with the playoffs' and the Finals' dressing, or a continental cup's
    /// event floor. <paramref name="league"/> is the competition's short name ("NABL", "ESP").</summary>
    public static ArenaDress ForPro(Team home, Team away, string league, Hardwood.Core.Season.Series? series = null, string? cup = null)
    {
        double fans = Math.Clamp(home.Money.FanBase, 0, 100);
        double crowd = Math.Round(Math.Clamp(0.5 + fans / 200, 0.5, 1.0), 2);
        string city = home.City.ToUpperInvariant(), name = home.Name.ToUpperInvariant();
        string lettering = Graphics.ClubIdentity.Luma(home.PrimaryColor) > 0.6 ? "#14171C" : "#F4F1EA";   // run 376: names on a yellow apron read in black
        if (cup != null)
        {
            // A continental cup: its own floor, both clubs' fans.
            string c = cup.ToUpperInvariant();
            return new ArenaDress(EventPaint, EventTrim, EventTrim, c, c, $"{city} · {home.Name.ToUpperInvariant()}", home, "", false)
            {
                CrowdColour = home.PrimaryColor, AwayCrowdColour = away.PrimaryColor, Crowd = Math.Max(crowd, 0.85),
                BoardLine = Join(c, $"{home.Abbreviation} v {away.Abbreviation}", "HSN LIVE"), TableText = $"{c} · HSN",
                Marks = $"{cup}|{league}",
            };
        }
        if (series != null)
        {
            bool finals = series.Round == "Finals";
            // H269 (run 263): the third-place tournament isn't the playoffs: "NABL THIRD-PLACE TOURNAMENT · SEMI-FINALS · GAME 2".
            bool third = Hardwood.Core.Season.Postseason.IsThirdPlace(series.Round);
            string label = third ? Hardwood.Core.Season.Postseason.ThirdPlaceName.ToUpperInvariant() : "PLAYOFFS";
            string round = (third && series.Round.Length > "Third-place ".Length ? series.Round["Third-place ".Length..] : series.Round).ToUpperInvariant(),
                number = series.WinsNeeded == 1 ? "" : $"GAME {series.GameNumber}";
            // "NABL FINALS · GAME 4"; "NABL PLAYOFFS · EAST SEMIFINALS · GAME 3".
            string game = finals ? (number.Length > 0 ? number : "THE FINALS") : number.Length > 0 ? $"{round} · {number}" : round;
            return new ArenaDress(home.PrimaryColor, finals ? FinalsTrim : home.SecondaryColor, lettering, city, name,
                $"{league} {(finals ? "FINALS" : label)} · {game}", home, "", false)
            {
                Crowd = 1.0, AwayCrowdColour = away.PrimaryColor, Look = Graphics.ClubIdentity.Floor(home),
                BoardLine = Join(finals ? $"{league} FINALS" : $"{league} {label}", game, home.Abbreviation, "HSN LIVE"),
                TableText = finals ? $"{league} FINALS" : $"{league} {label}",
                Marks = finals ? $"{league} Finals|{league} Playoffs|{league}" : third ? $"{Hardwood.Core.Season.Postseason.ThirdPlaceName}|{league}" : $"{league} Playoffs|{league}",
            };
        }
        return new ArenaDress(home.PrimaryColor, home.SecondaryColor, lettering, city, name, "", home, "", false)
        {
            Crowd = crowd, Look = Graphics.ClubIdentity.Floor(home), BoardLine = Join(home.FullName.ToUpperInvariant(), league, "HSN LIVE"), TableText = $"{league} · HSN LIVE",
            Marks = league,
        };
    }

    /// <summary>K48 (run 250): a cup group night at the home club's arena: its own floor with the cup's gold trim, the cup on
    /// the sideline, the boards and the table, and a fuller house.</summary>
    public static ArenaDress ForCupNight(Team home, Team away, string league, string cup, string group)
    {
        var d = ForPro(home, away, league);
        string c = cup.ToUpperInvariant();
        return d with
        {
            Trim = FinalsTrim, Sideline = $"{c} · {group.ToUpperInvariant()}", Crowd = Math.Max(d.Crowd, 0.9),
            BoardLine = Join(c, $"{home.Abbreviation} v {away.Abbreviation}", group.ToUpperInvariant(), "HSN LIVE"), TableText = $"{c} · HSN",
            Marks = $"{cup}|{league}",
        };
    }

    /// <summary>A college campus game's crowd: a long tradition and a big house fill it; a ranked visitor or a rival adds.</summary>
    public static double CampusCrowd(double tradition, int capacity, bool bigGame)
    {
        double t = Math.Clamp((tradition - 20) / 70, 0, 1), c = Math.Clamp((capacity - 4000) / 14000.0, 0, 1);
        return Math.Round(Math.Clamp(0.45 + 0.35 * t + 0.1 * c + (bigGame ? 0.2 : 0), 0.35, 1.0), 2);
    }

    public const string MadnessPaint = "#123A7A", MadnessTrim = "#E8EEF8";
    public const string FinalFourPaint = "#15171C", FinalFourTrim = "#D9B44A";
    public const string EventPaint = "#22324A", EventTrim = "#C9D1D9";

    public static ArenaDress For(Team home, CollegeGame? game) => For(home, game, null, null);

    /// <summary>March Madness's wing marks: the NCAA's logo, if the player has one.</summary>
    public const string MadnessMarks = "NCAA|NCAA Tournament";

    /// <summary>The conference whose tournament an event is ("ACC tournament", "Big Ten Tournament"), or null.</summary>
    public static ConferenceInfo? ConferenceOfEvent(string ev) =>
        CollegeWorld.Conferences.Where(c => ev.StartsWith(c.Name + " ", StringComparison.OrdinalIgnoreCase) || ev.StartsWith(c.Short + " ", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(c => c.Real).FirstOrDefault();

    /// <summary>An event's logo names, best first: "ACC tournament 2027", "ACC tournament", then the conference's own
    /// "Atlantic Coast Conference Tournament", "ACC Tournament" and its logo.</summary>
    private static string EventNames(string ev, int year)
    {
        var names = new List<string> { $"{ev} {year}", ev };
        if (ConferenceOfEvent(ev) is { } c) names.AddRange(new[] { $"{c.Name} Tournament", $"{c.Short} Tournament", c.Name, c.Short });
        return string.Join("|", names.Distinct(StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>A college game's floor. <paramref name="away"/> dresses the away end at an event; <paramref name="world"/>
    /// fills a campus house by the home program's tradition and arena (with neither, the crowd is a typical 0.8).</summary>
    public static ArenaDress For(Team home, CollegeGame? game, Team? away, CollegeWorld? world)
    {
        // Run 193 review: the NIT's first three rounds are on the better seed's campus, dressed as a home game.
        if (game?.Event is { } ev && game.IsNeutral())
        {
            if (ev == CollegeWorld.Madness)
            {
                if (game.Round >= 5)
                {
                    string city = MadnessBracket.FinalFourHost(game.Date.Year).Split(',')[0];
                    string round = game.Round >= 6 ? "NATIONAL CHAMPIONSHIP" : "NATIONAL SEMIFINAL";
                    return new ArenaDress(FinalFourPaint, FinalFourTrim, FinalFourTrim, "FINAL FOUR", "FINAL FOUR",
                        $"{round} · {city.ToUpperInvariant()} {game.Date.Year}", null, "FINAL FOUR", true)
                    {
                        CrowdColour = "#B8922F", Crowd = 1.0, AwayCrowdColour = away?.PrimaryColor,
                        BoardLine = Join("FINAL FOUR", $"{city.ToUpperInvariant()} {game.Date.Year}", round, "HSN COLLEGE HOOPS"), TableText = $"FINAL FOUR · {city.ToUpperInvariant()}",
                        EventLogo = $"Final Four {game.Date.Year}|Final Four|{CollegeWorld.Madness}", Marks = MadnessMarks,
                    };
                }
                string mround = CollegeWorld.RoundName(game.Round).ToUpperInvariant();
                return new ArenaDress(MadnessPaint, MadnessTrim, MadnessTrim, "MARCH MADNESS", "MARCH MADNESS",
                    mround, null, "MARCH MADNESS", true)
                {
                    CrowdColour = "#2F5DA8", Crowd = Math.Min(1.0, 0.78 + 0.04 * game.Round), AwayCrowdColour = away?.PrimaryColor,
                    BoardLine = Join("MARCH MADNESS", mround, "HSN COLLEGE HOOPS"), TableText = "MARCH MADNESS",
                    EventLogo = $"{CollegeWorld.Madness} {game.Date.Year}|{CollegeWorld.Madness}|NCAA Tournament", Marks = MadnessMarks,
                };
            }
            string name = ev.ToUpperInvariant();
            bool confT = game.Stage == "Conference tournament";
            return new ArenaDress(EventPaint, EventTrim, EventTrim, name, name, game.Date.Year.ToString(), null, name, true)
            {
                CrowdColour = "#3F5A80", Crowd = confT ? 0.85 : 0.7, AwayCrowdColour = away?.PrimaryColor,
                BoardLine = Join(name, game.Date.Year.ToString(), "HSN COLLEGE HOOPS"), TableText = name,
                EventLogo = EventNames(ev, game.Date.Year), Marks = ConferenceOfEvent(ev) is { } ce ? $"{ce.Name}|{ce.Short}" : "",
            };
        }
        // A campus floor: the program's colours, its school name on one baseline and its nickname on the other.
        double crowd = 0.8;
        if (world != null)
        {
            double tradition = world.Tradition.TryGetValue(home.Id, out var tr) ? tr : world.Prestige.GetValueOrDefault(home.Id, 40);
            bool big = away != null && (world.RivalryOf(home.Id, away.Id) != null || world.Rank(away.Id) is <= 25);
            crowd = CampusCrowd(tradition, home.ArenaCapacity, big);
        }
        string school = home.City.ToUpperInvariant();
        // C1 (run 297): the school's own floor (its record, or one made from its colours), whose baselines are the floor's.
        var court = CourtRecords.For(home);
        return new ArenaDress(home.PrimaryColor, home.SecondaryColor, "#F4F1EA", court.LeftBaseline, court.RightBaseline,
            court.Sideline, home, "", false)
        {
            Crowd = crowd, Court = court,
            Marks = world != null && world.ConferenceOf.TryGetValue(home.Id, out var ck) && CollegeWorld.Conferences.FirstOrDefault(c => c.Key == ck) is { } hc
                ? $"{hc.Name}|{hc.Short}" : "", BoardLine = Join($"{school} {home.Name.ToUpperInvariant()}", "HSN COLLEGE HOOPS", home.Abbreviation),
            TableText = $"{school} · HSN COLLEGE HOOPS",
        };
    }
}
