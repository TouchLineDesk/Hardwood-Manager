using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>Saving and loading the career. (Moved out of GameSession.cs; no logic changes.)</summary>
public sealed partial class GameSession
{
    // ------------------------------------------------------------------------------------------
    /// <summary>How often the day loop saves on its own (D74 B, #635): every 7 game days, plus every phase change.</summary>
    public const int SaveEveryDays = 7;

    /// <summary>The game date of the last save (default when this session has never saved).</summary>
    public DateOnly LastSaved { get; private set; }
    /// <summary>The wall-clock time of the last save, for Settings' note.</summary>
    public DateTime LastSavedAt { get; private set; }
    private SessionPhase _lastSavedPhase;
    /// <summary>Raised after every save (the top bar's "Saved Nov 3" line listens).</summary>
    public event Action? Saved;

    /// <summary>The end of a day (D74 B, #635): save when a week has passed since the last save or the phase has
    /// changed (preseason, regular season, playoffs, the summer); otherwise only keep the head-to-head book current.
    /// Your own decisions (trades, signings, staff, talks, tactics) still save at once through <see cref="SaveNow"/>.</summary>
    private void SaveIfDue()
    {
        bool due = Save != null && (LastSaved == default || Phase != _lastSavedPhase || Today.DayNumber - LastSaved.DayNumber >= SaveEveryDays);
        if (due) SaveNow();
        else { SyncHeadToHead(); NoteCampus(); }
    }

    /// <summary>Saves the whole career now: after every offseason step and decision of yours, at phase changes, every
    /// 7 days, on Settings' Save now, and when you go to the main menu or close the window (D74 B).</summary>
    public void SaveNow()
    {
        if (Save != null) SettleHeld();   // H997 (run 584)
        SyncHeadToHead(); // the day's results into the head-to-head book (#529)
        NoteCampus();   // visual run V13
        SettleFreedBids();
        if (Save == null) return;
        // Run 185: the world's headlines wait in World.News until the next day or summer step drains them, and they aren't
        // saved. A save made between (the summer's steps) lost them, so the reloaded career's digest was a story short.
        // Move them into the digest, which is saved, as the next drain would. H1029 (run B5): college's own too (a Hall of Fame day,
        // told after the day's news has gone out).
        World.TakeCollegeNews();
        if (World.News.Count > 0)
        {
            foreach (var (title, body) in World.News) PostWorld(title, body);
            World.News.Clear(); World.CollegeTitles.Clear();
        }
        HealDuplicatePlayers();
        CommitNationalSide(); // N1 (run 323): the national side's edits into the save
        CommitU23Side(); // run 421: and the U23 side's
        KeepOutsideNumbers();
        LastSaved = Today; LastSavedAt = DateTime.Now; _lastSavedPhase = Phase;
        // A college program you coach keeps its staff in the save like a club abroad (C2).
        var clubs = World.Clubs.Concat(World.College?.Programs.Where(t => t.Staff.Count > 0) ?? Enumerable.Empty<Team>());
        // P1b (run 258): the last two saves are kept next to the file (bak1, bak2), rotated once per in-game day. A failed
        // rotation is logged and never stops the save.
        SaveBackups.Rotate(Save.Path, Today);
        // P1 (run 256): the five stores as one transaction, so a crash mid-save leaves the previous save whole.
        void Write() => Save.SaveAll(this, Stats.Values, Phase == SessionPhase.Offseason ? Offseason?.Prospects : null, World.Players, clubs, World.College?.Players);
        if (_inPlay != null) _inPlay.WithOwnPlans(Write); else Write();
        RestartStreamsFromSave(); // K30 (run 178); only after the commit
        Saved?.Invoke();
    }

    /// <summary>
    /// Bug hunt H28 (run 75): a player in the free-agent pool and on a roster at once made every later save fail
    /// ("UNIQUE constraint failed: player.id"), losing everything played after it. Before each save, anyone on a roster
    /// (here, abroad or in college) leaves the pool, and the pool lists each player once. No random numbers.
    /// Returns how many entries were dropped.
    /// </summary>
    public int HealDuplicatePlayers()
    {
        var placed = new HashSet<int>(League.Teams.SelectMany(t => t.Roster).Select(p => p.Id));
        foreach (var p in World.Players) placed.Add(p.Id);
        if (World.College?.Programs is { } programs) foreach (var p in programs.SelectMany(t => t.Roster)) placed.Add(p.Id);
        var seen = new HashSet<int>();
        int before = League.FreeAgents.Count;
        League.FreeAgents.RemoveAll(p => placed.Contains(p.Id) || !seen.Add(p.Id));
        return before - League.FreeAgents.Count;
    }

