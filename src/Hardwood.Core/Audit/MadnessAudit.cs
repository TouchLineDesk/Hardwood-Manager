using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;

namespace Hardwood.Core.Audit;

/// <summary>
/// The college game measured season by season (C4 step 0, review #7): how often March Madness favourites win, how
/// the titles are shared by seed, how far the best programs stand above the bubble, and how much college games score.
/// Fed by <see cref="BalanceAudit"/> (one tournament a season) and by <see cref="MadnessAudit.Run"/> (the college world
/// alone, hundreds of tournaments).
/// </summary>
public sealed class MadnessTally
{
    /// <summary>Games and wins for the better seed, by the two seed lines (better first). First Four games are left out.</summary>
    public Dictionary<(int Hi, int Lo), (int Games, int HiWins)> Matchups { get; } = new();
    /// <summary>Titles by the champion's seed line (index 1-16).</summary>
    public int[] TitlesBySeed { get; } = new int[17];
    public int Tournaments { get; private set; }
    public List<double> OneSeedTitleShare { get; } = new();
    public List<double> OneVsSixteen { get; } = new();
    public List<double> TwoVsFifteen { get; } = new();
    public List<double> FiveVsTwelve { get; } = new();
    public List<double> Upsets { get; } = new();
    /// <summary>Average strength (weighted top-eight ability) of the 1-seeds and of the 16-seeds.</summary>
    public List<double> OneSeedStrength { get; } = new();
    public List<double> SixteenSeedStrength { get; } = new();
    public List<double> FiveSeedStrength { get; } = new();
    public List<double> TwelveSeedStrength { get; } = new();
    /// <summary>The ten most prestigious programs' average strength, and the 60th-68th by strength (the bubble).</summary>
    public List<double> TopTenPrestigeStrength { get; } = new();
    public List<double> BubbleStrength { get; } = new();
    public List<double> FiveStarsAtTopTwenty { get; } = new();
    public List<double> BlueChipsTopTen { get; } = new();
    public List<double> ProgramsAt99 { get; } = new();
    /// <summary>K64/H417 (run 418): the elite tier season by season: programs at prestige 85+, how many of the first season's
    /// ten most prestigious programs are still in the top ten, and how many programs that began below 75 are now in the top 20.</summary>
    public List<double> ProgramsAt85 { get; } = new();
    public List<double> FirstTopTenKept { get; } = new();
    public List<double> TopTwentyFromBelow75 { get; } = new();
    /// <summary>K64 part 2 (run 419): the strength of each seed line (index 1-16) summed over tournaments, the 12-seeds that
    /// came in on an automatic bid, and the strongest program left out of the field.</summary>
    public double[] LineStrength { get; } = new double[17];
    public int[] LineCount { get; } = new int[17];
    public List<double> TwelveAutoShare { get; } = new();
    public List<double> BestLeftOut { get; } = new();
    /// <summary>Each seed line's strength rank among all programs (1 = the strongest), summed like <see cref="LineStrength"/>.</summary>
    public double[] LineRank { get; } = new double[17];
    /// <summary>One-bid conferences: 1 when the conference's strongest program won its tournament, else 0.</summary>
    public List<double> OneBidBestWon { get; } = new();
    /// <summary>The champions' programs, one a tournament (how many different programs win titles).</summary>
    public List<int> Champions { get; } = new();
    /// <summary>The last season read: prestige of the 1st, 5th, 10th, 20th, 30th and 40th programs.</summary>
    public double[] LastLadder { get; private set; } = Array.Empty<double>();
    private Dictionary<int, double>? _firstPrestige;
    private HashSet<int>? _firstTopTen;
    /// <summary>Points a side: quick results (everyone else's season) and the full engine (March Madness).</summary>
    public List<double> QuickPoints { get; } = new();
    public List<double> EnginePoints { get; } = new();
    /// <summary>The best overall record of the season (win share, March Madness included).</summary>
    public List<double> BestRecord { get; } = new();

    public double Rate(int hi, int lo) => Matchups.TryGetValue((hi, lo), out var m) && m.Games > 0 ? m.HiWins / (double)m.Games : double.NaN;

