using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>The day loop: advancing a day, live game days, recording results and the computer clubs' trades. (Moved out of GameSession.cs; no logic changes.)</summary>
public sealed partial class GameSession
{
    // ------------------------------------------------------------------------------------------
    /// <summary>Advance one day. Returns the games played today.</summary>
    public List<GameResult> AdvanceDay()
    {
        var live = BeginDay(liveHumanGame: false);
        return EndDay(live.played);
    }

    /// <summary>True when the human team plays today and the game could be followed live (I6b, run 215: or, on a day the club
    /// is idle, your nation's qualifier).</summary>
    public bool HumanPlaysToday => ClubGameToday || MyNationalGameToday != null;

    /// <summary>True when the human club plays today (any competition). Run 499: your National Cup tie too (outside the ternary
    /// below, so it counts for a club below the NBA or abroad as well).</summary>
    private bool ClubGameToday => ClubLeagueGameToday || (Employed && Phase != SessionPhase.Offseason && MyNationalCupTieToday != null);

    private bool ClubLeagueGameToday =>
        Abroad ? Employed && Phase != SessionPhase.Offseason && (InCollege ? World.College!.GameOn(HumanTeam.Id, Today) != null : World.GameOn(HumanTeam.Id, Today) != null) :
        Employed && (Phase == SessionPhase.RegularSeason || (Phase == SessionPhase.Preseason && Today >= OpeningNight)) && GamesOn(Today).Any(g => g.Home == HumanTeam || g.Away == HumanTeam)
        || (Employed && Phase == SessionPhase.RegularSeason && MyCupTieToday != null) // run 223
        || (Employed && Phase == SessionPhase.Postseason && Postseason != null && !Postseason.Complete && Postseason.PlayingOn(Today).Any(se => se.Higher == HumanTeam || se.Lower == HumanTeam))
        // A promotion playoff (run 102): the top league's 4th-placed club plays it in tier 2's fixtures.
        || (Employed && Phase == SessionPhase.Postseason && World.GameOn(HumanTeam.Id, Today) != null);

    /// <summary>
    /// Start today with the human game held back as a <see cref="GameSimulator.LiveGame"/>. Everyone else's games are played.
    /// Call <see cref="FinishLiveDay"/> once the live game is complete. Returns a null live game when the human team is idle.
    /// </summary>
    public (GameSimulator.LiveGame? live, List<GameResult> played) BeginLiveDay() => BeginDay(liveHumanGame: true, watch: true);
    /// <summary>W1 (run 583): as <see cref="BeginLiveDay"/>, for the game you asked to watch only: your own, if you play, is your assistant's.</summary>
    public List<GameResult> BeginWatchDay() => BeginDay(liveHumanGame: false, watch: true).played;

    private Series? _liveSeries;
    /// <summary>The playoff series the live game belongs to, or null (M4, run 151: the floor's dressing reads it).</summary>
    public Series? LiveSeries => _liveSeries;
    /// <summary>The live game's competition when it is a world fixture (abroad, or a continental cup), else null.</summary>
    public Hardwood.Core.World.CompetitionProfile? LiveCompetition => _liveWorld?.comp.Profile;
    /// <summary>H934 (run 570): the host city when tonight's live game is a EuroLeague Final Four game, or null.</summary>
    public Hardwood.Core.World.FinalFourHost.Host? LiveFinalFour => _liveWorld is { } w ? Hardwood.Core.World.FinalFourHost.Of(w.comp, w.fixture) : null;
    private ScheduledGame? _liveScheduled;

    /// <summary>Run 353: what a game day opens with: in college, a Monday's new poll (K35). Continue calls it before the Pre-game
    /// page too, so the page and the live game show the same ranks; a second call the same day changes nothing.</summary>
    public void OpenMatchDay()
    {
        if (InCollege && World.College is { } pollWorld && pollWorld.Season.PollRelease.Count > 0) pollWorld.ReleasePoll(Today);
    }

