using Avalonia.Headless;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Loans;

/// <summary>Run 488 (L6 part 1): a loan request shows as a card on Transactions (Bids for your players), counts on the tab, reads
/// clean at 1480 and 1280/130%, and its button lends him.</summary>
[Collection(SharedUiState.Name)]
public class LoanCardTests
{
    private readonly ITestOutputHelper _out;
    public LoanCardTests(ITestOutputHelper o) => _out = o;

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void A_loan_request_is_a_card_you_can_answer()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-loancard-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        var problems = new List<string>();
        try
        {
            var probe = GameSession.NewGame(77, 1, null);
            var s = GameSession.NewGame(77, probe.League.Teams.First(t => t.Abbreviation == "SAS").Id, path);
            int g = 0;
            while (s.LoanOffers.Count == 0 && g++ < 30) s.AdvanceDay();
            var offer = Assert.Single(s.LoanOffers);
            Assert.True(offer.ForYourPlayer);
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
            vm.Navigate("Transactions"); Settle();
            var tx = Assert.IsType<TransactionsViewModel>(vm.CurrentPage);
            Assert.Equal(1, TransactionsViewModel.Waiting(s));
            tx.Tab = TransactionsViewModel.IncomingTab; Settle();
            var card = Assert.Single(tx.Incoming);
            _out.WriteLine($"{card.FromText} {card.Player.Name} | {card.Lapses} | {string.Join(" · ", card.Facts.Select(f => f.Key + " " + f.Value))}\n{card.Advice}\n{card.Foot}");
            Assert.StartsWith("Loan request: ", card.FromText);
            Assert.Equal("Lend him", card.AcceptText);
            Assert.True(card.Accept.CanExecute(null));
            foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.3) })
            {
                window.Width = w; window.Height = w == 1480 ? 900 : 800;
                UiScale.Set(scale); Settle();
                foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{w} | {p}");
                if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } shots)
                {
                    Directory.CreateDirectory(shots);
                    using var frame = window.CaptureRenderedFrame();
                    frame?.Save(Path.Combine(shots, $"run488-loan-{w}.png"));
                }
            }
            UiScale.Set(1.0); window.Width = 1480; window.Height = 900; Settle();
            foreach (var p in problems) _out.WriteLine(p);
            Assert.Empty(problems);
            card.Accept.Execute(null); Settle();
            _out.WriteLine(tx.IncomingReply);
            Assert.Contains("on loan", tx.IncomingReply);
            Assert.Empty(s.LoanOffers);
            var mine = Assert.Single(s.MyLoans);   // run 489: computer clubs have loans of their own now

            // Run 489 (L6 part 2): the Squad page lists him under Loans, with Recall greyed for three weeks; clean at both sizes.
            vm.Navigate("Squad"); Settle();
            var sq = Assert.IsType<SquadViewModel>(vm.CurrentPage);
            Assert.True(sq.HasLoans);
            var row = Assert.Single(sq.Loans);
            _out.WriteLine($"{row.Name}: {row.Line} | {row.RecallTip}");
            Assert.StartsWith("Away at ", row.Line);
            Assert.False(row.Recall!.CanExecute(null));
            Assert.StartsWith("You can recall him from ", row.RecallTip);
            foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.3) })
            {
                window.Width = w; window.Height = w == 1480 ? 900 : 800;
                UiScale.Set(scale); Settle();
                foreach (var p in LayoutCheck.Scan(window)) problems.Add($"squad {w} | {p}");
                if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } shots)
                {
                    using var frame = window.CaptureRenderedFrame();
                    frame?.Save(Path.Combine(shots, $"run489-squad-loans-{w}.png"));
                }
            }
            UiScale.Set(1.0); window.Width = 1480; window.Height = 900; Settle();
            foreach (var p in problems) _out.WriteLine(p);
            Assert.Empty(problems);
        }
        finally
        {
            UiScale.Set(1.0);
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
    }
}
