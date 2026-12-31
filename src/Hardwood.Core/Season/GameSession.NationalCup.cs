using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>L11 (run 496): the National Cup in the career (<see cref="NationalCup"/>).</summary>
public sealed partial class GameSession
{
    /// <summary>This season's National Cup, or null (none drawn yet, an older career's season begun before it, or a world
    /// without the cup's shape).</summary>
    public NationalCupSeason? NationalCupNow => League.NationalCup.Current is { } c && c.Season == League.Season ? c : null;

    /// <summary>Your club's next National Cup game, played or not, in the newest round it was drawn in; or null.</summary>
    public NationalCupTie? MyNationalCupTie => Employed && NationalCupNow is { } c
        ? c.Ties.Where(t => t.Has(HumanTeam.Id)).OrderByDescending(t => t.Round).FirstOrDefault() : null;

    /// <summary>Run 499: your club's National Cup tie tonight, not yet played; or null.</summary>
    public NationalCupTie? MyNationalCupTieToday => Employed && !InCollege && NationalCupNow is { } c
        ? c.Ties.FirstOrDefault(t => t.Date == Today && !t.Played && t.Has(HumanTeam.Id)) : null;

    private NationalCupTie? _liveNationalCup;
    /// <summary>Run 499: the National Cup tie being played live now, or null.</summary>
    public NationalCupTie? LiveNationalCup => _liveNationalCup;
    /// <summary>Run 499: your tie was played live today, so the day's end settles the round even with nothing left due.</summary>
    private bool _nationalTieLiveDone;

    /// <summary>Run 499: your tie tonight, held back as the live game when the day is played live (the tie's own hashed stream,
    /// so watching it moves no other random number). Played at the day's end otherwise, as before.</summary>
    private GameSimulator.LiveGame? BeginNationalCupTie(bool clubLive)
    {
        if (!clubLive || MyNationalCupTieToday is not { } tie || NationalCupNow is not { } cup) return null;
        var home = FindTeam(tie.HomeId); var away = FindTeam(tie.AwayId);
        if (home == null || away == null) return null;
        _liveNationalCup = tie;
        return _sim.StartLive(home, away, NationalTieRules(home), NationalTieSeed(cup, tie), Today);
    }

    private Rules NationalTieRules(Team home) => World.LeagueOf(home)?.Profile.Rules ?? League.Rules;
    private ulong NationalTieSeed(NationalCupSeason cup, NationalCupTie tie) =>
        People.MediaCast.Hash($"{Seed}:national-cup:{cup.Season}:{tie.Round}:{tie.HomeId}:{tie.AwayId}");

    /// <summary>Run 499: your tie's result, from the full engine (live or at the day's end): the score, the top scorer, the box
    /// score for this session, and the message.</summary>
    private void RecordNationalCupTie(NationalCupTie tie, GameResult r)
    {
        if (NationalCupNow is not { } cup) return;
        tie.HomePoints = r.Home.Points; tie.AwayPoints = r.Away.Points; tie.Overtimes = r.Overtimes; tie.Result = r;
        var winBox = r.Home.Points > r.Away.Points ? r.Home : r.Away;
        if (winBox.Lines.Count > 0)
        {
            var top = winBox.Lines.OrderByDescending(l => l.Points).ThenBy(l => l.Player.Id).First();
            tie.TopScorer = $"{top.Player.Name} ({top.Points} points)";
        }
        TellMyNationalTie(cup, tie, r);
    }

    /// <summary>Run 499: your club's National Cup games this season, for the Schedule page and the next-game card.</summary>
    private IEnumerable<MyGame> MyNationalCupGames() => Employed ? NationalCupGamesOf(HumanTeam) : Enumerable.Empty<MyGame>();

    /// <summary>A club's ties, whoever coaches it (run 530: a coach sacked at his review looks back on the year's cup too).</summary>
    internal IEnumerable<MyGame> NationalCupGamesOf(Team us)
    {
        if (InCollege || NationalCupNow is not { } cup) yield break;
        foreach (var t in cup.Ties.Where(t => t.Has(us.Id) && t.Date != default))
        {
            bool home = t.HomeId == us.Id;
            if (FindTeam(t.Other(us.Id)) is not { } opp) continue;
            yield return new MyGame(t.Date, opp, home, NationalCup.Name, NationalCup.Rounds[t.Round],
                t.Played ? (home ? t.HomePoints : t.AwayPoints) : null, t.Played ? (home ? t.AwayPoints : t.HomePoints) : null, t.Result)
                { Group = NationalCup.Name, NotCoached = us == HumanTeam && t.Played && t.Result == null && (t.Date <= Job.HiredOn || !Job.Employed) };   // H886 (run 558): as your league's games
        }
    }