    /// <summary>Read a finished college season (call after its champion is crowned, before the summer).</summary>
    public void Add(CollegeWorld cw)
    {
        var s = cw.Season;
        if (s.ChampionId is not { } champ || s.Seeds.Count == 0) return;
        Tournaments++;
        int champSeed = s.Seeds.GetValueOrDefault(champ, 16);
        TitlesBySeed[champSeed]++;
        OneSeedTitleShare.Add(champSeed == 1 ? 1 : 0);
        int games = 0, upsets = 0;
        var round1 = new Dictionary<(int, int), (int g, int w)>();
        foreach (var g in s.Games.Where(g => g.Event == CollegeWorld.Madness && g.Played && g.Round >= 1))
        {
            int sh = s.Seeds.GetValueOrDefault(g.HomeId, 16), sa = s.Seeds.GetValueOrDefault(g.AwayId, 16);
            int hiId = sh <= sa ? g.HomeId : g.AwayId, hi = Math.Min(sh, sa), lo = Math.Max(sh, sa);
            bool hiWon = g.WinnerId == hiId;
            if (hi != lo)
            {
                var m = Matchups.GetValueOrDefault((hi, lo));
                Matchups[(hi, lo)] = (m.Games + 1, m.HiWins + (hiWon ? 1 : 0));
                if (g.Round == 1) { var r = round1.GetValueOrDefault((hi, lo)); round1[(hi, lo)] = (r.g + 1, r.w + (hiWon ? 1 : 0)); }
            }
            games++;
            if (!hiWon && lo - hi >= 4) upsets++;
        }
        double R(int a, int b) => round1.TryGetValue((a, b), out var x) && x.g > 0 ? x.w / (double)x.g : double.NaN;
        if (!double.IsNaN(R(1, 16))) OneVsSixteen.Add(R(1, 16));
        if (!double.IsNaN(R(2, 15))) TwoVsFifteen.Add(R(2, 15));
        if (!double.IsNaN(R(5, 12))) FiveVsTwelve.Add(R(5, 12));
        Upsets.Add(games == 0 ? 0 : upsets / (double)games);

        double Str(int id) => QuickSim.Strength(cw.Program(id)!);
        OneSeedStrength.Add(s.Seeds.Where(kv => kv.Value == 1).Average(kv => Str(kv.Key)));
        SixteenSeedStrength.Add(s.Seeds.Where(kv => kv.Value == 16).Average(kv => Str(kv.Key)));
        FiveSeedStrength.Add(s.Seeds.Where(kv => kv.Value == 5).Average(kv => Str(kv.Key)));
        TwelveSeedStrength.Add(s.Seeds.Where(kv => kv.Value == 12).Average(kv => Str(kv.Key)));
        foreach (var (id, line) in s.Seeds) { LineStrength[line] += Str(id); LineCount[line]++; }
        var autos = s.ConferenceChampions.Values.ToHashSet();
        TwelveAutoShare.Add(s.Seeds.Where(kv => kv.Value == 12).Average(kv => autos.Contains(kv.Key) ? 1.0 : 0.0));
        var rankOf = cw.Programs.OrderByDescending(t => QuickSim.Strength(t)).Select((t, i) => (t.Id, i)).ToDictionary(x => x.Id, x => x.i + 1);
        foreach (var (id, line) in s.Seeds) LineRank[line] += rankOf[id];
        // One-bid conferences: did the conference's strongest program win the tournament (and the bid)?
        foreach (var (conf, ch) in s.ConferenceChampions)
        {
            var members = cw.Programs.Where(t => cw.ConferenceOf[t.Id] == conf).ToList();
            if (members.Count(t => s.Seeds.ContainsKey(t.Id)) != 1) continue;
            OneBidBestWon.Add(members.MaxBy(t => QuickSim.Strength(t))!.Id == ch ? 1 : 0);
        }
        BestLeftOut.Add(cw.Programs.Where(t => !s.Seeds.ContainsKey(t.Id)).Max(t => QuickSim.Strength(t)));
        TopTenPrestigeStrength.Add(cw.Programs.OrderByDescending(t => cw.Prestige[t.Id]).Take(10).Average(t => QuickSim.Strength(t)));
        BubbleStrength.Add(cw.Programs.Select(t => QuickSim.Strength(t)).OrderByDescending(x => x).Skip(59).Take(9).Average());
        BestRecord.Add(cw.Programs.Select(t => cw.Record(t.Id)).Where(x => x.wins + x.losses > 0).Max(x => x.wins / (double)(x.wins + x.losses)));
        ProgramsAt99.Add(cw.Programs.Count(t => cw.Prestige[t.Id] >= 98.5));
        _firstPrestige ??= cw.Programs.ToDictionary(t => t.Id, t => cw.Prestige[t.Id]);
        _firstTopTen ??= cw.Programs.OrderByDescending(t => cw.Prestige[t.Id]).Take(10).Select(t => t.Id).ToHashSet();
        ProgramsAt85.Add(cw.Programs.Count(t => cw.Prestige[t.Id] >= 85));
        FirstTopTenKept.Add(cw.Programs.OrderByDescending(t => cw.Prestige[t.Id]).Take(10).Count(t => _firstTopTen.Contains(t.Id)));
        TopTwentyFromBelow75.Add(cw.Programs.OrderByDescending(t => cw.Prestige[t.Id]).Take(20).Count(t => _firstPrestige.GetValueOrDefault(t.Id, 99) < 75));
        Champions.Add(champ);
        var ladder = cw.Programs.Select(t => cw.Prestige[t.Id]).OrderByDescending(x => x).ToList();
        LastLadder = new[] { 1, 5, 10, 20, 30, 40 }.Select(i => ladder[Math.Min(i, ladder.Count) - 1]).ToArray();
        if (cw.Recruiting)
        {
            var top20 = cw.Programs.OrderByDescending(t => cw.Prestige[t.Id]).Take(20).Select(t => t.Id).ToHashSet();
            var fives = cw.Recruits.Values.Where(r => r.ClassOf == s.Year + 1 && r.Stars >= 5 && r.CommittedTo != null).ToList();
            if (fives.Count > 0) FiveStarsAtTopTwenty.Add(fives.Count(r => top20.Contains(r.CommittedTo!.Value)) / (double)fives.Count);
            // CS7 part 2 (run 171): how many blue-chips the ten most prestigious programs carry (H173's stacking).
            BlueChipsTopTen.Add(cw.Programs.OrderByDescending(t => cw.Prestige[t.Id]).Take(10).Average(t => t.Roster.Count(cw.IsElite)));
        }

        var quick = s.Games.Where(g => g.Played && g.Event != CollegeWorld.Madness && g.HomeId != cw.ManagedProgramId && g.AwayId != cw.ManagedProgramId).ToList();
        var engine = s.Games.Where(g => g.Played && g.Event == CollegeWorld.Madness).ToList();
        if (quick.Count > 0) QuickPoints.Add(quick.Average(g => (g.HomePts!.Value + g.AwayPts!.Value) / 2.0));
        if (engine.Count > 0) EnginePoints.Add(engine.Average(g => (g.HomePts!.Value + g.AwayPts!.Value) / 2.0));
    }

