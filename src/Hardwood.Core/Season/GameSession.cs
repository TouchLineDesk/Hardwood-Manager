using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

public enum SessionPhase { Preseason, RegularSeason, Postseason, Offseason }

/// <summary>One world headline waiting for the weekly digest.</summary>
public sealed record DigestItem(DateOnly Date, string Title, string Line);

public sealed class InboxMessage
{
    public int Id { get; init; }
    public DateOnly Date { get; init; }
    public required string Title { get; init; }
    public required string Body { get; init; }
    public string Category { get; init; } = "News";
    public bool Read { get; set; }
}

/// <summary>
/// A playable career: one human-controlled team in a living league, advanced one day at a time.
/// Owns the calendar, schedule, standings, stats, inbox, postseason and offseason, and saves after every day.
/// </summary>
public sealed partial class GameSession
{
    private readonly Rng _rng;
    private readonly GameSimulator _sim;
    private int _nextMessageId = 1;

    public League League { get; }
    /// <summary>Every competition outside the NABL (decision #38), played on the same calendar.</summary>
    public World.GameWorld World { get; }
    /// <summary>Leagues that get the full match engine when the player doesn't choose (the Euro Elite League).</summary>
    public static readonly string[] DefaultFullSim = { Hardwood.Core.World.Competitions.Elite };
    private readonly bool _worldGenerated;
    public Team HumanTeam { get; private set; }
    /// <summary>You (decision #70).</summary>
    public Jobs.Coach Coach { get; set; } = new();
    /// <summary>The name pack this career's clubs wear ("Real world 2025-26 (applied Nov 11, 2026)"), or null for the fictional names.</summary>
    public string? NamePackApplied { get; set; }
    /// <summary>Run 376: this load turned an older career's tier 2 into the G League (not saved).</summary>
    internal bool GLeagueJoined { get; private set; }
    /// <summary>Your job: employed, board confidence, expectations, open jobs (decisions #71-74).</summary>
    public Jobs.JobState Job { get; set; } = new();
    public bool Employed => Job.Employed;
    /// <summary>The team you control right now, or null while you're out of work (computer runs every team).</summary>
    public int? ControlledTeamId => Job.Employed ? HumanTeam.Id : null;
    public DateOnly Today { get; private set; }
    public SessionPhase Phase { get; private set; }
    public SaveFile? Save { get; set; }

    public List<ScheduledGame> Schedule { get; private set; } = new();
    public Dictionary<int, GameResult> Results { get; } = new();          // by schedule index
    public Standings Standings { get; private set; }
    public Dictionary<int, PlayerSeasonStats> Stats { get; private set; } = new();
    public List<InboxMessage> Inbox { get; } = new();
    public Postseason? Postseason { get; private set; }
    /// <summary>The season's playoff series with their games: the live bracket, or, after a reload in the summer, the series
    /// as saved (review #14 bug #4: the summer forgot the playoff games, 98 → 82 on the schedule).</summary>
    public IReadOnlyList<Series> PlayoffSeries => Postseason?.Series ?? (IReadOnlyList<Series>)_pastPlayoffs;
    private List<Series> _pastPlayoffs = new();
    public Offseason? Offseason { get; private set; }
    public List<TradeProposal> TradesThisSeason { get; } = new();
    /// <summary>All-Star selections and game result for the current season, once February arrives.</summary>
    public SeasonAwards? Midseason { get; set; }
    public DateOnly AllStarDate => new(League.Season + 1, 2, 14);
    /// <summary>A fresh seed for the RNG on reload, so a loaded game doesn't replay the same future.</summary>
    public ulong NextRngSeed => _rng.NextULong();
    /// <summary>The seed a save writes: drawn from the stream, which then restarts from it, so the career plays on exactly as
    /// it would after loading that save (K30, run 178).</summary>
    internal ulong SaveRngSeed() { var x = _rng.NextULong(); _savedSeed = x; return x; }
    private ulong? _savedSeed;
    /// <summary>After every write of a save has gone through: restart the streams from the seeds that save wrote (a save
    /// that fails partway leaves them as they were).</summary>
    private void RestartStreamsFromSave()
    {
        if (_savedSeed is { } x) _rng.Reseed(x);
        _savedSeed = null;
        World.RestartFromSave();
        PutPlayersInSavedOrder();
    }

