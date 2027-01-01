using System.Text.RegularExpressions;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Presentation;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>A playoff series before tonight's game: each side's wins, the wins needed, and the games played (tonight's home side's points first).</summary>
public sealed record StudioSeries(string Round, int Home, int Away, int Need, IReadOnlyList<(int Home, int Away)> Games, int HostWins);

/// <summary>
/// Run 359 (queue item 8, part 5; Danny's "Studio shows" artboard): one show as it airs. The set, the cast, the run-down's beats, the
/// ticker and the series box, for the pre-game show, the halftime desk or the postgame show. A regional night is the club's own
/// channel: two on the desk and a short show about the club. Every other night is the national show (<see cref="StudioShow"/>'s panel),
/// in the colours of the channel that has the game. Reads the save only; no random numbers; nothing saved.
/// </summary>
public sealed record StudioProgram(StudioLook Look, string ShowName, string Package, string Why, IReadOnlyList<StudioAnalyst> Cast, IReadOnlyList<DeskBeat> Beats,
    string TickLabel, IReadOnlyList<string> Tick, string SeriesTitle = "", string SeriesLine = "")
{
    public bool Local => Look.Stage == StudioStage.Regional;
    /// <summary>About how long it takes to say: 165 words a minute and a second between lines.</summary>
    public int Minutes => Math.Max(1, (int)Math.Round(Beats.Sum(b => b.Line == null ? 3.5 : b.Line.Text.Split(' ').Length / 2.75 + 1) / 60));

    private static readonly HashSet<string> Tables = new() { "STANDINGS WATCH", "THE RACE", "THE PICKS", "OUR PREDICTION", "GRADING THE PICKS" };
    internal static DeskBeat AsTable(DeskBeat b) => Tables.Contains(b.Kicker) ? b with { List = true } : b;

    /// <summary>The national show's order, as drawn: the open, the tape, the keys, the guest, the talk, the standings (or the series), the picks.</summary>
    internal static int Place(string kicker) => kicker switch
    {
        "THE OPEN" => 0, "TALE OF THE TAPE" => 1, "KEYS TO THE GAME" => 2, "THE GUEST CHAIR" => 3, "OFF THE COURT" => 4, "THE DEBATE" => 5, "HOT TAKE" or "COACH'S CORNER" => 6,
        "STANDINGS WATCH" or "THE SERIES" => 7, "THE RACE" => 8, "THE PICKS" => 9, _ => 5,
    };
}

/// <summary>A club channel's desk (run 359): a local host and a former player of the club's, both invented, the same two for a club in every save.
/// Abroad their names come from the club's country. A name that's a real player's is passed over.</summary>
public static class LocalDesk
{
    public const string HostKey = "local-host", WomanKey = "local-host-w", PalKey = "local-pal";
    public static readonly string[] Women = { "Carla Wendling", "Nora Pettibone", "Janelle Tiercel", "Dana Okerlund", "Maribel Castrejon" };
    public static readonly string[] Men = { "Grant Hollowell", "Pete Maddigan", "Luis Carranco", "Owen Tressler", "Ray Fitzmorris" };
    public static readonly string[] Pals = { "Darnell Whitlaw", "Tommy Brockaway", "Isaiah Penderton", "Lamar Dusenbery", "Vince Tollander", "Curtis Mayhall", "Eddie Strakhan", "Wendell Pryce-Cole" };

    public static (StudioAnalyst Host, StudioAnalyst Pal) Of(Team club, string country, string channel)
    {
        ulong h = MediaCast.Hash($"local-desk:{World.RealClubs.PlainName(club.FullName)}");
        string post = ((h >> 20) % 3) switch { 0 => "guard", 1 => "forward", _ => "center" };
        string host, pal, key = HostKey;
        if (country != "USA" && Heritages.All.FirstOrDefault(x => x.Key != "us" && x.Nationalities.Contains(country)) is { } land)
        {
            string Name(string who)
            {
                for (int i = 0; ; i++)
                {
                    ulong n = MediaCast.Hash($"{who}:{World.RealClubs.PlainName(club.FullName)}:{i}");
                    string first = land.FirstNames[(int)(n % (ulong)land.FirstNames.Length)], last = land.LastNames[(int)((n >> 24) % (ulong)land.LastNames.Length)], name = $"{first} {last}";
                    if (i >= 20 || !NamePool.SameName(first, last) && !RealWorld.RealNames.IsReal(name)) return Names.Written.Full(country, first, last);   // H275
                }
            }
            (host, pal) = (Name("host"), Name("pal"));
        }
        else
        {
            bool woman = h % 2 == 0;
            host = woman ? Women[(int)((h >> 8) % (ulong)Women.Length)] : Men[(int)((h >> 8) % (ulong)Men.Length)];
            if (woman) key = WomanKey;
            pal = Pals[(int)((h >> 32) % (ulong)Pals.Length)];
        }
        return (new(key, host, $"{channel} · host", $"Hosts every {club.FullName} show on {channel}.", "#E6EDF3"),
            new(PalKey, pal, $"Analyst · former {club.City} {post}", $"Played for {club.FullName}, and never pretends to be neutral.", "#7FDCA0"));
    }
}