    /// <summary>Run 499: the tip's line for your tie: the round, the tiers, and what's at stake.</summary>
    public string? NationalCupTip(Team us)
    {
        if (_liveNationalCup is not { } tie) return null;
        bool home = tie.HomeId == us.Id;
        int mine = home ? tie.HomeTier : tie.AwayTier, theirs = home ? tie.AwayTier : tie.HomeTier;
        string round = NationalCup.Word(tie.Round);
        string stakes = theirs < mine ? $"They're {NationalCup.Gap(mine, theirs)} above you: win and it's a giant-killing."
            : theirs > mine ? $"They're {NationalCup.Gap(theirs, mine)} below you, and they'd love a giant-killing."
            : "Same tier: no favourite on paper.";
        string next = tie.Round == NationalCup.Final ? "The winner lifts the cup." : "One game: the winner goes through, the loser is out.";
        return $"{NationalCup.Name}, the {round}. {stakes} {next}";
    }

    /// <summary>K86 (run 502): the National Cup tie between these two clubs today (the live one, or one played today), or null.</summary>
    public NationalCupTie? NationalTieToday(Team a, Team b) =>
        _liveNationalCup is { } live && live.Has(a.Id) && live.Has(b.Id) ? live
        : !InCollege && NationalCupNow is { } c ? c.Ties.FirstOrDefault(t => t.Date == Today && t.Has(a.Id) && t.Has(b.Id)) : null;

    /// <summary>K86 (run 502): what a tie's result means for your club, said on the postgame desk ("through to the quarter-final").</summary>
    public static string NationalTieResult(NationalCupTie tie, Team us, bool won) =>
        !won ? $"{us.FullName} are out of the {NationalCup.Name}."
        : tie.Round >= NationalCup.Final ? $"{us.FullName} win the {NationalCup.Name}!"
        : $"{us.FullName} are through to the {NationalCup.Word(tie.Round + 1)} of the {NationalCup.Name}.";

    /// <summary>A club's tier: 1 in the NBA, 2–5 in the US pyramid, 0 anywhere else.</summary>
    public int UsTier(int id)
    {
        if (League.Teams.Any(t => t.Id == id)) return 1;
        return World.TeamById(id) is { } t && World.LeagueOf(t) is { } c ? UsaPyramid.Level(c.Key) : 0;
    }

    /// <summary>The cup's calendar, at the end of each day: the first round drawn from Oct 20, each tie played on its night,
    /// and the next round drawn once a round is played.</summary>
    private void NationalCupDay()
    {
        if (!NationalCup.Fits(World)) return;
        var cup = NationalCupNow;
        if (cup == null)
        {
            if (Today < new DateOnly(League.Season, 10, 20) || Today > NationalCup.LastStart(League.Season)) return;
            League.NationalCup.Current = cup = new NationalCupSeason { Season = League.Season };
            DrawNationalRound(cup, 0);
            return;
        }
        // Run 499: your tie played live today may have been the round's last game (review: read before the catch-up below,
        // which would otherwise draw the next round without the round's story).
        bool liveDone = _nationalTieLiveDone; _nationalTieLiveDone = false;
        // Review (run 497): a run-496 save whose third round is already played has nothing due; draw the next round now.
        if (!liveDone && cup.RoundDone && cup.RoundsDrawn < NationalCup.RoundsBuilt && cup.WinnerId == null)
        {
            DrawNationalRound(cup, cup.RoundsDrawn);
            return;
        }
        var due = cup.Ties.Where(t => !t.Played && t.Date <= Today).ToList();
        if (due.Count == 0 && !liveDone) return;
        foreach (var tie in due) PlayNationalTie(cup, tie);
        if (!cup.RoundDone) return;
        int round = cup.Newest;
        TellNationalRound(cup, round);
        if (cup.RoundsDrawn < NationalCup.RoundsBuilt) DrawNationalRound(cup, cup.RoundsDrawn);
        else if (round == NationalCup.Final && cup.WinnerId == null) CrownNationalCup(cup);
    }

    /// <summary>Every night a club already has: the world's fixtures, the top league's schedule and both cups' games. With
    /// <paramref name="nbaGames"/> false the NBA's regular-season games are left out (run 497: they move for a cup night).</summary>
    private Dictionary<int, HashSet<DateOnly>> ClubNights(bool nbaGames = true)
    {
        var map = new Dictionary<int, HashSet<DateOnly>>();
        void Add(int id, DateOnly d) { if (!map.TryGetValue(id, out var s)) map[id] = s = new(); s.Add(d); }
        foreach (var c in World.Playing) foreach (var f in c.Season.Fixtures) { Add(f.HomeId, f.Date); Add(f.AwayId, f.Date); }
        if (nbaGames) foreach (var g in Schedule) { Add(g.Home.Id, g.Date); Add(g.Away.Id, g.Date); }
        if (Cup is { } nba) foreach (var t in nba.Ties) { Add(t.HomeId, t.Date); Add(t.AwayId, t.Date); }
        if (NationalCupNow is { } nc) foreach (var t in nc.Ties.Where(t => t.Date != default)) { Add(t.HomeId, t.Date); Add(t.AwayId, t.Date); }
        return map;
    }