    /// <summary>
    /// Run 185: a load reads players by id, so every roster, the free-agent pool, the retired list and the draft and
    /// recruiting classes come back in id order, while a career that just saved kept them in the order they were added.
    /// Choices that break ties by list order (free agency's best fit, the draft board) then differed after a reload
    /// (found by a summer save in a college career). After a save goes through, the live lists take the order a load
    /// gives them. No random numbers.
    /// </summary>
    private void PutPlayersInSavedOrder()
    {
        // Sorted only when out of order: List.Sort bumps the list's version even when nothing moves, which would break any
        // loop over these lists that saves part-way (review, run 185).
        static void ById(List<Player> list)
        {
            for (int i = 1; i < list.Count; i++)
                if (list[i - 1].Id > list[i].Id) { list.Sort((a, b) => a.Id.CompareTo(b.Id)); return; }
        }
        foreach (var t in League.Teams) ById(t.Roster);
        ById(League.FreeAgents);
        ById(League.Retired);
        if (Phase == SessionPhase.Offseason && Offseason != null) ById(Offseason.Prospects);
        // H201 (run 198): a load reads each competition's clubs in id order too, while promotion and relegation (and a new
        // world's pyramid) leave them in the order they joined. The world steps every club in list order, drawing as it
        // goes, so a career saved after a summer of moves and the same career reloaded developed and signed different
        // players abroad, then drew a different college schedule and recruiting at the next season's start.
        // The NBA's own team list the same: a promoted club joins it at the end, and a load reads it in id order.
        static void TeamsById(List<Team> list)
        {
            for (int i = 1; i < list.Count; i++)
                if (list[i - 1].Id > list[i].Id) { list.Sort((a, b) => a.Id.CompareTo(b.Id)); return; }
        }
        TeamsById(League.Teams);
        foreach (var c in World.Competitions) TeamsById(c.Clubs);
        // Staff too (run 198's review): a load reads them by id, while hires and releases join the end of the live lists,
        // and the summer's staff step draws for each in list order and breaks ties by it.
        static void StaffById(List<Staff> list)
        {
            for (int i = 1; i < list.Count; i++)
                if (list[i - 1].Id > list[i].Id) { list.Sort((a, b) => a.Id.CompareTo(b.Id)); return; }
        }
        StaffById(League.FreeStaff);
        foreach (var t in League.Teams.Concat(World.Clubs)) StaffById(t.Staff);
        if (World.College is { } college) foreach (var t in college.Programs) StaffById(t.Staff);
        foreach (var t in World.Clubs) ById(t.Roster);
        if (World.College is { } cw)
        {
            foreach (var t in cw.Programs) ById(t.Roster);
            ById(cw.Prospects);
        }
    }
    /// <summary>Back to the start of the session's and the world's streams (their seeds as loaded).</summary>
    private void RestartStreams() { _rng.Reseed(_rng.Seed); World.RestartStream(); }
    public bool TradeDeadlinePassed => Phase != SessionPhase.RegularSeason && Phase != SessionPhase.Preseason || Today > TradeDeadline;

    public DateOnly OpeningNight => OpeningNightOf(League.Season);
    public static DateOnly OpeningNightOf(int season) => new(season, 10, 21);
    public DateOnly TradeDeadline => new(League.Season + 1, 2, 6);
    public ulong Seed { get; }