public sealed partial class GameSession
{
    /// <summary>What the local desk calls a club: "Celtics", or the whole name abroad ("Real Madrid").</summary>
    private string Nick(Team t) => t.Name.Length == 0 || Abroad && MyLevel == 0 && !InCollege ? t.FullName : ClubNames.Nick(t);
    /// <summary>H1072 (bug run B12): "the Celtics", but "City" and "United" ("The City lose top spot in the National Road").</summary>
    private string The(Team t) => Nick(t) == t.Name && t.Name != t.FullName && Team.TakesArticle(t.Name) ? $"the {t.Name}" : Nick(t);
    /// <summary>K97 (run 546): the same on a night against <paramref name="other"/>: "Brooklyn" and "Long Island" when both are the Nets.</summary>
    internal string Nick(Team t, Team? other) => ClubNames.Call(t, other) is var n && n != ClubNames.Nick(t) ? n : Nick(t);
    internal string The(Team t, Team? other) => ClubNames.Call(t, other) is var n && n != ClubNames.Nick(t) ? n : The(t);

    /// <summary>The channel and set for one of your games: the game's own national channel, or (a regional night) your club's, home or away.</summary>
    private (BroadcastNight Night, BroadcastPackage Package, bool Local) StudioNight(Team home, Team away, DateOnly date)
    {
        var them = home == HumanTeam ? away : home;
        var mine = MyGames().FirstOrDefault(g => g.Date == date && g.Opponent == them && g.Home == (home == HumanTeam));
        var night = mine != null ? BroadcastFor(mine) : BroadcastTonight(home, away);
        if (night.OnNationalTv)
            return (night, mine != null ? PackageOf(mine) : PackageFor(night, College.ArenaDress.ForPro(home, away, Names.Brand.TopShort, cup: night.Kind == BroadcastKind.Event ? night.Title : null), home), false);
        // Review (run 494): a lower league's night on the club's own stream has the stream's studio too, as the court does.
        var ours = InCollege ? CollegeNight(HumanTeam, date, null, "", false) with { Kind = BroadcastKind.Regional, Holiday = null }
            : HumanLeague is { } lg && UsaPyramid.BelowSecondTier(lg.Key) && night.Small ? Stream(HumanTeam, lg.Profile) : Regional(HumanTeam);
        return (ours with { Holiday = night.Holiday }, PackageFor(ours, College.ArenaDress.ForPro(HumanTeam, them, Names.Brand.TopShort), HumanTeam), true);
    }

    /// <summary>The national desk works this game, so its picks go on the record (on a regional night your club's own desk has the show).</summary>
    public bool NationalDeskOn(Team home, Team away, DateOnly date) => !StudioNight(home, away, date).Local;

    private (StudioAnalyst Host, StudioAnalyst Pal) MyLocalDesk(string channel) =>
        LocalDesk.Of(HumanTeam, InCollege || InNabl ? "USA" : CountryOf(HumanTeam, HumanLeague is { } l && !UsaPyramid.IsPyramid(l.Key) ? l.Profile.Country : "USA"), channel);

    /// <summary>The playoff series a game belongs to, as it stood before the day, or null.</summary>
    internal StudioSeries? StudioSeriesOf(Team home, Team away, DateOnly date)
    {
        if (League.Teams.Contains(home) && League.Teams.Contains(away))
        {
            var se = PlayoffSeries.LastOrDefault(x => (x.Higher == home && x.Lower == away || x.Higher == away && x.Lower == home) && (!x.Complete || x.Games.Any(g => g.Date == date)));
            if (se == null) return null;
            var games = se.Games.Where(g => g.Date < date).ToList();
            int Of(GameResult g, Team t) => g.Home.Team == t ? g.Home.Points : g.Away.Points;
            return new(se.Round, games.Count(g => g.Winner.Team == home), games.Count(g => g.Winner.Team == away), se.WinsNeeded, games.Select(g => (Of(g, home), Of(g, away))).ToList(), games.Count(g => g.Winner == g.Home));
        }
        foreach (var c in World.Competitions)
            if (c.Season.Fixtures.FirstOrDefault(f => f.Date == date && f.SeriesId != null && f.HomeId == home.Id && f.AwayId == away.Id) is { } fx && c.Season.Series.FirstOrDefault(s => s.Id == fx.SeriesId) is { } ws)
            {
                var games = c.Season.Fixtures.Where(f => f.SeriesId == ws.Id && f.Played && f.Date < date).ToList();
                int Of(Fixture f, Team t) => (f.HomeId == t.Id ? f.HomePts : f.AwayPts) ?? 0;
                return new(fx.Stage, games.Count(f => f.WinnerId == home.Id), games.Count(f => f.WinnerId == away.Id), ws.WinsNeeded, games.Select(f => (Of(f, home), Of(f, away))).ToList(), games.Count(f => f.WinnerId == f.HomeId));
            }
        return null;
    }

