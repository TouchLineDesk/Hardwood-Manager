using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Microsoft.Data.Sqlite;

namespace Hardwood.Core.Persistence;

/// <summary>Session state on top of the league tables: calendar, schedule with results, human box scores, inbox, bracket.</summary>
public static class SessionStore
{
    public static void SaveSession(this SaveFile file, GameSession s)
    {
        using var conn = file.OpenConnection();
        CreateSchema(conn);
        using var tx = conn.BeginTransaction();
        WriteSession(conn, s);
        tx.Commit();
    }

    /// <summary>P1 (run 256): the writes of <see cref="SaveSession"/>, inside the caller's transaction, so
    /// <see cref="SaveAllStore.SaveAll"/> can write all five stores as one. The schema must already exist.</summary>
    internal static void WriteSession(SqliteConnection conn, GameSession s)
    {
        SaveFile.Exec(conn, "DELETE FROM session; DELETE FROM schedule; DELETE FROM inbox; DELETE FROM postseason_series; DELETE FROM postseason_game; DELETE FROM depth_chart; DELETE FROM offseason; DELETE FROM offseason_expiring; DELETE FROM offseason_pick; DELETE FROM offseason_mle;");
        // Box scores are kept for every game of the season, not only yours (review #14 bug #3: a club you took over
        // mid-season had no box scores for its earlier games). A played game's box never changes, so other clubs' boxes are
        // written once and kept; yours are rewritten every save, as before. A new season (or a save written by an older
        // version) starts the table again.
        string sig = $"{s.League.Season}:{s.Schedule.Count}:{(s.Schedule.Count > 0 ? s.Schedule[0].Date.ToString("yyyy-MM-dd") : "")}";
        string? oldSig = null;
        using (var c = conn.CreateCommand()) { c.CommandText = "SELECT sig FROM box_meta WHERE id = 1"; oldSig = c.ExecuteScalar() as string; }
        var stored = new HashSet<int>();
        if (oldSig != sig)
        {
            SaveFile.Exec(conn, "DELETE FROM box_line; DELETE FROM box_meta;");
            SaveFile.Exec(conn, "INSERT INTO box_meta(id, sig) VALUES(1, $s)", ("$s", sig));
        }
        else
        {
            using var c = conn.CreateCommand();
            c.CommandText = "SELECT DISTINCT game_idx FROM box_line";
            using var r = c.ExecuteReader();
            while (r.Read()) stored.Add(r.GetInt32(0));
        }
        using var boxCmd = BoxCommand(conn);
        void Box(int idx, GameResult r, bool ours)
        {
            if (r.Home.FixedPoints != null || r.Home.Lines.Count == 0) return;
            if (stored.Contains(idx))
            {
                if (!ours) return;
                SaveFile.Exec(conn, "DELETE FROM box_line WHERE game_idx = $g", ("$g", idx));
            }
            SaveBox(boxCmd, idx, r);
        }

        SaveFile.Exec(conn, "INSERT INTO session(id, human_team_id, today, phase, seed, rng_seed, next_message_id, postseason_stage, midseason_json) VALUES(1, $t, $d, $p, $s, $r, $m, $ps, $mid)",
            ("$t", s.HumanTeam.Id), ("$d", s.Today.ToString("yyyy-MM-dd")), ("$p", (int)s.Phase), ("$s", (long)s.Seed), ("$r", (long)s.SaveRngSeed()),
            ("$m", Math.Max(s.NextMessageId, s.Inbox.Count == 0 ? 1 : s.Inbox.Max(m => m.Id) + 1)), ("$ps", (object?)s.Postseason?.Stage ?? (s.PlayoffSeries.Count > 0 ? "Complete" : DBNull.Value)),
            ("$mid", s.Midseason != null ? SaveFile.ToJson(s.Midseason) : DBNull.Value));

        foreach (var g in s.Schedule)
        {
            s.Results.TryGetValue(g.Index, out var r);
            SaveFile.Exec(conn, "INSERT INTO schedule(idx, date, home_id, away_id, home_pts, away_pts, overtimes) VALUES($i, $d, $h, $a, $hp, $ap, $ot)",
                ("$i", g.Index), ("$d", g.Date.ToString("yyyy-MM-dd")), ("$h", g.Home.Id), ("$a", g.Away.Id),
                ("$hp", r is null ? DBNull.Value : r.Home.Points), ("$ap", r is null ? DBNull.Value : r.Away.Points), ("$ot", r?.Overtimes ?? 0));
            if (r != null) Box(g.Index, r, g.Home == s.HumanTeam || g.Away == s.HumanTeam);
        }

        foreach (var m in s.Inbox)
            SaveFile.Exec(conn, "INSERT INTO inbox(id, date, title, body, category, read) VALUES($i, $d, $t, $b, $c, $r)",
                ("$i", m.Id), ("$d", m.Date.ToString("yyyy-MM-dd")), ("$t", m.Title), ("$b", m.Body), ("$c", m.Category), ("$r", m.Read ? 1 : 0));

        // The series and every game in them (review #14 bug #4: the games weren't saved, so a reload lost them from your
        // schedule, and in the summer the whole playoffs went).
        {
            int order = 0;
            foreach (var se in s.PlayoffSeries)
            {
                SaveFile.Exec(conn, "INSERT INTO postseason_series(ord, round, higher_id, lower_id, higher_wins, lower_wins, wins_needed) VALUES($o, $r, $h, $l, $hw, $lw, $n)",
                    ("$o", order), ("$r", se.Round), ("$h", se.Higher.Id), ("$l", se.Lower.Id), ("$hw", se.HigherWins), ("$lw", se.LowerWins), ("$n", se.WinsNeeded));
                bool ours = se.Higher == s.HumanTeam || se.Lower == s.HumanTeam;
                for (int n = 0; n < se.Games.Count; n++)
                {
                    var g = se.Games[n];
                    SaveFile.Exec(conn, "INSERT INTO postseason_game(series_ord, game_no, date, home_id, away_id, home_pts, away_pts, overtimes) VALUES($o, $n, $d, $h, $a, $hp, $ap, $ot)",
                        ("$o", order), ("$n", n), ("$d", (object?)g.Date?.ToString("yyyy-MM-dd") ?? DBNull.Value), ("$h", g.Home.Team.Id), ("$a", g.Away.Team.Id),
                        ("$hp", g.Home.Points), ("$ap", g.Away.Points), ("$ot", g.Overtimes));
                    Box(PlayoffBoxIndex(order, n), g, ours);
                }
                order++;
            }
        }

        // Run 223 (review, the bug finder): the cup's knockout games keep their box scores.
        if (s.Cup is { } cup)
            for (int i = 0; i < cup.Ties.Count; i++)
                if (cup.Ties[i].Result is { } cr) Box(CupBoxIndex(i), cr, cup.Ties[i].HomeId == s.HumanTeam.Id || cup.Ties[i].AwayId == s.HumanTeam.Id);
        // Run 499: your National Cup ties keep their box scores too (the bug finder's reload found them gone).
        if (s.NationalCupNow is { } ncup)
            for (int i = 0; i < ncup.Ties.Count; i++)
                if (ncup.Ties[i].Result is { } nr) Box(NationalCupBoxIndex(i), nr, true);

        if (s.Offseason is { } o && s.Phase == SessionPhase.Offseason)
        {
            SaveFile.Exec(conn, "INSERT INTO offseason(id, phase, season, draft_order, pick_owners, next_pick) VALUES(1, $p, $s, $d, $o, $n)",
                ("$p", (int)o.Phase), ("$s", o.Season), ("$d", string.Join(",", o.DraftOrder.Select(t => t.Id))), ("$o", string.Join(",", o.PickOwners.Select(t => t.Id))), ("$n", o.NextPickIndex));
            foreach (var kv in o.Expiring)
            foreach (var p in kv.Value)
                SaveFile.Exec(conn, "INSERT INTO offseason_expiring(team_id, player_id) VALUES($t, $p)", ("$t", kv.Key), ("$p", p.Id));
            foreach (var teamId in o.MidLevelUsed)
                SaveFile.Exec(conn, "INSERT INTO offseason_mle(team_id) VALUES($t)", ("$t", teamId));
            foreach (var d in o.Report.Draft)
                SaveFile.Exec(conn, "INSERT INTO offseason_pick(pick, round, team_id, player_id, original_team_id) VALUES($k, $r, $t, $p, $o)",
                    ("$k", d.Pick), ("$r", d.Round), ("$t", d.Team.Id), ("$p", d.Player.Id), ("$o", (object?)d.OriginalTeam?.Id ?? DBNull.Value));
        }

        if (s.HumanTeam.DepthChart is { } chart)
        {
            SaveFile.Exec(conn, "INSERT INTO depth_chart(team_id, starters, minutes) VALUES($t, $s, $m)",
                ("$t", s.HumanTeam.Id), ("$s", string.Join(",", chart.Starters)), ("$m", string.Join(",", chart.MinutesTargets.Select(kv => $"{kv.Key}:{kv.Value:F1}"))));
        }
    }

