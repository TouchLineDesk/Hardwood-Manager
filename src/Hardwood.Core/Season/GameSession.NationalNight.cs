using Hardwood.Core.International;

namespace Hardwood.Core.Season;

/// <summary>
/// N5a (run 337, <c>claude/national-team-manager-plan.md</c>): a national game's night names its stakes, as K48 did for the
/// cup. At the tip: the tournament's round and what it's worth ("Quarter-final: win and France play for a medal; lose and
/// they go home"), or the qualifying group and the record so far. At the final horn: what the result meant ("France go
/// through to the semi-finals; Spain go home", "France win gold"). Words only: reads the live game's fixture and the
/// tournament as the replay left it, and draws nothing.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>N5a: tonight's national game, as the tip and the horn tell it.</summary>
    public sealed record NationalNight(string Tip, string Round, bool Knockout, string Key);

    /// <summary>
    /// N5a: the live national game's stakes before the tip, for your side <paramref name="usName"/> (null when no national
    /// game is live). <paramref name="usName"/> is how the commentary names your nation.
    /// </summary>
    public NationalNight? LiveNationalNight(string usName)
    {
        if (_liveNational is not { } f || NightCode is not { } code) return null;
        if (_liveTournament is { } p)
        {
            string title = TitleShort(p.Title);
            string round = f.Group;
            string? stakes = round switch
            {
                Tournament.RoundOf16 => $"win for the quarter-finals; lose and {usName}'s tournament is over",
                WorldCup.QuarterRound => $"win and {usName} play for a medal; lose and they go home",
                WorldCup.SemiRound => $"win and {usName} play for gold; lose and they play for bronze",
                WorldCup.BronzeRound => "bronze on the line",
                WorldCup.FinalRound => "gold on the line",
                _ => null,
            };
            if (stakes != null) return new NationalNight($"{title}, {round.ToLowerInvariant()}: {stakes}.", round, true, f.Key);
            var rec = p.SoFar;
            if (round == WorldCup.SecondRound)
            {
                int n = rec?.Games.Count(g => g.Round == round && (g.Home == code || g.Away == code)) ?? 0;
                string carried = rec != null ? $"{usName} {SecondRoundRecord(rec, code).W}-{SecondRoundRecord(rec, code).L} with the group game carried; " : "";
                return new NationalNight($"{title}, second round, game {n + 1} of 2: {carried}the top two go to the quarter-finals.", round, false, f.Key);
            }
            if (rec?.Groups.FirstOrDefault(gr => gr.Contains(code)) is { } mine)
            {
                var (w, l, _) = WorldCup.Record(rec, code, g => g.Round == round);
                int total = Math.Max(1, mine.Count - 1);
                string through = f.Key.StartsWith("WC", StringComparison.Ordinal)
                    ? "the top two go through to the second round"
                    : $"{Math.Min(f.Key.StartsWith("OLY", StringComparison.Ordinal) ? 8 : Tournament.KnockoutFor(rec.Teams.Count), rec.Teams.Count)} of {rec.Teams.Count} go through to the knockouts";
                string record = w + l == 0 ? $"{usName} open" : $"{usName} {w}-{l}";
                return new NationalNight($"{title}, {round}, game {w + l + 1} of {total}: {record}; {through}.", round, false, f.Key);
            }
            return new NationalNight($"{title}, {round}.", round, false, f.Key);
        }
        // A qualifying window's game: the group and the record across the cycle so far.
        var (qw, ql, target) = QualifyingRecord(f, code);
        string so = qw + ql == 0 ? $"{usName}'s first qualifier" : $"{usName} {qw}-{ql} so far";
        return new NationalNight($"{target} qualifiers, {f.Group}: {so}.", f.Group, false, f.Key);
    }

    /// <summary>
    /// N5a: what the live national game's result meant, for the call at the final horn (null when none is live). The crown is
    /// the winner's verb for a final ("win gold"), else null.
    /// </summary>
    /// <remarks>N6b (run 433): with the final score (<paramref name="homePts"/>, <paramref name="awayPts"/>), your nation's last
    /// group game (or second-round game) says whether it goes through or goes home, as the tournament will have it.</remarks>
    public (string? Line, string? Crown) LiveNationalResult(bool homeWon, string homeName, string awayName, int? homePts = null, int? awayPts = null)
    {
        if (_liveNational is not { } f || NightCode is not { } code) return (null, null);
        string wc = homeWon ? f.Home : f.Away;
        string w = homeWon ? homeName : awayName, l = homeWon ? awayName : homeName;
        string us = f.Home == code ? homeName : awayName;
        bool weWon = wc == code;
        if (_liveTournament is { } p)
        {
            switch (f.Group)
            {
                case Tournament.RoundOf16: return ($"{w} go through to the quarter-finals; {l} go home", null);
                case WorldCup.QuarterRound: return ($"{w} go through to the semi-finals; {l} go home", null);
                case WorldCup.SemiRound: return ($"{w} will play for gold; {l} play for bronze", null);
                case WorldCup.BronzeRound: return ($"{w} take bronze; {l} finish fourth", null);
                case WorldCup.FinalRound: return ($"{l} take silver", "win gold");
            }
            if (f.Group == WorldCup.SecondRound && p.SoFar is { } sr)
            {
                var (sw, sl, _) = SecondRoundRecord(sr, code);
                int played = sr.Games.Count(g => g.Round == WorldCup.SecondRound && (g.Home == code || g.Away == code));
                if (weWon) sw++; else sl++;
                if (Watching && played + 1 >= 2 && !NextOf(f, code).Known) return ($"{us} finish {sw}-{sl} in the second round", null);   // W1 (run 583)
                if (played + 1 >= 2 && homePts is { } hp && awayPts is { } ap) // N6b: the last second-round game
                    return (GoesThrough(f, hp, ap) is { } next ? $"{us} finish {sw}-{sl} and go through to the {RoundWords(next)}" : $"{us} finish {sw}-{sl} and go home", null);
                return ($"{us} are {sw}-{sl} in the second round", null);
            }
            if (p.SoFar is { } rec && rec.Groups.FirstOrDefault(gr => gr.Contains(code)) is { } group)
            {
                var (gw, gl, _) = WorldCup.Record(rec, code, g => g.Round == f.Group);
                if (weWon) gw++; else gl++;
                if (Watching && gw + gl >= group.Count - 1 && !NextOf(f, code).Known) return ($"{us} finish {gw}-{gl} in {f.Group}", null);
                if (gw + gl >= group.Count - 1 && homePts is { } hp && awayPts is { } ap) // N6b: the last group game
                    return (GoesThrough(f, hp, ap) is { } next ? $"{us} finish {gw}-{gl} in {f.Group} and go through to the {RoundWords(next)}" : $"{us} finish {gw}-{gl} in {f.Group} and go home", null);
                return ($"{us} are {gw}-{gl} in {f.Group}", null);
            }
            return (null, null);
        }
        var (qw, ql, target) = QualifyingRecord(f, code);
        if (weWon) qw++; else ql++;
        return ($"{us} are {qw}-{ql} in {f.Group} qualifying for the {target}", null);
    }

    /// <summary>
    /// N6b (run 433): with tonight's score kept, the round your nation plays next in this tournament (null: it goes home). The
    /// tournament is replayed from its own stream with this result in, as the next Continue will play it, and put back as it was.
    /// </summary>
    private string? GoesThrough(NationalFixture f, int homePts, int awayPts)
    {
        if (Watching) return NextOf(f, f.Home).Round;   // W1 (run 583): the replay knows
        var job = NationalJobState;
        var cached = _tourCache;
        var g = new CoachedGame(f.Key, f.Group, f.Home, f.Away, homePts, awayPts, f.Day, Live: true);
        job.Games.Add(g);
        try
        {
            _tourCache = null;
            return MyTournamentNext?.Next?.Group is { } round && round != f.Group ? round : null;
        }
        finally
        {
            job.Games.Remove(g);
            _tourCache = cached;
        }
    }

    /// <summary>N6b: a round as the horn says it ("second round", "quarter-finals").</summary>
    private static string RoundWords(string round) => round switch
    {
        WorldCup.QuarterRound => "quarter-finals",
        WorldCup.SemiRound => "semi-finals",
        Tournament.RoundOf16 => "round of 16",
        _ => round.ToLowerInvariant(),
    };

    /// <summary>H440 (run 374): one of your nation's games as its box score names it. <paramref name="Latest"/>: your nation's
    /// last game so far, so the record and the next game are after it.</summary>
    public sealed record NationalBox(string Code, string Competition, string Stage, bool Tournament, bool Latest, string Record, string RecordNote, string Next, string NextNote);

    /// <summary>H440: the national game behind a box score, or null when it isn't your nation's. Reads only.</summary>
    public NationalBox? NationalBoxOf(Engine.GameResult r)
    {
        string home = r.Home.Team.Abbreviation, away = r.Away.Team.Abbreviation;
        if (r.Home.Team.Division != "FIBA" || r.Away.Team.Division != "FIBA" || NationalJobState.Code is not { } code || home != code && away != code) return null;
        var job = NationalJobState;
        var g = job.Games.LastOrDefault(x => x.Home == home && x.Away == away && x.HomePts == r.Home.Points && x.AwayPts == r.Away.Points && (r.Date == null || r.Date == x.Day));
        if (g == null) return new(code, "FIBA", "", false, false, "", "", "", "");
        bool latest = ReferenceEquals(g, job.Games[^1]);
        if (IsTournamentKey(g.Key))
        {
            var mine = job.Games.Where(x => x.Key == g.Key).ToList();
            int won = mine.Count(x => x.Won(code));
            var card = latest ? MySummerTournament : null;
            return new(code, TitleShort(job.SummerTitle ?? "FIBA"), g.Group, true, latest, $"{won}-{mine.Count - won}", "in the tournament",
                card?.Next is { } n ? $"v {(n.Home == code ? n.Away : n.Home)}, {n.Day:ddd}" : "Tournament over",
                card?.Next is { } m ? $"{m.Day:MMM d} · {m.Group}" : "The medals come at the summer's end");
        }
        var (w, l, target) = QualifyingRecord(new NationalFixture(g.Key, g.Group, g.Home, g.Away, g.Day), code);
        var next = latest ? MyNationalNextGame : null;
        return new(code, $"{target} qualifiers", g.Group, false, latest, $"{w}-{l}", $"in {g.Group}",
            next != null ? $"{(next.Home || next.Neutral ? "v" : "at")} {next.Opponent.Abbreviation}, {next.Date:ddd}" : "No qualifier drawn", next != null ? $"{next.Date:MMM d} · {next.Competition}" : "The next window comes later");
    }

    /// <summary>N5a (review): a World Cup second-round record as the quarter-final table counts it (<c>WorldCup.Play</c>):
    /// the second round's games plus the group game against the other team from your group that went through.</summary>
    private static (int W, int L, int Diff) SecondRoundRecord(WorldCupRecord rec, string code)
    {
        int gi = rec.Groups.FindIndex(g => g.Contains(code));
        if (gi < 0) return WorldCup.Record(rec, code, g => g.Round == WorldCup.SecondRound);
        var members = new HashSet<string>();
        foreach (int x in new[] { gi, gi % 2 == 0 ? gi + 1 : gi - 1 }.Where(x => x >= 0 && x < rec.Groups.Count))
            members.UnionWith(WorldCup.Table(rec, rec.Groups[x], g => g.Round == WorldCup.GroupName(x)).Take(2));
        return WorldCup.Record(rec, code, g => g.Round == WorldCup.SecondRound
            || (g.Round.StartsWith("Group ", StringComparison.Ordinal) && members.Contains(g.Home) && members.Contains(g.Away)));
    }

    /// <summary>N5a: your nation's qualifying record in this fixture's group, across the cycle's played windows and the
    /// games of this window already kept, and what the cycle qualifies for ("2027 World Cup").</summary>
    private (int W, int L, string Target) QualifyingRecord(NationalFixture f, string code)
    {
        var h = World.International;
        var w = FibaCalendar.InYear(f.Day.Year).Concat(FibaCalendar.InYear(f.Day.Year - 1))
            .FirstOrDefault(e => e.Kind == FibaEventKind.Window && Qualifying.KeyOf(e) == f.Key);
        string target = w != null ? Qualifying.TargetOf(w) : h.Windows.LastOrDefault()?.Target ?? "World Cup";
        int won = 0, lost = 0;
        foreach (var g in h.Windows.Where(x => x.Target == target && x.Key != f.Key).SelectMany(x => x.Games)
                     .Where(g => g.Round == f.Group && (g.Home == code || g.Away == code)))
            if (g.Winner == code) won++; else lost++;
        foreach (var g in NationalJobState.Games.Where(g => g.Key == f.Key && g.Group == f.Group && (g.Home == code || g.Away == code)))
            if (g.Won(code)) won++; else lost++;
        return (won, lost, target);
    }

    /// <summary>"World Cup 2027" from "FIBA Basketball World Cup 2027"; other titles as they are.</summary>
    internal static string TitleShort(string title) =>
        title.StartsWith("FIBA Basketball ", StringComparison.Ordinal) ? title["FIBA Basketball ".Length..] : title;
}
