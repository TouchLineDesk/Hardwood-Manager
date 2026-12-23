using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Core.College;

/// <summary>
/// Run 523 (broadcast package item 6, Danny's canvas board "Final Four and the champion", `danny-broadcast-graphics-dec22`):
/// the last weekend of March Madness as three HSN boards. <b>Four left</b>: the four regional champions as cards in their own
/// colours, each with its road there (every tournament game it won, First Four included) and, once the semi-finals are in,
/// how its semi-final went. <b>For it all</b>: the title game's two sides, each half in its colours, with how it got there.
/// <b>Champions</b>: the champion's name over its colour, the final score, which title this is for the program (real banners
/// plus this career's) and the Most Outstanding Player (<see cref="CollegeAwards.OutstandingOf"/>, the same man as the Awards
/// card). Everything is read from the season's games; nothing is saved and nothing random is drawn.
/// </summary>
public sealed record FinalFourShow(int Year, string Host, IReadOnlyList<FinalFourShow.Card> Four, FinalFourShow.Side? Left,
                                   FinalFourShow.Side? Right, FinalFourShow.Crown? Champion, string TitleDay)
{
    /// <summary>A game on a team's road: the round, who they beat (school name), and the score from their side.</summary>
    public sealed record Leg(int Round, int Opponent, int OpponentSeed, string Score);

    /// <summary>A Final Four team. <see cref="Semi"/> is "" before its semi-final, else "WON 78-70" / "LOST 70-78".</summary>
    public sealed record Card(int Region, int Team, int Seed, int Wins, int Losses, string Back, string Ink, IReadOnlyList<Leg> Road,
                              string Semi, bool Out, bool Mine, bool FirstFour);

    /// <summary>A side of the title game: its region, seed, record going in, colour, and one line on how it got there.</summary>
    public sealed record Side(int Region, int Team, int Seed, int Wins, int Losses, string Back, string Ink, string Line, bool Mine);

    /// <summary>The champion: its colour and confetti colours, the final's score from the champion's side, the program's title
    /// count (this one included) and the Most Outstanding Player's line ("" if the final had no star recorded).</summary>
    public sealed record Crown(int Team, int RunnerUp, string Back, string Ink, IReadOnlyList<string> Confetti, int Pts, int OppPts,
                               int Overtimes, int Titles, string Outstanding, bool Mine)
    {
        public string Score(Func<int, string> school) =>
            $"{school(Team)} {Pts}, {school(RunnerUp)} {OppPts}" + (Overtimes == 1 ? " (OT)" : Overtimes > 1 ? $" ({Overtimes}OT)" : "");
        /// <summary>"First title", "Sixth title", "13th title".</summary>
        public string TitleLine => Titles <= 0 ? "" : $"{Nth(Titles)} title";
    }

    public bool HasFour => Four.Count == 4;
    public bool HasTitleGame => Left != null && Right != null;
    public bool HasChampion => Champion != null;

    /// <summary>The board a viewer should land on: the champions once crowned, the title game once it is set, else the four.</summary>
    public int Latest => HasChampion ? 2 : HasTitleGame ? 1 : 0;

    private static readonly string[] Words = { "", "First", "Second", "Third", "Fourth", "Fifth", "Sixth", "Seventh", "Eighth", "Ninth", "Tenth", "Eleventh", "Twelfth" };
    public static string Nth(int n) => n < Words.Length ? Words[n] : GameCalls.Ordinal(n);

    /// <summary>A program's colour deep enough for white type (4.5:1), and the ink to use on it.</summary>
    public static (string Back, string Ink) Colours(Team? t)
    {
        string back = BroadcastPackage.Deep(BroadcastPackage.Clean(t?.PrimaryColor ?? ""), 4.5);
        return (back, "#FFFFFF");
    }

    /// <summary>A program's wins and losses in games played before <paramref name="before"/>.</summary>
    public static (int W, int L) RecordBefore(CollegeSeason s, int id, DateOnly before)
    {
        int w = 0, l = 0;
        foreach (var g in s.Games)
            if (g.Played && g.Date < before && (g.HomeId == id || g.AwayId == id)) { if (g.WinnerId == id) w++; else l++; }
        return (w, l);
    }

    private static int Opp(CollegeGame g, int id) => g.HomeId == id ? g.AwayId : g.HomeId;
    private static (int Ours, int Theirs) Pts(CollegeGame g, int id) => g.HomeId == id ? (g.HomePts!.Value, g.AwayPts!.Value) : (g.AwayPts!.Value, g.HomePts!.Value);

    /// <summary>The weekend as far as it has gone. Empty <see cref="Four"/> until all four regional finals are played.</summary>
    public static FinalFourShow Build(CollegeWorld c, int? mine = null)
    {
        var s = c.Season;
        int year = s.Year + 1;
        string host = MadnessBracket.FinalFourHost(year);
        var dates = s.RoundDates.TryGetValue(CollegeWorld.Madness, out var d) ? d : new List<DateOnly>();
        string day = dates.Count >= 7 ? dates[6].ToString("dddd", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant() : "";
        var empty = new FinalFourShow(year, host, Array.Empty<Card>(), null, null, null, day);
        if (!s.Selected) return empty;
        var games = s.Games.Where(g => g.Event == CollegeWorld.Madness).ToList();
        var e8 = games.Where(g => g.Round == 4 && g.Played).ToList();
        if (e8.Count != 4) return empty;
        int Seed(int id) => s.Seeds.GetValueOrDefault(id);
        var semis = games.Where(g => g.Round == 5).ToList();
        var final = games.FirstOrDefault(g => g.Round == 6);

        var four = new List<Card>();
        for (int region = 0; region < 4; region++)
        {
            var rf = e8.FirstOrDefault(g => g.Slot == region);
            if (rf?.WinnerId is not { } w) return empty;
            var road = games.Where(g => g.Played && g.Round <= 4 && g.WinnerId == w).OrderBy(g => g.Round)
                .Select(g => { var (a, b) = Pts(g, w); return new Leg(g.Round, Opp(g, w), Seed(Opp(g, w)), $"{a}-{b}"); }).ToList();
            var semi = semis.FirstOrDefault(g => g.HomeId == w || g.AwayId == w);
            string semiText = "";
            bool outNow = false;
            if (semi is { Played: true })
            {
                var (a, b) = Pts(semi, w);
                string ot = semi.Overtimes == 1 ? " (OT)" : semi.Overtimes > 1 ? $" ({semi.Overtimes}OT)" : "";
                outNow = semi.WinnerId != w;
                semiText = (outNow ? $"LOST {a}-{b}" : $"WON {a}-{b}") + ot;
            }
            // The record they took to the Final Four: every game before the semi-finals' day (the regional final included).
            var (rw, rl) = RecordBefore(s, w, semi?.Date ?? rf.Date.AddDays(1));
            var (back, ink) = Colours(c.Program(w));
            four.Add(new Card(region, w, Seed(w), rw, rl, back, ink, road, semiText, outNow, mine == w, road.Any(l => l.Round == 0)));
        }

        Side? left = null, right = null;
        if (final != null && semis.Count == 2 && semis.All(g => g.Played))
        {
            Side Make(int id)
            {
                int region = c.RegionOf(id);
                var won = games.Where(g => g.Played && g.Round <= 5 && g.WinnerId == id).ToList();
                double margin = won.Count == 0 ? 0 : won.Average(g => { var (a, b) = Pts(g, id); return (double)(a - b); });
                bool firstFour = won.Any(g => g.Round == 0);
                string line = firstFour && day.Length > 0
                    ? $"from the First Four to {char.ToUpperInvariant(day[0])}{day[1..].ToLowerInvariant()} night"
                    : $"won {won.Count} games by {margin.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} a game";
                var (w, l) = RecordBefore(s, id, final.Date);
                var (back, ink) = Colours(c.Program(id));
                return new Side(region, id, Seed(id), w, l, back, ink, line, mine == id);
            }
            // The left half is the first semi-final's winner (the East v West side of the bracket), as the bracket draws it.
            var a = semis.OrderBy(g => g.Slot).ToList();
            left = Make(a[0].WinnerId!.Value);
            right = Make(a[1].WinnerId!.Value);
        }

        Crown? crown = null;
        if (s.ChampionId is { } champ && final is { Played: true })
        {
            var t = c.Program(champ);
            var (back, ink) = Colours(t);
            string second = BroadcastPackage.Clean(t?.SecondaryColor ?? "");
            var confetti = new[] { "#F2C94C", "#FFFFFF", second, BroadcastPackage.Mix(BroadcastPackage.Clean(t?.PrimaryColor ?? ""), "#FFFFFF", 0.45) };
            var (p, q) = Pts(final, champ);
            int titles = t == null ? 1 : Math.Max(1, c.PastOf(t).Titles);
            string mop = CollegeAwards.OutstandingOf(s) is { } o ? StarLine(o.Star) : "";
            crown = new Crown(champ, Opp(final, champ), back, ink, confetti, p, q, final.Overtimes, titles, mop, mine == champ);
        }
        return new FinalFourShow(year, host, four, left, right, crown, day);
    }

    /// <summary>"Isaiah Reed, 24 pts, 11 reb": the canvas's Most Outstanding Player line (rebounds and assists from 5 up).</summary>
    public static string StarLine(GameStar g) => $"{g.Name}, {g.Pts} pts" + (g.Reb >= 5 ? $", {g.Reb} reb" : "") + (g.Ast >= 5 ? $", {g.Ast} ast" : "");

    /// <summary>"Indianapolis": the host city without its state, for the kicker.</summary>
    public string HostCity => Host.Split(',')[0].Trim();
}