    private void DrawNationalRound(NationalCupSeason cup, int round)
    {
        var pool = cup.RoundsDrawn == 0 ? new List<(int, int)>()
            : cup.RoundTies(cup.Newest).Select(t => (t.WinnerId!.Value, t.WinnerTier!.Value)).ToList();
        foreach (var key in new[] { UsaPyramid.Tier2, UsaPyramid.Tier3, UsaPyramid.Tier4, UsaPyramid.Tier5 })
        {
            int tier = UsaPyramid.Level(key);
            if (NationalCup.EntryRound(tier) == round) pool.AddRange(World[key].Clubs.Select(t => (t.Id, tier)));
        }
        if (round == NationalCup.NbaRound) pool.AddRange(League.Teams.Select(t => (t.Id, 1)));
        if (pool.Count < 2 || pool.Count % 2 != 0)
        {
            // Run 497: a pool that can't pair (a world whose NBA isn't 32 clubs: found at the Round of 64 or the round after);
            // the cup stops there, said once (WinnerId 0 means no winner).
            cup.WinnerId = 0;
            PostWorld($"The {NationalCup.Name} is called off", $"The {NationalCup.Rounds[round]} couldn't be drawn ({pool.Count} clubs), so there's no winner this season.");
            return;
        }
        var ties = NationalCup.Draw(round, pool, People.MediaCast.Hash($"{Seed}:national-cup:{cup.Season}:{round}"));
        var nights = ClubNights();
        // Run 497: an NBA club's league games move off a cup night (below), so its tie is placed by its other cup games only.
        var fixedNights = round >= NationalCup.NbaRound ? ClubNights(nbaGames: false) : nights;
        var empty = new HashSet<DateOnly>();
        var from = NationalCup.Nominal(cup.Season, round);
        if (from < Today.AddDays(NationalCup.Notice)) from = Today.AddDays(NationalCup.Notice);
        var moved = new List<(ScheduledGame Game, DateOnly To)>();
        foreach (var t in ties)
        {
            var h = (t.HomeTier == 1 ? fixedNights : nights).GetValueOrDefault(t.HomeId) ?? empty;
            var a = (t.AwayTier == 1 ? fixedNights : nights).GetValueOrDefault(t.AwayId) ?? empty;
            if (round >= NationalCup.NbaRound && (t.HomeTier == 1 || t.AwayTier == 1) && Schedule.Count > 0)
            {
                PlaceNbaTie(cup, t, from, h, a, moved);
                continue;
            }
            // Review (run 496): look up to ten weeks on before giving up; a tie that still finds no clear night keeps the round's
            // date and is named in the diagnostics (CalendarCheck), never silently squeezed.
            t.Date = NationalCup.Night(from, h, a, reach: 70) ?? from;
            cup.Ties.Add(t);
        }
        cup.RoundsDrawn = round + 1;
        // Then the later rounds' nights are cleared again for the NBA clubs still in it, with what room is left (this round's ties
        // first, so a move for a later night never lands beside one of tonight's).
        if (round >= NationalCup.NbaRound && round < NationalCup.Final && Schedule.Count > 0) moved.AddRange(RestAroundNationalTies(ahead: true, chain: true));
        TellNationalDraw(cup, round, ties, moved);
    }