    private (GameSimulator.LiveGame? live, List<GameResult> played) BeginDay(bool liveHumanGame, bool watch = false)
    {
        var played = new List<GameResult>();
        GameSimulator.LiveGame? live = null;
        _liveSeries = null; _liveScheduled = null; _liveWorld = null; _liveCup = null; _liveNationalCup = null; _nationalTieLiveDone = false;
        LeaveLiveGame();
        EndSummerGame();
        var want = watch ? WatchAsked : null;   // W1 (run 583)
        (_watchAsked, _held, _ownNight, Watching) = (null, null, null, false);
        SyncTreeLeans();   // career ties step 6: a bench changed hands since yesterday (the carousel, a hire) leans as its coach does
        World.SyncFitLevels();   // H517 (run 410): a club that changed leagues measures its fits against its new league's
        if (Phase == SessionPhase.Offseason) return (null, played);
        if (Phase == SessionPhase.Preseason && Today >= OpeningNight) Phase = SessionPhase.RegularSeason;
        // K35 (run 193 review): a Monday's new poll is out before our game tips off, so the live game shows the ranks it is stamped with.
        OpenMatchDay();
        // I6b (run 215): your nation's qualifier, live when the club is idle today, else your assistant's (own stream).
        var national = BeginNationalGame(liveHumanGame);
        // Review (run 215): with the national game live, no club game is (an out-of-work coach's old club plays on without him).
        bool clubLive = liveHumanGame && national == null && Employed;
        // A club abroad plays its league and continental games from the world's fixtures.
        live = BeginAbroadGame(clubLive, played);

        if (Phase == SessionPhase.RegularSeason)
        {
            MarkCoasting(Today);   // H616 (run 464)
            foreach (var g in GamesOn(Today))
            {
                // H997 (run 584): the career was saved in the middle of this day, during your own live game. This game was played and counted then.
                if (Results.TryGetValue(g.Index, out var before)) { played.Add(before); continue; }
                bool human = g.Home == HumanTeam || g.Away == HumanTeam;
                if (human && clubLive)
                {
                    _liveScheduled = g;
                    live = _sim.StartLive(g.Home, g.Away, League.Rules, _rng.NextULong(), Today);
                    continue;
                }
                ulong seed = _rng.NextULong();
                if (Asked(want, g.Home, g.Away))
                {
                    _held = new HeldGame { Live = _sim.StartLive(g.Home, g.Away, League.Rules, seed, Today), At = played.Count, Record = x => RecordRegularSeasonGame(g, x) };
                    continue;
                }
                var r = _sim.Simulate(g.Home, g.Away, League.Rules, seed, keepLog: human, date: Today);
                if (_held is { } first) first.After.Add(() => RecordRegularSeasonGame(g, r)); else RecordRegularSeasonGame(g, r);   // W1: in the day's own order
                played.Add(r);
            }
            live = PlayCupTies(clubLive, played, want) ?? live; // run 223: the cup's knockout nights
        }
        else if (Phase == SessionPhase.Postseason && Postseason != null)
        {
            var mine = clubLive ? Postseason.PlayingOn(Today).FirstOrDefault(se => se.Higher == HumanTeam || se.Lower == HumanTeam) : null;   // S1: only on its game day
            _stageBefore = Postseason.Stage;
            played = Postseason.PlayDayExcept(_sim, _rng, Today, mine != null ? HumanTeam : null,
                watch: want == null ? null : (se, home, away, seed, at) =>
                {
                    if (!Asked(want, home, away)) return false;
                    _held = new HeldGame { Live = _sim.StartLive(home, away, League.Rules, seed, Today), At = at, Record = x => Postseason.RecordGame(se, x), Series = se };
                    return true;
                });
            foreach (var r in played) if (r.Home.Team == HumanTeam || r.Away.Team == HumanTeam) ReportGame(r, HumanSeries);
            if (mine != null)
            {
                _liveSeries = mine;
                var (home, away) = Postseason.NextMatchup(mine);
                live = _sim.StartLive(home, away, League.Rules, _rng.NextULong(), Today);
            }
        }
        // Run 499: your National Cup tie (never on a night of your league's), live when the day is played live.
        if (live == null && Phase != SessionPhase.Offseason) live = BeginNationalCupTie(clubLive);
        _inPlay = live ?? national;
        return (_inPlay, played);
    }

    /// <summary>K65 (run 354): the game being watched. Its halftime read sits in the club's tactic while it plays, so a save
    /// made mid-game writes the coach's own plan, and a game that is over or left behind gives the plan back.</summary>
    private GameSimulator.LiveGame? _inPlay;
    private void LeaveLiveGame() { _inPlay?.EndReads(); _inPlay = null; }

    private string _stageBefore = "";

    /// <summary>Record the finished live game and close the day.</summary>
    public List<GameResult> FinishLiveDay(GameSimulator.LiveGame? live, List<GameResult> played)
    {
        // H997 (run 584): a day is closed once. A game that isn't today's (its page reached again with Back) closes no other.
        if (live != null && live != _inPlay) return played;
        if (live != null && !live.Complete) live.Finish();
        live?.EndReads();
        LeaveLiveGame();
        RecordHeld(played);   // W1 (run 583): the game you watched, before yours, as the day has it
        // N3b (run 327): a summer tournament game played live is the summer's step, not a season day.
        if (live != null && FinishTournamentGame(live)) return played;
        if (live != null)
        {
            if (!live.Complete) live.Finish();
            bool nationalGame = _liveNational != null;
            if (_liveNational is { } nat)
            {
                RecordNational(nat, live.Result, live: true); _liveNational = null;
                if (_clubByAssistant) ReportClubByAssistant(played); // N4 (run 335)
                _clubByAssistant = false;
            }
            else if (_liveCollege is { } cg) RecordCollege(cg, live.Result);
            else if (_liveWorld is { } w) RecordAbroad(w.comp, w.fixture, live.Result);
            else if (_liveCup is { } tie) RecordCupTie(tie, live.Result);
            else if (_liveNationalCup is { } ntie) { RecordNationalCupTie(ntie, live.Result); _nationalTieLiveDone = true; }
            else if (_liveScheduled != null) RecordRegularSeasonGame(_liveScheduled, live.Result);
            else if (_liveSeries != null)
            {
                Postseason!.RecordGame(_liveSeries, live.Result);
                ReportGame(live.Result, _liveSeries);
            }
            if (!nationalGame) played.Add(live.Result); // I6b: a national game isn't one of the club's
            // PR #176 review: the game is recorded, so it no longer "counts" as pending (LiveGameCountsInRecord); the
            // FINAL screen reached again with Back showed 1-2 for a 1-0 team that lost.
            _liveScheduled = null; _liveSeries = null; _liveWorld = null; _liveCollege = null; _liveCup = null; _liveNationalCup = null;
        }
        if (Phase == SessionPhase.Postseason && Postseason != null) Postseason.AfterDay();
        return EndDay(played);
    }