    /// <summary>The college rows of an audit report. Seed rates are gated more loosely on short runs (four games a season).</summary>
    public void AddMetrics(List<AuditMetric> m, int seasons)
    {
        bool longRun = seasons >= 50;
        const string g = "College";
        m.Add(new(g, "March Madness: 1-seeds beat 16-seeds", "0.000", OneVsSixteen, longRun ? 0.93 : 0.85, 1.0, "NCAA 1985-2024: 99%; target 95% (#182) less sampling"));
        m.Add(new(g, "March Madness: 2-seeds beat 15-seeds", "0.000", TwoVsFifteen, longRun ? 0.86 : 0.75, 1.0, "NCAA: 93%"));
        m.Add(new(g, "March Madness: 5-seeds beat 12-seeds", "0.000", FiveVsTwelve, longRun ? 0.56 : 0.40, longRun ? 0.74 : 0.90, "NCAA: 64%"));
        m.Add(new(g, "March Madness: titles won by a 1-seed", "0.00", OneSeedTitleShare, longRun ? 0.42 : 0.20, longRun ? 0.68 : 0.90, "NCAA 1985-2024: about 60%"));
        m.Add(new(g, "March Madness: titles won by a 16-seed", "0", new() { TitlesBySeed[16] }, 0, 0, "never"));
        m.Add(new(g, "March Madness: upsets (4+ seed lines) per game", "0.000", Upsets, null, null, "NCAA ~20-25% of games"));
        m.Add(new(g, "Strength: 1-seeds", "0.0", OneSeedStrength, null, null, ""));
        m.Add(new(g, "Strength: 16-seeds", "0.0", SixteenSeedStrength, null, null, ""));
        m.Add(new(g, "Strength: 5-seeds", "0.0", FiveSeedStrength, null, null, ""));
        m.Add(new(g, "Strength: 12-seeds", "0.0", TwelveSeedStrength, null, null, ""));
        if (TwelveAutoShare.Count > 0)
        {
            m.Add(new(g, "12-seeds that won their conference's automatic bid", "0.00", TwelveAutoShare, null, null, "NCAA: most 12-seeds are one-bid champions"));
            m.Add(new(g, "One-bid conferences won by their strongest program", "0.00", OneBidBestWon, null, null, ""));
            m.Add(new(g, "Strength: best program left out of the field", "0.0", BestLeftOut, null, null, ""));
        }
        m.Add(new(g, "Strength: ten most prestigious programs", "0.0", TopTenPrestigeStrength, null, null, "review #7: 80-84 from year 5"));
        m.Add(new(g, "Strength: 60th-68th best programs", "0.0", BubbleStrength, null, null, ""));
        if (FiveStarsAtTopTwenty.Count > 0)
            m.Add(new(g, "Five-stars signing with a top-20 prestige program", "0.00", FiveStarsAtTopTwenty, null, null, "real: most 5-stars go to blue bloods"));
        if (BlueChipsTopTen.Count > 0)
            m.Add(new(g, "Blue-chips (path 115+) on a top-10 prestige roster", "0.0", BlueChipsTopTen, null, null, "run 171: H173's stacking"));
        m.Add(new(g, "Best record (win share)", "0.000", BestRecord, null, null, "NCAA: usually 30-3 to 34-1 (.91-.97)"));
        m.Add(new(g, "Programs at prestige 99", "0.0", ProgramsAt99, null, null, "review #7: eight after 8 seasons"));
        if (ProgramsAt85.Count > 0)
        {
            m.Add(new(g, "Programs at prestige 85+", "0.0", ProgramsAt85, null, null, "run 416: 7-10 at the start, 24-26 after ten seasons"));
            m.Add(new(g, "First season's top-10 prestige programs still top 10", "0.0", FirstTopTenKept, null, null, "blue bloods stay blue bloods"));
            m.Add(new(g, "Programs that began below 75 now in the top 20", "0.0", TopTwentyFromBelow75, null, null, "a program that builds well can climb"));
        }
        m.Add(new(g, "Points per team per game (quick results)", "0.0", QuickPoints, 66, 78, "NCAA D-I ~70-74"));
        m.Add(new(g, "Points per team per game (full engine, March Madness)", "0.0", EnginePoints, 66, 78, "NCAA tournament ~68-74"));
    }
}

