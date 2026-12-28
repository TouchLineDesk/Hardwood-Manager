using System.Text.Json;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;

namespace Hardwood.Core.RealWorld;

/// <summary>One real NBA player's line in the data pack (Data/nba_players.json): this season so far and last season (with last season's team; "2TM" when traded).
/// <paramref name="NotYet"/>: on a real roster but hadn't played in 2026-27 when the data was checked (R2 part 2b); <paramref name="Cur"/> is then null,
/// and a player with no 2025-26 NBA line either (a 2026 rookie, or out all last season) has no <paramref name="Prev"/> and is rated at bench level.</summary>
public sealed record RealPlayerLine(string Name, int Age, string Team, string Pos, double?[]? Cur, double?[]? Prev, string? PrevTeam = null, bool NotYet = false);

/// <summary>A team's real record in a season (data pack).</summary>
public sealed record RealRecordLine(string Team, int W, int L)
{
    public double Pct => W + L == 0 ? 0.5 : (double)W / (W + L);
}

/// <summary>What the stats say about one real player, before he is turned into game ratings.</summary>
public sealed record RealRating(RealPlayerLine Line, double Per36, double Minutes, double Score)
{
    /// <summary>Per-36 box numbers, blended across this season and last (last season counts 70%).</summary>
    public required Dictionary<string, double> Rates { get; init; }
}

/// <summary>
/// The real NBA's players (R2 part 1, decisions #204-#209): every player who has played in 2026-27, on his real team,
/// rated from his real box-score numbers. The stats-to-ratings converter ranks the players by production per minute
/// (Game Score per 36, shrunk toward a bench level for small samples) plus the minutes their coaches give them, then
/// hands out the generated league's own Current Ability values in that order, so the real league has exactly the
/// spread of talent the game is balanced for. The attributes are then shaped by what each player does: shooting from
/// his percentages, playmaking from assists, rebounding, steals and blocks from his rates. Since R2 part 2a his
/// contract, birthday, height and birth country are real (Data/nba_rosters.json), and each club has its real head coach.
/// Since R2 part 2b the players on real rosters who hadn't played yet this season are in too (rated from last season),
/// and the leading veterans' careers carry in (<see cref="RealCareers"/>).
/// </summary>
public static class RealPlayers
{
    private static readonly Lazy<Pack> _pack = new(Load);
    public static IReadOnlyList<RealPlayerLine> Lines => _pack.Value.Players;
    public static IReadOnlyList<RealRecordLine> LastSeason => _pack.Value.Last;
    public static IReadOnlyList<RealRecordLine> ThisSeason => _pack.Value.This;
    public static string Checked => _pack.Value.Checked;
    /// <summary>H497 (run 371): the real players in their first NBA season in <see cref="RookieYear"/>, so 2026-27 has a Rookie of the Year.</summary>
    public static IReadOnlySet<string> Rookies => _pack.Value.Rookies;
    public const int RookieYear = 2026;
    public static string Source => _pack.Value.Source;

    /// <summary>A full roster; extra real players (two-way and end-of-bench) are left out, the weakest first.</summary>
    public const int RosterMax = 15;
    /// <summary>Last season's numbers count this much against this season's, minute for minute.</summary>
    public const double PrevWeight = 0.7;
    /// <summary>Small samples are pulled toward a bench player's production (Game Score 7 per 36) by this many minutes.</summary>
    public const double PriorMinutes = 250, PriorPer36 = 7;
    /// <summary>Each minute per game his coaches give him is worth this much Game Score per 36 in the ranking.</summary>
    public const double MinutesWeight = 0.35;
    /// <summary>Team context, as box plus-minus does it: box scores miss defence and team play, so a player's ranking
    /// moves with how his team did while he played (win % above .500, times his minutes share).</summary>
    public const double ContextWeight = 16;
    /// <summary>A real player's room to grow is this share of what the generator would give a made-up player of his age
    /// and ability (#227): a real 22-year-old already playing like an All-Star is a known quantity, not a lottery ticket,
    /// and full headroom put two real 22-year-olds at PA 200 and made dynasties of their clubs in the audit.</summary>
    public const double PotentialHeadroom = 0.75;

    private static readonly string[] Cols = { "G", "MP", "FGA", "FG%", "3PA", "3P%", "FTA", "FT%", "ORB", "DRB", "AST", "STL", "BLK", "TOV", "PTS" };

    /// <summary>Rate every real player from his lines.</summary>
    public static List<RealRating> Rate() => Lines.Select(Rate).ToList();

    public static RealRating Rate(RealPlayerLine p)
    {
        double totMin = 0, totGs = 0, games = 0, mpgW = 0, ctx = 0;
        var tot = Cols.Skip(2).ToDictionary(c => c, _ => 0.0);
        void Add(double?[]? row, double w, double context)
        {
            if (row == null) return;
            double g = row[0] ?? 0, mp = row[1] ?? 0;
            if (g <= 0) return;
            double V(string c) => row[Array.IndexOf(Cols, c)] ?? 0;
            double fga = V("FGA"), fgm = fga * V("FG%"), fta = V("FTA"), ftm = fta * V("FT%");
            double gs = V("PTS") + 0.4 * fgm - 0.7 * fga - 0.4 * (fta - ftm) + 0.7 * V("ORB") + 0.3 * V("DRB")
                      + V("STL") + 0.7 * V("AST") + 0.7 * V("BLK") - V("TOV");
            totMin += w * g * mp; totGs += w * g * gs; games += w * g; mpgW += w * g * mp; ctx += w * g * mp * context;
            foreach (var c in tot.Keys.ToList())
            {
                // Percentages are weighted by attempts; counts by games.
                tot[c] += c switch
                {
                    "FG%" => w * g * fgm, "FT%" => w * g * ftm, "3P%" => w * g * V("3PA") * V("3P%"),
                    _ => w * g * V(c),
                };
            }
        }
        Add(p.Cur, 1.0, Context(ThisSeason, p.Team, 10));
        Add(p.Prev, PrevWeight, Context(LastSeason, p.PrevTeam, 0));
        double per36 = (totGs + PriorPer36 / 36 * PriorMinutes) / (totMin + PriorMinutes) * 36;
        double mpg = games > 0 ? mpgW / games : 0;
        var rates = new Dictionary<string, double>();
        double per = totMin > 0 ? 36 / totMin : 0;
        foreach (var c in new[] { "FGA", "3PA", "FTA", "ORB", "DRB", "AST", "STL", "BLK", "TOV", "PTS" }) rates[c] = tot[c] * per;
        rates["FG%"] = tot["FGA"] > 0 ? tot["FG%"] / tot["FGA"] : 0.45;
        rates["FT%"] = tot["FTA"] > 0 ? tot["FT%"] / tot["FTA"] : 0.75;
        rates["3P%"] = tot["3PA"] > 0 ? tot["3P%"] / tot["3PA"] : 0.33;
        rates["Min"] = totMin;
        double context = totMin > 0 ? ctx / totMin : 0;
        return new RealRating(p, per36, mpg, per36 + MinutesWeight * mpg + ContextWeight * context * Math.Min(1, mpg / 30)) { Rates = rates };
    }