    private static (string Title, string Line) SeriesBox(StudioSeries? s, Team home, Team away, bool final = false)
    {
        if (s is not { Need: > 1 }) return ("", "");
        int h = s.Home, a = s.Away, game = s.Games.Count + (final ? 0 : 1);
        string line = h >= s.Need || a >= s.Need ? $"{(h > a ? home : away).Abbreviation} WIN THE SERIES {Math.Max(h, a)}-{Math.Min(h, a)}"
            : h + a == 0 ? $"FIRST TO {s.Need}" : h == a ? $"SERIES TIED {h}-{a}" : $"{(h > a ? home : away).Abbreviation} LEAD {Math.Max(h, a)}-{Math.Min(h, a)}";
        return ($"{s.Round.ToUpperInvariant()} · GAME {game}", line);
    }

    /// <summary>The ticker: your club's notebook, or the day's other games (finals once the game is on), or the other series.</summary>
    private (string Label, List<string> Items) StudioTicker(BroadcastNight n, bool local, Team home, Team away, DateOnly date, IReadOnlyList<GameResult>? finals, bool? won, bool final = true)
    {
        var us = HumanTeam;
        if (local)
        {
            var notes = Engine.Lineups.OutOn(us, date).Take(3)
                .Select(p => p.IsAvailable(date) ? $"{p.Name} away with {p.AwayWith}" : $"{p.Name}{(p.Injury != null ? $" ({p.Injury.InWords})" : "")} out").ToList(); // run 471
            if (notes.Count == 0) notes.Add("Everyone available");
            // Review: after the final, tonight counts (it is recorded on Continue).
            int w = MyRecord.Wins + (won == true && LiveGameCountsInRecord ? 1 : 0), l = MyRecord.Losses + (won == false && LiveGameCountsInRecord ? 1 : 0);
            if (w + l > 0) notes.Add($"Record {w}-{l}");
            notes.AddRange(MyGames().Where(g => !g.Played && g.Date > date).Take(2).Select((g, i) => $"{(i == 0 ? "Next" : "Then")}: {(g.Neutral ? "v" : g.Home ? "home to" : "at")} {(InCollege ? g.Opponent.City : Nick(g.Opponent, us))}, {g.Date:ddd MMM d}"));
            return ($"{Nick(us).ToUpperInvariant()} NOTEBOOK", notes);
        }
        if (InNabl && Phase == SessionPhase.Postseason)
        {
            // Review: before the game, the other series as they stood this morning (the rest of the night is already played).
            var other = PlayoffSeries.Where(s => !Postseason.IsThirdPlace(s.Round) && s.Higher != home && s.Lower != home)
                .Select(s => (S: s, Hi: finals == null ? s.Games.Count(g => g.Date < date && g.Winner.Team == s.Higher) : s.HigherWins, Lo: finals == null ? s.Games.Count(g => g.Date < date && g.Winner.Team == s.Lower) : s.LowerWins))
                .Where(x => x.Hi < x.S.WinsNeeded && x.Lo < x.S.WinsNeeded)
                .Select(x => x.Hi == x.Lo ? $"{x.S.Higher.Abbreviation} v {x.S.Lower.Abbreviation} tied {x.Hi}-{x.Lo}"
                    : $"{(x.Hi > x.Lo ? x.S.Higher : x.S.Lower).Abbreviation} lead {(x.Hi > x.Lo ? x.S.Lower : x.S.Higher).Abbreviation} {Math.Max(x.Hi, x.Lo)}-{Math.Min(x.Hi, x.Lo)}").ToList();
            if (other.Count > 0) return ("PLAYOFFS", other);
        }
        var items = finals != null ? LeagueFinals(home, finals, half: !final) : new();   // H492: at your half, theirs too
        if (items.Count == 0)
        {
            if (InCollege) items = date == Today ? HalftimeAround(home, away).Select(x => finals == null && x.StartsWith("Final", StringComparison.Ordinal) ? "" : x).Where(x => x != "").ToList() : new();
            else if (InNabl) items = Schedule.Where(g => g.Date == date && g.Home != home && g.Away != home).Select(g => $"{g.Away.Abbreviation} at {g.Home.Abbreviation}").ToList();
            else if (HumanLeague is { } comp)
                items = comp.Season.Fixtures.Where(f => f.Date == date && f.HomeId != home.Id && f.AwayId != home.Id).Select(f => (H: FindTeam(f.HomeId), A: FindTeam(f.AwayId))).Where(x => x.H != null && x.A != null).Select(x => $"{x.A!.Abbreviation} at {x.H!.Abbreviation}").ToList();
        }
        if (items.Count == 0) items.Add($"{away.FullName} v {home.FullName}");
        return (n.Holiday is { } h ? $"{h.Name} SLATE" : InCollege ? "AROUND COLLEGE" : "AROUND THE LEAGUE", items);
    }

