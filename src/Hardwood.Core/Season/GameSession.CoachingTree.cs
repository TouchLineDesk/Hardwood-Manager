using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.People;

namespace Hardwood.Core.Season;

/// <summary>
/// Career ties step 6 (`docs/career-ties-plan.md`, "runs your system"): a head coach from your coaching tree (an assistant of
/// yours who took a head job) or a former player of yours who coaches leans to the system and scheme you ran when he was with
/// you. The lean is kept where the save already keeps the man (the tree's branch, the second-career book) and set each day on
/// his bench (<see cref="Team.Lean"/>); his plans add <see cref="CoachAi.TreeLean"/> to it. No random draw: a world with no
/// tree and no former players of yours on a bench plays exactly as before.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>The benches given a lean by the last <see cref="SyncTreeLeans"/>, so the next one clears just those.</summary>
    private readonly List<Team> _leaned = new();

    /// <summary>The system and scheme you run: what your last games ran (the most often in your film, the latest on a tie),
    /// else what your tactics are set to. Null out of work.</summary>
    public (OffensiveSystem System, DefensiveScheme Scheme)? YourPlanNow()
    {
        if (!Employed || HumanTeam is not { } me) return null;
        var t = me.Tactic;
        return (MostRun(t.RecentSystems) ?? t.Own?.System ?? t.System, MostRun(t.RecentSchemes) ?? t.Own?.Scheme ?? t.Scheme);
    }

    private static T? MostRun<T>(List<T> recent) where T : struct, Enum
    {
        if (recent.Count == 0) return null;
        // The most often; on a tie the one run last.
        return recent.Select((v, i) => (v, i)).GroupBy(x => x.v)
            .OrderByDescending(g => g.Count()).ThenByDescending(g => g.Max(x => x.i)).First().Key;
    }

    /// <summary>What you ran most in your counted college seasons at <paramref name="programId"/> from <paramref name="first"/>
    /// to <paramref name="last"/> (the latest season on a tie); null when none of them recorded it.</summary>
    private (OffensiveSystem, DefensiveScheme)? RanInSeasons(int programId, int first, int last)
    {
        var seasons = MyCoachBook.Seasons.Where(x => x.ProgramId == programId && x.Year >= first && x.Year <= last && x.System != null && x.Scheme != null).ToList();
        if (seasons.Count == 0) return null;
        var sys = seasons.Select(x => x.System!.Value).ToList();
        var sch = seasons.Select(x => x.Scheme!.Value).ToList();
        return (MostRun(sys)!.Value, MostRun(sch)!.Value);
    }

    /// <summary>The summer's new retirees: one who played for you keeps what you ran then. His last season with your club is
    /// this season (your film now); his college seasons with you are your book's seasons in his years.</summary>
    internal void KeepLeansOf(IEnumerable<SecondCareer> added)
    {
        foreach (var sc in added)
        {
            if (sc.LeanSystem != null || RetiredPlayer(sc.PlayerId) is not { } p) continue;
            if (Employed && HumanTeamHad(p) && YourPlanNow() is { } now)
            {
                (sc.LeanSystem, sc.LeanScheme, sc.LeanFrom) = (now.System, now.Scheme, "played his last season for you");
                continue;
            }
            if (PlayedForYou(p) is { } pf && RanInSeasons(pf.ProgramId, pf.First, pf.Last) is { } ran)
                (sc.LeanSystem, sc.LeanScheme, sc.LeanFrom) = (ran.Item1, ran.Item2, char.ToLowerInvariant(pf.Line[0]) + pf.Line[1..]);
        }
    }

    /// <summary>Each day, before any game: the benches of your tree and of your former players carry their lean; every other
    /// bench carries none. A bench you coach, or another human's, never leans.</summary>
    internal void SyncTreeLeans()
    {
        foreach (var t in _leaned) t.Lean = null;
        _leaned.Clear();
        void Give(Team? bench, OffensiveSystem sys, DefensiveScheme sch, string coach, string why)
        {
            if (bench == null || bench.Coach != null || (Employed && bench == HumanTeam) || bench.Lean != null) return;
            bench.Lean = new CoachLean(sys, sch, coach, why);
            _leaned.Add(bench);
        }
        if (World.College is { } cw)
            foreach (var b in cw.MyCareer.Tree)
                if (b.System is { } sys && b.Scheme is { } sch)
                    Give(BenchOf(b.Name), sys, sch, b.Name, $"was your assistant at {b.FromProgram} until spring {b.Year}");
        foreach (var sc in League.SecondCareers.People)
            if (sc.LeanSystem is { } sys && sc.LeanScheme is { } sch && HoldsBench(sc))
                Give(BenchOf(sc.Name), sys, sch, sc.Name, sc.LeanFrom ?? "played for you");
    }

    /// <summary>A former player is a head coach now: he took a bench, or the staff post he held is gone and his name is on one
    /// (an assistant of yours who became a head coach), as <see cref="SecondCareerLine"/> reads it.</summary>
    private bool HoldsBench(SecondCareer sc) =>
        sc.Job == "head coach" || sc.Job == "staff" && sc.StaffId is { } id && StaffAnywhere(id) == null;

    /// <summary>The line a page shows for a bench that leans to your system, or null: "Runs your Motion and man-to-man: he was
    /// your assistant at Duke Blue Devils until spring 2029."</summary>
    public static string? LeanLine(Team t) => t.Lean is { } l ? $"Runs your {LeanWords(l.System, l.Scheme)}: he {l.Why}." : null;

    /// <summary>"Motion and man-to-man".</summary>
    public static string LeanWords(OffensiveSystem sys, DefensiveScheme sch) =>
        $"{Systems.Name(sys)} and {Systems.Name(sch).ToLowerInvariant()}";

    /// <summary>The lean a former coach of your tree (by name) holds, whether or not he has a bench today, for the tree's pages.</summary>
    public (OffensiveSystem System, DefensiveScheme Scheme)? TreeLeanOf(string name)
    {
        if (World.College?.MyCareer.Tree.FirstOrDefault(b => b.Name == name) is { System: { } sys, Scheme: { } sch }) return (sys, sch);
        if (League.SecondCareers.People.FirstOrDefault(x => x.Name == name) is { LeanSystem: { } s2, LeanScheme: { } d2 }) return (s2, d2);
        return null;
    }
}