    /// <summary>
    /// Run 497: an NBA club's tie. Each night from <see cref="NationalCup.Early"/> days before the round's night to <see cref="NationalCup.Slip"/> after (the
    /// Thursday first, then a day either side in turn) is tried: the tie is set there and
    /// the NBA's games beside it moved (<see cref="RestAroundNationalTies"/>); the first night that leaves no NBA game beside the
    /// tie is kept. H1017 (run 594): when none does, the same nights are tried again with longer chains of moves, the later rounds' nights
    /// still kept; then with the moved games free to land beside those later nights too, because a tie that is drawn comes before one
    /// the club may never play. In that order: later nights given up early leave a finalist's last weeks too full to move anything.
    /// Failing that too, the night that leaves the fewest is kept (CalendarCheck names what's left). The schedule is put back
    /// between tries, so only the kept night's moves stand.
    /// </summary>
    private void PlaceNbaTie(NationalCupSeason cup, NationalCupTie t, DateOnly from, IReadOnlySet<DateOnly> h, IReadOnlySet<DateOnly> a,
        List<(ScheduledGame Game, DateOnly To)> moved)
    {
        var start = Schedule.ToList();
        DateOnly? best = null; int bestStuck = int.MaxValue;
        List<ScheduledGame>? bestSchedule = null; List<(ScheduledGame Game, DateOnly To)>? bestMoves = null;
        var nba = new[] { (t.HomeId, t.HomeTier), (t.AwayId, t.AwayTier) }.Where(x => x.Item2 == 1).Select(x => x.Item1).ToList();
        // A league game on the tie's own night counts far worse than one beside it (two games in a day).
        int Stuck() => Schedule.Where(g => !Results.ContainsKey(g.Index) && (nba.Contains(g.Home.Id) || nba.Contains(g.Away.Id))
            && Math.Abs(g.Date.DayNumber - t.Date.DayNumber) <= 1).Sum(g => g.Date == t.Date ? 100 : 1);
        // The round's night, then a day either side in turn (never inside the draw's notice, never on or after the NBA's last
        // regular-season night), up to Early days before and Slip after.
        var last = Schedule.Max(g => g.Date);
        var order = Enumerable.Range(1, Math.Max(NationalCup.Early, NationalCup.Slip)).SelectMany(k => new[] { k, -k })
            .Where(k => k <= NationalCup.Slip && -k <= NationalCup.Early).Prepend(0).ToList();
        // Failing a clean night there, any night up to a fortnight on (the final: up to the NBA's last week), nearest first.
        int far = t.Round == NationalCup.Final ? last.DayNumber - 1 - from.DayNumber
            : NationalCup.Nominal(cup.Season, t.Round + 1).DayNumber - NationalCup.Notice - from.DayNumber;
        var wider = Enumerable.Range(NationalCup.Slip + 1, Math.Max(0, far - NationalCup.Slip)).ToList();
        var tries = order.Concat(wider).ToList();
        foreach (var (keepLater, chain) in new[] { (true, false), (true, true), (false, true) })
        {
            if (bestStuck == 0) break;
            foreach (int k in tries)
            {
                if (k > NationalCup.Slip && bestStuck == 0) break;
                var d = from.AddDays(k);
                // Never so late that the next round's night loses its notice.
                if (t.Round < NationalCup.Final && d > NationalCup.Nominal(cup.Season, t.Round + 1).AddDays(-NationalCup.Notice)) continue;
                if (d is { Month: 2, Day: 14 }) continue;   // H930 (run 570): no NBA club's tie on All-Star Sunday
                if (d < Today.AddDays(NationalCup.Notice) || d >= last || !NationalCup.Clear(h, d) || !NationalCup.Clear(a, d)) continue;
                t.Date = d;
                cup.Ties.Add(t);
                var mv = RestAroundNationalTies(keepLater: keepLater, chain: chain);
                int stuck = Stuck();
                if (stuck < bestStuck) { best = d; bestStuck = stuck; bestSchedule = Schedule.ToList(); bestMoves = mv; }
                cup.Ties.Remove(t);
                Schedule.Clear(); Schedule.AddRange(start);
                if (stuck == 0) break;
            }
        }
        // Review (run 497): a late draw can leave no night inside the round's window; then any clear night before the NBA's
        // last regular-season night, nearest first, so no tie lands in the playoffs.
        for (var d = Today.AddDays(NationalCup.Notice); best == null && d < last; d = d.AddDays(1))
            if (NationalCup.Clear(h, d) && NationalCup.Clear(a, d)) best = d;
        t.Date = best ?? NationalCup.Night(from, h, a, reach: 70) ?? from;
        cup.Ties.Add(t);
        if (bestSchedule != null) { Schedule.Clear(); Schedule.AddRange(bestSchedule); moved.AddRange(bestMoves!); }
        else
        {
            moved.AddRange(RestAroundNationalTies());
            if (Stuck() > 0) moved.AddRange(RestAroundNationalTies(keepLater: false, chain: true));
        }
    }