    /// <summary>The top league's other finals of the day, from the games already played when yours tips off.</summary>
    /// <summary>H492 (run 384): the whole day is played before your tip-off, so at your halftime the other games are shown at
    /// their own half (from the quarters the engine kept), not as finals.</summary>
    private List<string> LeagueFinals(Team home, IReadOnlyList<GameResult> played, bool half = false) => !InNabl ? new() :
        played.Where(r => r.Home.Team != home && r.Away.Team != home && League.Teams.Contains(r.Home.Team) && League.Teams.Contains(r.Away.Team))
            .Select(r => half && HalfScore(r) is { } x ? $"Half: {r.Away.Team.Abbreviation} {x.Away}, {r.Home.Team.Abbreviation} {x.Home}"
                : $"Final: {r.Away.Team.Abbreviation} {r.Away.Points}, {r.Home.Team.Abbreviation} {r.Home.Points}").ToList();

    /// <summary>The score at the half from the kept periods; null when the game didn't keep them.</summary>
    internal static (int Home, int Away)? HalfScore(GameResult r)
    {
        int n = Math.Max(1, r.Periods / 2);
        if (r.Periods < 2 || r.Home.PointsByPeriod.Length < n || r.Away.PointsByPeriod.Length < n) return null;
        return (r.Home.PointsByPeriod.Take(n).Sum(), r.Away.PointsByPeriod.Take(n).Sum());
    }

    private string StudioWhy(BroadcastNight n, bool local, Team home, DateOnly date) => local
        ? home == HumanTeam ? $"A {date.DayOfWeek} home game on your own channel: two on the desk, all about your team." : "On the road, and the studio is still your own channel's."
        : n.Kind switch
        {
            BroadcastKind.Holiday => "A holiday on national TV: the full show, dressed for the day.",
            BroadcastKind.Playoffs => "Every playoff game is national, with the series always on screen.",
            BroadcastKind.Cup => "Cup nights are national.",
            BroadcastKind.Event => "An event game: the national show.",
            _ => "One of the day's big games: the national show.",
        };

    private StudioProgram Air(BroadcastNight n, BroadcastPackage p, bool local, string show, List<DeskBeat> beats, IReadOnlyList<StudioAnalyst> cast, Team home, Team away, DateOnly date, IReadOnlyList<GameResult>? finals, StudioSeries? series, bool final = false, bool? won = null)
    {
        // The national panel's lines were written for HSN; another channel's show says its own name.
        string Say(string s) => local || n.Code == StudioShow.Network ? s
            : Regex.Replace(Regex.Replace(s, @"(the )?HSN World Feed", m => m.Groups[1].Success ? n.Code : $"{n.Code} Tip-Off"), @"\bHSN\b", n.Code);
        var aired = beats.Select(b => StudioProgram.AsTable(b with { Title = Say(b.Title), Line = b.Line is { } l && Say(l.Text) is var t && t != l.Text ? l with { Text = t } : b.Line })).ToList();
        var look = StudioLook.For(p, n.Holiday, local, HumanTeam);
        var (label, tick) = StudioTicker(n, local, home, away, date, finals, won, final);
        var (title, line) = SeriesBox(series, home, away, final);
        string kind = local ? "REGIONAL" : n.Kind switch { BroadcastKind.Holiday => n.Holiday!.Name, BroadcastKind.Playoffs => "PLAYOFFS", BroadcastKind.Cup => n.Title, BroadcastKind.Event => n.Title, _ => "NATIONAL" };
        return new(look, Say(show).ToUpperInvariant(), $"{(local ? n.Outlet.Name.ToUpperInvariant() : n.Code)} · {kind}", StudioWhy(n, local, home, date), cast, aired, label, tick, title, line);
    }

