using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 520 (polish run): H683 (a new career's first day: every player at morale 60 and every club "Lots of new faces"),
/// with H704 and H706 on the playoff race board checked in <see cref="Run517PlayoffRaceTests"/>.
/// </summary>
public class Run520Tests
{
    private readonly ITestOutputHelper _out;
    public Run520Tests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void A_new_career_starts_with_settled_squads_and_each_man_s_own_mood()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run520-{Guid.NewGuid():N}.hwsave");
        try
        {
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "SAS").Id, path);
            foreach (var t in s.League.Teams)
            {
                // Last season's men count a season together; this season's rookies are the new faces.
                foreach (var p in t.Roster)
                {
                    int w = t.WeeksTogether.GetValueOrDefault(p.Id);
                    bool rookie = p.RookieSeason is { } r && r >= s.League.Season;
                    Assert.True(rookie ? w <= 1 : w >= PeopleEngine.DayOneWeeks, $"{t.Abbreviation} {p.Name}: {w} weeks (rookie {rookie})");
                }
                var chem = PeopleEngine.ChemistryFactors(t);
                Assert.DoesNotContain(chem, f => f.reason == "Lots of new faces");
            }
            var spurs = s.HumanTeam;
            var moods = spurs.Roster.Select(p => PeopleEngine.MoraleShown(p.Morale)).ToList();
            _out.WriteLine($"Spurs day one: chemistry {spurs.Chemistry:0.0}; morale {string.Join(", ", moods)}");
            _out.WriteLine("Chemistry: " + string.Join("; ", PeopleEngine.ChemistryFactors(spurs).Select(f => $"{f.reason} {f.effect:+0.0;-0.0}")));
            // Not a flat 60: the moods follow each man's situation.
            Assert.True(moods.Distinct().Count() >= 4, $"day-one moods: {string.Join(", ", moods)}");
            Assert.True(moods.Count(m => m == 60) < moods.Count / 2);
            var league = s.League.Teams.SelectMany(t => t.Roster).Select(p => p.Morale).ToList();
            Assert.InRange(league.Average(), 50, 75);
            // The room differs club by club (leaders, egos, teamwork), not one number for all 30.
            Assert.True(s.League.Teams.Select(t => Math.Round(t.Chemistry)).Distinct().Count() >= 5);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void Day_one_seeding_leaves_a_club_already_counted_alone_and_names_rookies_and_freshmen_new()
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        var t = league.Teams[0];
        var today = new DateOnly(2026, 9, 1);
        t.WeeksTogether[t.Roster[0].Id] = 3;
        t.Roster[1].Morale = 60;
        PeopleEngine.SeedDayOne(t, league.Finance, today, 2026);
        Assert.Single(t.WeeksTogether);
        Assert.Equal(60, t.Roster[1].Morale);

        var vet = t.Roster.First(p => p.RookieSeason is null || p.RookieSeason < 2026);
        Assert.False(PeopleEngine.IsNewFace(vet, today, 2026, college: false));
        var rookie = new Player { FirstName = "Rook", LastName = "Ie", RookieSeason = 2026, BirthDate = new DateOnly(2007, 3, 1) };
        Assert.True(PeopleEngine.IsNewFace(rookie, today, 2026, college: false));
        // A college freshman (19 next summer) is new; a junior isn't.
        var fresh = new Player { FirstName = "Fr", LastName = "Esh", BirthDate = new DateOnly(2008, 3, 1) };
        var junior = new Player { FirstName = "Ju", LastName = "Nior", BirthDate = new DateOnly(2006, 3, 1) };
        Assert.True(PeopleEngine.IsNewFace(fresh, today, 2026, college: true));
        Assert.False(PeopleEngine.IsNewFace(junior, today, 2026, college: true));
    }
}