    private void RecordRegularSeasonGame(ScheduledGame g, GameResult r)
    {
        Results[g.Index] = r;
        Standings.Record(r);
        bool ours = r.Home.Team == HumanTeam || r.Away.Team == HumanTeam;
        // The real NBA's record book (R2 part 2b, #225): only in a real-world career's NBA.
        bool real = RealWorld.RealWorldData.IsReal(League);
        if (real) RealWorld.RealRecordChase.EnsureSeeded(League);
        void Chase(RealWorld.ChaseNews n)
        {
            // A broken NBA record reaches everyone; a record watch or a legend passed is yours, or the digest's.
            // K14 (run 133): a college coach hears of NBA records only in the world digest (CS4).
            if ((n.Broken || ours) && !(Employed && InCollege)) Post(n.Title, n.Body, "League"); else PostWorld(n.Title, n.Body);
        }
        foreach (var box in new[] { r.Home, r.Away })
        foreach (var l in box.Lines)
        {
            if (l.Seconds <= 0) continue;
            if (!Stats.TryGetValue(l.Player.Id, out var s))
                Stats[l.Player.Id] = s = new PlayerSeasonStats { PlayerId = l.Player.Id, TeamId = box.Team.Id, Season = League.Season };
            // Career milestones (roadmap 4): completed seasons plus this one, before and after this game.
            var career = League.Careers.GetValueOrDefault(l.Player.Id);
            int pts = (career?.Points ?? 0) + s.Points, reb = (career?.Rebounds ?? 0) + s.OReb + s.DReb, ast = (career?.Assists ?? 0) + s.Assists, gp = (career?.Games ?? 0) + s.Games;
            int stl = (career?.Steals ?? 0) + s.Steals, blk = (career?.Blocks ?? 0) + s.Blocks, seasonPts = s.Points, season3 = s.ThreePM;
            s.Add(l);
            if (real)
            {
                var opp = box == r.Home ? r.Away.Team : r.Home.Team;
                foreach (var n in RealWorld.RealRecordChase.Check(League.Records, l.Player, box.Team, opp.Abbreviation, Today, League.Season,
                    new Dictionary<string, int> { ["pts"] = l.Points, ["reb"] = l.Rebounds, ["ast"] = l.Assists, ["stl"] = l.Steals, ["blk"] = l.Blocks, ["3pm"] = l.ThreePM },
                    new Dictionary<string, (int, int)> { ["pts"] = (seasonPts, s.Points), ["3pm"] = (season3, s.ThreePM) },
                    new Dictionary<string, (int, int)>
                    {
                        ["pts"] = (pts, pts + l.Points), ["reb"] = (reb, reb + l.Rebounds), ["ast"] = (ast, ast + l.Assists),
                        ["stl"] = (stl, stl + l.Steals), ["blk"] = (blk, blk + l.Blocks),
                    }))
                    Chase(n);
                // W7 (run 251): a single-season record followed through the season (after the record check, so a break isn't watched).
                foreach (var n in RealWorld.RealRecordChase.Pace(League.Records, l.Player, box.Team, League.Season, s.Games,
                    Standings.Has(box.Team) ? Standings[box.Team].Games : 0, new Dictionary<string, int> { ["pts"] = s.Points, ["3pm"] = s.ThreePM }))
                    Chase(n);
            }
            var totals = new Dictionary<string, (int, int)> { ["points"] = (pts, pts + l.Points), ["rebounds"] = (reb, reb + l.Rebounds), ["assists"] = (ast, ast + l.Assists) };
            if (career == null || RealWorld.RealCareers.GamesKnown(l.Player.Name, career)) totals["games"] = (gp, gp + 1);   // H971 (run 578): no "500 games" on a guess
            if (!RealWorld.RealCareers.Counted(l.Player.Name, career)) totals.Clear();   // H1006: nor a mark on the part played here
            var passed = League.Records.CheckMilestones(l.Player, box.Team, Today, League.Season, totals);
            // Yours arrive on their own; other clubs' big ones wait for the fortnightly digest (dial-in item 5: inbox volume).
            // Since real careers carry in (R2 part 2b), veterans pass round numbers often: your players' smaller steps go
            // to the digest with everyone else's, and the big ones still arrive on their own (inbox volume, #226).
            foreach (var m in passed)
                if (box.Team == HumanTeam && CareerWatch.Big(m.Stat, m.Threshold))
                    // Run 454 (milestones on the night): the message tells the night (the game, his line in it, the result).
                    Post($"Milestone: {m.PlayerName} passes {m.Threshold:N0} {m.Stat}", MilestoneNight(m, l, box.Team, box == r.Home ? r.Away.Team : r.Home.Team, r), "League");
                else if (box.Team == HumanTeam)
                    PostWorld($"Milestone: {m.PlayerName} passes {m.Threshold:N0} {m.Stat}", $"{m.Text} on {Today:MMM d}.");
                else if (m.Threshold >= (m.Stat == "points" ? 20_000 : m.Stat == "games" ? 1_000 : 10_000))
                    PostWorld($"Milestone: {m.PlayerName} passes {m.Threshold:N0} {m.Stat}", $"{m.Text} on {Today:MMM d}.");
        }
        if (real)
            foreach (var (box, opp) in new[] { (r.Home, r.Away), (r.Away, r.Home) })
                if (RealWorld.RealRecordChase.CheckTeam(League.Records, box.Team, opp.Team.Abbreviation, box.Points, opp.Points, Today, r.Overtimes) is { } n) Chase(n);
        foreach (var line in League.Records.Consider(r, Today, League.Season))
            if (ours) Post("New league record", line, "League"); else PostWorld("New league record", line);
        ReportGame(r);
    }