    /// <summary>Run 497: the NBA's regular-season games on or beside an NBA club's cup night move, as for the NBA Cup's knockout
    /// nights (<see cref="RestAroundTies"/>: the nearest clear day, else a swap, else a two-game kick, else with <paramref name="chain"/> a longer chain; no random draw). With
    /// <paramref name="ahead"/>, the later rounds' Thursdays are cleared too for the NBA clubs still alive. Without
    /// <paramref name="keepLater"/> (H1017, run 594), a moved game may land on or beside those later nights.</summary>
    private List<(ScheduledGame Game, DateOnly To)> RestAroundNationalTies(bool ahead = false, bool keepLater = true, bool chain = false)
    {
        var tieNights = new HashSet<(int, DateOnly)>();
        // Every National Cup night an NBA club has had this season, not just this round's: a game moved for a later round must
        // not land beside an earlier one (the Round of 32's moves on the night after the Round of 64).
        foreach (var t in NationalCupNow?.Ties ?? new())
        {
            if (t.HomeTier == 1) tieNights.Add((t.HomeId, t.Date));
            if (t.AwayTier == 1) tieNights.Add((t.AwayId, t.Date));
        }
        // Every cup game an NBA club has this season counts toward its three-in-five.
        var games = new HashSet<(int, DateOnly)>(tieNights);
        // The NBA clubs still alive keep the later rounds' nights clear too (as the NBA Cup does for its knockout nights). With
        // ahead their games there are moved; otherwise no new move may land on or beside them (a swap partner's game included).
        var later = new HashSet<(int, DateOnly)>();
        if (NationalCupNow is { } cup && cup.Ties.Count > 0)
        {
            int newest = cup.Ties.Max(t => t.Round);
            var alive = newest < NationalCup.NbaRound ? League.Teams.Select(t => t.Id).ToList()
                : cup.Ties.Where(t => t.Round == newest)
                    .SelectMany(t => t.Played ? new[] { (t.WinnerId!.Value, t.WinnerTier!.Value) } : new[] { (t.HomeId, t.HomeTier), (t.AwayId, t.AwayTier) })
                    .Where(x => x.Item2 == 1).Select(x => x.Item1).ToList();
            for (int r = Math.Max(newest + 1, NationalCup.NbaRound); r <= NationalCup.Final; r++)
            {
                var night = NationalCup.Nominal(cup.Season, r);
                foreach (var id in alive) later.Add((id, night));
            }
        }
        if (ahead) { tieNights.UnionWith(later); games.UnionWith(later); }
        if (Cup is { } nba) foreach (var t in nba.Ties) { games.Add((t.HomeId, t.Date)); games.Add((t.AwayId, t.Date)); }
        // A swap may come from anywhere in the season left: the NBA's late weeks are full, and a cup tie there has few clear days.
        return RestAroundTies(tieNights, games, NationalRestDays(), swapReach: 200, kick: true, avoid: ahead || !keepLater || later.Count == 0 ? null : later, chain: chain);
    }

    /// <summary>Run 497: a US coach's (the NBA or the pyramid) cup story comes to his inbox as league news; anyone else reads
    /// it in the world digest.</summary>
    private void PostNationalCup(string title, string body)
    {
        if (Employed && (InNabl || MyClubInPyramid)) Post(title, body, "League");
        else PostWorld(title, body);
    }

    /// <summary>Run 497: the days this season's NBA schedule keeps free for the cup (<see cref="NationalCup.NbaRestDays"/>), when the
    /// schedule was built with them: no move may land on one. Empty otherwise (an older career's season).</summary>
    private HashSet<DateOnly> NationalRestDays()
    {
        if (!NationalCup.Fits(World) || League.Teams.Count != NationalCup.ClubsPerTier) return new();
        var days = NationalCup.NbaRestDays(League.Season);
        return Schedule.Any(g => days.Contains(g.Date) && !Results.ContainsKey(g.Index) && g.Date > Today) ? new() : days;
    }

    /// <summary>The final is played: the winner kept in the book and told.</summary>
    internal void CrownNationalCup(NationalCupSeason cup)
    {
        var final = cup.RoundTies(NationalCup.Final).FirstOrDefault();
        if (final is not { Played: true }) return;
        cup.WinnerId = final.WinnerId;
        int wp = Math.Max(final.HomePoints!.Value, final.AwayPoints!.Value), lp = Math.Min(final.HomePoints!.Value, final.AwayPoints!.Value);
        string score = $"{wp}-{lp}{(final.Overtimes > 0 ? " (OT)" : "")}";
        League.NationalCup.Winners.Add(new NationalCupWinner(cup.Season, final.WinnerId!.Value, final.LoserId!.Value, score, final.WinnerTier!.Value));
        KeepCup(NationalCup.Name, final.WinnerId!.Value, final.LoserId!.Value, score);   // K95 (run 546)
        int titles = League.NationalCup.Winners.Count(w => w.WinnerId == final.WinnerId);
        var w = FindTeam(final.WinnerId!.Value);
        string where = FindTeam(final.HomeId) is { } h ? h.InTheirCity is "away" ? "" : $" {h.InTheirCity}" : "";
        string story = final.WinnerTier > 1
            ? $" A club from {NationalCup.TierWord(final.WinnerTier!.Value)} has won it: the giant-killers went all the way."
            : final.LoserTier > 1 ? $" The last club from below the NBA, from {NationalCup.TierWord(final.LoserTier!.Value)}, made the final." : "";
        PostNationalCup($"{w?.FullName ?? "?"} win the {NationalCup.Name}",
            $"{CupClub(final.WinnerId!.Value, final.WinnerTier!.Value)} beat {CupClub(final.LoserId!.Value, final.LoserTier!.Value)} {score} in the final{where}." +
            (final.TopScorer != null ? $" {final.TopScorer} led the winners." : "") + story +
            (titles > 1 ? $" Their {Presentation.GameCalls.Ordinal(titles)} {NationalCup.Name}." : ""));
    }

