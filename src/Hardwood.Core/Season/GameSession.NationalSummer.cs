using Hardwood.Core.Engine;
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

    /// <summary>H1051 (bug run B10): your nation's games in the tournament holding the summer, played and to come; empty when none does.</summary>
    public IReadOnlyList<MyGame> MySummerGames() => NationalJobState.SummerHeldOn is not { } from ? Array.Empty<MyGame>()
        : MyNationalGames().Where(g => g.Neutral && g.Date >= from).ToList();

    /// <summary>Your nation's next game day while the tournament holds the summer (null once you're out). Saved: reads no replay.</summary>
    public DateOnly? SummerNextGameDay => InSummerTournament ? NationalJobState.SummerNextDay : null;

    /// <summary>
    /// N3a: your nation's next game in this summer's tournament (the fixture and both sides as they'll play), or null: no national
    /// job, the summer's business isn't done yet, your nation isn't in a tournament this summer, or it has no game left (out, or
    /// the final played). Reads only: the replay's ranking moves are put back. (S3 part 3, run 506: the replay does leave the
    /// tournament's players with the tiredness they carry into that game; it starts them fresh, so every replay leaves the same.)
    /// </summary>
    public CoachedPlay? MyTournamentNext
    {
        get
        {
            var job = NationalJobState;
            if (job.Code is not { } code || Phase != SessionPhase.Offseason || Offseason is not { Phase: OffseasonPhase.Complete }) return null;
            int y = (job.SummerHeldOn ?? Today).Year;
            // Your plan dresses the sides the replay hands back: a change on Tactics or Rotation is a new replay.
            string quick = $"{code}|{y}|{job.Games.Count}|{string.Join(",", job.Picks)}|{string.Join(",", job.CallUp?.Twelve ?? new())}|{Persistence.SaveFile.ToJson(NationalSetupNow)}";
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
        if (MyTournamentNext is not { Next: { } f } p || job.Code is null) return false;
        job.SummerTitle = p.Title;
        if (job.SummerHeldOn == null)
        {
            job.SummerHeldOn = Today;
            job.SummerNextDay = f.Day;
            OpenSummerCallUp(p.Key, p.Title, f.Day); // N2 (run 334): the call-up opens; the twelve are fixed on the first game day
            Post($"{job.Name} at the {p.Title}",
                $"First game: {TournamentOpponent(f, p)}, {f.Day:ddd, MMM d} ({TournamentWhere(f)}). Continue plays one game day at a time: with "
                + "Watch games on you coach it live; off, your assistant does, with your national Tactics, Rotation and captains.", "World");
            return true;
        }
        if (f.Day > Today) Today = f.Day;
        if (FixSummerCallUp() && MyTournamentNext is { Next: { } f2 } p2) { p = p2; f = f2; } // N2: the twelve, then the game
        var r = _sim.Simulate(p.NextHome!, p.NextAway!, Rules.FibaNational, NationalGames.GameSeed(Seed, f), keepLog: true, tiredOn: f.Day);   // S3 part 3 (run 506)
        LastNationalResult = (r, Presentation.CompetitionBrand.National(p.Title));   // run 587
        RecordTournamentGame(p, f, r, live: false);
        return true;
    }

    private string TournamentOpponent(NationalFixture x, CoachedPlay q)
    {
        string code = NationalJobState.Code ?? "";
        return (x.Home == code ? q.NextAway : q.NextHome)?.FullName ?? (x.Home == code ? x.Away : x.Home);
    }

    private static string TournamentWhere(NationalFixture x) =>
        x.Group.StartsWith("Group ", StringComparison.Ordinal) ? x.Group : x.Group.ToLowerInvariant();

    /// <summary>N3a/N3b: keep one of your tournament games (its score and both sides' lines) and tell the coach.</summary>
    private void RecordTournamentGame(CoachedPlay p, NationalFixture f, GameResult r, bool live)
    {
        var job = NationalJobState;
        string code = job.Code!;
        var g = new CoachedGame(f.Key, f.Group, f.Home, f.Away, r.Home.Points, r.Away.Points, f.Day, live) { Lines = CoachedLines(f, r) };
        var box = f.Home == code ? r.Home : r.Away;
        LearnNationalPlan(box);   // before the next game is looked up: its replay dresses your side with the saved plan
        job.Games.Add(g);
        bool won = g.Won(code);
        CountCaps(box);
        var top = box.Lines.Where(l => l.Seconds > 0).OrderByDescending(l => l.Points).ThenBy(l => l.Player.Id).FirstOrDefault();
        var after = MyTournamentNext;
        job.SummerNextDay = after?.Next?.Day;
        string next = after is { Next: { } n } q
            ? $"Next: {TournamentOpponent(n, q)}, {n.Day:ddd, MMM d} ({TournamentWhere(n)})."
            : "That was your last game: the medals and the federation's verdict come when the summer ends (Continue).";
        Post($"{job.Name} {(won ? "beat" : "lost to")} {TournamentOpponent(f, p)} {Math.Max(g.HomePts, g.AwayPts)}-{Math.Min(g.HomePts, g.AwayPts)}",
            $"{p.Title} · {TournamentWhere(f)}. " + (top != null ? $"{top.Player.Name} led {job.Name} with {top.Points} points. " : "")
            + PlanNote(box.Team, f.Day) + next, "World"); // review (run 332): a plan built on the window's twelve is reported here too
    }

    private CoachedPlay? _liveTournament;

    /// <summary>N3b (run 327): the tournament of the national game being played live ("World Cup 2027"), or null.</summary>
    public string? LiveTournamentTitle => _liveTournament?.Title;

    /// <summary>
    /// N3b (run 327): your nation's next tournament game as a live game (watch and coach it on the 2D court), once the summer
    /// holds for it (after the opener). The calendar moves to its day; the game draws the same seed the assistant's would
    /// (<see cref="NationalGames.GameSeed"/>), so nothing else in the world moves. Finish it with <see cref="FinishLiveDay"/>.
    /// Null when there's no game to play (the next Continue then goes on with the summer).
    /// </summary>
    public GameSimulator.LiveGame? BeginTournamentGame()
    {
        _liveTournament = null; _liveNational = null;
        LeaveLiveGame();
        if (NationalJobState.SummerHeldOn == null || Offseason is not { Phase: OffseasonPhase.Complete }) return null;
        if (MyTournamentNext is not { Next: { } f, NextHome: { } home, NextAway: { } away } p) return null;
        if (f.Day > Today) Today = f.Day;
        if (FixSummerCallUp()) // N2 (run 334): the twelve are fixed before the first game
        {
            if (MyTournamentNext is not { Next: { } f2, NextHome: { } h2, NextAway: { } a2 } p2) return null;
            p = p2; f = f2; home = h2; away = a2;
        }
        _liveTournament = p; _liveNational = f;
        return _inPlay = _sim.StartLive(home, away, Rules.FibaNational, NationalGames.GameSeed(Seed, f), tiredOn: f.Day);   // S3 part 3 (run 506)
    }

    /// <summary>N3b: the live tournament game is over: keep it as one of your coached games and save.</summary>
    private bool FinishTournamentGame(GameSimulator.LiveGame live)
    {
        if (_liveTournament is not { } p || _liveNational is not { } f) return false;
        _liveTournament = null; _liveNational = null;
        if (!live.Complete) live.Finish();
        RecordTournamentGame(p, f, live.Result, live: true);
        SaveNow();
        return true;
    }

    /// <summary>N3b (run 327): one row of your group's table while the tournament holds the summer.</summary>
    public sealed record TournamentRow(string Code, string Name, int Won, int Lost, int Diff, bool Mine);

    /// <summary>N3b (run 327): the International page's card for your nation's summer tournament: your group's table so far,
    /// your results and the next game.</summary>
    public sealed record TournamentCard(string Title, string Group, IReadOnlyList<TournamentRow> Table,
        IReadOnlyList<CoachedGame> Results, NationalFixture? Next, string NextOpponent);

    /// <summary>N3b: your nation's tournament as it stands, while the tournament holds the summer (null otherwise). Reads only.</summary>
    public TournamentCard? MySummerTournament
    {
        get
        {
            var job = NationalJobState;
            if (!InSummerTournament || job.Code is not { } code) return null;
            var p = MyTournamentNext;
            int year = (job.SummerHeldOn ?? Today).Year;
            var results = job.Games.Where(g => IsTournamentKey(g.Key) && g.Day.Year == year).OrderBy(g => g.Day).ToList();
            var table = new List<TournamentRow>();
            string group = "";
            if (p?.SoFar is { } rec && rec.Groups.FirstOrDefault(gr => gr.Contains(code)) is { } mine)
            {
                int gi = rec.Groups.IndexOf(mine);
                group = WorldCup.GroupName(gi);
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                // Only games of days before your next game: the same day's later games aren't played yet.
                bool Before(CupGame g) => DateOnly.TryParseExact($"{g.Day} {year}", "MMM d yyyy", inv, System.Globalization.DateTimeStyles.None, out var d)
                    && d < p.Next!.Day;
                // H802 (bug run B8): from the second round on, the table he is (or was last) playing in, with the group game each pair carries over, not the finished group.
                var codes = (IReadOnlyList<string>)mine;
                Func<CupGame, bool> counts = g => g.Round == group && Before(g);
                if ((p.Next!.Group == WorldCup.SecondRound || rec.Games.Any(g => g.Round == WorldCup.SecondRound)) && SecondRoundFour(rec, code) is { Count: 4 } four)
                {
                    codes = four; group = SecondRoundTitle(gi);
                    counts = g => four.Contains(g.Home) && four.Contains(g.Away) && Before(g)
                        && (g.Round == WorldCup.SecondRound || g.Round.StartsWith("Group ", StringComparison.Ordinal));
                }
                var games = rec.Games.Where(counts).ToList();
                var names = rec.Teams.ToDictionary(t => t.Code, t => t.Name);
                // Review (run 327): the tournament's own order (its tiebreaks), so the card agrees with who goes through.
                var order = WorldCup.Table(rec, codes, counts);
                table = order.Select(c =>
                {
                    var own = games.Where(g => g.Home == c || g.Away == c).ToList();
                    int w = own.Count(g => g.Winner == c);
                    int diff = own.Sum(g => g.Home == c ? g.HomePts - g.AwayPts : g.AwayPts - g.HomePts);
                    return new TournamentRow(c, names.GetValueOrDefault(c, c), w, own.Count - w, diff, c == code);
                }).ToList();
            }
            string title = job.SummerTitle ?? p?.Title ?? "";
            return new TournamentCard(title, group, table, results, p?.Next, p?.Next is { } n ? TournamentOpponent(n, p) : "");
        }
    }

    /// <summary>"Second round, groups A and B".</summary>
    private static string SecondRoundTitle(int group) => $"{WorldCup.SecondRound}, groups {(char)('A' + group - group % 2)} and {(char)('B' + group - group % 2)}";

    /// <summary>N3a: your coached games of this summer's tournaments, for the summer's jump (null without a national job).</summary>
    private CoachedPlay? CoachedFor(string kind, int year) =>
        NationalJobState.Code is { } code
            ? new CoachedPlay { Code = code, Key = TournamentKey(kind, year), Games = NationalJobState.Games.ToList() }
            : null;
}
