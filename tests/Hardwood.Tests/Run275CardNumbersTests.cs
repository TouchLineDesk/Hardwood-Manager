using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// Run 275, Danny's Dec 1 play-test note (`danny-playtest-dec1-roster-cards`): "roster cards need to tell me current and potential
/// ability". Every collector card's front carries two labelled badges: CA (current ability) and PA (potential), the same as the
/// Roster table's columns: CA exact (#119), PA exact for everyone (run 289; it was a scouting range for a college player, CP3).
/// </summary>
[Collection(SharedUiState.Name)]   // it swaps AppSettings and the card's static hooks, app-wide state
public class Run275CardNumbersTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]   // text measuring needs the font manager
    public void Badge_values_fit_their_badge_at_every_card_size()
    {
        var tf = new Typeface("Inter", FontStyle.Normal, FontWeight.Black);
        foreach (double bw in new[] { 34.0, 40.0, 47.2 })            // compact, Roster (180 px), Player page (236 px)
            foreach (var v in new[] { "99", "185", "118-126", "75-193" })
            {
                double width = PlayerCard.BadgeWidth(v, bw, small: bw < 36);
                double size = PlayerCard.FitSize(v, tf, width * 0.48, width - 6);
                var t = new FormattedText(v, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, size, Brushes.White);
                Assert.True(t.Width <= width - 6 + 0.5, $"{v} at {bw}: {t.Width:F1} px");
                Assert.True(size >= (bw < 36 ? 9 : 12) - 0.6, $"{v} at {bw}: {size:F1} pt is too small to read");
                if (v.Length <= 3) Assert.Equal(bw, width);   // a plain number keeps the card's badge
            }
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void College_and_pro_roster_cards_show_CA_and_PA()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        var dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR");
        MainWindow? window = null;
        try
        {
            // A college career: CA and PA exact (run 289), the same as the Roster table's.
            var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
            int id = world.College!.Programs.First(p => p.FullName.StartsWith("Miami (FL)")).Id;
            var s = GameSession.NewGame(2026, id, Path.Combine(Path.GetTempPath(), $"hw-run275-{Guid.NewGuid():N}.hwsave"));
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
            window.Show();
            vm.AttachSession(s);
            var w = window;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }

            vm.Navigate("Roster"); Settle();
            var roster = (RosterViewModel)vm.CurrentPage!;
            Assert.True(roster.CardView, "the Roster page opens on its cards");
            Assert.NotEmpty(roster.Rows);
            foreach (var r in roster.Rows)
            {
                var (ca, pa) = PlayerCard.Numbers(r.Player, r.Knowledge);
                Assert.Equal(r.CA, ca.ToString());   // the card and the table agree
                Assert.Equal(r.PA, pa.ToString());
                Assert.True(pa.High >= ca.Low, $"{r.Player.Name}: PA {pa} below CA {ca}");
            }
            Assert.All(roster.Rows, r => Assert.Equal(r.Player.PotentialAbility.ToString(), PlayerCard.Numbers(r.Player, r.Knowledge).Pa.ToString()));
            if (!string.IsNullOrEmpty(dir)) Shot(w, Path.Combine(dir, "run275-college-roster-cards.png"));

            // The player page's big card: no "POT" foot repeating the badge.
            vm.ShowPlayer(s.HumanTeam.Roster[0]); Settle();
            Assert.Null(((PlayerViewModel)vm.CurrentPage!).CardFooter);
            if (!string.IsNullOrEmpty(dir)) Shot(w, Path.Combine(dir, "run275-college-player-card.png"));

            // A pro (an NBA roster seen from the college career): exact numbers (#119).
            var pro = s.League.Teams[0].Roster.OrderByDescending(p => p.CurrentAbility).First();
            var (pca, ppa) = PlayerCard.Numbers(pro, 1.0);
            Assert.Equal(pro.CurrentAbility.ToString(), pca.ToString());
            Assert.Equal(pro.PotentialAbility.ToString(), ppa.ToString());
            // Review (Low): the Team page's table and its cards agree too, for a pro club and for your college program.
            foreach (var club in new[] { s.League.Teams[0], s.HumanTeam })
            {
                vm.ShowTeam(club); Settle();
                var team = (TeamViewModel)vm.CurrentPage!;
                Assert.NotEmpty(team.Players);
                foreach (var r in team.Players)
                {
                    var (tca, tpa) = PlayerCard.Numbers(r.Player, r.Knowledge);
                    Assert.Equal(r.CA, tca.ToString());
                    Assert.Equal(r.PA, tpa.ToString());
                }
            }
            vm.ShowTeam(s.League.Teams[0]); Settle();
            if (!string.IsNullOrEmpty(dir)) Shot(w, Path.Combine(dir, "run275-pro-team-cards.png"));
        }
        finally
        {
            window?.Close();
            PlayerCard.CollegePotential = null;
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
        }
    }

    [Fact]
    public void The_default_foot_says_how_much_room_is_left()
    {
        var p = new Hardwood.Core.Model.Player { FirstName = "A", LastName = "B", CurrentAbility = 120, PotentialAbility = 150 };
        Assert.Equal("Room to grow: +30", PlayerCard.FootLine(p, 1.0));
        p.PotentialAbility = 120;
        Assert.Equal("At his ceiling", PlayerCard.FootLine(p, 1.0));
    }

    private static void Shot(Window w, string path)
    {
        using var frame = w.CaptureRenderedFrame();
        frame?.Save(path);
    }
}
