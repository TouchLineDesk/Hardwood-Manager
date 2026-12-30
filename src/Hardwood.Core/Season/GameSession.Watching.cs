using Hardwood.Core.Engine;
using Hardwood.Core.International;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// W1 (run 583, `claude/danny-watch-mode-dec29.md`; Danny: "I also want to be able to view games of teams or countries that I don't
/// control"): watch another NBA club's game, or a World Cup or Olympic game between two other nations. View only.
/// <list type="bullet">
/// <item><b>An NBA game</b> is tonight's own game, on the seed it draws at its place in the day. It is held back as a live game while
/// you watch, and what the day records after it waits with it, so the day is written down in the order it always is.</item>
/// <item><b>A tournament game</b> is a replay: the tournament is played from its own stream at the summer's jump, so the replay stops at
/// the game you picked and hands it over on its own seed. The jump then plays the same one.</item>
/// </list>
/// Nothing of it is saved, and nothing is drawn that a day without it wouldn't draw.
/// </summary>
public sealed partial class GameSession
{
    // ------------------------------------------------------------------------------------------ the NBA, tonight
    /// <summary>One of tonight's NBA games you could watch. <paramref name="Note"/>: its series or cup round, or "".</summary>
    public sealed record WatchGame(Team Home, Team Away, DateOnly Day, string Note);

    /// <summary>Tonight's NBA games that aren't yours, in the order they are played. Empty outside the season.</summary>
    public IReadOnlyList<WatchGame> GamesToWatch
    {
        get
        {
            var list = new List<WatchGame>();
            bool Mine(Team a, Team b) => Employed && (a == HumanTeam || b == HumanTeam);
            void Add(Team home, Team away, string note) { if (!Mine(home, away)) list.Add(new(home, away, Today, note)); }
            if (Phase == SessionPhase.RegularSeason || Phase == SessionPhase.Preseason && Today >= OpeningNight)
            {
                foreach (var g in GamesOn(Today)) Add(g.Home, g.Away, "");
                foreach (var t in Cup?.Ties.Where(t => t.Date == Today && !t.Played) ?? Enumerable.Empty<CupTie>())
                    Add(League.TeamById(t.HomeId), League.TeamById(t.AwayId), $"{NbaCup.Name} {t.Round.ToLowerInvariant()}");
            }
            else if (Phase == SessionPhase.Postseason && Postseason is { Complete: false } ps)
                foreach (var se in ps.PlayingOn(Today))
                {
                    var (home, away) = ps.NextMatchup(se);
                    Add(home, away, se.WinsNeeded > 1 ? $"{se.Round} · Game {se.GameNumber}" : se.Round);
                }
            return list;
        }
    }

    private WatchGame? _watchAsked;
    /// <summary>The game you asked to watch today, or null (it lapses with the day).</summary>
    public WatchGame? WatchAsked => _watchAsked is { } w && w.Day == Today ? w : null;
    /// <summary>Ask for one of tonight's games (null: none after all). <see cref="BeginLiveDay"/> then holds it back.</summary>
    public void AskToWatch(WatchGame? game) => _watchAsked = game;

    /// <summary>A game held back to be watched: where its result goes among the day's, how it is recorded, and what was to be recorded after it.</summary>
    private sealed class HeldGame
    {
        public required GameSimulator.LiveGame Live { get; init; }
        public required int At { get; init; }
        public required Action<GameResult> Record { get; init; }
        public List<Action> After { get; } = new();
        public Series? Series { get; init; }
        public CupTie? Cup { get; init; }
    }
    private HeldGame? _held;
    /// <summary>The NBA game waiting to be watched today, or being watched; null when there is none.</summary>
    public GameSimulator.LiveGame? WatchedGame => _held?.Live;

    private bool Asked(WatchGame? want, Team home, Team away) => want != null && _held == null && want.Home == home && want.Away == away;

    /// <summary>What your own live game left for its recording, while another one is on screen.</summary>
    private (Series? Series, ScheduledGame? Scheduled, (World.WorldCompetition comp, World.Fixture fixture)? World, College.CollegeGame? College, CupTie? Cup, NationalCupTie? NationalCup,
        NationalFixture? National)? _ownNight;

