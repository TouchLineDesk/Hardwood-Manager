using Hardwood.Core.Engine;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>One of your club's games in any competition (NABL, an overseas league or a continental one).</summary>
public sealed record MyGame(DateOnly Date, Team Opponent, bool Home, string Competition, string Stage, int? Us, int? Them, GameResult? Result)
{
    public bool Played => Us != null;
    public bool Won => Us > Them;
    /// <summary>College (#528): the opponent's Top 25 rank at tip-off for a played game, its rank now for one to come.</summary>
    public int? OpponentRank { get; init; }
    /// <summary>Your own rank the same way.</summary>
    public int? OurRank { get; init; }
    /// <summary>College (C5 part 1): the rivalry this game belongs to, if any.</summary>
    public College.Rivalry? Rivalry { get; init; }
    /// <summary>College (C5 part 2): an event on a neutral court (no home edge).</summary>
    public bool Neutral { get; init; }
    /// <summary>H934 (run 570): the arena and city of a EuroLeague Final Four game ("Etihad Arena, Abu Dhabi"); empty for any other game.</summary>
    public string Venue { get; init; } = "";
    /// <summary>
    /// Run 136 (critic review #18): how a card names the opponent: "vs Gonzaga" at home, "at Gonzaga" away, and "vs Gonzaga
    /// (neutral)" at an invitational, a showcase or a tournament. Neutral games used to read "at" or "vs" by which side the
    /// bracket listed first.
    /// </summary>
    public string At => Home || Neutral ? "vs" : "at";   // H422 (run 373): nobody is "at" the other side on a neutral floor
    public string Versus(string opponent) => Neutral ? $"vs {opponent} (neutral)" : $"{(Home ? "vs" : "at")} {opponent}";
    /// <summary>College (C5, run 96): the conference whose style this game is played in (conference play and its tournament).</summary>
    public string? StyleConference { get; init; }
    /// <summary>Its Schedule &amp; Results filter (#529): the season's part, the tournament's name, or the playoffs (<see cref="ScheduleFilter"/>).</summary>
    public string Group { get; init; } = ScheduleFilter.Regular;
    /// <summary>H8 (run 65): a played game you didn't coach: from before you took this job (a move in the summer or
    /// mid-season, the hiring day included) or while you were out of work. The world keeps every game's score, but box
    /// scores are kept only for the games you coached, so this one has none.</summary>
    public bool NotCoached { get; init; }
}

