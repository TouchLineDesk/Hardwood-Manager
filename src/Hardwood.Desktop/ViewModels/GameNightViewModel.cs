using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>One line of the tale of the tape: the label between the two sides' values, each with a bar (when the value is a
/// number both sides can be measured on) and the better side's value in gold.</summary>
public sealed record TapeLine(string Label, string Home, string Away, double HomeBar, double AwayBar, IBrush HomeInk, IBrush AwayInk)
{
    /// <summary>The bars' full width on the board's 1600 × 900 stage.</summary>
    public const double BarMax = 170;
    public bool HasBars => HomeBar >= 0 && AwayBar >= 0;
    public double HomeWidth => Math.Max(6, BarMax * Math.Max(0, HomeBar));
    public double AwayWidth => Math.Max(6, BarMax * Math.Max(0, AwayBar));
}

/// <summary>One starter's card: position, the shirt number as the hero, the name, his season line and a short bio. No face
/// (Danny's board: "number as the hero, no faces").</summary>
public sealed record StarterCard(Player Player, string Position, string Number, string First, string Last, string Line, string Bio)
{
    /// <summary>His side's card, ink and accent colours.</summary>
    public IBrush Card { get; init; } = Brushes.Gray;
    public IBrush Ink { get; init; } = Brushes.White;
    public IBrush Accent { get; init; } = Brushes.White;
}

/// <summary>One side of the night: its name, colours and crest.</summary>
public sealed record NightSide(Team Team, string Name, string Kicker, string Sub, IBrush Fill, IBrush Ink, IBrush Accent, IBrush Card)
{
    public string Coach { get; init; } = "";
    public string Key { get; init; } = "";
    public bool HasKey => Key.Length > 0;
    public string KeyTitle => $"KEY FOR {Name}";
    public IReadOnlyList<StarterCard> Five { get; init; } = Array.Empty<StarterCard>();
}

/// <summary>A stat tile on the player of the game's card.</summary>
public sealed record NightStat(string Value, string Label);

/// <summary>A card in the final's right-hand column ("THE DIFFERENCE", "NEXT").</summary>
public sealed record NightNote(string Kicker, string Head, string Sub)
{
    public bool HasSub => Sub.Length > 0;
}

/// <summary>
/// Broadcast package item (3), game night, first half (run 513, `danny-broadcast-graphics-dec22`): the graphics-only boards
/// that open and close a watched game, as drawn on the art-direction canvas. Before the tip: the tale of the tape (both sides
/// in their flat colours, crest medallions, the season numbers side by side with bars, a key player for each) and the two
/// starting fives (the shirt number as the hero, no faces). At the horn: the final score with the player of the game, the
/// stretch that decided it, the other side's best line and what's next. Everything is read from the save and the game; nothing
/// is invented for the screen. No rendered people.
/// </summary>
public sealed partial class GameNightViewModel : ObservableObject
{
    public const int Tape = 0, AwayFive = 1, HomeFive = 2, Final = 3;
    public static readonly IBrush Gold = new SolidColorBrush(Color.Parse("#F2B632"));
    private static readonly IBrush Plain = Brushes.White, Dark = new SolidColorBrush(Color.Parse("#101318"));

    public required NightSide Home { get; init; }
    public required NightSide Away { get; init; }
    public IReadOnlyList<TapeLine> Rows { get; init; } = Array.Empty<TapeLine>();
    /// <summary>The kicker over the tape ("TALE OF THE TAPE · HSN TIP-OFF").</summary>
    public string ShowName { get; init; } = "HSN";

    // The final.
    public bool IsFinal { get; private init; }
    public int HomeScore { get; init; }
    public int AwayScore { get; init; }
    public string FinalWord { get; init; } = "FINAL";
    /// <summary>The loser's score is dimmed.</summary>
    public double HomeScoreOpacity { get; init; } = 1;
    public double AwayScoreOpacity { get; init; } = 1;
    public Player? Potg { get; init; }
    public Team? PotgTeam { get; init; }
    public string PotgName { get; init; } = "";
    public string PotgSub { get; init; } = "";
    public string PotgNumber { get; init; } = "";
    public IBrush PotgFill { get; init; } = Dark;
    public IBrush PotgInk { get; init; } = Plain;
    public IReadOnlyList<NightStat> PotgStats { get; init; } = Array.Empty<NightStat>();
    public IReadOnlyList<NightNote> Notes { get; init; } = Array.Empty<NightNote>();
    public bool HasPotg => Potg != null;