    /// <summary>A game of other teams is on screen, so the pages that read "tonight's game" read that one.</summary>
    public bool Watching { get; private set; }

    /// <summary>The held game goes on screen (after your own, on a night you play too).</summary>
    public void EnterWatch()
    {
        if (_held is not { } held || Watching) return;
        _ownNight = (_liveSeries, _liveScheduled, _liveWorld, _liveCollege, _liveCup, _liveNationalCup, _liveNational);
        (_liveSeries, _liveScheduled, _liveWorld, _liveCollege, _liveCup, _liveNationalCup, _liveNational) = (held.Series, null, null, null, held.Cup, null, null);
        Watching = true;
    }

    /// <summary>The held game is played out if it isn't over, and goes into the day at its place, with what waited for it.</summary>
    private void RecordHeld(List<GameResult> played)
    {
        if (_ownNight is { } own) (_liveSeries, _liveScheduled, _liveWorld, _liveCollege, _liveCup, _liveNationalCup, _liveNational) = own;
        _ownNight = null; Watching = false;
        if (_held is not { } held) return;
        _held = null;
        if (!held.Live.Complete) held.Live.Finish();
        held.Live.EndReads();
        played.Insert(Math.Min(held.At, played.Count), held.Live.Result);
        held.Record(held.Live.Result);
        foreach (var later in held.After) later();
    }

    /// <summary>H997 (run 584): the career is saved during your own game, with another one waiting to be watched after it. The games after that one
    /// are played but wait for it to be written down, and a save would keep what they did to their players without the games themselves. So the
    /// waiting game is played out and the night's games go in, in their order.</summary>
    private void SettleHeld() { if (_held != null && !Watching && _inPlay is { Complete: false }) RecordHeld(new()); }

    /// <summary>The tale of the tape for two NBA clubs, neither of them yours: the season so far, tonight's strength and who is out.</summary>
    public List<TapeRow> WatchTape(Team home, Team away)
    {
        var tape = new List<TapeRow>();
        if (Standings.Has(home) && Standings.Has(away))
        {
            var (h, a) = (Standings[home], Standings[away]);
            tape.Add(new("Record", $"{a.Wins}-{a.Losses}", $"{h.Wins}-{h.Losses}", Math.Sign(h.WinPct.CompareTo(a.WinPct))));
            if (h.Games > 0 && a.Games > 0)
            {
                double For(TeamRecord r) => (double)r.PointsFor / r.Games; double Against(TeamRecord r) => (double)r.PointsAgainst / r.Games;
                tape.Add(new("Points scored", $"{For(a):F1}", $"{For(h):F1}", Math.Sign(For(h).CompareTo(For(a)))));
                tape.Add(new("Points allowed", $"{Against(a):F1}", $"{Against(h):F1}", -Math.Sign(Against(h).CompareTo(Against(a)))));
                tape.Add(new("Point differential", $"{a.PointDiff:+0.0;-0.0;0.0}", $"{h.PointDiff:+0.0;-0.0;0.0}", Math.Sign(h.PointDiff.CompareTo(a.PointDiff))));
            }
        }
        double hs = StudioShow.StrengthTonight(home, Today, college: false), aw = StudioShow.StrengthTonight(away, Today, college: false);
        tape.Add(new("Top-8 strength", $"{aw:F0}", $"{hs:F0}", Math.Sign(hs.CompareTo(aw))));
        int ho = Lineups.OutOn(home, Today).Count, ao = Lineups.OutOn(away, Today).Count;
        tape.Add(new("Out injured", ao.ToString(), ho.ToString(), -Math.Sign(ho.CompareTo(ao))));
        return tape;
    }

    // ------------------------------------------------------------------------------------------ the World Cup and the Olympics
    /// <summary>One game of the summer's tournament, as the replay played it. <paramref name="Mine"/>: your nation's, which you coach.</summary>
    public sealed record SummerGame(int No, string Round, string Home, string HomeName, string Away, string AwayName, DateOnly Day, int HomePts, int AwayPts, bool Mine);
    /// <summary>The summer's World Cup or Olympics. <paramref name="Whole"/>: to the final; else as far as your nation's next game.</summary>
    public sealed record SummerShow(string Title, string Key, WorldCupRecord Record, IReadOnlyList<SummerGame> Games, bool Whole);

