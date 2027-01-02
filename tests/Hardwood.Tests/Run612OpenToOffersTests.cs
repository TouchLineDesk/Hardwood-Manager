using System.IO.Compression;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Core.Guide;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 612 (K78; Danny, Dec 31: "mark a player as for sale, so clubs come with bids").</summary>
[Collection(SharedUiState.Name)]
public class Run612OpenToOffersTests
{
    private readonly ITestOutputHelper _out;
    public Run612OpenToOffersTests(ITestOutputHelper o) => _out = o;

    private static void WithSave(string fixture, Action<GameSession, string> test)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-612-{Guid.NewGuid():N}.hwsave");
        try
        {
            using (var from = new GZipStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "SaveFixtures", fixture)), CompressionMode.Decompress))
            using (var to = File.Create(path)) from.CopyTo(to);
            test(GameSession.Load(path), path);
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); try { File.Delete(path); } catch (IOException) { } }
    }

    private static void Days(GameSession s, int n)
    {
        for (int i = 0; i < n; i++) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
    }

    private static List<Player> Wanted(GameSession s) => s.HumanTeam.Roster.Where(p => s.CannotOffer(p) == null && s.BuyersFor(p).Clubs >= 3).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).ToList();

    [Fact]
    public void The_rules_in_numbers()
    {
        Assert.Equal(7_500_000, OpenOffers.Fee(10_000_000, 0));
        Assert.InRange(OpenOffers.Fee(10_000_000, 0.999), 9_400_000, 9_500_000);
        Player P(int loyalty, double morale = 60, bool out_ = false) => new() { FirstName = "A", LastName = "B", Morale = morale, TradeRequested = out_, Hidden = new() { Loyalty = loyalty } };
        Assert.Equal(6, OpenOffers.Mood(P(20, out_: true), 1));   // he asked to go
        Assert.Equal(0, OpenOffers.Mood(P(20, 40), 1));
        Assert.Equal(-12, OpenOffers.Mood(P(20), 1));
        Assert.True(OpenOffers.Mood(P(10), 2) < OpenOffers.Mood(P(10), 6) && OpenOffers.Mood(P(10), 6) < OpenOffers.Mood(P(10), 12));
    }

    /// <summary>January: clubs come within days, each once, for under his value; he feels it; a reload plays on the same; taking him off ends it.</summary>
    [Fact]
    public void In_January_clubs_answer_within_days()
    {
        WithSave("career-pro-v0558.hwsave.gz", (s, path) =>
        {
            Assert.Empty(s.Listings);   // an older save has none
            var p = Wanted(s).First(x => x.Morale >= 50 && !x.TradeRequested);
            double before = p.Morale; long value = s.ValueOf(p, s.MySalaryScale);
            _out.WriteLine(s.OfferForSale(p));
            Assert.True(s.UpForSale(p)); Assert.True(p.Morale < before);
            Assert.Contains(PeopleEngine.Factors(p, s.HumanTeam, 0.5, null, s.League.Finance, s.Today), f => f.reason == "You've put him up for sale" && f.effect < 0);
            double hurt = p.Morale;
            s.TakeOffSale(p); Assert.False(s.UpForSale(p)); Assert.Equal(0, p.ForSaleMood);
            s.OfferForSale(p); Assert.Equal(hurt, p.Morale);   // told once a window

            s.SaveNow();
            var twin = GameSession.Load(path); var q = twin.HumanTeam.Roster.First(x => x.Id == p.Id);
            Assert.True(twin.UpForSale(q)); Assert.Equal(p.ForSaleMood, q.ForSaleMood);
            var mine = s.IncomingBids.Count(b => b.PlayerId == p.Id);
            Days(s, 6);
            var bids = s.IncomingBids.Where(b => b.PlayerId == p.Id).Skip(mine).ToList();
            foreach (var m in s.Inbox.Where(m => m.Body.Contains("open to offers"))) _out.WriteLine($"{m.Date}: {m.Title}\n{m.Body}\n");
            Assert.Equal(2, s.Inbox.Count(m => m.Title == $"Bid for {p.Name}" && m.Body.Contains("open to offers")));
            Assert.All(bids, b => Assert.InRange(b.Fee, value / 2 - 10_000, (long)(value * 0.96)));
            Days(twin, 6);
            Assert.Equal(s.IncomingBids.Select(b => (b.PlayerId, b.FromTeamId, b.Fee, b.Expires)), twin.IncomingBids.Select(b => (b.PlayerId, b.FromTeamId, b.Fee, b.Expires)));

            // Turned down and put up again: no club comes back, and no more than three come in a window.
            foreach (var b in bids) s.RejectBid(b);
            s.TakeOffSale(p); s.OfferForSale(p);
            Days(s, s.Today.Day < 30 ? 30 - s.Today.Day : 0);
            var clubs = s.Listings.Single().Clubs;
            Assert.Equal(clubs.Distinct().Count(), clubs.Count); Assert.InRange(clubs.Count, 2, OpenOffers.MostClubs);
        });
    }

    /// <summary>Selling him: the fee comes in, and the listing goes with him. A man bought back later starts clean.</summary>
    [Fact]
    public void Selling_him_ends_it()
    {
        WithSave("career-summer-v0558.hwsave.gz", (s, _) =>
        {
            Assert.Null(s.OffersStart(s.HumanTeam.Roster[0]));   // free agency is open: clubs answer at once
            var men = Wanted(s).Take(3).ToList(); Assert.NotEmpty(men);
            foreach (var p in men)
            {
                string said = s.OfferForSale(p); _out.WriteLine(said);
                Assert.Contains("clubs have bid", said);
                var two = s.OpenBids.Where(b => b.PlayerId == p.Id && s.Listings.Single(l => l.PlayerId == p.Id).Clubs.Contains(b.FromTeamId)).ToList();
                Assert.Equal(OpenOffers.SummerClubs, two.Count); Assert.NotEqual(two[0].FromTeamId, two[1].FromTeamId);
                // The same club isn't after two of your men with one purse.
                Assert.Single(s.OpenBids.Where(b => b.FromTeamId == two[0].FromTeamId));
                long bank = s.HumanTeam.Money.Balance;
                s.AcceptBid(two[0]);
                if (s.HumanTeam.Roster.Contains(p)) continue;   // they couldn't agree terms
                Assert.Equal(bank + two[0].Fee, s.HumanTeam.Money.Balance);
                Assert.Equal(0, p.ForSaleMood); Assert.False(s.UpForSale(p)); Assert.DoesNotContain(p, s.ForSaleNow());
                Assert.DoesNotContain(s.OpenBids, b => b.PlayerId == p.Id);
            }
        });
    }

    /// <summary>Nobody can take a man on a huge wage: you're told once, with the reason. A man just signed, or bought cheap, isn't money on demand.</summary>
    [Fact]
    public void Who_cant_be_sold_and_why()
    {
        WithSave("career-pro-v0558.hwsave.gz", (s, _) =>
        {
            var dear = s.HumanTeam.Roster.Where(x => s.CannotOffer(x) == null && !x.IsHurt(s.Today)).OrderBy(x => x.CurrentAbility).ElementAt(3);
            dear.Contract!.Salary = 60_000_000; dear.Contract.Years = 3;
            Assert.Equal(0, s.BuyersFor(dear).Clubs);
            Assert.Contains("a year is more than", s.WhyNobodyBids(dear, s.BuyersFor(dear)));
            s.OfferForSale(dear); Days(s, 12);
            var told = Assert.Single(s.Inbox, m => m.Title == $"No bids for {dear.Name}"); _out.WriteLine(told.Body);

            var p = Wanted(s).First(); var ids = s.HumanTeam.WeeksTogether;
            foreach (var x in s.HumanTeam.Roster) ids[x.Id] = 40;
            p.Contract!.StartSeason = s.League.Season;
            ids[p.Id] = 2; Assert.Contains("only just joined", s.CannotOffer(p));
            int began = p.Contract!.StartSeason;
            p.Contract.StartSeason = s.League.Season - 1; Assert.Null(s.CannotOffer(p));   // back from a loan: his weeks start again, he isn't new
            p.Contract.StartSeason = began;
            ids[p.Id] = 12; p.Draft = null; s.TransferLog.RemoveAll(r => r.PlayerId == p.Id);
            p.Contract!.Salary = 1_200_000;
            Assert.All(s.BuyersFor(p).Offers, o => Assert.True(o.Fee <= 480_000));
            s.TransferLog.Add(new TransferRecord(s.Today.AddDays(-100), p.Id, p.Name, 1, "x", s.HumanTeam.Id, "y", 2_000_000));
            Assert.NotEmpty(s.BuyersFor(p).Offers); Assert.All(s.BuyersFor(p).Offers, o => Assert.True(o.Fee <= 2_000_000));
        });
    }

    /// <summary>Two bigger clubs bid for a man who wants to go: turning one down, with the other still there, denies him nothing; the last one
    /// does, once, also when both lapse on one day.</summary>
    [Theory] [InlineData(false)] [InlineData(true)]
    public void Only_the_last_no_counts(bool lapse)
    {
        WithSave("career-abroad-v0558.hwsave.gz", (s, _) =>
        {
            var p = s.HumanTeam.Roster.OrderByDescending(x => x.CurrentAbility).First(x => x.Contract is { Years: >= 1 });
            s.IncomingBids.Clear(); s.Promises.RemoveAll(x => x.PlayerId == p.Id);
            s.Promises.Add(new Promise { PlayerId = p.Id, TeamId = s.HumanTeam.Id, Made = s.Today.AddDays(-200), Kind = Promise.Move, Until = new DateOnly(s.Today.Year, 1, 31) });
            IncomingBid Bid(int i) => new() { PlayerId = p.Id, FromTeamId = s.League.Teams[i].Id, Fee = 1_000_000 * (i + 1), Expires = lapse ? s.Today : s.Today.AddDays(5), WantsToGo = true, WageThere = 5_000_000 + i };
            s.IncomingBids.Add(Bid(0)); s.IncomingBids.Add(Bid(1));
            bool Broken() => s.Inbox.Any(m => m.Title == $"Promise broken: {p.Name}");
            if (lapse) Days(s, 2);
            else
            {
                Assert.Null(s.RejectBid(s.IncomingBids[0])); Assert.False(Broken()); Assert.NotNull(s.MovePromise(p));
                Assert.Contains("broke your promise", s.RejectBid(s.IncomingBids[0]));
            }
            Assert.True(Broken());
            Assert.DoesNotContain(s.OpenDecisions, d => d.Topic == GameSession.DeniedTopic && d.PlayerIds.Contains(p.Id));
        });
    }

    /// <summary>A man in his last year can't be sold after January, and late January says that it's too late before you decide.</summary>
    [Fact]
    public void Too_late_is_said_first()
    {
        WithSave("career-pro-v0558.hwsave.gz", (s, _) =>
        {
            var last = s.HumanTeam.Roster.First(p => s.CannotOffer(p) == null && s.EndsThisSummer(p, s.HumanTeam));
            var longer = s.HumanTeam.Roster.First(p => s.CannotOffer(p) == null && !s.EndsThisSummer(p, s.HumanTeam));
            Assert.Null(s.OffersStart(longer));
            Days(s, 28 - s.Today.Day);
            if (s.HumanTeam.Roster.Contains(longer)) Assert.Contains("too late", s.OffersStart(longer));
            Assert.Contains("last chance", s.CannotOffer(last));
            Days(s, 20);
            Assert.Contains("last chance", s.CannotOffer(last));
            if (s.HumanTeam.Roster.Contains(longer) && s.CannotOffer(longer) == null) Assert.Contains("in the summer", s.OfferForSale(longer));
        });
    }

    /// <summary>A man you lent is no new face when he's back; a man in his last year comes off the list when January is over.</summary>
    [Fact]
    public void Back_from_a_loan_and_after_January()
    {
        WithSave("career-pro-v0558.hwsave.gz", (s, _) =>
        {
            foreach (var x in s.HumanTeam.Roster) s.HumanTeam.WeeksTogether[x.Id] = 40;
            var last = s.HumanTeam.Roster.First(p => s.CannotOffer(p) == null && s.EndsThisSummer(p, s.HumanTeam));
            last.Contract!.Salary = 60_000_000;   // nobody buys him
            s.OfferForSale(last);
            var lent = s.HumanTeam.Roster.OrderBy(p => p.CurrentAbility).First(p => p != last && s.CannotOffer(p) == null && p.Contract!.Years >= 2);
            lent.Contract!.StartSeason = s.League.Season;
            var borrower = s.World.Competitions.First(c => c.Key == UsaPyramid.Tier2).Clubs[0];
            s.StartLoan(lent, s.HumanTeam, borrower, 100_000);
            Assert.Contains("isn't your player", s.CannotOffer(lent));
            for (int i = 0; i < 400 && lent.TeamId != s.HumanTeam.Id; i++) { if (s.Phase == SessionPhase.Offseason) break; Days(s, 1); if (s.Today is { Month: 2, Day: 2 }) { Assert.Empty(s.Listings); Assert.Equal(0, last.ForSaleMood); } }
            Assert.Equal(s.HumanTeam.Id, lent.TeamId);
            Assert.True(s.HumanTeam.WeeksTogether[lent.Id] >= 40);
            Assert.Null(s.CannotOffer(lent));
        });
    }

    /// <summary>A new job leaves the listings behind, and a man who asks out while he's up is glad of it.</summary>
    [Fact]
    public void His_view_turns_when_he_asks_out()
    {
        WithSave("career-pro-v0558.hwsave.gz", (s, _) =>
        {
            var p = s.HumanTeam.Roster.Where(x => s.CannotOffer(x) == null && x.Morale >= 50 && !x.TradeRequested).OrderByDescending(x => x.CurrentAbility).First();
            s.OfferForSale(p); Assert.True(p.ForSaleMood < 0);
            p.TradeRequested = true; Days(s, 1);
            if (s.HumanTeam.Roster.Contains(p) && p.TradeRequested) Assert.Equal(6, p.ForSaleMood);
        });
    }

    /// <summary>A club in a relegation place in January: the assistant names one man worth selling, once, and not when somebody is up already.</summary>
    [Fact]
    public void The_assistant_points_a_club_going_down_at_the_market()
    {
        var probe = GameSession.NewGame(31, 1, null);
        var s = GameSession.NewGame(31, probe.League.Teams.OrderByDescending(t => QuickSim.Strength(t)).ThenBy(t => t.Id).ElementAt(29).Id, null);   // 11-25 by January
        GuideTask? Card() => Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()).FirstOrDefault(t => t.Key.StartsWith("sell-"));
        for (int i = 0; i < 120 && !(s.Today.Month == 1 && s.Today.Day == 2); i++) { if (s.Today.Month != 1) Assert.Null(s.SaleIdea()); s.AdvanceDay(); }
        _out.WriteLine($"{s.HumanTeam.FullName} {s.MyRecord}");
        var man = s.SaleIdea(); Assert.NotNull(man);
        Assert.True(s.BuyersFor(man).Clubs >= 2);
        var card = Card(); Assert.NotNull(card); _out.WriteLine($"{card.Title}\n{card.Detail}");
        Assert.Contains(man.Name, card.Title); Assert.Equal("Transactions", card.Page);
        s.OfferForSale(man); Assert.Null(s.SaleIdea()); Assert.Null(Card());
    }

    /// <summary>On screen: his own page's button, what it would do, the list and the way back, at three sizes.</summary>
    [AvaloniaFact]
    public void The_page_shows_it()
    {
        WithSave("career-pro-v0558.hwsave.gz", (s, _) =>
        {
            var vm = new MainViewModel(); var win = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            void Settle() { for (int i = 0; i < 4; i++) { Dispatcher.UIThread.RunJobs(); win.UpdateLayout(); } }
            void Shot(string name)
            {
                if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is not { Length: > 0 } dir) return;
                using var f = win.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"612-{name}.png"));
            }
            bool Shown(string text) => win.GetVisualDescendants().OfType<TextBlock>().Any(t => t.IsEffectivelyVisible && t.Text?.Contains(text) == true);
            try
            {
                win.Show(); vm.AttachSession(s); Settle();
                var p = Wanted(s).First();
                foreach (var (name, w, scale) in new[] { ("1480", 1480, 1.0), ("1280", 1280, 1.0), ("130", 1280, 1.3) })
                {
                    win.Width = w; UiScale.Set(scale); vm.ShowPlayer(p); Settle(); Shot($"player-{name}");
                    var button = win.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "SaleButton" && b.IsEffectivelyVisible);
                    Assert.Equal("Offer for sale", button.Content);
                    Assert.True(win.GetVisualDescendants().OfType<WrapPanel>().Single(x => x.Name == "PlayerHead").Bounds.Width > 250);   // room for his name
                }
                ((PlayerViewModel)vm.CurrentPage!).OpenSale(); Settle();
                var tx = Assert.IsType<TransactionsViewModel>(vm.CurrentPage);
                Assert.True(tx.IsIncoming); Assert.Equal(p, tx.SalePick?.Player); Assert.True(tx.CanOffer); Assert.Equal(3, tx.SaleFacts.Count);
                Assert.False(tx.SaleAsked);   // the view brought the card into view
                var card = win.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "SaleCard");
                Shot("pick-130");
                win.Width = 1480; UiScale.Set(1.0); Settle(); card.BringIntoView(); Settle(); Shot("pick-1480");
                tx.OfferHimCommand.Execute(null); Settle();
                Assert.True(s.UpForSale(p)); Assert.Equal(p, Assert.Single(tx.ForSale).Player);
                Assert.True(Shown("is open to offers.")); Assert.DoesNotContain(tx.SalePicks, x => x.Player == p);
                Days(s, 3); tx.Refresh(); Settle(); Shot("bids-1480");
                Assert.Contains(tx.Incoming, c => c.Player == p); Assert.Equal("", tx.IncomingReply);   // two days ago's answer is gone
                card.BringIntoView(); Settle(); Shot("list-1480");
                win.Width = 1280; UiScale.Set(1.3); Settle(); card.BringIntoView(); Settle(); Shot("list-130");
                tx.ForSale.Single().TakeOff.Execute(null); Settle();
                Assert.False(s.UpForSale(p)); Assert.Empty(tx.ForSale);
            }
            finally { UiScale.Set(1.0); win.Close(); }
        });
    }
}
