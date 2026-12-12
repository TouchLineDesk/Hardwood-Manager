using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 336 (polish): H397, the Tactics court and board show the five the engine starts (one rule, <see cref="Lineups"/>):
/// with no chart the engine's own pick, with a chart only a hurt starter replaced. H398, the five are drawn PG to C by fit,
/// so a guard never sits at centre while a centre starts. H386, a shared surname gets its initial.
/// </summary>
public class Run336LineupTests
{
    private readonly ITestOutputHelper _out;
    public Run336LineupTests(ITestOutputHelper output) => _out = output;

    private static Player Make(int id, string first, string last, Position pos, Position? second, int all)
    {
        var p = new Player { Id = id, FirstName = first, LastName = last, PrimaryPosition = pos, SecondaryPosition = second, CurrentAbility = all * 8, PotentialAbility = all * 8 };
        foreach (Attr a in Enum.GetValues<Attr>()) p.Attributes[a] = all;
        return p;
    }

    /// <summary>Senegal as hunt 61 saw it (Oct 22 2026): two Dioufs, two Okafors, a PG/SG who used to be drawn at centre.</summary>
    private static Team Senegal()
    {
        var t = new Team { Id = 900, City = "Senegal", Name = "Senegal", Abbreviation = "SEN", Division = "FIBA" };
        t.Roster.AddRange(new[]
        {
            Make(1, "Babacar", "Nwosu", Position.PG, null, 17),
            Make(2, "Ibrahima", "Diouf", Position.SG, Position.SF, 16),
            Make(3, "Moussa", "Mbah", Position.PF, Position.SF, 15),
            Make(4, "Idrissa", "Diouf", Position.C, Position.PF, 14),
            Make(5, "Bassirou", "Okafor", Position.PG, Position.SG, 13),
            Make(6, "El Hadji", "Toure", Position.C, null, 12),
            Make(7, "Pape", "Okafor", Position.C, null, 11),
            Make(8, "Cheikh", "Ndiaye", Position.SF, null, 10),
            Make(9, "Mamadou", "Ndiaye", Position.SG, null, 10),
            Make(10, "Aliou", "Dembele", Position.SF, Position.PF, 9),
            Make(11, "Omar", "Sarr", Position.PG, null, 9),
            Make(12, "Gorgui", "Fall", Position.PF, Position.C, 8),
        });
        return t;
    }

    [Fact]
    public void A_guard_is_never_drawn_at_centre_while_a_centre_starts()
    {
        var t = Senegal();
        var five = Lineups.StartingFive(t, new DateOnly(2026, 10, 22));
        _out.WriteLine(string.Join(", ", five.Select((p, i) => $"{(Position)i}={p.LastName} ({p.PrimaryPosition})")));
        Assert.Equal(5, five.Count);
        Assert.Equal(Position.C, five[4].PrimaryPosition);
        Assert.DoesNotContain(five.Take(5).Select((p, i) => (p, i)), x => x.i == 4 && x.p.PrimaryPosition is Position.PG or Position.SG);

        // The Rotation page's suggestion: the same five in the same slots (H398's "C = B. Okafor" is gone).
        var chart = RotationViewModel.Suggest(t, new DateOnly(2026, 10, 22));
        Assert.Equal(five.Select(p => p.Id), chart.Starters);
        var c = t.Roster.First(p => p.Id == chart.Starters[4]);
        Assert.Equal(Position.C, c.PrimaryPosition);

        // Every slot takes the best fit among the five: no swap of two men improves the total.
        int Total(IReadOnlyList<Player> f) => f.Select((p, i) => Lineups.SlotFit(p, (Position)i)).Sum();
        for (int a = 0; a < 5; a++)
            for (int b = a + 1; b < 5; b++)
            {
                var sw = five.ToList(); (sw[a], sw[b]) = (sw[b], sw[a]);
                Assert.True(Total(sw) <= Total(five));
            }
    }

    [Fact]
    public void The_court_shows_the_five_the_engine_starts_with_and_without_a_chart()
    {
        var day = new DateOnly(2026, 11, 3);
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026);
        var t = league.Teams.OrderBy(x => x.Id).ToList();
        var home = t[0]; var away = Senegal();

