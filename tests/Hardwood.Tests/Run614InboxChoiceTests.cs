using System.IO.Compression;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Core.Guide;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 614 (`danny-inbox-decisions-jan2`, step 1; Danny, Jan 2: "Let's try it"): a bid or a loan request in the Inbox as one full-page choice.</summary>
[Collection(SharedUiState.Name)]
public class Run614InboxChoiceTests
{
    private readonly ITestOutputHelper _out;
    public Run614InboxChoiceTests(ITestOutputHelper o) => _out = o;

    private static void WithSave(string fixture, Action<GameSession> test)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-614-{Guid.NewGuid():N}.hwsave");
        try
        {
            using (var from = new GZipStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "SaveFixtures", fixture)), CompressionMode.Decompress))
            using (var to = File.Create(path)) from.CopyTo(to);
            test(GameSession.Load(path));
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); try { File.Delete(path); } catch (IOException) { } }
    }

    private static void Days(GameSession s, int n)
    {
        for (int i = 0; i < n; i++) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
    }

    /// <summary>Puts men up until <paramref name="most"/> bids stand, by the game's own way in, so each has its real letter.</summary>
    private static List<IncomingBid> RealBids(GameSession s, int men)
    {
        foreach (var p in s.HumanTeam.Roster.Where(p => s.CannotOffer(p) == null && s.BuyersFor(p).Clubs >= 2).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).Take(men).ToList()) s.OfferForSale(p);
        for (int i = 0; i < 4 && s.BidsToAnswer().Count == 0 && s.Phase != SessionPhase.Offseason; i++) Days(s, 1);
        return s.BidsToAnswer();
    }

    private static LoanOffer RealRequest(GameSession s, Team borrower)
    {
        var p = s.HumanTeam.Roster.Where(x => x.Contract is { Years: >= 1, Salary: > 0 }).OrderBy(x => x.CurrentAbility).ThenBy(x => x.Id).First();
        var o = new LoanOffer { PlayerId = p.Id, ParentId = s.HumanTeam.Id, BorrowerId = borrower.Id, BorrowerPays = p.Contract!.Salary / 2, Expires = s.Today.AddDays(7), ForYourPlayer = true };
        s.LoanOffers.Add(o);
        s.Post($"Loan request: {p.Name}", $"{borrower.FullName} (G League, a tier below you) ask to borrow {p.Name}.\n\nAccept or decline on the Transactions page (Bids for your players) by {o.Expires:MMM d}.", "Transactions");
        return o;
    }

    /// <summary>The bars are the truth: what they say before the answer is what the session holds after it.</summary>
    [Theory]
    [InlineData("career-pro-v0558.hwsave.gz")]
    [InlineData("career-summer-v0558.hwsave.gz")]
    [InlineData("career-abroad-v0558.hwsave.gz")]
    public void What_it_shows_is_what_happens(string save)
    {
        WithSave(save, s => Assert.True(SellAll(s, save) > 0));
    }

    /// <summary>The same in a lower US league, in January and then in a summer the club goes down in, when the wage budget itself follows the wages.</summary>
    [Fact]
    public void It_holds_for_a_club_going_down()
    {
        var probe = GameSession.NewGame(31, 1, null);
        var weakest = probe.World.Competitions.First(c => c.Key == Hardwood.Core.World.UsaPyramid.Tier3).Clubs.OrderBy(t => Hardwood.Core.World.QuickSim.Strength(t)).ThenBy(t => t.Id).First();
        var s = GameSession.NewGame(31, weakest.Id, null);
        while (!(s.Today.Month == 1 && s.Today.Day >= 2)) Days(s, 1);
        int sold = SellAll(s, "tier 3");
        for (int i = 0; i < 250 && !(s.Phase == SessionPhase.Offseason && s.WindowOpen); i++) Days(s, 1);
        _out.WriteLine($"{s.Today} {s.Phase} changing league: {s.ChangingLeague}, going down: {s.RelegationOutlook() != null}, sold in January {sold}");
        Assert.NotNull(s.RelegationOutlook());
        // No club bids for its men this summer, so the bids are made by hand; the club is in debt, and the first fee clears it.
        s.HumanTeam.Money.Balance = -50_000;
        foreach (var p in s.HumanTeam.Roster.Where(p => p.Contract != null && !s.MyExpiring.Contains(p)).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).Take(3).ToList())
        {
            var club = s.League.Teams[^1]; var b = new IncomingBid { PlayerId = p.Id, FromTeamId = club.Id, Fee = 200_000, Expires = s.Today.AddDays(5) };
            s.IncomingBids.Add(b); s.Post($"Bid for {p.Name}", $"{club.FullName} (NBA) have bid $0.2M for {p.Name}. Accept or reject on the Transactions page by {b.Expires:MMM d}.", "Transactions");
        }
        int summer = SellAll(s, "tier 3, summer");
        Assert.True(sold + summer > 0 && summer > 0);
    }

    private int SellAll(GameSession s, string save)
    {
        int sold = 0;
        {
            while (!s.WindowOpen) { Days(s, 1); if (s.Today.Month == 2) break; }
            _out.WriteLine($"{save}: {s.HumanTeam.FullName}, {s.Today}, {s.Phase}, window {s.WindowOpen}");
            var bids = RealBids(s, 4);
            foreach (var b in bids.ToList())
            {
                if (!s.BidsToAnswer().Contains(b) || s.SaleBlocked() != null) continue;
                var p = s.HumanTeam.Roster.First(x => x.Id == b.PlayerId);
                var letter = s.LetterOf(b); Assert.NotNull(letter);
                Assert.Null(s.WhatBecameOf(letter));
                var e = s.IfSold(b)!;
                string said = s.AcceptBid(b);
                bool gone = !s.HumanTeam.Roster.Contains(p);
                _out.WriteLine($"{p.Name}: {e} -> {said}");
                Assert.Equal(gone ? e.BankThen : e.BankNow, s.HumanTeam.Money.Balance);
                Assert.Equal(gone ? e.RoomThen : e.RoomNow, s.MyWageRoom);
                Assert.Equal(gone ? e.BestThen : e.BestNow, s.HumanTeam.Roster.Select(x => (double)x.CurrentAbility).OrderByDescending(x => x).Take(8).Average(), 9);
                if (gone) { sold++; Assert.StartsWith("Sold to", s.WhatBecameOf(letter)!.Value.Says); }
                else if (s.BidsToAnswer().All(x => x.PlayerId != p.Id)) Assert.StartsWith("fell through", s.WhatBecameOf(letter)!.Value.Short);
            }
        }
        return sold;
    }

    [Fact]
    public void A_loan_shows_what_happens_too()
    {
        WithSave("career-pro-v0558.hwsave.gz", s =>
        {
            var there = s.World.Competitions.First(c => c.Key == Hardwood.Core.World.UsaPyramid.Tier2).Clubs[0];
            var o = RealRequest(s, there); var p = s.HumanTeam.Roster.First(x => x.Id == o.PlayerId);
            var letter = s.LetterOf(o)!; var e = s.IfLent(o)!; long payroll = ContractMarket.Payroll(s.HumanTeam);
            Assert.Null(s.LoanBlocked(o));
            s.AcceptLoan(o);
            Assert.Equal(e.PaysNow - e.PaysThen, payroll - ContractMarket.Payroll(s.HumanTeam));
            Assert.Equal(e.PlaceThere, GameSession.PlaceIn(there, p));
            Assert.StartsWith("lent", s.WhatBecameOf(letter)!.Value.Short);
        });
    }

    /// <summary>A letter says what became of it: turned down, lapsed on its last day, and no longer asks for an answer.</summary>
    [Fact]
    public void A_letter_says_how_it_ended()
    {
        WithSave("career-pro-v0558.hwsave.gz", s =>
        {
            var bids = RealBids(s, 3); Assert.True(bids.Select(b => b.PlayerId).Distinct().Count() >= 2);
            var first = bids[0]; var letter = s.LetterOf(first)!;
            foreach (var b in bids.Where(b => b.PlayerId == first.PlayerId)) s.RejectBid(b);
            var end = s.WhatBecameOf(letter)!.Value; _out.WriteLine(end.ToString());
            Assert.StartsWith("turned down", end.Short); Assert.StartsWith("You turned down", end.Says);
            Assert.Contains("Accept or reject", letter.Body); Assert.DoesNotContain("Accept or reject", GameSession.WithoutTheAsk(letter));
            var left = bids.First(b => b.PlayerId != first.PlayerId); var other = s.LetterOf(left)!;
            Assert.Equal(left.Expires, GameSession.AnswerBy(other));
            while (s.Today <= left.Expires) { Assert.True(s.WhatBecameOf(other) == null || !s.BidsToAnswer().Any(b => b.PlayerId == left.PlayerId)); Days(s, 1); }
            _out.WriteLine(s.WhatBecameOf(other).ToString());
            Assert.Equal($"lapsed {left.Expires:MMM d}", s.WhatBecameOf(other)!.Value.Short);
            s.StartLoan(s.HumanTeam.Roster.First(p => p.Id == left.PlayerId), s.HumanTeam, s.World.Competitions.First(c => c.Key == Hardwood.Core.World.UsaPyramid.Tier2).Clubs[0], 100_000);
            Assert.Equal($"lapsed {left.Expires:MMM d}", s.WhatBecameOf(other)!.Value.Short);   // lent out since: still yours, and it still lapsed
        });
    }

    /// <summary>Review: what can't be known isn't said, and a club that comes back has its own letter.</summary>
    [Fact]
    public void A_letter_says_only_what_is_known()
    {
        WithSave("career-pro-v0558.hwsave.gz", s =>
        {
            var b = RealBids(s, 1)[0]; var p = s.HumanTeam.Roster.First(x => x.Id == b.PlayerId); var club = s.FindTeam(b.FromTeamId)!; var letter = s.LetterOf(b)!;
            foreach (var x in s.BidsToAnswer()) s.RejectBid(x);
            // The club comes back with a better bid: each answer is told by its own letter.
            var again = new IncomingBid { PlayerId = p.Id, FromTeamId = club.Id, Fee = b.Fee + 1_000_000, Expires = b.Expires };
            s.IncomingBids.Add(again); s.Post($"Bid for {p.Name}", $"{club.FullName} (NBA) have bid $9.00M for {p.Name}. Accept or reject on the Transactions page by {again.Expires:MMM d}.", "Transactions");
            var second = s.LetterOf(again)!; Assert.NotSame(letter, second);
            Assert.StartsWith("turned down", s.WhatBecameOf(letter)!.Value.Short); Assert.Null(s.WhatBecameOf(second));
            s.RejectBid(again);
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(s.WhatBecameOf(letter)!.Value.Says, "You turned down " + club.FullName));
            // The newest note of all is deleted: after the last day the letter doesn't claim that it lapsed.
            Assert.StartsWith("Bid rejected", s.Inbox.MaxBy(m => m.Id)!.Title); s.Inbox.Remove(s.Inbox.MaxBy(m => m.Id)!);
            while (s.Today <= b.Expires) Days(s, 1);
            if (s.HumanTeam.Roster.Contains(p)) Assert.Equal(("closed", $"Its last day was {b.Expires:MMM d}."), s.WhatBecameOf(second)!.Value);
            // A third, sold at once, and a lapsed one whose man is lent out later.
            var third = new IncomingBid { PlayerId = p.Id, FromTeamId = club.Id, Fee = 9_000_000, Expires = s.Today.AddDays(5) };
            s.IncomingBids.Add(third); s.Post($"Bid for {p.Name}", $"{club.FullName} (NBA) have bid $9.00M for {p.Name}. Accept or reject on the Transactions page by {third.Expires:MMM d}.", "Transactions");
            var last = s.LetterOf(third)!; s.AcceptBid(third);
            Assert.StartsWith(s.HumanTeam.Roster.Contains(p) ? "fell through" : "sold", s.WhatBecameOf(last)!.Value.Short); Assert.Equal("closed", s.WhatBecameOf(second)!.Value.Short); Assert.StartsWith("turned down", s.WhatBecameOf(letter)!.Value.Short);
        });
    }

    /// <summary>Review: the owner's push that paid for him goes with him, and a fee can clear a debt.</summary>
    [Fact]
    public void The_wage_room_counts_the_owners_push_and_a_debt()
    {
        WithSave("career-pro-v0558.hwsave.gz", s =>
        {
            var b = RealBids(s, 1)[0]; var p = s.HumanTeam.Roster.First(x => x.Id == b.PlayerId);
            s.ContenderPush = new GameSession.PushClaim(s.League.Season, s.HumanTeam.Id, p.Id, 5_000_000, true, 3_000_000);
            s.HumanTeam.Money.Balance = -1_000_000;
            var e = s.IfSold(b)!; s.AcceptBid(b); Assert.DoesNotContain(p, s.HumanTeam.Roster);
            Assert.Equal((e.BankThen, e.RoomThen), (s.HumanTeam.Money.Balance, s.MyWageRoom));
        });
    }

    /// <summary>Review: a choice left open must not hide the question the game waits for.</summary>
    [AvaloniaFact]
    public void A_question_is_shown_over_a_choice_left_open()
    {
        WithSave("career-pro-v0558.hwsave.gz", s =>
        {
            RealBids(s, 2);
            OnScreen(s, (vm, win) =>
            {
                vm.OpenChoice(); var inbox = (InboxViewModel)vm.CurrentPage!; Assert.NotNull(inbox.Story);
                s.Post("Locker room: two men", "Words at practice.", "Squad"); int id = s.Inbox.MaxBy(m => m.Id)!.Id;
                s.Media.Decisions.Add(new Hardwood.Core.People.PendingDecision { Id = s.Media.NextId++, Kind = "locker", Topic = "feud", TeamId = s.HumanTeam.Id, Created = s.Today, Expires = s.Today.AddDays(7), Title = "Locker room: two men", Text = "Words.", MessageId = id, Options = new() { new() { Label = "Talk", Hint = "Spirit up" } } });
                vm.Navigate("Home"); Settle(win); vm.OpenQuestion(id); Settle(win);
                Assert.Null(inbox.Story); Assert.Equal(id, inbox.Selected!.Message.Id);
                vm.OpenChoice(); Assert.NotNull(inbox.Story); vm.OpenQuestion(id); Settle(win);   // from the Inbox itself
                Assert.Null(inbox.Story); Assert.Equal(id, inbox.Selected!.Message.Id);
                inbox.Filter = "League"; Assert.Null(inbox.Story);   // a filter doesn't open one either
            });
        });
    }

    /// <summary>White words read on both sides, and the sides are told apart, for every pair of clubs in the NBA and the US leagues.</summary>
    [Fact]
    public void The_sides_read_and_are_told_apart()
    {
        WithSave("career-pro-v0558.hwsave.gz", s =>
        {
            var clubs = s.League.Teams.Concat(s.World.Clubs).ToList();
            foreach (var a in s.League.Teams.Concat(s.World.Clubs.Where((_, i) => i % 7 == 0)))
                foreach (var b in clubs.Where(b => b != a))
                {
                    var (x, y) = ChoiceStory.Sides(a.PrimaryColor, a.SecondaryColor, b.PrimaryColor, b.SecondaryColor);
                    Assert.True(ThemeService.Contrast(Avalonia.Media.Colors.White, x) >= 4.5 && ThemeService.Contrast(Avalonia.Media.Colors.White, y) >= 4.5, $"{a.FullName} {b.FullName}");
                    Assert.True(ChoiceStory.Apart(x, y) >= ChoiceStory.LeastApart, $"{a.FullName} {x} {b.FullName} {y}");
                    Assert.True(ChoiceStory.Apart(ChoiceStory.Dim(x, y), y) >= 30 && ChoiceStory.Apart(ChoiceStory.Dim(y, x), x) >= 30, $"dimmed: {a.FullName} {x} {b.FullName} {y}");
                }
        });
    }

    private static void Settle(MainWindow w) { for (int i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static T Find<T>(MainWindow w, string name) where T : Control => w.GetVisualDescendants().OfType<T>().Single(x => x.Name == name);
    private static void Shot(MainWindow w, string name)
    {
        if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is not { Length: > 0 } dir) return;
        Directory.CreateDirectory(dir);
        w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"614-{name}.png"));
    }

    private void OnScreen(GameSession s, Action<MainViewModel, MainWindow> test)
    {
        var vm = new MainViewModel(); var win = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
        try { win.Show(); vm.AttachSession(s); Settle(win); test(vm, win); }
        finally { UiScale.Set(1.0); win.Close(); }
    }

    /// <summary>The flow on screen: nothing happens until the gold button; the stamp is what came back; every size reads clean.</summary>
    [AvaloniaFact]
    public void Picking_shows_and_only_the_gold_button_answers()
    {
        WithSave("career-pro-v0558.hwsave.gz", s =>
        {
            foreach (var x in s.World.Clubs.Where(c => c.Roster.Count > 13).Take(4).ToList()) { var extra = x.Roster.OrderBy(q => q.CurrentAbility).First(); x.Roster.Remove(extra); extra.TeamId = s.HumanTeam.Id; s.HumanTeam.Roster.Add(extra); }   // men to spare
            var bids = RealBids(s, 3); var loan = s.RequestsToAnswer().Single();   // the save has a real one, for Jordan Walsh
            Assert.NotNull(s.LetterOf(loan));
            bids = s.BidsToAnswer();
            OnScreen(s, (vm, win) =>
            {
                // The way in from "Needs you".
                var card = Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()).First(t => t.Key.StartsWith("bids-"));
                Assert.Equal("Decide", card.Button); Assert.True(Assistant.OpensChoice(card));
                Assert.Contains(Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()), t => Assistant.IsLoanAsk(t) && Assistant.OpensChoice(t));
                vm.OpenChoice(); Settle(win);
                var inbox = Assert.IsType<InboxViewModel>(vm.CurrentPage);
                var st = inbox.Story!; Assert.Same(bids[0], st.Bid); Assert.Equal(s.LetterOf(st.Bid!)!.Id, inbox.Selected!.Message.Id);
                Assert.False(st.CanAct); Assert.Equal("Pick a side", st.Label); Assert.Equal(bids.Count + s.RequestsToAnswer().Count - 1, st.Chips.Count);

                // A click on each side of the slant takes that side: high up, the left side reaches past the middle; low down it stops short of it.
                var stage = Find<Panel>(win, "Stage");
                void Click(double x, double y) { var at = stage.TranslatePoint(new Point(stage.Bounds.Width * x, stage.Bounds.Height * y), win)!.Value; win.MouseDown(at, MouseButton.Left); win.MouseUp(at, MouseButton.Left); Settle(win); }
                var before = (s.Inbox.Count, s.HumanTeam.Money.Balance, s.HumanTeam.Roster.Count, s.IncomingBids.Count, s.LoanOffers.Count);
                Click(0.52, 0.01); Assert.True(st.IsKeep); Click(0.48, 0.99); Assert.True(st.IsGo); Click(0.1, 0.5); Assert.True(st.IsKeep); Click(0.9, 0.5); Assert.True(st.IsGo);
                Assert.Equal(before, (s.Inbox.Count, s.HumanTeam.Money.Balance, s.HumanTeam.Roster.Count, s.IncomingBids.Count, s.LoanOffers.Count));
                Assert.Equal($"Sell {st.Player.LastName}", st.Label); win.MouseMove(new Point(2, 2)); Settle(win);   // no tooltip in the pictures

                var wrong = new List<string>();
                foreach (var (name, w, h, scale) in new[] { ("1480", 1480, 900, 1.0), ("1280", 1280, 800, 1.0), ("130", 1280, 800, 1.3), ("short", 1100, 700, 1.3) })
                {
                    win.Width = w; win.Height = h; UiScale.Set(scale); Settle(win);
                    foreach (var side in new[] { "", ChoiceStory.Keep, ChoiceStory.Go })
                    {
                        st.Side = side; Settle(win); Shot(win, $"bid-{name}-{(side == "" ? "open" : side)}");
                        wrong.AddRange(LayoutCheck.Scan(win).Select(x => $"{name} {side}: {x}"));
                    }
                }
                win.Width = 1480; win.Height = 900; UiScale.Set(1.0); Settle(win);

                // Back to the list and in again by the button over the letter.
                st.BackCommand.Execute(null); Settle(win); Assert.Null(inbox.Story); Shot(win, "list");
                inbox.Refresh(); Assert.Null(inbox.Story);   // it doesn't open by itself again
                Find<Button>(win, "DecideButton").Command!.Execute(null); Settle(win); st = inbox.Story!; Assert.NotNull(st);

                // Keep him: turned down, the letter says so, and "Next" goes on.
                var kept = st.Bid!; var letter = s.LetterOf(kept)!; var others = s.BidsToAnswer().Count(b => b.PlayerId == kept.PlayerId) - 1;
                st.Side = ChoiceStory.Keep; st.ActCommand.Execute(null); Settle(win);
                Assert.Equal(others > 0 ? "TURNED DOWN" : "KEPT", st.Stamp); Assert.Same(st, inbox.Story); Assert.DoesNotContain(kept, s.IncomingBids); Shot(win, "bid-kept");
                wrong.AddRange(LayoutCheck.Scan(win).Select(x => "kept: " + x));
                Assert.Equal("Next", st.Label); st.ActCommand.Execute(null); Settle(win);
                Assert.NotSame(st, inbox.Story); Assert.NotNull(inbox.Story);

                // Sell until one goes: the stamp is never ahead of the truth.
                while (s.BidsToAnswer().Count > 0)
                {
                    var now = inbox.Story!; if (now.Bid == null) { inbox.OpenChoice(); now = inbox.Story!; }
                    now.Side = ChoiceStory.Go; Assert.True(now.CanAct); now.ActCommand.Execute(null); Settle(win);
                    Assert.Equal(s.HumanTeam.Roster.Contains(now.Player) ? "HE STAYS" : "SOLD", now.Stamp);
                    _out.WriteLine($"{now.Stamp}: {now.Head}"); Shot(win, "bid-" + now.Stamp.Replace(' ', '-'));
                    wrong.AddRange(LayoutCheck.Scan(win).Select(x => $"{now.Stamp}: {x}"));
                    now.ActCommand.Execute(null); Settle(win);
                }

                // The loan is the last one.
                var ask = inbox.Story!; Assert.Same(loan, ask.Loan); Assert.Empty(ask.Chips);
                foreach (var (name, w, h, scale) in new[] { ("1480", 1480, 900, 1.0), ("1280", 1280, 800, 1.0), ("130", 1280, 800, 1.3) })
                {
                    win.Width = w; win.Height = h; UiScale.Set(scale); ask.Side = ChoiceStory.Go; Settle(win); Shot(win, $"loan-{name}");
                    wrong.AddRange(LayoutCheck.Scan(win).Select(x => $"loan {name}: {x}"));
                }
                ask.ActCommand.Execute(null); Settle(win); Assert.Equal("ON LOAN", ask.Stamp); Shot(win, "loan-done"); Assert.Equal("Back to Inbox", ask.Label);
                ask.ActCommand.Execute(null); Settle(win); Assert.Null(inbox.Story); Assert.True(inbox.ShowList);
                inbox.Selected = inbox.Items.First(i => i.Message.Id == letter.Id); Settle(win); Shot(win, "settled");
                Assert.Null(inbox.Story); Assert.True(inbox.Selected!.IsSettled); Assert.DoesNotContain("Accept or reject", inbox.Selected.BodyShown);
                Assert.True(wrong.Count == 0, string.Join("\n", wrong));
            });
        });
    }

    /// <summary>The roster minimum: the reason is there before anything is pressed, and the second answer can't be given when the first took the last spare man.</summary>
    [AvaloniaFact]
    public void A_blocked_sale_says_why_first()
    {
        WithSave("career-pro-v0558.hwsave.gz", s =>
        {
            var bids = RealBids(s, 3);
            while (s.HumanTeam.Roster.Count > s.MyRosterMin + 1) { var p = s.HumanTeam.Roster.Where(x => bids.All(b => b.PlayerId != x.Id)).OrderBy(x => x.CurrentAbility).First(); Assert.Null(s.Waive(p)); }
            OnScreen(s, (vm, win) =>
            {
                vm.OpenChoice(); var inbox = (InboxViewModel)vm.CurrentPage!; Settle(win); Assert.Equal("", inbox.Story!.Blocked);
                while (s.SaleBlocked() == null && s.BidsToAnswer().Count > 0) { inbox.Story!.Side = ChoiceStory.Go; inbox.Story.ActCommand.Execute(null); inbox.Story!.ActCommand.Execute(null); }
                if (s.BidsToAnswer().Count == 0) return;
                inbox.OpenChoice(); Settle(win); var st = inbox.Story!; Shot(win, "blocked");
                Assert.True(st.IsBlocked); Assert.Contains(win.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text == s.SaleBlocked());
                st.Side = ChoiceStory.Go; Assert.False(st.CanAct); Assert.False(st.ActCommand.CanExecute(null)); st.Side = ChoiceStory.Keep; Assert.True(st.CanAct);
                Assert.Empty(LayoutCheck.Scan(win));
            });
        });
    }

    /// <summary>The longest names on a narrow page, a star who wants to go, and an open choice that lapses while it is on screen.</summary>
    [AvaloniaFact]
    public void Long_names_a_star_who_wants_to_go_and_a_lapse()
    {
        WithSave("career-pro-v0558.hwsave.gz", s =>
        {
            var b = RealBids(s, 3)[0]; var p = s.HumanTeam.Roster.First(x => x.Id == b.PlayerId);
            var club = s.League.Teams.Where(t => t != s.HumanTeam).OrderByDescending(t => t.Name.Length).First();
            OnScreen(s, (vm, win) =>
            {
                vm.OpenChoice(); Settle(win); var inbox = (InboxViewModel)vm.CurrentPage!;
                string last = p.LastName; int was = b.FromTeamId;
                p.LastName = "Gilgeous-Alexander"; b.FromTeamId = club.Id; b.WantsToGo = true;
                try
                {
                    var wrong = new List<string>();
                    foreach (var (name, w, scale) in new[] { ("1480", 1480, 1.0), ("130", 1280, 1.3) })
                    {
                        win.Width = w; win.Height = 800; UiScale.Set(scale); inbox.OpenChoice(); inbox.Story!.Side = ChoiceStory.Go; Settle(win); Shot(win, $"long-{name}");
                        Assert.Contains("Gilgeous-Alexander", inbox.Story.Head); Assert.True(Find<Border>(win, "WantsAway").IsEffectivelyVisible);
                        wrong.AddRange(LayoutCheck.Scan(win).Select(x => $"{name}: {x}"));
                    }
                    Assert.True(wrong.Count == 0, string.Join("\n", wrong));
                }
                finally { p.LastName = last; b.FromTeamId = was; b.WantsToGo = false; }
                inbox.OpenChoice(); var open = inbox.Story!.Bid!;
                while (s.Today <= open.Expires) Days(s, 1);
                inbox.Refresh(); Assert.NotSame(open, inbox.Story?.Bid);
            });
        });
    }

    /// <summary>Looking changes nothing: the days after are the same with the choice opened, both sides tried and the list gone back to.</summary>
    [AvaloniaFact]
    public void Looking_changes_nothing()
    {
        string Play(bool look)
        {
            string told = "";
            WithSave("career-pro-v0558.hwsave.gz", s =>
            {
                RealBids(s, 3);
                    OnScreen(s, (vm, win) =>
                    {
                        if (!look) { vm.Navigate("Transactions"); Settle(win); return; }   // (the program itself saves as it opens a career, which takes a draw)
                        vm.OpenChoice(); var inbox = (InboxViewModel)vm.CurrentPage!;
                        for (int i = 0; i < 3; i++) { inbox.Story!.Side = ChoiceStory.Go; Settle(win); inbox.Story.Side = ChoiceStory.Keep; Settle(win); inbox.Refresh(); if (inbox.Story.Chips.Count > 0) inbox.Story.Chips[0].Open.Execute(null); }
                        inbox.Story!.BackCommand.Execute(null);
                    });
                Days(s, 8);
                told = $"{s.MyRecord} {s.HumanTeam.Money.Balance} {string.Join("|", s.Inbox.Select(m => m.Title))} {string.Join(",", s.Standings.All().Select(r => r.PointsFor))}";
            });
            return told;
        }
        Assert.Equal(Play(false), Play(true));
    }
}