    private (string Key, SummerShow? Show)? _showCache;

    /// <summary>
    /// The World Cup or Olympics to be played at this summer's jump, game by game, while the summer stands at its end (null otherwise).
    /// With your nation in it, only the games up to its next one: the rest wait for your result.
    /// </summary>
    public SummerShow? SummerToWatch
    {
        get
        {
            if (Phase != SessionPhase.Offseason || Offseason is not { Phase: OffseasonPhase.Complete }) return null;
            var job = NationalJobState;
            int y = (job.SummerHeldOn ?? Today).Year;
            if (TournamentOf(y) is not { } kind) return null;
            string key = $"{Seed}|{y}|{job.Code}|{job.Games.Count}|" + (job.Code == null ? "" : $"{string.Join(",", job.Picks)}|{string.Join(",", job.CallUp?.Twelve ?? new())}|{Persistence.SaveFile.ToJson(NationalSetupNow)}");
            if (_showCache is { } c && c.Key == key) return c.Show;
            var mine = job.Code is { } code ? new CoachedPlay { Code = code, Key = TournamentKey(kind, y), Games = job.Games.ToList(), StopAtNext = true } : null;
            WorldCupRecord? rec = null;
            Untouched(() => { try { rec = PlayTournament(kind, y, _sim, mine); } catch (CoachedPlay.Stop) { rec = mine!.SoFar; }
                if (rec == null && mine != null) rec = PlayTournament(kind, y, _sim, null); });   // your nation isn't in it
            var show = rec == null || rec.Games.Count == 0 && mine?.Next == null ? null : new SummerShow(rec.Short, TournamentKey(kind, y), rec, rec.Games.Select((g, i) =>
                new SummerGame(i, g.Round, g.Home, rec.NameOf(g.Home), g.Away, rec.NameOf(g.Away), DayOf(g, y), g.HomePts, g.AwayPts, g.Home == job.Code || g.Away == job.Code)).ToList(), mine?.Next == null);
            _showCache = (key, show);
            return show;
        }
    }

    /// <summary>"" (the World Cup) or "Olympics" when one is still to be played before this summer's new season; else null.</summary>
    private string? TournamentOf(int y)
    {
        // Until the clubs' summer closes the calendar is still last season's.
        var newYear = Offseason is { Phase: OffseasonPhase.Complete } ? CareerYearStart() : CareerYearStart().AddYears(1); var h = World.International;
        return WorldCup.EventIn(y) is { } wc && wc.Start < newYear && h.WorldCups.All(w => w.Year != y) ? ""
            : Olympics.EventIn(y) is { } oly && oly.Start < newYear && h.Olympics.All(o => o.Year != y) ? "Olympics" : null;
    }

    private WorldCupRecord? PlayTournament(string kind, int y, GameSimulator sim, CoachedPlay? mine) =>
        kind == "" ? WorldCup.Play(this, y, sim, mine) : Olympics.Play(this, y, sim, mine)?.Olympics;

