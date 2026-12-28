using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Loans;

/// <summary>
/// Run 488 (USA depth plan L6, part 1; Danny's answer 2: "loans: yes, any player"): a bigger US club offers a lower club's
/// coach one of its young players for the rest of the season, and a lower club asks a bigger club's coach for one of his. On
/// loan he plays for the borrower on the borrower's part of his wage, can't be sold or released, survives a reload, and goes
/// back on his full wage when a season is over. The offers are hashed, so two sessions make the same ones.
/// </summary>
public class LoanTests
{
    private readonly ITestOutputHelper _out;
    public LoanTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void The_rules_in_numbers()
    {
        Assert.Equal(0.5, Hardwood.Core.Season.Loans.BorrowerShare(1));
        Assert.Equal(0.3, Hardwood.Core.Season.Loans.BorrowerShare(2));
        Assert.Equal(0.15, Hardwood.Core.Season.Loans.BorrowerShare(4));
        Assert.Equal(1_500_000, Hardwood.Core.Season.Loans.BorrowerPays(3_000_000, 1));
        Assert.Equal(10_000, Hardwood.Core.Season.Loans.BorrowerPays(20_000, 4));   // never below $10K
        Assert.Equal(750_000, Hardwood.Core.Season.Loans.PaidNow(1_500_000, 0.5));
        Assert.Equal("two tiers down", Hardwood.Core.Season.Loans.TiersWords(2));
    }

    private static int ClubIn(ulong seed, string key, int rank)
    {
        var probe = GameSession.NewGame(seed, 1, null);
        return probe.World.Competitions.First(c => c.Key == key).Clubs.OrderByDescending(t => QuickSim.Strength(t)).ThenBy(t => t.Id).ElementAt(rank).Id;
    }

    /// <summary>Plays on until an open offer of the wanted kind is waiting (at most to Jan 13 of the first season).</summary>
    private static LoanOffer? WaitFor(GameSession s, bool forYourPlayer)
    {
        int g = 0;
        while (g++ < 200 && !(s.Today.Month == 1 && s.Today.Day > 13))
        {
            if (s.LoanOffers.FirstOrDefault(o => o.ForYourPlayer == forYourPlayer && s.LoanBlocked(o) == null) is { } o) return o;
            s.AdvanceDay();
        }
        return null;
    }