        // No chart (a national side, or a club left automatic): the engine's own pick.
        home.DepthChart = null;
        // Run 406: the courts are read before the game, since a man hurt during it would drop out of a court read after.
        var homeCourt = TacticSetups.StartingFive(home, day, EngineConfig.Default).Select(p => p.Id).OrderBy(i => i).ToList();
        var awayCourt = TacticSetups.StartingFive(away, day).Select(p => p.Id).OrderBy(i => i).ToList();
        var r = new GameSimulator().Simulate(home, away, league.Rules, 77, false, day);
        Assert.Equal(homeCourt, r.Home.Lines.Where(l => l.Started).Select(l => l.Player.Id).OrderBy(i => i));
        Assert.Equal(awayCourt, r.Away.Lines.Where(l => l.Started).Select(l => l.Player.Id).OrderBy(i => i));
        foreach (var p in home.Roster.Concat(away.Roster).Where(p => p.Injury?.Occurred == day)) p.Injury = null;   // the game's own injuries don't carry into the chart check

        // A chart with one starter hurt: only he is replaced (the Spurs' court dropped a healthy Vassell as well).
        var chart = RotationViewModel.Suggest(home, day);
        home.DepthChart = chart;
        var hurt = home.Roster.First(p => p.Id == chart.Starters[1]);
        hurt.Injury = new Injury { Name = "Sprained ankle", Occurred = day.AddDays(-3), ReturnDate = day.AddDays(20) };
        var court = TacticSetups.StartingFive(home, day);
        foreach (var id in chart.Starters.Where(id => id != hurt.Id)) Assert.Contains(court, p => p.Id == id);
        Assert.DoesNotContain(court, p => p.Id == hurt.Id);
        var r2 = new GameSimulator().Simulate(home, away, league.Rules, 78, false, day);
        Assert.Equal(court.Select(p => p.Id).OrderBy(i => i), r2.Home.Lines.Where(l => l.Started).Select(l => l.Player.Id).OrderBy(i => i));
        _out.WriteLine($"{home.Abbreviation} court with {hurt.LastName} out: {string.Join(", ", court.Select(p => p.LastName))}");
        hurt.Injury = null;
    }

    [Fact]
    public void A_hand_set_rotation_keeps_its_slots_and_a_hurt_starter_is_replaced_in_his()
    {
        var t = Senegal();
        var day = new DateOnly(2026, 10, 22);
        // Danny's own five: Mbah (PF/SF) at SG and both Dioufs, I. Diouf (C) at PF; Toure (C) at centre.
        int[] mine = { 1, 3, 2, 4, 6 };
        t.DepthChart = new DepthChart { Starters = mine.ToList(), MinutesTargets = t.Roster.ToDictionary(p => p.Id, _ => 20.0) };
        Assert.Equal(mine, Lineups.StartingFive(t, day).Select(p => p.Id));
        Assert.Equal(mine, TacticSetups.Board(t, Senegal(), day).Select(m => m.Ours!.Id));

        // Toure (the C slot) is hurt: the other four stay where they were, and his replacement takes the C slot.
        var toure = t.Roster.First(p => p.Id == 6);
        toure.Injury = new Injury { Name = "Sprained ankle", Occurred = day.AddDays(-2), ReturnDate = day.AddDays(10) };
        var five = Lineups.StartingFive(t, day);
        _out.WriteLine(string.Join(", ", five.Select((p, i) => $"{(Position)i}={Lineups.Label(p, t.Roster)}")));
        Assert.Equal(new[] { 1, 3, 2, 4 }, five.Take(4).Select(p => p.Id));
        // The replacement is the engine's own pick (a centre already starts, so the uncovered SF: C. Ndiaye), in Toure's slot.
        var engine = Lineups.Starters(t.DepthChart, Lineups.Dressed(t, day));
        var fill = Assert.Single(engine, p => !mine.Contains(p.Id));
        Assert.Equal(fill, five[4]);
    }

    [Fact]
    public void A_shared_surname_gets_its_initial()
    {
        var t = Senegal();
        Assert.Equal("Ibrahima Diouf", Lineups.Label(t.Roster[1], t.Roster));   // two "I. Diouf"s: the full name
        Assert.Equal("B. Okafor", Lineups.Label(t.Roster[4], t.Roster));
        Assert.Equal("Mbah", Lineups.Label(t.Roster[2], t.Roster));
        // Each label on the court is different.
        var five = Lineups.StartingFive(t, null);
        var labels = five.Select(p => Lineups.Label(p, t.Roster)).ToList();
        Assert.Equal(labels.Count, labels.Distinct().Count());
    }
}