    private static DateOnly DayOf(CupGame g, int year) =>
        DateOnly.ParseExact($"{g.Day} {year}", "MMM d yyyy", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>A replay leaves its players tired; this puts them back as they were (your own nation's next game reads it).</summary>
    private void Untouched(Action replay)
    {
        var was = InternationalPeople().Values.Select(p => (P: p, p.Tired, p.TiredTip, p.TiredOn)).ToList();
        try { replay(); }
        finally { foreach (var (p, tired, tip, on) in was) (p.Tired, p.TiredTip, p.TiredOn) = (tired, tip, on); }
    }

    private sealed class FoundGame : Exception { }
    private Action? _afterShow;

    /// <summary>One of <see cref="SummerToWatch"/>'s games as a live game to watch: the replay runs up to it and stops, and the game is
    /// played on its own seed by the sides as they stand there. Null when it isn't in the tournament. End it with <see cref="EndSummerGame"/>.</summary>
    public GameSimulator.LiveGame? WatchSummerGame(SummerGame game)
    {
        if (Watching || SummerToWatch is not { } show || game.Mine || !show.Games.Contains(game)) return null;
        int y = show.Record.Year; string kind = show.Key.StartsWith("OLY", StringComparison.Ordinal) ? "Olympics" : "";
        GameSimulator.LiveGame? live = null;
        var people = InternationalPeople().Values.Select(p => (P: p, p.Tired, p.TiredTip, p.TiredOn)).ToList();
        void PutBack() { foreach (var (p, tired, tip, on) in people) (p.Tired, p.TiredTip, p.TiredOn) = (tired, tip, on); }
        var sim = new GameSimulator(_sim.Config);
        sim.BeforeGame = (home, away, rules, seed, day) =>
        {
            if (home.Abbreviation != game.Home || away.Abbreviation != game.Away || day != game.Day) return;
            live = _sim.StartLive(home, away, rules, seed, tiredOn: day);
            throw new FoundGame();
        };
        try { PlayTournament(kind, y, sim, CoachedFor(kind, y)); }
        catch (FoundGame) { }
        catch { PutBack(); throw; }
        if (live == null) { PutBack(); return null; }
        var r = show.Record;
        var soFar = new WorldCupRecord { Year = r.Year, Name = r.Name, Kind = r.Kind, Zone = r.Zone, Host = r.Host, Dates = r.Dates, Teams = r.Teams, Groups = r.Groups, Games = r.Games.Take(game.No).ToList() };
        var (tour, national) = (_liveTournament, _liveNational);
        _liveTournament = new CoachedPlay { Code = game.Home, Key = show.Key, Title = show.Title, SoFar = soFar };
        _liveNational = new NationalFixture(show.Key, game.Round, game.Home, game.Away, game.Day);
        Watching = true;
        _afterShow = () => { if (!live.Complete) live.Finish(); PutBack(); (_liveTournament, _liveNational) = (tour, national); };
        return live;
    }

    /// <summary>The tournament game on screen is over, or left: played out, and everything is as it was before it.</summary>
    public void EndSummerGame()
    {
        if (_afterShow is not { } end) return;
        _afterShow = null; end(); Watching = false;
    }

    /// <summary>The side the night's words are about: your nation, or the home side of a game you only watch.</summary>
    private string? NightCode => Watching ? _liveNational?.Home : NationalJobState.Code;

    /// <summary>The round a side of the watched game plays next (null: it goes home), and whether that can be known yet.</summary>
    private (bool Known, string? Round) NextOf(NationalFixture f, string code)
    {
        if (SummerToWatch is not { } show || show.Games.FirstOrDefault(g => g.Round == f.Group && g.Home == f.Home && g.Away == f.Away) is not { } at) return (false, null);
        var next = show.Games.Skip(at.No + 1).FirstOrDefault(g => (g.Home == code || g.Away == code) && g.Round != f.Group);
        return (next != null || show.Whole, next?.Round);
    }

    // ------------------------------------------------------------------------------------------ a stop in the summer to watch it
    /// <summary>Stop the summer once before its jump when there is a World Cup or Olympics to watch. The app asks for it; the bare
    /// session doesn't stop. Nothing is saved at the stop, so the career goes on as it would have.</summary>
    public bool StopToWatch { get; set; }
    private int _stoppedIn;
    /// <summary>A club's offer is answered before the season: taken while the summer stands here, the club would seem to have changed league.</summary>
    private bool OfferWaiting => LiveVacancies.Any(v => v.Status == "offered");
    /// <summary>"World Cup" or "Olympics" when the summer's last step stops at one, else null. Reads no replay.</summary>
    public string? TournamentThisSummer => Phase == SessionPhase.Offseason && Offseason != null && !OfferWaiting && TournamentOf(Today.Year) is { } kind ? kind == "" ? "World Cup" : kind : null;
    /// <summary>The summer stands before its jump with a tournament to watch.</summary>
    public bool StoppedToWatch { get; private set; }

    private bool WatchStop()
    {
        StoppedToWatch = false;
        if (!StopToWatch || _stoppedIn == League.Season || TournamentOf((NationalJobState.SummerHeldOn ?? Today).Year) == null) return false;
        if (OfferWaiting) return false;
        _stoppedIn = League.Season;
        return StoppedToWatch = SummerToWatch != null;
    }
}