    // ---------------------------------------------------------------- before the game
    public StudioProgram StudioPregame(StudioShow s)
    {
        var (n, p, local) = StudioNight(s.Home, s.Away, s.Date);
        var series = StudioSeriesOf(s.Home, s.Away, s.Date);
        var all = DeskReel.Pregame(s);
        if (local)
        {
            var (host, pal) = MyLocalDesk(n.Outlet.Name);
            return Air(n, p, true, $"{Nick(HumanTeam)} Pregame", LocalPregame(s, all[0].Rows, host, pal), new[] { host, pal }, s.Home, s.Away, s.Date, null, series);
        }
        if (series is { Need: > 1 })
        {
            // As drawn: in the playoffs the series takes the standings' place.
            var lines = s.Set is StudioSet.Playoffs or StudioSet.Finals or StudioSet.ThirdPlace && s.ImpactLines.Count > 0 ? s.ImpactLines.ToList()
                : new List<StudioLine> { new(s.Host, SeriesNow(series, s.Home, s.Away)) };
            if (series.Games.Count >= 2) lines.Add(new(s.Host, series.HostWins == 0 ? "The visitors have won every game so far." : series.HostWins == series.Games.Count ? "The home side has won every game so far." : $"The home side has won {series.HostWins} of the {series.Games.Count}."));
            var rows = new List<DeskRow> { new("Wins", series.Away.ToString(), series.Home.ToString(), Math.Sign(series.Home - series.Away)) };
            if (series.Games.Count > 0)
            {
                double ph = series.Games.Average(g => g.Home), pa = series.Games.Average(g => g.Away);
                rows.Add(new("Points a game", $"{pa:F1}", $"{ph:F1}", Math.Sign(ph - pa)));
                foreach (var (g, i) in series.Games.Select((g, i) => (g, i))) rows.Add(new($"Game {i + 1}", g.Away.ToString(), g.Home.ToString(), Math.Sign(g.Home - g.Away)));
            }
            all.RemoveAll(b => b.Kicker == "STANDINGS WATCH");
            all.AddRange(lines.Select(l => new DeskBeat("THE SERIES", SeriesBox(series, s.Home, s.Away).Line, rows, l)));
        }
        if (s.Panel.Contains(StudioShow.Coach))
        {
            var rows = s.Tape.Where(t => t.Label is "Last 10" or "Top-8 strength" or "Out injured").Select(t => new DeskRow(t.Label, t.Away, t.Home, t.Edge)).ToList();
            double fav = Math.Max(s.HomeChance, 1 - s.HomeChance);
            string say = fav >= 0.7 ? $"Thirty years on the sideline taught me this: the favourite beats itself. {Cap(s.HomeChance >= 0.5 ? The(s.Home, s.Away) : The(s.Away, s.Home))} just have to be boring tonight."
                : fav >= 0.58 ? "Thirty years on the sideline: the first five minutes after halftime tell you which coach did his homework."
                : "Thirty years on the sideline: games like this are decided in the last four minutes, by whoever keeps their composure.";
            all.Add(new("COACH'S CORNER", StudioShow.Coach.Name, rows, new(StudioShow.Coach, say)));
        }
        // L2 (run 475, K81): the national desk names a derby too, straight after the open.
        if (!InCollege && DerbyOf(s.Home, s.Away) is { } derby)
            all.Add(new("THE OPEN", derby.Title, Array.Empty<DeskRow>(), new(s.Host, derby.SameMetro
                ? $"And it's {derby.Name}: {(derby.SameCity ? "one city" : "one metro")}, two clubs, and the form book goes out the window."
                : derby.Abroad ? $"And it's {derby.Name}: the great rivalry, and the form book goes out the window."
                : $"And it's {derby.Name}: two clubs from one state, and nobody wants to hear about it till next time.")));
        var beats = all.OrderBy(b => StudioProgram.Place(b.Kicker)).ToList();   // stable: each segment keeps its own order
        return Air(n, p, false, s.ShowName, beats, new[] { s.Host }.Concat(s.Panel).ToList(), s.Home, s.Away, s.Date, null, series);
    }

    private static string SeriesNow(StudioSeries x, Team home, Team away) => x.Home + x.Away == 0 ? $"Game 1 tonight, and it's first to {x.Need}."
        : x.Home == x.Away ? $"It's tied {x.Home}-{x.Away}. First to {x.Need}." : $"{(x.Home > x.Away ? home : away).FullName} lead it {Math.Max(x.Home, x.Away)}-{Math.Min(x.Home, x.Away)}. First to {x.Need}.";