    public GameSession(League league, Team humanTeam, ulong seed, SaveFile? save = null, EngineConfig? engine = null, ulong? rngState = null,
                       World.GameWorld? world = null)
    {
        League = league; HumanTeam = humanTeam; Seed = seed; Save = save;
        Names.Brand.Real = Hardwood.Core.RealWorld.RealWorldData.IsReal(league); // a loaded career wears its own world
        // A save from before the world existed (or a test) gets one built around its NABL; it catches up on load.
        _worldGenerated = world == null;
        World = world ?? Hardwood.Core.World.GameWorld.Generate(league, seed, DefaultFullSim, new DateOnly(league.Season, 10, 1), expandTop: false);
        World.BarredFromManaged = BarredFromYou;   // H338 (run 407)
        // Run 217 (K5): an older save's made-up clubs abroad become the real ones (a new world already has them).
        if (Names.Brand.Real) Hardwood.Core.World.RealClubs.Rename(World, League.Teams);
        // Run 376: an older career's made-up tier 2 clubs become the G League teams (a new world already has them).
        if (Names.Brand.Real) GLeagueJoined = Hardwood.Core.World.GLeagueClubs.Place(World, League).Count > 0;
        _rng = new Rng(rngState ?? (seed ^ 0x5E5510));
        _sim = new GameSimulator(engine);
        Standings = new Standings(league);
        Today = OpeningNight.AddDays(-7);
        Phase = SessionPhase.Preseason;
        // The human team is run by hand. A new career (or a save from before tactics were saved) starts from the
        // assistant's setup: the system and scheme that suit the roster, everyone in his best role.
        // A loaded career (it brings its random state) keeps its tactics as saved: Auto there means you delegated
        // tactics on the Staff page, and the load mustn't switch that off (review #14, the bug finder).
        World.SyncFitLevels();   // H517 review: the opening setup of a club abroad reads its own league's fits
        if (HumanTeam.Tactic.Auto && rngState == null) CoachAi.AssistantSetup(HumanTeam, InCollege);
        SyncAssistantEye();   // run 350: your assistant plans your games (his Coaching rating decides how often he misreads)
        // H312/H291 (run 500): every owner and athletic director in one pass (names by country, none shared).
        Jobs.Board.EnsureOwnersAndCoaches(League, World, seed);
        // Club money (decision #88): new careers, and saves from before the money model, get budgets now.
        var moneyRng = new Rng(seed ^ 0x4D4F4E4559UL);
        Budgets.Initialize(League.Teams, 1, moneyRng);
        foreach (var c in World.Competitions.Where(c => c.Clubs.Count > 0)) Budgets.Initialize(c.Clubs, c.Profile.SalaryScale, moneyRng);
        HumanTeam.Coach = Coach;
        // College programs get athletic directors (the board's role) and coaches' names (C2, #168).
        // (College programs' athletic directors are drawn above with the rest, C2 #168.)
        // H203 and slice 9 (run 200): a new career's benches each have their own coach, and his past.
        if (rngState == null) UniqueBenches(seed);
        // Slice 11 (run 202): every rostered college player's origin (a new career; an older save's first load). No random draw.
        World.College?.EnsureOrigins();
        RefreshInternationalMoods(); // I5 (run 213): derived from the saved tournaments, never saved
        if (Abroad) EnsureStaff(HumanTeam);
        Job.HiredOn = Today; Job.HiredSeason = league.Season;
        Job.Current ??= Jobs.Board.NextExpectations(ContextOf(HumanTeam), HumanTeam, league.Season, null, MyLeagueKey, MyLevel, 0, PromotionPlayoffFor(HumanTeam), TopLeagueDrops(),
            tier2Playoff: UsaPyramid.PlaysPromotion(World, League));   // K99 (run 554)
        var savedCup = league.Cup.Current;
        BuildSeason();
        // Run 223: a loaded career keeps the cup it saved (an older save has none this season), not the one drawn for the
        // schedule built here, which the load replaces.
        if (rngState != null) League.Cup.Current = savedCup;
    }

