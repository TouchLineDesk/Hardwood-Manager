using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// H269 (hunt 40, run 263): a club that finished third in its division (the Aces at 19-63) plays the third-place tournament
/// (D33), but the top bar read "Playoffs · First Round · Series vs CHI: 0-0" while the Board said it had missed the
/// playoffs. The top bar now names the tournament and the club's round, and the arena's floor, boards and table say
/// "THIRD-PLACE TOURNAMENT" instead of "PLAYOFFS".
/// </summary>
[Collection(SharedUiState.Name)]
public class Run263ThirdPlaceLabelTests
{
    private readonly ITestOutputHelper _out;
    public Run263ThirdPlaceLabelTests(ITestOutputHelper o) => _out = o;

    private static string PhaseLine(GameSession s)
    {
        var vm = new MainViewModel();
        vm.AttachSession(s);
        return vm.PhaseText;
    }

    [Fact]
    public void The_arena_names_the_third_place_tournament()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        Team a = probe.Teams[0], b = probe.Teams[1];
        var semis = Hardwood.Core.College.ArenaDress.ForPro(a, b, "NABL", new Series { Round = Postseason.ThirdSemis, Higher = a, Lower = b, WinsNeeded = 2 });
        _out.WriteLine($"{semis.Sideline} | {semis.BoardLine} | {semis.TableText}");
        Assert.StartsWith("NABL THIRD-PLACE TOURNAMENT · SEMI-FINALS · GAME", semis.Sideline);
        Assert.DoesNotContain("PLAYOFFS", semis.Sideline + semis.BoardLine + semis.TableText);
        Assert.Equal("NABL THIRD-PLACE TOURNAMENT", semis.TableText);
        // The title bracket is unchanged.
        var title = Hardwood.Core.College.ArenaDress.ForPro(a, b, "NABL", new Series { Round = "East Conference Semifinals", Higher = a, Lower = b, WinsNeeded = 4 });
        Assert.StartsWith("NABL PLAYOFFS · EAST CONFERENCE SEMIFINALS · GAME", title.Sideline);
        Assert.Equal("NABL PLAYOFFS", title.TableText);
        Assert.Equal("semi-finals", MainViewModel.ThirdPlaceRound(Postseason.ThirdSemis));
        Assert.Equal("final", MainViewModel.ThirdPlaceRound(Postseason.ThirdFinal));
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void A_third_placed_club_is_told_it_is_in_the_third_place_tournament()
    {
        // Find a club that finishes third in its division on this seed, then coach it.
        var (probeWorld, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var probe = GameSession.NewGame(2026, probeWorld.Teams.First(t => t.Abbreviation == "BOS").Id, null);
        int guard = 0;
        while (probe.Phase != SessionPhase.Postseason && guard++ < 400) probe.AdvanceDay();
        Assert.Equal(SessionPhase.Postseason, probe.Phase);
        var thirds = probe.Postseason!.Series.Where(x => x.Round == Postseason.ThirdQuarters).SelectMany(x => new[] { x.Higher, x.Lower }).Select(t => t.Abbreviation).ToList();
        _out.WriteLine("Third-placed: " + string.Join(", ", thirds));
        Assert.Equal(8, thirds.Count);

        GameSession? s = null;
        foreach (var abbr in thirds)
        {
            var (w, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
            var c = GameSession.NewGame(2026, w.Teams.First(t => t.Abbreviation == abbr).Id, null);
            guard = 0;
            while (c.Phase != SessionPhase.Postseason && guard++ < 400) c.AdvanceDay();
            if (c.HumanSeries is { } hs && Postseason.IsThirdPlace(hs.Round)) { s = c; break; }
            _out.WriteLine($"{abbr}: not third with a human coach ({c.HumanSeries?.Round ?? "no series"})");
        }
        Assert.NotNull(s);
        _out.WriteLine($"{s!.HumanTeam.FullName} {s.MyRecord.Wins}-{s.MyRecord.Losses}");

        var first = PhaseLine(s);
        _out.WriteLine($"{s.Today:MMM d}: {first}");
        Assert.Equal("Third-place tournament · quarter-finals", first);
        Assert.DoesNotContain("Playoffs", first);

        // Through the tournament: every line names it, and never the playoffs.
        var seen = new List<string> { first };
        guard = 0;
        while (s.Phase == SessionPhase.Postseason && guard++ < 80)
        {
            s.AdvanceDay();
            if (s.Phase != SessionPhase.Postseason) break;
            var line = PhaseLine(s);
            if (line != seen[^1]) { seen.Add(line); _out.WriteLine($"{s.Today:MMM d}: {line}"); }
            if (s.HumanSeries is { } hs && Postseason.IsThirdPlace(hs.Round)) Assert.StartsWith("Third-place tournament · ", line);
        }
        Assert.Contains(seen, l => l.Contains("out in the") || l.EndsWith("winners"));
    }

    [Fact]
    public void A_lower_tier_club_in_its_third_place_tournament_is_told_so()
    {
        var (w, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var s = GameSession.NewGame(2026, w.Teams.First(t => t.Abbreviation == "BOS").Id, null);
        int me = s.HumanTeam.Id;
        var cs = new Hardwood.Core.World.CompetitionSeason();
        Assert.Null(MainViewModel.ThirdPlaceLeagueLine(s, cs));
        var q = new Hardwood.Core.World.SeriesState { Round = Postseason.ThirdQuarters, HighId = me, LowId = me + 1000, BestOf = 3 };
        cs.Series.Add(q);
        Assert.Equal("third-place quarter-finals", MainViewModel.ThirdPlaceLeagueLine(s, cs));
        q.HighWins = 2;
        Assert.Equal("through to the third-place semi-finals", MainViewModel.ThirdPlaceLeagueLine(s, cs));
        cs.Series.Add(new Hardwood.Core.World.SeriesState { Round = Postseason.ThirdFinal, HighId = me + 1001, LowId = me, BestOf = 3, LowWins = 2 });
        Assert.Equal("third-place winners", MainViewModel.ThirdPlaceLeagueLine(s, cs));
        cs.Series[^1].LowWins = 0; cs.Series[^1].HighWins = 2;
        Assert.Equal("out in the third-place final", MainViewModel.ThirdPlaceLeagueLine(s, cs));
        // A title-bracket series isn't the third-place tournament.
        cs.Series.Add(new Hardwood.Core.World.SeriesState { Round = "Conference Semi-finals", HighId = me, LowId = me + 2, BestOf = 5 });
        Assert.Null(MainViewModel.ThirdPlaceLeagueLine(s, cs));
    }
}