    /// <summary>Run 350: the team you coach carries your assistant's eye (<see cref="CoachAi.AssistantEye"/>); out of work
    /// nobody does. Not saved: set at the start, on a load and with every job you take or leave.</summary>
    internal void SyncAssistantEye()
    {
        foreach (var t in League.Teams) if (t != HumanTeam) t.Eye = null;
        HumanTeam.Eye = Job.Employed ? new CoachAi.AssistantEye(AssistantEyeSeed) : null;
        SyncTreeLeans();   // career ties step 6: the benches of your tree lean to your system (and yours never does)
        World.SyncFitLevels();   // H517 (run 410): each club's fits against its own league's rotations (not saved)
        if (Phase == SessionPhase.RegularSeason) MarkCoasting(Today);   // H616 (run 464): not saved, so a reload marks today again
    }

    /// <summary>H437 (run 374): the normal pace where <paramref name="team"/> plays (a national team: the NBA's, as every nation's is).</summary>
    public double PaceNormalOf(Team team) =>
        World.College?.Programs.Contains(team) == true ? Paces.College
        : League.Teams.Contains(team) || World.LeagueOf(team) == null ? Paces.Nba : Paces.Elsewhere;

    /// <summary>H437: on a load and in a new job, a pace your league has no step for becomes its normal: a relegated NBA club's
    /// old 99, and the "Normal" (99) an assistant was handed before run 374.</summary>
    private void SettlePace()
    {
        if (!Employed) return;
        var t = HumanTeam.Tactic; double normal = PaceNormalOf(HumanTeam);
        Paces.Move(t, normal, normal);   // the kept set-up and the presets too
        if (t.AssistantPlans && t.Own != null && t.Pace == Paces.Nba) t.Pace = normal;
    }

    /// <summary>Run 350: the seed of your assistant's dice (the career's seed, salted; never the game's own stream).</summary>
    internal ulong AssistantEyeSeed => Seed ^ 0xA5515A47E7E50000UL;

    public static GameSession Load(string path)
    {
        var save = new SaveFile(path);
        // The made-up world was removed in v0.74.0 (D61 B, #478): an NABL career says so instead of loading (and isn't upgraded).
        if (save.PeekLeagueName() is { } top && top != Hardwood.Core.RealWorld.RealWorldData.LeagueName)
            throw new InvalidOperationException(Hardwood.Core.RealWorld.RealWorldData.MadeUpSaveMessage);
        var league = save.Load();
        // The world's league names (D44) and the lower tiers' division labels follow the career's world as it loads.
        Names.Brand.Real = Hardwood.Core.RealWorld.RealWorldData.IsReal(league);
        var world = save.LoadWorld(league, save.LoadedOverseas, save.LoadedCollege);
        var session = save.LoadSession(league, world);
        save.LoadPeople(session);
        save.LoadCareer(session);
        session.RestoreOutsideNumbers();   // run 537
        session.SyncAssistantEye();   // run 350: out of work, the old club is the computer's again
        session.SettlePace();
        session.SyncAcademics(); // CS7 part 2c (run 175): ineligible players and study-hall hours from the program's books
        session.SyncWindowDuty(); // run 471: who is away with his national team (the saved window record)
        session.ClearCollegeRequests(); // Danny, Nov 22: no college transfers (old saves may carry "thinking of transferring")
        session.CatchUpWorld();
        session.FixStaffPay();
        session.SeedRealAlumni(); // K12b: saves from before v0.125.0 get the real alumni once
        session.RefreshProPitch(); // CP3: the pitch isn't saved; it's read from the alumni
        session.LastSavedAt = File.Exists(path) ? File.GetLastWriteTime(path) : DateTime.Now;
        // K30 (run 178): the steps above may draw from the random streams; start both again from the seeds the save wrote,
        // so a loaded career plays on exactly as the career that saved it would have (the save restarts its streams too).
        // Play then reuses the numbers those load steps drew (the constructor's season and staff, a catch-up); harmless.
        session.RestartStreams();
        session.MoveOldTacticsDuty();   // SA1 (run 579): draws nothing
        if (save.UpgradedFrom is { } old)
        {
            session.Post("Save upgraded", $"This career was saved by an older version of the game (save format {old}) and has been upgraded to format {SaveFile.SchemaVersion}. "
                + $"An untouched copy of the old save was kept at:\n{save.BackupPath}", "Board");
            session.SaveNow();
        }
        // Run 392: the coached program's mark isn't saved. Mark it now, or a reload in the held summer drew next season with no
        // coached program (its non-conference plan and invitational bids ignored; found by Run185 once a plan existed).
        if (session.World.College is { } cw) cw.ManagedProgramId = session.Employed && session.InCollege ? session.HumanTeam.Id : null;
        session.NoteCampus();   // visual run V13: an older save's campus log begins today
        return session;
    }

