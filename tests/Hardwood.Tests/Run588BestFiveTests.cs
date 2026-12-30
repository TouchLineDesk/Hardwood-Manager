using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.World;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 588: a club's best men play the most (H998: the order was a hidden average, not the ability on the page), and a third-string man
/// no longer starts over a star because of his position (K113).</summary>
public class Run588BestFiveTests
{
    private readonly ITestOutputHelper _out;
    public Run588BestFiveTests(ITestOutputHelper output) => _out = output;

    private static Player Man(int id, Position pos, Position? second, int ability, int ratings = 12)
    {
        var p = new Player { Id = id, FirstName = "A", LastName = $"Man{id}", PrimaryPosition = pos, SecondaryPosition = second, CurrentAbility = ability, PotentialAbility = ability };
        foreach (Attr a in Enum.GetValues<Attr>()) p.Attributes[a] = ratings;
        return p;
    }

    private static Team Side(params Player[] men)
    {
        var t = new Team { Id = 901, City = "Test", Name = "Side", Abbreviation = "TST", Division = "X" };
        t.Roster.AddRange(men);
        return t;
    }

    [Fact]
    public void The_better_man_starts_even_when_the_hidden_average_says_otherwise()
    {
        // AEK, 2026: Papadakis PG 123 (average 12.1) sat behind Lyons PG 118 (12.3).
        var t = Side(Man(1, Position.PG, null, 118, 13), Man(2, Position.PG, null, 123, 12), Man(3, Position.SG, null, 110), Man(4, Position.SF, null, 110),
            Man(5, Position.PF, null, 110), Man(6, Position.C, null, 110), Man(7, Position.SG, null, 90), Man(8, Position.SF, null, 90), Man(9, Position.C, null, 90));
        Assert.Equal(2, Lineups.Dressed(t, null)[0].Id);
        var five = Lineups.StartingFive(t, null);
        Assert.Contains(five, p => p.Id == 2);
        Assert.DoesNotContain(five, p => p.Id == 1);
        // He plays the most, and the man behind him is the first off the bench.
        var chart = RotationViewModel.Suggest(t);
        Assert.Equal(36, chart.MinutesTargets[2]);
        Assert.Equal(24, chart.MinutesTargets[1]);
    }

    [Fact]
    public void A_third_string_man_makes_way_for_a_star_who_can_slide_over()
    {
        // San Antonio in the West Finals: a 56 started at forward with a 135 (SF/SG) on the bench.
        var five = Lineups.Starters(null, Lineups.BestFirst(new[] { Man(1, Position.PG, null, 139), Man(2, Position.SG, null, 126), Man(3, Position.SF, Position.SG, 140),
            Man(4, Position.SF, Position.SG, 135), Man(5, Position.PF, null, 56), Man(6, Position.C, null, 169), Man(7, Position.SG, null, 116) }).ToList());
        Assert.Contains(five, p => p.Id == 4);
        Assert.DoesNotContain(five, p => p.Id == 5);
    }

    [Fact]
    public void A_weak_centre_or_guard_stays_when_nobody_else_could_play_there()
    {
        // No forward can play centre, and no forward can bring the ball up: the weak men stay.
        var noBig = Lineups.Starters(null, Lineups.BestFirst(new[] { Man(1, Position.PG, null, 140), Man(2, Position.SG, null, 135), Man(3, Position.SF, null, 130),
            Man(4, Position.C, null, 60), Man(5, Position.SG, null, 125), Man(6, Position.PG, null, 120) }).ToList());
        Assert.Contains(noBig, p => p.Id == 4);
        var noGuard = Lineups.Starters(null, Lineups.BestFirst(new[] { Man(1, Position.SG, Position.PG, 75), Man(2, Position.PF, Position.SF, 138), Man(3, Position.C, Position.PF, 134),
            Man(4, Position.C, null, 117), Man(5, Position.C, Position.PF, 111), Man(6, Position.C, null, 108) }).ToList());   // Utah with its guards out
        Assert.Contains(noGuard, p => p.Id == 1);
    }