    /// <summary>Play the world's games up to and including <paramref name="date"/> and post its headlines.</summary>
    public void PlayWorld(DateOnly date)
    {
        if (World.College is { } cw) cw.ManagedProgramId = Employed && InCollege ? HumanTeam.Id : null;
        World.PlayThrough(date, _sim);
        PostCoachNews();
        TellLeagueSeason();   // run 472 (L1): your league's champion and awards, before its headline joins the digest
        LeagueThirdPlaceNight();   // H1045 (bug run B10): your own trophy on the night, not ten days later
        // Day to day the digest keeps its fortnightly rhythm (review #4: posting whenever there was news made it near-daily).
        foreach (var (title, body) in World.News) PostWorld(title, body); MaybePostDigest(now: date == DateOnly.MaxValue);
        World.News.Clear(); World.CollegeTitles.Clear();
    }

    /// <summary>After loading a save made before the world existed: play the world's season up to yesterday.</summary>
    internal void CatchUpWorld()
    {
        if (_worldGenerated) PlayWorld(Today.AddDays(-1));
    }

    private List<GameResult> EndDay(List<GameResult> played)
    {
        PracticeDay();   // H863 (run 609): before anything can end your season or your job; it draws nothing
        GradeStudioPicks(played);
        bool inSeries = MyLeagueSeries != null;
        PlayWorld(Today);
        if (!inSeries) LeaguePlayoffEve(); // run 552 (H845): your league's playoffs begin, outside the NBA
        HomecomingDay(); // career ties step 2 (run 397): a player of yours plays where he grew up
        UnwantedDay(); // run 491 (L8): the unwanted market for a lower US club, and a veteran just released
        DivisionFateDay(); // run 339 (H405): the day your lower-tier club's fate is settled
        PromotionRaceDay(); // run 476 (L3): the promotion race at 10, 5 and 1 games left
        LoansDay(); // run 488 (L6): loans go back when a season is over (before the summer's business), offers on their days
        ThirdPlaceNight(); // H988 (run 584): before the review, which names the trophy
        MarchFirstsDay(); // H606 (bug run B11): your first bid on Selection Sunday, your title on the night of the final
        OwnSeasonEndDay(); // U2 (run 478): your review the day your season ends; the college carousel after the national final
        LeagueSeasonEndDay(); // U2 part 2 (run 479): each league's clubs change coach the day its season is complete
        CollegeCalendar(); // CS3 (run 127): the preseason polls and media day, Senior Night
        CollegeMilestonesDay(played); // K74 (run 437): first starts, career highs and 1,000 points
        LowerMilestonesDay(played); // run 493 (L9): lower-league careers' round numbers, every US league below the top one
        VisitsDay(); // K75 B (run 439): official visits booked for today's home game
        MediaCastDay(); // W1 (run 221): the columnists' preseason picks, judged at the end of the regular season
        NbaCupDay(); // run 223: the in-season cup's groups, knockouts and final
        NationalCupDay(); // L11 (run 496): the National Cup's draws and ties
        // S2 (run 470): the promotion playoffs wait for tier 2's regular season if it ends after the top league's (it shouldn't).
        if (Phase == SessionPhase.Postseason) World.StartPromotionPlayoffs(Standings, Today);
        HonourNightsDay(); // run 453: the Hall's induction night, jerseys raised, statues unveiled
        ProgramRecordDay(); // W7 (run 251): your program's record chases
        PlayFibaWindows(); // I3 (run 210): the qualifying windows, by quick result on their own stream
        NationalJobDay(); // I6a (run 214): the national-team offers, on their own stream
        NationalCallUpDay(); // N2 (run 334): the window's call-up, its deadline and the morale lines
        WindowDutyDay(); // run 471 (S2): the window's twelves leave clubs outside the NBA for its games
        NationalScoutingDay(); // run 431 (youth pipeline part 2): the national coach's monthly report on his pool
        TournamentDrawDay(); // run 434: the World Cup and continental draws, in late April
        bool inSeason = Abroad ? Phase != SessionPhase.Offseason : Phase is SessionPhase.RegularSeason or SessionPhase.Postseason;
        if (inSeason && Today.DayOfWeek == DayOfWeek.Monday)
        {
            WeeklyPeople();
            WeeklyPromises(); // K15b (run 147)
            bool regular = InCollege ? !World.College!.Season.Selected && MyRecord.Games > 0
                : Abroad ? HumanLeague?.Season.Stage == CompetitionSeason.RegularSeason : Phase == SessionPhase.RegularSeason;
            if (regular) WeeklyBoard();
        }
        if (!Employed) DailyJobMarket(); else CareerMarketStep();
        if (Today.DayOfWeek == DayOfWeek.Monday) { DelegatedTraining(); DelegatedRecruiting(); WeeklyRecruiting(); WeeklyTrail(); }
        if (Today.DayOfWeek == DayOfWeek.Sunday && TrailOpen) TrailWorld!.NoteMondayInterest(HumanTeam, Today.AddDays(1));   // run 345: the board's "since Monday" arrows
        DailyTransfers();
        WithdrawLoans(); // H700 (bug run B13): after the day's loans and transfers
        MaybePostDigest();
        MaybePostJobs();
        MaybePostResults(now: Phase == SessionPhase.Offseason || Phase == SessionPhase.Postseason && !Abroad);   // H456 (run 372): the NBA's playoffs don't make your week abroad a day long
        LapseStalePress(); // run 474 (H662, K73): a question about a game already played, or a season already over, lapses
        AttachPressToResults();
        AttachPowerRankings(); // W1 (run 221)
        MaybeAutoClear();
        if (Phase == SessionPhase.RegularSeason)
        {
            if (Today == TradeDeadline.AddDays(-10) || Today == new DateOnly(League.Season, 12, 15))
                AiTrades();

            // A college coach doesn't get the pro league's calendar news (critic review #7/#8: about 20 messages per three seasons).
            if (Today == TradeDeadline && !InCollege && !League.Finance.OpenMarket)
                Post("Trade deadline has passed", "No more trades until the season ends.", "League");
            // On the open market there are no trades (#80): the January window has shut instead (critic review #8).
            // Run 458 (K78): the eve's story (Jan 30) told the coach already, so the shut line comes only without it.
            if (Today == new DateOnly(League.Season + 1, 2, 1) && !InCollege && League.Finance.OpenMarket && !WindowEveTold)
                Post("The January window has shut", "No more transfers until the summer window opens.", "League");
            JanuaryWindowDay(); // run 458 (K78): veteran bids on Jan 8 and 22, the window-eve story on Jan 30

            if (Today == AllStarDate && Midseason == null)
            {
                var vote = new AwardsEngine(League, Standings, Stats, _rng);
                Midseason = vote.AllStar(League.Season, _sim, Today);
                var all = League.AllActivePlayers.ToDictionary(p => p.Id);
                var ours = Midseason.AllStarsEast.Concat(Midseason.AllStarsWest).Where(id => all.TryGetValue(id, out var p) && p.TeamId == HumanTeam.Id).Select(id => all[id].Name + (Midseason.AllStarsOut.Contains(id) ? " (out injured)" : "")).ToList();
                // Run 472 (L1, K80): outside the NBA the game is a digest line, not his own message.
                if (OutsideTopLeague) PostWorld($"{Hardwood.Core.Names.Brand.TopShort} All-Star Game", $"{Midseason.AllStarGame}. Game MVP: {(Midseason.AllStarMvpId is { } m0 && all.TryGetValue(m0, out var mp0) ? mp0.Name : "-")}.");
                else if (!InCollege) Post("All-Star Game", $"{Midseason.AllStarGame}. Game MVP: {(Midseason.AllStarMvpId is { } m && all.TryGetValue(m, out var mp) ? mp.Name : "-")}."
                    + (!Employed ? "" : ours.Count > 0 ? $"\n\nYour All-Stars: {string.Join(", ", ours)}." : "\n\nNo one from your team was selected.")
                    + PassedOverLine(vote.AllStarsPassedOver.Where(all.ContainsKey).Select(id => all[id]).Where(p => Employed && p.TeamId == HumanTeam.Id).ToList())
                    + AllStarsOutLine(Midseason)
                    // Run 533: the ten starters are the HSN board's to name (the link opens it); both full teams are under it.
                    + "\n\nHSN reveals the ten starters card by card on the Awards page, with both full teams under them.", "League");
            }

            if (Schedule.All(g => Results.ContainsKey(g.Index)))
            {
                Phase = SessionPhase.Postseason;
                Postseason = new Postseason(League, Standings, Today);   // S1 (run 469): the playoff calendar starts from tonight
                var promotion = World.StartPromotionPlayoffs(Standings, Today);
                if (InNabl && Postseason.DivisionFormat)
                {
                    var rec = Standings[HumanTeam];
                    int place = Standings.Conference(HumanTeam.Conference).Where(r => r.Team.Division == HumanTeam.Division).ToList().FindIndex(r => r.Team == HumanTeam) + 1;
                    int seed = Postseason.DivisionSeeds(Standings, HumanTeam.Conference).IndexOf(HumanTeam) + 1;
                    var ourPromo = promotion.FirstOrDefault(x => x.Top == HumanTeam);
                    Post("Regular season complete",
                        $"You finished {rec.Wins}-{rec.Losses}, {Ordinal(place)} in the {HumanTeam.Conference} · {HumanTeam.Division}. " +
                        (seed > 0 ? $"You are in the playoffs as the {HumanTeam.Conference}'s {Ordinal(seed)} seed."
                         : place == 3 ? $"You play in the {Postseason.ThirdPlaceName} with the other seven third-placed teams."
                         : ourPromo.Challenger != null ? $"You play the promotion playoff against {ourPromo.Challenger.FullName}, the {HumanTeam.Division} winners in {Names.Words.TheLeague(World[UsaPyramid.Tier2].Profile.Name)}: best of three, Games 1 and 3 at their place. Win it and you stay up; lose it and you go down at the end of the summer."
                         : "Your season is over."), "League");
                }
                else if (InNabl)
                {
                    var rec = Standings[HumanTeam];
                    int seed = Standings.Conference(HumanTeam.Conference).FindIndex(r => r.Team == HumanTeam) + 1;
                    Post("Regular season complete",
                        $"You finished {rec.Wins}-{rec.Losses}, {Ordinal(seed)} in the {HumanTeam.Conference}. " +
                        (seed <= 6 ? "You are in the playoffs." : seed <= 10 ? "You are in the play-in." : (League.Finance.OpenMarket ? "Your season is over." : "Your season is over; the lottery awaits.")), "League");
                }
                PostPromotionPlayoffs(promotion);
                if (InNabl) PostPlayoffEve();
            }
        }
        else if (Phase == SessionPhase.Postseason && Postseason != null)
        {
            if (Postseason.Stage != _stageBefore && !Postseason.Complete && Postseason.Active.FirstOrDefault(x => x.Higher == HumanTeam || x.Lower == HumanTeam) is { } mineNow)
            {
                bool third = Postseason.IsThirdPlace(mineNow.Round);
                var round = Postseason.Active.Where(x => Postseason.IsThirdPlace(x.Round) == third).ToList();
                // Review (run 501, K54): in the play-in format your first-round series is drawn only now; it gets its eve story too.
                if (!third && !Postseason.DivisionFormat && InNabl && mineNow.Games.Count == 0 && !IsPlayIn(mineNow.Round) && Postseason.Stage.Contains("First Round"))
                    PostPlayoffEve();
                Post(third ? $"{mineNow.Round} {(mineNow.Round.EndsWith('s') ? "begin" : "begins")}" : $"{Postseason.Stage} {(Postseason.Stage.EndsWith('s') ? "begin" : "begins")}", string.Join("\n", round.Select(s => $"{s.Higher.FullName} vs {s.Lower.FullName}"))
                    + (mineNow.NextOn is { } g1 ? $"\n\nYour {(mineNow.WinsNeeded > 1 ? "Game 1" : "game")}: {g1:ddd, MMM d}." : ""), "League");   // S1 (run 469)
            }
            if (Postseason.Complete)
            {
                string title = $"{Postseason.Champion!.FullName} are champions";
                if (_championPostedSeason != League.Season && !Inbox.Any(m => m.Title == title && m.Date >= OpeningNight))
                {
                    _championPostedSeason = League.Season;
                    PostPro(title, $"{Postseason.Champion.FullName} defeated {Postseason.RunnerUp!.FullName} in the Finals." +
                        (Postseason.Champion == HumanTeam ? " Congratulations: a title for your franchise." : ""));
                }
                // A club abroad may still be playing (overseas playoffs run into June): the summer waits for it.
                if (!HumanSeasonOver && Today < new DateOnly(League.Season + 1, 7, 20))
                {
                    Today = Today.AddDays(1);
                    GrowthDay();
                    SaveIfDue();
                    return played;
                }
                Today = Today.AddDays(1);
                SeasonEndCoaching();
                BeginOffseason();
                SaveNow();
                return played;
            }
        }

        Today = Today.AddDays(1);
        GrowthDay();   // K110 B (run 581): the first of the month, before anyone reads the day's pages
        if (Phase == SessionPhase.RegularSeason) MarkCoasting(Today);   // H616 (run 464): the pages read tomorrow's rest nights
        SaveIfDue();
        return played;
    }