    private List<DeskBeat> LocalPregame(StudioShow s, IReadOnlyList<DeskRow> matchup, StudioAnalyst host, StudioAnalyst pal)
    {
        var us = HumanTeam; var them = s.Home == us ? s.Away : s.Home; bool atHome = s.Home == us;
        string we = The(us, them), they = The(them, us), rec = atHome ? s.HomeRecord : s.AwayRecord, theirs = atHome ? s.AwayRecord : s.HomeRecord;
        string R(string r) => r is "" or "0-0" ? "" : $" ({r})";
        var beats = new List<DeskBeat>();
        // Tonight.
        string title = $"{Nick(us, them)} {(s.Neutral || atHome ? "v" : "at")} {Nick(them, us)}";
        string from = s.Neutral ? $"{we}{R(rec)} and {they}{R(theirs)} meet on a neutral floor" : InCollege ? (atHome ? $"{they}{R(theirs)} visit {we}{R(rec)}" : $"{we}{R(rec)} visit {they}{R(theirs)}")   // a program's "city" is its school
            : DerbyOf(us, them) is { SameCity: true } cd ? (atHome ? $"it's {cd.Name}: {they}{R(theirs)} come across town to face {we}{R(rec)}" : $"it's {cd.Name}: {we}{R(rec)} go across town to face {they}{R(theirs)}")   // L2 (run 475, K81): not "in Milwaukee" for a same-city game
            : DerbyOf(us, them) is { SameMetro: true } md ? (atHome ? $"it's {md.Name}: {they}{R(theirs)} make the short trip to face {we}{R(rec)}" : $"it's {md.Name}: {we}{R(rec)} make the short trip to face {they}{R(theirs)}")
            : DerbyOf(us, them) is { } sd ? (atHome ? $"it's {sd.Name}: {they}{R(theirs)} are in {us.Town} to face {we}{R(rec)}" : $"it's {sd.Name}: {we}{R(rec)} are in {them.Town} to face {they}{R(theirs)}")
            : atHome ? $"{they}{R(theirs)} are in {us.Town} to face {we}{R(rec)}" : $"{we}{R(rec)} are in {them.Town} to face {they}{R(theirs)}";
        string derbyRecord = !InCollege && DerbyOf(us, them) is { } dr ? DerbyRecordLine(them, dr) is { } dl ? $" {dl}." : " The first derby of your time here." : "";
        beats.Add(new("TONIGHT", title, matchup, new(host, $"Hello and welcome to {Nick(us)} Pregame. {Cap(from)}.{derbyRecord}{(s.Stakes != "" ? $" {s.Stakes}." : "")}")));
        int run = Form(us).streak;
        beats.Add(new("TONIGHT", title, matchup, new(pal, !MyGames().Any(g => g.Played) ? "First one of the season. I've been waiting all summer for this."
            : run >= 3 ? $"{run} straight wins. You can see it in how they walk in." : run <= -3 ? $"{-run} straight losses. I've been in that locker room. One win changes everything."
            : run > 0 ? "They won the last one. Now go and back it up." : "They lost the last one, so I want to see a response early.")));
        // The injury report: each man under his own side.
        var outs = new[] { us, them }.SelectMany(t => Engine.Lineups.OutOn(t, s.Date).Take(4).Select(p => (Team: t, Player: p))).ToList();
        var report = outs.Select(x => new DeskRow(x.Player.IsAvailable(s.Date) ? $"With {x.Player.AwayWith}" : x.Player.Injury is { } i ? $"{i.Name}: {Days(i.DaysOut(s.Date))}" : "Out", x.Team == s.Away ? x.Player.Name : "", x.Team == s.Home ? x.Player.Name : "")).ToList();
        if (report.Count == 0) report.Add(new("", "Everyone available on both sides", ""));
        var ours = Engine.Lineups.OutOn(us, s.Date);
        int away = Engine.Lineups.OutOn(them, s.Date).Count;
        beats.Add(new("INJURY REPORT", "Who's in, who's out", report, new(host, (ours.Count == 0 ? "A clean bill of health: everyone's available for us." : ours.Count == 1 ? $"{ours[0].Name} is out. Everyone else is good to go." : $"{ours[0].Name} is out, and {ours.Count - 1} more with him.")
            + (away == 0 ? $" {Cap(they)} are at full strength." : $" {Cap(they)} are missing {away}."))));
        // Three keys, from the two rosters, the season's numbers and their plan.
        var stats = InNabl ? Stats : MyStats;
        Player? Best(Team t) => t.Roster.Where(p => p.PlaysFor(t, s.Date)).OrderByDescending(p => stats.GetValueOrDefault(p.Id) is { Games: >= 3 } x && x.TeamId == t.Id ? x.Ppg : -1).ThenByDescending(p => p.CurrentAbility).FirstOrDefault();
        string Ppg(Player p) => stats.GetValueOrDefault(p.Id) is { Games: >= 3 } x ? $" ({x.Ppg:F1} a game)" : "";
        var keys = new List<string>();
        if (Best(us) is { } star) keys.Add($"Feed {star.Name}{Ppg(star)}");
        var danger = ReadOpponent(us, them, s.Date);   // K111 (run 580): the man the Pre-game page names
        if (danger.Scorer is { } d) keys.Add($"Slow down {d.Name}{(danger.Ppg is { } v ? $" ({v:F1} a game)" : "")}");
        double gap = StudioShow.StrengthTonight(us, s.Date, InCollege) - StudioShow.StrengthTonight(them, s.Date, InCollege);
        keys.Add(gap >= 3 ? "Use the depth: our eight are better than theirs" : gap <= -3 ? "Keep it close into the last five minutes" : "Win the start of each half");
        beats.Add(new("THREE KEYS", $"For {we}", keys.Select((k, i) => new DeskRow("", $"{i + 1}. {k}", "", 0, i == 0)).ToList(), new(pal, $"{(keys.Count == 3 ? "Three things" : "Here's what I want")}. {string.Join(". ", keys)}.")));
        // Our prediction: homers, and not on the record.
        double chance = atHome ? s.HomeChance : 1 - s.HomeChance;
        int by = chance >= 0.5 ? Math.Clamp((int)Math.Round(gap * (InCollege ? 0.5 : 0.36)) + 3, 2, 25) : 2;
        string palPick = chance >= 0.25 ? $"{us.Abbreviation} by {by}" : $"{us.Abbreviation} by 1", hostPick = chance >= 0.4 ? $"{us.Abbreviation} by {Math.Max(1, by - 2)}" : "Too close to call";
        var first = new List<DeskRow> { new("", pal.Name, palPick, 0, true) };
        var both = new List<DeskRow> { new("", pal.Name, palPick), new("", host.Name, hostPick, 0, true) };
        beats.Add(new("OUR PREDICTION", "The call", first, new(pal, chance >= 0.25 ? $"{Cap(we)} by {by}. You knew I'd say that." : $"My head says {they}. My heart says {we} by one, and I'm going with my heart.")));
        beats.Add(new("OUR PREDICTION", "The call", both, new(host, chance >= 0.4 ? $"I'm with you: {we}. Tip-off is next." : "I'll say it's closer than people think. Tip-off is next.")));
        return beats;
    }

    // ---------------------------------------------------------------- at the break and after
    private static DeskBeat Local(DeskBeat b, StudioAnalyst host, StudioAnalyst pal) => b.Line is not { } l ? b : b with { Line = l with { Speaker = l.Speaker == StudioShow.HostDesk ? host : pal } };
    private static string Scoreline(GameResult r) => $"{r.Away.Team.Abbreviation} {r.Away.Points} – {r.Home.Team.Abbreviation} {r.Home.Points}";
    private static List<StudioAnalyst> DeskOf(IEnumerable<DeskBeat> beats, bool coach) =>
        new[] { StudioShow.HostDesk, StudioShow.BigMan, StudioShow.Numbers, StudioShow.Guard }.Concat(coach ? new[] { StudioShow.Coach } : Array.Empty<StudioAnalyst>())
            .Concat(beats.Where(b => b.Line != null).Select(b => b.Line!.Speaker)).DistinctBy(a => a.Key).ToList();
    /// <summary>Vern Haskell is on the desk, as before the game: the top league's postseason and the big US holidays.</summary>
    private bool CoachNight(BroadcastNight n) => !InCollege && (InNabl && Phase == SessionPhase.Postseason || !(Abroad && MyLevel == 0) && n.Holiday is { Marquee: true });
    private IReadOnlyList<string> Around(GameResult r, IReadOnlyList<GameResult> played, bool half = false) => InCollege ? HalftimeAround(r.Home.Team, r.Away.Team) : LeagueFinals(r.Home.Team, played, half);
    private DeskBeat AroundWords(DeskBeat b) => !InCollege && b.Kicker == "AROUND COLLEGE" ? b with { Kicker = "AROUND THE LEAGUE", Line = b.Line! with { Text = b.Line.Text.Replace("around the country", "around the league", StringComparison.Ordinal) } } : b;

    public StudioProgram StudioHalftime(GameResult r, double homeChance, Func<Team, (OffensiveSystem system, DefensiveScheme scheme)?>? read, IReadOnlyList<GameResult> played)
    {
        var (home, away) = (r.Home.Team, r.Away.Team);
        var (n, p, local) = StudioNight(home, away, Today);
        var ctx = DeskContextFor(r, final: false);
        var series = StudioSeriesOf(home, away, Today);
        if (!local) ctx = ctx with { Length = DeskShowLength.Full };
        var beats = HalftimeDesk.Build(r, homeChance, local ? null : Around(r, played, half: true), read, ctx).Select(AroundWords).ToList();
        beats[0] = beats[0] with { Title = Scoreline(r) };
        if (!local) return Air(n, p, false, "Halftime Report", beats, DeskOf(beats, CoachNight(n)), home, away, Today, played, series);
        // Your own channel talks about your bench only, and leaves the model's pick to the national desk.
        var (host, pal) = MyLocalDesk(n.Outlet.Name);
        beats = beats.Where(b => b.Kicker != "SECOND HALF" && (b.Kicker != "ADJUSTMENTS" || b.Line!.Text.StartsWith(HumanTeam.FullName + ":", StringComparison.Ordinal)))
            .Select(b => Local(b.Kicker == "ADJUSTMENTS" ? b with { Kicker = "THE SECOND HALF", Title = "What we need" } : b, host, pal)).ToList();
        return Air(n, p, true, $"{Nick(HumanTeam)} Halftime", beats, new[] { host, pal }, home, away, Today, played, series);
    }

    public StudioProgram StudioPostgame(GameResult r, IReadOnlyList<GameResult> played)
    {
        var (home, away) = (r.Home.Team, r.Away.Team);
        var (n, p, local) = StudioNight(home, away, Today);
        var (table, line) = PostgameTable(r);
        var ctx = DeskContextFor(r, final: true) with { Length = DeskShowLength.Full };
        var beats = PostgameDesk.Build(r, table, line, local ? null : Around(r, played), ctx).Select(AroundWords).ToList();
        // K86 (run 502): on a National Cup night "what it means" is the cup, not the standings.
        if (NationalTieToday(home, away) != null)
            beats = beats.Select(b => b.Kicker == "WHAT IT MEANS" ? b with { Title = $"The {NationalCup.Name} now" } : b).ToList();
        else if (OneGameTonight(home, away) is { } one)   // K82 (run 562)
            beats = beats.Select(b => b.Kicker == "WHAT IT MEANS" ? b with { Title = $"The {one.Event} now" } : b).ToList();
        // In the playoffs the final says where the series stands, tonight counted.
        var series = StudioSeriesOf(home, away, Today);
        if (series is { Need: > 1 })
        {
            bool won = r.Winner.Team == home;
            series = series with { Home = series.Home + (won ? 1 : 0), Away = series.Away + (won ? 0 : 1), Games = series.Games.Append((r.Home.Points, r.Away.Points)).ToList() };
            int hi = Math.Max(series.Home, series.Away), lo = Math.Min(series.Home, series.Away);
            string now = hi >= series.Need ? $"{r.Winner.Team.FullName} win the series {hi}-{lo}." : hi == lo ? $"The series is tied {hi}-{lo}." : $"{(series.Home > series.Away ? home : away).FullName} lead the series {hi}-{lo}.";
            beats[0] = beats[0] with { Line = beats[0].Line! with { Text = $"{beats[0].Line!.Text} {now}" } };
        }
        beats[0] = beats[0] with { Title = Scoreline(r) + (ctx.Occasion is "" or "Postseason" ? "" : $" · {ctx.Occasion}") };
        if (local)
        {
            var (host, pal) = MyLocalDesk(n.Outlet.Name);
            return Air(n, p, true, $"{Nick(HumanTeam)} Postgame Live", beats.Select(b => Local(b, host, pal)).ToList(), new[] { host, pal }, home, away, Today, played, series, true, r.Winner.Team == HumanTeam);
        }
        beats.AddRange(PickGrades(r));
        beats.AddRange(VerdictBeats(r));
        return Air(n, p, false, "HSN Postgame", beats, DeskOf(beats, CoachNight(n)), home, away, Today, played, series, true);
    }

    /// <summary>The panel's picks for tonight, judged on the final (they're recorded on Continue).</summary>
    private List<DeskBeat> PickGrades(GameResult r)
    {
        string key = StudioShow.GameKey(r.Date ?? Today, r.Home.Team, r.Away.Team);
        var picks = Media.Studio.Picks.Where(x => x.Key == key).Select(x => (Pick: x, Who: StudioShow.ByKey(x.Analyst) ?? (MonthGuest(x.Date) is { } g && g.Key == x.Analyst ? g : null))).Where(x => x.Who != null).ToList();
        if (picks.Count == 0) return new();
        bool Right(StudioPickRecord x) => x.PickId == r.Winner.Team.Id;
        var rows = picks.Select(x => new DeskRow("", x.Who!.Name, $"{(x.Pick.PickId == r.Home.Team.Id ? r.Home.Team : r.Away.Team).Abbreviation} by {x.Pick.Margin} · {(Right(x.Pick) ? "right" : "wrong")}", Right(x.Pick) ? 1 : -1)).ToList();
        int good = picks.Count(x => Right(x.Pick));
        string say = good == picks.Count ? "The whole desk had it." : good == 0 ? "Nobody on this desk had it. Nobody." : $"{good} of {picks.Count} on the desk had it right.";
        var beats = new List<DeskBeat> { new("GRADING THE PICKS", "Who got it right?", rows, new(StudioShow.HostDesk, say)) };
        if (picks.FirstOrDefault(x => x.Who == StudioShow.Numbers) is { Who: not null } m) beats.Add(new("GRADING THE PICKS", "Who got it right?", rows, new(StudioShow.Numbers, Right(m.Pick) ? "The model was right. I just read it out." : "The model missed. It'll be back tomorrow, and so will I.")));
        return beats;
    }
}