    /// <summary>Used by SaveFile to restore state; not for gameplay.</summary>
    internal void Restore(DateOnly today, SessionPhase phase, List<ScheduledGame> schedule, Dictionary<int, GameResult> results,
        Dictionary<int, PlayerSeasonStats> stats, List<InboxMessage> inbox, int nextMessageId)
    {
        Today = today; Phase = phase;
        LastSaved = today; _lastSavedPhase = phase; // a loaded career was last saved on the day it loads to (D74 B)
        Schedule = schedule;
        Results.Clear(); foreach (var kv in results) Results[kv.Key] = kv.Value;
        Standings = RestoredTable(League, results.Values);
        foreach (var r in results.OrderBy(kv => kv.Key).Select(kv => kv.Value))
            Standings.Record(r);
        Stats = stats;
        Inbox.Clear(); Inbox.AddRange(inbox);
        _nextMessageId = nextMessageId;
        if (World.International.Coaching?.CallUpLines.Count > 0) RefreshInternationalMoods(); // N2 (run 334): today's call-up lines
    }

    /// <summary>
    /// H413 (run 340): the table a load rebuilds from the saved results. Normally the league's clubs. But a summer saved while
    /// your nation's tournament holds it (N3a: free agency closed, promotion and relegation already done) still has last
    /// season's results, with clubs that have since gone down: in memory that table is still last season's (the promoted clubs
    /// have no row yet), so the load rebuilds exactly that: the clubs that played, in the league's order, every result counted.
    /// (Run 326 counted only games between clubs still in the league, so every club lost its games against the relegated.)
    /// </summary>
    internal static Standings RestoredTable(League league, IEnumerable<GameResult> results)
    {
        var played = new List<Team>(); var seen = new HashSet<int>();
        foreach (var r in results)
            foreach (var t in new[] { r.Home.Team, r.Away.Team })
                if (seen.Add(t.Id)) played.Add(t);
        var inLeague = league.Teams.Select(t => t.Id).ToHashSet();
        if (played.All(t => inLeague.Contains(t.Id))) return new Standings(league);
        return new Standings(league.Teams.Where(t => seen.Contains(t.Id)).Concat(played.Where(t => !inLeague.Contains(t.Id))));
    }

    internal void RestorePostseason(string stage, IEnumerable<(string, int, int, int, int, int)> rows)
    {
        // S1 (run 469): drawn on the regular season's last night, so a reload rebuilds the playoff calendar from the games' dates.
        Postseason = new Postseason(League, Standings, Schedule.Count > 0 ? Schedule.Max(g => g.Date) : null);
        Postseason.Restore(stage, rows);
    }

    /// <summary>The finished playoffs as saved, for a load in the summer (the bracket itself isn't rebuilt then).</summary>
    internal void RestorePastPlayoffs(List<Series> series) => _pastPlayoffs = series;

    internal void RestoreOffseason(OffseasonPhase phase, List<int> draftOrder, List<int> pickOwners, List<Player> prospects, int nextPick,
        Dictionary<int, List<Player>> expiring, List<DraftPick> picksMade)
    {
        Phase = SessionPhase.Offseason;
        // The college draft (D40) gives tier-2 clubs picks too: look teams up in the world as well.
        Offseason = Offseason.Restore(League, _rng, phase, draftOrder, pickOwners, prospects, nextPick, expiring, picksMade, FindTeam);
        Hardwood.Core.World.WorldMarket.Attach(World, Offseason, _sim);
    }
}