    /// <summary>H616 (run 464): marks the top league's clubs that coast on <paramref name="day"/>'s regular-season games, from
    /// the standings (<see cref="Lineups.MarkCoasting"/>), so the engine and every page that draws a five read the same nights.</summary>
    internal void MarkCoasting(DateOnly day)
    {
        foreach (var g in GamesOn(day))
        foreach (var t in new[] { g.Home, g.Away })
            if (Standings.Has(t)) Lineups.MarkCoasting(t, Standings[t].Wins, Standings[t].Losses, day, _sim.Config);
    }

    /// <summary>Advance until the human team's next game has been played, or the phase changes.</summary>
    public List<GameResult> AdvanceToNextGame()
    {
        var all = new List<GameResult>();
        var start = Phase;
        for (int i = 0; i < 30 && Phase == start; i++)
        {
            var day = AdvanceDay();
            all.AddRange(day);
            if (day.Any(r => r.Home.Team == HumanTeam || r.Away.Team == HumanTeam)) break;
        }
        return all;
    }

    /// <summary>H988 (run 584): the third-place tournament is won tonight: the news, and the trophy in its coach's book. (It waited for the
    /// conference finals to end, nine days after the owner's review of the same season. The prize is still paid then.)</summary>
    private void ThirdPlaceNight()
    {
        if (Phase != SessionPhase.Postseason || Postseason is not { DivisionFormat: true } ps) return;
        if (ps.Series.FirstOrDefault(x => x.Round == Postseason.ThirdFinal) is not { Complete: true } final || final.Games.Count == 0 || final.Games[^1].Date is not { } night) return;
        var (w, l) = (final.Winner!, final.Loser!);
        // Yours, won before this was told on the night (an older save): it still goes in your book, and is told unless it was.
        bool late = night < Today && Employed && w == HumanTeam && Job.HiredOn <= night && !Coach.CupsWon.Any(c => c.Season == League.Season && c.Cup == Postseason.ThirdPlaceName);
        if (night != Today && !late) return;
        string score = $"{Math.Max(final.HigherWins, final.LowerWins)}-{Math.Min(final.HigherWins, final.LowerWins)}";
        KeepCup(Postseason.ThirdPlaceName, w.Id, l.Id, score);
        if (late && ps.Stage != "Conference Finals") return;
        PostPro($"{w.FullName} win the {Postseason.ThirdPlaceName}",
            $"{w.FullName} beat {l.FullName} {score} in the {Postseason.ThirdFinal} and take the trophy. The prize money, {Franchise.Money(Postseason.ThirdPlacePrizeFor(true))} for the winners and " +
            $"{Franchise.Money(Postseason.ThirdPlacePrizeFor(false))} for the runners-up, is paid when the conference finals are over." + (w == HumanTeam ? " Congratulations: silverware for your club." : ""));
    }

