using Hardwood.Core.Engine;
using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Core.Season;

/// <summary>N2 part 2 (run 587): your nation's game about to be played, as its Pre-game page shows it.</summary>
/// <param name="Game">The game as the pages read one: the day, the opponent, the competition and the round.</param>
/// <param name="Us">Your twelve, dressed with your plan, as the engine will get them.</param>
/// <param name="Stakes">"Group A, game 1 of 3: USA open; the top two go through to the second round."</param>
/// <param name="Chip">What a knockout is for ("WINNER PLAYS FOR GOLD"), or "".</param>
/// <param name="Venue">"Neutral court · QATAR", or the home nation; never an arena's name.</param>
/// <param name="OurForm">Our last senior games (true: won), oldest first; theirs beside it.</param>
/// <param name="OurRest">Days off since our last senior game (null: none in the career); theirs too, a game earlier in this window counted.</param>
/// <param name="TheirPending">Their games earlier in this window: the window's other results come when it is over, so they aren't in the record or the form.</param>
public sealed record NationAhead(NationalFixture Fixture, MyGame Game, Team Us, Team Them, bool Tournament, string Stakes, string Chip, bool Rivals,
    int OurRank, int TheirRank, string OurRecord, string TheirRecord, NationHeadToHead Past, string RecordLine, string LastMet, string Venue, string Channel,
    IReadOnlyList<bool> OurForm, IReadOnlyList<bool> TheirForm, int? OurRest, int? TheirRest, int TheirPending, double OurStrength, double TheirStrength, double Chance,
    CompetitionBrand Brand, BroadcastPackage Look);

