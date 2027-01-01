using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Core.World;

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
    /// <summary>K97 (run 546): a city said in place of a shared nickname can be long: the name's size where it has one line.</summary>
    private double Sized(double size) => Name.Length <= 13 ? size : Math.Max(size * 0.5, size * 13 / Name.Length);
    public double FinalSize => Sized(50);
    public double HalfSize => Sized(42);
    public double FiveSize => Sized(74);
    public string Coach { get; init; } = "";
    public string Key { get; init; } = "";
    public bool HasKey => Key.Length > 0;
    /// <summary>The key card's title: "KEY FOR …" before the tip; the halftime board says who leads so far (run 514 review).</summary>
    public string? KeyLabel { get; init; }
    public string KeyTitle => KeyLabel ?? $"KEY FOR {Name}";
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
    public const int Tape = 0, AwayFive = 1, HomeFive = 2, Final = 3, Half = 4;
    public static readonly IBrush Gold = new SolidColorBrush(Color.Parse("#F2B632"));
    private static readonly IBrush Plain = Brushes.White, Dark = new SolidColorBrush(Color.Parse("#101318"));

    public required NightSide Home { get; init; }
    public required NightSide Away { get; init; }
    public IReadOnlyList<TapeLine> Rows { get; init; } = Array.Empty<TapeLine>();
    /// <summary>The kicker over the tape ("TALE OF THE TAPE · HSN TIP-OFF").</summary>
    public string ShowName { get; init; } = "HSN";

    /// <summary>N2 (run 585): the tape's title, and under it the last time two nations met ("" for clubs).</summary>
    public string TapeTitle { get; init; } = "TALE OF THE TAPE";
    public string LastMet { get; init; } = "";
    public bool HasLastMet => LastMet.Length > 0;

    /// <summary>N2 part 2 (run 587): the event's strap across the top of a national game's boards ("WORLD CUP 2027 · SEMI-FINAL · WINNER PLAYS FOR
    /// GOLD") with the channel at its end, in the broadcast's own colours; "" for clubs. The middle slab of the half and the final wears them too.</summary>
    public string Strap { get; private init; } = "";
    public string StrapCode { get; private init; } = "";
    public bool HasStrap => Strap.Length > 0;
    public IBrush StrapFill { get; private init; } = Dark;
    public IBrush StrapInk { get; private init; } = Plain;
    public IBrush Slab { get; private init; } = Gold;
    public IBrush SlabInk { get; private init; } = new SolidColorBrush(Color.Parse("#141007"));

    /// <summary>The live national game's strap and colours, and its round over both sides (a qualifier keeps HOME and AWAY).</summary>
    public sealed record EventLook(string Strap, BroadcastLook Look, string Round);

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
    /// <summary>K62 (run 539): the network showing tonight's game names him ("HSN" stood on every other network's nights).</summary>
    public string PotgKicker { get; init; } = "PLAYER OF THE GAME";
    public string PotgSub { get; init; } = "";
    public string PotgNumber { get; init; } = "";
    public IBrush PotgFill { get; init; } = Dark;
    public IBrush PotgInk { get; init; } = Plain;
    /// <summary>H757 (run 536): the card's small print in a colour that reads on the club's (gold was lost on the Spurs' silver).</summary>
    public IBrush PotgAccent { get; init; } = Gold;
    public IReadOnlyList<NightStat> PotgStats { get; init; } = Array.Empty<NightStat>();
    public IReadOnlyList<NightNote> Notes { get; init; } = Array.Empty<NightNote>();
    public bool HasPotg => Potg != null;

    /// <summary>The beat on screen: the tape, the away five, the home five (pregame), or the final.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(OnTape), nameof(OnFive), nameof(Side), nameof(OnFinal), nameof(OnHalf), nameof(CanBack), nameof(CanNext), nameof(NextText), nameof(Step))]
    private int _beat;
    /// <summary>Run 514: the halftime comparison (the numbers side by side and both shot charts).</summary>
    public bool OnHalf => Beat == Half;
    /// <summary>The beat opens with the team-colour replay wipe (the halftime and final boards).</summary>
    public bool Wipes => Beat is Half or Final;

    // The halftime comparison (run 514).
    public bool IsHalftime { get; private init; }
    public string HalfWord { get; init; } = "HALFTIME";
    public IReadOnlyList<TapeLine> Compare { get; init; } = Array.Empty<TapeLine>();
    public int[] HomeZoneAttempts { get; init; } = new int[5];
    public int[] HomeZoneMakes { get; init; } = new int[5];
    public int[] AwayZoneAttempts { get; init; } = new int[5];
    public int[] AwayZoneMakes { get; init; } = new int[5];
    public string HomeShots { get; init; } = "";
    public string AwayShots { get; init; } = "";
    public bool OnTape => Beat == Tape;
    public bool OnFive => Beat is AwayFive or HomeFive;
    public bool OnFinal => Beat == Final;
    /// <summary>The side whose five is on screen.</summary>
    public NightSide Side => Beat == HomeFive ? Home : Away;
    public bool CanBack => !IsFinal && !IsHalftime && Beat > Tape;
    public bool CanNext => !IsFinal && !IsHalftime && Beat < HomeFive;
    public string NextText => Beat == Tape ? $"{Away.Team.Abbreviation} starters" : $"{Home.Team.Abbreviation} starters";
    public string Step => IsFinal || IsHalftime ? "" : $"{Beat + 1} of 3";
    [RelayCommand] private void Next() { if (CanNext) Beat++; }
    [RelayCommand] private void Back() { if (CanBack) Beat--; }

    // ---- Building ----

    /// <summary>The pregame boards for tonight's game (<paramref name="homeFive"/> and <paramref name="awayFive"/> as the engine
    /// will start them).</summary>
    public static GameNightViewModel Pregame(GameSession s, GameResult r, Team? us, IReadOnlyList<Player> homeFive, IReadOnlyList<Player> awayFive,
        IReadOnlyDictionary<Player, int> numbers, EventLook? ev = null)
    {
        Team home = r.Home.Team, away = r.Away.Team;
        // N2 (run 585): two nations: their own tape, and each man's club beside his name.
        bool nations = s.LiveNational != null;
        var met = s.LiveNationRecord;
        StudioShow? show = null;
        try { show = us == null || nations ? null : s.BuildStudioShow(home, away, s.Today); } catch (Exception) { /* the board stands without the desk's numbers */ }
        var tape = nations ? s.NationTape(home, away) : show?.Tape ?? (us == null ? s.WatchTape(home, away) : new List<TapeRow>());   // W1 (run 583): a game that isn't yours has the tape without the desk
        string Rec(bool h) => show == null ? (tape.FirstOrDefault(t => t.Label == "Record") is { } rec ? (h ? rec.Home : rec.Away) : "") : h ? show.HomeRecord : show.AwayRecord;
        string Form(bool h)
        {
            string last = tape.FirstOrDefault(t => t.Label == "Last 10") is { } l ? $"last 10: {(h ? l.Home : l.Away)}" : "";
            string streak = tape.FirstOrDefault(t => t.Label == "Streak") is { } st ? (h ? st.Home : st.Away) : "";
            return string.Join(" · ", new[] { last, StreakWords(streak) }.Where(x => x.Length > 0));
        }
        NightSide Side(Team t, bool h, IReadOnlyList<Player> five)
        {
            var (fill, ink, accent, card) = Colours(t, h ? null : home);
            string place = h ? "HOME" : "AWAY";
            if (nations && s.LiveTournamentTitle != null) place = s.LiveNational!.Group.ToUpperInvariant();
            else if (show?.Neutral == true || r.Neutral) place = "NEUTRAL";
            return new NightSide(t, Upper(t, h ? away : home), Rec(h) is { Length: > 0 } rec ? $"{place} · {rec}" : place, Form(h), fill, ink, accent, card)
            {
                Coach = t == us ? "Coach: you" : t.CoachName.Length > 0 ? $"Coach: {t.CoachName}" : "",
                Key = nations ? NationKey(s, five) : KeyFor(s, t, five),
                Five = five.Select(p => (nations ? NationStarter(s, p, numbers) : Starter(s, t, p, numbers)) with { Card = card, Ink = ink, Accent = accent }).ToList(),
            };
        }
        return new GameNightViewModel
        {
            Home = Side(home, true, homeFive), Away = Side(away, false, awayFive),
            Rows = tape.Where(t => t.Label != "Last 10" && t.Label != "Streak").Take(6).Select(Line).ToList(),
            ShowName = show?.ShowName.ToUpperInvariant() ?? "HSN",
            TapeTitle = s.LiveNational is { } nat && Hardwood.Core.International.NationRivals.Are(nat.Home, nat.Away) ? "TALE OF THE TAPE · RIVALS" : "TALE OF THE TAPE",
            LastMet = met == null ? "" : s.LastMetLine(met),
            Strap = ev?.Strap ?? "", StrapCode = ev?.Look.Code ?? "", StrapFill = ev?.Look.Top ?? Dark, StrapInk = ev?.Look.TopInk ?? Plain,
            Beat = Tape,
        };
    }

    /// <summary>Run 528 (critic #40): the final and the half say NEUTRAL on a neutral floor, as the tale of the tape does.</summary>
    private static string Place(GameResult r, bool home) => r.Neutral ? "NEUTRAL" : home ? "HOME" : "AWAY";

    /// <summary>The final: the score, the player of the game, the stretch that decided it, the other side's best and what's
    /// next for you.</summary>
    public static GameNightViewModel FinalBoard(GameSession s, GameResult r, Team? us, IReadOnlyDictionary<Player, int> numbers, Hardwood.Core.Presentation.BroadcastNight? night = null,
        EventLook? ev = null)
    {
        Team home = r.Home.Team, away = r.Away.Team;
        bool homeWon = r.Home.Points > r.Away.Points;
        NightSide Side(Team t, bool h)
        {
            var (fill, ink, accent, card) = Colours(t, h ? null : home);
            bool won = h == homeWon;
            return new NightSide(t, Upper(t, h ? away : home), $"{(ev is { Round.Length: > 0 } ? ev.Round : Place(r, h))}{(won ? " · WIN" : "")}", "", fill, ink, accent, card);
        }
        var notes = new List<NightNote>();
        if (Difference(r) is { } diff) notes.Add(diff);
        var potg = PostgameDesk.PlayerOfTheGame(r);
        var other = potg is var (pb, _) ? (pb == r.Home ? r.Away : r.Home) : r.Loser;
        // K82 (run 562): after a one-game knockout, what it did stands where the other side's best man would.
        // N2 part 2 (run 587): what a national game did, in the horn's own words, and how the two nations stand now.
        if (ev != null && NationMeans(s, r) is { } means) notes.Add(means);
        if (ev != null) { if (s.NationNext(r.Home.Points, r.Away.Points) is { } then) notes.Add(new("NEXT", then.Head, then.Sub)); else if (Best(other) is { } man) notes.Add(man); }
        else if (s.OneGameTonight(home, away) is { } one)
            notes.Add(new("WHAT IT MEANS", ClubNames.Call(us ?? r.Winner.Team, (us ?? r.Winner.Team) == home ? away : home) + ": " + GameSession.OneGameWord(one, us == null || r.Winner.Team == us).ToLowerInvariant(), $"{one.Event} {one.Round}"));
        else if (Best(other) is { } best) notes.Add(best);
        if (us != null && ev == null && s.MyGames().Where(g => !g.Played && g.Date > s.Today).OrderBy(g => g.Date).FirstOrDefault() is { } next)
            notes.Add(new("NEXT", $"{next.Versus(ClubNames.Alone(next.Opponent, us))}", $"{next.Date:ddd, MMM d}"));
        Player? pp = null; Team? pt = null; string pn = "", psub = "", pnum = ""; IBrush pfill = Dark, pink = Plain, paccent = Gold;
        var pstats = new List<NightStat>();
        if (potg is var (box, line))
        {
            (pfill, pink, paccent, _) = Colours(box.Team, box == r.Home ? null : home);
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
            Strap = ev?.Strap ?? "", StrapCode = ev?.Look.Code ?? "", StrapFill = ev?.Look.Top ?? Dark, StrapInk = ev?.Look.TopInk ?? Plain, Slab = ev?.Look.TopInk ?? Gold, SlabInk = ev?.Look.Top ?? new SolidColorBrush(Color.Parse("#141007")),
            Potg = pp, PotgTeam = pt, PotgName = pn, PotgKicker = $"{(night ?? s.BroadcastTonight(home, away)).Code} PLAYER OF THE GAME".TrimStart(), PotgSub = psub, PotgNumber = pnum, PotgFill = pfill, PotgInk = pink, PotgAccent = paccent, PotgStats = pstats,
        };
    }

    /// <summary>H1084 (bug run B15): the best rated of the men who played at least half as long as the man who played most. A substitute's few good
    /// minutes beside the right four lift his rating: Calvin Drake (4 points in 12 minutes) was "best" over Sean Boone's 17.</summary>
    private static NightNote? Best(TeamBox side)
    {
        double longest = side.Lines.Select(l => l.Seconds).DefaultIfEmpty(0).Max();
        return side.Lines.Where(l => l.Seconds > 0 && l.Seconds >= longest * 0.5).OrderByDescending(GameHighlights.RawRating).ThenByDescending(l => l.Points).FirstOrDefault() is { } best
            ? new($"BEST FOR {side.Team.Abbreviation}", best.Player.Name, StatWords(best)) : null;
    }

    /// <summary>"USA will play for gold; Spain play for bronze" · "USA lead Spain 3-1 since 2027"; a final says who won gold first.</summary>
    private static NightNote? NationMeans(GameSession s, GameResult r)
    {
        bool homeWon = r.Home.Points > r.Away.Points;
        string home = ClubNames.Call(r.Home.Team, r.Away.Team), away = ClubNames.Call(r.Away.Team, r.Home.Team);
        var (line, crown) = s.LiveNationalResult(homeWon, home, away, r.Home.Points, r.Away.Points);
        string? after = s.NationAfter(homeWon);
        if (crown != null) return new("WHAT IT MEANS", $"{(homeWon ? home : away)} {crown}", string.Join(" · ", new[] { line, after }.Where(x => !string.IsNullOrEmpty(x))));
        return line != null ? new("WHAT IT MEANS", line, after ?? "") : after != null ? new("HEAD TO HEAD", after, "") : null;
    }

    /// <summary>Run 514: the halftime comparison: the score, the two sides' numbers side by side with bars (the better one in
    /// gold), both shot charts by zone and each side's leader so far. Read from the box score the engine kept.</summary>
    public static GameNightViewModel HalftimeBoard(GameResult r, EventLook? ev = null)
    {
        Team home = r.Home.Team, away = r.Away.Team;
        NightSide Side(TeamBox b, bool h)
        {
            var (fill, ink, accent, card) = Colours(b.Team, h ? null : home);
            var lead = b.Lines.Where(l => l.Seconds > 0).OrderByDescending(l => l.Points).ThenByDescending(GameHighlights.GameScore).FirstOrDefault();
            return new NightSide(b.Team, Upper(b.Team, h ? away : home), ev is { Round.Length: > 0 } ? ev.Round : Place(r, h), "", fill, ink, accent, card)
            {
                Key = lead == null ? "" : $"{lead.Player.Name}: {StatWords(lead)}",
                KeyLabel = $"LEADING {b.Team.Abbreviation} AT THE HALF",
            };
        }
        int half = Math.Max(1, r.Periods / 2);
        int hp = r.Home.PointsByPeriod.Take(half).Sum(), ap = r.Away.PointsByPeriod.Take(half).Sum();
        if (hp + ap == 0) { hp = r.Home.Points; ap = r.Away.Points; }
        return new GameNightViewModel
        {
            IsHalftime = true, Beat = Half,
            Strap = ev?.Strap ?? "", StrapCode = ev?.Look.Code ?? "", StrapFill = ev?.Look.Top ?? Dark, StrapInk = ev?.Look.TopInk ?? Plain, Slab = ev?.Look.TopInk ?? Gold, SlabInk = ev?.Look.Top ?? new SolidColorBrush(Color.Parse("#141007")),
            Home = Side(r.Home, true), Away = Side(r.Away, false),
            HomeScore = hp, AwayScore = ap,
            HomeScoreOpacity = hp >= ap ? 1 : 0.55, AwayScoreOpacity = ap >= hp ? 1 : 0.55,
            Compare = CompareRows(r.Home, r.Away),
            HomeZoneAttempts = Zones(r.Home, l => l.ZoneAttempts), HomeZoneMakes = Zones(r.Home, l => l.ZoneMakes),
            AwayZoneAttempts = Zones(r.Away, l => l.ZoneAttempts), AwayZoneMakes = Zones(r.Away, l => l.ZoneMakes),
            HomeShots = ShotWords(r.Home), AwayShots = ShotWords(r.Away),
        };
    }

    /// <summary>The halftime numbers: shooting, threes, free throws, rebounds, assists and turnovers (fewer is better).</summary>
    public static List<TapeLine> CompareRows(TeamBox home, TeamBox away)
    {
        static string Pct(int m, int a) => a == 0 ? "0%" : $"{100.0 * m / a:0}%";
        static double Share(int m, int a) => a == 0 ? 0 : (double)m / a;
        var rows = new List<TapeLine>
        {
            Row("FIELD GOALS", Pct(home.FGM, home.FGA), Pct(away.FGM, away.FGA), Share(home.FGM, home.FGA), Share(away.FGM, away.FGA), false),
            Row("THREE-POINTERS", $"{home.ThreePM}-{home.ThreePA}", $"{away.ThreePM}-{away.ThreePA}", home.ThreePM, away.ThreePM, false),
            Row("FREE THROWS", $"{home.FTM}-{home.FTA}", $"{away.FTM}-{away.FTA}", home.FTM, away.FTM, false),
            Row("REBOUNDS", $"{home.OReb + home.DReb}", $"{away.OReb + away.DReb}", home.OReb + home.DReb, away.OReb + away.DReb, false),
            Row("ASSISTS", $"{home.Assists}", $"{away.Assists}", home.Assists, away.Assists, false),
            Row("TURNOVERS", $"{home.Turnovers}", $"{away.Turnovers}", home.Turnovers, away.Turnovers, true),
        };
        return rows;
    }

    /// <summary>One comparison row: bars against the bigger value (or, where fewer is better, the smaller side's bar long),
    /// the better side's value in gold, none in gold when level.</summary>
    public static TapeLine Row(string label, string home, string away, double h, double a, bool lowerBetter)
    {
        double max = Math.Max(h, a), min = Math.Min(h, a);
        double hb, ab;
        if (max <= 0) { hb = 0; ab = 0; }
        else if (lowerBetter) { hb = h == 0 ? 1 : min / h; ab = a == 0 ? 1 : min / a; }
        else { hb = h / max; ab = a / max; }
        int edge = h == a ? 0 : (h > a) != lowerBetter ? 1 : -1;
        return new TapeLine(label, home, away, hb, ab, edge > 0 ? Gold : Plain, edge < 0 ? Gold : Plain);
    }

    private static int[] Zones(TeamBox b, Func<PlayerLine, int[]> f)
    {
        var z = new int[5];
        foreach (var l in b.Lines) { var a = f(l); for (int i = 0; i < 5; i++) z[i] += a[i]; }
        return z;
    }

    /// <summary>"At the rim 9-14 · from three 5-17".</summary>
    private static string ShotWords(TeamBox b)
    {
        var at = Zones(b, l => l.ZoneAttempts); var mk = Zones(b, l => l.ZoneMakes);
        int ta = at[(int)ShotZone.CornerThree] + at[(int)ShotZone.AboveBreakThree], tm = mk[(int)ShotZone.CornerThree] + mk[(int)ShotZone.AboveBreakThree];
        return $"At the rim {mk[(int)ShotZone.Rim]}-{at[(int)ShotZone.Rim]} · from three {tm}-{ta}";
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
        string by = $"{ClubNames.Call(w.Team, l.Team)} won it by {margin}";
        // K62 (bug run B11): a game level after the last quarter was won in overtime, not by a quarter the loser made up.
        if (r.Overtimes > 0) best = Math.Min(w.PointsByPeriod.Length, l.PointsByPeriod.Length) - 1;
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

    public static string StreakWords(string streak) =>
        streak.Length > 1 && int.TryParse(streak[1..], out var n) && n > 1 ? streak[0] switch { 'W' => $"won {n} straight", 'L' => $"lost {n} straight", _ => "" } : "";

    private static string Upper(Team t, Team other) => ClubNames.Call(t, other).ToUpperInvariant();   // K97 (run 546)

    /// <summary>The side's flat colours: its primary as the fill, ink that reads on it, its secondary (or gold) as the
    /// accent, and the card a step lighter or darker than the fill.</summary>
    public static (IBrush Fill, IBrush Ink, IBrush Accent, IBrush Card) Colours(Team t) => Colours(t, null);

    /// <summary>H912 (run 564): the away side beside <paramref name="home"/>: when the two fills are much the same colour (one pair in
    /// ten in the NBA) it takes its second colour, or a light one when that is close too, so a board never reads as one slab.</summary>
    public static (IBrush Fill, IBrush Ink, IBrush Accent, IBrush Card) Colours(Team t, Team? home)
    {
        var fill = Parse(t.PrimaryColor, "#2A2F3A");
        var second = Parse(t.SecondaryColor, "#F2B632");
        if (home != null && Parse(home.PrimaryColor, "#2A2F3A") is var theirs && Alike(fill, theirs))
            (fill, second) = (Alike(second, theirs) ? Color.Parse("#E5E7EB") : second, fill);
        bool light = Luma(fill) > 0.55;
        IBrush ink = light ? Dark : Plain;
        // The accent must read on the fill; otherwise gold (on dark) or the ink.
        IBrush accent = Math.Abs(Luma(second) - Luma(fill)) >= 0.3 ? new SolidColorBrush(second) : light ? Dark : Gold;
        var card = light ? Shade(fill, 0.9) : Luma(fill) < 0.12 ? Lift(fill, 0.12) : Shade(fill, 0.72);
        return (new SolidColorBrush(fill), ink, accent, new SolidColorBrush(card));
    }

    /// <summary>Close enough to read as one colour side by side.</summary>
    public static bool Alike(Color a, Color b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) < 120;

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

    private static StarterCard Starter(GameSession s, Team t, Player p, IReadOnlyDictionary<Player, int> numbers, (int G, double Pts, double Reb, double Ast)? season = null)
    {
        var st = season ?? SeasonLine(s, p, t);
        string line = st is var (g, pts, reb, ast)
            ? p.PrimaryPosition is Position.PG or Position.SG ? $"{pts:F1} pts · {ast:F1} ast" : $"{pts:F1} pts · {reb:F1} reb"
            : "First game of his season";
        int inches = (int)Math.Round(p.HeightCm / 2.54);
        string bio = (p.HeightCm > 0 ? $"{inches / 12}'{inches % 12}\" · " : "") + $"age {p.Age(s.Today)}";
        return new StarterCard(p, PositionWord(p.PrimaryPosition), numbers.TryGetValue(p, out var n) ? n.ToString() : "", p.FirstName, p.LastName.ToUpperInvariant(), line, bio);
    }

    /// <summary>N2 (run 585): a nation's starter: his club, and his club season (the national side has none of its own).</summary>
    private static StarterCard NationStarter(GameSession s, Player p, IReadOnlyDictionary<Player, int> numbers)
    {
        var club = p.TeamId is { } id ? s.FindTeam(id) : null;
        var season = ClubSeason(s, p);
        var card = Starter(s, club ?? s.HumanTeam, p, numbers, season);
        string where = club == null ? "No club" : ClubNames.Call(club, null);
        return card with { Line = season != null ? card.Line : where, Bio = season != null ? $"{where} · {card.Bio}" : card.Bio };
    }

    /// <summary>His season so far (in the summer, the one just played) in the competition he played most, whatever club he is at now and whichever career you have: a
    /// nation's men come from the NBA, the leagues abroad and college.</summary>
    internal static (int G, double Pts, double Reb, double Ast)? ClubSeason(GameSession s, Player p)
    {
        (int G, double Pts, double Reb, double Ast)? best = null;
        void Try(int g, double pts, double reb, double ast) { if (g > 0 && (best == null || g > best.Value.G)) best = (g, pts / g, reb / g, ast / g); }
        if (s.Stats.TryGetValue(p.Id, out var x)) Try(x.Games, x.Ppg * x.Games, x.Rpg * x.Games, x.Apg * x.Games);
        foreach (var source in s.World.Playing.Select(c => c.Season.Stats).Concat(s.World.College is { } college ? new[] { college.Season.Stats } : Array.Empty<Dictionary<int, StatLine>>()))
            if (source.TryGetValue(p.Id, out var l)) Try(l.G, l.Pts, l.Reb, l.Ast);
        return best;
    }

    private static string NationKey(GameSession s, IReadOnlyList<Player> five)
    {
        var best = five.Select(p => (p, st: ClubSeason(s, p))).Where(x => x.st is { G: >= 3 }).OrderByDescending(x => x.st!.Value.Pts).FirstOrDefault();
        return best.p == null ? "" : $"{best.p.Name}: {best.st!.Value.Pts:F1} points a night";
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
