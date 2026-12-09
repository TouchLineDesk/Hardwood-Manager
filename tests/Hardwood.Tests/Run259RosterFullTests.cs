using Avalonia.Headless;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// H263 (run 259, the quality block's first dead end): with a full roster the summer's Free agents read "None of the best
/// 24 of 1,900 free agents will talk to you now (hover a card's chip for why)", every card said "Roster full" and Make offer
/// was greyed, with nothing to press. Seen on the bug finder's `bottom` career (seed 9, Anchorage, tier 5, May 9 2027),
/// the G League's Portland Kestrels and hunt 35. H261: the header's "roster 14 under contract" disagreed with "roster full".
/// </summary>
[Collection(SharedUiState.Name)]
public class Run259RosterFullTests
{
    private readonly ITestOutputHelper _out;
    public Run259RosterFullTests(ITestOutputHelper output) => _out = output;

    /// <summary>The finder's `bottom` career: seed 9, the weakest tier-5 club, played to its first summer.</summary>
    private static GameSession BottomSummer()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(9);
        int teamId = world[UsaPyramid.Tier5].Clubs.OrderBy(t => QuickSim.Strength(t)).First().Id;
        var s = GameSession.NewGame(9, teamId, null);
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && guard++ < 700) s.AdvanceDay();
        Assert.Equal(SessionPhase.Offseason, s.Phase);
        return s;
    }

    /// <summary>Fill the roster to its maximum with minimum-deal players, as the hunt's careers had it.</summary>
    private static void Fill(GameSession s)
    {
        int id = 9_000_000;
        while (s.HumanTeam.Roster.Count < s.MyRosterMax)
            s.HumanTeam.Roster.Add(new Player
            {
                Id = id++, FirstName = "Filler", LastName = id.ToString(), CurrentAbility = 40, PotentialAbility = 45,
                BirthDate = new DateOnly(2000, 1, 1), TeamId = s.HumanTeam.Id,
                Contract = new Contract { Salary = 30_000, Years = 2, StartSeason = s.League.Season },
            });
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void H263_a_full_roster_says_so_with_the_way_out_and_still_shows_who_would_come()
    {
        var s = BottomSummer();
        _out.WriteLine($"{s.HumanTeam.FullName} ({s.HumanLeagueName}) {s.Today:MMM d yyyy}: roster {s.HumanTeam.Roster.Count}/{s.MyRosterMax}, room {s.MyWageRoom}, free agents {s.League.FreeAgents.Count}");
        Fill(s);
        Assert.True(s.RosterFull);
        var reason = s.RosterFullReason!;
        Assert.StartsWith($"Your roster is full ({s.HumanTeam.Roster.Count}/{s.MyRosterMax}", reason);
        Assert.Contains("Release someone first", reason);

        // The page: a banner with the reason and a button that goes to Your roster, where Release is.
        var shell = new MainViewModel();
        shell.AttachSession(s);
        var vm = new OffseasonViewModel(shell);
        vm.Refresh();
        Assert.True(vm.HasRosterFullNote);
        Assert.Equal(reason, vm.RosterFullNote);
        vm.Tab = 1;
        vm.GoToRosterCommand.Execute(null);
        Assert.Equal(OffseasonViewModel.RosterTab, vm.Tab);

        // The cards are judged as if there were a free place: those who'd come and fit the budget lead, best first,
        // and the note no longer says nobody will talk.
        var cards = vm.FreeAgentCards.ToList();
        Assert.NotEmpty(cards);
        foreach (var c in cards.Take(6)) _out.WriteLine($"{c.Player.Name} CA {c.Player.CurrentAbility}: {c.FitText} / {c.FitTip} (reach {c.Reach})");
        _out.WriteLine(vm.FreeAgentNote);
        Assert.DoesNotContain("will talk to you now", vm.FreeAgentNote);
        Assert.Contains(cards, c => c.RosterBlocked && c.Reach == 0);
        Assert.Equal(0, cards[0].Reach);
        Assert.All(cards.Where(c => c.RosterBlocked), c => Assert.Contains(c.FitText, new[] { "Fits once room", "Over budget" }));
        Assert.All(cards.Where(c => c.RosterBlocked && c.Reach == 0), c => Assert.Contains("Once you have room, his ask fits your budget", c.FitTip));
        Assert.StartsWith("Until then you can't make offers.", vm.FreeAgentNote);

        // H261: the header counts the same players the roster-full check does.
        Assert.Contains($"roster {s.HumanTeam.Roster.Count}/{s.MyRosterMax}", vm.CapText);

        // HW_SHOTS=<dir>: the page at 1280 px, for the run's screenshot check.
        if (Environment.GetEnvironmentVariable("HW_SHOTS") is { Length: > 0 } dir)
        {
            Directory.CreateDirectory(dir);
            var window = new Hardwood.Desktop.Views.MainWindow { DataContext = shell, Width = 1280, Height = 800 };
            window.Show();
            shell.Navigate("Offseason");
            if (shell.CurrentPage is OffseasonViewModel page) { page.Refresh(); page.Tab = 1; }
            window.UpdateLayout();
            using (var frame = window.CaptureRenderedFrame()) frame?.Save(Path.Combine(dir, "run259-roster-full.png"));
            window.Close();
        }

        // Release one: the banner goes and the best affordable player can be talked to again.
        var cut = s.HumanTeam.Roster.Last();
        s.HumanTeam.Roster.Remove(cut);
        vm.Refresh();
        Assert.False(s.RosterFull);
        Assert.False(vm.HasRosterFullNote);
        Assert.DoesNotContain(vm.FreeAgentCards, c => c.RosterBlocked);
        var best = cards.First(c => c.RosterBlocked && c.Reach == 0).Player;
        Assert.Null(s.CannotTalk(best));
    }

    [Fact]
    public void H261_the_header_names_the_players_whose_deals_are_up()
    {
        Assert.Equal("roster 15/15 (13 under contract, 2 with deals up) (needs 11-15)", OffseasonViewModel.RosterCount(15, 2, 11, 15));
        Assert.Equal("roster 14/15 (needs 11-15)", OffseasonViewModel.RosterCount(14, 0, 11, 15));
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void H263_cards_note_for_a_full_roster()
    {
        static FreeAgentRow Row(int id, long ask, int reach, bool blocked) => new()
        {
            Player = new Player { Id = id, FirstName = "P", LastName = id.ToString(), CurrentAbility = 150 - id, PotentialAbility = 150, BirthDate = new DateOnly(2000, 1, 1) },
            Ask = new ContractDemand(ask, 2), Reach = reach, RosterBlocked = blocked,
        };
        var rows = Enumerable.Range(0, 10).Select(i => Row(i, 20_000_000, 2, false))
            .Concat(Enumerable.Range(10, 30).Select(i => Row(i, 500_000, 0, true))).ToList();
        var cards = SummerCards.WithinReach(rows).ToList();
        Assert.All(cards, c => Assert.True(c.RosterBlocked));
        Assert.StartsWith("Until then you can't make offers. These 24 would come and fit your wage room ($2.30M) once you have room, best first",
            SummerCards.CardsNote(cards, 1_900, 2_300_000));
        var dear = Enumerable.Range(0, 24).Select(i => Row(i, 15_000_000, 1, true)).ToList();
        Assert.StartsWith("Until then you can't make offers, and none of the best 24 of 1,900 who'd come asks within your wage room ($2.30M)",
            SummerCards.CardsNote(dear, 1_900, 2_300_000));
    }
}
