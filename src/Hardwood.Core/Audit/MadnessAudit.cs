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
    /// <summary>K91 B (run 571): programs that began outside the top 100 and are in the top 40 now, the mean prestige of all
    /// programs (inflation), and the conferences with no automatic power (one to three bids) in the top 40.</summary>
    public List<double> TopFortyFromBelow100 { get; } = new();
    public List<double> MeanPrestige { get; } = new();
    public List<double> TopFortyOutsidePower { get; } = new();
    /// <summary>A program under prestige 60 with six or more bids in eight seasons: where it stood before and after them, and its
    /// rank after. And one with a single bid in that time: its prestige four summers after the bid against before it.</summary>
    public List<(double Before, double After, int Rank)> EightGoodYears { get; } = new();
    public List<double> OneBidAfterFour { get; } = new();
    /// <summary>Programs at prestige 75+ (an A grade), season by season: the mean hides a swelling top, because the bottom sits on its floor.</summary>
    public List<double> ProgramsAt75 { get; } = new();
    public List<double> FortiethPrestige { get; } = new();
    private HashSet<int>? _firstHundred;
    private readonly Dictionary<int, List<(double Before, bool Bid, double After, int Rank)>> _bidRuns = new();
    private HashSet<int> _inField = new();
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
        _firstHundred ??= cw.Programs.OrderByDescending(t => cw.Prestige[t.Id]).Take(100).Select(t => t.Id).ToHashSet();
        var forty = cw.Programs.OrderByDescending(t => cw.Prestige[t.Id]).Take(40).ToList();
        TopFortyFromBelow100.Add(forty.Count(t => !_firstHundred.Contains(t.Id)));
        TopFortyOutsidePower.Add(forty.Count(t => !CollegeWorld.Conferences.First(c => c.Key == cw.ConferenceOf[t.Id]).Power));
        ProgramsAt75.Add(cw.Programs.Count(t => cw.Prestige[t.Id] >= 75));
        FortiethPrestige.Add(cw.Prestige[forty[^1].Id]);
        MeanPrestige.Add(cw.Programs.Average(t => cw.Prestige[t.Id]));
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

    /// <summary>K27 A (run 441): how far prestige moves in a summer. <see cref="BeforeSummer"/> reads each program's
    /// prestige, this season's mark and its March wins; <see cref="AfterSummer"/> reads where the summer left it.</summary>
    public List<double> PrestigeMoveSize { get; } = new();
    /// <summary>The summer's move after a clearly bad season (mark −2 or worse) by a program within 5 of its baseline, and
    /// after a Sweet 16 or better by a program
    /// below prestige 70 (above it gains shrink toward 100 by design).</summary>
    public List<double> BadSeasonMove { get; } = new();
    public List<double> SweetSixteenMove { get; } = new();
    /// <summary>Prestige change across four straight seasons each marked −1 or worse, starting within 5 of the baseline
    /// (from before the first summer to after the fourth; a program counts again only after a fresh run of four).</summary>
    public List<double> FourBadYears { get; } = new();
    /// <summary>The largest single-summer rise and fall in the run.</summary>
    public double BiggestRise { get; private set; }
    public double BiggestFall { get; private set; }
    private Dictionary<int, (double Before, double Mark, int MarchWins)>? _summer;
    private HashSet<int> _near = new();
    private readonly Dictionary<int, List<(double Before, double Mark, double After)>> _runs = new();

    public void BeforeSummer(CollegeWorld cw)
    {
        _summer = cw.Programs.ToDictionary(t => t.Id, t => (cw.Prestige[t.Id], cw.SeasonMarkOf(t.Id),
            cw.Season.Games.Count(g => g.Event == CollegeWorld.Madness && g.Round >= 1 && g.Played && g.WinnerId == t.Id)));
        _inField = cw.Season.Seeds.Keys.ToHashSet();
        _near = cw.Programs.Where(t => Math.Abs(cw.Prestige[t.Id] - cw.Baseline(t, CollegeWorld.Conferences.First(c => c.Key == cw.ConferenceOf[t.Id]))) <= 5)
            .Select(t => t.Id).ToHashSet();
    }

    public void AfterSummer(CollegeWorld cw)
    {
        if (_summer == null) return;
        var moves = new List<double>();
        var rankNow = cw.PrestigeRanks();
        foreach (var (id, (was, _, _)) in _summer)
        {
            if (!cw.Prestige.TryGetValue(id, out var now)) continue;
            if (!_bidRuns.TryGetValue(id, out var years)) _bidRuns[id] = years = new();
            years.Add((was, _inField.Contains(id), now, rankNow.GetValueOrDefault(id)));
            if (years.Count >= 8 && years[^8].Before < 60 && years[^8].Bid && years.TakeLast(8).Count(y => y.Bid) >= 6)
            {
                EightGoodYears.Add((years[^8].Before, now, rankNow.GetValueOrDefault(id)));
                years.Clear(); // counted once; the next run starts afresh
            }
            else if (years.Count >= 8 && years[^4].Bid && years[^4].Before < 60 && years.TakeLast(8).Count(y => y.Bid) == 1)
                OneBidAfterFour.Add(now - years[^4].Before);
        }
        foreach (var (id, (before, mark, march)) in _summer)
        {
            if (!cw.Prestige.TryGetValue(id, out var after)) continue;
            double d = after - before;
            moves.Add(Math.Abs(d));
            BiggestRise = Math.Max(BiggestRise, d); BiggestFall = Math.Min(BiggestFall, d);
            // The pace is judged on programs at their usual level (within 5 of where prestige drifts back to): a perennial
            // loser already far below it sits where the drift holds it, as a real doormat does.
            bool near = _near.Contains(id);
            if (mark <= -2 && near) BadSeasonMove.Add(d);
            if (march >= 2 && before < 70) SweetSixteenMove.Add(d);
            if (!_runs.TryGetValue(id, out var run)) _runs[id] = run = new();
            if (mark <= -1 && (run.Count > 0 || near)) run.Add((before, mark, after)); else run.Clear();
            if (run.Count == 4) { FourBadYears.Add(run[3].After - run[0].Before); run.Clear(); }
        }
        if (moves.Count > 0) PrestigeMoveSize.Add(moves.Average());
        _summer = null;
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
        if (MeanPrestige.Count > 0)
        {
            // K91 B (run 571, Danny): repeated bids lift a program for good; one doesn't; the 365 don't inflate.
            m.Add(new(g, "Prestige: mean of every program", "0.0", MeanPrestige, null, null, "K91 B: no inflation"));
            m.Add(new(g, "Top 40 programs that began outside the top 100", "0.0", TopFortyFromBelow100, null, null, "K91 B: possible, not crowded"));
            m.Add(new(g, "Top 40 programs outside the power conferences", "0.0", TopFortyOutsidePower, null, null, ""));
            if (EightGoodYears.Count > 0)
            {
                m.Add(new(g, "Prestige: gained over eight seasons with six or more bids (from below 60)", "0.0", EightGoodYears.Select(x => x.After - x.Before).ToList(), null, null, "K91 B: about eight good years reach the top 40"));
                m.Add(new(g, "National rank after those eight seasons", "0", EightGoodYears.Select(x => (double)x.Rank).ToList(), null, null, ""));
            }
            if (OneBidAfterFour.Count > 0) m.Add(new(g, "Prestige: four summers after a lone bid, against before it (from below 60)", "0.0", OneBidAfterFour, null, null, "K91 B: one lucky season doesn't last"));
        }
        if (PrestigeMoveSize.Count > 0)
        {
            // K27 A (run 441, Danny): prestige moves about ±3 a season; four bad years cost a letter; a Sweet 16 below 70 earns about 6 (gains shrink near the top).
            m.Add(new(g, "Prestige: mean move a summer (every program)", "0.00", PrestigeMoveSize, null, null, "run 440: about 0.5"));
            if (BadSeasonMove.Count > 0) m.Add(new(g, "Prestige: move after a bad season (mark -2 or worse, at its usual level)", "0.00", BadSeasonMove, -4.0, -2.0, "K27 A: about -3"));
            if (SweetSixteenMove.Count > 0) m.Add(new(g, "Prestige: move after a Sweet 16 or better (prestige below 70)", "0.00", SweetSixteenMove, null, null, "K27 A: about +6 (a letter)"));
            if (FourBadYears.Count > 0) m.Add(new(g, "Prestige: four straight bad seasons (marks -1 or worse, from its usual level)", "0.0", FourBadYears, -14.0, -6.0, "K27 A: about a letter grade"));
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
    public static (MadnessTally Tally, TimeSpan Elapsed, CollegeWorld World) RunWorld(ulong seed, int tournaments, Action<string>? progress = null,
        Action<CollegeWorld, int>? beforeSeason = null, Action<CollegeWorld>? beforeSummer = null)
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
            beforeSeason?.Invoke(cw, t);
            // K110 B (run 581): college players grow month by month, as in a career.
            GrowThrough(new DateOnly(year, 10, 1), new DateOnly(year + 1, 4, 30));
            tally.Add(cw);
            tally.BeforeSummer(cw);
            if ((t + 1) % 10 == 0) progress?.Invoke($"{t + 1} tournaments: 1v16 {tally.Rate(1, 16):P0}, 1-seed titles {tally.TitlesBySeed[1]}/{tally.Tournaments}");
            GrowThrough(new DateOnly(year + 1, 4, 30), new DateOnly(year + 1, 6, 30));
            beforeSummer?.Invoke(cw);
            var pool = new List<Player>();
            gen = new PlayerGenerator(new Rng(rng.NextULong()), gen.NextId);
            cw.Summer(new DateOnly(year + 1, 7, 1), pool, gen, new DevelopmentEngine(rng), rng);
            tally.AfterSummer(cw);
            cw.News.Clear();
            cw.StartSeason(year + 1, rng);
        }
        return (tally, sw.Elapsed, cw);

        void GrowThrough(DateOnly from, DateOnly to)
        {
            foreach (var day in MonthlyGrowth.Days(from, to)) { cw.PlayThrough(day.AddDays(-1), sim, rng); cw.GrowMonth(day, seed); }
            cw.PlayThrough(to, sim, rng);
        }
    }

    /// <summary>K91 B (run 571): one program's climb. Its best eight are brought up to <paramref name="strength"/> (a 60th-68th best
    /// program is about 72, a 5-seed about 83) before each season in <paramref name="goodYears"/> (0 = the first), and its
    /// prestige, usual level, rank and last season's bid are read each October. The players go back to
    /// what they were before the summer, so a good season is that season's alone. Everything else plays as it falls.</summary>
    public static List<(int Year, double Prestige, double UsualLevel, int Rank, bool Good, bool LastBid)> Climb(ulong seed, string school, double strength, IReadOnlySet<int> goodYears, int seasons)
    {
        var arc = new List<(int, double, double, int, bool, bool)>();
        bool bidLast = false;
        void Read(CollegeWorld cw, bool good)
        {
            var me = cw.Programs.First(p => p.City == school);
            arc.Add((cw.Season.Year, cw.Prestige[me.Id], cw.UsualLevel(me.Id), cw.PrestigeRanks()[me.Id], good, bidLast));
        }
        var was = new Dictionary<Player, int>();
        var (_, _, after) = RunWorld(seed, seasons, null, (cw, t) =>
        {
            var me = cw.Programs.First(p => p.City == school);
            if (t > 0) bidLast = cw.Bids.TryGetValue(me.Id, out var b) && b.Contains(cw.Season.Year - 1);
            Read(cw, goodYears.Contains(t));
            if (!goodYears.Contains(t)) return;
            foreach (var p in me.Roster) was[p] = p.CurrentAbility;
            for (int guard = 0; guard < 100 && QuickSim.Strength(me) < strength; guard++)
                foreach (var p in me.Roster) p.CurrentAbility++;
        }, _ => { foreach (var (p, ability) in was) p.CurrentAbility = ability; was.Clear(); });
        var mine = after.Programs.First(p => p.City == school);
        bidLast = after.Bids.TryGetValue(mine.Id, out var last) && last.Contains(after.Season.Year - 1);
        Read(after, false);
        return arc;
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
            if (t.PrestigeMoveSize.Count > 0)
                sb.AppendLine($"Prestige moves: biggest one-summer rise {CollegeWorld.Signed(t.BiggestRise)}, biggest fall {CollegeWorld.Signed(t.BiggestFall)}; four-bad-year runs counted {t.FourBadYears.Count}");
            sb.AppendLine("Prestige of the 1st/5th/10th/20th/30th/40th program in the last season: " + string.Join(" / ", t.LastLadder.Select(x => x.ToString("0.0"))));
            sb.AppendLine("Mean prestige / programs at 75+ / prestige of the 40th / top 40 from outside the first top 100 by season: " + string.Join(", ",
                at.Select(i => $"{i}: {t.MeanPrestige[i - 1]:0.0}/{t.ProgramsAt75[i - 1]:0}/{t.FortiethPrestige[i - 1]:0.0}/{t.TopFortyFromBelow100[i - 1]:0}")));
            if (t.MeanPrestige.Count >= 50)
                sb.AppendLine($"The last 25 seasons: 75+ {t.ProgramsAt75.TakeLast(25).Average():0.0}, 85+ {t.ProgramsAt85.TakeLast(25).Average():0.0}, the 40th {t.FortiethPrestige.TakeLast(25).Average():0.0}, first top ten kept {t.FirstTopTenKept.TakeLast(25).Average():0.0}, top 20 from below 75 {t.TopTwentyFromBelow75.TakeLast(25).Average():0.0}, top 40 from outside the first top 100 {t.TopFortyFromBelow100.TakeLast(25).Average():0.0}");
            if (t.EightGoodYears.Count > 0)
                sb.AppendLine($"Six or more bids in eight seasons from below 60: {t.EightGoodYears.Count} runs, {t.EightGoodYears.Count(x => x.Rank <= 40)} ended in the top 40; "
                    + string.Join(", ", t.EightGoodYears.Take(12).Select(x => $"{x.Before:0}→{x.After:0} (No. {x.Rank})")));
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
