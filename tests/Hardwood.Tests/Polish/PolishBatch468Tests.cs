using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Polish;

/// <summary>Run 468 (polish, Danny's play-through build): H652 (the worst club fired every new coach within days), with
/// H382 (conference tournament sizes) in <c>ConferenceTournamentFieldTests</c>.</summary>
public class PolishBatch468Tests
{
    private readonly ITestOutputHelper _out;
    public PolishBatch468Tests(ITestOutputHelper output) => _out = output;

    private static string Path_() => Path.Combine(Path.GetTempPath(), $"hw-468-{Guid.NewGuid():N}.hwsave");

    /// <summary>H652: the Richmond Redwoods hired Joe Easley on Dec 23 and fired him on Dec 25, then Bogdanović on Jan 5
    /// and Jan 8. A club that has just changed coach gives him about 20 games, whatever its record.</summary>
    [Fact]
    public void H652_a_club_gives_a_new_coach_six_weeks()
    {
        var path = Path_();
        try
        {
            var s = GameSession.NewGame(2026, 1, path);
            while (s.Phase != SessionPhase.RegularSeason || s.League.Teams.Min(t => s.Standings[t].Games) < 12) s.AdvanceDay();
            // Every club but yours has just changed coach: none may be fired again in the next six weeks.
            var others = s.League.Teams.Where(t => t != s.HumanTeam).ToList();
            foreach (var t in others) s.CoachLeaves(t, "fired");
            others = others.Where(t => !s.Job.Vacancies.Any(v => v.TeamId == t.Id)).ToList();   // a step-up job held open for you fills later
            Assert.NotEmpty(others);
            var coaches = others.ToDictionary(t => t.Id, t => t.CoachName);
            var until = s.Today.AddDays(GameSession.NewCoachGraceDays - 1);
            while (s.Today < until && s.Phase == SessionPhase.RegularSeason) s.AdvanceDay();
            var changed = others.Where(t => t.CoachName != coaches[t.Id]).Select(t => $"{t.Abbreviation}: {coaches[t.Id]} → {t.CoachName}").ToList();
            foreach (var c in changed) _out.WriteLine(c);
            Assert.Empty(changed);
        }
        finally { File.Delete(path); }
    }
}
