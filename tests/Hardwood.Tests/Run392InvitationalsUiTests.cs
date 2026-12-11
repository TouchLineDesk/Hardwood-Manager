using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Core.College;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 392 (I1), on screen: the Invitationals hub, an event's Field &amp; bids and the bid dialog, as drawn, for a
/// college coach at 1480, 1280 and 1280 at 130%. Bidding closed in the autumn; open on Apr 20, a bid and a backup.</summary>
[Collection(SharedUiState.Name)]
public class Run392InvitationalsUiTests
{
    private readonly ITestOutputHelper _out;
    public Run392InvitationalsUiTests(ITestOutputHelper o) => _out = o;

    private static void SetToday(GameSession s, DateOnly d) =>
        typeof(GameSession).GetProperty(nameof(GameSession.Today))!.SetValue(s, d);

    [AvaloniaFact]
    public void The_hub_the_event_page_and_the_bid_dialog_work_and_fit()
    {
        var report = Environment.GetEnvironmentVariable("HW_LAYOUT_REPORT");
        var path = Path.Combine(Path.GetTempPath(), $"hw-run392ui-{Guid.NewGuid():N}.save");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "2026";
            start.PlayLeague = "College basketball";
            start.SelectedTeam = start.Teams.First(t => t.Team.City == "Wake Forest");
            start.NewGame();
            var s = vm.Session!;
            vm.AfterTick();
            Assert.True(vm.Nav.Single(n => n.Name == "Invitationals").IsVisible);

            // The autumn: this season's fields are set; nothing to bid on.
            vm.Navigate("Invitationals");
            var page = (InvitationalsViewModel)vm.CurrentPage!;
            Assert.True(page.IsOpen);
            Assert.Equal(10, page.Cards.Count);
            Assert.Contains("fields set", page.StatusLine);
            Assert.DoesNotContain(page.Cards, k => k.CanBid);
            page.Filters.Single(f => f.Label.StartsWith("My bids")).Go.Execute(null);
            Assert.Empty(page.Cards);
            Assert.Contains("No bids from you", page.CardsEmpty);
            page.Filters.Single(f => f.Label.StartsWith("All")).Go.Execute(null);
            Assert.Equal("", page.CardsEmpty);
            Check("autumn hub");

            // Apr 20: bidding is open. A bracket bid, then a second bracket as the backup, then a showcase.
            SetToday(s, new DateOnly(2027, 4, 20));
            page.Refresh();
            Assert.Contains("bidding open", page.StatusLine);
            var first = page.Cards.First(k => k.CanBid && k.Event.IsBracket);
            first.Bid.Execute(null);
            Assert.True(page.ShowBid);
            Assert.False(page.HasSlotChoice);
            Assert.True(page.CanSend, page.SendTip);
            Check("bid dialog");
            page.SendBidCommand.Execute(null);
            Assert.False(page.ShowBid);
            _out.WriteLine(page.Message);
            var mine = s.World.College!.MyBids(s.HumanTeam.Id, 2027);
            Assert.Single(mine);
            Assert.Equal(BidStatus.Pending, mine[0].Status);
            Assert.Equal("Pending", page.Tiles.Single(t => t.Label == "BRACKET SLOT").Value);

            var second = page.Cards.FirstOrDefault(k => k.CanBid && k.Event.IsBracket);
            if (second == null)
            {
                // A pending bracket bid leaves the other brackets open for a backup.
                Assert.Fail("No second bracket to bid for: " + string.Join("; ", page.Cards.Where(k => k.Event.IsBracket).Select(k => $"{k.Name} {k.Status}")));
            }
            second!.Bid.Execute(null);
            Assert.True(page.HasSlotChoice);
            Assert.Equal("Send as backup bid", page.SendText);
            Check("bid dialog, backup");
            page.SendBidCommand.Execute(null);
            Assert.Equal(BidStatus.Queued, s.World.College!.MyBids(s.HumanTeam.Id, 2027).Single(b => b.Event == second.Event.Key).Status);

            // The event page: Field & bids, with you in it.
            page.Cards.First(k => k.Event.Key == first.Event.Key).Details.Execute(null);
            Assert.True(page.ShowEvent);
            Assert.Contains(page.FieldRows, r => r.Mine && r.Status == "Pending");
            Assert.Equal("Withdraw bid", page.ChangeBidText);
            Assert.All(page.EventTabs, t => Assert.True(t.Enabled)); // run 393: the bracket, past champions and rules are built
            Check("event page");
            page.BackToHubCommand.Execute(null);
            Assert.True(page.ShowHub);

            // Withdrawn: the backup goes out today.
            page.Cards.First(k => k.Event.Key == first.Event.Key).Details.Execute(null);
            page.ChangeBidCommand.Execute(null);
            var now = s.World.College!.MyBids(s.HumanTeam.Id, 2027);
            Assert.DoesNotContain(now, b => b.Event == first.Event.Key);
            Assert.Equal(BidStatus.Pending, now.Single(b => b.Event == second.Event.Key).Status);
            page.BackToHubCommand.Execute(null);
            Check("hub with bids");

            void Check(string what)
            {
                foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
                {
                    window.Width = w; window.ApplyScale(scale);
                    Settle(window);
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{w}px {scale:0.0}x {what} | {p}");
                    Snap(window, $"run392-{what.Replace(' ', '-').Replace(",", "")}-{w}-{scale * 100:0}");
                }
                window.Width = 1480; window.ApplyScale(1.0); Settle(window);
            }
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
        foreach (var p in problems) _out.WriteLine(p);
        if (report is { Length: > 0 }) File.AppendAllLines(report, problems);
        Assert.Empty(problems);
    }

    private static void Settle(MainWindow window)
    {
        for (int i = 0; i < 3; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
    }

    private static void Snap(MainWindow window, string name)
    {
        Settle(window);
        if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is not { Length: > 0 } shots) return;
        Directory.CreateDirectory(shots);
        using var frame = window.CaptureRenderedFrame();
        frame?.Save(Path.Combine(shots, $"{name}.png"));
    }
}