    [Fact]
    public void The_coachs_own_starters_never_move()
    {
        var men = new[] { Man(1, Position.PG, null, 140), Man(2, Position.SG, null, 135), Man(3, Position.SF, null, 60), Man(4, Position.PF, null, 130), Man(5, Position.C, null, 130), Man(6, Position.SF, null, 138) };
        var chart = new DepthChart { Starters = new() { 1, 2, 3, 4, 5 } };
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, Lineups.Starters(chart, Lineups.BestFirst(men).ToList()).Select(p => p.Id));
    }

    [Fact]
    public void A_stand_in_for_a_hurt_starter_suits_the_place_he_leaves_and_has_minutes()
    {
        // Review: a 120 shooting guard was started, and drawn, at centre for a hurt centre, with a 95 centre on the bench.
        var t = Side(Man(1, Position.PG, null, 140), Man(2, Position.SG, null, 135), Man(3, Position.SF, null, 130), Man(4, Position.PF, null, 130), Man(5, Position.C, null, 125),
            Man(6, Position.C, null, 95), Man(7, Position.SG, null, 120), Man(8, Position.PF, null, 118), Man(9, Position.SF, null, 90), Man(10, Position.PG, null, 88));
        var day = new DateOnly(2026, 11, 3);
        t.Roster[4].Injury = new Injury { Name = "Sprained ankle", Occurred = day.AddDays(-2), ReturnDate = day.AddDays(20) };
        t.DepthChart = new DepthChart { Starters = new() { 1, 2, 3, 4, 5 } };
        // The power forward can play centre, the guard can't, and nobody else moves.
        Assert.Equal(new[] { 1, 2, 3, 4, 8 }, Lineups.StartingFive(t, day).Select(p => p.Id));
        // A man the coach gave no minutes doesn't start over one who has some.
        t.DepthChart.MinutesTargets = new() { [1] = 36, [2] = 36, [3] = 34, [4] = 34, [5] = 30, [6] = 30, [7] = 40 };
        Assert.Equal(new[] { 1, 2, 3, 4, 6 }, Lineups.StartingFive(t, day).Select(p => p.Id));
    }

    [Fact]
    public void A_centre_you_look_at_would_start_over_a_forward_filling_in_there()
    {
        // The five has no centre but a 71 on the bench: a 130 centre starts as soon as he signs, and the finder says so.
        var t = Side(Man(1, Position.PG, null, 156), Man(2, Position.SG, null, 153), Man(3, Position.SF, null, 132), Man(4, Position.PF, null, 138), Man(5, Position.SG, null, 138),
            Man(6, Position.C, null, 71), Man(7, Position.SF, null, 80), Man(8, Position.PG, null, 75), Man(9, Position.PF, null, 70), Man(10, Position.SG, null, 70));
        Assert.DoesNotContain(Lineups.StartingFive(t, null), p => p.Id == 6);
        var target = Man(20, Position.C, null, 130);
        var fit = new Hardwood.Core.Season.TransferFit(t, 15, new DateOnly(2026, 11, 3)).For(target);
        Assert.Equal("Would start at C", fit.Text);
        t.Roster.Add(target);
        Assert.Contains(Lineups.StartingFive(t, null), p => p.Id == 20);

        // Boston: the point guard drawn at SG has the forward's second position behind him, so a 139 shooting guard wouldn't start.
        var bos = Side(Man(1, Position.PG, null, 147), Man(2, Position.PG, null, 146), Man(3, Position.SF, Position.SG, 155), Man(4, Position.PF, null, 143), Man(5, Position.C, null, 139),
            Man(6, Position.SF, null, 90), Man(7, Position.C, null, 90), Man(8, Position.PG, null, 80), Man(9, Position.SG, null, 80), Man(10, Position.PF, null, 70));
        var guard = Man(21, Position.SG, null, 139);
        string says = new Hardwood.Core.Season.TransferFit(bos, 15, new DateOnly(2026, 11, 3)).For(guard).Text;
        bos.Roster.Add(guard);
        Assert.Equal(Lineups.StartingFive(bos, null).Contains(guard), says.StartsWith("Would start"));
    }

    [Fact]
    public void Real_clubs_start_nobody_much_worse_than_a_man_on_the_bench_who_could_play()
    {
        // Critic #46's check: one to three guards or wings out at every NBA club, four cases a club. Before: 38 of 128 with
        // the critic's draw, 18 of 128 with this one, sat a man 25 better.
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026);
        var rng = new Rng(588);
        int cases = 0; var bad = new List<string>();
        foreach (var t in league.Teams)
            for (int k = 0; k < 4; k++)
            {
                var all = Lineups.BestFirst(t.Roster).ToList();
                var gone = all.Where(p => p.PrimaryPosition <= Position.SF).Take(6).Select(p => (p, at: rng.NextULong())).OrderBy(x => x.at).Take(1 + k % 3).Select(x => x.p).ToHashSet();
                var left = all.Where(p => !gone.Contains(p)).ToList();
                var five = Lineups.Starters(null, left);
                cases++;
                Assert.Contains(five, p => p.PrimaryPosition <= Position.SG || p.SecondaryPosition is Position.PG or Position.SG);
                int gap = left.Except(five).Max(p => p.CurrentAbility) - five.Min(p => p.CurrentAbility);
                if (gap >= 25) bad.Add($"{t.Abbreviation} {gap}: {string.Join(" ", five.Select(p => $"{p.PrimaryPosition}{p.CurrentAbility}"))}");
            }
        _out.WriteLine($"{bad.Count} of {cases}: {string.Join("; ", bad)}");
        Assert.True(bad.Count < 5, string.Join("; ", bad));
    }

    [Fact]
    public void A_clubs_best_man_plays_most_of_the_night()
    {
        // Hunt 128's kind of count (its own fixtures: 7 of 469 pro clubs, seed 128). With these fixtures the old order gave 4 of 531.
        var (nba, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(128, 2026);
        var sim = new GameSimulator();
        int clubs = 0; var sits = new List<string>();
        void League(List<Team> teams, Rules rules)
        {
            var played = teams.ToDictionary(t => t.Id, _ => (Games: 0, Seconds: 0.0));
            var best = teams.ToDictionary(t => t.Id, t => t.Roster.OrderByDescending(p => p.CurrentAbility).ThenByDescending(p => p.Overall).ThenBy(p => p.Id).First());
            for (int g = 0; g < 6; g++)
                for (int i = 0; i < teams.Count / 2; i++)
                {
                    var h = teams[(i + g) % teams.Count]; var a = teams[(teams.Count - 1 - i + g) % teams.Count];
                    if (h == a) continue;
                    var r = sim.Simulate(h, a, rules, (ulong)(588_000 + g * 100 + i));
                    foreach (var (t, b) in new[] { (h, r.Home), (a, r.Away) })
                        played[t.Id] = (played[t.Id].Games + 1, played[t.Id].Seconds + b.LineFor(best[t.Id]).Seconds);
                }
            foreach (var t in teams.Where(t => played[t.Id].Games > 0))
            {
                clubs++;
                double share = played[t.Id].Seconds / played[t.Id].Games / (rules.GameMinutes * 60.0);
                if (share < 0.5) sits.Add($"{t.Name} {best[t.Id].Name} {share:P0}");
            }
        }
        League(nba.Teams.ToList(), nba.Rules);
        foreach (var c in world.Competitions.Where(c => c.Plays && c.Clubs.Count >= 4)) League(c.Clubs.ToList(), c.Profile.Rules);
        _out.WriteLine($"{sits.Count} of {clubs}: {string.Join("; ", sits)}");
        Assert.True(clubs > 400);
        Assert.Empty(sits);
    }

    [Fact]
    public void The_suggested_rotation_is_the_engines_own()
    {
        // The five the engine starts, and the abler of two starters, or of two bench men, never plays less.
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026);
        foreach (var t in league.Teams)
        {
            var chart = RotationViewModel.Suggest(t);
            Assert.Equal(Lineups.StartingFive(t, null).Select(p => p.Id).OrderBy(i => i), chart.Starters.OrderBy(i => i));
            Assert.Equal(240, chart.MinutesTargets.Values.Sum());
            foreach (bool starts in new[] { true, false })
            {
                var byMinutes = chart.MinutesTargets.Where(k => chart.Starters.Contains(k.Key) == starts).OrderByDescending(k => k.Value)
                    .Select(k => t.Roster.First(p => p.Id == k.Key).CurrentAbility).ToList();
                Assert.Equal(byMinutes.OrderByDescending(x => x), byMinutes);
            }
        }
    }
}
