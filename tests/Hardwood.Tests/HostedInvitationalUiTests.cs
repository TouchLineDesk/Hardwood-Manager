using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Hardwood.Core.College;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Invitationals I3 on screen: the host-your-own panel unlocks, the event builder (crest or uploaded logo, colours with the
/// contrast check, slot, venue, format, entry and money, invitations, the live projection) saves the event, and the hub and the
/// event page show it; at 1480, 1280 and 1280 at 130%.</summary>
[Collection(SharedUiState.Name)]
public class HostedInvitationalUiTests
{
    private readonly ITestOutputHelper _out;
    public HostedInvitationalUiTests(ITestOutputHelper o) => _out = o;

    [AvaloniaFact]
    public void The_event_builder_unlocks_builds_and_fits()
    {
        var report = Environment.GetEnvironmentVariable("HW_LAYOUT_REPORT");
        var path = Path.Combine(Path.GetTempPath(), $"hw-hostui-{Guid.NewGuid():N}.save");
        var folder = Path.Combine(Path.GetTempPath(), $"hw-hostui-{Guid.NewGuid():N}");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; var oldFolder = StartViewModel.FolderOverride;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        StartViewModel.FolderOverride = folder;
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
            var c = s.World.College!;
            vm.AfterTick();

            // Locked below prestige 70 and $750K: the button says why.
            c.Prestige[s.HumanTeam.Id] = 60;
            s.HumanTeam.Money.Program.Fund = 100_000;
            vm.Navigate("Invitationals");
            var page = Assert.IsType<InvitationalsViewModel>(vm.CurrentPage);
            Assert.False(page.CanHost);
            Assert.Contains("prestige 70", page.HostButtonTip);
            c.Prestige[s.HumanTeam.Id] = 74;
            s.HumanTeam.Money.Program.Fund = 900_000;
            page.Refresh();
            Assert.True(page.CanHost);

            page.OpenBuilderCommand.Execute(null);
            Assert.True(page.ShowBuilder);
            Assert.True(page.ShowLayer);
            Assert.Equal(12, page.SymbolPicks.Count);
            Assert.Equal(5, page.ShapePicks.Count);
            Assert.Equal(20, page.MainPicks.Count);
            Assert.False(page.FormatPicks.Single(f => f.Key == "12").Enabled);
            page.BuilderName = "Tobacco Road Tip-Off";
            page.ShapePicks.Single(p => p.Key == "shield").Go.Execute(null);
            page.SymbolPicks.Single(p => p.Key == "flame").Go.Execute(null);
            page.MainPicks.Single(p => p.Key == "#7A1F2B").Go.Execute(null);
            page.TrimPicks.Single(p => p.Key == "#7A1F2B").Go.Execute(null);
            Assert.Contains("fades", page.ContrastLine);
            page.TrimHue = 45;
            Assert.DoesNotContain("fades", page.ContrastLine);
            page.SetHex(true, "0e3b7a");
            Assert.Equal("#0E3B7A", page.Spec.Main);
            page.FormatPicks.Single(f => f.Key == "8").Go.Execute(null);
            page.VenuePicks.Single(v => v.Label == "Home arena").Go.Execute(null);
            page.Step("fee", 1); page.Step("ticket", 1);
            string before = page.NetLine;
            page.InvitePicks[0].Go.Execute(null);
            page.InvitePicks[1].Go.Execute(null);
            Assert.Equal(2, page.Spec.Invites.Count);
            _out.WriteLine($"{page.BidsLine} · {page.NetLine} · {string.Join(" | ", page.MoneyLines.Select(m => $"{m.Label} {m.Value}"))}");
            Assert.True(page.CanSaveHost);
            Check("builder");

            // A logo: SVG is turned away with the reason; a PNG is copied into the careers folder.
            Assert.Contains("PNG", page.UseLogo(Path.Combine(folder, "x.svg")));
            Directory.CreateDirectory(folder);
            var png = Path.Combine(folder, "my-logo.png");
            using (var rtb = new RenderTargetBitmap(new PixelSize(64, 64)))
            {
                using (var ctx = rtb.CreateDrawingContext()) ctx.DrawEllipse(Brushes.Orange, null, new Point(32, 32), 28, 28);
                rtb.Save(png);
            }
            Assert.Null(page.UseLogo(png));
            Assert.True(page.HasLogo);
            Assert.True(File.Exists(Path.Combine(InvitationalsViewModel.LogoFolder, page.Spec.Logo!)));
            Check("builder logo");

            page.SaveHostCommand.Execute(null);
            Assert.False(page.ShowBuilder);
            _out.WriteLine(page.Message);
            var own = c.OwnEvent(c.Season.Year + 1);
            Assert.NotNull(own);
            Assert.Equal("Tobacco Road Tip-Off", own!.Name);
            Assert.Contains("Edit", page.HostButtonText);

            // The hub and the event page next season (bidding open): the own card first; its page says you're the host.
            int guard = 0;
            var open = CollegeWorld.BidsOpen(c.Season.Year + 1).AddDays(60);
            while (s.Today < open && guard++ < 400) s.AdvanceDay();
            vm.AfterTick();
            vm.Navigate("Invitationals");
            page = (InvitationalsViewModel)vm.CurrentPage!;
            Assert.True(page.Cards[0].Event.IsOwn);
            _out.WriteLine(page.Cards[0].Status);
            Check("hub");
            page.OpenEvent(page.Cards[0].Event);
            Assert.Equal("Edit event", page.ChangeBidText);
            var waiting = page.FieldRows.FirstOrDefault(r => r.CanAnswer);
            if (waiting != null) { waiting.Accept!.Execute(null); Assert.Contains(page.FieldRows, r => r.Name == waiting.Name && r.Status == "Accepted"); }
            Check("own field");
            page.EventTabs[3].Go.Execute(null);
            Assert.Contains(page.RuleRows, r => r.Label == "BIDS" && r.Text.Contains("you answer each one"));
            Check("own rules");
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; StartViewModel.FolderOverride = oldFolder;
            try { File.Delete(path); Directory.Delete(folder, true); } catch { }
        }
        foreach (var p in problems) _out.WriteLine(p);
        if (report is { Length: > 0 }) File.AppendAllLines(report, problems);
        Assert.Empty(problems);

        void Check(string what)
        {
            foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
            {
                window!.Width = w; window.ApplyScale(scale);
                Settle(window);
                foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{w}px {scale:0.0}x {what} | {p}");
                Snap(window, $"host-{what.Replace(' ', '-')}-{w}-{scale * 100:0}");
            }
            window!.Width = 1480; window.ApplyScale(1.0); Settle(window);
        }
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