/// <summary>
/// Stage 3, manage any club: the parts of the session that work the same whether your club is in the NABL or in a
/// league abroad: finding clubs, your league's table, your games, your record and your players' stats.
/// The NABL still runs on its own schedule; a club abroad plays its league and continental fixtures from the world.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>Any club in the game: the NABL first, then the world.</summary>
    public Team? FindTeam(int id) => League.Teams.FirstOrDefault(t => t.Id == id) ?? World.TeamById(id);

    /// <summary>Your club plays in the NABL.</summary>
    public bool InNabl => League.Teams.Contains(HumanTeam);
    /// <summary>Your club plays in a league abroad.</summary>
    public bool Abroad => !InNabl;
    /// <summary>The overseas league your club plays in (null in the NABL).</summary>
    public WorldCompetition? HumanLeague => InNabl ? null : World.LeagueOf(HumanTeam);
    public string HumanLeagueName => InCollege ? MyConference!.Name : HumanLeague?.Profile.Name ?? League.Name;

    /// <summary>You coach a college program (slice C2, #168). <see cref="Abroad"/> is true too: the NABL plays on without you.</summary>
    public bool InCollege => World.College?.Programs.Contains(HumanTeam) == true;

    /// <summary>H1021 (run B4): where a letter sends you for jobs and the schedule. A college coach's menu has Program, with "Jobs &amp; schedule" on it, not Board.</summary>
    internal string JobsPage => Employed && InCollege ? "Program page (Jobs & schedule)" : "Board page";
    /// <summary>Your program's conference (null outside college).</summary>
    public College.ConferenceInfo? MyConference =>
        InCollege && World.College!.ConferenceOf.TryGetValue(HumanTeam.Id, out var key) ? College.CollegeWorld.Conferences.First(c => c.Key == key) : null;
    /// <summary>The key the board's expectations are filed under: "nabl", an overseas league's key, or "college".</summary>
    public string MyLeagueKey => InCollege ? "college" : HumanLeague?.Key ?? "nabl";
    /// <summary>Who judges you: the owner, or a college program's athletic director.</summary>
    public string BossTitle => InCollege ? "athletic director" : "owner";

    /// <summary>Your club's level in the USA pyramid: 1 = NABL, 2-5 the tiers below; 0 for leagues abroad.</summary>
    public int MyLevel => InNabl ? 1 : HumanLeague is { } c ? UsaPyramid.Level(c.Key) : 0;
    /// <summary>The pyramid level of a league by key (1 = NABL, 0 = outside the USA).</summary>
    public static int LevelOf(string key) => key == "nabl" ? 1 : UsaPyramid.IsPyramid(key) ? UsaPyramid.Level(key) : 0;

    /// <summary>The league a club plays in, as the board sees it.</summary>
    public LeagueContext ContextOf(Team t) =>
        League.Teams.Contains(t) ? LeagueContext.Nabl(League) : World.LeagueOf(t) is { } c ? LeagueContext.Of(c)
        : World.College is { } cw && cw.Programs.Contains(t) ? LeagueContext.College(cw, t) : LeagueContext.Nabl(League);

    /// <summary>A college conference's table from its conference games (ties: the better rating).</summary>
    public Standings CollegeTable(string conferenceKey)
    {
        var cw = World.College!;
        var st = new Standings(cw.InConference(conferenceKey));
        foreach (var g in cw.Season.Games.Where(g => g.Played && g.Stage == "Conference"))
            if (cw.Program(g.HomeId) is { } h && cw.Program(g.AwayId) is { } a && st.Has(h) && st.Has(a))
                st.Record(h, a, g.HomePts!.Value, g.AwayPts!.Value);
        st.Order = cw.ConferenceTable(conferenceKey).Select(r => r.TeamId).ToList();   // H614 (run 536): one conference table everywhere
        return st;
    }

    /// <summary>A college program's overall record this season: every game it has played.</summary>
    public TeamRecord CollegeRecord(Team program)
    {
        var cw = World.College!;
        var st = new Standings(new[] { program });
        foreach (var g in cw.GamesOf(program.Id).Where(g => g.Played))
        {
            bool home = g.HomeId == program.Id;
            var opp = cw.Program(home ? g.AwayId : g.HomeId);
            if (opp == null) continue;
            var r = st[program];
            int us = home ? g.HomePts!.Value : g.AwayPts!.Value, them = home ? g.AwayPts!.Value : g.HomePts!.Value;
            r.PointsFor += us; r.PointsAgainst += them;
            if (us > them) { r.Wins++; if (home) r.HomeWins++; } else { r.Losses++; if (home) r.HomeLosses++; }
        }
        return st[program];
    }

    /// <summary>Box scores of your college games this session (the college season keeps scores and stat lines).</summary>
    public Dictionary<string, GameResult> CollegeResults { get; } = new();
    private static string Key(College.CollegeGame g) => $"college:{g.Date:yyyyMMdd}:{g.HomeId}:{g.AwayId}";

    /// <summary>Box scores of your games abroad this session (the world keeps scores and stat lines; these add the detail).</summary>
    public Dictionary<string, GameResult> AbroadResults { get; } = new();
    private static string Key(WorldCompetition c, Fixture f) => AbroadKey(c.Key, f);
    /// <summary>The key of a game below the NBA or abroad. Run 56 added the date: fixture indices start again every
    /// season, so "usa5:12" in a third season used to find the first season's game 12.</summary>
    public static string AbroadKey(string competition, Fixture f) => $"{competition}:{f.Date:yyyyMMdd}:{f.Index}";

    /// <summary>Keep the newest <paramref name="max"/> box scores, judged by the date in their key (both kinds carry it
    /// as their second part). Run 56: removing <c>Keys.First()</c> dropped the game just added once the dictionary had
    /// been full, because a dictionary reuses the freed slot (and lists it first), so every later box was lost.</summary>
    public static void KeepNewest(Dictionary<string, GameResult> boxes, int max = 200)
    {
        if (boxes.Count <= max) return;
        var keep = boxes.OrderByDescending(kv => KeyDate(kv.Key)).ThenByDescending(kv => kv.Key, StringComparer.Ordinal).Take(max).ToList();
        boxes.Clear();
        foreach (var (k, v) in keep) boxes[k] = v;
    }

    internal static int KeyDate(string key)
    {
        var parts = key.Split(':');
        return parts.Length >= 3 && parts[1].Length == 8 && int.TryParse(parts[1], out var d) ? d : 0;
    }

    /// <summary>An overseas league's regular-season table built from its results.</summary>
    public Standings TableOf(WorldCompetition comp)
    {
        var st = new Standings(comp.Clubs);
        foreach (var f in comp.Season.Fixtures)
            if (f.Played && f.Stage == CompetitionSeason.RegularSeason && World.TeamById(f.HomeId) is { } h && World.TeamById(f.AwayId) is { } a && st.Has(h) && st.Has(a))
                st.Record(h, a, f.HomePts!.Value, f.AwayPts!.Value);
        return st;
    }

    /// <summary>Any club's regular-season record in its own league (NABL or abroad).</summary>
    /// <remarks>H1030 (run B5): in a summer with a national tournament the clubs have changed league while the tables are still last
    /// season's, so a promoted club has no row in its new league's (the Board page crashed on its open job) and a relegated one
    /// none that is played. Both carry the season they had.</remarks>
    public TeamRecord RecordOf(Team t)
    {
        if (Standings.Has(t)) return Standings[t];
        if (World.College?.Programs.Contains(t) == true) return CollegeRecord(t);
        if (World.LeagueOf(t) is { } c && TableOf(c) is var table && table.Has(t) && table[t].Games > 0) return table[t];
        var rec = new TeamRecord { Team = t };
        foreach (var f in World.Competitions.Where(x => x.Profile.Kind == CompetitionKind.Domestic).SelectMany(x => x.Season.Fixtures))
        {
            if (!f.Played || f.Stage != CompetitionSeason.RegularSeason || (f.HomeId != t.Id && f.AwayId != t.Id)) continue;
            int us = f.HomeId == t.Id ? f.HomePts!.Value : f.AwayPts!.Value, them = f.HomeId == t.Id ? f.AwayPts!.Value : f.HomePts!.Value;
            if (us > them) rec.Wins++; else rec.Losses++;
            rec.PointsFor += us; rec.PointsAgainst += them;
        }
        return rec;
    }

    /// <summary>Your league's standings (the NABL's, or your overseas league's).</summary>
    public Standings MyStandings => InCollege ? CollegeTable(MyConference!.Key) : HumanLeague is { } c ? TableOf(c) : Standings;

    /// <summary>
    /// H318 (run 324): a club outside the NBA and college whose own league still has regular-season games to play. The session's
    /// phase follows the NBA's calendar, so abroad it can read "postseason" with league games left (Real Madrid, Apr 13 2027:
    /// "Finished 22-7 … missed by 3" with five to play).
    /// </summary>
    public bool MyLeagueGamesLeft => Employed && !InNabl && !InCollege && HumanLeague is { } c
        && c.Season.Fixtures.Any(f => !f.Played && f.Stage == Hardwood.Core.World.CompetitionSeason.RegularSeason
                                      && (f.HomeId == HumanTeam.Id || f.AwayId == HumanTeam.Id));

    /// <summary>
    /// CS2 (run 126): the record the board's win target is judged on. In college that's the regular season only (no conference
    /// tournament, no March Madness: those are judged by how far the program went); elsewhere it's <see cref="MyRecord"/>.
    /// </summary>
    public TeamRecord MyBoardRecord => InCollege ? CollegeRegularRecord(HumanTeam) : MyRecord;

    /// <summary>H631 (run 462): hired this season, with fewer than five games of his own played and the season not yet
    /// reviewed: the board hasn't judged him (the Board page says it "starts judging after five games"), so the mood word
    /// isn't "Secure" on his first morning. A late hire whose season was reviewed reads the review's mood (review Low).
    /// H834 (run 550): nor has it judged a man hired once the club's season was over: those games were before him.</summary>
    public bool NotYetJudged => Employed && Job.Current is { } e && Job.HiredSeason == e.Season && e.Season != 0
        && e.Achieved == null && (HiredAfterSeason() || MyJudgedRecord is var r && r.Wins + r.Losses < 5);

    /// <summary>H265 (run 375): the record the board judges you on: your own games in a season you joined mid-way.</summary>
    public (int Wins, int Losses, bool Own) MyJudgedRecord => Jobs.Board.JudgedRecord(Job, Job.Current?.Season ?? 0, MyBoardRecord.Wins, MyBoardRecord.Losses);

    /// <summary>CS2: a program's regular-season record (<see cref="College.CollegeWorld.IsRegularSeason"/>).</summary>
    public TeamRecord CollegeRegularRecord(Team program)
    {
        var (w, l) = World.College!.RegularSeasonRecord(program.Id);
        return new TeamRecord { Team = program, Wins = w, Losses = l };
    }

    /// <summary>Your record: in college, every game (the conference table is <see cref="MyTable"/>).</summary>
    public TeamRecord MyRecord => InCollege ? CollegeRecord(HumanTeam) : MyStandings.Has(HumanTeam) ? MyStandings[HumanTeam] : new TeamRecord { Team = HumanTeam };
    /// <summary>The table you're ranked in: your NABL conference, or your whole overseas league.</summary>
    public List<TeamRecord> MyTable => InNabl ? Standings.Conference(HumanTeam.Conference) : MyStandings.All();
    public string MyTableName => InNabl ? HumanTeam.Conference.ToString() : HumanLeagueName;
    /// <summary>
    /// K20 (run 155): your place as Home and Standings show it. Before a college conference's first game every record is 0-0,
    /// so those pages order the conference by overall record (H81, H134); the inbox's place now reads the same order
    /// (Duke was "4th" in the inbox and 2nd on Standings on Dec 24).
    /// </summary>
    public int MyRank => MyShownTable.FindIndex(r => r.Team == HumanTeam) + 1;

    /// <summary>K20: <see cref="MyTable"/>, ordered by overall record before college conference play (as Home and Standings show it).</summary>
    public List<TeamRecord> MyShownTable
    {
        get
        {
            var t = MyTable;
            if (!InCollege || t.Count == 0 || t.Any(r => r.Games > 0)) return t;
            return t.Select(r => CollegeRecord(r.Team)).OrderByDescending(r => r.WinPct).ThenByDescending(r => r.Wins).ThenByDescending(r => r.PointDiff).ToList();
        }
    }

    /// <summary>Your club's games this season in every competition, in date order.</summary>
    public List<MyGame> MyGames()
    {
        var list = new List<MyGame>();
        var us = HumanTeam;
        if (InNabl)
        {
            foreach (var g in Schedule.Where(g => g.Home == us || g.Away == us))
            {
                Results.TryGetValue(g.Index, out var r);
                var (mine, theirs) = r == null ? (null as int?, null as int?) : r.Home.Team == us ? (r.Home.Points, r.Away.Points) : (r.Away.Points, r.Home.Points);
                // Run 223: a cup group game is still a league game; its tile says so.
                list.Add(new MyGame(g.Date, g.Home == us ? g.Away : g.Home, g.Home == us, League.Name, IsCupGame(g) ? NbaCup.Name : "Regular season", mine, theirs, r) { Group = ScheduleFilter.Regular });
            }
            // Run 223: the cup's knockout games (extra games, not in the standings).
            foreach (var t in Cup?.Ties.Where(t => t.HomeId == us.Id || t.AwayId == us.Id) ?? Enumerable.Empty<CupTie>())
            {
                bool home = t.HomeId == us.Id;
                list.Add(new MyGame(t.Date, League.TeamById(home ? t.AwayId : t.HomeId), home, NbaCup.Name, t.Round,
                    t.Played ? (home ? t.HomePoints : t.AwayPoints) : null, t.Played ? (home ? t.AwayPoints : t.HomePoints) : null, t.Result)
                    { Group = NbaCup.Name, Neutral = t.Neutral });
            }
            foreach (var se in PlayoffSeries.Where(s => s.Higher == us || s.Lower == us))
            foreach (var r in se.Games)
            {
                bool home = r.Home.Team == us;
                list.Add(new MyGame(r.Date ?? Today, home ? r.Away.Team : r.Home.Team, home, League.Name, se.Round,
                    home ? r.Home.Points : r.Away.Points, home ? r.Away.Points : r.Home.Points, r) { Group = ScheduleFilter.ProGroup(League.Name, se.Round, League.Name) });
            }
            // A promotion playoff (run 102) is in tier 2's fixtures.
            foreach (var (comp, f) in World.FixturesOf(us.Id))
            {
                bool home = f.HomeId == us.Id;
                if (World.FixtureTeam(home ? f.AwayId : f.HomeId) is not { } opp) continue;
                AbroadResults.TryGetValue(Key(comp, f), out var r);
                list.Add(new MyGame(f.Date, opp, home, comp.Profile.Name, f.Stage,
                    f.Played ? (home ? f.HomePts : f.AwayPts) : null, f.Played ? (home ? f.AwayPts : f.HomePts) : null, r)
                    { Group = ScheduleFilter.ProGroup(comp.Profile.Name, f.Stage, HumanLeagueName) });
            }
            list.AddRange(MyNationalCupGames());   // run 499
            return list.OrderBy(g => g.Date).ToList();
        }
        if (InCollege)
        {
            var cw = World.College!;
            foreach (var g in cw.GamesOf(us.Id))
            {
                bool home = g.HomeId == us.Id;
                var opp = cw.Program(home ? g.AwayId : g.HomeId);
                if (opp == null) continue;
                CollegeResults.TryGetValue(Key(g), out var r);
                // Short labels for the schedule: conference games carry the conference's short name, non-conference games none,
                // events their name (and the round for March Madness).
                string comp = g.Event ?? HumanLeagueName;
                string stage = g.Event == College.CollegeWorld.Madness ? College.CollegeWorld.RoundName(g.Round)
                    : g.Event == College.CollegeWorld.Nit ? College.CollegeWorld.NitRoundName(g.Round)
                    : g.Stage == "Conference" ? MyConference!.Short : "Regular season";
                list.Add(new MyGame(g.Date, opp, home, comp, stage,
                    g.Played ? (home ? g.HomePts : g.AwayPts) : null, g.Played ? (home ? g.AwayPts : g.HomePts) : null, r)
                {
                    OpponentRank = g.Played ? (home ? g.AwayRank : g.HomeRank) : cw.Rank(opp.Id),
                    OurRank = g.Played ? (home ? g.HomeRank : g.AwayRank) : cw.Rank(us.Id),
                    Group = ScheduleFilter.CollegeGroup(g.Event, g.Stage),
                    Rivalry = cw.RivalryOf(us.Id, opp.Id),
                    Neutral = g.IsNeutral(),
                    StyleConference = cw.StyleConference(g),
                    NotCoached = g.Played && r == null && (g.Date <= Job.HiredOn || !Job.Employed),
                });
            }
            return list;
        }
        foreach (var (comp, f) in World.FixturesOf(us.Id))
        {
            bool home = f.HomeId == us.Id;
            var opp = World.FixtureTeam(home ? f.AwayId : f.HomeId);
            if (opp == null) continue;
            AbroadResults.TryGetValue(Key(comp, f), out var r);
            list.Add(new MyGame(f.Date, opp, home, comp.Profile.Name, f.Stage,
                f.Played ? (home ? f.HomePts : f.AwayPts) : null, f.Played ? (home ? f.AwayPts : f.HomePts) : null, r)
                { Group = ScheduleFilter.ProGroup(comp.Profile.Name, f.Stage, HumanLeagueName), NotCoached = f.Played && r == null && (f.Date <= Job.HiredOn || !Job.Employed),
                  Neutral = FinalFourHost.IsRound(comp.Profile, f.Stage), Venue = FinalFourHost.Of(comp, f)?.ToString() ?? "" });   // H934
        }
        // Run 499: a US pyramid club's National Cup ties, in date order with its league games.
        if (MyClubInPyramid) { list.AddRange(MyNationalCupGames()); return list.OrderBy(g => g.Date).ToList(); }
        return list;
    }

    /// <summary>H834 (run 550): hired for the coming season, the club's last one over. Not the same as <see cref="HiredAfterSeason"/>:
    /// a man hired between the regular season and a playoff still has games to coach and this season's goal.
    /// H987 (run 584): while a tournament holds the summer the clubs' year has moved on, and the season he was hired for is still to begin.</summary>
    public bool HiredForNextSeason => Employed && (Job.HiredSeason > League.Season || BetweenSeasons && Job.HiredSeason == League.Season);

    /// <summary>Hired this season after your club's regular season ended: its record isn't yours to be judged on.</summary>
    public bool HiredAfterSeason()
    {
        var s = this; var job = Job; var t = HumanTeam;
        if (job.HiredOn == default) return false;
        if (job.HiredSeason > s.League.Season || HiredForNextSeason) return true;   // H80 (run 105): a summer hire is hired for next season
        if (job.HiredSeason != s.League.Season) return false;
        // H180 (run 172): a college program's games are on the college season, not the pro schedule (the fallback below kept a
        // summer hire's own season "before you came" for a whole year).
        var mine = s.InCollege
            ? s.World.College!.GamesOf(t.Id).Where(g => g.Played).Select(g => g.Date).ToList()
            // H249 (run 248): every competition's games, not only the top league's schedule (a tier-5 club's own full season
            // read "before you came" all year because its games aren't on `Schedule`). In the top league, its regular season only.
            : s.MyGames().Where(g => !s.InNabl || g.Group == ScheduleFilter.Regular).Select(g => g.Date).ToList();   // review: the top league's regular season, as before
        // Review of run 172: a mid-season college hire has regular-season games still to play, so the season is his.
        if (s.InCollege && s.World.College!.GamesOf(t.Id).Any(g => !g.Played && College.CollegeWorld.IsRegularSeason(g))) return false;
        if (mine.Count > 0) return job.HiredOn > mine.Max();
        if (s.InCollege) return false;   // no game played yet this season: it is all yours
        return job.HiredOn.Month is >= 5 and <= 9;   // a league whose games aren't on your schedule: after the spring
    }

    /// <summary>
    /// K70's Home half (run 340): the titles your club won this season, once the season review has judged it ("NBA champions",
    /// "EuroLeague champions"), for Home's header until next season's goal is set. Worcester won its league's playoffs as the
    /// 9th-best record and Home read only "38-24 · 9th". Empty before the review, for a summer hire and when out of work.
    /// </summary>
    public IReadOnlyList<string> SeasonHonours()
    {
        var list = new List<string>();
        if (!Employed || Job.Current is not { Achieved: { } achieved } e || HiredAfterSeason()) return list;
        // Review (run 340): a club that has since moved league (promoted in a held summer) won last season's league, not this one.
        bool moved = !InCollege && e.League.Length > 0 && e.League != MyLeagueKey;
        if (achieved == Jobs.SeasonGoal.Title)
            list.Add(InCollege ? "National champions" : moved ? "Champions" : $"{(InNabl ? Hardwood.Core.Names.Brand.TopShort : HumanLeagueName)} champions");
        if (!InCollege && ContinentalTitleWon(HumanTeam.Id) is { } c) list.Add($"{c} champions");
        list.AddRange(CupsThisSeason().Select(x => $"{x.Cup} winners"));   // K95 (run 546)
        if (PromotedTo() is { } up) list.Add($"Promoted to {up}");   // K98 (run 554)
        return list;
    }

    /// <summary>Your next unplayed game (today's included).</summary>
    public MyGame? NextMyGame => MyGames().FirstOrDefault(g => !g.Played && g.Date >= Today);

    /// <summary>Run 353: your next game, the top league's playoffs included. The bracket sets a playoff game as the series goes, so it isn't
    /// in <see cref="MyGames"/> until it is played; here it comes from the series. The Pre-game page, Tactics and Rotation read it.</summary>
    public MyGame? NextClubGame
    {
        get
        {
            if (NextMyGame is { } n) return n;
            if (!Employed || !InNabl || Phase != SessionPhase.Postseason || Postseason is not { Complete: false } ps
                || ps.Active.FirstOrDefault(x => x.Higher == HumanTeam || x.Lower == HumanTeam) is not { } se) return null;
            var (home, away) = ps.NextMatchup(se);
            // S1 (run 469): the series' own next day (a day off between games), never before today.
            var on = se.NextOn is { } d && d > Today ? d : Today;
            return new MyGame(on, home == HumanTeam ? away : home, home == HumanTeam, League.Name, se.Round, null, null, null)
                { Group = ScheduleFilter.ProGroup(League.Name, se.Round, League.Name) };
        }
    }

    /// <summary>H875 (run 558): the games of your top-league playoff series still certain to be played, dated as the series' calendar will
    /// date them (one that depends on a result isn't listed). For a page's calendar only: they aren't in <see cref="MyGames"/>.</summary>
    public List<MyGame> SeriesGamesAhead()
    {
        var list = new List<MyGame>();
        if (!Employed || !InNabl || Phase != SessionPhase.Postseason || Postseason is not { Complete: false } ps
            || ps.Active.FirstOrDefault(x => x.Higher == HumanTeam || x.Lower == HumanTeam) is not { } se) return list;
        var on = se.NextOn is { } d && d > Today ? d : Today;
        int certain = se.WinsNeeded - Math.Max(se.HigherWins, se.LowerWins);
        for (int i = 0; i < certain; i++)
        {
            int game = se.GameNumber + i;
            bool home = se.HigherHosts(game) == (se.Higher == HumanTeam);
            list.Add(new MyGame(on, se.Higher == HumanTeam ? se.Lower : se.Higher, home, League.Name, se.Round, null, null, null)
                { Group = ScheduleFilter.ProGroup(League.Name, se.Round, League.Name) });
            on = on.AddDays(PlayoffCalendar.DaysAfter(game, se.WinsNeeded, se.Round == "Finals"));
        }
        return list;
    }

    /// <summary>
    /// H258 (run 252): a senior on your college roster whose college career is over (the title is decided, and this was his
    /// final season). He stays on the roster until the summer, but no screen asks you to talk to him about minutes.
    /// </summary>
    public bool CollegeCareerOver(Player p) =>
        InCollege && World.College is { } c && c.Season.ChampionId != null && c.Season.Year == College.CollegeWorld.SchoolYear(Today)
        && HumanTeam.Roster.Contains(p) && c.FinalYear(HumanTeam).Contains(p);

    /// <summary>H258: the stats a mood reason is read from: none for a senior whose college career is over (no minutes complaint).</summary>
    public PlayerSeasonStats? MoodStats(Player p) => CollegeCareerOver(p) ? null : MyStats.GetValueOrDefault(p.Id);

    /// <summary>Your players' stats this season: NABL box scores, or every competition's lines abroad.</summary>
    public Dictionary<int, PlayerSeasonStats> MyStats => InNabl ? Stats : StatsOf(HumanTeam);

    /// <summary>The same outside the NBA for any side's men (run 580: the studio reads the opponent's too): in its own shirt, or with
    /// <paramref name="anyClub"/> wherever they played this season, as the Pre-game page's averages count (<see cref="ScoringOf"/>).</summary>
    public Dictionary<int, PlayerSeasonStats> StatsOf(Team team, bool anyClub = false)
    {
        var stats = new Dictionary<int, PlayerSeasonStats>();
        var mine = team.Roster.Select(p => p.Id).ToHashSet();
        var sources = InCollege ? new[] { World.College!.Season.Stats } : World.Playing.Select(c => c.Season.Stats);
        foreach (var source in sources)
        foreach (var (id, l) in source)
        {
            if (!mine.Contains(id) || !anyClub && l.TeamId != team.Id) continue;
            if (!stats.TryGetValue(id, out var s)) stats[id] = s = new PlayerSeasonStats { PlayerId = id, TeamId = l.TeamId, Season = League.Season };
            s.Games += l.G; s.Starts += l.Gs; s.Minutes += l.Min; s.Points += l.Pts; s.DReb += l.Reb; s.Assists += l.Ast; s.Steals += l.Stl; s.Blocks += l.Blk;
            s.FGM += l.Fgm; s.FGA += l.Fga; s.ThreePM += l.Tpm; s.ThreePA += l.Tpa;
        }
        return stats;
    }

    /// <summary>Your club's season is over: no game left to play in any competition (abroad) and not still alive in one between
    /// rounds (H333), or the NABL playoffs are done.</summary>
    public bool HumanSeasonOver =>
        InNabl || !Employed
        || (InCollege ? World.College!.Season.ChampionId != null
            : World.FixturesOf(HumanTeam.Id).All(x => x.fixture.Played)
              && !World.Playing.Any(c => c.Season.Series.Any(s => !s.Complete && (s.HighId == HumanTeam.Id || s.LowId == HumanTeam.Id)))
              && !World.StillInAny(HumanTeam.Id)   // H333: between rounds you're still in (the next round isn't drawn yet)
              && !AwaitingPromotionPlayoff);

    /// <summary>
    /// Run 474 (H661, H662, H620, K73): your club has played its last game of the season in every competition, so nothing
    /// about the next game applies until the summer: no streak press conference, no hurt-starter card, and Continue becomes
    /// "Skip to the summer". Unlike <see cref="HumanSeasonOver"/> it is false in the top league's regular season and while a
    /// top-league club is still alive in the playoffs (a won series waiting for its next round included).
    /// </summary>
    public bool MySeasonDone
    {
        get
        {
            if (!Employed) return false;
            if (Phase == SessionPhase.Offseason) return true;
            if (Phase is not (SessionPhase.RegularSeason or SessionPhase.Postseason)) return false;
            if (InCollege) return World.College?.Season.ChampionId != null && NextMyGame == null;
            if (InNabl)
            {
                if (Phase != SessionPhase.Postseason || Postseason == null || NextClubGame != null) return false;
                if (UsaPyramid.PromotionSeriesOf(World, HumanTeam.Id) is { Complete: false }) return false;
                var last = HumanSeries;
                if (last == null || Postseason.Complete) return true;
                if (!last.Complete) return false;
                if (last.Round == Hardwood.Core.Season.Postseason.ThirdFinal) return true;   // review (run 474): the third-place final ends a season, won or lost
                if (last.Loser != HumanTeam) return false;
                return !last.Round.Contains("Play-In 7/8");   // losing the 7/8 game still leaves the 8th-seed game
            }
            return HumanSeasonOver && NextMyGame == null && World.FixturesOf(HumanTeam.Id).Any(x => x.fixture.Played);
        }
    }

    /// <summary>H724 (run 548): your team has no game left this season. <see cref="MySeasonDone"/>, or, in college, out of March while
    /// others play on: the AD's review and the summer still wait for the national final, but nobody asks about late men, a streak or
    /// who starts next.</summary>
    public bool MyGamesDone => MySeasonDone
        || Employed && InCollege && Phase is SessionPhase.RegularSeason or SessionPhase.Postseason && World.College is { } cw && cw.PlayedOut(HumanTeam.Id);

    /// <summary>H784 (run 548): is this club at the foot of its league's table (<see cref="Jobs.Board.AtTheFoot"/>)?</summary>
    private bool AtTheFoot(Team t) => !InCollege && Jobs.Board.AtTheFoot((League.Teams.Contains(t) ? Standings : World.LeagueOf(t) is { } c ? TableOf(c) : Standings)
        .All().Select(r => (r.Team.Id, r.Wins, r.Losses)), t.Id);

    /// <summary>
    /// H80 (run 105): has this club played its last game of the season? A coach hired after that is hired for next season:
    /// his goal, his first season and the board's review all start with the coming one. Conservative in the top league's
    /// playoffs: only a club that missed them (and has no promotion playoff to play) counts as finished.
    /// </summary>
    public bool ClubSeasonOver(Team t)
    {
        if (Phase == SessionPhase.Offseason) return true;
        if (Phase != SessionPhase.Postseason) return false;
        if (World.College?.Program(t.Id) != null) return World.College.Season.ChampionId != null;
        if (UsaPyramid.PromotionSeriesOf(World, t.Id) is { Complete: false }) return false;
        if (League.Teams.Contains(t)) return !Postseason.Series.Any(s => s.Higher == t || s.Lower == t);
        return World.FixturesOf(t.Id).All(x => x.fixture.Played)
            && !World.Playing.Any(c => c.Season.Series.Any(s => !s.Complete && (s.HighId == t.Id || s.LowId == t.Id)))
            && !World.StillInAny(t.Id);   // H333
    }

    /// <summary>
    /// Run 102: your tier-2 club won its division and waits for the top league's regular season to end, when its promotion
    /// playoff starts. Its season isn't over.
    /// </summary>
    public bool AwaitingPromotionPlayoff =>
        Employed && HumanLeague is { Key: UsaPyramid.Tier2 } c && c.Season.Stage != CompetitionSeason.RegularSeason
        && UsaPyramid.PromotionSeriesOf(World, HumanTeam.Id) == null && Phase is SessionPhase.Preseason or SessionPhase.RegularSeason
        && UsaPyramid.PlaysPromotion(World, League) && UsaPyramid.WonDivision(c, HumanTeam);

    /// <summary>The first day of a career year: a week before the NABL opens, or before your overseas league starts if earlier.</summary>
    public DateOnly CareerYearStart() => FirstDay(OpeningNight, World.LeagueOf(HumanTeam));

    /// <summary>The first day of a season for a club in <paramref name="comp"/> (null: the top league or college). The world setup shows it.</summary>
    public static DateOnly FirstDay(DateOnly openingNight, Hardwood.Core.World.WorldCompetition? comp)
    {
        var day = openingNight.AddDays(-7);
        if (comp == null) return day;
        var start = new DateOnly(openingNight.Year, comp.Profile.Start.Month, comp.Profile.Start.Day).AddDays(-3);
        return start < day ? start : day;
    }

    private (WorldCompetition comp, Fixture fixture)? _liveWorld;

    /// <summary>Play or start today's game for a club abroad. Returns the live game when asked for one.</summary>
    private College.CollegeGame? _liveCollege;
    /// <summary>H106 (run 112): whether today's live game is still to be recorded and will count in <see cref="MyRecord"/>
    /// (a league or college game; not a continental cup or a playoff game). False once FinishLiveDay has recorded it.</summary>
    public bool LiveGameCountsInRecord => _liveCollege != null || _liveScheduled != null
        || (_liveWorld is { } w && w.comp.Profile.Kind == Hardwood.Core.World.CompetitionKind.Domestic
            && w.fixture.Stage == Hardwood.Core.World.CompetitionSeason.RegularSeason);

    private GameSimulator.LiveGame? BeginAbroadGame(bool live, List<GameResult> played)
    {
        _liveWorld = null; _liveCollege = null;
        if (Employed && InCollege)
        {
            // College (C2): your program's games use the full engine with college rules.
            var cw = World.College!;
            if (cw.GameOn(HumanTeam.Id, Today) is not { } cg) return null;
            var (h, a) = (cw.Program(cg.HomeId)!, cw.Program(cg.AwayId)!);
            if (live)
            {
                _liveCollege = cg;
                return _sim.StartLive(h, a, cw.GameRules(cg), _rng.NextULong(), Today);
            }
            var cr = _sim.Simulate(h, a, cw.GameRules(cg), _rng.NextULong(), keepLog: true, date: Today);
            RecordCollege(cg, cr);
            played.Add(cr);
            return null;
        }
        // A top-league club plays only a promotion playoff here (run 102).
        if (!Employed || World.GameOn(HumanTeam.Id, Today) is not { } g) return null;
        var home = World.FixtureTeam(g.fixture.HomeId)!; var away = World.FixtureTeam(g.fixture.AwayId)!;
        if (live)
        {
            _liveWorld = g;
            return _sim.StartLive(home, away, FinalFourHost.RulesFor(g.comp, g.fixture), _rng.NextULong(), Today);
        }
        var r = _sim.Simulate(home, away, FinalFourHost.RulesFor(g.comp, g.fixture), _rng.NextULong(), keepLog: true, date: Today);
        RecordAbroad(g.comp, g.fixture, r);
        played.Add(r);
        return null;
    }

    private void RecordCollege(College.CollegeGame g, GameResult r)
    {
        World.College!.Record(g, r);
        CollegeResults[Key(g)] = r;
        KeepNewest(CollegeResults);
        ReportGame(r);
        ReportRivalry(g);
        // Slice 10 (run 201): career wins and March firsts are told as they happen.
        if (Employed && InCollege && (g.HomeId == HumanTeam.Id || g.AwayId == HumanTeam.Id)) ReportMilestones();
    }

    /// <summary>C5 part 1 (run 94): after your program plays a rival, one inbox line with the result and the series. No random numbers.</summary>
    private void ReportRivalry(College.CollegeGame g)
    {
        var cw = World.College!;
        int us = HumanTeam.Id;
        if (!Employed || !InCollege || (g.HomeId != us && g.AwayId != us) || g.WinnerId is not { } w) return;
        int them = g.HomeId == us ? g.AwayId : g.HomeId;
        if (cw.RivalryOf(us, them) is not { } rv || cw.Program(them) is not { } opp) return;
        bool won = w == us;
        int ours = g.HomeId == us ? g.HomePts!.Value : g.AwayPts!.Value, theirs = g.HomeId == us ? g.AwayPts!.Value : g.HomePts!.Value;
        string title = rv.Name != null ? $"{rv.Name}: {(won ? "a win" : "a loss")} against {opp.City}, {ours}-{theirs}"
            : $"{(won ? "Beat" : "Lost to")} {(rv.InState ? "in-state rival" : "rival")} {opp.City}, {ours}-{theirs}";
        string body = $"{(won ? "You won" : "You lost")} {rv.Label} {RivalryPlace(g, us)}. "
            + (cw.SeriesLine(us, them) is { } line ? line + "." : "");
        // Slice 9 (run 200): the rival's head coach has his say, in his own voice.
        if (cw.BenchOf(them) is { } coach)
            // H610 (run 444): "the Bradley Braves' head coach", not "Bradley Braves's"; H995 (run B3): "The Citadel Bulldogs'", not "the The Citadel"; the quote varies by the game's date.
            body += $"\n\n{coach.Name}, {Possessive(opp.TheFullName)} head coach {coach.SeasonText}: "
                + College.RivalCoaches.RivalryQuote(coach, !won, HumanTeam.City, rv.Label, g.Date.DayNumber, Math.Abs(ours - theirs),
                    Inbox.Where(m => m.Category == "League" && m.Body.Contains(" head coach ", StringComparison.Ordinal)).OrderByDescending(m => m.Id).Select(m => m.Body).ToList());
        Post(title, body, "League");
    }

    /// <summary>H958 (run 576): where a rivalry game was played. The neutral floor is asked first (the bracket lists one side as the home side:
    /// Duke lost the ACC tournament final "at home"), and the event is named: "on a neutral court, in the ACC tournament final".</summary>
    internal string RivalryPlace(College.CollegeGame g, int us)
    {
        if (!g.IsNeutral()) return g.HomeId == us ? "at home" : "on the road";
        string ev = g.Event!;
        bool final = g.Stage is "Conference tournament" or "Invitational" or "March Madness" && World.College!.Season.RoundDates.TryGetValue(ev, out var days) && days.Count > 1 && g.Round == days.Count - 1;
        return "on a neutral court, in " + (ev.StartsWith("The ", StringComparison.Ordinal) ? "the " + ev[4..] : ev == College.CollegeWorld.Madness ? final ? "the national final" : ev : "the " + ev)
            + (final && ev != College.CollegeWorld.Madness ? " final" : "");
    }

    private void RecordAbroad(WorldCompetition comp, Fixture f, GameResult r)
    {
        World.Record(comp, f, r);
        AbroadResults[Key(comp, f)] = r;
        KeepNewest(AbroadResults);
        var series = f.SeriesId is { } sid ? comp.Season.Series.FirstOrDefault(x => x.Id == sid) : null;
        ReportGame(r, knockout: series != null);
        if (series is { Complete: true }) ReportWorldSeries(comp, series);
    }

    /// <summary>Older saves paid staff abroad a sixth of NABL wages whatever the league; put them on the league's scale.</summary>
    private void FixStaffPay()
    {
        if (!Employed || !Abroad || HumanTeam.Staff.Count == 0) return;
        double limit = Budgets.StaffScale(MySalaryScale) * 1.5;
        if (HumanTeam.Staff.Any(st => st.Salary > Generation.StaffGenerator.SalaryFor(st) * limit + 1000)) Budgets.ScaleStaff(HumanTeam, MySalaryScale);
    }

    /// <summary>H999 (run 586): the staff a club's standing brings: about 9 at an ordinary one, as before, 7 at the foot and 13 at the top.</summary>
    internal static double StaffStandard(double prestige) => Math.Clamp(9 + (prestige - 37.5) * 0.13, 7, 13);

    /// <summary>A club abroad without staff (the world doesn't give them any) gets a full team when you take over.</summary>
    private void EnsureStaff(Team t)
    {
        if (t.Staff.Count > 0) return;
        // H999 (run 586): the staff came from the career's stream alone, so Real Madrid, Duke and a fifth-tier club all opened with the same five
        // people. They come from the club's own stream now, as good as the club's standing. The two old draws are still taken, so nothing after them moves.
        _rng.NextULong(); _rng.NextGaussian(9, 2);
        var rng = new Rng(Seed ^ 0x57AF_F586_0000_0001UL ^ ((ulong)(uint)t.Id * 0x9E3779B97F4A7C15UL) ^ ((ulong)(uint)League.Season << 40));
        var gen = new Generation.StaffGenerator(rng);
        int quality = (int)Math.Round(Math.Clamp(rng.NextGaussian(StaffStandard(JobPrestige(t)), 1.5), 5, 15));
        int firstId = League.NextStaffId;
        for (; ; quality--)
        {
            foreach (var role in Enum.GetValues<StaffRole>())
            {
                var st = gen.Generate(League, role, Today, quality);
                st.TeamId = t.Id;
                t.Staff.Add(st);
            }
            Budgets.ScaleStaff(t, MySalaryScale);
            // The best it can pay: a fifth-tier club that drew good men gave them a sixth of its revenue.
            if (quality <= 4 || !t.Money.Ready || t.Money.Revenue <= 0 || t.Staff.Sum(x => x.Salary) <= t.Money.Revenue * StaffShareMax) return;
            t.Staff.Clear(); League.NextStaffId = firstId;
        }
    }

    /// <summary>H999 (run 586): the most of its revenue a club's first staff may cost (about a tenth is usual in the lower divisions).</summary>
    internal const double StaffShareMax = 0.14;

    /// <summary>
    /// Overseas and lower-tier clubs change coaches too; while you're out of work, their openings are yours to apply for.
    /// U2 part 2 (run 479, H661): each league's clubs change coach the day that league's season is complete
    /// (<see cref="LeagueSeasonEndDay"/>); the summer turns only a league whose season hasn't finished by then.
    /// </summary>
    private void WorldCoachingChanges()
    {
        foreach (var comp in World.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic))
            LeagueCoachingChanges(comp);
    }

    /// <summary>U2 part 2 (run 479): the day a domestic league's season is complete (its final played), its computer-run clubs
    /// change coaches, as a tier-5 club out on Apr 6 is reviewed that day (run 478). The NBA's clubs keep the shared summer.</summary>
    private void LeagueSeasonEndDay()
    {
        if (Phase is not (SessionPhase.RegularSeason or SessionPhase.Postseason)) return;
        foreach (var comp in World.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic && c.Season.IsComplete && c.Season.Year == League.Season
            && c.Season.Participants.Count >= 2 && !GameWorld.PromotionPending(c.Season)))   // review of PR #560: not mid promotion playoff, not an empty league
            LeagueCoachingChanges(comp);
    }

    /// <summary>
    /// One league's season-end coaching changes, once a season. They draw on the league's own stream (the session's seed, the
    /// league and the season), not the session's main one, so the day they come doesn't move the rest of the world's numbers,
    /// and a league turned in April isn't turned again in June or after a reload (<see cref="LeagueChangesDone"/>, saved).
    /// </summary>
    private void LeagueCoachingChanges(WorldCompetition comp)
    {
        string done = $"{comp.Key}:{League.Season}";
        if (LeagueChangesDone.Contains(done)) return;
        LeagueChangesDone.Add(done);
        LeagueChangesDone.RemoveAll(k => KeySeason(k) is int y && y < League.Season - 1);   // keep last season's and this one's
        var rng = LeagueStream(comp.Key, League.Season);
        var table = TableOf(comp);
        foreach (var t in Board.AiSeasonChanges(LeagueContext.Of(comp), t => table[t].Wins, rng, ControlledTeamId, League.Season, champion: t => WonATitle(t) || StillPlaying(t)))
            CoachLeaves(t, "parted ways with", rng);
        // Run 572: the NBA can finish while this league's last series is on (Brazil's, Jun 14 2027, seed 31); nobody still alive in it
        // changes coach (between two rounds too), or the champion-to-be sacks the man about to win it.
        bool StillPlaying(Team t) => !comp.Season.IsComplete && comp.Season.Series.Any(x => x.HighId == t.Id || x.LowId == t.Id)
            && !comp.Season.Series.Any(x => x.LoserId == t.Id);
    }

    /// <summary>U2 part 2 (run 479): the leagues whose season-end coaching changes are made, as "key:season" (saved, optional;
    /// older saves have none, so a league finished before the save turns the next day, once).</summary>
    internal List<string> LeagueChangesDone { get; } = new();

    private static int? KeySeason(string k) => k.LastIndexOf(':') is int i && i > 0 && int.TryParse(k[(i + 1)..], out int y) ? y : null;

    /// <summary>A league's own random stream for one season (FNV-1a of the key, so it's the same in every process).</summary>
    internal Rng LeagueStream(string key, int season)
    {
        ulong h = 0xCBF29CE484222325UL;
        foreach (char ch in key) { h ^= ch; h *= 0x100000001B3UL; }
        return new Rng(Seed ^ h ^ ((ulong)season << 32) ^ 0x0C0AC4E5UL);
    }
}