    /// <summary>A playoff game's key in <c>box_line</c>: negative, so it never meets a regular-season schedule index.</summary>
    internal static int PlayoffBoxIndex(int seriesOrder, int gameNo) => -(seriesOrder * 16 + gameNo + 1);

    /// <summary>Run 223: a cup knockout game's key in <c>box_line</c>, far below any playoff key.</summary>
    internal static int CupBoxIndex(int tie) => -(100_000 + tie);

    /// <summary>Run 499: a National Cup tie's key in <c>box_line</c> (yours only), below the NBA Cup's.</summary>
    internal static int NationalCupBoxIndex(int tie) => -(200_000 + tie);

    private static readonly string[] BoxParams = { "$g", "$t", "$p", "$st", "$sec", "$pts", "$fgm", "$fga", "$tpm", "$tpa", "$ftm", "$fta", "$oreb", "$dreb", "$ast", "$stl", "$blk", "$tov", "$pf", "$pm" };

    /// <summary>One prepared insert for every box line of a save (about 27,000 a season the first time).</summary>
    private static SqliteCommand BoxCommand(SqliteConnection conn)
    {
        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO box_line(game_idx, team_id, player_id, started, seconds, pts, fgm, fga, tpm, tpa, ftm, fta, oreb, dreb, ast, stl, blk, tov, pf, pm)
            VALUES($g, $t, $p, $st, $sec, $pts, $fgm, $fga, $tpm, $tpa, $ftm, $fta, $oreb, $dreb, $ast, $stl, $blk, $tov, $pf, $pm)
            """;
        foreach (var name in BoxParams) cmd.Parameters.Add(new SqliteParameter(name, 0));
        cmd.Prepare();
        return cmd;
    }

    private static void SaveBox(SqliteCommand cmd, int gameIndex, GameResult r)
    {
        foreach (var box in new[] { r.Home, r.Away })
        foreach (var l in box.Lines.Where(l => l.Seconds > 0))
        {
            object[] v = { gameIndex, box.Team.Id, l.Player.Id, l.Started ? 1 : 0, l.Seconds, l.Points, l.FGM, l.FGA, l.ThreePM, l.ThreePA, l.FTM, l.FTA,
                l.OReb, l.DReb, l.Assists, l.Steals, l.Blocks, l.Turnovers, l.Fouls, l.PlusMinus };
            for (int i = 0; i < v.Length; i++) cmd.Parameters[i].Value = v[i];
            cmd.ExecuteNonQuery();
        }
    }

    public static GameSession LoadSession(this SaveFile file, League league, World.GameWorld? world = null)
    {
        using var conn = file.OpenConnection();
        CreateSchema(conn);

        int humanId; DateOnly today; SessionPhase phase; ulong seed, rngSeed; int nextMsg; string? stage; SeasonAwards? midseason = null;
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT human_team_id, today, phase, seed, rng_seed, next_message_id, postseason_stage, midseason_json FROM session WHERE id = 1";
            using var r = cmd.ExecuteReader();
            if (!r.Read()) throw new InvalidOperationException("Save has no session (it was made by the headless simulator).");
            humanId = r.GetInt32(0); today = DateOnly.Parse(r.GetString(1)); phase = (SessionPhase)r.GetInt32(2);
            seed = (ulong)r.GetInt64(3); rngSeed = (ulong)r.GetInt64(4); nextMsg = r.GetInt32(5); stage = r.IsDBNull(6) ? null : r.GetString(6);
            if (!r.IsDBNull(7)) midseason = SaveFile.FromJson<SeasonAwards>(r.GetString(7));
        }

        // Your club may be abroad (stage 3): look in the world too, and give clubs abroad their staff first.
        if (world != null) file.AttachPending(world.TeamById);
        var human = league.Teams.FirstOrDefault(t => t.Id == humanId) ?? world?.TeamById(humanId) ?? league.Teams[0];
        var session = new GameSession(league, human, seed, file, rngState: rngSeed, world: world) { Midseason = midseason };
        var players = league.AllActivePlayers.Concat(league.FreeAgents).Concat(league.Retired).Concat(file.LoadedProspects).ToDictionary(p => p.Id);
        // A tier-2 club's draft pick (D40) is on a world roster.
        if (world != null) foreach (var wp in world.Players) players.TryAdd(wp.Id, wp);

        var boxes = new Dictionary<int, Dictionary<int, List<PlayerLine>>>(); // game -> team -> lines
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT game_idx, team_id, player_id, started, seconds, pts, fgm, fga, tpm, tpa, ftm, fta, oreb, dreb, ast, stl, blk, tov, pf, pm FROM box_line";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                if (!players.TryGetValue(r.GetInt32(2), out var p)) continue;
                var line = new PlayerLine
                {
                    Player = p, Started = r.GetInt32(3) == 1, Seconds = r.GetDouble(4), Points = r.GetInt32(5), FGM = r.GetInt32(6), FGA = r.GetInt32(7),
                    ThreePM = r.GetInt32(8), ThreePA = r.GetInt32(9), FTM = r.GetInt32(10), FTA = r.GetInt32(11), OReb = r.GetInt32(12), DReb = r.GetInt32(13),
                    Assists = r.GetInt32(14), Steals = r.GetInt32(15), Blocks = r.GetInt32(16), Turnovers = r.GetInt32(17), Fouls = r.GetInt32(18), PlusMinus = r.GetInt32(19),
                };
                boxes.TryAdd(r.GetInt32(0), new());
                boxes[r.GetInt32(0)].TryAdd(r.GetInt32(1), new());
                boxes[r.GetInt32(0)][r.GetInt32(1)].Add(line);
            }
        }
        // Run 223: the cup's knockout games, rebuilt from their box lines (the score is in the cup's own record).
        if (session.Cup is { } cupNow)
            for (int i = 0; i < cupNow.Ties.Count; i++)
            {
                var t = cupNow.Ties[i];
                if (!t.Played || !boxes.TryGetValue(CupBoxIndex(i), out var byTeam) || session.FindTeam(t.HomeId) is not { } ch || session.FindTeam(t.AwayId) is not { } ca) continue;
                var home = new TeamBox { Team = ch }; var away = new TeamBox { Team = ca };
                if (byTeam.TryGetValue(ch.Id, out var hl)) home.Lines.AddRange(hl);
                if (byTeam.TryGetValue(ca.Id, out var al)) away.Lines.AddRange(al);
                if (home.Lines.Count == 0) home.FixedPoints = t.HomePoints;
                if (away.Lines.Count == 0) away.FixedPoints = t.AwayPoints;
                t.Result = new GameResult { Home = home, Away = away, Overtimes = t.Overtimes, Date = t.Date, Neutral = t.Neutral };
            }
        // Run 499: your National Cup ties, rebuilt the same way.
        if (session.NationalCupNow is { } ncNow)
            for (int i = 0; i < ncNow.Ties.Count; i++)
            {
                var t = ncNow.Ties[i];
                if (!t.Played || !boxes.TryGetValue(NationalCupBoxIndex(i), out var byTeam) || session.FindTeam(t.HomeId) is not { } nh || session.FindTeam(t.AwayId) is not { } na) continue;
                var home = new TeamBox { Team = nh }; var away = new TeamBox { Team = na };
                if (byTeam.TryGetValue(nh.Id, out var hl)) home.Lines.AddRange(hl);
                if (byTeam.TryGetValue(na.Id, out var al)) away.Lines.AddRange(al);
                if (home.Lines.Count == 0 || away.Lines.Count == 0) continue;
                t.Result = new GameResult { Home = home, Away = away, Overtimes = t.Overtimes, Date = t.Date };
            }

        var schedule = new List<ScheduledGame>();
        var results = new Dictionary<int, GameResult>();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT idx, date, home_id, away_id, home_pts, away_pts, overtimes FROM schedule ORDER BY idx";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                // N3a (run 326): a summer saved after free agency closed (your nation's tournament holds it) has last season's
                // schedule with clubs that have since gone down to the world's leagues: find them there.
                var g = new ScheduledGame(r.GetInt32(0), DateOnly.Parse(r.GetString(1)),
                    session.FindTeam(r.GetInt32(2)) ?? league.TeamById(r.GetInt32(2)), session.FindTeam(r.GetInt32(3)) ?? league.TeamById(r.GetInt32(3)));
                schedule.Add(g);
                if (r.IsDBNull(4)) continue;
                var home = new TeamBox { Team = g.Home };
                var away = new TeamBox { Team = g.Away };
                if (boxes.TryGetValue(g.Index, out var byTeam))
                {
                    if (byTeam.TryGetValue(g.Home.Id, out var hl)) home.Lines.AddRange(hl);
                    if (byTeam.TryGetValue(g.Away.Id, out var al)) away.Lines.AddRange(al);
                }
                if (home.Lines.Count == 0) home.FixedPoints = r.GetInt32(4);
                if (away.Lines.Count == 0) away.FixedPoints = r.GetInt32(5);
                results[g.Index] = new GameResult { Home = home, Away = away, Overtimes = r.GetInt32(6), Date = g.Date };
            }
        }

        var inbox = new List<InboxMessage>();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT id, date, title, body, category, read FROM inbox ORDER BY date DESC, id DESC";
            using var r = cmd.ExecuteReader();
            while (r.Read())
                inbox.Add(new InboxMessage { Id = r.GetInt32(0), Date = DateOnly.Parse(r.GetString(1)), Title = r.GetString(2), Body = r.GetString(3), Category = r.GetString(4), Read = r.GetInt32(5) == 1 });
        }

        var stats = file.LoadStats(schedule.Count > 0 ? schedule[0].Date.Year : league.Season).ToDictionary(x => x.PlayerId);
        session.Restore(today, phase, schedule, results, stats, inbox, nextMsg);

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT starters, minutes FROM depth_chart WHERE team_id = $t";
            cmd.Parameters.AddWithValue("$t", humanId);
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                var chart = new DepthChart();
                var starters = r.GetString(0);
                if (starters.Length > 0) chart.Starters = starters.Split(',').Select(int.Parse).ToList();
                var mins = r.GetString(1);
                if (mins.Length > 0)
                    foreach (var kv in mins.Split(',')) { var parts = kv.Split(':'); chart.MinutesTargets[int.Parse(parts[0])] = double.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture); }
                session.HumanTeam.DepthChart = chart;
            }
        }

        if (phase == SessionPhase.Offseason)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT phase, season, draft_order, pick_owners, next_pick FROM offseason WHERE id = 1";
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                var oPhase = (OffseasonPhase)r.GetInt32(0);
                var order = r.GetString(2).Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList();
                var owners = r.GetString(3).Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList();
                int nextPick = r.GetInt32(4);
                r.Close();

                var expiring = new Dictionary<int, List<Player>>();
                using (var c2 = conn.CreateCommand())
                {
                    c2.CommandText = "SELECT team_id, player_id FROM offseason_expiring ORDER BY rowid" /* run 187: the order saved, the live list's */;
                    using var r2 = c2.ExecuteReader();
                    while (r2.Read())
                    {
                        if (!players.TryGetValue(r2.GetInt32(1), out var p)) continue;
                        expiring.TryAdd(r2.GetInt32(0), new());
                        expiring[r2.GetInt32(0)].Add(p);
                    }
                }
                var picksMade = new List<DraftPick>();
                using (var c3 = conn.CreateCommand())
                {
                    c3.CommandText = "SELECT pick, round, team_id, player_id, original_team_id FROM offseason_pick ORDER BY pick";
                    using var r3 = c3.ExecuteReader();
                    while (r3.Read())
                        if (players.TryGetValue(r3.GetInt32(3), out var p))
                            picksMade.Add(new DraftPick(r3.GetInt32(1), r3.GetInt32(0), session.FindTeam(r3.GetInt32(2)) ?? league.TeamById(r3.GetInt32(2)), p, r3.IsDBNull(4) ? null : session.FindTeam(r3.GetInt32(4)) ?? league.TeamById(r3.GetInt32(4))));
                }
                session.RestoreOffseason(oPhase, order, owners, file.LoadedProspects, nextPick, expiring, picksMade);
                using (var c4 = conn.CreateCommand())
                {
                    c4.CommandText = "SELECT team_id FROM offseason_mle";
                    using var r4 = c4.ExecuteReader();
                    while (r4.Read()) session.Offseason?.MidLevelUsed.Add(r4.GetInt32(0));
                }
            }
        }

        if ((phase == SessionPhase.Postseason && stage != null) || phase == SessionPhase.Offseason)
        {
            var rows = new List<(string, int, int, int, int, int)>();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT round, higher_id, lower_id, higher_wins, lower_wins, wins_needed FROM postseason_series ORDER BY ord";
                using var r = cmd.ExecuteReader();
                while (r.Read()) rows.Add((r.GetString(0), r.GetInt32(1), r.GetInt32(2), r.GetInt32(3), r.GetInt32(4), r.GetInt32(5)));
            }
            // The games of each series (none in a save from before v0.79.2).
            var games = new Dictionary<int, List<GameResult>>();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT series_ord, game_no, date, home_id, away_id, home_pts, away_pts, overtimes FROM postseason_game ORDER BY series_ord, game_no";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    int ord = r.GetInt32(0), n = r.GetInt32(1);
                    if (session.FindTeam(r.GetInt32(3)) is not { } h || session.FindTeam(r.GetInt32(4)) is not { } a) continue;
                    var home = new TeamBox { Team = h };
                    var away = new TeamBox { Team = a };
                    if (boxes.TryGetValue(PlayoffBoxIndex(ord, n), out var byTeam))
                    {
                        if (byTeam.TryGetValue(h.Id, out var hl)) home.Lines.AddRange(hl);
                        if (byTeam.TryGetValue(a.Id, out var al)) away.Lines.AddRange(al);
                    }
                    if (home.Lines.Count == 0) home.FixedPoints = r.GetInt32(5);
                    if (away.Lines.Count == 0) away.FixedPoints = r.GetInt32(6);
                    games.TryAdd(ord, new());
                    games[ord].Add(new GameResult { Home = home, Away = away, Overtimes = r.GetInt32(7), Date = r.IsDBNull(2) ? null : DateOnly.Parse(r.GetString(2)) });
                }
            }
            if (phase == SessionPhase.Postseason)
            {
                session.RestorePostseason(stage!, rows);
                for (int i = 0; i < session.Postseason!.Series.Count; i++)
                    if (games.TryGetValue(i, out var list)) session.Postseason.Series[i].Games.AddRange(list);
                session.Postseason.RestoreCalendar();   // S1 (run 469): the next game's day from the games already played
            }
            else
            {
                // The summer keeps the finished series as they were (the bracket isn't rebuilt: clubs may have moved since).
                var past = new List<Series>();
                for (int i = 0; i < rows.Count; i++)
                {
                    var (round, hi, lo, hw, lw, need) = rows[i];
                    if (session.FindTeam(hi) is not { } higher || session.FindTeam(lo) is not { } lower) continue;
                    var se = new Series { Round = round, Higher = higher, Lower = lower, HigherWins = hw, LowerWins = lw, WinsNeeded = need };
                    if (games.TryGetValue(i, out var list)) se.Games.AddRange(list);
                    past.Add(se);
                }
                session.RestorePastPlayoffs(past);
            }
        }
        return session;
    }

    internal static void CreateSchema(SqliteConnection conn)
    {
        SaveFile.Exec(conn, """
            CREATE TABLE IF NOT EXISTS session(id INTEGER PRIMARY KEY, human_team_id INTEGER, today TEXT, phase INTEGER, seed INTEGER, rng_seed INTEGER, next_message_id INTEGER, postseason_stage TEXT, midseason_json TEXT);
            CREATE TABLE IF NOT EXISTS schedule(idx INTEGER PRIMARY KEY, date TEXT, home_id INTEGER, away_id INTEGER, home_pts INTEGER, away_pts INTEGER, overtimes INTEGER);
            CREATE TABLE IF NOT EXISTS box_line(game_idx INTEGER, team_id INTEGER, player_id INTEGER, started INTEGER, seconds REAL, pts INTEGER, fgm INTEGER, fga INTEGER, tpm INTEGER, tpa INTEGER,
                ftm INTEGER, fta INTEGER, oreb INTEGER, dreb INTEGER, ast INTEGER, stl INTEGER, blk INTEGER, tov INTEGER, pf INTEGER, pm INTEGER);
            CREATE INDEX IF NOT EXISTS ix_box_game ON box_line(game_idx);
            CREATE TABLE IF NOT EXISTS inbox(id INTEGER PRIMARY KEY, date TEXT, title TEXT, body TEXT, category TEXT, read INTEGER);
            CREATE TABLE IF NOT EXISTS postseason_series(ord INTEGER PRIMARY KEY, round TEXT, higher_id INTEGER, lower_id INTEGER, higher_wins INTEGER, lower_wins INTEGER, wins_needed INTEGER);
            CREATE TABLE IF NOT EXISTS postseason_game(series_ord INTEGER, game_no INTEGER, date TEXT, home_id INTEGER, away_id INTEGER, home_pts INTEGER, away_pts INTEGER, overtimes INTEGER);
            CREATE TABLE IF NOT EXISTS box_meta(id INTEGER PRIMARY KEY, sig TEXT);
            CREATE TABLE IF NOT EXISTS depth_chart(team_id INTEGER PRIMARY KEY, starters TEXT, minutes TEXT);
            CREATE TABLE IF NOT EXISTS offseason(id INTEGER PRIMARY KEY, phase INTEGER, season INTEGER, draft_order TEXT, pick_owners TEXT, next_pick INTEGER);
            CREATE TABLE IF NOT EXISTS offseason_expiring(team_id INTEGER, player_id INTEGER);
            CREATE TABLE IF NOT EXISTS offseason_pick(pick INTEGER PRIMARY KEY, round INTEGER, team_id INTEGER, player_id INTEGER, original_team_id INTEGER);
            CREATE TABLE IF NOT EXISTS offseason_mle(team_id INTEGER PRIMARY KEY);
            """);
    }
}
