using System.Text.Json;
using Hardwood.Core.Model;

namespace Hardwood.Core.Engine;

/// <summary>
/// Run 348 (queue item 6, Tactics part 2, `danny-tactics-mockup-dec5`): what a plan is projected to do, per game, from the
/// engine itself. The page's tiles ("Projected net rating: scores X, allows Y per 100"), WHERE THE SHOTS COME FROM and WHAT
/// IT MEANS read this, so every number on them is one the engine produced, not a separate model that could disagree.
/// <para>
/// How: the same game engine plays a short series against the next opponent on COPIES of both teams (their tactics cloned;
/// the players are only read, and with no date no injuries are rolled), with fixed seeds drawn from the two teams and the
/// day. Nothing in the world is written: not the tactics, not the coaches' film (<see cref="CoachAi.Remember"/> runs on the
/// copies), not the world's random stream. The plan and the "system default" (the same plan with every play at Normal and
/// Normal pace) use the same seeds, so the difference between them is the plan's, not the dice's.
/// </para>
/// </summary>
public static class TacticProjection
{
    /// <summary>Games in a projection (half at home, half away), about 0.7 s off the UI thread. A game's numbers swing a
    /// lot, so every average carries its standard error (<see cref="Line.Se"/>) and the page only calls a change one
    /// when it is clear of the noise (<see cref="Clear"/>).</summary>
    public const int Games = 24;

    /// <summary>The per-game samples behind each average, keyed as <see cref="Line.Se"/> reads them.</summary>
    public enum Stat { ScoredPer100, AllowedPer100, PointsFor, Possessions, ThreeShare, Turnovers, AssistedShare, Zone0, Zone1, Zone2, Zone3, Zone4,
        // Run 349 (the Defence chain): what the other team gets.
        PointsAgainst, TheirTurnovers, Fouls, DefRebShare, TheirZone0, TheirZone1, TheirZone2, TheirZone3, TheirZone4 }

    /// <summary>One projection, per game (averages over the series).</summary>
    public sealed record Line(
        double ScoredPer100, double AllowedPer100, double PointsFor, double PointsAgainst, double Possessions,
        double ThreeShare, double Turnovers, double AssistedShare, double[] ZoneShare,
        double[] TheirZoneShare, double TheirTurnovers, double Fouls, double DefRebounds)
    {
        /// <summary>Run 349: the share of their misses you rebound (your defensive rebounds over yours plus their offensive ones).</summary>
        public double DefRebShare { get; init; }
        public double Net => ScoredPer100 - AllowedPer100;
        /// <summary>H424 (run 374): the standard error of <see cref="Net"/>.</summary>
        public double NetSe => Math.Sqrt(Math.Pow(Se.GetValueOrDefault(Stat.ScoredPer100), 2) + Math.Pow(Se.GetValueOrDefault(Stat.AllowedPer100), 2));
        /// <summary>The standard error of each average (the spread of the games over √games).</summary>
        public Dictionary<Stat, double> Se { get; init; } = new();
    }

    /// <summary>Whether the change from <paramref name="b"/> to <paramref name="a"/> in a stat is clear of the noise: more than
    /// twice the standard error of the difference.</summary>
    public static bool Clear(Line a, Line b, Stat s, double diff) =>
        Math.Abs(diff) > 2 * Math.Sqrt(Math.Pow(a.Se.GetValueOrDefault(s), 2) + Math.Pow(b.Se.GetValueOrDefault(s), 2));

    /// <summary>H424: whether two plans' net ratings differ by more than the games' noise.</summary>
    public static bool ClearNet(Line a, Line b) => Math.Abs(a.Net - b.Net) > 2 * Math.Sqrt(a.NetSe * a.NetSe + b.NetSe * b.NetSe);

    /// <summary>The five court zones, as the page groups them: at the rim/post, short and long twos, corner and above-the-break threes.</summary>
    public static readonly ShotZone[] Zones = { ShotZone.Rim, ShotZone.ShortMid, ShotZone.LongMid, ShotZone.CornerThree, ShotZone.AboveBreakThree };

    /// <summary>
    /// What a projection plays with, taken on the caller's thread (the page's): copies of both teams holding only the men
    /// dressed that day (<see cref="Lineups.Dressed"/>; the games run with no date, so the engine rolls no injuries and a hurt
    /// man must be left out here), and cloned tactics. <see cref="Run"/> can then play it on any thread.
    /// </summary>
    public sealed record Snapshot(Team Us, Team Them, Tactic Plan, Tactic TheirTactic, ulong Seed);

