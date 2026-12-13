using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.CollegeCareer;

/// <summary>
/// Danny's note `danny-college-dynasty-first-dec12`, item 1: a coach who keeps winning at a mid-major should see a blue-blood
/// job (prestige 85+) open to him within about 4-7 seasons, without blue-blood jobs churning every year. This probe plays a
/// college career at a strong mid-major for many seasons and reports, each spring, the blue-blood coaching changes in the
/// country and which of them were open to you. Opt-in (slow): HW_BLUEBLOOD=seed[,seed…], HW_BLUEBLOOD_SEASONS (default 12).
/// </summary>
public class BlueBloodOpeningsProbe
{
    private readonly ITestOutputHelper _out;
    public BlueBloodOpeningsProbe(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Blue_blood_openings_for_a_winning_mid_major_coach()
    {
        var seeds = Environment.GetEnvironmentVariable("HW_BLUEBLOOD");
        if (string.IsNullOrEmpty(seeds)) return;
        int seasons = int.TryParse(Environment.GetEnvironmentVariable("HW_BLUEBLOOD_SEASONS"), out var n) ? n : 12;
        var outFile = Environment.GetEnvironmentVariable("HW_BLUEBLOOD_OUT");
        foreach (var seedText in seeds.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            ulong seed = ulong.Parse(seedText);
            var lines = Play(seed, seasons, l => { if (outFile != null) File.AppendAllLines(outFile, new[] { l }); });
            foreach (var l in lines) _out.WriteLine(l);
        }
    }

    public static List<string> Play(ulong seed, int seasons, Action<string>? live = null)
    {
        var lines = new ObservedList(live);
        var (_, world0) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        var cw0 = world0.College!;
        // A strong mid-major: the best roster among programs below a big job's prestige.
        var pick = cw0.Programs.Where(p => cw0.Prestige.GetValueOrDefault(p.Id, 50) is >= 50 and < 66)
            .OrderByDescending(p => Hardwood.Core.World.QuickSim.Strength(p)).First();
        string dir = Path.Combine(Path.GetTempPath(), "hw-bb-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var s = GameSession.NewGame(seed, pick.Id, Path.Combine(dir, "c.hwsave"));
        var cw = s.World.College!;
        lines.Add($"seed {seed}: {s.HumanTeam.FullName} (prestige {cw.Prestige[s.HumanTeam.Id]:0}), rep {s.Coach.Reputation:0}");
        int firstOpen = 0, firstOffer = 0, bbChanges = 0, bbOpen = 0;
        int seasonsPlayed = 0;
        for (int yr = 1; yr <= seasons; yr++)
        {
            int guard = 0;
            while (s.Phase != SessionPhase.Offseason && guard++ < 800) s.AdvanceDay();
            if (!s.Employed) { lines.Add($"  y{yr}: out of work, stop"); break; }
            seasonsPlayed++;
            var spring = s.LatestCarousel.Where(m => m.Year == s.Today.Year).ToList();
            var bb = spring.Where(m => cw.Prestige.GetValueOrDefault(m.ProgramId, 0) >= 85 && m.Why != "you").ToList();
            int big = cw.Programs.Count(p => cw.Prestige.GetValueOrDefault(p.Id, 0) >= 85);
            var rec = cw.RegularSeasonRecord(s.HumanTeam.Id);
            bool bid = cw.Season.Seeds.ContainsKey(s.HumanTeam.Id);
            var open = s.LiveVacancies.Where(v => s.FindTeam(v.TeamId) is { } t && cw.Prestige.GetValueOrDefault(t.Id, 0) >= 85).ToList();
            var offers = open.Where(v => v.Status == "offered").ToList();
            bbChanges += bb.Count; bbOpen += open.Count;
            if (open.Count > 0 && firstOpen == 0) firstOpen = yr;
            if (offers.Count > 0 && firstOffer == 0) firstOffer = yr;
            double bestChance = cw.Programs.Where(p => cw.Prestige.GetValueOrDefault(p.Id, 0) >= 85)
                .Select(p => Hardwood.Core.Jobs.Board.HireChance(s.Coach, Hardwood.Core.Jobs.LeagueContext.College(cw, p), p)).DefaultIfEmpty(0).Max();
            lines.Add($"  y{yr} {s.Today.Year}: {rec.Item1}-{rec.Item2}{(bid ? $" seed {cw.Season.Seeds[s.HumanTeam.Id]}" : "")} rep {s.Coach.Reputation:0}"
                + $" · 85+ programs {big}, changes {bb.Count} ({string.Join("; ", bb.Select(m => $"{m.Program} {m.Why}{(m.OpenToYou ? " OPEN" : "")} [step {(s.FindTeam(m.ProgramId) is { } bt && s.IsStepUp(bt) ? "y" : "n")} jp {(s.FindTeam(m.ProgramId) is { } bt2 ? s.JobPrestige(bt2) : 0):0} v {s.JobPrestige(s.HumanTeam):0}]"))})"
                + $" · open to you {open.Count}, offers {offers.Count}, best hire chance {bestChance:0.00}"
                + $" · all open {s.LiveVacancies.Count(v => v.WhileEmployed)} (college {s.LiveVacancies.Count(v => v.WhileEmployed && cw.Program(v.TeamId) != null)})");
            // Keep the job: decline anything offered, so the climb goes on.
            guard = 0;
            while (s.Phase == SessionPhase.Offseason && guard++ < 520)
            {
                if (s.Offseason!.Phase == Hardwood.Core.Season.OffseasonPhase.Draft && !s.Offseason.DraftComplete) s.Offseason.AutoDraftUntil(null);
                s.AdvanceOffseason();
            }
        }
        lines.Add($"  SUMMARY seed {seed}: {seasonsPlayed} seasons, blue-blood changes {bbChanges} ({bbChanges / (double)Math.Max(1, seasonsPlayed):0.0}/spring), "
            + $"open to you {bbOpen}, first open y{firstOpen}, first offer y{firstOffer}");
        try { Directory.Delete(dir, true); } catch { }
        return lines;
    }

    private sealed class ObservedList(Action<string>? live) : List<string>
    {
        public new void Add(string s) { base.Add(s); live?.Invoke(s); }
    }
}