    /// <summary>A tie: yours through the full engine, everyone else's by quick result, each on the tie's own hashed stream.</summary>
    private void PlayNationalTie(NationalCupSeason cup, NationalCupTie tie)
    {
        var home = FindTeam(tie.HomeId); var away = FindTeam(tie.AwayId);
        ulong seed = People.MediaCast.Hash($"{Seed}:national-cup:{cup.Season}:{tie.Round}:{tie.HomeId}:{tie.AwayId}");
        if (home == null || away == null)
        {
            // A club gone (it can't be, mid-season): the other goes through.
            tie.HomePoints = home != null ? 2 : 0; tie.AwayPoints = home != null ? 0 : 2;
            return;
        }
        var comp = World.LeagueOf(home);
        var rules = NationalTieRules(home);
        bool mine = Employed && (home == HumanTeam || away == HumanTeam);
        if (mine)
        {
            RecordNationalCupTie(tie, _sim.Simulate(home, away, rules, seed, keepLog: true, date: Today));
            return;
        }
        var (hp, ap) = QuickSim.Play(home, away, Today, new Rng(seed), new Dictionary<int, StatLine>(), rules, comp?.Profile.PointsPerTeam ?? 0);
        tie.HomePoints = hp; tie.AwayPoints = ap;
    }

    private string CupClub(int id, int tier)
    {
        var t = FindTeam(id);
        string league = t != null && World.LeagueOf(t) is { } c ? c.Profile.Short : tier == 1 ? "NBA" : "";
        return $"{t?.FullName ?? $"club {id}"} ({NationalCup.TierWord(tier)}{(tier > 1 && league != "" ? $", {league}" : "")})";
    }

    /// <summary>The format, once, with the first round.</summary>
    private static string NationalCupFormat(NationalCupSeason cup) =>
        $"Every club in the US pyramid enters, as in the FA Cup. Tiers 4 and 5 start in the first round ({NationalCup.Nominal(cup.Season, 0):MMM d}); " +
        $"tier 3 joins in the second ({NationalCup.Nominal(cup.Season, 1):MMM d}) and the G League in the third ({NationalCup.Nominal(cup.Season, 2):MMM d}); " +
        $"the NBA's 32 clubs join the 32 left in the Round of 64 ({NationalCup.Nominal(cup.Season, NationalCup.NbaRound):MMM d}), and the final is on {NationalCup.Nominal(cup.Season, NationalCup.Final):MMM d}. One game a tie, at the smaller club's arena (the club drawn first hosts " +
        "when both are in one tier), on a midweek night clear of both clubs' league games.";

    private bool MyClubInPyramid => Employed && HumanLeague is { } l && UsaPyramid.Level(l.Key) is >= 2 and <= 5 && UsaPyramid.IsNational(l.Key);