    /// <summary>Takes the snapshot; null when either side can't dress five.</summary>
    public static Snapshot? Take(Team us, Tactic plan, Team opp, DateOnly? on)
    {
        var mine = Lineups.Dressed(us, on).ToList(); var theirs = Lineups.Dressed(opp, on).ToList();
        if (mine.Count < 5 || theirs.Count < 5) return null;
        var a = Copy(us, plan, mine); var b = Copy(opp, opp.Tactic, theirs);
        // Review: the depth charts are copied too, so the games never read a dictionary the Rotation page or the day can write.
        a.PlayingHurt = Hurt(us, mine); b.PlayingHurt = Hurt(opp, theirs);   // H940 (run 572)
        HashSet<int>? Hurt(Team t, List<Player> dressed) => on == null ? null : dressed.Where(p => Lineups.MakesUpNumbers(t, p, on)).Select(p => p.Id).ToHashSet();
        a.DepthChart = CloneChart(us.DepthChart); b.DepthChart = CloneChart(opp.DepthChart);
        // Run 350: your assistant's dice are pinned to the game's day, so the games (played with no date) play his plan for it.
        a.Eye = us.Eye is { } e ? e with { Day = on } : null;
        return new Snapshot(a, b, Clone(plan), Clone(opp.Tactic), Seed(us, opp, on));
    }

    /// <summary>Take and run on this thread (tests, the CLI).</summary>
    public static Line? Project(Team us, Tactic plan, Team opp, Rules rules, DateOnly? on, int games = Games, EngineConfig? cfg = null) =>
        Take(us, plan, opp, on) is { } snap ? Run(snap, rules, games, cfg) : null;

    /// <summary>
    /// Plays <paramref name="games"/> games of the snapshot's two teams (half at home, half away; a neutral court's rules stay
    /// neutral) and averages them. Each game gets fresh copies of the snapshot's tactics, so the engine's own pre-game steps
    /// can't carry from one game to the next.
    /// </summary>
    public static Line? Run(Snapshot snap, Rules rules, int games = Games, EngineConfig? cfg = null)
    {
        var sim = new GameSimulator(cfg);
        ulong seed = snap.Seed;
        double pf = 0, pa = 0, poss = 0, oppPoss = 0, fga = 0, tpa = 0, tov = 0, ast = 0, fgm = 0, theirTov = 0, fouls = 0, dreb = 0, theirOreb = 0;
        var zones = new double[5]; var theirZones = new double[5];
        int played = 0;
        var samples = Enum.GetValues<Stat>().ToDictionary(x => x, _ => new List<double>());
        for (int g = 0; g < games; g++)
        {
            var me = Copy(snap.Us, snap.Plan, snap.Us.Roster); var them = Copy(snap.Them, snap.TheirTactic, snap.Them.Roster);
            bool home = g % 2 == 0;
            var r = home ? sim.Simulate(me, them, rules, seed + (ulong)g * 0x9E3779B97F4A7C15UL)
                         : sim.Simulate(them, me, rules, seed + (ulong)g * 0x9E3779B97F4A7C15UL);
            var mine = home ? r.Home : r.Away; var theirs = home ? r.Away : r.Home;
            pf += mine.Points; pa += theirs.Points; poss += mine.Possessions; oppPoss += theirs.Possessions;
            fga += mine.FGA; tpa += mine.ThreePA; tov += mine.Turnovers; ast += mine.Assists; fgm += mine.FGM;
            theirTov += theirs.Turnovers; fouls += mine.Fouls; dreb += mine.DReb; theirOreb += theirs.OReb;
            for (int i = 0; i < 5; i++)
            {
                zones[i] += mine.Lines.Sum(l => l.ZoneAttempts[i]);
                theirZones[i] += theirs.Lines.Sum(l => l.ZoneAttempts[i]);
            }
            double gp = Math.Max(1, mine.Possessions), gfga = Math.Max(1, mine.FGA), gz = Math.Max(1, mine.Lines.Sum(l => l.ZoneAttempts.Sum()));
            samples[Stat.ScoredPer100].Add(mine.Points / gp * 100); samples[Stat.AllowedPer100].Add(theirs.Points / Math.Max(1.0, theirs.Possessions) * 100);
            samples[Stat.PointsFor].Add(mine.Points); samples[Stat.Possessions].Add(mine.Possessions);
            samples[Stat.ThreeShare].Add(mine.ThreePA / gfga); samples[Stat.Turnovers].Add(mine.Turnovers);
            samples[Stat.AssistedShare].Add(mine.FGM > 0 ? (double)mine.Assists / mine.FGM : 0);
            for (int i = 0; i < 5; i++) samples[Stat.Zone0 + i].Add(mine.Lines.Sum(l => l.ZoneAttempts[i]) / gz);
            double tgz = Math.Max(1, theirs.Lines.Sum(l => l.ZoneAttempts.Sum()));
            for (int i = 0; i < 5; i++) samples[Stat.TheirZone0 + i].Add(theirs.Lines.Sum(l => l.ZoneAttempts[i]) / tgz);
            samples[Stat.PointsAgainst].Add(theirs.Points); samples[Stat.TheirTurnovers].Add(theirs.Turnovers); samples[Stat.Fouls].Add(mine.Fouls);
            samples[Stat.DefRebShare].Add(mine.DReb + theirs.OReb > 0 ? (double)mine.DReb / (mine.DReb + theirs.OReb) : 0);
            played++;
        }
        if (played == 0 || poss <= 0 || oppPoss <= 0) return null;
        double zs = zones.Sum(), tz = theirZones.Sum();
        return new Line(
            ScoredPer100: pf / poss * 100, AllowedPer100: pa / oppPoss * 100,
            PointsFor: pf / played, PointsAgainst: pa / played, Possessions: poss / played,
            ThreeShare: fga > 0 ? tpa / fga : 0, Turnovers: tov / played, AssistedShare: fgm > 0 ? ast / fgm : 0,
            ZoneShare: zones.Select(z => zs > 0 ? z / zs : 0).ToArray(),
            TheirZoneShare: theirZones.Select(z => tz > 0 ? z / tz : 0).ToArray(),
            TheirTurnovers: theirTov / played, Fouls: fouls / played, DefRebounds: dreb / played)
        { DefRebShare = dreb + theirOreb > 0 ? dreb / (dreb + theirOreb) : 0, Se = samples.ToDictionary(kv => kv.Key, kv => StdErr(kv.Value)) };
    }