    /// <summary>The beat on screen: the tape, the away five, the home five (pregame), or the final.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(OnTape), nameof(OnFive), nameof(Side), nameof(OnFinal), nameof(CanBack), nameof(CanNext), nameof(NextText), nameof(Step))]
    private int _beat;
    public bool OnTape => Beat == Tape;
    public bool OnFive => Beat is AwayFive or HomeFive;
    public bool OnFinal => Beat == Final;
    /// <summary>The side whose five is on screen.</summary>
    public NightSide Side => Beat == HomeFive ? Home : Away;
    public bool CanBack => !IsFinal && Beat > Tape;
    public bool CanNext => !IsFinal && Beat < HomeFive;
    public string NextText => Beat == Tape ? $"{Away.Team.Abbreviation} starters" : $"{Home.Team.Abbreviation} starters";
    public string Step => IsFinal ? "" : $"{Beat + 1} of 3";
    [RelayCommand] private void Next() { if (CanNext) Beat++; }
    [RelayCommand] private void Back() { if (CanBack) Beat--; }

    // ---- Building ----

    /// <summary>The pregame boards for tonight's game (<paramref name="homeFive"/> and <paramref name="awayFive"/> as the engine
    /// will start them).</summary>
    public static GameNightViewModel Pregame(GameSession s, GameResult r, Team us, IReadOnlyList<Player> homeFive, IReadOnlyList<Player> awayFive,
        IReadOnlyDictionary<Player, int> numbers)
    {
        Team home = r.Home.Team, away = r.Away.Team;
        StudioShow? show = null;
        try { show = s.BuildStudioShow(home, away, s.Today); } catch (Exception) { /* the board stands without the desk's numbers */ }
        var tape = show?.Tape ?? new List<TapeRow>();
        string Rec(bool h) => show == null ? "" : h ? show.HomeRecord : show.AwayRecord;
        string Form(bool h)
        {
            string last = tape.FirstOrDefault(t => t.Label == "Last 10") is { } l ? $"last 10: {(h ? l.Home : l.Away)}" : "";
            string streak = tape.FirstOrDefault(t => t.Label == "Streak") is { } st ? (h ? st.Home : st.Away) : "";
            return string.Join(" · ", new[] { last, StreakWords(streak) }.Where(x => x.Length > 0));
        }
        NightSide Side(Team t, bool h, IReadOnlyList<Player> five)
        {
            var (fill, ink, accent, card) = Colours(t);
            string place = h ? "HOME" : "AWAY";
            if (show?.Neutral == true) place = "NEUTRAL";
            return new NightSide(t, Upper(t), Rec(h) is { Length: > 0 } rec ? $"{place} · {rec}" : place, Form(h), fill, ink, accent, card)
            {
                Coach = t == us ? "Coach: you" : t.CoachName.Length > 0 ? $"Coach: {t.CoachName}" : "",
                Key = KeyFor(s, t, five),
                Five = five.Select(p => Starter(s, t, p, numbers) with { Card = card, Ink = ink, Accent = accent }).ToList(),
            };
        }
        return new GameNightViewModel
        {
            Home = Side(home, true, homeFive), Away = Side(away, false, awayFive),
            Rows = tape.Where(t => t.Label != "Last 10" && t.Label != "Streak").Take(6).Select(Line).ToList(),
            ShowName = show?.ShowName.ToUpperInvariant() ?? "HSN",
            Beat = Tape,
        };
    }

