using Avalonia.Headless;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;
using static Hardwood.Core.Season.DeadlineDay;

namespace Hardwood.Tests;

/// <summary>
/// Run 521 (broadcast package item 5; Danny's canvas board "Trade deadline day"): the January window's deadline board on the
/// Transactions page: the countdown to Jan 31, the newest deal as the TRANSFER ALERT card with both sides and a take, and the
/// deals-done rail. Read from the career's transfer log.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run521DeadlineDayTests
{
    private readonly ITestOutputHelper _out;
    public Run521DeadlineDayTests(ITestOutputHelper output) => _out = output;

    private static Team Club(int id, string city, string name = "Club") => new() { Id = id, City = city, Name = name, Abbreviation = city[..3].ToUpperInvariant(), Division = "D" };
    private static TransferRecord Rec(int day, int player, int from, int to, long fee, int oldRank = 0, int newRank = 0, int month = 1, int year = 2027) =>
        new(new DateOnly(year, month, day), player, $"P N{player}", from, $"From{from}", to, $"To{to}", fee, oldRank, newRank);

    [Fact]
    public void The_countdown_reads_the_window()
    {
        Assert.Equal((Stage.Before, 17), Where(2027, new DateOnly(2026, 12, 15)));
        Assert.Equal((Stage.Open, 16), Where(2027, new DateOnly(2027, 1, 15)));
        Assert.Equal((Stage.Open, 1), Where(2027, new DateOnly(2027, 1, 30)));
        Assert.Equal((Stage.Day, 0), Where(2027, new DateOnly(2027, 1, 31)));
        Assert.Equal((Stage.Shut, 0), Where(2027, new DateOnly(2027, 2, 1)));
        Board B(DateOnly d) => Read(2027, d, Array.Empty<TransferRecord>(), _ => null, _ => null, null, new HashSet<int>());
        Assert.Equal("OPENS IN 17 DAYS", Countdown(B(new DateOnly(2026, 12, 15))));
        Assert.Equal("1 DAY LEFT", Countdown(B(new DateOnly(2027, 1, 30))));
        Assert.Equal("SHUTS TONIGHT", Countdown(B(new DateOnly(2027, 1, 31))));
        Assert.Equal("WINDOW SHUT", Countdown(B(new DateOnly(2027, 3, 2))));
    }

    [Fact]
    public void The_window_deals_newest_first_and_the_card_goes_to_yours_then_your_league_then_the_fee()
    {
        var clubs = new[] { Club(1, "Mine"), Club(2, "Boston", "Celtics"), Club(3, "Madrid", "Real Madrid"), Club(4, "Paris"), Club(5, "Lyon") }.ToDictionary(t => t.Id);
        var log = new List<TransferRecord>
        {
            Rec(20, 100, 3, 4, 9_000_000, month: 7, year: 2026),   // the summer: not this window
            Rec(15, 1, 3, 4, 2_000_000, 1, 3),
            Rec(15, 2, 4, 5, 8_000_000, 2, 1),
            Rec(31, 3, 4, 5, 30_000_000, 1, 2),                    // the biggest fee on deadline day
            Rec(31, 4, 3, 2, 1_000_000, 4, 6),                     // your league's
            Rec(31, 5, 2, 1, 0, 3, 1),                             // yours, for no fee
        };
        var mine = new HashSet<int> { 1, 2 };
        var b = Read(2027, new DateOnly(2027, 1, 31), log, _ => null, id => clubs.GetValueOrDefault(id), 1, mine);
        Assert.Equal(Stage.Day, b.Stage);
        Assert.Equal(new[] { 5, 4, 3, 2, 1 }, b.Deals.Select(d => d.Record.PlayerId));
        Assert.Equal(3, b.TodayCount);
        Assert.Equal(3, b.DeadlineCount);
        Assert.True(b.IsDeadlineShow);
        Assert.Equal(41_000_000, b.Fees);
        Assert.Equal(5, b.Alert!.Record.PlayerId);
        Assert.True(b.Alert.Bought(1));
        Assert.Equal("Club sign, for no fee, Celtics' No. 3 by ability; he goes in as Club's best player.", Take(b.Alert));
        // Without you, your league's deal; without either, the biggest fee of the newest day.
        var other = Read(2027, new DateOnly(2027, 1, 31), log, _ => null, id => clubs.GetValueOrDefault(id), 9, mine);
        Assert.Equal(4, other.Alert!.Record.PlayerId);
        var far = Read(2027, new DateOnly(2027, 1, 31), log, _ => null, id => clubs.GetValueOrDefault(id), 9, new HashSet<int>());
        Assert.Equal(3, far.Alert!.Record.PlayerId);
        Assert.Equal("Club pay $30M for Club's best player; he goes in as Club's No. 2 by ability.", Take(far.Alert));
        // On Jan 20 only the mid-month deals count; an older record (no ranks) gets the plain deal.
        var mid = Read(2027, new DateOnly(2027, 1, 20), log, _ => null, id => clubs.GetValueOrDefault(id), 9, new HashSet<int>());
        Assert.Equal(new[] { 2, 1 }, mid.Deals.Select(d => d.Record.PlayerId));
        Assert.Equal(0, mid.TodayCount);
        Assert.Equal(2, mid.Alert!.Record.PlayerId);
        Assert.Equal("Real Madrid pay $1.0M for P N9 from Club.", Take(new Deal(Rec(2, 9, 4, 3, 1_000_000), null, clubs[4], clubs[3], false, false)));
        // After the window shuts the board keeps the window's deals.
        var after = Read(2027, new DateOnly(2027, 3, 1), log, _ => null, id => clubs.GetValueOrDefault(id), 9, new HashSet<int>());
        Assert.Equal(5, after.Deals.Count);
        Assert.Equal(Stage.Shut, after.Stage);
        Assert.False(after.IsDeadlineShow);
        Assert.True(Read(2027, new DateOnly(2027, 2, 1), log, _ => null, _ => null, 9, new HashSet<int>()).IsDeadlineShow);   // the morning after
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void A_real_january_fills_the_board_keeps_it_through_a_reload_and_fits()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run521-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        bool oldMotion = DeadlineDayView.Motion;
        DeadlineDayView.Motion = false;
        var problems = new List<string>();
        MainWindow? window = null;
        try
        {
            // The finder's `nba-contender` career (seed 2026, San Antonio), to deadline day.
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "SAS").Id, path);
            int year = s.League.Season + 1, guard = 0;
            while (s.Phase != SessionPhase.RegularSeason && guard++ < 400) s.AdvanceDay();
            var before = Assert.IsType<Board>(s.DeadlineBoard());
            Assert.Equal(Stage.Before, before.Stage);
            Assert.Empty(before.Deals);
            while (s.Today < Shuts(year) && guard++ < 3000) s.AdvanceDay();
            Assert.Equal(Shuts(year), s.Today);
            var b = Assert.IsType<Board>(s.DeadlineBoard());
            Assert.Equal(Stage.Day, b.Stage);
            Assert.NotEmpty(b.Deals);
            Assert.All(b.Deals, d => Assert.InRange(d.Record.Date, Opens(year), Shuts(year)));
            Assert.All(b.Deals.Where(d => d.Record.Date >= new DateOnly(year, 1, 15)), d => { Assert.True(d.Record.OldRank > 0); Assert.True(d.Record.NewRank > 0); });
            foreach (var d in b.Deals) _out.WriteLine($"{d.Record.Date:MMM d} {d.Record.Player}: {d.Record.From} → {d.Record.To} {Fee(d.Record.Fee)} · {Take(d)}");
            _out.WriteLine($"alert: {b.Alert?.Record.Player} · {Countdown(b)} · today {b.TodayCount} · {b.Fees}");

            // A reload keeps the window's deals and their ranks.
            s.SaveNow();
            var l = GameSession.Load(path);
            var lb = Assert.IsType<Board>(l.DeadlineBoard());
            Assert.Equal(b.Deals.Select(d => (d.Record.PlayerId, d.Record.OldRank, d.Record.NewRank)), lb.Deals.Select(d => (d.Record.PlayerId, d.Record.OldRank, d.Record.NewRank)));

            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(l);
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } dd ? dd : null;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window!.UpdateLayout(); } }
            void Look(string name)
            {
                foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
                {
                    window!.Width = w; window.Height = w == 1480 ? 900 : 800;
                    UiScale.Set(scale);
                    Settle();
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{name} {w}/{scale} | {p}");
                    if (dir != null) { using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run521-{name}-{w}-{(int)(scale * 100)}.png")); }
                }
                UiScale.Set(1.0); window!.Width = 1480; window.Height = 900; Settle();
            }
            vm.Navigate("Transactions"); Settle();
            var tx = Assert.IsType<TransactionsViewModel>(vm.CurrentPage);
            var tab = Assert.Single(tx.Tabs, t => t.Label == "Deadline day");
            tab.Go.Execute(null); Settle();
            Assert.True(tx.IsDeadline);
            Assert.False(tx.IsFind);
            Assert.Equal("DEADLINE DAY", tx.DeadlineTitle);
            Assert.Equal("SHUTS TONIGHT", tx.DeadlineCountdown);
            Assert.StartsWith($"HSN · {year} JANUARY WINDOW · JANUARY 31", tx.DeadlineKicker);
            Assert.StartsWith("DAY 31 OF 31 · ", tx.DeadlineProgress);
            Assert.Equal(0, b.DeadlineCount);   // nothing the computer does shows before the day ends
            Assert.True(tx.HasAlert);
            Assert.StartsWith("TRANSFER ALERT", tx.AlertKicker);
            Assert.Equal(Math.Min(TransactionsViewModel.RailRows, b.Deals.Count), tx.DeadlineRail.Count);
            _out.WriteLine($"{tx.DeadlineKicker} | {tx.DeadlineProgress} | {tx.AlertKicker} {tx.AlertName} {tx.AlertBuyer} / {tx.AlertSeller} {tx.AlertFee} | {tx.AlertTake}");
            Look("deadline-day");
            // Run 528: the board was filled before its view was on screen, so its entrance is still owed; opening it plays it once.
            Assert.True(tx.DeadlineEntranceDue);
            tx.Tabs.First(t => t.Label != "Deadline day").Go.Execute(null); Settle();
            DeadlineDayView.Motion = true; Settle();
            Assert.True(tx.DeadlineEntranceDue);   // hidden behind another tab: still owed
            tx.Tabs.Single(t => t.Label == "Deadline day").Go.Execute(null); Settle();
            Assert.False(tx.DeadlineEntranceDue);
            DeadlineDayView.Motion = false;

            // The morning after: the window has shut, deadline day's deals are in and the show still says so.
            l.AdvanceDay(); vm.Navigate("Inbox"); Settle(); vm.Navigate("Transactions"); Settle();
            tx = Assert.IsType<TransactionsViewModel>(vm.CurrentPage);
            var after = Assert.IsType<Board>(l.DeadlineBoard());
            Assert.Equal(b.Deals.Count + after.DeadlineCount, after.Deals.Count);   // only deadline day's own deals are new
            Assert.True(tx.IsDeadline);
            Assert.Equal("WINDOW SHUT", tx.DeadlineCountdown);
            Assert.Equal("DEADLINE DAY", tx.DeadlineTitle);
            Assert.Contains("TRANSFER ALERT", tx.AlertKicker);
            Assert.Contains(" ON DEADLINE DAY · ", tx.DeadlineProgress);
            Look("morning-after");
            // A week later the show is over: the plain deadline board, deals kept.
            for (int i = 0; i < 7; i++) l.AdvanceDay();
            vm.Navigate("Inbox"); Settle(); vm.Navigate("Transactions"); Settle();
            tx = Assert.IsType<TransactionsViewModel>(vm.CurrentPage);
            Assert.Equal("TRANSFER DEADLINE", tx.DeadlineTitle);
        }
        finally
        {
            UiScale.Set(1.0);
            DeadlineDayView.Motion = oldMotion;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
        Assert.Empty(problems);
    }
}