    /// <summary>H1045 (bug run B10): the same below the NBA, for your own club: Houston FC won the Premier Basketball League's third-place
    /// tournament, and the review that day didn't name the trophy. The world's story of it came ten days later, with the prize.</summary>
    private void LeagueThirdPlaceNight()
    {
        if (InNabl || InCollege || !Employed || Phase is not (SessionPhase.RegularSeason or SessionPhase.Postseason) || HumanLeague is not { } c || c.Season.Year != League.Season) return;
        if (c.Season.Series.FirstOrDefault(x => x.Round == Postseason.ThirdFinal) is not { Complete: true } final || final.WinnerId != HumanTeam.Id) return;
        if (!Coach.CupsWon.Any(x => x.Season == League.Season && x.Cup == Postseason.ThirdPlaceName && x.TeamId == HumanTeam.Id))
        {
            if (MyGames().LastOrDefault(g => g.Played && g.Stage == Postseason.ThirdFinal) is not { } last || Job.HiredOn > last.Date) return;
            string beaten = FindTeam(final.LoserId!.Value)?.TheFullName ?? "their opponents";
            KeepCup(Postseason.ThirdPlaceName, HumanTeam.Id, final.LoserId.Value, final.Score);
            if (c.Season.ThirdPlaceId != null && last.Date < Today) return;   // an older save, told since
            long prize = GameWorld.ThirdPlacePrizeOf(c);
            Post($"{HumanTeam.FullName} win the {Postseason.ThirdPlaceName}",
                $"{HumanTeam.TheFullNameCap} beat {beaten} {final.Score} in the {c.Profile.Name}'s {Postseason.ThirdFinal.ToLowerInvariant()} and take the trophy. " +
                (c.Season.ThirdPlaceId != null ? $"It comes with {Franchise.Money(prize)} in prize money." : $"The prize money, {Franchise.Money(prize)}, is paid when the round is over.") +
                " Congratulations: silverware for your club.", "League");
        }
        World.News.RemoveAll(n => n.Title == GameWorld.ThirdPlaceTitle(HumanTeam, c));   // told already
    }