    /// <summary>The final: the score, the player of the game, the stretch that decided it, the other side's best and what's
    /// next for you.</summary>
    public static GameNightViewModel FinalBoard(GameSession s, GameResult r, Team us, IReadOnlyDictionary<Player, int> numbers)
    {
        Team home = r.Home.Team, away = r.Away.Team;
        bool homeWon = r.Home.Points > r.Away.Points;
        NightSide Side(Team t, bool h)
        {
            var (fill, ink, accent, card) = Colours(t);
            bool won = h == homeWon;
            return new NightSide(t, Upper(t), $"{(h ? "HOME" : "AWAY")}{(won ? " · WIN" : "")}", "", fill, ink, accent, card);
        }
        var notes = new List<NightNote>();
        if (Difference(r) is { } diff) notes.Add(diff);
        var potg = PostgameDesk.PlayerOfTheGame(r);
        var other = potg is var (pb, _) ? (pb == r.Home ? r.Away : r.Home) : r.Loser;
        if (other.Lines.Where(l => l.Seconds > 0).OrderByDescending(GameHighlights.GameScore).ThenByDescending(l => l.Points).FirstOrDefault() is { } best)
            notes.Add(new($"BEST FOR {other.Team.Abbreviation}", best.Player.Name, StatWords(best)));
        if (s.MyGames().Where(g => !g.Played && g.Date > s.Today).OrderBy(g => g.Date).FirstOrDefault() is { } next)
            notes.Add(new("NEXT", $"{next.Versus(next.Opponent.Name)}", $"{next.Date:ddd, MMM d}"));
        Player? pp = null; Team? pt = null; string pn = "", psub = "", pnum = ""; IBrush pfill = Dark, pink = Plain;
        var pstats = new List<NightStat>();
        if (potg is var (box, line))
        {
            (pfill, pink, _, _) = Colours(box.Team);
            pp = line.Player; pt = box.Team; pn = line.Player.Name.ToUpperInvariant();
            psub = $"{PositionWord(line.Player.PrimaryPosition)} · {box.Team.FullName}";
            pnum = numbers.TryGetValue(line.Player, out var n) ? n.ToString() : "";
            pstats.Add(new(line.Points.ToString(), "POINTS")); pstats.Add(new(line.Rebounds.ToString(), "REBOUNDS")); pstats.Add(new(line.Assists.ToString(), "ASSISTS"));
            pstats.Add(line.ThreePA >= 3 ? new($"{line.ThreePM}-{line.ThreePA}", "3PT") : new($"{line.FGM}-{line.FGA}", "FG"));
        }
        return new GameNightViewModel
        {
            IsFinal = true, Beat = Final,
            Home = Side(home, true), Away = Side(away, false),
            HomeScore = r.Home.Points, AwayScore = r.Away.Points,
            FinalWord = r.Overtimes switch { 0 => "FINAL", 1 => "FINAL/OT", var k => $"FINAL/{k}OT" },
            HomeScoreOpacity = homeWon ? 1 : 0.55, AwayScoreOpacity = homeWon ? 0.55 : 1,
            Notes = notes,
            Potg = pp, PotgTeam = pt, PotgName = pn, PotgSub = psub, PotgNumber = pnum, PotgFill = pfill, PotgInk = pink, PotgStats = pstats,
        };
    }

    /// <summary>The period the winner won by the most: "A 31-18 third quarter", with the final margin under it.</summary>
    public static NightNote? Difference(GameResult r)
    {
        var w = r.Winner; var l = r.Loser;
        int best = -1, bestMargin = 0;
        for (int i = 0; i < Math.Min(w.PointsByPeriod.Length, l.PointsByPeriod.Length); i++)
        {
            int m = w.PointsByPeriod[i] - l.PointsByPeriod[i];
            if (m > bestMargin) { bestMargin = m; best = i; }
        }
        int margin = w.Points - l.Points;
        string by = $"{w.Team.Name} won it by {margin}";
        if (best < 0) return new("THE DIFFERENCE", "No single period decided it", by);
        return new("THE DIFFERENCE", $"A {w.PointsByPeriod[best]}-{l.PointsByPeriod[best]} {PeriodWords(r, best + 1)} for {w.Team.Abbreviation}", by);
    }

    public static string PeriodWords(GameResult r, int period)
    {
        if (period > r.Periods) return period - r.Periods == 1 ? "overtime" : $"{Ordinal(period - r.Periods)} overtime";
        return $"{Ordinal(period)} {(r.Periods == 2 ? "half" : "quarter")}";
    }

    private static string Ordinal(int n) => n switch { 1 => "first", 2 => "second", 3 => "third", 4 => "fourth", _ => $"{n}th" };

    private static string StatWords(PlayerLine l) => $"{l.Points} pts · {l.Rebounds} reb · {l.Assists} ast";

    private static string StreakWords(string streak) =>
        streak.Length > 1 && int.TryParse(streak[1..], out var n) ? streak[0] switch { 'W' => $"won {n} straight", 'L' => $"lost {n} straight", _ => "" } : "";

    private static string Upper(Team t) => (t.Name.Length > 0 ? t.Name : t.City).ToUpperInvariant();

    /// <summary>The side's flat colours: its primary as the fill, ink that reads on it, its secondary (or gold) as the
    /// accent, and the card a step lighter or darker than the fill.</summary>
    public static (IBrush Fill, IBrush Ink, IBrush Accent, IBrush Card) Colours(Team t)
    {
        var fill = Parse(t.PrimaryColor, "#2A2F3A");
        var second = Parse(t.SecondaryColor, "#F2B632");
        bool light = Luma(fill) > 0.55;
        IBrush ink = light ? Dark : Plain;
        // The accent must read on the fill; otherwise gold (on dark) or the ink.
        IBrush accent = Math.Abs(Luma(second) - Luma(fill)) >= 0.3 ? new SolidColorBrush(second) : light ? Dark : Gold;
        var card = light ? Shade(fill, 0.9) : Luma(fill) < 0.12 ? Lift(fill, 0.12) : Shade(fill, 0.72);
        return (new SolidColorBrush(fill), ink, accent, new SolidColorBrush(card));
    }