/// <summary>
/// N2 part 2 (run 587, <c>claude/usa-depth-plan.md</c>): a national game's match day before the tip, and what comes after it at the horn. Reads
/// only: the sides are built as the live game builds them, nothing is drawn and nothing is saved.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>Your nation's game you would coach if you pressed Continue now: the summer tournament's next, or today's qualifier when your
    /// club is idle or you chose the nation. Null otherwise.</summary>
    public NationalFixture? NationFixtureAhead => Watching || _liveNational != null ? null
        : InSummerTournament ? SummerNextGameDay == null ? null : MyTournamentNext?.Next
        : Phase != SessionPhase.Offseason && MyNationalGameToday is { } f && (!ClubGameToday || CoachesNation(f)) && BothNameTwelve(f) ? f : null;

    private (DateOnly Day, NationalFixture F, bool Yes)? _twelvesCache;
    /// <summary>Both sides can name a twelve today; when one can't, the window's quick result stands and nobody coaches it (<see cref="BeginNationalGame"/>). Once a day.</summary>
    private bool BothNameTwelve(NationalFixture f)
    {
        if (_twelvesCache is { } c && c.Day == Today && c.F == f) return c.Yes;
        var today = NationalTeams.For(this, Today, window: true);
        bool yes = today.Any(t => t.Nation.Code == f.Home) && today.Any(t => t.Nation.Code == f.Away);
        _twelvesCache = (Today, f, yes);
        return yes;
    }

    /// <summary><see cref="NationFixtureAhead"/> with both sides and all that is known before the tip; null too when a side can't name twelve.</summary>
    public NationAhead? NationGameAhead()
    {
        if (NationFixtureAhead is not { } f || NationalJobState.Code is not { } code) return null;
        Team home, away; CoachedPlay? cup = null;
        if (InSummerTournament)
        {
            if (MyTournamentNext is not { NextHome: { } h, NextAway: { } a } p) return null;
            (home, away, cup) = (h, a, p);
        }
        else
        {
            var today = NationalTeams.For(this, Today, window: true);   // as BeginNationalGame dresses them
            if (today.FirstOrDefault(t => t.Nation.Code == f.Home) is not { } h || today.FirstOrDefault(t => t.Nation.Code == f.Away) is not { } a) return null;
            (home, away) = (NationalGames.TeamOf(h, -910_001), NationalGames.TeamOf(a, -910_002));
        }
        // The night's own lines read the live game: they are read as if it had started, and it is put back.
        var (wasTour, wasNational) = (_liveTournament, _liveNational);
        (_liveTournament, _liveNational) = (cup, f);
        try
        {
            bool ours = f.Home == code, neutral = cup != null;
            string opp = ours ? f.Away : f.Home;
            var (us, them) = ours ? (home, away) : (away, home);
            var tape = NationTape(home, away);
            (string Us, string Them) Row(string label) => tape.FirstOrDefault(t => t.Label == label) is { } r ? (ours ? r.Home : r.Away, ours ? r.Away : r.Home) : ("", "");
            var (ur, tr) = Row("World ranking");
            int Rank(string x) => int.TryParse(x, out int n) ? n : 0;
            // The other nations' games of a window are played when it ends: theirs of earlier days have been, but nobody knows the scores yet.
            var pending = new List<DateOnly>();
            if (cup == null && WindowToday() is { } w)
            {
                var teams = NationalTeams.For(this, w.Start);
                var cycle = Qualifying.CycleFor(World.International, w, FibaRanking.Apply(teams, FibaRanking.Current(World.International, teams)), keep: false);
                pending = Qualifying.FixturesOf(cycle, w).Where(x => x.Day < f.Day && (x.Home == opp || x.Away == opp) && x.Home != code && x.Away != code).Select(x => x.Day).ToList();
            }
            string Record(string c)
            {
                if (cup?.SoFar is { } rec)
                {
                    var (w, l, _) = WorldCup.Record(rec, c, _ => true);
                    return w + l == 0 ? "" : $"{w}-{l} here";
                }
                var (qw, ql, _) = QualifyingRecord(f, c);
                return qw + ql == 0 ? "" : $"{qw}-{ql} {(c == opp && pending.Count > 0 ? "before this window" : "in qualifying")}";
            }
            string title = cup != null ? TitleShort(cup.Title) : $"{WindowTarget(f.Key, f.Day)} qualifiers";
            string tip = LiveNationalNight(NationName(code))?.Tip ?? "";
            if (tip.StartsWith(title + ", ", StringComparison.Ordinal)) tip = tip[(title.Length + 2)..];
            if (tip.Length > 0) tip = char.ToUpperInvariant(tip[0]) + tip[1..];
            string chip = NationChip();
            var past = NationRecord(code, opp, f.Day);
            var (margin, sd) = StudioShow.TipLine(home, away, null, college: false, neutral);   // no date: a nation's roster is its twelve (K112)
            double chance = StudioShow.Chance(margin, sd);
            var mine = SeniorMeetings(code, f.Day); var theirs = SeniorMeetings(opp, f.Day);
            int? Rest(IEnumerable<DateOnly> days) => days.DefaultIfEmpty().Max() is var last && last == default ? null : f.Day.DayNumber - last.DayNumber - 1;
            var host = HostLook.Tonight(this, home);
            return new(f, new MyGame(f.Day, them, ours && !neutral, title, f.Group, null, null, null) { Neutral = neutral, Group = NationalJobState.Name }, us, them, cup != null,
                tip, IsRecordChip(chip) ? "" : chip, NationRivals.Are(f.Home, f.Away), Rank(ur), Rank(tr), Record(code), Record(opp), past, RecordLine(past), LastMetLine(past),
                neutral ? "Neutral court" + (host != null ? $" · {host.Place}" : "") : $"In {NationName(f.Home)}", BroadcastTonight(home, away).Code,
                mine.TakeLast(5).Select(m => m.Winner == code).ToList(), theirs.TakeLast(5).Select(m => m.Winner == opp).ToList(), Rest(mine.Select(m => m.Day)), Rest(theirs.Select(m => m.Day).Concat(pending)), pending.Count,
                StudioShow.StrengthTonight(us, null, false), StudioShow.StrengthTonight(them, null, false), ours ? chance : 1 - chance,
                BrandTonight(home, away), NationalPackage(home, away)!);
        }
        finally { (_liveTournament, _liveNational) = (wasTour, wasNational); }
    }

    // ------------------------------------------------------------------------------------------ after the horn
    private (NationalFixture F, int Home, int Away, NationalFixture? Next)? _afterCache;

    /// <summary>Your nation's next game in the live tournament with tonight's score kept (null: it has none). The tournament is replayed from
    /// its own stream with this result in, as the next Continue will play it, and put back as it was. Worked out once a game.</summary>
    private NationalFixture? NextAfter(NationalFixture f, int homePts, int awayPts)
    {
        if (_afterCache is { } c && c.F == f && c.Home == homePts && c.Away == awayPts) return c.Next;
        var job = NationalJobState;
        var cached = _tourCache;
        // With tonight's lines, as the kept game has them: their minutes tire the men who play again.
        var lines = _inPlay is { Complete: true, Result: var r } && r.Home.Team.Abbreviation == f.Home && r.Home.Points == homePts && r.Away.Points == awayPts ? CoachedLines(f, r) : null;
        var g = new CoachedGame(f.Key, f.Group, f.Home, f.Away, homePts, awayPts, f.Day, Live: true) { Lines = lines };
        job.Games.Add(g);
        try
        {
            _tourCache = null;
            var next = MyTournamentNext?.Next;
            _afterCache = (f, homePts, awayPts, next);
            return next;
        }
        finally
        {
            job.Games.Remove(g);
            _tourCache = cached;
        }
    }

    private static List<CoachedLine> CoachedLines(NationalFixture f, GameResult r) => new[] { (r.Home, f.Home), (r.Away, f.Away) }
        .SelectMany(x => x.Item1.Lines.Where(l => l.Seconds > 0).Select(l => new CoachedLine(l.Player.Id, l.Player.Name, x.Item2, l.Points, l.Rebounds, l.Assists, l.Minutes)))
        .ToList();

    /// <summary>What the final board says comes next for your nation after the live game ("v Spain", "Sun, Aug 29 · Semi-final"), or null: none,
    /// or a game you only watch.</summary>
    public (string Head, string Sub)? NationNext(int homePts, int awayPts)
    {
        if (Watching || _liveNational is not { } f || NationalJobState.Code is not { } code) return null;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        if (_liveTournament != null)
        {
            if (f.Group is WorldCup.FinalRound or WorldCup.BronzeRound || NextAfter(f, homePts, awayPts) is not { } n) return null;
            return ($"v {NationName(n.Home == code ? n.Away : n.Home)}", $"{n.Day.ToString("ddd, MMM d", inv)} · {n.Group}");
        }
        return MyNationalWindowGames.FirstOrDefault(g => g.Fixture.Day > f.Day) is { } w
            ? ($"{(w.Home ? "v" : "at")} {w.Opponent}", $"{w.Fixture.Day.ToString("ddd, MMM d", inv)} · {w.Fixture.Group}") : null;
    }

    /// <summary>The last national game your assistant played for you (Simulate on its Pre-game page opens the box score); not saved.</summary>
    public (GameResult Result, CompetitionBrand Brand)? LastNationalResult { get; private set; }
}