    private void ReportGame(GameResult r, Series? series = null, bool knockout = false)
    {
        // H109 (run 117): HumanTeam stays the old club while you're out of work; its games aren't yours to report.
        if (!Employed) return;
        if (r.Home.Team != HumanTeam && r.Away.Team != HumanTeam)
        {
            foreach (var (p, inj) in r.Injuries) { /* league-wide injuries are not inbox-worthy */ }
            return;
        }
        var us = r.Home.Team == HumanTeam ? r.Home : r.Away;
        var them = us == r.Home ? r.Away : r.Home;
        bool won = us.Points > them.Points;
        var top = us.Lines.OrderByDescending(l => l.Points).First();
        string title = $"{(won ? "W" : "L")} {us.Points}-{them.Points} {(us == r.Home || r.Neutral ? "vs" : "at")} {them.Team.Abbreviation}";
        string line = $"{top.Player.Name} led with {Count(top.Points, "point")}, {Count(top.Rebounds, "rebound")} and {Count(top.Assists, "assist")}.";
        // Regular-season results go into one weekly message (critic review #2: up to 216 result messages in three
        // seasons buried everything else); playoff games still arrive one by one.
        // Playoff games arrive as one message when the series ends (critic review #4: up to 48 playoff messages in three seasons).
        bool weekly = series == null && !knockout;   // H456: a world playoff game is told by its series (ReportWorldSeries)
        if (weekly) _resultsSince ??= r.Date ?? Today;
        if (weekly) WeekResults.Add($"{r.Date ?? Today:ddd MMM d}  {title}{DerbyResultNote(them.Team, won)}  · {line}");   // L2 (run 475): "· Won the Milwaukee derby"
        else if (series is { Complete: true })
        {
            bool weWon = series.Winner == HumanTeam;
            var opp = series.Higher == HumanTeam ? series.Lower : series.Higher;
            int ours = series.Higher == HumanTeam ? series.HigherWins : series.LowerWins, theirs = series.Higher == HumanTeam ? series.LowerWins : series.HigherWins;
            var lines = series.Games.Select((g, i) =>
            {
                var u = g.Home.Team == HumanTeam ? g.Home : g.Away; var t = u == g.Home ? g.Away : g.Home;
                var best = u.Lines.OrderByDescending(l => l.Points).First();
                return $"Game {i + 1}: {(u.Points > t.Points ? "W" : "L")} {u.Points}-{t.Points} {(u == g.Home ? "vs" : "at")} {t.Team.Abbreviation} · {best.Player.Name} {best.Points}";
            });
            Post($"{series.Round}: {(weWon ? "won" : "lost")} {ours}-{theirs} {(weWon ? "against" : "to")} {opp.Abbreviation}",
                (SeriesTurn(series.Games.Select(g => g.Winner.Team == HumanTeam), series.WinsNeeded) is { Length: > 0 } turn ? turn + "\n\n" : "")   // K82 (run 554)
                + (SeriesDecided(Nights(series)) is { Length: > 0 } decided ? decided + "\n\n" : "")   // K114 (bug run B1)
                + string.Join("\n", lines) + "\n\nBox scores are on the Schedule & Results page.", "Game");
        }
        foreach (var (p, inj) in r.Injuries.Where(x => x.player.TeamId == HumanTeam.Id))
        {
            int days = inj.DaysOut(Today);
            if (weekly && inj.AttributeLoss <= 0 && days <= KnockDays)
            {
                WeekKnocks.Add($"{p.Name}: {inj.Name}, out about {DayCount(days)} (back {inj.ReturnDate:MMM d})");
                continue;
            }
            Post(InjuryTitle(p, inj), $"Out approximately {DayCount(inj.DaysOut(Today))} (expected return {inj.BackOn(Today)}).{(inj.AttributeLoss > 0 ? " The medical staff expect some lasting loss of athleticism." : "")}", "Medical");
        }
    }

    /// <summary>H929 (run 568): "Sidy Cissoko is ill", not "injured: Illness".</summary>
    internal static string InjuryTitle(Player p, Injury inj) => inj.Name == "Illness" ? $"{p.Name} is ill" : $"{p.Name} injured: {inj.Name}";

    private void AiTrades()
    {
        if (League.Finance.OpenMarket) return; // no trades on the open market: the transfer market replaces them
        var engine = new TradeEngine(League, Today, Standings);
        var done = engine.AiTradeRound(_rng, ControlledTeamId ?? -1);
        TradesThisSeason.AddRange(done);
        foreach (var t in done)
            Post($"Trade: {t.From.Abbreviation} and {t.To.Abbreviation}",
                $"{t.From.FullName} send {DescribeSide(t.FromPlayers, t.FromPicks)} to {t.To.FullName} for {DescribeSide(t.ToPlayers, t.ToPicks)}.", "Transactions");
    }
}