    private void TellNationalDraw(NationalCupSeason cup, int round, List<NationalCupTie> ties, List<(ScheduledGame Game, DateOnly To)>? moved = null)
    {
        string name = NationalCup.Rounds[round];
        var mine = Employed ? ties.FirstOrDefault(t => t.Has(HumanTeam.Id)) : null;
        string format = round == 0 ? NationalCupFormat(cup) + "\n\n" : "";
        // A game moved twice (for two ties) is told once, from its first night to its last.
        var once = moved?.GroupBy(m => m.Game.Index).Select(g => (g.First().Game, g.Last().To)).Where(m => m.Game.Date != m.To).ToList();
        string movedBase = once != null ? Rescheduled(once) : "";
        string movedLine = movedBase.Replace("Rescheduled around the knockout nights", "Rescheduled around the cup nights (this round's, and the later rounds' while you're still in it)");
        if (mine == null && movedBase != "")
        {
            // Run 497: your games can move for other clubs' ties too (a swap of nights); you're told, though you aren't drawn.
            Post($"Schedule change for the {NationalCup.Name}", $"The {NationalCup.Word(round)} has been drawn.{movedBase.Replace("knockout nights", "cup nights")}", "League");
        }
        if (mine != null)
        {
            bool home = mine.HomeId == HumanTeam.Id;
            int myTier = home ? mine.HomeTier : mine.AwayTier, theirTier = home ? mine.AwayTier : mine.HomeTier;
            var opp = FindTeam(mine.Other(HumanTeam.Id));
            string why = theirTier < myTier ? $" They're {NationalCup.Gap(myTier, theirTier)} above you: a chance at a giant-killing, and the smaller club hosts."
                : theirTier > myTier ? $" They're {NationalCup.Gap(theirTier, myTier)} below you, so you go to them: the smaller club hosts, and they'll want your scalp."
                : home ? " Same tier; you were drawn first, so you host." : " Same tier; they were drawn first, so they host.";
            // Run 497: an NBA coach's first word of the cup comes with the Round of 64, so it says how the cup works.
            string nbaFormat = round == NationalCup.NbaRound && myTier == 1
                ? $"The {NationalCup.Name} is every US club's knockout cup: tiers 4 and 5 started in November, and the {ties.Count} clubs " +
                  $"still in it from below the NBA meet the NBA's 32 now. One game a tie at the smaller club's arena; the Round of 32 is on " +
                  $"{NationalCup.Nominal(cup.Season, 4):MMM d}, the final on {NationalCup.Nominal(cup.Season, NationalCup.Final):MMM d}.\n\n" : "";
            Post($"{NationalCup.Name} {NationalCup.Word(round)}: {(home ? "home to" : "away at")} {opp?.FullName ?? "?"}",
                format + nbaFormat + $"You're drawn {(home ? "at home to" : "away at")} {CupClub(mine.Other(HumanTeam.Id), theirTier)}, {mine.Date:ddd, MMM d}.{why}" + movedLine, "League");
            return;
        }
        if (round == 0 && MyClubInPyramid)
        {
            int tier = UsaPyramid.Level(HumanLeague!.Key);
            int enter = NationalCup.EntryRound(tier);
            Post($"The {NationalCup.Name} begins", NationalCupFormat(cup) +
                $"\n\nYour club enters in the {NationalCup.Word(enter)}, drawn once the {NationalCup.Word(enter - 1)} is played.", "League");
            return;
        }
        if (round == 0 && Employed && InNabl && NationalRestDays().Count > 0)
        {
            // Run 497: an NBA coach hears of the cup once, with the nights his schedule keeps free for it.
            var weeks = Enumerable.Range(NationalCup.NbaRound, NationalCup.Final - NationalCup.NbaRound + 1)
                .Select(r => $"{NationalCup.Rounds[r]} {NationalCup.Nominal(cup.Season, r):MMM d}");
            Post($"The {NationalCup.Name} begins", NationalCupFormat(cup) +
                // H881 (run 558): the calendar frees all three days in the Round of 64's week only, and a tie can be a day off these dates.
                $"\n\nThe NBA's schedule keeps these nights free of league games, and moves any game that would fall the night before or after " +
                $"a club's tie: {string.Join(", ", weeks)}. A tie against a lower-division club is played on that week's Thursday.", "League");
            return;
        }
        if (round == 0) { PostWorld($"The {NationalCup.Name} begins", NationalCupFormat(cup)); return; }
        if (round >= NationalCup.NbaRound)
        {
            // Run 497: the NBA's rounds are drawn in the digest: the ties with a club from below the NBA first, then the rest.
            string Tie(NationalCupTie t) => $"{CupClub(t.HomeId, t.HomeTier)} v {CupClub(t.AwayId, t.AwayTier)}, {t.Date:ddd MMM d}";
            var order = ties.OrderByDescending(t => Math.Max(t.HomeTier, t.AwayTier)).ThenBy(t => t.Date).ThenBy(t => t.HomeId).ToList();
            const int show = 12;
            PostWorld($"The {NationalCup.Name}: the {NationalCup.Word(round)} draw",
                string.Join("\n", order.Take(show).Select(Tie)) + (order.Count > show ? $"\n… and {order.Count - show} more ties." : "") +
                "\n\nOne game a tie, at the smaller club's arena.");
        }
    }

    private void TellMyNationalTie(NationalCupSeason cup, NationalCupTie tie, GameResult r)
    {
        var us = r.Home.Team == HumanTeam ? r.Home : r.Away;
        var them = us == r.Home ? r.Away : r.Home;
        bool won = us.Points > them.Points;
        bool home = us == r.Home;
        int myTier = home ? tie.HomeTier : tie.AwayTier, theirTier = home ? tie.AwayTier : tie.HomeTier;
        string name = NationalCup.Rounds[tie.Round];
        string story = won && theirTier < myTier ? $" A giant-killing: you knocked out a club {NationalCup.Gap(myTier, theirTier)} above you."
            : !won && theirTier > myTier ? $" Knocked out by a club {NationalCup.Gap(theirTier, myTier)} below you: a giant-killing, and you were the giant."
            : "";
        int next = tie.Round + 1;
        string after = tie.Round == NationalCup.Final ? (won ? $" The {NationalCup.Name} is yours." : " Runners-up: the cup goes to them.")
            : !won ? " Out of the cup; the league season goes on."
            : next == NationalCup.NbaRound ? $" You're in the {NationalCup.Rounds[next]}, where the NBA's 32 clubs join."
            : next == NationalCup.Final ? " You're in the final."
            : $" You're in the draw for the {NationalCup.Word(next)}.";
        Post($"{NationalCup.Name} {NationalCup.Word(tie.Round)}: {(won ? "W" : "L")} {us.Points}-{them.Points} v {them.Team.FullName}",
            $"{(won ? "You beat" : "You lost to")} {them.Team.TheFullName} {Math.Max(us.Points, them.Points)}-{Math.Min(us.Points, them.Points)} " +
            $"{(home ? "at home" : them.Team.InTheirCity)}{(r.Overtimes > 0 ? " after overtime" : "")}.{story}{after}" +
            (tie.TopScorer != null ? $" Top scorer for the winners: {tie.TopScorer}." : "") +
            "\n\nCup games don't count in the league table or the season's statistics.", "Game");
        foreach (var (p, inj) in r.Injuries.Where(x => x.player.TeamId == HumanTeam.Id))
        {
            int days = inj.DaysOut(Today);
            if (inj.AttributeLoss <= 0 && days <= KnockDays) { WeekKnocks.Add($"{p.Name}: {inj.Name}, out about {DayCount(days)} (back {inj.ReturnDate:MMM d})"); continue; }
            Post(InjuryTitle(p, inj), $"Out approximately {DayCount(days)} (expected return {inj.BackOn(Today)}).{(inj.AttributeLoss > 0 ? " The medical staff expect some lasting loss of athleticism." : "")}", "Medical");
        }
    }

