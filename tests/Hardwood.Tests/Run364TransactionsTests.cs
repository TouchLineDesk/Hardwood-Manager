using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 364 (queue item 13, `danny-transactions-mockup-dec5`, `danny-no-trades-dec5`): the Transactions page as drawn.</summary>
[Collection(SharedUiState.Name)]
public class Run364TransactionsTests
{
    private readonly ITestOutputHelper _out;
    public Run364TransactionsTests(ITestOutputHelper o) => _out = o;

    private void With(Func<string, GameSession> make, Action<GameSession, MainViewModel, MainWindow, Action, Action<string>> body)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run364-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        string? dir = Environment.GetEnvironmentVariable("HW_SHOTS") is { Length: > 0 } d ? d : null;
        MainWindow? window = null;
        try
        {
            var s = make(path);
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            var w = window;
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Snap(string n) { if (dir != null) { Settle(); using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, n + ".png")); } }
            body(s, vm, window, Settle, Snap);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
    }

    private static GameSession Boston(string path)
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        return GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
    }

    private static void Clean(MainWindow w, string what)
    {
        var problems = LayoutCheck.Scan(w);
        Assert.True(problems.Count == 0, what + ":\n" + string.Join("\n", problems));
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_finder_reads_its_conditions_top_to_bottom() => With(Boston, (s, vm, w, settle, snap) =>
    {
        vm.Navigate("Transactions"); settle();
        var tx = Assert.IsType<TransactionsViewModel>(vm.CurrentPage);
        Assert.Equal(new[] { "Find players", "My bids", "Bids for your players", "Release" }, tx.Tabs.Select(t => t.Label));
        // It opens on players he could get: they'd come, the fee is in budget and (if anyone is all three) they'd play.
        Assert.Equal(new[] { FinderCondition.Come, FinderCondition.Fee, FinderCondition.Fits, FinderCondition.Wages }, tx.Conditions.Select(c => c.Field));
        Assert.NotEmpty(tx.Found);
        Assert.All(tx.Found, r => { Assert.Null(r.WontCome); Assert.True(r.Fee.Low <= s.HumanTeam.Money.TransferBudget); Assert.True(!tx.Conditions[3].On || s.WageFit(r.Player).CanFit); });
        Assert.Equal(tx.Found.Count, tx.Conditions[^1].Left);
        _out.WriteLine(tx.CountText);
        var fitText = w.GetVisualDescendants().OfType<TextBlock>().First(t => t.DataContext is TargetRow r && t.Text == r.Fit.Text && t.IsEffectivelyVisible);
        var right = Avalonia.VisualExtensions.TranslatePoint(fitText, new Avalonia.Point(fitText.Bounds.Width, 0), w.GetVisualDescendants().OfType<ScrollViewer>().Single(x => x.Name == "FinderWide"));
        Assert.True(right!.Value.X <= w.GetVisualDescendants().OfType<ScrollViewer>().Single(x => x.Name == "FinderWide").Bounds.Width, "FITS YOU? is on screen at 1480");
        snap("364-find-1480");
        Clean(w, "find");

        tx.ClearAllCommand.Execute(null);
        var all = s.Market().Select(x => x.player).Concat(s.League.FreeAgents).Select(p => p.Id).Distinct().ToList();
        Assert.Equal(all.Count, tx.Found.Count);
        Assert.Equal(TransactionsViewModel.PageSize, tx.Rows.Count);

        // And, then Or, left to right; a row switched off doesn't count.
        var c = tx.AddCondition(FinderCondition.Position);
        var age = tx.AddCondition(FinderCondition.Age); age.Op = FinderCondition.AtMost; age.A = 21;
        Assert.All(tx.Found, r => Assert.True(r.Player.PrimaryPosition == Position.C && r.Age <= 21));
        int both = tx.Found.Count, centres = c.Left;
        Assert.Equal(age.Left, both);
        age.Or = true;
        Assert.True(tx.Found.Count > centres);
        Assert.All(tx.Found, r => Assert.True(r.Player.PrimaryPosition == Position.C || r.Age <= 21));
        age.On = false;
        Assert.Equal(centres, tx.Found.Count);
        c.Op = FinderCondition.IsNot;
        Assert.Equal(all.Count - centres, tx.Found.Count);

        // Through a menu on the page: it opens, a pick changes the field with its own operators and values, and the menu shuts.
        settle();
        var rows = w.GetVisualDescendants().OfType<ItemsControl>().Single(i => i.Name == "ConditionRows");
        var menu = rows.GetVisualDescendants().OfType<Button>().First(b => b.DataContext == c && b.Flyout != null);
        menu.Flyout!.ShowAt(menu); settle();
        var content = (Control)((Flyout)menu.Flyout).Content!;
        var item = content.GetVisualDescendants().OfType<Button>().First(b => b.DataContext is MenuPick { Label: FinderCondition.Ability });
        ((MenuPick)item.DataContext!).Go.Execute(null);
        item.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); settle();
        Assert.False(menu.Flyout.IsOpen);
        Assert.Equal(FinderCondition.Ability, c.Field);
        Assert.Equal(FinderCondition.AtLeast, c.Op);
        Assert.True(c.IsNumber);
        c.Field = FinderCondition.Fits;
        Assert.Equal(FinderCondition.Is, c.Op);
        Assert.Equal(FinderCondition.Improves, c.Choice);
        Assert.All(tx.Found, r => Assert.True(r.Fit.Improves));

        // Between keeps low <= high.
        var pa = tx.AddCondition(FinderCondition.Potential); pa.Op = FinderCondition.Between; pa.A = 150; pa.B = 140;
        Assert.Equal(140, pa.A);
        pa.IncB.Execute(null);
        Assert.Equal(145, pa.B);
        tx.MoveCondition(pa, -1);
        Assert.Same(pa, tx.Conditions[^2]);
        tx.RemoveCondition(pa);

        // Sort: click a heading, click again to flip.
        tx.ClearAllCommand.Execute(null);
        tx.SortCommand.Execute("age");
        Assert.Equal(tx.Found.Min(r => r.Age), tx.Found[0].Age);
        tx.SortCommand.Execute("age");
        Assert.Equal(tx.Found.Max(r => r.Age), tx.Found[0].Age);

        // Nobody matches: it says so, and the desk is empty.
        var none = tx.AddCondition(FinderCondition.Ability); none.A = 200;
        Assert.Empty(tx.Found);
        Assert.Contains("No one matches", tx.EmptyText);
        Assert.Null(tx.Desk);
        Assert.Equal(0, none.Left);
        settle();

        tx.ClearAllCommand.Execute(null); foreach (var f in new[] { FinderCondition.Come, FinderCondition.Fee, FinderCondition.Fits, FinderCondition.Wages }) tx.AddCondition(f);
        var sw = System.Diagnostics.Stopwatch.StartNew(); tx.Refresh(); _out.WriteLine($"refresh {sw.ElapsedMilliseconds} ms");
    });

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void A_bid_goes_fee_then_contract_then_signed_and_the_shortlist_survives_a_reload() => With(p => { var s = Boston(p); while (s.Today < new DateOnly(2027, 1, 4)) s.AdvanceDay(); return s; }, (s, vm, w, settle, snap) =>
    {
        s.HumanTeam.Money.TransferBudget = 60_000_000; s.HumanTeam.Money.WageBudget += 60_000_000;
        Assert.Null(s.Waive(s.HumanTeam.Roster.OrderBy(p => p.CurrentAbility).First()));
        s.IncomingBids.Clear(); s.MyBids.Clear(); s.LoanOffers.Clear();   // run 572: nor another season's loan offer on the badge
        vm.AfterTick(); vm.Navigate("Transactions"); settle();
        var tx = Assert.IsType<TransactionsViewModel>(vm.CurrentPage);
        tx.ClearAllCommand.Execute(null); tx.Filter = TransactionsViewModel.AtClubs;
        bool Good(TargetRow r) => r.WontCome == null && r.Clause == 0 && r.Fee.Low > 2_000_000 && r.Fee.High < 25_000_000 && r.Stance!.Stance == TransferStance.WouldListen && s.WageFit(r.Player).Fits;
        var target = tx.Found.First(Good);
        tx.PickTarget(target); settle();

        // The read on a bid comes from the scouts' range, not the club's real price.
        Assert.Equal((decimal)Math.Round(target.Fee.Low / 1e6, 2), tx.BidFee);
        tx.BidFee = (decimal)(target.Fee.High / 1e6);
        Assert.Equal("They'd take it", tx.ReadText);
        tx.BidFee = (decimal)(target.Fee.Low / 1e6 * 0.4);
        Assert.Equal("Nowhere near", tx.ReadText);
        tx.BidFee = 61; Assert.False(tx.Desk!.CanAct); Assert.Contains("over your transfer budget", tx.Desk.Blocked);
        snap("364-desk-blocked");

        // Countered: the card on My bids can raise it or walk away.
        long ask = s.AskingPrice(target.Player);
        tx.BidFee = Math.Round((decimal)(ask * 0.85 / 1e6), 2);
        tx.ActCommand.Execute(null); settle();
        var card = Assert.Single(tx.MyBids);
        Assert.Equal(MyBidStatus.Countered, card.Bid.Status);
        Assert.Equal("1", vm.Nav.First(n => n.Name == "Transactions").Badge);
        Assert.Same(target.Player, tx.Selected!.Player);
        Assert.False(string.IsNullOrEmpty(tx.DealReply));
        card.Walk.Execute(null);
        Assert.Equal("YOU WALKED AWAY", Assert.Single(tx.MyBids).Tag);
        Assert.Equal("", vm.Nav.First(n => n.Name == "Transactions").Badge);

        // Bid again at the top of the range: accepted, and his contract talks open on the desk.
        tx.MyBids[0].Act.Execute(null); settle();
        Assert.True(tx.IsFind);
        tx.BidFee = (decimal)(target.Fee.High / 1e6);
        tx.ActCommand.Execute(null); settle();
        Assert.True(tx.TalksOpen, tx.DealReply);
        Assert.Same(target.Player, tx.Talk.Player);
        Clean(w, "talks"); snap("364-talks");
        // H435: the wage you're offering is on screen.
        var wage = w.GetVisualDescendants().OfType<NumericUpDown>().First(n => n.IsEffectivelyVisible && n.DataContext == tx.Talk);
        Assert.True(wage.Bounds.Width > 120, $"{wage.Bounds.Width}");

        // The two others for the picture: a rejected bid and one for a player of yours.
        var other = tx.Found.First(r => Good(r) && r.Player != target.Player);
        s.Bid(other.Player, 100_000);
        var mine = s.HumanTeam.Roster.OrderByDescending(p => p.CurrentAbility).First();
        s.IncomingBids.Add(new IncomingBid { PlayerId = mine.Id, FromTeamId = s.League.Teams.First(t => t != s.HumanTeam).Id, Fee = 7_500_000, Expires = s.Today.AddDays(5) });
        tx.Refresh(); settle();
        Assert.True(tx.TalksOpen);   // a refresh doesn't end the talks
        Assert.Same(target.Player, tx.Talk.Player);
        tx.Tab = TransactionsViewModel.BidsTab; settle(); Clean(w, "my bids"); snap("364-my-bids");
        tx.Tab = TransactionsViewModel.IncomingTab; settle(); Clean(w, "incoming"); snap("364-incoming");
        Assert.StartsWith("Reject.", Assert.Single(tx.Incoming).Advice);
        tx.Incoming[0].Reject.Execute(null);
        Assert.Contains(mine, s.HumanTeam.Roster);
        tx.Tab = TransactionsViewModel.ReleaseTab; settle(); Clean(w, "release"); snap("364-release");
        tx.Tab = TransactionsViewModel.FindTab;

        var want = s.PeekDemand(target.Player);
        tx.Talk.Wage = Math.Round((decimal)(want.Wage / 1e6), 2) + 0.05m; tx.Talk.Years = want.Years;
        tx.Talk.OfferCommand.Execute(null); settle();
        Assert.True(tx.Talk.Signed, tx.Talk.Reply);
        Assert.Contains(target.Player, s.HumanTeam.Roster);
        Assert.True(tx.TalksOpen);
        Assert.Equal("3 · SIGNED ✓", tx.Desk!.Steps[^1].Label);
        Assert.Contains(tx.MyBids, b => b.Tag == "✓ SIGNED");

        // The shortlist.
        tx.CloseTalksCommand.Execute(null);
        tx.PickTarget(tx.Found.First(r => r.Player == other.Player));
        tx.ToggleTargetCommand.Execute(null);
        tx.Filter = TransactionsViewModel.Shortlist;
        Assert.Same(other.Player, Assert.Single(tx.Found).Player);
        s.SaveNow();
        var copy = Path.Combine(Path.GetTempPath(), $"hw-run364c-{Guid.NewGuid():N}.hwsave");
        File.Copy(s.Save!.Path, copy);
        try { Assert.Equal(s.TransferTargets, GameSession.Load(copy).TransferTargets); } finally { try { File.Delete(copy); } catch { } }
    });

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void It_fits_a_small_window_in_a_lower_league_and_abroad()
    {
        foreach (var abroad in new[] { false, true })
            With(p =>
            {
                var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
                var club = abroad ? world.Competitions.SelectMany(c => c.Clubs).First(t => t.FullName.Contains("Real Madrid")) : world[UsaPyramid.Tier2].Clubs[0];
                return GameSession.NewGame(2026, club.Id, p);
            }, (s, vm, w, settle, snap) =>
            {
                string who = abroad ? "abroad" : "tier2";
                w.Width = 1280; w.Height = 800; w.ApplyScale(1.3);
                vm.Navigate("Transactions"); settle();
                var tx = Assert.IsType<TransactionsViewModel>(vm.CurrentPage);
                var view = w.GetVisualDescendants().OfType<TransactionsView>().Single(v => v.IsEffectivelyVisible);
                Assert.True(view.DeskUnderList);
                _out.WriteLine($"{who}: {tx.CountText}; window {tx.Tiles[^1].Value}; " + string.Join(" | ", tx.Found.Take(5).Select(r => $"{r.Name} {r.CA} {r.FeeText} {r.Fit.Text}")));
                _out.WriteLine(string.Join(", ", tx.Conditions.Select(c => $"{c.Field} {c.Op} {c.Choice}{c.AText} {c.LeftText}")));
                for (int t = 0; t < 4; t++) { tx.Tab = t; settle(); Clean(w, $"{who} tab {t}"); snap($"364-{who}-130-{t}"); }
                // The window is shut: no bid, and the reason.
                tx.Tab = 0; tx.ClearAllCommand.Execute(null); tx.Filter = TransactionsViewModel.AtClubs; settle();
                Assert.False(tx.Desk!.CanAct);
                Assert.Equal(s.WindowText, tx.Desk.Blocked);
            });
    }

    [Fact]
    public void One_budget_pays_for_one_set_of_fees_and_a_lost_deal_stays_lost()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run364b-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = Boston(path);
            while (s.Today < new DateOnly(2027, 1, 4)) s.AdvanceDay();
            s.HumanTeam.Money.WageBudget += 100_000_000;
            if (s.RosterFull) Assert.Null(s.Waive(s.HumanTeam.Roster.OrderBy(p => p.CurrentAbility).First()));
            var picks = s.Market().Select(x => x.player).Where(p => s.WontCome(p) == null && p.Contract is { Buyout: 0 } && s.AskingPrice(p) is > 2_000_000 and < 9_000_000 && s.WageFit(p).Fits).Take(3).ToList();
            long fee = picks.Max(p => s.AskingPrice(p));
            s.HumanTeam.Money.TransferBudget = fee * 3 / 2;
            Assert.Equal(BidAnswer.Accepted, s.Bid(picks[0], fee).Answer);
            Assert.Equal(fee * 3 / 2 - fee, s.TransferBudgetLeft());
            Assert.Contains("after the fees you've agreed", s.Bid(picks[1], fee).Text);
            Assert.False(s.AgreedFees.ContainsKey(picks[1].Id));

            // He walks away from the terms: the fee goes with him, and so does another bid this window.
            for (int i = 0; i < 12 && !s.TalksAreOver(picks[0]); i++) s.Offer(picks[0], 100_000, 1);
            Assert.True(s.TalksAreOver(picks[0]));
            Assert.False(s.AgreedFees.ContainsKey(picks[0].Id));
            Assert.Contains("won't talk to you again", s.Bid(picks[0], fee).Text);

            // His club lets a target go: no fee, and the bid is settled.
            Assert.Equal(BidAnswer.Accepted, s.Bid(picks[2], fee).Answer);
            s.FindTeam(picks[2].TeamId!.Value)!.Roster.Remove(picks[2]);
            picks[2].TeamId = null; picks[2].Contract = null; s.League.FreeAgents.Add(picks[2]);
            s.SaveNow();
            Assert.False(s.AgreedFees.ContainsKey(picks[2].Id));
            Assert.Equal(MyBidStatus.FellThrough, s.MyBids.Single(b => b.PlayerId == picks[2].Id).Status);

            // Let go and signed by a third club before the next save: the old fee doesn't follow him there.
            var gone = s.Market().Select(x => x.player).First(p => !picks.Contains(p) && s.WontCome(p) == null && p.Contract is { Buyout: 0 } && s.AskingPrice(p) is > 500_000 and < 9_000_000 && s.WageFit(p).Fits && s.AskingPrice(p) <= s.TransferBudgetLeft());
            Assert.Equal(BidAnswer.Accepted, s.Bid(gone, s.AskingPrice(gone)).Answer);
            var third = s.League.Teams.First(t => t != s.HumanTeam && t.Id != gone.TeamId);
            s.FindTeam(gone.TeamId!.Value)!.Roster.Remove(gone); gone.TeamId = third.Id; third.Roster.Add(gone);
            Assert.False(s.Offer(gone, 50_000_000, 1).Accepted);
            Assert.False(s.AgreedFees.ContainsKey(gone.Id));

            // The summer: a player whose deal is up, released here, leaves the summer's list and can't "re-sign" from the pool.
            while (s.Phase != SessionPhase.Offseason) s.AdvanceDay();
            var up = s.MyExpiring.OrderBy(p => p.CurrentAbility).First();
            while (s.HumanTeam.Roster.Count <= s.MyRosterMin) { var fa = s.League.FreeAgents.First(p => p != up); s.League.FreeAgents.Remove(fa); fa.TeamId = s.HumanTeam.Id; fa.Contract = new Contract { Salary = 1_000_000, Years = 2 }; s.HumanTeam.Roster.Add(fa); }
            Assert.Null(s.Waive(up));
            Assert.DoesNotContain(up, s.MyExpiring);
            Assert.DoesNotContain(up, s.HumanTeam.Roster);
            Assert.Single(s.League.FreeAgents, p => p.Id == up.Id);
        }
        finally { try { File.Delete(path); } catch { } }
    }

    [Fact]
    public void Fits_you_compares_him_with_the_men_ahead()
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var team = league.Teams.First(t => t.Abbreviation == "BOS");
        var day = new DateOnly(2026, 10, 20);
        var fit = new TransferFit(team, 15, day);
        var five = Hardwood.Core.Engine.Lineups.StartingFive(team, null);
        Assert.Equal(five.ToHashSet(), Enum.GetValues<Position>().Select(fit.StarterAt).ToHashSet()!);
        foreach (var p in league.Teams.Where(t => t != team).SelectMany(t => t.Roster))
        {
            var f = fit.For(p);
            int better = team.Roster.Count(x => x.CurrentAbility >= p.CurrentAbility);
            if (f.Kind == FitKind.Rotation) Assert.True(better < TransferFit.RotationSize);
            if (f.Text.Contains("later")) Assert.True(p.Age(day) <= TransferFit.LaterAge);
            if (f.Kind == FitKind.Below) Assert.True(better >= 15);
        }
    }
}