    private static double StdErr(List<double> x)
    {
        if (x.Count < 2) return 0;
        double m = x.Average(), v = x.Sum(y => (y - m) * (y - m)) / (x.Count - 1);
        return Math.Sqrt(v / x.Count);
    }

    /// <summary>
    /// The system default for a plan: the same system, scheme, roles and matchups, with every play at Normal (the system's own
    /// mix, the white tick on the page) and Normal pace. The shot-location dials stay as set (they aren't on the page's rows).
    /// </summary>
    public static Tactic SystemDefault(Tactic plan, double paceNormal = Paces.Nba)
    {
        var t = Clone(plan);
        if (t.Levers != null)
        {
            foreach (var p in Enum.GetValues<PossessionLever>()) t.Levers.Set(p, 0);
            t.Levers.PickAndRoll = 0;
            if (t.Levers.IsNormal) t.Levers = null;
        }
        t.Pace = paceNormal;
        return t;
    }

    /// <summary>
    /// Run 349 (the Defence chain's "how they usually shoot"): the same plan with a plain defence: man-to-man, Balanced
    /// pressure, no double-team, no stopper, no matchups or assignments, no press. Their shots against it are their usual
    /// mix; against your defence they are what you take away or give up.
    /// </summary>
    public static Tactic DefenceDefault(Tactic plan)
    {
        var t = Clone(plan);
        t.Scheme = DefensiveScheme.Man; t.DefensiveAggression = 50; t.DoubleStar = false; t.StarStopperId = null;
        t.Matchups = null; t.Assignments = null; t.FullCourtPress = false;
        return t;
    }

    /// <summary>A deep copy of a tactic through the save's own JSON, so a projection can't write the real one.</summary>
    public static Tactic Clone(Tactic t) => JsonSerializer.Deserialize<Tactic>(JsonSerializer.Serialize(t))!;

    /// <summary>A copy of a team that shares its players (only read by a game with no date) and plays a cloned tactic.</summary>
    internal static Team Copy(Team t, Tactic tactic, IEnumerable<Player> roster)
    {
        var c = new Team
        {
            Id = t.Id, City = t.City, Name = t.Name, Abbreviation = t.Abbreviation, Division = t.Division, Conference = t.Conference,
            ArenaCapacity = t.ArenaCapacity, PrimaryColor = t.PrimaryColor, SecondaryColor = t.SecondaryColor, LogoStyle = t.LogoStyle,
            Tactic = Clone(tactic), DepthChart = t.DepthChart, Coach = t.Coach, Owner = t.Owner,
            Chemistry = t.Chemistry, WeeksTogether = t.WeeksTogether, CoachName = t.CoachName, Training = t.Training,
        };
        c.Eye = t.Eye;   // run 350
        c.PlayingHurt = t.PlayingHurt;   // H940 (run 572)
        c.Lean = t.Lean;   // career ties step 6 (review): a projected opponent from your tree plans as the real one does
        c.FitLeague = t.FitLeague;   // H517 (run 410): a projected club carries its league's level, as the real one does (the game reads both clubs on the stronger one's: FitLevel.Between)
        c.Roster.AddRange(roster);
        c.Staff.AddRange(t.Staff);
        foreach (var id in t.CaptainIds) c.CaptainIds.Add(id);
        return c;
    }

    private static DepthChart? CloneChart(DepthChart? c) =>
        c == null ? null : new DepthChart { Starters = new List<int>(c.Starters), MinutesTargets = new Dictionary<int, double>(c.MinutesTargets) };

    /// <summary>A seed from the two teams and the day (FNV-1a; never string.GetHashCode, run 215's lesson).</summary>
    private static ulong Seed(Team us, Team opp, DateOnly? on)
    {
        ulong h = 14695981039346656037UL;
        void Mix(long v) { for (int i = 0; i < 8; i++) { h ^= (byte)(v >> (i * 8)); h *= 1099511628211UL; } }
        Mix(us.Id); Mix(opp.Id); Mix(on?.DayNumber ?? 0); Mix(348);
        return h;
    }
}
