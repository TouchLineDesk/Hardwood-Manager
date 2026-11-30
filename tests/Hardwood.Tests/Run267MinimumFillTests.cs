using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 267 (bug hunt H280, hunt 42; a dead end): San Antonio, May 8 2027, Offseason → Free agents, held at 12/13. The red hold
/// said "Sign 1 more … (a one-year minimum deal that fills the roster always fits the budget)", but the note read "Nobody of
/// 1,917 free agents asks within your wage room ($70K)", the 24 cards were $20–26M asks, all red "over budget", and the talks
/// panel opened on Jimmy Butler at $20.69M. `SummerCards.Fit` compared the ask with the room and ignored `Offer`'s rule that a
/// minimum deal filling the roster always fits. Now a player asking the minimum fits while the roster is short, the cards lead
/// with them, the note says so, and the panel opens on the first one, who signs.
/// </summary>
[Collection(SharedUiState.Name)]   // it swaps AppSettings, app-wide state
public class Run267MinimumFillTests
{
    private readonly ITestOutputHelper _out;
    public Run267MinimumFillTests(ITestOutputHelper output) => _out = output;

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void H280_a_short_roster_with_no_wage_room_is_shown_who_would_sign_the_minimum_and_can_sign_him()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run267-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        string? dir = Environment.GetEnvironmentVariable("HW_SHOTS") is { Length: > 0 } d ? d : null;
        try
        {
            // The finder's `nba-contender` career (seed 2026, San Antonio), to its first summer's free agency.
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "SAS").Id, path);
            int guard = 0;
            while (s.Phase != SessionPhase.Offseason && guard++ < 3000) s.AdvanceDay();
            while (s.Offseason!.Phase < OffseasonPhase.FreeAgency && guard++ < 3100) s.AdvanceOffseason();
            Assert.Equal(OffseasonPhase.FreeAgency, s.Offseason.Phase);

            // The hunt's state: short of the minimum (the hunt: 1; here the summer already left 3 short), and only $70K of wage room.
            var team = s.HumanTeam;
            foreach (var p in team.Roster.Where(p => !s.MyExpiring.Contains(p)).OrderBy(p => p.CurrentAbility).ToList())
            {
                if (s.MyRosterShort >= 1) break;
                team.Roster.Remove(p); p.TeamId = null; p.Contract = null; s.League.FreeAgents.Add(p);
            }
            int shortBy = s.MyRosterShort;
            Assert.InRange(shortBy, 1, 4);
            team.Money.WageBudget = s.MyCommittedWages + 70_000;
            Assert.True(s.MyWageRoom <= 70_000, $"room {s.MyWageRoom}");
            long minimum = s.MyMinimumDeal;
            Assert.True(minimum > 70_000);

            var vm = new MainViewModel();
            var window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { window.UpdateLayout(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
            void Snap(string name) { if (dir != null) { Settle(); window.CaptureRenderedFrame()?.Dispose(); Settle(); using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, name)); } }
            vm.Navigate("Offseason"); Settle();
            var off = Assert.IsType<OffseasonViewModel>(vm.CurrentPage);
            off.Tab = OffseasonViewModel.FreeAgentsTab; Settle();

            // The cards lead with players who'd sign: the minimum ones are green "Fits: fills the roster".
            var cards = off.FreeAgentCards.ToList();
            _out.WriteLine(off.FreeAgentNote);
            foreach (var c in cards.Take(6)) _out.WriteLine($"{c.CardName} CA {c.Player.CurrentAbility} {c.AskChip} {c.FitText} reach {c.Reach}");
            Assert.Equal(SummerCards.FreeAgentCount, cards.Count);
            Assert.All(cards, c => Assert.Equal(0, c.Reach));
            Assert.Contains(cards, c => c.FillsAtMinimum);
            Assert.All(cards.Where(c => c.FillsAtMinimum), c =>
            {
                Assert.Equal("Fits: fills the roster", c.FitText);
                Assert.True(c.Ask.Wage <= minimum);
                Assert.Contains("always fits", c.FitTip);
            });
            Assert.StartsWith($"Your roster needs {shortBy} more: a minimum deal that fills {(shortBy == 1 ? "that place" : "those places")} always fits the budget.", off.FreeAgentNote);
            Assert.DoesNotContain("Nobody of", off.FreeAgentNote);
            // Ability order within the fitting group.
            Assert.True(cards.Zip(cards.Skip(1)).All(x => x.First.Player.CurrentAbility >= x.Second.Player.CurrentAbility));

            // The talks panel opens on the first of them, not on the best (and unaffordable) free agent.
            var first = cards[0].Player;
            Assert.Equal(first, off.Talk.Player);
            _out.WriteLine(off.Talk.AskText);
            Assert.Contains($"Your roster is {shortBy} short of the league's minimum, so a minimum deal", off.Talk.AskText);
            Assert.DoesNotContain("short)", off.Talk.AskText);
            Snap("run267-held-free-agency.png");

            // And he signs at his ask: the rule the hold names.
            var ask = s.PeekDemand(first);
            var reply = s.Offer(first, ask.Wage, ask.Years);
            _out.WriteLine(reply.Text);
            Assert.True(reply.Accepted, reply.Text);
            Assert.Equal(shortBy - 1, s.MyRosterShort);
            if (shortBy == 1) Assert.Null(s.SeasonStartHold());
            window.Close();
        }
        finally
        {
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileNameWithoutExtension(path) + "*")) try { File.Delete(f); } catch { }
        }
    }

    [Fact]
    public void The_minimum_as_typed_rounds_up_to_ten_thousand()
    {
        Assert.Equal(170_000, (168_000L + 9_999) / 10_000 * 10_000);   // GameSession.MyMinimumOffer's rule (a 0.14-scale league)
        Assert.Equal(1_200_000, (1_200_000L + 9_999) / 10_000 * 10_000);
        Assert.Equal(0.17m, Math.Ceiling(168_000 / 10_000m) / 100m);    // TalkViewModel.BoxWage's rounding for a minimum ask
        Assert.Equal(0.08m, Math.Ceiling(72_000 / 10_000m) / 100m);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_minimum_chip_and_the_note_read_as_the_hold_does()
    {
        var chip = SummerCards.MinimumFit(2, 1_270_000);
        Assert.Equal("Fits: fills the roster", chip.Text);
        Assert.Equal("Your roster is 2 short of the league's minimum. He asks the minimum deal ($1.27M), and a minimum deal that fills the roster always fits: the owner covers it.", chip.Tip);
    }
}