    private static Color Parse(string hex, string fallback) { try { return Color.Parse(hex); } catch (Exception) { return Color.Parse(fallback); } }
    private static Color Lift(Color c, double t) => Color.FromRgb((byte)(c.R + (255 - c.R) * t), (byte)(c.G + (255 - c.G) * t), (byte)(c.B + (255 - c.B) * t));
    public static double Luma(Color c) => (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255;
    private static Color Shade(Color c, double k) => Color.FromRgb((byte)Math.Clamp(c.R * k, 0, 255), (byte)Math.Clamp(c.G * k, 0, 255), (byte)Math.Clamp(c.B * k, 0, 255));

    private static TapeLine Line(TapeRow t)
    {
        double? h = Measure(t.Home), a = Measure(t.Away);
        // Bars only where both values are measurable and not below zero (a point differential has no bar).
        double hb = -1, ab = -1;
        if (h is >= 0 && a is >= 0 && Math.Max(h.Value, a.Value) > 0)
        {
            double max = Math.Max(h.Value, a.Value), min = Math.Min(h.Value, a.Value);
            // Review: where lower is better (points allowed, out injured) the better side gets the long bar, as its gold value.
            bool lowerBetter = t.Edge != 0 && Math.Sign(h.Value - a.Value) == -t.Edge;
            if (lowerBetter && min > 0) { hb = min / h.Value; ab = min / a.Value; }
            else if (lowerBetter) { hb = h.Value == 0 ? 1 : 0; ab = a.Value == 0 ? 1 : 0; }
            else { hb = h.Value / max; ab = a.Value / max; }
        }
        return new TapeLine(t.Label.ToUpperInvariant(), t.Home, t.Away, hb, ab, t.Edge > 0 ? Gold : Plain, t.Edge < 0 ? Gold : Plain);
    }

    /// <summary>A tape value as a number: "116.4", "+3.2", or a record "22-9" as its winning share.</summary>
    public static double? Measure(string v)
    {
        v = v.Trim();
        var parts = v.Split('-');
        if (parts.Length == 2 && int.TryParse(parts[0], out var w) && int.TryParse(parts[1], out var l)) return w + l == 0 ? 0 : (double)w / (w + l);
        return double.TryParse(v.TrimStart('+'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var x) ? x : null;
    }

    public static string PositionWord(Position p) => p switch { Position.PG or Position.SG => "GUARD", Position.SF or Position.PF => "FORWARD", _ => "CENTER" };

    private static StarterCard Starter(GameSession s, Team t, Player p, IReadOnlyDictionary<Player, int> numbers)
    {
        var st = SeasonLine(s, p, t);
        string line = st is var (g, pts, reb, ast)
            ? p.PrimaryPosition is Position.PG or Position.SG ? $"{pts:F1} pts · {ast:F1} ast" : $"{pts:F1} pts · {reb:F1} reb"
            : "First game of his season";
        int inches = (int)Math.Round(p.HeightCm / 2.54);
        string bio = (p.HeightCm > 0 ? $"{inches / 12}'{inches % 12}\" · " : "") + $"age {p.Age(s.Today)}";
        return new StarterCard(p, PositionWord(p.PrimaryPosition), numbers.TryGetValue(p, out var n) ? n.ToString() : "", p.FirstName, p.LastName.ToUpperInvariant(), line, bio);
    }

    /// <summary>The man to watch: the starter (or anyone dressed) with the most points a night this season for this club.</summary>
    private static string KeyFor(GameSession s, Team t, IReadOnlyList<Player> five)
    {
        var best = five.Select(p => (p, st: SeasonLine(s, p, t))).Where(x => x.st is { G: >= 3 }).OrderByDescending(x => x.st!.Value.Pts).FirstOrDefault();
        return best.p == null ? "" : $"{best.p.Name}: {best.st!.Value.Pts:F1} points a night";
    }

    /// <summary>A player's season for this club (games and per-game points, rebounds, assists), from whichever league or
    /// competition keeps it; null before his first game.</summary>
    public static (int G, double Pts, double Reb, double Ast)? SeasonLine(GameSession s, Player p, Team t)
    {
        if (s.Stats.TryGetValue(p.Id, out var x) && x.TeamId == t.Id && x.Games > 0) return (x.Games, x.Ppg, x.Rpg, x.Apg);
        int g = 0; double pts = 0, reb = 0, ast = 0;
        var sources = s.InCollege && s.World.College != null ? new[] { s.World.College.Season.Stats } : s.World.Playing.Select(c => c.Season.Stats);
        foreach (var source in sources)
            if (source.TryGetValue(p.Id, out var l) && l.TeamId == t.Id) { g += l.G; pts += l.Pts; reb += l.Reb; ast += l.Ast; }
        return g == 0 ? null : (g, pts / g, reb / g, ast / g);
    }
}