    /// <summary>Start a new career (out of work when <paramref name="outOfWork"/>: run 460; without the leagues in <paramref name="leftOut"/>: run 461). Every career is a real-world one since v0.74.0 (D61 B, #478): the NBA's real teams,
    /// players and history and the real Division I on top of the generated lower tiers, clubs abroad and college players.
    /// <paramref name="assistantRuns"/>: your assistant runs the games from day one (run 582; the start screen asks for it), at your first club when you start out of work.</summary>
    public static GameSession NewGame(ulong seed, int humanTeamId, string? savePath, int season = 2026, IEnumerable<string>? fullSim = null, Jobs.Coach? coach = null,
        Names.NamePack? names = null, bool outOfWork = false, IEnumerable<string>? leftOut = null, bool assistantRuns = false)
    {
        var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, season, fullSim ?? DefaultFullSim);
        // Run 460's out-of-work start gives the club its own (real) coach back: read it before the draw below fills empty benches.
        string realCoach = (league.Teams.FirstOrDefault(t => t.Id == humanTeamId) ?? world.TeamById(humanTeamId))?.CoachName ?? "";
        // H312/H291 (run 500, review): owners are drawn on the whole world before any league is left out or a club renamed, as
        // the start screen draws them, so the names the team step showed are the career's (no name clashes differently).
        Jobs.Board.EnsureOwnersAndCoaches(league, world, seed);
        // Run 461: the leagues abroad the coach left out go now, after the whole world is drawn (the rest is unchanged).
        // The club picked keeps its league, even when it is only where an out-of-work start looked from.
        if (leftOut != null) world.LeaveOut(leftOut, humanTeamId);
        // A name pack renames the clubs before anything is written about them (the welcome, the first news).
        names?.ApplyToClubs(league, world);
        var team = league.Teams.FirstOrDefault(t => t.Id == humanTeamId) ?? world.TeamById(humanTeamId)
                   ?? throw new ArgumentException($"No club with id {humanTeamId}.", nameof(humanTeamId));
        var session = new GameSession(league, team, seed, savePath != null ? new SaveFile(savePath) : null, world: world);
        if (coach != null) { session.Coach = coach; session.HumanTeam.Coach = coach; }
        session.HumanTeam.CoachName = session.Coach.Name;
        session.Coach.SeasonLogFromStart = true; session.MarkSeasonStart();
        session.Today = session.CareerYearStart();
        if (names != null) session.NamePackApplied = $"{names.Name} (applied {session.Today:MMM d, yyyy})";
        session.Job.HiredOn = session.Today;
        // A college coach starts with his assistant using any recruiting hours he leaves unspent (C3, #176).
        if (session.InCollege) session.Delegated.Recruiting = true;
        session.SeedRealAlumni(); // K12b (run 137): a real program's NBA alumni from day one
        session.RefreshProPitch(); // CP3: the pitch (a real program's alumni count from day one)
        session.SeedDayOneMoods(); // H683 (run 520): squads that played together last season start as one
        session.PlayWorld(session.Today.AddDays(-1));
        if (outOfWork)
        {
            // Run 460: a career that starts without a team. The team picked is only where the world was looked at from.
            session.StartOutOfWork(realCoach);
            session.Delegated.Games = assistantRuns;   // run 582: he takes them at the club that hires you
            // Review: written after the hand-back, so it doesn't explain the anchor's league as "yours".
            if (!session.InCollege) session.Post("About this world", session.ProWorldNoteBody(), "Board");
            else if (session.LeftOutLine() is { } gone) session.Post("About this world", gone, "Board");   // run 461 (review)
            session.SaveNow();
            return session;
        }
        // H195 (run 182): the inbox lists the newest first, so the hand-back's news goes in before the goal and the Welcome,
        // and the Welcome leads ("1 recruit has reopened his recruitment" sat on top of it).
        session.HandBackOnHire();
        if (assistantRuns) session.HandOverGames();   // run 582: before the Welcome, which says so
        // K45 (run 224): the pro Welcome is short (the goal, the first opponent, the champions); where the data comes from
        // has its own message underneath it.
        if (!session.InCollege) session.Post("About this world", session.ProWorldNoteBody(), "Board");
        session.PostExpectations();
        // K26 (run 179): a college coach's first day is written for a college coach, not a GM.
        session.Post("Welcome to the job", session.InCollege ? session.CollegeWelcomeBody() : session.ProWelcomeBody(), "Board");
        session.SaveNow();
        return session;
    }

    // ------------------------------------------------------------------------------------------
    private void BuildSeason()
    {
        // Run 223: the in-season cup's groups (from last season's table, before it is cleared) and their nights.
        var groups = NbaCup.Fits(League) ? NbaCup.Draw(League, CupRank()) : null;
        // Run 497: the National Cup's NBA weeks keep their Wednesday to Friday free of league games.
        var rest = NationalCup.Fits(World) && League.Teams.Count == NationalCup.ClubsPerTier ? NationalCup.NbaRestDays(League.Season) : null;
        Schedule = ScheduleBuilder.Build(League, OpeningNight, _rng, groups == null ? null : NbaCup.Plan(League, League.Season, groups), rest);
        League.Cup.Current = groups == null ? null
            : new CupSeason { Season = League.Season, Groups = groups, GroupGames = NbaCup.GroupGameIndices(Schedule, League.Season, groups) };
        Results.Clear();
        Standings = new Standings(League);
        Stats = new Dictionary<int, PlayerSeasonStats>();
        Postseason = null;
        _pastPlayoffs = new();
        Offseason = null;
        TradesThisSeason.Clear();
    }

    public IEnumerable<ScheduledGame> GamesOn(DateOnly date) => Schedule.Where(g => g.Date == date);
    public ScheduledGame? NextHumanGame => Schedule.FirstOrDefault(g => g.Date >= Today && (g.Home == HumanTeam || g.Away == HumanTeam) && !Results.ContainsKey(g.Index));
    public IEnumerable<(ScheduledGame game, GameResult result)> HumanResults =>
        Schedule.Where(g => (g.Home == HumanTeam || g.Away == HumanTeam) && Results.ContainsKey(g.Index)).Select(g => (g, Results[g.Index]));
    public Series? HumanSeries => Postseason?.Series.LastOrDefault(s => s.Higher == HumanTeam || s.Lower == HumanTeam);


    public string DescribeSide(IEnumerable<Player> players, IEnumerable<DraftPickAsset> picks)
    {
        var parts = players.Select(p => p.Name).Concat(picks.Select(p => p.Describe(id => League.TeamById(id).Abbreviation))).ToList();
        return parts.Count == 0 ? "nothing" : string.Join(", ", parts);
    }

    private static string Ordinal(int n) => n % 100 is 11 or 12 or 13 ? $"{n}th" : (n % 10) switch { 1 => $"{n}st", 2 => $"{n}nd", 3 => $"{n}rd", _ => $"{n}th" };
}