    /// <summary>A tier-4 club on seed 31 and a tier-3 club on 2026: a bigger club offers a young player who'd start. Taken on,
    /// he plays here on our part of his wage; the parent's payroll keeps the rest; he can't be released; a reload keeps it all;
    /// and when our season ends he goes back on his full wage.</summary>
    [Theory]
    [InlineData(31UL, UsaPyramid.Tier4, 20)]
    [InlineData(2026UL, UsaPyramid.Tier3, 24)]
    public void A_lower_club_borrows_and_gives_him_back(ulong seed, string tier, int rank)
    {
        string path = Path.Combine(Path.GetTempPath(), $"hw-loan-{seed}-{Guid.NewGuid():N}.db");
        string twinPath = path + ".twin.db";
        try
        {
            int id = ClubIn(seed, tier, rank);
            var s = GameSession.NewGame(seed, id, path);
            var twin = GameSession.NewGame(seed, id, twinPath);
            var offer = WaitFor(s, forYourPlayer: false);
            Assert.NotNull(offer);
            WaitFor(twin, forYourPlayer: false);
            // Hashed: the twin got the same offers on the same days.
            Assert.Equal(s.Inbox.Where(m => m.Title.StartsWith("Loan ")).Select(m => (m.Date, m.Title, m.Body)),
                         twin.Inbox.Where(m => m.Title.StartsWith("Loan ")).Select(m => (m.Date, m.Title, m.Body)));
            var msg = s.Inbox.Last(m => m.Title.StartsWith("Loan offer: "));
            _out.WriteLine($"{s.HumanTeam.FullName}: {msg.Date} {msg.Title}\n{msg.Body}");
            Assert.Contains(msg.Date.Day, new[] { 18, 3, 12 });
            Assert.Matches(@"You'd pay \$[\d.]+[MK] a year of his \$[\d.]+[MK] wage \(\d+%\)", msg.Body);

            var parent = s.FindTeam(offer!.ParentId)!;
            var p = parent.Roster.First(x => x.Id == offer.PlayerId);
            long full = p.Contract!.Salary, parentPayroll = ContractMarket.Payroll(parent), bank = s.HumanTeam.Money.Balance;
            Assert.True(s.UsTier(parent) < s.UsTier(s.HumanTeam));
            Assert.True(p.Age(s.Today) <= Hardwood.Core.Season.Loans.MaxAge);
            string reply = s.AcceptLoan(offer);
            _out.WriteLine(reply);
            Assert.Contains("joins you on loan", reply);
            Assert.Contains(p, s.HumanTeam.Roster);
            Assert.DoesNotContain(p, parent.Roster);
            Assert.True(s.OnLoan(p));
            Assert.Equal(offer.BorrowerPays, p.Contract.Salary);
            Assert.Equal(parentPayroll - offer.BorrowerPays, ContractMarket.Payroll(parent));   // the parent's payroll still carries its part
            Assert.True(s.HumanTeam.Money.Balance <= bank);
            Assert.Contains("on loan from", s.Waive(p));
            Assert.DoesNotContain(s.Market(), x => x.player == p);

            // A reload keeps the loan, his wage here and the parent's part.
            s.SaveNow();
            var l = GameSession.Load(path);
            var lp = l.HumanTeam.Roster.First(x => x.Id == p.Id);
            Assert.True(l.OnLoan(lp));
            Assert.Equal(offer.BorrowerPays, lp.Contract!.Salary);
            Assert.Equal(parentPayroll - offer.BorrowerPays, ContractMarket.Payroll(l.FindTeam(parent.Id)!));

            // Our season ends: he goes back on his full wage, with a line. No minutes were promised here: a parent that recalls him for a
            // broken promise is LoanPart2Tests' (run 564: on seed 2026 he got 17 minutes of the 20 and went home in April).
            l.ActiveLoans.First(x => x.PlayerId == p.Id).PromisedMinutes = 0;
            int g = 0;
            while (l.OnLoan(lp) && g++ < 260) l.AdvanceDay();
            Assert.False(l.OnLoan(lp));
            foreach (var m in l.Inbox.Where(m => m.Title.EndsWith(p.Name))) _out.WriteLine($"  {m.Date} {m.Title}: {m.Body}");
            var back = l.FindTeam(parent.Id)!;
            Assert.Contains(lp, back.Roster);
            Assert.Equal(full, lp.Contract!.Salary);
            Assert.Equal(l.ActiveLoans.Where(x => x.ParentId == back.Id).Sum(x => x.FullSalary - x.BorrowerPays), back.LoanedOutWages);   // run 489: its other loans
            var over = l.Inbox.Last(m => m.Title == $"Loan over: {p.Name}");
            _out.WriteLine($"{over.Date}: {over.Body}");
            Assert.Contains("the season is over", over.Body);
            Assert.True(l.Phase != SessionPhase.Offseason || over.Date <= l.Today);
        }
        finally { foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*")) File.Delete(f); }
    }

    /// <summary>An NBA club (the Spurs on seed 77) and a G League club on 31: a lower club asks to borrow a young player outside the
    /// rotation. Lent, he plays there on their part of his wage, and comes back when their season is over.</summary>
    [Theory]
    [InlineData(77UL, null)]
    [InlineData(31UL, UsaPyramid.Tier2)]
    public void A_bigger_club_lends_a_young_player_down(ulong seed, string? tier)
    {
        var probe = GameSession.NewGame(seed, 1, null);
        int id = tier == null ? probe.League.Teams.First(t => t.Abbreviation == "SAS").Id : ClubIn(seed, tier, 3);
        var s = GameSession.NewGame(seed, id, null);
        var ask = WaitFor(s, forYourPlayer: true);
        Assert.NotNull(ask);
        var msg = s.Inbox.Last(m => m.Title.StartsWith("Loan request: "));
        _out.WriteLine($"{s.HumanTeam.FullName}: {msg.Date} {msg.Title}\n{msg.Body}");
        Assert.Contains("ask to borrow", msg.Body);
        var p = s.HumanTeam.Roster.First(x => x.Id == ask!.PlayerId);
        var borrower = s.FindTeam(ask!.BorrowerId)!;
        Assert.True(s.UsTier(borrower) > s.UsTier(s.HumanTeam));
        // He isn't one of our best nine.
        Assert.True(s.HumanTeam.Roster.Count(x => x.CurrentAbility > p.CurrentAbility) >= Hardwood.Core.Season.Loans.ParentKeeps - 1);
        long full = p.Contract!.Salary, payroll = ContractMarket.Payroll(s.HumanTeam);
        Assert.Contains("on loan", s.AcceptLoan(ask));
        Assert.Contains(p, borrower.Roster);
        Assert.Equal(ask.BorrowerPays, p.Contract.Salary);
        Assert.Equal(payroll - ask.BorrowerPays, ContractMarket.Payroll(s.HumanTeam));   // we keep paying our part
        Assert.Contains(s.Inbox, m => m.Title == $"On loan: {p.Name} to {borrower.FullName}");
        int g = 0;
        while (s.OnLoan(p) && g++ < 300) s.AdvanceDay();
        Assert.False(s.OnLoan(p));
        Assert.Contains(p, s.HumanTeam.Roster);
        Assert.Equal(full, p.Contract.Salary);
        var back = s.Inbox.Last(m => m.Title == $"Back from loan: {p.Name}");
        _out.WriteLine($"{back.Date}: {back.Body}");
        Assert.Contains("played", back.Body);
    }
}
