using Hardwood.Core.College;
using Hardwood.Core.Graphics;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;

namespace Hardwood.Core.Presentation;

/// <summary>
/// Visual run V2 (`claude/danny-pixel-match-view-dec25.md`, PV2): who is in the building tonight and what they hold up, for the pixel view. All of it reads the save: how many came from the other town and why, what the
/// students' signs say, what the board along the far side shows. Nothing here changes the game, draws a random number or is saved.
/// </summary>
public sealed partial record ArenaNight
{
    /// <summary>The visitors' share of the seats, 0.01 to 0.46 (a neutral floor is close to half and half).</summary>
    public double AwayShare { get; init; } = 0.03;
    /// <summary>Why it is that many, for a tooltip or a test ("across town", "a long way from home").</summary>
    public string AwayWhy { get; init; } = "";
    /// <summary>A neutral floor: both sides bring their own.</summary>
    public bool Split { get; init; }
    public string HomeColour { get; init; } = "#1D3FA3";
    public string HomeTrim { get; init; } = "#F4F1EA";
    public string AwayColour { get; init; } = "#F2F4F8";
    public string AwayTrim { get; init; } = "#24202E";
    public string HomeCode { get; init; } = "";
    public string AwayCode { get; init; } = "";
    /// <summary>Visual run V5: each side's emblem (<see cref="ClubIdentity.ArtOf"/>); "" for a national side, whose flag bears its letters.</summary>
    public string HomeArt { get; init; } = "";
    public string AwayArt { get; init; } = "";
    /// <summary>A college game: students behind the visitors' basket, a band behind the other.</summary>
    public bool Students { get; init; }
    public bool Rivalry { get; init; }
    /// <summary>Visual run V5: what sort of night it is (a final, the playoffs, a white-out, the holidays), from the fixture.</summary>
    public NightTheme Theme { get; init; } = NightTheme.Plain;
    /// <summary>Visual run V5: the club a panel of the board is about, for its emblem beside the words.</summary>
    public IReadOnlyDictionary<string, Team> BoardClubs { get; init; } = new Dictionary<string, Team>();
    /// <summary>What the home end holds up, best first; "|" starts a second line. True of tonight, and about the other team, never about a person on it.</summary>
    public IReadOnlyList<string> Signs { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> AwaySigns { get; init; } = Array.Empty<string>();
    /// <summary>The panels of the one board, behind the far sideline.</summary>
    public IReadOnlyList<string> Board { get; init; } = Array.Empty<string>();
    /// <summary>The home club's costume (null: a national side has none), and the visitors' on a neutral college floor.</summary>
    public MascotKind? Mascot { get; init; }
    public MascotKind? AwayMascot { get; init; }
    /// <summary>Writers at the press table, 3 to 10: a big house has more.</summary>
    public int Press { get; init; } = 6;
    /// <summary>Who coaches each side, for one steady look each.</summary>
    public string HomeCoach { get; init; } = "";
    public string AwayCoach { get; init; } = "";
    /// <summary>Visual run V7: the look you chose, on the side you coach.</summary>
    public Jobs.CoachLook? HomeCoachLook { get; init; }
    public Jobs.CoachLook? AwayCoachLook { get; init; }

    public const int SignLine = 11, SignsMost = 9;
    /// <summary>The most characters a panel of the board holds.</summary>
    public const int PanelChars = 23;

    /// <summary>One played or coming game of a club: what the signs and the board read. <see cref="League"/>: it counts in the club's own table.</summary>
    private readonly record struct Line(DateOnly On, Team? Opp, bool Home, bool Neutral, int? Us, int? Them, bool League, int Index = -1) { public bool Won => Us > Them; }

    /// <summary>Every game of a club's season, in any competition, whoever coaches it (<see cref="GameSession.MyGames"/> is for your own): the league, the playoffs, the cups.</summary>
    private static List<Line> GamesOf(GameSession s, Team t)
    {
        var all = new List<Line>();
        if (s.World.College is { } cw && cw.Programs.Contains(t))
            foreach (var g in cw.GamesOf(t.Id)) { bool home = g.HomeId == t.Id; all.Add(new(g.Date, cw.Program(home ? g.AwayId : g.HomeId), home, g.IsNeutral(), home ? g.HomePts : g.AwayPts, home ? g.AwayPts : g.HomePts, true)); }
        else
        {
            if (s.League.Teams.Contains(t))
            {
                foreach (var g in s.Schedule.Where(g => g.Home == t || g.Away == t))
                {
                    bool home = g.Home == t; int? us = null, them = null;
                    if (s.Results.TryGetValue(g.Index, out var r)) (us, them) = home ? (r.Home.Points, r.Away.Points) : (r.Away.Points, r.Home.Points);
                    all.Add(new(g.Date, home ? g.Away : g.Home, home, false, us, them, true, g.Index));
                }
                foreach (var r in s.PlayoffSeries.Where(x => x.Higher == t || x.Lower == t).SelectMany(x => x.Games))
                    if (r.Date is { } on) { bool home = r.Home.Team == t; all.Add(new(on, home ? r.Away.Team : r.Home.Team, home, false, home ? r.Home.Points : r.Away.Points, home ? r.Away.Points : r.Home.Points, false)); }
                foreach (var x in s.League.Cup.Current?.Ties.Where(x => x.HomeId == t.Id || x.AwayId == t.Id) ?? Enumerable.Empty<CupTie>())
                    { bool home = x.HomeId == t.Id; all.Add(new(x.Date, s.FindTeam(home ? x.AwayId : x.HomeId), home, x.Neutral, home ? x.HomePoints : x.AwayPoints, home ? x.AwayPoints : x.HomePoints, false)); }
            }
            foreach (var (comp, f) in s.World.FixturesOf(t.Id))
                { bool home = f.HomeId == t.Id; all.Add(new(f.Date, s.World.FixtureTeam(home ? f.AwayId : f.HomeId), home, World.FinalFourHost.IsRound(comp.Profile, f.Stage), home ? f.HomePts : f.AwayPts, home ? f.AwayPts : f.HomePts, comp.Profile.Kind == World.CompetitionKind.Domestic && f.Stage == World.CompetitionSeason.RegularSeason, f.Index)); }
            foreach (var x in s.NationalCupNow?.Ties.Where(x => x.Has(t.Id) && x.Date != default) ?? Enumerable.Empty<NationalCupTie>())
                { bool home = x.HomeId == t.Id; all.Add(new(x.Date, s.FindTeam(x.Other(t.Id)), home, false, home ? x.HomePoints : x.AwayPoints, home ? x.AwayPoints : x.HomePoints, false)); }
        }
        return all.OrderBy(g => g.On).ThenBy(g => g.Opp?.Id ?? 0).ToList();
    }

    /// <summary>The US state a college or an American club plays in; null abroad (Athens is not in Georgia, nor the NBA's Washington in the state).</summary>
    public static string? StateOf(GameSession s, Team t) => s.IsCollegeProgram(t) ? RealColleges.StateOf(t.City) : s.PyramidLevelOf(t) > 0 ? Derbies.State(t) : null;

    /// <summary>The states' middles, near enough to tell a short trip from a long one.</summary>
    private static readonly Dictionary<string, (double Lat, double Lon)> Middle = ("AL 32.8 -86.8|AK 61.4 -150|AZ 33.4 -112|AR 34.8 -92.3|CA 36.5 -119.8|CO 39.5 -105|CT 41.6 -72.7|DC 38.9 -77|DE 39.2 -75.5|FL 28.3 -81.7|GA 33 -83.6|HI 21.3 -157.9|ID 43.8 -115.5|IL 40.6 -88.8|IN 39.9 -86.2|" +
        "IA 41.9 -93.4|KS 38.6 -96.5|KY 37.8 -85|LA 30.7 -91.4|ME 44.5 -69.5|MD 39.1 -76.7|MA 42.3 -71.6|MI 42.9 -84.6|MN 45 -93.6|MS 32.7 -89.6|MO 38.6 -92.4|MT 46.4 -111.5|NE 41.1 -97|NV 37.5 -116|NH 43.2 -71.5|NJ 40.3 -74.5|NM 34.8 -106.4|NY 41.8 -74.8|" +
        "NC 35.7 -79.4|ND 47 -98.5|OH 40.2 -82.9|OK 35.6 -97.2|OR 44.6 -122.7|PA 40.4 -76.8|RI 41.7 -71.5|SC 34 -81|SD 43.9 -97.6|TN 35.8 -86.6|TX 31.2 -97.5|UT 40.7 -111.9|VT 44.3 -72.8|VA 37.5 -77.8|WA 47.5 -121.6|WV 38.7 -80.8|WI 43.3 -89|WY 42 -105.8")
        .Split('|').Select(x => x.Split(' ')).ToDictionary(x => x[0], x => (double.Parse(x[1], System.Globalization.CultureInfo.InvariantCulture), double.Parse(x[2], System.Globalization.CultureInfo.InvariantCulture)));

    /// <summary>Miles between two US states' middles; null where the game doesn't know. 0: one state.</summary>
    public static double? Miles(string? A, string? B)
    {
        if (A == null || B == null || !Middle.TryGetValue(A, out var p) || !Middle.TryGetValue(B, out var q)) return null;
        if (A == B) return 0;
        double dy = (p.Lat - q.Lat) * 69, dx = (p.Lon - q.Lon) * 69 * Math.Cos((p.Lat + q.Lat) / 2 * Math.PI / 180);
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>
    /// The visitors' share of the seats: a few for any club, more for a big one, for a short trip, for a rival, for a side on a run and for a cup or playoff night; fewer from far away. A neutral floor splits by the size
    /// of the two clubs, never far from even.
    /// </summary>
    /// <param name="size">The visitors' following, 0 to 100; <paramref name="homeSize"/> the home side's.</param>
    /// <param name="won">Visual run V8: the visitors' record, for those who follow a winning side.</param>
    /// <param name="miles">How far they came; null when the game doesn't know (another country's league: a middling trip).</param>
    public static (double Share, string Why) Travel(double size, double homeSize, double? miles, bool sameTown, bool rival, bool bigNight, int winRun, bool neutral, int won = 0, int lost = 0)
    {
        if (neutral) return (Math.Round(Math.Clamp(0.42 + (size - homeSize) / 1000, 0.36, 0.46), 3), "a neutral floor");
        double x = 0.018 + 0.035 * Math.Clamp(size, 0, 100) / 100; string why = "the usual few";
        if (sameTown) { x += 0.08; why = "across town"; }
        else if (miles is { } m) { if (m < 1) { x += 0.05; why = "from the same state"; } else if (m < 260) { x += 0.03; why = "a short trip"; } else if (m > 1300) { x *= 0.45; why = "a long way from home"; } }
        if (rival) { x += 0.03; if (why == "the usual few") why = "a rival"; }
        if (bigNight) x += 0.02;
        double more = Following(won, lost, winRun); x += more; if (more >= 0.018 && why == "the usual few") why = "following a winning side";
        return (Math.Round(Math.Clamp(x, 0.01, 0.18), 3), why);
    }

    /// <summary>Your look, when this is the side you coach tonight (a national game's sides are made for the game, so yours is known by its code).</summary>
    private static Jobs.CoachLook? Mine(GameSession s, Team t) => (s.LiveNational != null ? s.NationalJobState.Code is { } code && t.Abbreviation == code : s.Employed && ReferenceEquals(t, s.HumanTeam)) ? Jobs.CoachLook.Of(s.Coach, s.Today) : null;

    public static ArenaNight For(GameSession s, Team home, Team away, CollegeGame? game, ArenaDress dress)
    {
        var cw = s.World.College; var today = s.Today;
        bool nation = s.LiveNational != null, college = !nation && cw != null && cw.Programs.Contains(home);
        bool neutral = dress.Neutral || nation && s.LiveTournamentTitle != null || !nation && !college && s.LiveCup is { Neutral: true };
        var derby = nation || college ? null : s.DerbyOf(home, away); var feud = college ? cw!.RivalryOf(home.Id, away.Id) : null;
        bool rival = derby != null || feud != null, big = s.LiveSeries != null || s.LiveCup != null || s.LiveNationalCup != null || college && game?.Event != null || !college && !nation && BigAbroad(s, home, away);
        var (ours, theirs) = nation ? (new List<Line>(), new List<Line>()) : (GamesOf(s, home), GamesOf(s, away));
        var (w1, l1, run1) = Form(ours, today); var (w2, l2, run2) = Form(theirs, today);
        double Size(Team t) => college ? cw!.Tradition.TryGetValue(t.Id, out var v) ? v : 50 : t.Money.FanBase;
        var (share, why) = Travel(Size(away), Size(home), nation ? null : Miles(StateOf(s, home), StateOf(s, away)), derby is { SameMetro: true } || !college && !nation && home.City == away.City, rival, big, run2, neutral, w2, l2);
        // The away end has to be told from the home crowd: its own colour, else its second, else white or near-black.
        string h = dress.CrestTeam != null || neutral || nation ? home.PrimaryColor : dress.CrowdColour;
        var theme = NightTheme.For(s, home, away, game, neutral, rival, ours.Select(g => (g.On, g.Opp, g.Home && !g.Neutral, g.League, g.Index)).ToList());
        var costume = college && !neutral && theme is { Kind: NightKind.Regular, Title: "", Hats: 0 } ? CostumeOn(s, home) : StudentNight.None; theme = Dressed(theme, costume);
        var (size, spirit) = college ? Section(Size(home), w1, l1, run1) : (0.6, 0.4);
        var section = college && !neutral ? StudentSection.Of(home) : null;
        string house = theme.Kind switch { NightKind.WhiteOut => "#ECE9E2", NightKind.BlackOut => "#1D1B26", _ => h };
        string a = new[] { away.PrimaryColor, away.SecondaryColor, "#F2F0EA", "#24202E" }.First(c => c is "#24202E" || Apart(c, h) > 105 && Apart(c, house) > 105);
        string aTrim = new[] { away.SecondaryColor, away.PrimaryColor, "#F2F0EA", "#24202E" }.First(c => c is "#24202E" || Apart(c, a) > 90);
        var clubs = new Dictionary<string, Team>(); var board = Panels(s, home, away, dress, ours, college, nation, neutral, theme, clubs);
        return new ArenaNight
        {
            HomeArt = nation ? "" : ClubIdentity.ArtOf(home), AwayArt = nation ? "" : ClubIdentity.ArtOf(away), Theme = theme, BoardClubs = clubs,
            AwayShare = share, AwayWhy = why, Split = neutral, HomeColour = h, HomeTrim = Apart(home.SecondaryColor, h) > 60 ? home.SecondaryColor : "#F2F0EA", AwayColour = a, AwayTrim = aTrim, HomeCode = home.Abbreviation, AwayCode = away.Abbreviation,
            Students = college, Rivalry = rival, Costume = costume, OwnSection = section, AwayName = nation || away.Name.Length == 0 ? away.City : away.Name, StudentSize = size, StudentSpirit = spirit, Banner = feud != null && !neutral ? BannerFor(feud, Short(away, home), run2) : "",
            Upset = college && !neutral && cw!.Rank(home.Id) == null && cw.Rank(away.Id) <= UpsetRank,
            Signs = Fit(theme.Signs.Take(2).Append(SignOf(section)).Concat(PeopleSigns(s, home, away, college, nation, neutral)).Concat(SignsFor(s, home, away, game, college, nation, neutral, derby, feud, (w1, l1, run1), (w2, l2, run2), ours))),
            AwaySigns = AwaySignsFor(away, home, college, nation, neutral, run2, why),
            Board = board,
            Mascot = nation ? null : Mascots.Of(home), AwayMascot = neutral && college ? Mascots.Of(away) : null,
            Press = Math.Clamp(3 + home.ArenaCapacity / 2500 + (big ? 1 : 0), 3, 10), HomeCoach = $"{home.Id}|{home.CoachName}", AwayCoach = $"{away.Id}|{away.CoachName}", HomeCoachLook = Mine(s, home), AwayCoachLook = Mine(s, away), HomeName = nation || home.Name.Length == 0 ? home.City : home.Name, Hall = neutral || nation || !college && AtOneVenue(s, home, away) ? ArenaHall.Plain : ArenaHall.Of(s, home),
        }.WithMoments(s, home, away, game, college, nation, neutral, rival, ours).WithGuests(s, home, away, college, nation).WithFolk(s, home, away, college, nation, run1, Size(home)).WithNations(s, home, away).WithBuilding(s, home, away, game, college, nation);
    }

    /// <summary>A continental night, or a knockout or playoff game of a league outside the NBA.</summary>
    private static bool BigAbroad(GameSession s, Team home, Team away) => s.LiveCompetition?.Kind == World.CompetitionKind.Continental
        || s.World.FixturesOf(home.Id).Any(x => x.fixture.Date == s.Today && (x.fixture.AwayId == away.Id || x.fixture.HomeId == away.Id) && x.comp.Profile.Kind == World.CompetitionKind.Domestic && x.fixture.Stage != World.CompetitionSeason.RegularSeason);

    /// <summary>Wins and losses in its own league, and the run in every competition before today (+4: four wins on end, −3: three defeats).</summary>
    private static (int W, int L, int Run) Form(List<Line> games, DateOnly today)
    {
        var played = games.Where(g => g.On < today && g.Us != null).ToList(); int run = 0;
        for (int i = played.Count - 1; i >= 0; i--) { if (i < played.Count - 1 && played[i].Won != played[^1].Won) break; run += played[i].Won ? 1 : -1; }
        return (played.Count(g => g.League && g.Won), played.Count(g => g.League && !g.Won), run);
    }

    /// <summary>How far apart two colours look, 0 to about 440.</summary>
    private static double Apart(string a, string b)
    {
        int A = Convert.ToInt32(a[1..], 16), B = Convert.ToInt32(b[1..], 16); double D(int at) => (A >> at & 255) - (B >> at & 255);
        return Math.Sqrt(D(16) * D(16) + D(8) * D(8) + D(0) * D(0));
    }

    /// <summary>A name short enough for a sign: the town or school, else its nickname, else its three or four letters.</summary>
    public static string Short(Team t, Team? other = null)
    {
        // Two clubs of one town go by their names, and so does one that is known by its name alone (Panathinaikos).
        string town = t.City.ToUpperInvariant(), name = t.Name.ToUpperInvariant(); bool own = World.RealClubs.FullOf(t.City, t.Name) != null || other != null && Derbies.Metro(other) == Derbies.Metro(t);
        return (own ? new[] { name } : new[] { town, name }).FirstOrDefault(x => x.Length is > 0 and <= SignLine) ?? t.Abbreviation.ToUpperInvariant();
    }

    private static IReadOnlyList<string> Fit(IEnumerable<string?> all) => all.Where(x => x != null && x.Split('|') is { Length: <= 2 } l && l.All(y => y.Length is > 0 and <= SignLine)).Select(x => x!).Distinct().Take(SignsMost).ToList();

    private static IReadOnlyList<string> SignsFor(GameSession s, Team home, Team away, CollegeGame? game, bool college, bool nation, bool neutral, Derby? derby, Rivalry? feud, (int W, int L, int Run) us, (int W, int L, int Run) them, List<Line> ours)
    {
        string they = Short(away, home), we = Short(home, away), nick = home.Name.ToUpperInvariant(); var cw = s.World.College; var x = new List<string?>();
        if (nation) return Fit(new[] { $"GO {we}", we, "DEFENSE", "LOUDER" });
        // The other side's troubles first: only what its results say.
        if (them.Run <= -3) { x.Add($"{-them.Run} LOSSES|IN A ROW"); x.Add($"MAKE IT|{1 - them.Run}"); }
        var met = ours.LastOrDefault(g => g.Opp?.Id == away.Id && g.Us != null && g.On < s.Today);
        if (met.Us != null && met.Won) x.Add($"{met.Us}-{met.Them}|REMEMBER?");
        if (met.Us != null && !met.Won) x.Add("WE OWE|YOU ONE");
        if (them.W + them.L >= 5 && them.L > them.W) x.Add($"{them.W}-{them.L}|REALLY?");
        if (college)
        {
            int? r1 = cw!.Rank(home.Id), r2 = cw.Rank(away.Id);
            if (r2 is { } r) { x.Add("OVER|RATED"); if (r1 == null) x.Add($"NO. {r}?|NOT HERE"); }
            if (r1 is { } n) x.Add($"WE ARE|NO. {n}");
            if (feud != null) { x.Add($"ANYONE|BUT {they}"); x.Add(feud.InState ? "OUR STATE" : "HATE WEEK"); }
            // The star is one of the game's own invented college players.
            if (home.Available(s.Today).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).FirstOrDefault() is { } star) x.Add($"IN {star.LastName.ToUpperInvariant()}|WE TRUST");
        }
        if (derby != null) x.Add(derby.SameMetro ? "OUR CITY" : derby.Abroad ? "OUR HOUSE" : "OUR STATE");
        if (s.LiveSeries is { } se && !college) x.Add(se.WinsNeeded > 1 ? $"GAME {se.GameNumber}|LET'S GO" : NightTheme.GoesHome(se.Round) ? "WIN OR|GO HOME" : null);
        if (us.Run >= 4) x.Add($"{us.Run} WINS|IN A ROW");
        if (college && Miles(StateOf(s, home), StateOf(s, away)) > 900 && !neutral) x.Add("LONG TRIP|HOME");
        x.Add($"BEAT|{they}"); x.Add(college ? "GET LOUD" : $"LET'S GO|{(nick.Length is > 0 and <= SignLine ? nick : we)}"); x.Add(neutral ? $"GO {we}" : college ? "AIRBALL" : "OUR HOUSE"); x.Add("DEFENSE"); x.Add("BRICK");
        return Fit(x.Where(y => college || y != "BRICK"));
    }

    private static IReadOnlyList<string> AwaySignsFor(Team away, Team home, bool college, bool nation, bool neutral, int run, string why)
    {
        string we = Short(away, home); var x = new List<string?>();
        if (run >= 4) x.Add($"{run} WINS|IN A ROW");
        if (why == "a long way from home") x.Add("WE CAME|A LONG WAY");
        if (!neutral && !nation) x.Add($"WE ARE|{we}");
        x.Add($"GO {we}"); x.Add(we); if (away.Name.Length > 0) x.Add(away.Name.ToUpperInvariant());
        return Fit(x);
    }

    // ---- the board
    private static IReadOnlyList<string> Panels(GameSession s, Team home, Team away, ArenaDress dress, List<Line> ours, bool college, bool nation, bool neutral, NightTheme theme, Dictionary<string, Team> clubs)
    {
        var x = new List<string>(); var en = System.Globalization.CultureInfo.InvariantCulture;
        void Add(string p) { p = p.ToUpperInvariant(); if (p.Length is > 0 and <= PanelChars && !x.Contains(p)) x.Add(p); }
        void About(string p, Team t) { Add(p); if (x.Contains(p.ToUpperInvariant())) clubs[p.ToUpperInvariant()] = t; }
        // Visual run V5: a special night's name and the series' score come first.
        if (theme.Title.Length > 0) { Add(new[] { theme.Title, theme.Short }.FirstOrDefault(x => x.Length is > 0 and <= PanelChars) ?? theme.Floor); }
        Add(theme.Score);
        if (!neutral && !nation && CrowdOf(s, home, away) is { Crowd: { } } c) Add(new ArenaNight { Attendance = c.Crowd, SoldOut = c.Full }.CrowdLine);   // visual run V18
        // The night's own names, then the club's calendar and the town's businesses in turn.
        var night = dress.Boards.Where(b => b.Length >= 5).Append($"{home.Abbreviation} V {away.Abbreviation}").ToList();
        if (!nation && !neutral)
        {
            string? state = StateOf(s, home);
            var shops = TownBoard.Shops(home, state, state != null ? "" : TownBoard.CountryOf(home), college);
            Add(night[0]); Add(shops[0]);
            if (ours.FirstOrDefault(g => g.On > s.Today && g.Home && !g.Neutral && g.Us == null) is { Opp: { } next } n) About($"NEXT HOME: {next.Abbreviation} {n.On.ToString("MMM d", en)}", next);
            foreach (var b in night.Skip(1)) Add(b);
            Add(shops[1]);
            if (ours.LastOrDefault(g => g.On < s.Today && g.Us != null) is { Opp: { } last } r) About($"LAST: {home.Abbreviation} {r.Us}, {last.Abbreviation} {r.Them}", last);
            foreach (var shop in shops.Skip(2)) Add(shop);
            About($"GO {(home.Name.Length > 0 ? home.Name : home.City)}", home); Add("MAKE SOME NOISE");
        }
        else { foreach (var b in night) Add(b); Add(home.City); Add(away.City); }
        return x;
    }
}