    /// <summary>The round's story for the digest: how many went to the smaller club, and the biggest giant-killings (yours is
    /// told in its own message, so it isn't repeated here).</summary>
    private void TellNationalRound(NationalCupSeason cup, int round)
    {
        var ties = cup.RoundTies(round);
        string name = NationalCup.Rounds[round];
        var kills = ties.Where(t => t.GiantKilling && !(Employed && t.Has(HumanTeam.Id)))
            .OrderByDescending(t => t.WinnerTier - t.LoserTier).ThenBy(t => t.Date).ThenBy(t => t.HomeId).ToList();
        int all = ties.Count(t => t.GiantKilling), across = ties.Count(t => t.HomeTier != t.AwayTier);
        string Line(NationalCupTie t)
        {
            int wp = Math.Max(t.HomePoints!.Value, t.AwayPoints!.Value), lp = Math.Min(t.HomePoints!.Value, t.AwayPoints!.Value);
            return $"{CupClub(t.WinnerId!.Value, t.WinnerTier!.Value)} {wp}-{lp} {CupClub(t.LoserId!.Value, t.LoserTier!.Value)}";
        }
        int next = round + 1;
        string ahead = round == NationalCup.Final ? ""
            : next < NationalCup.NbaRound ? $"{ties.Count} clubs go through to the {NationalCup.Word(next)}, where {(next == 1 ? "tier 3" : "the G League")}'s 32 clubs join them."
            : next == NationalCup.NbaRound ? $"{ties.Count} clubs are left for the Round of 64 ({NationalCup.Nominal(cup.Season, NationalCup.NbaRound):MMM d}), where the NBA's 32 clubs join them."
            : next == NationalCup.Final ? "The final is next."
            : $"{ties.Count} clubs go through to the {NationalCup.Word(next)}.";
        if (round == NationalCup.Final) return; // the final has its own story (CrownNationalCup)
        int lowest = ties.Select(t => t.WinnerTier!.Value).DefaultIfEmpty(0).Max();
        int lowestCount = ties.Count(t => t.WinnerTier == lowest);
        string survivors = lowest >= (round >= NationalCup.NbaRound ? 2 : 3) ? $" {lowestCount} {NationalCup.TierWord(lowest)} club{(lowestCount == 1 ? " is" : "s are")} still in." : "";
        PostWorld($"The {NationalCup.Name}: the {NationalCup.Word(round)}",
            TiersLine(all, across, ties.Select(t => t.HomeTier)) +
            (kills.Count > 0 ? "\n\nThe giant-killings:\n" + string.Join("\n", kills.Take(6).Select(Line)) + (kills.Count > 6 ? $"\n… and {kills.Count - 6} more." : "") : "") +
            $"\n\n{ahead}{survivors}");
    }

    /// <summary>The round's giant-killings in words. H726 (run 532): "0 of the 0 ties", "1 of the 1 ties".</summary>
    internal static string TiersLine(int kills, int across, IEnumerable<int> tiers) => across switch
    {
        0 => tiers.Distinct().ToList() is [var only]
            ? $"Only {(only <= 1 ? Hardwood.Core.Names.Brand.TopShort : NationalCup.TierWord(only))} clubs are left." : "Every tie was between clubs from the same tier.",
        1 => $"The one tie between clubs from different tiers went to the club from the {(kills == 1 ? "lower" : "higher")} tier.",
        _ => $"{(kills == 0 ? "None" : kills)} of the {across} ties between clubs from different tiers went to the club from the lower tier.",
    };
}
