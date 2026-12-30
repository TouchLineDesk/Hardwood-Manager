using System.Globalization;
using Hardwood.Core.International;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>N2 (run 585): a nation's record against another in this career, with their last meeting (real history when they haven't
/// met in the career yet). <paramref name="Since"/>: the year of their first meeting in the career (0: none).</summary>
public sealed record NationHeadToHead(string Code, string Name, string Opponent, string OpponentName, int Won, int Lost, int Since, NationMeeting? Last, bool Rival)
{
    public int Games => Won + Lost;
}

/// <summary>
/// N2 (run 585, <c>claude/usa-depth-plan.md</c>): two nations' history on the night they meet: the record between them, the last time they
/// met, the USA's named rivals, and a knockout's stakes through the game. Worked out from the saved results of the career's qualifying
/// windows and senior tournaments, so an older save has it too. Words only: nothing is drawn and nothing new is saved.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>Every senior game two nations have played in this career, oldest first; with <paramref name="before"/>, only those
    /// of earlier days.</summary>
    public List<NationMeeting> NationMeetings(string a, string b, DateOnly? before = null) =>
        SeniorMeetings(a, before).Where(m => m.Home == b || m.Away == b).ToList();

    /// <summary>Every senior game of one nation in this career, oldest first.</summary>
    private List<NationMeeting> SeniorMeetings(string code, DateOnly? before)
    {
        var inv = CultureInfo.InvariantCulture;
        var h = World.International;
        var list = new List<NationMeeting>();
        var seen = new HashSet<(DateOnly, string, string)>();
        void Add(DateOnly day, string home, string away, int hp, int ap, string place, bool knockout)
        {
            if (home != code && away != code || before is { } b && day >= b || !seen.Add((day, home, away))) return;
            list.Add(new(day, place, home, away, hp, ap, knockout));
        }
        void Cup(string round, string home, string away, int hp, int ap, string md, int year, string place)
        {
            if (home != code && away != code) return;
            if (DateOnly.TryParseExact($"{md} {year}", "MMM d yyyy", inv, DateTimeStyles.None, out var d)) Add(d, home, away, hp, ap, place, IsKnockout(round));
        }
        foreach (var w in h.Windows)
        {
            if (w.Key.Length < 4 || !int.TryParse(w.Key[..4], NumberStyles.None, inv, out int year)) continue;
            foreach (var g in w.Games) Cup(g.Round, g.Home, g.Away, g.HomePts, g.AwayPts, g.Day, year, $"qualifying for the {w.Target}");
        }
        // The tournament under way, but not when you only watch: its other scores stay hidden until you ask for them (W1).
        foreach (var rec in SeniorRecords(h).Concat(TournamentSoFar is { } now ? new[] { now } : Array.Empty<WorldCupRecord>()))
            foreach (var g in rec.Games) Cup(g.Round, g.Home, g.Away, g.HomePts, g.AwayPts, g.Day, rec.Year, rec.Kind == "Olympic qualifying" ? $"Olympic qualifying in {rec.Year.ToString(inv)}" : PlaceOf(g.Round, rec.Short));
        // Your games of a window or a summer under way: not in the records yet.
        foreach (var g in NationalJobState.Games)
            Add(g.Day, g.Home, g.Away, g.HomePts, g.AwayPts, IsTournamentKey(g.Key) ? PlaceOf(g.Group, TitleShort(NationalJobState.SummerTitle ?? "tournament")) : $"qualifying for the {WindowTarget(g.Key, g.Day)}",
                IsTournamentKey(g.Key) && IsKnockout(g.Group));
        return list.OrderBy(m => m.Day).ToList();
    }

    /// <summary>The live tournament's games before tonight; null outside one, and when you only watch.</summary>
    private WorldCupRecord? TournamentSoFar => Watching ? null : _liveTournament?.SoFar;

    private static bool IsKnockout(string round) => round is Tournament.RoundOf16 or WorldCup.QuarterRound or WorldCup.SemiRound or WorldCup.BronzeRound or WorldCup.FinalRound;

    /// <summary>"the semi-final of the 2027 World Cup", "the group stage of the 2029 AmeriCup".</summary>
    private static string PlaceOf(string round, string tournament)
    {
        string r = round == WorldCup.BronzeRound ? "bronze medal game" : round.StartsWith("Group ", StringComparison.Ordinal) ? "group stage" : round.ToLowerInvariant();
        return $"the {r} of the {YearFirst(tournament)}";
    }

    /// <summary>"World Cup 2027" → "2027 World Cup".</summary>
    private static string YearFirst(string name)
    {
        int at = name.LastIndexOf(' ');
        return at > 0 && name.Length - at == 5 && name[(at + 1)..].All(char.IsAsciiDigit) ? $"{name[(at + 1)..]} {name[..at]}" : name;
    }

    private string NationName(string code) => NationalTeams.ByCode(code)?.Name ?? _liveTournament?.SoFar?.NameOf(code) ?? code;

    /// <summary>One nation's record against another in this career, and their last meeting.</summary>
    public NationHeadToHead NationRecord(string code, string opponent, DateOnly? before = null) => RecordOf(code, opponent, NationMeetings(code, opponent, before));

    private NationHeadToHead RecordOf(string code, string opponent, IReadOnlyList<NationMeeting> games)
    {
        int won = games.Count(m => m.Winner == code);
        return new(code, NationName(code), opponent, NationName(opponent), won, games.Count - won, games.Count == 0 ? 0 : games[0].Year,
            games.Count > 0 ? games[^1] : NationRivals.LastReal(code, opponent), NationRivals.Are(code, opponent));
    }

    /// <summary>The nations a nation has met, for its history page: its named rivals first (met or not), then those it has played most
    /// often, the latest first among equals.</summary>
    public List<NationHeadToHead> NationOpponents(string code, int most = 8)
    {
        var by = new Dictionary<string, List<NationMeeting>>(StringComparer.Ordinal);
        foreach (var m in SeniorMeetings(code, null))
        {
            string o = m.Home == code ? m.Away : m.Home;
            if (!by.TryGetValue(o, out var l)) by[o] = l = new();
            l.Add(m);
        }
        var named = code == NationRivals.Usa ? NationRivals.Named : NationRivals.Are(code, NationRivals.Usa) ? new[] { NationRivals.Usa } : Array.Empty<string>();
        foreach (var r in named) by.TryAdd(r, new());
        return by.Select(kv => RecordOf(code, kv.Key, kv.Value))
            .OrderByDescending(x => x.Rival).ThenByDescending(x => x.Games).ThenByDescending(x => x.Last?.Day ?? DateOnly.MinValue).ThenBy(x => x.Opponent, StringComparer.Ordinal)
            .Take(most).ToList();
    }

    /// <summary>"Last met in the final of the 2027 World Cup: USA won 98-87."; "" when they have never met. A game from before the career is
    /// their last at a World Cup or an Olympics, and says so (they may have met in a continental championship since).</summary>
    public string LastMetLine(NationHeadToHead h) => h.Last is not { } m ? ""
        : m.Real ? $"Last World Cup or Olympic meeting: {m.Place}. {NationName(m.Winner)} won {m.Won}-{m.Lost}."
        : $"Last met in {m.Place}{(m.Place.Contains(m.Year.ToString(CultureInfo.InvariantCulture)) ? "" : $" ({m.Year.ToString(CultureInfo.InvariantCulture)})")}: {NationName(m.Winner)} won {m.Won}-{m.Lost}.";

    /// <summary>"USA lead Serbia 2-1 since 2027" ("… this year" when it all happened this year), "Serbia and USA are level at 1-1 since
    /// 2027"; "" before a second meeting.</summary>
    public string RecordLine(NationHeadToHead h)
    {
        if (h.Games < 2) return "";
        string since = h.Since == Today.Year ? "this year" : $"since {h.Since.ToString(CultureInfo.InvariantCulture)}";
        return h.Won == h.Lost ? $"{h.Name} and {h.OpponentName} are level at {h.Won}-{h.Lost} {since}"
            : h.Won > h.Lost ? $"{h.Name} lead {h.OpponentName} {h.Won}-{h.Lost} {since}" : $"{h.OpponentName} lead {h.Name} {h.Lost}-{h.Won} {since}";
    }

    /// <summary>You are watching two nations who already met in this tournament: its scores stay hidden, so nothing is said of their past
    /// (an older "last meeting" would be wrong).</summary>
    private bool PastHidden => Watching && _liveNational is { } f && _liveTournament?.SoFar is { } rec
        && rec.Games.Any(g => g.Home == f.Home && g.Away == f.Away || g.Home == f.Away && g.Away == f.Home);

    /// <summary>The live national game's two sides before tonight, from the side the night is told from (yours); null when none is live,
    /// or their past stays hidden.</summary>
    public NationHeadToHead? LiveNationRecord => _liveNational is not { } f || NightCode is not { } code || PastHidden ? null
        : NationRecord(code, f.Home == code ? f.Away : f.Home, f.Day);

    /// <summary>The voice's lines before the tip: the rivalry's name, then their record and the last time they met. None for two nations with no past.</summary>
    public List<string> NationTip()
    {
        var lines = new List<string>();
        if (_liveNational is not { } f) return lines;
        if (NationRivals.Line(f.Home, f.Away) is { } rivalry) lines.Add(rivalry);
        if (LiveNationRecord is not { Last: not null } h) return lines;
        string record = RecordLine(h);
        lines.Add((record.Length > 0 ? record + ". " : "") + LastMetLine(h));
        return lines;
    }

    /// <summary>Tonight's knockout as the one-game lines say it (run 562): the second half, five minutes left. Null in a group and in qualifying.</summary>
    public OneGameAtTip? NationKnockout()
    {
        if (_liveNational is not { } f || _liveTournament is not { } p) return null;
        string title = YearFirst(TitleShort(p.Title));
        return f.Group switch
        {
            Tournament.RoundOf16 => new(title, "round of 16 game", "goes to the quarter-finals", "go to the quarter-finals", "the quarter-finals", "goes home", "go home"),
            WorldCup.QuarterRound => new(title, "quarter-final", "plays for a medal", "play for a medal", "the semi-finals", "goes home", "go home"),
            WorldCup.SemiRound => new(title, "semi-final", "plays for gold", "play for gold", "the final", "plays for bronze", "play for bronze"),
            WorldCup.BronzeRound => new(title, "bronze medal game", "takes bronze", "take bronze", "a bronze medal", "finishes fourth", "finish fourth", Title: true),
            WorldCup.FinalRound => new(title, "final", "takes gold", "take gold", "the gold medal", "takes silver", "take silver", Title: true),
            _ => null,
        };
    }

    /// <summary>The voice's line as the second half of a named rivalry starts, outside a knockout (whose stakes come first); null otherwise.</summary>
    public string? NationSecondHalf(string home, string away, int homePts, int awayPts)
    {
        if (_liveNational is not { } f || !NationRivals.Are(f.Home, f.Away)) return null;
        string us = f.Home == NationRivals.Usa ? home : away, them = f.Home == NationRivals.Usa ? away : home;
        if (homePts == awayPts) return $"The second half of {us} against {them}, level at {homePts}.";
        var (lead, by) = homePts > awayPts ? (home, homePts - awayPts) : (away, awayPts - homePts);
        return $"The second half of {us} against {them}, and {lead} lead by {by}.";
    }

    /// <summary>The voice's line after the horn: the last defeat paid back, or how the record stands now. Null for a first meeting.</summary>
    public string? NationAfter(bool homeWon)
    {
        if (_liveNational is not { } f || LiveNationRecord is not { Last: { } last } h) return null;
        string winner = homeWon ? f.Home : f.Away;
        if (last.Winner != winner && last.Knockout) return $"{NationName(winner)} have their own back for {last.Place}";
        if (h.Games == 0) return null;
        bool won = winner == h.Code;
        string line = RecordLine(h with { Won = h.Won + (won ? 1 : 0), Lost = h.Lost + (won ? 0 : 1) });
        return line.Length == 0 ? null : line;
    }

    /// <summary>The chip is a record, which tonight's result changes, not a knockout's stakes.</summary>
    public static bool IsRecordChip(string chip) => chip.Any(char.IsAsciiDigit);

    /// <summary>The score bug's stakes after the round ("WINNER PLAYS FOR GOLD"; in a group both records, "USA 1-0 · SRB 0-1"), or "".</summary>
    public string NationChip()
    {
        if (_liveNational is not { } f || NightCode is not { } code) return "";
        if (_liveTournament is not { } p)
        {
            var (w, l, _) = QualifyingRecord(f, code);
            return w + l == 0 ? "" : $"{code} {w}-{l}";
        }
        string? stakes = f.Group switch
        {
            Tournament.RoundOf16 or WorldCup.QuarterRound => "WIN OR GO HOME",
            WorldCup.SemiRound => "WINNER PLAYS FOR GOLD",
            WorldCup.BronzeRound => "FOR BRONZE",
            WorldCup.FinalRound => "FOR GOLD",
            _ => null,
        };
        if (stakes != null) return stakes;
        if (TournamentSoFar is not { } rec) return "";
        (int W, int L, int D) Of(string c) => f.Group == WorldCup.SecondRound ? SecondRoundRecord(rec, c) : WorldCup.Record(rec, c, g => g.Round == f.Group);
        var (h, a) = (Of(f.Home), Of(f.Away));
        return h.W + h.L + a.W + a.L == 0 ? "" : $"{f.Home} {h.W}-{h.L} · {f.Away} {a.W}-{a.L}";
    }

    /// <summary>The tale of the tape for the live national game: the world ranking, the tournament so far, the eight best men, and the
    /// record between them. Empty when none is live.</summary>
    public List<TapeRow> NationTape(Team home, Team away)
    {
        var tape = new List<TapeRow>();
        if (_liveNational is not { } f) return tape;
        var inv = CultureInfo.InvariantCulture;
        // A tournament's teams carry their rank; a qualifier's are looked up.
        var ranks = _liveTournament?.SoFar is { Teams.Count: > 0 } cup ? cup.Teams.ToDictionary(t => t.Code, t => t.Rank) : NationalTeams.Ranked(this).ToDictionary(t => t.Nation.Code, t => t.Rank);
        int hr = ranks.GetValueOrDefault(f.Home), ar = ranks.GetValueOrDefault(f.Away);
        if (hr > 0 && ar > 0) tape.Add(new("World ranking", $"{ar}", $"{hr}", Math.Sign(ar.CompareTo(hr))));
        if (TournamentSoFar is { } rec)
        {
            (int W, int L, int For) Of(string c)
            {
                var mine = rec.Games.Where(g => g.Home == c || g.Away == c).ToList();
                int w = mine.Count(g => g.Winner == c);
                return (w, mine.Count - w, mine.Sum(g => g.Home == c ? g.HomePts : g.AwayPts));
            }
            var (h, a) = (Of(f.Home), Of(f.Away));
            int hg = h.W + h.L, ag = a.W + a.L;
            if (hg > 0 && ag > 0)
            {
                tape.Add(new("This tournament", $"{a.W}-{a.L}", $"{h.W}-{h.L}", Math.Sign(((double)h.W / hg).CompareTo((double)a.W / ag))));
                double hp = (double)h.For / hg, ap = (double)a.For / ag;
                tape.Add(new("Points scored", ap.ToString("F1", inv), hp.ToString("F1", inv), Math.Sign(hp.CompareTo(ap))));
            }
        }
        double hs = StudioShow.StrengthTonight(home, f.Day, college: false), aw = StudioShow.StrengthTonight(away, f.Day, college: false);
        tape.Add(new("Top-8 strength", aw.ToString("F0", inv), hs.ToString("F0", inv), Math.Sign(hs.CompareTo(aw))));
        var met = NationRecord(f.Home, f.Away, f.Day);
        if (met.Games > 0 && !PastHidden) tape.Add(new("Head to head", $"{met.Lost}", $"{met.Won}", Math.Sign(met.Won.CompareTo(met.Lost))));
        return tape;
    }
}