    /// <summary>How far above .500 a team was (a short record is pulled toward .500 by <paramref name="pseudo"/> games each way).</summary>
    private static double Context(IReadOnlyList<RealRecordLine> records, string? team, int pseudo)
    {
        var r = records.FirstOrDefault(x => x.Team == team);
        return r == null ? 0 : (r.W + pseudo / 2.0) / (r.W + r.L + pseudo) - 0.5;
    }

    /// <summary>
    /// Put the real players on a freshly generated league whose teams are already the real franchises (see
    /// <see cref="RealWorldData.Apply"/>). Each real player takes over a generated player's id (so nothing else in the
    /// world can clash with him); a team with fewer than 15 real players keeps its weakest generated players to fill up.
    /// </summary>
    public static void Apply(League league, ulong seed)
    {
        var teams = league.Teams.Take(RealWorldData.Teams.Count).ToList();
        var byAbbr = teams.ToDictionary(t => t.Abbreviation);
        // The talent ladder the game is balanced for: every CA the generator dealt the 30 teams, best first.
        var ladder = teams.SelectMany(t => t.Roster).Select(p => p.CurrentAbility).OrderByDescending(x => x).ToList();
        var rated = Rate().Where(r => byAbbr.ContainsKey(r.Line.Team)).ToList();
        var kept = rated.GroupBy(r => r.Line.Team).SelectMany(g => g.OrderByDescending(r => r.Score).Take(RosterMax)).ToList();
        // The ladder is dealt to the players who make a roster (R2 part 2b: with the 68 not yet seen this season there
        // are more real players than places, and the ones left out mustn't take the bottom of the ladder with them).
        var order = kept.OrderByDescending(r => r.Score).ToList();
        var caOf = new Dictionary<RealRating, int>();
        for (int i = 0; i < order.Count; i++)
            caOf[order[i]] = ladder[(int)Math.Round((double)i / Math.Max(1, order.Count - 1) * (ladder.Count - 1))];

        var ageDay = new DateOnly(league.Season + 1, 2, 1); // Basketball-Reference ages are on February 1 of the season
        var rng = new Rng(seed ^ 0x5245414CUL);
        var ids = new Dictionary<string, int>();
        foreach (var team in teams)
        {
            var mine = kept.Where(r => r.Line.Team == team.Abbreviation).OrderByDescending(r => r.Score).ToList();
            if (mine.Count == 0) continue;
            // The generated players give up their places (and ids) best first; the weakest stay on as the end of the bench.
            var slots = team.Roster.OrderByDescending(p => p.CurrentAbility).Take(mine.Count).ToList();
            foreach (var (old, real) in slots.Zip(mine))
            {
                var p = Build(real, caOf[real], old.Id, rng, ageDay, league);
                p.TeamId = team.Id;
                p.Contract = RealContract(real.Line.Name, league) ?? new Contract
                {
                    // Not on the contracts page: a two-way or Exhibit 10 deal. The league minimum for this season.
                    Years = 1, Salary = league.Finance.MinSalary, StartSeason = league.Season,
                };
                int at = team.Roster.IndexOf(old);
                team.Roster[at] = p;
                ids[real.Line.Name] = p.Id;
                // His real career so far (R2 part 2b, #224): the records book, milestones and Hall of Fame start from it.
                if (RealCareers.Totals(real.Line, p.Id, a => teams.FirstOrDefault(t => t.Abbreviation == a)?.Id) is { } career) league.Careers[p.Id] = career;
                team.Tactic.Roles.Remove(old.Id);
            }
            team.DepthChart = null;
            // Real salaries are kept as they are (#217): the real 2026-27 cap ($164.96M) is the game's own $165M, so a
            // real payroll means the same thing here as in the NBA. Clubs open over their owners' wage share and work
            // back down as deals run out, as real teams over the cap do.
            if (CoachesByTeam.TryGetValue(team.Abbreviation, out var coach)) team.CoachName = coach;
        }
        // H110 / D51 B (#449): the SuperSonics and Aces are stocked by an expansion draft from the 30 real clubs.
        ExpansionDraft(league);
        // The real record book, with LeBron's id on his career points (#225).
        RealRecordChase.Seed(league.Records, ids);
        // K1 (run 111): the biggest real deals carry a relegation release clause.
        Hardwood.Core.Season.ContractMarket.GrantReleaseClauses(league);
    }

    /// <summary>How many players each real club protects in the expansion draft (the NBA's rule).</summary>
    public const int ExpansionProtected = 8;

