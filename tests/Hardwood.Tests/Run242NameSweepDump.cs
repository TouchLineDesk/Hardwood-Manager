using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 242 (V3 of <c>claude/studio-voice-plan.md</c>): the name sweep's input. With <c>HW_NAME_SWEEP=&lt;file&gt;</c>
/// set, writes every name a studio show could read in a fresh seed-31 world (players, coaches and clubs in the league,
/// the world abroad and college, and the real NBA pack's players, each with how many people carry it) for <c>tools/Voice/NameSweep</c>. Without it the
/// test does nothing.</summary>
public class Run242NameSweepDump
{
    [Fact]
    public void Dump_the_seed_31_worlds_names_for_the_sweep()
    {
        var path = Environment.GetEnvironmentVariable("HW_NAME_SWEEP");
        if (string.IsNullOrEmpty(path)) return;
        var session = GameSession.NewGame(31, 5, null);
        var teams = session.League.Teams.Concat(session.World.Clubs).ToList();
        if (session.World.College is { } college) teams.AddRange(college.Programs);
        var words = new Dictionary<string, int>(StringComparer.Ordinal);
        void Count(string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            foreach (var w in name.Split(' ', StringSplitOptions.RemoveEmptyEntries)) words[w] = words.GetValueOrDefault(w) + 1;
        }
        foreach (var t in teams)
        {
            Count(t.City); Count(t.Name);
            if (t.Coach is { } c) Count(c.Name);
            foreach (var p in t.Roster) Count(p.Name);
        }
        foreach (var p in session.League.FreeAgents) Count(p.Name);
        // The real NBA pack (the real-world careers' players).
        foreach (var line in Hardwood.Core.RealWorld.RealPlayers.Lines) Count(line.Name);
        File.WriteAllLines(path, words.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Value}\t{kv.Key}"));
        Assert.True(words.Count > 1000);
    }
}