/// <summary>The college world on its own, season after season: March Madness numbers over many tournaments.</summary>
public static class MadnessAudit
{
    public static (MadnessTally Tally, TimeSpan Elapsed) Run(ulong seed, int tournaments, Action<string>? progress = null)
    {
        var (tally, elapsed, _) = RunWorld(seed, tournaments, progress);
        return (tally, elapsed);
    }

    /// <summary><see cref="Run"/>, with the college world as it stands after the last summer.</summary>
    public static (MadnessTally Tally, TimeSpan Elapsed, CollegeWorld World) RunWorld(ulong seed, int tournaments, Action<string>? progress = null)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var rng = new Rng(seed);
        var start = new DateOnly(2026, 10, 1);
        int nextId = 2_000_000;
        var gen = new PlayerGenerator(new Rng(seed ^ 0x51), nextId);
        var cw = CollegeWorld.Generate(gen, rng, start, real: true); // the real Division I only (D61 B, #478)
        var sim = new GameSimulator();
        var tally = new MadnessTally();
        int year = 2026;
        for (int t = 0; t < tournaments; t++, year++)
        {
            cw.PlayThrough(new DateOnly(year + 1, 4, 30), sim, rng);
            tally.Add(cw);
            if ((t + 1) % 10 == 0) progress?.Invoke($"{t + 1} tournaments: 1v16 {tally.Rate(1, 16):P0}, 1-seed titles {tally.TitlesBySeed[1]}/{tally.Tournaments}");
            cw.PlayThrough(new DateOnly(year + 1, 6, 30), sim, rng);
            var pool = new List<Player>();
            gen = new PlayerGenerator(new Rng(rng.NextULong()), gen.NextId);
            cw.Summer(new DateOnly(year + 1, 7, 1), pool, gen, new DevelopmentEngine(rng), rng);
            cw.News.Clear();
            cw.StartSeason(year + 1, rng);
        }
        return (tally, sw.Elapsed, cw);
    }

    public static string Report(MadnessTally t, ulong seed, TimeSpan elapsed)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"# March Madness audit: seed {seed}, {t.Tournaments} tournaments ({elapsed.TotalSeconds:0} s)");
        sb.AppendLine();
        sb.AppendLine("| Matchup | Games | Better seed wins |");
        sb.AppendLine("|---|---|---|");
        foreach (var (hi, lo) in new[] { (1, 16), (2, 15), (3, 14), (4, 13), (5, 12), (6, 11), (7, 10), (8, 9), (1, 8), (1, 9), (1, 4), (1, 2) })
            if (t.Matchups.TryGetValue((hi, lo), out var m)) sb.AppendLine($"| {hi} v {lo} | {m.Games} | {m.HiWins / (double)m.Games:P0} |");
        sb.AppendLine();
        if (t.LineCount[1] > 0)
        {
            // K64 part 2 (run 419): the 5 v 12 rate follows the two lines' strength; real 12-seeds rank about 50th-70th.
            sb.AppendLine("Strength by seed line: " + string.Join(" ", Enumerable.Range(1, 16).Where(i => t.LineCount[i] > 0)
                .Select(i => $"{i}:{t.LineStrength[i] / t.LineCount[i]:0.0}")));
            sb.AppendLine("Strength rank by seed line (1 = strongest program): " + string.Join(" ", Enumerable.Range(1, 16).Where(i => t.LineCount[i] > 0)
                .Select(i => $"{i}:{t.LineRank[i] / t.LineCount[i]:0}")));
        }
        sb.AppendLine("Titles by seed: " + string.Join(", ", Enumerable.Range(1, 16).Where(i => t.TitlesBySeed[i] > 0).Select(i => $"{i}: {t.TitlesBySeed[i]}")));
        if (t.ProgramsAt85.Count > 0)
        {
            // K64/H417 (run 418): the elite tier over time, at seasons 1, 5, 10, 15, 25, 50 and the last.
            var at = new[] { 1, 5, 10, 15, 25, 50, t.ProgramsAt85.Count }.Where(i => i <= t.ProgramsAt85.Count).Distinct();
            sb.AppendLine();
            sb.AppendLine("Elite tier by season (85+ / first top 10 kept / top 20 that began below 75): " + string.Join(", ",
                at.Select(i => $"{i}: {t.ProgramsAt85[i - 1]:0}/{t.FirstTopTenKept[i - 1]:0}/{t.TopTwentyFromBelow75[i - 1]:0}")));
            sb.AppendLine("Prestige of the 1st/5th/10th/20th/30th/40th program in the last season: " + string.Join(" / ", t.LastLadder.Select(x => x.ToString("0.0"))));
            for (int w = 0; w + 25 <= t.Champions.Count; w += 25)
                sb.AppendLine($"Different champions in seasons {w + 1}-{w + 25}: {t.Champions.Skip(w).Take(25).Distinct().Count()}");
        }
        sb.AppendLine();
        var rows = new List<AuditMetric>();
        t.AddMetrics(rows, t.Tournaments);
        sb.AppendLine("| Metric | Mean | Range | Status |");
        sb.AppendLine("|---|---|---|---|");
        foreach (var r in rows)
            sb.AppendLine($"| {r.Name} | {r.Mean.ToString(r.Format)} | {(r.Low is null ? "" : $"{r.Low}-{r.High}")} | {r.Status} |");
        return sb.ToString();
    }
}