    /// <summary>
    /// The expansion draft (H110; Danny's D51 B, #449). The clubs that make the NBA 32 (the Seattle SuperSonics and the
    /// Las Vegas Aces) came up with generated rosters rated like a contender's, so made-up players led the NBA's assist and
    /// steal tables. Instead, every real club protects its best <see cref="ExpansionProtected"/> and loses at most one
    /// player; the expansion clubs pick in turn (Seattle first), each taking the best player left with a little weight on
    /// the positions it still needs, until each has a full roster or no club has a player left to lose. The generated
    /// players they came up with leave the league, as the generated fillers did when the real players arrived. Deterministic
    /// (no RNG), so nothing else in the world moves. Returns the picks, in order.
    /// </summary>
    internal static List<(Team To, Team From, Player Player)> ExpansionDraft(League league)
    {
        var picks = new List<(Team, Team, Player)>();
        var real = league.Teams.Take(RealWorldData.Teams.Count).ToList();
        var expansion = league.Teams.Skip(RealWorldData.Teams.Count).Take(RealWorldData.Expansion.Count).ToList();
        if (expansion.Count == 0 || real.Count < RealWorldData.Teams.Count) return picks;
        // Once only: expansion clubs whose rosters are already real players have been drafted.
        var realNames = Lines.Select(l => l.Name).ToHashSet();
        if (expansion.All(t => t.Roster.Count > 0 && t.Roster.All(p => realNames.Contains(p.Name)))) return picks;
        int size = Math.Min(RosterMax, league.Finance.RosterMax);
        var available = real.Where(t => t.Roster.Count > ExpansionProtected)
            .ToDictionary(t => t, t => t.Roster.OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).Skip(ExpansionProtected).ToList());
        if (available.Count == 0) return picks;
        var drafted = expansion.ToDictionary(t => t, _ => new List<Player>());
        for (int round = 0; round < size && available.Count > 0; round++)
            foreach (var club in expansion)
            {
                if (available.Count == 0) break;
                var mine = drafted[club];
                int Need(Player p) => Math.Max(0, mine.Count(x => x.PrimaryPosition == p.PrimaryPosition) - 2);
                var (from, pick) = available.SelectMany(kv => kv.Value.Select(p => (kv.Key, p)))
                    .OrderByDescending(x => x.p.CurrentAbility - 6 * Need(x.p)).ThenBy(x => x.p.Id).First();
                mine.Add(pick);
                available.Remove(from);
                picks.Add((club, from, pick));
            }
        foreach (var club in expansion)
        {
            if (drafted[club].Count == 0) continue;
            foreach (var old in club.Roster) club.Tactic.Roles.Remove(old.Id);
            club.Roster.Clear();
            club.DepthChart = null;
        }
        foreach (var (to, from, p) in picks)
        {
            from.Roster.Remove(p);
            from.Tactic.Roles.Remove(p.Id);
            from.DepthChart = null;
            p.TeamId = to.Id;
            to.Roster.Add(p);
        }
        return picks;
    }

    /// <summary>His real deal (#217): this season's salary, for every season the contracts page lists. Null if the
    /// source has no salary for him.</summary>
    public static Contract? RealContract(string name, League league) =>
        Bios.TryGetValue(name, out var b) && b.Salary is long salary
            ? new Contract
            {
                Years = Math.Clamp(b.Years ?? 1, 1, 6),
                Salary = Math.Max(league.Finance.MinSalary, (long)Math.Round(salary / 10_000.0) * 10_000),
                StartSeason = league.Season,
            }
            : null;

    /// <summary>H229 (run 232): a rookie-scale deal with its extension already signed: six seasons listed, the first a rookie
    /// wage (under <see cref="RookieShareOfCap"/> of the cap), for a player 24 or under. The source gives one salary a player,
    /// so the five extension years were paid at the rookie number (Wembanyama, the best player in the game, at $16.9M × 6).
    /// Seven real players (the 2023 draft's extensions).</summary>
    public const int RookieExtensionYears = 6;
    public const double RookieShareOfCap = 0.12;
    /// <summary>H229: a rookie extension is worth at most a quarter of the cap (the NBA's rookie maximum).</summary>
    public const double RookieMaxShareOfCap = 0.25;

    /// <summary>True when the source's deal for <paramref name="name"/> is a rookie-scale year followed by an extension.</summary>
    public static bool IsRookieExtension(string name) =>
        Bios.TryGetValue(name, out var b) && b.Salary is long salary && b.Years == RookieExtensionYears && RealCap > 0
        && salary < RealCap * RookieShareOfCap && b.Born is { } born && born >= new DateOnly(2002, 2, 2); // 24 or under on Feb 1 2027

    /// <summary>
    /// H229 (run 232): the extension's wage, from the summer the rookie year ends. Called as contracts tick down: when
    /// <paramref name="p"/> still holds the source's untouched deal (all six years left, at the real salary), the rest of it
    /// is paid at his market value for his ability now (<see cref="Hardwood.Core.Season.ContractMarket.MarketSalary"/>), between his rookie wage and
    /// the rookie maximum. Null otherwise: a re-signed, renegotiated or generated player's deal is never touched. No random
    /// draw and nothing saved: once the salary moves, the deal no longer matches the source.
    /// </summary>
    public static long? RookieExtensionSalary(Player p, Finance finance, DateOnly on)
    {
        if (p.Contract is not { } c || !IsRookieExtension(p.Name) || c.Years != RookieExtensionYears) return null;
        var real = Bios[p.Name];
        long rookie = Math.Max(finance.MinSalary, (long)Math.Round(real.Salary!.Value / 10_000.0) * 10_000);
        if (c.Salary != rookie) return null;
        long max = (long)Math.Round(finance.SalaryCap * RookieMaxShareOfCap / 10_000) * 10_000;
        long market = Hardwood.Core.Season.ContractMarket.MarketSalary(p.CurrentAbility, p.Age(on), finance);
        return Math.Max(rookie, Math.Min(market, max));
    }

    private static Position PosOf(string pos) => pos switch
    {
        "PG" => Position.PG, "SG" => Position.SG, "SF" => Position.SF, "PF" => Position.PF, _ => Position.C,
    };

    /// <summary>Build the game's player for one real player: a generated body at his CA, then attributes and tendencies
    /// shaped by his numbers, re-centred so his attribute mean still matches his CA.</summary>
    public static Player Build(RealRating r, int ca, int id, Rng rng, DateOnly ageDay, League? league = null)
    {
        var pos = PosOf(r.Line.Pos);
        // H656 (run 507): the real body keeps the ability-led steal rating; ShapeDefence takes the ability out from his real rate.
        var gen = new PlayerGenerator(rng, id) { StealFollowsAbility = true, Gifts = false };
        var t = gen.Generate(pos, ca, r.Line.Age, ageDay);
        var (first, last) = Split(r.Line.Name);
        Bios.TryGetValue(r.Line.Name, out var bio);
        string nat = Nationality(r.Line.Name, bio?.Birth);
        // Real birthday and height when the roster page has them (#218); the generated build moves with the height.
        int height = bio?.HeightCm ?? t.HeightCm, grow = height - t.HeightCm;
        var p = new Player
        {
            Id = id, FirstName = first, LastName = last,
            BirthDate = bio?.Born ?? t.BirthDate, Nationality = nat, Ethnicity = Heritages.Backfill(id, nat),
            HeightCm = height, WingspanCm = t.WingspanCm + grow, WeightKg = Math.Max(70, t.WeightKg + (int)Math.Round(grow * 1.1)),
            PrimaryPosition = pos, SecondaryPosition = t.SecondaryPosition,
            CurrentAbility = t.CurrentAbility, PotentialAbility = t.CurrentAbility + (int)Math.Round((t.PotentialAbility - t.CurrentAbility) * PotentialHeadroom),
            Attributes = t.Attributes, Hidden = t.Hidden, Tendencies = t.Tendencies,
            RookieSeason = Rookies.Contains(r.Line.Name) ? RookieYear : null,
        };
        Season.DevelopmentEngine.Settle(p, p.Age(ageDay));   // H530: a veteran of 33+ is at his ceiling
        Shape(p, r);
        return p;
    }

    /// <summary>Nudge the attributes toward what his numbers show, then restore the attribute mean his CA implies.</summary>
    public static void Shape(Player p, RealRating r)
    {
        var a = p.Attributes;
        double before = AttrInfo.All.Average(x => (double)a[x]);
        var R = r.Rates;
        double min = R["Min"];
        double Shrink(double rate, double prior, double weightMin = 600) => (rate * min + prior * weightMin) / (min + weightMin);
        // League-typical rates per 36 by position (2025-26 shape): assists, offensive and defensive boards, steals, blocks.
        var (ast, orb, drb, stl, blk) = p.PrimaryPosition switch
        {
            Position.PG => (6.8, 0.8, 3.6, 1.3, 0.4),
            Position.SG => (3.8, 0.8, 3.6, 1.2, 0.4),
            Position.SF => (2.8, 1.2, 4.5, 1.1, 0.6),
            Position.PF => (2.6, 2.0, 5.8, 1.0, 0.9),
            _ => (2.6, 3.2, 7.6, 0.9, 1.5),
        };
        void Nudge(Attr x, double z, double scale = 2.0) => a[x] = (int)Math.Round(Math.Clamp(a[x] + Math.Clamp(z, -2.5, 2.5) * scale, 1, 20));
        double tpPct = Shrink(R["3P%"] * Math.Min(1, R["3PA"] / 4.0) + 0.33 * (1 - Math.Min(1, R["3PA"] / 4.0)), 0.34);
        double tpVol = R["3PA"];
        Nudge(Attr.ThreePoint, (tpPct - 0.35) / 0.035 * 0.7 + (tpVol - 5) / 3.0 * 0.5);
        Nudge(Attr.CatchAndShoot, (tpPct - 0.35) / 0.035 * 0.7 + (tpVol - 5) / 3.0 * 0.3);
        Nudge(Attr.FreeThrow, (Shrink(R["FT%"], 0.77, 300) - 0.77) / 0.07);
        double astZ = (Shrink(R["AST"], ast) - ast) / Math.Max(1.2, ast * 0.4);
        Nudge(Attr.Passing, astZ); Nudge(Attr.CourtVision, astZ); Nudge(Attr.PickAndRollHandler, astZ * 0.7);
        Nudge(Attr.OffensiveRebounding, (Shrink(R["ORB"], orb) - orb) / Math.Max(0.6, orb * 0.45));
        Nudge(Attr.DefensiveRebounding, (Shrink(R["DRB"], drb) - drb) / Math.Max(1.0, drb * 0.3));
        Nudge(Attr.Steal, (Shrink(R["STL"], stl) - stl) / 0.4);
        Nudge(Attr.Block, (Shrink(R["BLK"], blk) - blk) / Math.Max(0.35, blk * 0.5));
        double usage = Shrink(R["FGA"] + 0.44 * R["FTA"], 13);
        Nudge(Attr.ShotCreation, (usage - 14) / 3.5);
        Nudge(Attr.Composure, (usage - 14) / 5.0, 1.0);
        double twoA = Math.Max(0.1, R["FGA"] - R["3PA"]);
        double twoPct = (R["FG%"] * R["FGA"] - R["3P%"] * R["3PA"]) / twoA;
        double finish = Shrink(twoPct, 0.53);
        Nudge(Attr.Layup, (finish - 0.53) / 0.05); Nudge(Attr.CloseShot, (finish - 0.53) / 0.05);
        Nudge(Attr.MidRange, (Shrink(R["FT%"], 0.77, 300) - 0.77) / 0.08, 1.5);

        // H508: how he defends, not how good he is.
        ShapeDefence(p, before,
            stlZ: Math.Clamp((Shrink(R["STL"], stl) - stl) / 0.4, -2.5, 2.5),
            blkZ: Math.Clamp((Shrink(R["BLK"], blk) - blk) / Math.Max(0.35, blk * 0.5), -2.5, 2.5),
            usage: usage,
            dpoys: RealCareers.Honours.TryGetValue(r.Line.Name, out var h) ? h.Dpoys : 0);

        var t = p.Tendencies;
        double fga = Math.Max(0.5, R["FGA"]);
        t.ThreePointRate = Math.Clamp((int)Math.Round(R["3PA"] / fga * 100), 0, 80);
        t.PassFirst = Math.Clamp((int)Math.Round(50 + (R["AST"] - 0.25 * fga) * 6), 10, 90);
        t.CrashGlass = Math.Clamp((int)Math.Round(20 + R["ORB"] * 14), 5, 90);
        t.DriveRate = Math.Clamp((int)Math.Round(15 + R["FTA"] / fga * 60 + (1 - R["3PA"] / fga) * 15), 5, 70);
        t.IsolationRate = Math.Clamp((int)Math.Round((usage - 10) * 2.2), 0, 50);
        t.GambleSteals = Math.Clamp((int)Math.Round(15 + R["STL"] * 15), 5, 80);
        if (p.PrimaryPosition is Position.C or Position.PF)
            t.PostUpRate = Math.Clamp((int)Math.Round((1 - R["3PA"] / fga) * 30), 0, 60);

        // Back to his CA's attribute mean, spread over every attribute that isn't rated from what he does.
        void Restore(params Attr[] keep)
        {
            for (int pass = 0; pass < 3; pass++)
            {
                double shift = before - AttrInfo.All.Average(x => (double)a[x]);
                if (Math.Abs(shift) < 0.15) break;
                foreach (var x in AttrInfo.All.Except(RatedFromPlay).Except(keep)) a[x] = (int)Math.Round(Math.Clamp(a[x] + shift, 1, 20));
            }
        }
        Restore();
        // The less he has played, the more his rates are a typical man's of his position, at his own level (review: a two-way
        // guard with four NBA minutes isn't handed a starter's passing).
        double level = Math.Pow(Math.Min(1, before / PlayerGenerator.MeanAttributeFor(DefenceReferenceCa)), PriorLevelPower);
        double Own(string rate, double typical) => Shrink(R[rate], typical * level, RatePriorMinutes);
        double tried = R["FTA"] * min / 36;
        double generated = FreeThrowChance(a[Attr.FreeThrow], a[Attr.Composure]);
        ShapeFromRates(p, ast: Own("AST", ast), orb: Own("ORB", orb), drb: Own("DRB", drb), blk: Own("BLK", blk),
            ft: (R["FT%"] * tried + generated * FreeThrowPrior) / (tried + FreeThrowPrior));
        // His build and composure were part of the sum above, so the second restore leaves them alone.
        Restore(Attr.Strength, Attr.Vertical, Attr.Composure);
        ShapeShots(p, Shrink(R["FGA"] + TripWeight * R["FTA"], TypicalShots * level, RatePriorMinutes));
    }

    /// <summary>D100 (run 565): shots per 36 (free-throw trips counted) of a typical man at CA <see cref="DefenceReferenceCa"/>; the shot weight the
    /// engine should give him in the role that suits him, so real players' habits average about 100 beside made-up ones; and how fast the weight rises with real
    /// shots. Over 1, because five men share the shots and the engine caps the busiest: at 1.0 a real 22 took 18.5 and a 7 took 8.5; at 1.6 they take
    /// 20.6 and 7.1 (seeds 31, 77 and 2026).</summary>
    public const double TypicalShots = 15, TypicalShotWeight = 104, ShotCurve = 1.6;
    /// <summary>D100: a trip to the line in shots, the usual box-score weight.</summary>
    public const double TripWeight = 0.44;

    /// <summary>
    /// D100 (run 565, H822; Danny, Dec 27: "if a role player is getting starter minutes, does that usually indicate in the real world more
    /// shots?"): more minutes bring more shots in proportion, not a scorer's share. The engine shares the shots by ratings and role, which
    /// follow how good a man is (r 0.71 with real shots per 36), so Luke Kornet, 7 real shots per 36, took 11. What the ratings
    /// miss goes into his habit. His averages aren't copied: minutes, team-mates, role and tactics still decide his line.
    /// </summary>
    private static void ShapeShots(Player p, double shots)
    {
        double weight = TypicalShotWeight * Math.Pow(shots / TypicalShots, ShotCurve);
        double byRatings = Engine.GameSimulator.ShotWeightOf(Engine.EngineConfig.Default, Roles.Best(p), p, transition: false, star: 1);
        p.Tendencies.ShotHabit = (int)Math.Round(Math.Clamp(Tendencies.NormalShotHabit * weight / byRatings, 35, 250));
    }

    /// <summary>Run 551: minutes of a typical man of his position mixed into his assist, rebound and block rates, and free
    /// throws at his generated rating (already nudged by his percentage) mixed into his percentage. Lighter than the 600 minutes the other ratings use: a season is enough.</summary>
    public const double RatePriorMinutes = 250, FreeThrowPrior = 50;
    /// <summary>Run 551: how fast that typical man's rates fall with ability below CA <see cref="DefenceReferenceCa"/>.</summary>
    public const double PriorLevelPower = 1.25;
    /// <summary>Run 551: assists per 36 that earn a 20 for passing, and the curve below it. The engine shares assists by the
    /// 2.2th power of the rating, times how pass-first he is and his role; 0.45 would undo the power alone. Fitted a little steeper on
    /// seeds 31, 77 and 2026, because the leaders came out short (role and teammates take some of every passer's assists).</summary>
    public const double AssistsForTwenty = 9.5, PassingCurve = 0.55;
    /// <summary>Run 551: blocks per 36 that earn a 20, and the curve below it (the engine picks the blocker by the rating
    /// to the power <c>EngineConfig.BlockRatingPower</c>; run 561 dropped the position and height it was multiplied by).</summary>
    public const double BlocksForTwenty = 3.5, BlockCurve = 0.55;
    /// <summary>Run 551: the scale of the two rebounding ratings, set so the leaders land near their real averages and the
    /// team totals stay where they were (seeds 31, 77, 2026).</summary>
    public const double OffensiveGlass = 10.9, DefensiveGlass = 4.75;

    /// <summary>
    /// Run 551 (H729, H730, H743, H755, H825; Danny, Dec 25: "it should be based on player abilities"): passing, court vision,
    /// the two rebounding ratings, blocks and free throws, each set from his own real rates, on a curve
    /// fitted to how the engine uses it. Before, they were the generator's (position times overall ability) nudged by up to five points, so every good
    /// centre was a 19 or 20 on the glass and at the rim: Jokić blocked like Gobert, and backup centres led the league in
    /// rebounds. His real averages are never copied: his minutes, his role and his teammates still decide his line.
    /// </summary>
    private static void ShapeFromRates(Player p, double ast, double orb, double drb, double blk, double ft)
    {
        var a = p.Attributes;
        void Set(Attr x, double v) => a[x] = (int)Math.Round(Math.Clamp(v, 1, 20));

        // The engine weighs passing 0.6 and vision 0.4: the generated lean between the two stays, their mix is his real rate's.
        double playmaking = 20 * Math.Pow(ast / AssistsForTwenty, PassingCurve);
        double lean = Math.Clamp((a[Attr.Passing] - a[Attr.CourtVision]) / 2.0, -1, 1);
        Set(Attr.Passing, playmaking + 0.8 * lean);
        Set(Attr.CourtVision, playmaking - 1.2 * lean);

        // Rebounds go by the 1.5th power of the rating plus height and spring (or strength), and on the offensive glass by how
        // often he crashes. Those are his already, so the rating is what is left to explain his rate. The defensive curve is a
        // little steeper than the exact inverse (0.67), or the best rebounders came out a board short of their real averages.
        Set(Attr.OffensiveRebounding, OffensiveGlass * Math.Pow(orb / (0.5 + p.Tendencies.CrashGlass / 100.0), 1 / 1.5)
                                      - (p.HeightCm - 195) * 0.1 - a[Attr.Vertical] * 0.3);
        Set(Attr.DefensiveRebounding, DefensiveGlass * Math.Pow(drb, 0.7) - (p.HeightCm - 195) * 0.12 - a[Attr.Strength] * 0.2);

        Set(Attr.Block, 20 * Math.Pow(blk / BlocksForTwenty, BlockCurve));

        // The engine's free throw, turned round.
        ft = Math.Clamp(ft, 0.3, 0.97);
        var cfg = Engine.EngineConfig.Default;
        Set(Attr.FreeThrow, 11 + (Math.Log(ft / (1 - ft)) - cfg.FtBaseLogit - (a[Attr.Composure] - 11) * 0.02) / cfg.FtSkillBeta);
    }

    /// <summary>What the engine gives this rating at the line (GameSimulator's free throw, rested).</summary>
    private static double FreeThrowChance(int rating, int composure)
    {
        var cfg = Engine.EngineConfig.Default;
        return 1 / (1 + Math.Exp(-(cfg.FtBaseLogit + cfg.FtSkillBeta * (rating - 11) + (composure - 11) * 0.02)));
    }

    /// <summary>H508: the three ratings a real player is judged on as a defender. The generator deals them by overall
    /// ability, so a real star guarded the rim like Gobert and the perimeter like nobody else.</summary>
    public static readonly Attr[] DefenceRatings = { Attr.PerimeterDefense, Attr.InteriorDefense, Attr.HelpDefense };
    /// <summary>H609 (run 465): the ratings <see cref="Shape"/>'s attribute-mean restore leaves alone: the three defence
    /// ratings and the steal rating, and since run 551 the six in <see cref="ShapeFromRates"/>: all rated from what he does.</summary>
    public static readonly Attr[] RatedFromPlay = DefenceRatings.Concat(new[]
    {
        Attr.Steal, Attr.Passing, Attr.CourtVision, Attr.OffensiveRebounding, Attr.DefensiveRebounding, Attr.Block, Attr.FreeThrow,
    }).ToArray();
    /// <summary>H609 (run 465): share of the ability gap above CA 130's mean taken out of the steal rating (the defence
    /// ratings take <see cref="DefenceAbilityPull"/>). Before, star scorers sat at 17-20 and averaged 2.0+ steals.</summary>
    public const double StealAbilityPull = 1.0;

    /// <summary>H508: share of the gap above the reference player's attribute mean that the generator put into his defence
    /// and that is taken back out.</summary>
    public const double DefenceAbilityPull = 0.6;
    /// <summary>H508 (review): below the reference only this share is given back, so the 13th man doesn't out-defend
    /// a generated player of his ability.</summary>
    public const double DefenceAbilityLift = 0.2;
    /// <summary>H508 (review): a light load earns at most this many units (a bench man's few shots aren't a defensive skill).</summary>
    public const double LoadFloor = -1.0;
    /// <summary>H508: the player the pull leans toward (attribute mean of CA 130), set with <see cref="LoadCentre"/> and
    /// <see cref="DefenceAbilityLift"/> so the rotations' average defence stays where it was (top nine a club, per/int/help
    /// 12.75/12.45/12.74 before, 12.71/12.34/12.75 after, seed 2026): the league defends as well as before, the stoppers
    /// better and the stars worse; men under CA 90 gain about one point (9.7/9.0/9.4 → 10.9/10.0/10.3).</summary>
    public const int DefenceReferenceCa = 130;
    /// <summary>H508: the offensive load (shots plus 0.44 free throws per 36) that costs nothing: a typical rotation player's.</summary>
    public const double LoadCentre = 14.5;
    /// <summary>H508: per unit of offensive load (shots and free throws per 36 above <see cref="LoadCentre"/>, per 5), what each rating loses:
    /// a man who carries the offence spends less on defence, as box plus-minus finds.</summary>
    public const double LoadPerimeter = 1.5, LoadInterior = 0.6, LoadHelp = 0.6;
    /// <summary>H508: each Defensive Player of the Year award (at most two counted) adds this to his help and his main job.</summary>
    public const double DpoyBonus = 1.5;

    /// <summary>H508: re-rate perimeter, interior and help defence from steals, blocks, offensive load and defensive
    /// honours, with most of the generator's tie to overall ability taken out. Called from <see cref="Shape"/> before the
    /// attribute mean is restored (the restore leaves these three alone).</summary>
    public static void ShapeDefence(Player p, double abilityMean, double stlZ, double blkZ, double usage, int dpoys)
    {
        var a = p.Attributes;
        double refMean = PlayerGenerator.MeanAttributeFor(DefenceReferenceCa);
        double load = Math.Clamp((usage - LoadCentre) / 5.0, LoadFloor, 3.0);
        double honours = Math.Min(2, dpoys) * DpoyBonus;
        bool big = p.PrimaryPosition is Position.PF or Position.C;
        void Set(Attr x, double evidence, double pull = DefenceAbilityPull)
        {
            double g = a[x];
            // The generator's value is his ability's mean times the position's shape: take most of the ability part out.
            double shape = g / Math.Max(1, abilityMean);
            double gap = abilityMean - refMean;
            double v = g - (gap > 0 ? pull : DefenceAbilityLift) * gap * shape + evidence;
            a[x] = (int)Math.Round(Math.Clamp(v, 1, 20));
        }
        // H609 (run 465): the steal rating already carries his real steal rate (Shape's nudge); take the ability tie out of it
        // too, so a star scorer's hands are rated by his steals, not his overall ability.
        // (Review Low: the pull scales with the nudged value, so a high-ability specialist gives back a little more than a
        // scorer of his ability; his real rate still puts him well ahead.)
        Set(Attr.Steal, 0, StealAbilityPull);
        Set(Attr.PerimeterDefense, 0.6 * stlZ - LoadPerimeter * load + (big ? 0 : honours));
        Set(Attr.InteriorDefense, 1.0 * blkZ - LoadInterior * load + (big ? honours : 0));
        Set(Attr.HelpDefense, 0.4 * stlZ + 0.6 * blkZ - LoadHelp * load + honours);
    }

    private static (string First, string Last) Split(string name)
    {
        int i = name.IndexOf(' ');
        return i < 0 ? (name, "") : (name[..i], name[(i + 1)..]);
    }

    /// <summary>His nationality (#218): his national team for well-known internationals; otherwise his country of birth
    /// from the roster page; USA when neither is known.</summary>
    public static string Nationality(string name, string? birthCountry = null) =>
        Intl.TryGetValue(name, out var n) ? n
        : birthCountry != null && Countries.TryGetValue(birthCountry, out var c) ? c
        : "USA";

    /// <summary>Basketball-Reference's birth-country codes, as the game names the countries.</summary>
    private static readonly Dictionary<string, string> Countries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["US"] = "USA", ["FR"] = "France", ["CA"] = "Canada", ["AU"] = "Australia", ["ES"] = "Spain", ["NG"] = "Nigeria",
        ["DE"] = "Germany", ["GB"] = "Great Britain", ["RS"] = "Serbia", ["CH"] = "Switzerland", ["BA"] = "Bosnia and Herzegovina",
        ["BE"] = "Belgium", ["BS"] = "Bahamas", ["SN"] = "Senegal", ["DO"] = "Dominican Republic", ["IL"] = "Israel",
        ["SS"] = "South Sudan", ["RU"] = "Russia", ["CM"] = "Cameroon", ["CD"] = "Congo DR", ["NL"] = "Netherlands",
        ["IT"] = "Italy", ["TR"] = "Turkey", ["ZA"] = "South Africa", ["GR"] = "Greece", ["GE"] = "Georgia", ["BR"] = "Brazil",
        ["EE"] = "Estonia", ["AT"] = "Austria", ["MX"] = "Mexico", ["LT"] = "Lithuania", ["LV"] = "Latvia", ["FI"] = "Finland",
        ["SI"] = "Slovenia", ["HR"] = "Croatia", ["GN"] = "Guinea", ["PT"] = "Portugal", ["JM"] = "Jamaica", ["NI"] = "Nicaragua",
        ["SE"] = "Sweden", ["JP"] = "Japan", ["NZ"] = "New Zealand", ["UA"] = "Ukraine", ["CZ"] = "Czechia", ["CN"] = "China",
        ["PR"] = "Puerto Rico",
    };

    private static readonly Dictionary<string, string> Intl = new()
    {
        ["Luka Dončić"] = "Slovenia", ["Shai Gilgeous-Alexander"] = "Canada", ["Victor Wembanyama"] = "France",
        ["Giannis Antetokounmpo"] = "Greece", ["Nikola Jokić"] = "Serbia", ["Deni Avdija"] = "Israel",
        ["Pascal Siakam"] = "Cameroon", ["Franz Wagner"] = "Germany", ["Nickeil Alexander-Walker"] = "Canada",
        ["RJ Barrett"] = "Canada", ["Alperen Şengün"] = "Turkey", ["Jamal Murray"] = "Canada",
        ["Lauri Markkanen"] = "Finland", ["Andrew Nembhard"] = "Canada", ["Dyson Daniels"] = "Australia",
        ["Karlo Matković"] = "Croatia", ["Moussa Diabaté"] = "France", ["Domantas Sabonis"] = "Lithuania",
        ["Jakob Poeltl"] = "Austria", ["Rudy Gobert"] = "France", ["Egor Dëmin"] = "Russia",
        ["Mario Hezonja"] = "Croatia", ["Ivica Zubac"] = "Croatia", ["Josh Giddey"] = "Australia",
        ["Dennis Schröder"] = "Germany", ["Nikola Vučević"] = "Montenegro", ["Bogdan Bogdanović"] = "Serbia",
        ["Al Horford"] = "Dominican Republic", ["Moritz Wagner"] = "Germany", ["Sandro Mamukelashvili"] = "Georgia",
        ["Zaccharie Risacher"] = "France", ["Alex Sarr"] = "France", ["Bilal Coulibaly"] = "France",
        ["Tidjane Salaün"] = "France", ["Nolan Traoré"] = "France", ["Noa Essengue"] = "France",
        ["Joan Beringer"] = "France", ["Ousmane Dieng"] = "France", ["Pacôme Dadiet"] = "France",
        ["Mohamed Diawara"] = "France", ["Rayan Rupert"] = "France", ["Sidy Cissoko"] = "France",
        ["Yves Missi"] = "Cameroon", ["Khaman Maluach"] = "South Sudan", ["Kasparas Jakučionis"] = "Lithuania",
        ["Yang Hansen"] = "China", ["Hugo González"] = "Spain", ["Sergio de Larrea"] = "Spain",
        ["Simone Fontecchio"] = "Italy", ["Goga Bitadze"] = "Georgia", ["Vít Krejčí"] = "Czechia",
        ["Tristan Enaruna"] = "Netherlands", ["Svi Mykhailiuk"] = "Ukraine", ["Dillon Brooks"] = "Canada",
        ["Luguentz Dort"] = "Canada", ["Trey Lyles"] = "Canada", ["Bennedict Mathurin"] = "Canada",
        ["Andrew Wiggins"] = "Canada", ["Zach Edey"] = "Canada", ["Precious Achiuwa"] = "Nigeria",
        ["Jock Landale"] = "Australia", ["Josh Green"] = "Australia", ["Duop Reath"] = "Australia",
        ["Tyrese Proctor"] = "Australia", ["Rocco Zikarsky"] = "Australia", ["Neemias Queta"] = "Portugal",
        ["Gui Santos"] = "Brazil", ["Steven Adams"] = "New Zealand", ["Nikola Jović"] = "Serbia",
        ["Santi Aldama"] = "Spain", ["Bogoljub Markovic"] = "Serbia", ["Ben Saraf"] = "Israel",
        ["Karim López"] = "Mexico", ["Toumani Camara"] = "Belgium", ["Olivier-Maxence Prosper"] = "Canada",
        ["Leonard Miller"] = "Canada", ["Ryan Nembhard"] = "Canada", ["Pelle Larsson"] = "Sweden",
        ["Ajay Mitchell"] = "Belgium", ["Quinten Post"] = "Netherlands", ["Charles Bassey"] = "Nigeria",
        ["Malevy Leons"] = "Netherlands", ["Aday Mara"] = "Spain", ["Hannes Steinbach"] = "Germany",
        ["Kevin Durant"] = "USA",
        // Born abroad, but they play for the USA; born in the USA, but they play for another country.
        ["Kyrie Irving"] = "USA", ["Joel Embiid"] = "USA", ["Isaiah Hartenstein"] = "Germany", ["OG Anunoby"] = "Great Britain",
        ["Karl-Anthony Towns"] = "Dominican Republic",
    };

    /// <summary>One real player's roster-page and contract facts (Data/nba_rosters.json).</summary>
    public sealed record Bio(string Team, int? HeightCm, DateOnly? Born, string? Birth, long? Salary, int? Years);

    private static readonly Lazy<(Dictionary<string, Bio> Bios, Dictionary<string, string> Coaches, string Checked, string Source, long Cap)> _rosters = new(LoadRosters);
    /// <summary>Real birthdays, heights, birth countries and contracts, by player name (R2 part 2a).</summary>
    public static IReadOnlyDictionary<string, Bio> Bios => _rosters.Value.Bios;
    public static IReadOnlyDictionary<string, string> CoachesByTeam => _rosters.Value.Coaches;
    public static string RostersChecked => _rosters.Value.Checked;
    public static string RostersSource => _rosters.Value.Source;
    /// <summary>The real 2026-27 salary cap, from the source.</summary>
    public static long RealCap => _rosters.Value.Cap;

    /// <summary>"6-11" → 211 cm.</summary>
    public static int? HeightCm(string? ht)
    {
        if (string.IsNullOrEmpty(ht)) return null;
        var parts = ht.Split('-');
        return parts.Length == 2 && int.TryParse(parts[0], out int ft) && int.TryParse(parts[1], out int inch)
            ? (int)Math.Round((ft * 12 + inch) * 2.54) : null;
    }

    private static (Dictionary<string, Bio>, Dictionary<string, string>, string, string, long) LoadRosters()
    {
        var asm = typeof(RealPlayers).Assembly;
        string name = asm.GetManifestResourceNames().Single(n => n.EndsWith("nba_rosters.json", StringComparison.Ordinal));
        using var stream = asm.GetManifestResourceStream(name)!;
        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;
        string? Str(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        long? Num(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : null;
        var bios = new Dictionary<string, Bio>();
        foreach (var p in root.GetProperty("players").EnumerateObject())
        {
            var e = p.Value;
            DateOnly? born = DateOnly.TryParseExact(Str(e, "born") ?? "", "yyyy-MM-dd", out var d) ? d : null;
            bios[p.Name] = new Bio(Str(e, "team") ?? "", HeightCm(Str(e, "ht")), born, Str(e, "birth"), Num(e, "salary"), (int?)Num(e, "years"));
        }
        var coaches = root.GetProperty("coaches").EnumerateObject().ToDictionary(c => c.Name, c => c.Value.GetString() ?? "");
        return (bios, coaches, Str(root, "checked") ?? "", Str(root, "source") ?? "", Num(root, "salaryCap") ?? 0);
    }

    private sealed record Pack(List<RealPlayerLine> Players, List<RealRecordLine> Last, List<RealRecordLine> This, string Checked, string Source, HashSet<string> Rookies);

    private static Pack Load()
    {
        var asm = typeof(RealPlayers).Assembly;
        string name = asm.GetManifestResourceNames().Single(n => n.EndsWith("nba_players.json", StringComparison.Ordinal));
        using var stream = asm.GetManifestResourceStream(name)!;
        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;
        double?[] Row(JsonElement e) => e.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.Null ? (double?)null : v.GetDouble()).ToArray();
        var players = root.GetProperty("players").EnumerateArray().Select(e => new RealPlayerLine(
            e.GetProperty("name").GetString()!, e.GetProperty("age").GetInt32(), e.GetProperty("team").GetString()!, e.GetProperty("pos").GetString()!,
            e.GetProperty("cur").ValueKind == JsonValueKind.Null ? null : Row(e.GetProperty("cur")),
            e.GetProperty("prev").ValueKind == JsonValueKind.Null ? null : Row(e.GetProperty("prev")),
            e.TryGetProperty("prevTeam", out var pt) && pt.ValueKind == JsonValueKind.String ? pt.GetString() : null,
            e.TryGetProperty("notYet", out var ny) && ny.ValueKind == JsonValueKind.True)).ToList();
        List<RealRecordLine> Rec(string k) => root.GetProperty(k).GetProperty("records").EnumerateArray()
            .Select(e => new RealRecordLine(e.GetProperty("team").GetString()!, e.GetProperty("w").GetInt32(), e.GetProperty("l").GetInt32())).ToList();
        return new Pack(players, Rec("lastSeason"), Rec("thisSeason"), root.GetProperty("checked").GetString() ?? "", root.GetProperty("source").GetString() ?? "",
            root.GetProperty("rookies").GetProperty("names").EnumerateArray().Select(e => e.GetString()!).ToHashSet());
    }
}
