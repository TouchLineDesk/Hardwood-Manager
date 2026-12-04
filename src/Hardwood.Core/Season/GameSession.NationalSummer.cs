using Hardwood.Core.International;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// N3a (run 326, <c>claude/national-team-manager-plan.md</c>): a summer tournament your nation plays is played day by day. Once the
/// summer's business is done (free agency closed), the summer holds while your nation has games left in that summer's World
/// Cup, Olympics or continental championship: each Continue moves the calendar to your next game day and plays it in the full
/// engine with your national Tactics, Rotation and captains (your assistant on the bench), on its own seed
/// (<see cref="NationalGames.GameSeed"/>). Every other game of the tournament is still played from the tournament's own
/// stream at the summer's jump, with your results in place of the engine's (<see cref="CoachedPlay"/>), so a career whose
/// nation isn't in a tournament sees the same world as before.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>The key your coached games of a summer tournament are kept under: "WC2027", "OLY2028", "CONT2029".</summary>
    public static string TournamentKey(string kind, int year) => kind switch
    {
        "Olympics" => $"OLY{year}",
        "Continental" => $"CONT{year}",
        _ => $"WC{year}",
    };

    private static bool IsTournamentKey(string key) => key.StartsWith("WC", StringComparison.Ordinal)
        || key.StartsWith("OLY", StringComparison.Ordinal) || key.StartsWith("CONT", StringComparison.Ordinal);

    /// <summary>True from the day your nation's summer tournament opens on the calendar until the summer's jump.</summary>
    public bool InSummerTournament => NationalJobState.SummerHeldOn != null;

    private (string Quick, CoachedPlay? Play)? _tourCache;

    /// <summary>The name of the summer tournament holding the summer ("World Cup 2027"), or null. Saved: reads no replay.</summary>
    public string? SummerTournamentTitle => InSummerTournament ? NationalJobState.SummerTitle : null;

    /// <summary>Your nation's next game day while the tournament holds the summer (null once you're out). Saved: reads no replay.</summary>
    public DateOnly? SummerNextGameDay => InSummerTournament ? NationalJobState.SummerNextDay : null;

    /// <summary>
    /// N3a: your nation's next game in this summer's tournament (the fixture and both sides as they'll play), or null: no national
    /// job, the summer's business isn't done yet, your nation isn't in a tournament this summer, or it has no game left (out, or
    /// the final played). Reads only: the replay's ranking moves are put back.
    /// </summary>
    public CoachedPlay? MyTournamentNext
    {
        get
        {
            var job = NationalJobState;
            if (job.Code is not { } code || Phase != SessionPhase.Offseason || Offseason is not { Phase: OffseasonPhase.Complete }) return null;
            int y = (job.SummerHeldOn ?? Today).Year;
            // Your plan dresses the sides the replay hands back: a change on Tactics or Rotation is a new replay.
            string quick = $"{code}|{y}|{job.Games.Count}|{string.Join(",", job.Picks)}|{Persistence.SaveFile.ToJson(NationalSetupNow)}";
            if (_tourCache is { } c && c.Quick == quick) return c.Play;
            var newYear = CareerYearStart();
            var h = World.International;
            CoachedPlay? found = null;
            if (WorldCup.EventIn(y) is { } wc && wc.Start < newYear && h.WorldCups.All(w => w.Year != y))
                found = Replay(code, TournamentKey("", y), p => WorldCup.Play(this, y, _sim, p));
            if (found == null && Olympics.EventIn(y) is { } oly && oly.Start < newYear && h.Olympics.All(o => o.Year != y))
                found = Replay(code, TournamentKey("Olympics", y), p => Olympics.Play(this, y, _sim, p));
            if (found == null && FibaCalendar.IsContinentalYear(y) && h.Continentals.All(x => x.Year != y)
                && FibaCalendar.InYear(y).Where(e => e.Kind == FibaEventKind.Continental).Min(e => e.Start) < newYear)
                found = Replay(code, TournamentKey("Continental", y),
                    p => Continentals.Play(this, y, _sim, rec => RankTournament(rec, Continentals.ContinentalK, keepLast: true), p));
            // A game after the new season's first day is left to the jump (a league abroad that opens mid-tournament).
            if (found?.Next is { } f && f.Day >= newYear) found = null;
            _tourCache = (quick, found);
            return found;
        }
    }

    /// <summary>Replay a tournament up to your nation's next game with no result; the ranking it moves on the way is put back.</summary>
    private CoachedPlay? Replay(string code, string key, Action<CoachedPlay> play)
    {
        var p = new CoachedPlay { Code = code, Key = key, Games = NationalJobState.Games.ToList(), StopAtNext = true };
        var h = World.International;
        var ranking = new Dictionary<string, double>(h.Ranking);
        var last = new Dictionary<string, int>(h.LastRanking);
        try { play(p); }
        catch (CoachedPlay.Stop) { }
        finally { h.Ranking = ranking; h.LastRanking = last; }
        return p.Next != null ? p : null;
    }

    /// <summary>
    /// N3a: one step of your nation's summer tournament. The first step opens it (the summer holds; the message says when and whom
    /// you play first); each next step moves the calendar to your next game day and plays it. False when there's nothing to play
    /// (the summer then goes on to the new season).
    /// </summary>
    private bool TournamentStep()
    {
        var job = NationalJobState;
        if (MyTournamentNext is not { Next: { } f } p || job.Code is not { } code) return false;
        job.SummerTitle = p.Title;
        string Opp(NationalFixture x, CoachedPlay q) => (x.Home == code ? q.NextAway : q.NextHome)?.FullName ?? (x.Home == code ? x.Away : x.Home);
        string Where(NationalFixture x) => x.Group.StartsWith("Group ", StringComparison.Ordinal) ? x.Group : x.Group.ToLowerInvariant();
        if (job.SummerHeldOn == null)
        {
            job.SummerHeldOn = Today;
            job.SummerNextDay = f.Day;
            Post($"{job.Name} at the {p.Title}",
                $"First game: {Opp(f, p)}, {f.Day:ddd, MMM d} ({Where(f)}). Your assistant coaches each game with your national Tactics, Rotation "
                + "and captains: set them before you press Continue. Continue plays one game day at a time.", "World");
            return true;
        }
        if (f.Day > Today) Today = f.Day;
        var r = _sim.Simulate(p.NextHome!, p.NextAway!, Rules.FibaNational, NationalGames.GameSeed(Seed, f), keepLog: true);
        var lines = new[] { (r.Home, f.Home), (r.Away, f.Away) }
            .SelectMany(x => x.Item1.Lines.Where(l => l.Seconds > 0)
                .Select(l => new CoachedLine(l.Player.Id, l.Player.Name, x.Item2, l.Points, l.Rebounds, l.Assists, l.Minutes)))
            .ToList();
        var g = new CoachedGame(f.Key, f.Group, f.Home, f.Away, r.Home.Points, r.Away.Points, f.Day, Live: false) { Lines = lines };
        job.Games.Add(g);
        bool won = g.Won(code);
        var box = f.Home == code ? r.Home : r.Away;
        var top = box.Lines.Where(l => l.Seconds > 0).OrderByDescending(l => l.Points).ThenBy(l => l.Player.Id).FirstOrDefault();
        var after = MyTournamentNext;
        job.SummerNextDay = after?.Next?.Day;
        string next = after is { Next: { } n } q
            ? $"Next: {Opp(n, q)}, {n.Day:ddd, MMM d} ({Where(n)})."
            : "That was your last game: the medals and the federation's verdict come when the summer ends (Continue).";
        Post($"{job.Name} {(won ? "beat" : "lost to")} {Opp(f, p)} {Math.Max(g.HomePts, g.AwayPts)}-{Math.Min(g.HomePts, g.AwayPts)}",
            $"{p.Title} · {Where(f)}. " + (top != null ? $"{top.Player.Name} led {job.Name} with {top.Points} points. " : "") + next, "World");
        return true;
    }

    /// <summary>N3a: your coached games of this summer's tournaments, for the summer's jump (null without a national job).</summary>
    private CoachedPlay? CoachedFor(string kind, int year) =>
        NationalJobState.Code is { } code
            ? new CoachedPlay { Code = code, Key = TournamentKey(kind, year), Games = NationalJobState.Games.ToList() }
            : null;
}
