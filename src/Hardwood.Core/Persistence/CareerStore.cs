using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Jobs;
using Hardwood.Core.Season;
using Microsoft.Data.Sqlite;

namespace Hardwood.Core.Persistence;

/// <summary>
/// Save format 9: your coach, every club's owner and computer coach, and your job (board confidence, expectations,
/// open jobs). Saves from before format 9 get a default coach, generated owners and a fresh job at their club.
/// </summary>
public static class CareerStore
{
    public static void SaveCareer(this SaveFile file, GameSession s)
    {
        using var conn = file.OpenConnection();
        CreateSchema(conn);
        using var tx = conn.BeginTransaction();
        WriteCareer(conn, s);
        tx.Commit();
    }

    /// <summary>P1 (run 256): the writes of <see cref="SaveCareer"/>, inside the caller's transaction, so
    /// <see cref="SaveAllStore.SaveAll"/> can write all five stores as one. The schema must already exist.</summary>
    internal static void WriteCareer(SqliteConnection conn, GameSession s)
    {
        SaveFile.Exec(conn, "DELETE FROM career_meta;");
        void Put(string k, string v) => SaveFile.Exec(conn, "INSERT INTO career_meta(key, value) VALUES($k, $v)", ("$k", k), ("$v", v));
        Put("coach", SaveFile.ToJson(s.Coach));
        Put("job", SaveFile.ToJson(s.Job));
        var clubs = AllClubs(s);
        Put("owners", SaveFile.ToJson(clubs.ToDictionary(t => t.Id, t => t.Owner)));
        Put("coaches", SaveFile.ToJson(clubs.ToDictionary(t => t.Id, t => t.CoachName)));
        Put("money", SaveFile.ToJson(clubs.ToDictionary(t => t.Id, t => t.Money)));
        Put("transfers", SaveFile.ToJson(new TransferState(s.TransferLog, s.IncomingBids, s.AgreedFees, s.MyBids, s.TransferTargets, s.DraftBoard, s.WaivedPlayers, s.SummerRosterIds, s.SummerBegan, s.Listings.Count > 0 ? s.Listings : null)));
        Put("digest", SaveFile.ToJson(new DigestState(s.WorldDigest, s.LastDigest, s.WeekResults, s.WeekKnocks, s.WeekRecruiting,
            s.JobOpenings, s.WeeklyMarks.Jobs, s.WeeklyMarks.Results)));
        Put("inbox", SaveFile.ToJson(s.InboxSettings));
        Put("head_to_head", SaveFile.ToJson(s.HeadToHeadBook));
        Put("carousel", SaveFile.ToJson(s.Carousel)); // CS9 (run 191); missing before v0.179.0
        if (s.CarouselSpring != 0) Put("carousel_spring", s.CarouselSpring.ToString(System.Globalization.CultureInfo.InvariantCulture)); // U2 (run 478)
        if (s.LeagueChangesDone.Count > 0) Put("league_changes", SaveFile.ToJson(s.LeagueChangesDone)); // U2 part 2 (run 479)
        if (s.ActiveLoans.Count > 0 || s.LoanOffers.Count > 0) Put("loans", SaveFile.ToJson(new LoanState(s.ActiveLoans, s.LoanOffers))); // L6 (run 488)
        if (s.ContenderPush is { } push) Put("contender_push", SaveFile.ToJson(push)); // H665 (run 483)
        if (s.FreeAgencyClassBook is { } fac) Put("fa_class", SaveFile.ToJson(fac)); // run 519: the free agency tracker's class
        if (s.ClosingSquads is { } closing && s.KeepsClosingSquads) Put("closing_squads", SaveFile.ToJson(closing)); // run 534: last season's squads, while the season preview needs them
        if (s.NamePackApplied is { } pack) Put("name_pack", pack);
        // Bugs #18 and #19 (run 55): the box scores of your college games and your games below the NBA lived only in the
        // session, so after a reload their schedule rows had a score and no box. They are kept here now (at most 200 each).
        Put("side_boxes", SaveFile.ToJson(
            s.CollegeResults.Select(kv => SideBox.From("college", kv.Key, kv.Value))
             .Concat(s.AbroadResults.Select(kv => SideBox.From("abroad", kv.Key, kv.Value))).ToList()));
    }

    public static void LoadCareer(this SaveFile file, GameSession s)
    {
        using var conn = file.OpenConnection();
        CreateSchema(conn);
        string? Get(string key)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT value FROM career_meta WHERE key = $k";
            cmd.Parameters.AddWithValue("$k", key);
            return cmd.ExecuteScalar() as string;
        }
        var clubs = AllClubs(s);
        if (Get("owners") is { } oj && SaveFile.FromJson<Dictionary<int, Owner>>(oj) is { } owners)
            foreach (var t in clubs) if (owners.TryGetValue(t.Id, out var o)) t.Owner = o;
        if (Get("coaches") is { } cj && SaveFile.FromJson<Dictionary<int, string>>(cj) is { } names)
            foreach (var t in clubs) if (names.TryGetValue(t.Id, out var n)) t.CoachName = n;
        if (Get("money") is { } mj && SaveFile.FromJson<Dictionary<int, ClubFinance>>(mj) is { } money)
            foreach (var t in clubs) if (money.TryGetValue(t.Id, out var m) && m != null) t.Money = m;
        s.World.MarkTightMoney();   // L5 (run 485): the flag isn't saved
        if (Get("transfers") is { } tj && SaveFile.FromJson<TransferState>(tj) is { } ts)
        {
            s.TransferLog.Clear(); s.TransferLog.AddRange(ts.Log ?? new());
            s.IncomingBids.Clear(); s.IncomingBids.AddRange(ts.Incoming ?? new());
            s.AgreedFees.Clear(); foreach (var (k, v) in ts.Agreed ?? new()) s.AgreedFees[k] = v;
            s.MyBids.Clear(); s.MyBids.AddRange(ts.Mine ?? new());
            s.TransferTargets.Clear(); s.TransferTargets.AddRange(ts.Targets ?? new());   // run 364; older saves have none
            s.DraftBoard.Clear(); s.DraftBoard.AddRange(ts.Board ?? new());   // run 365; older saves have none
            s.WaivedPlayers.Clear(); s.WaivedPlayers.AddRange(ts.Waived ?? new());   // H338 (run 407); older saves have none
            s.SummerRosterIds = ts.SummerRoster;   // H548: abroad, the roster the summer began with; older saves have none (no report)
            s.RestoreListings(ts.Listings ?? new());   // K78 (run 612); older saves have none
            s.SummerBegan = ts.SummerBegan;   // run 458 (K79): the summer's first day; older saves have none (the jump uses today)
        }
        if (Get("digest") is { } dj && SaveFile.FromJson<DigestState>(dj) is { } ds)
        {
            s.WorldDigest.Clear(); s.WorldDigest.AddRange(ds.Items ?? new()); s.LastDigest = ds.Last;
            s.WeekResults.Clear(); s.WeekResults.AddRange(ds.Results ?? new()); s.WeekKnocks.Clear(); s.WeekKnocks.AddRange(ds.Knocks ?? new());
            s.WeekRecruiting.Clear(); s.WeekRecruiting.AddRange(ds.Recruiting ?? new());
            // H1028 (run B5): openings not told yet, and the days the weekly messages count from; older saves have none.
            s.JobOpenings.Clear(); s.JobOpenings.AddRange(ds.Openings ?? new()); s.WeeklyMarks = (ds.JobsPosted, ds.ResultsSince);
        }
                if (Get("coach") is { } coj && SaveFile.FromJson<Coach>(coj) is { } coach) s.Coach = coach;
        if (Get("job") is { } jj && SaveFile.FromJson<JobState>(jj) is { } job) s.Job = job;
        s.NamePackApplied = Get("name_pack");
        s.FreeAgencyClassBook = Get("fa_class") is { } faj ? SaveFile.FromJson<FreeAgencyClass>(faj) : null;   // run 519; older saves have none
        s.ClosingSquads = Get("closing_squads") is { } csj ? SaveFile.FromJson<ClosingSquads>(csj) : null;   // run 534; older saves have none
        // Run 376: with the G League, an older career's clubs abroad put on their own colours, once; a name pack's colours stay.
        if (s.GLeagueJoined && s.NamePackApplied == null) Hardwood.Core.World.ClubColours.Dress(s.World, others: false);
        // #529: a save from before v0.79.0 has no book; it starts counting from this season.
        s.HeadToHeadBook = Get("head_to_head") is { } hj && SaveFile.FromJson<HeadToHeadBook>(hj) is { } book ? book : new HeadToHeadBook();
        s.Carousel.Clear();
        if (Get("carousel") is { } carj && SaveFile.FromJson<List<CarouselMove>>(carj) is { } car) s.Carousel.AddRange(car); // CS9 (run 191)
        s.CarouselSpring = Get("carousel_spring") is { } cs && int.TryParse(cs, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int spring) ? spring : 0; // U2 (run 478); older saves: 0
        s.LeagueChangesDone.Clear();   // U2 part 2 (run 479); older saves have none
        if (Get("league_changes") is { } lcj && SaveFile.FromJson<List<string>>(lcj) is { } lcd) s.LeagueChangesDone.AddRange(lcd);
        s.ActiveLoans.Clear(); s.LoanOffers.Clear();   // L6 (run 488); older saves have none
        if (Get("loans") is { } loj && SaveFile.FromJson<LoanState>(loj) is { } loans) { s.ActiveLoans.AddRange(loans.Active ?? new()); s.LoanOffers.AddRange(loans.Offers ?? new()); }
        s.RebuildLoanWages();
        s.ContenderPush = Get("contender_push") is { } cpj ? SaveFile.FromJson<GameSession.PushClaim>(cpj) : null;   // H665 (run 483); older saves: none
        s.InboxSettings = Get("inbox") is { } ij && SaveFile.FromJson<InboxSettings>(ij) is { } inbox ? inbox : new InboxSettings();
        if (Get("side_boxes") is { } sb && SaveFile.FromJson<List<SideBox>>(sb) is { } sides)
        {
            var byId = clubs.ToDictionary(t => t.Id);
            var players = new Dictionary<int, Player>();
            foreach (var p in clubs.SelectMany(t => t.Roster).Concat(s.League.FreeAgents).Concat(s.League.Retired)
                         .Concat(s.World.College?.Prospects ?? Enumerable.Empty<Player>()))
                players.TryAdd(p.Id, p);
            s.CollegeResults.Clear(); s.AbroadResults.Clear();
            foreach (var box in sides)
            {
                // v0.79.3 keyed a game below the NBA by competition and fixture number only ("usa5:12"), which repeats
                // every season (run 56). Such a box is re-keyed only if it is this season's game with the same clubs
                // and score; otherwise it may belong to an earlier season, and is dropped rather than shown for the wrong game.
                string key = box.Key;
                if (box.Kind == "abroad" && key.Split(':').Length == 2)
                {
                    var hit = s.World.FixturesOf(box.HomeId).FirstOrDefault(x => $"{x.comp.Key}:{x.fixture.Index}" == key
                        && x.fixture.HomeId == box.HomeId && x.fixture.AwayId == box.AwayId
                        && x.fixture.HomePts == box.HomePts && x.fixture.AwayPts == box.AwayPts);
                    if (hit.fixture == null) continue;
                    key = GameSession.AbroadKey(hit.comp.Key, hit.fixture);
                }
                if (box.ToResult(byId, players) is { } r) (box.Kind == "college" ? s.CollegeResults : s.AbroadResults)[key] = r;
            }
            GameSession.KeepNewest(s.CollegeResults); GameSession.KeepNewest(s.AbroadResults);
        }
        foreach (var t in clubs) t.Coach = null;
        if (s.Employed) { s.HumanTeam.Coach = s.Coach; s.HumanTeam.CoachName = s.Coach.Name; }
        // Slice 9 / H203 (run 200): an older save's college has no bench book yet: its shared names are made unique once,
        // and every coach gets his past. (A new career does this when it's made.)
        if (s.World.College is { Benches.Count: 0 } && Get("coaches") != null) s.UniqueBenches((ulong)s.League.Season * 7919UL);
        s.World.ManagedClubId = s.Employed && s.Abroad ? s.HumanTeam.Id : null;
    }

    /// <summary>Every club whose owner, coach and money the career keeps: the top league, the world's leagues and,
    /// since v0.79.3 (bug #17), the college programs (a college career's balance used to reset on every reload).</summary>
    internal static List<Team> AllClubs(GameSession s) =>
        s.League.Teams.Concat(s.World.Clubs).Concat(s.World.College?.Programs ?? Enumerable.Empty<Team>()).DistinctBy(t => t.Id).ToList();

    /// <summary>A saved box score of one of your games outside the NBA's schedule table (college, or tiers 2-5 and abroad).</summary>
    public sealed record SideBox(string Kind, string Key, string? Date, int HomeId, int AwayId, int HomePts, int AwayPts, int Overtimes,
                                   int[]? HomePeriods, int[]? AwayPeriods, List<int[]>? Lines,
                                   int[]? Game = null, List<int[]>? Flow = null)
    {
        // One line: team, player, started, seconds x10, pts, fgm, fga, tpm, tpa, ftm, fta, oreb, dreb, ast, stl, blk, tov, pf, pm,
        // then (K17, run 145) the five zones' attempts and the five zones' makes. Lines from older saves stop at pm (zones 0).
        // Game (K17): home possessions, away possessions, periods, period seconds, overtime seconds, pregame edge x100,
        // margin spread x100. Flow (K17): the score timeline as elapsed x10, period, home, away, scorer id (0: none), so a
        // reloaded game keeps its Game flow panel. Both are null in older saves, which load as before.
        public static SideBox From(string kind, string key, GameResult r) => new(kind, key, r.Date?.ToString("yyyy-MM-dd"),
            r.Home.Team.Id, r.Away.Team.Id, r.Home.Points, r.Away.Points, r.Overtimes, r.Home.PointsByPeriod, r.Away.PointsByPeriod,
            new[] { r.Home, r.Away }.SelectMany(b => b.Lines.Where(l => l.Seconds > 0).Select(l => new[]
            {
                b.Team.Id, l.Player.Id, l.Started ? 1 : 0, (int)Math.Round(l.Seconds * 10), l.Points, l.FGM, l.FGA, l.ThreePM, l.ThreePA, l.FTM, l.FTA,
                l.OReb, l.DReb, l.Assists, l.Steals, l.Blocks, l.Turnovers, l.Fouls, l.PlusMinus,
            }.Concat(l.ZoneAttempts).Concat(l.ZoneMakes).ToArray())).ToList(),
            new[] { r.Home.Possessions, r.Away.Possessions, r.Periods, r.PeriodSeconds, r.OvertimeSeconds,
                    (int)Math.Round(r.PregameEdge * 100), (int)Math.Round(r.MarginSpread * 100), r.Neutral ? 1 : 0 },
            r.Flow.Count == 0 ? null : r.Flow.Select(f => new[] { (int)Math.Round(f.Elapsed * 10), f.Period, f.Home, f.Away, f.Scorer?.Id ?? 0 }).ToList());

        public GameResult? ToResult(Dictionary<int, Team> teams, Dictionary<int, Player> players)
        {
            if (!teams.TryGetValue(HomeId, out var h) || !teams.TryGetValue(AwayId, out var a)) return null;
            var home = new TeamBox { Team = h, PointsByPeriod = HomePeriods ?? Array.Empty<int>() };
            var away = new TeamBox { Team = a, PointsByPeriod = AwayPeriods ?? Array.Empty<int>() };
            foreach (var v in Lines ?? new())
            {
                if (v.Length < 19 || !players.TryGetValue(v[1], out var p)) continue;
                var line = new PlayerLine
                {
                    Player = p, Started = v[2] == 1, Seconds = v[3] / 10.0, Points = v[4], FGM = v[5], FGA = v[6], ThreePM = v[7], ThreePA = v[8],
                    FTM = v[9], FTA = v[10], OReb = v[11], DReb = v[12], Assists = v[13], Steals = v[14], Blocks = v[15], Turnovers = v[16], Fouls = v[17], PlusMinus = v[18],
                };
                if (v.Length >= 29)
                    for (int z = 0; z < 5; z++) { line.ZoneAttempts[z] = v[19 + z]; line.ZoneMakes[z] = v[24 + z]; }
                (v[0] == HomeId ? home : away).Lines.Add(line);
            }
            // The score stands as played even if a player has since left the game world (a graduate, say).
            if (home.Points != HomePts) home.FixedPoints = HomePts;
            if (away.Points != AwayPts) away.FixedPoints = AwayPts;
            var r = new GameResult { Home = home, Away = away, Overtimes = Overtimes, Date = Date is { } d ? DateOnly.Parse(d) : null };
            if (Game is { Length: >= 7 } g)
            {
                home.Possessions = g[0]; away.Possessions = g[1];
                r.Periods = g[2]; r.PeriodSeconds = g[3]; r.OvertimeSeconds = g[4]; r.PregameEdge = g[5] / 100.0; r.MarginSpread = g[6] / 100.0;
                r.Neutral = g.Length >= 8 && g[7] == 1; // K24 (run 162); older saves read as home games
            }
            else if (home.PointsByPeriod.Length > Overtimes)
            {
                // An older save: the period scores say how many periods there were (college halves read H1 H2, not Q1 Q2).
                r.Periods = home.PointsByPeriod.Length - Overtimes;
                r.PeriodSeconds = r.Periods == 2 ? 1200 : 720;
            }
            // A finished game: every period played (the box score's splits read CurrentPeriod).
            r.CurrentPeriod = r.Periods + Overtimes;
            r.Elapsed = r.Periods * r.PeriodSeconds + Overtimes * r.OvertimeSeconds;
            foreach (var f in Flow ?? new())
                if (f.Length >= 5)
                    r.Flow.Add(new FlowPoint(f[0] / 10.0, f[1], f[2], f[3], f[4] != 0 && players.TryGetValue(f[4], out var sc) ? sc : null));
            return r;
        }
    }

    /// <summary>L6 (run 488): loans in force that involve your club, and open offers.</summary>
    private sealed record LoanState(List<LoanDeal>? Active, List<LoanOffer>? Offers);
    private sealed record TransferState(List<TransferRecord>? Log, List<IncomingBid>? Incoming, Dictionary<int, long>? Agreed, List<MyBid>? Mine = null, List<int>? Targets = null, List<int>? Board = null, List<WaivedPlayer>? Waived = null, List<int>? SummerRoster = null, DateOnly? SummerBegan = null, List<SaleListing>? Listings = null);

    internal static void CreateSchema(SqliteConnection conn) =>
        SaveFile.Exec(conn, "CREATE TABLE IF NOT EXISTS career_meta(key TEXT PRIMARY KEY, value TEXT);");
}

/// <summary>World headlines waiting for the weekly digest.</summary>
public sealed record DigestState(List<DigestItem>? Items, DateOnly Last, List<string>? Results = null, List<string>? Knocks = null, List<string>? Recruiting = null,
    List<string>? Openings = null, DateOnly? JobsPosted = null, DateOnly? ResultsSince = null);
