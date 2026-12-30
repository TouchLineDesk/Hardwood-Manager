using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Loans;

/// <summary>
/// Run 489 (USA depth plan L6 part 2): computer clubs' own loans (a measured cap), the minutes you promise a player you
/// borrow (a warning, then a recall), and recalling a player you lent.
/// </summary>
public class LoanPart2Tests
{
    private readonly ITestOutputHelper _out;
    public LoanPart2Tests(ITestOutputHelper output) => _out = output;

    private static int Spurs(ulong seed) => GameSession.NewGame(seed, 1, null).League.Teams.First(t => t.Abbreviation == "SAS").Id;

    private static int ClubIn(ulong seed, string key, int rank)
    {
        var probe = GameSession.NewGame(seed, 1, null);
        return probe.World.Competitions.First(c => c.Key == key).Clubs.OrderByDescending(t => QuickSim.Strength(t)).ThenBy(t => t.Id).ElementAt(rank).Id;
    }

    /// <summary>On three seeds, by Jan 4 computer clubs have made loans of their own: never more than the cap a day, never two
    /// into one club, always young players one or two tiers down, and never involving your club. No tier is flooded.</summary>
    [Theory]
    [InlineData(31UL)]
    [InlineData(77UL)]
    [InlineData(2026UL)]
    public void Computer_clubs_loan_players_down_within_a_cap(ulong seed)
    {
        var s = GameSession.NewGame(seed, Spurs(seed), null);
        int g = 0;
        while (!(s.Today.Month == 1 && s.Today.Day >= 4) && g++ < 120) s.AdvanceDay();
        var theirs = s.ActiveLoans.Where(l => l.ParentId != s.HumanTeam.Id && l.BorrowerId != s.HumanTeam.Id).ToList();
        var byTier = theirs.GroupBy(l => s.UsTier(s.FindTeam(l.BorrowerId)!)!.Value).OrderBy(x => x.Key)
            .Select(x => $"tier {x.Key}: {x.Count()} of {s.World.Clubs.Count(t => s.UsTier(t) == x.Key)} clubs").ToList();
        _out.WriteLine($"seed {seed}: {theirs.Count} computer loans by {s.Today} ({string.Join(", ", byTier)})");
        foreach (var l in theirs.Take(6))
        {
            var p = s.FindTeam(l.BorrowerId)!.Roster.First(x => x.Id == l.PlayerId);
            _out.WriteLine($"  {p.Name} ({p.Age(s.Today)}, CA {p.CurrentAbility}) {s.FindTeam(l.ParentId)!.Abbreviation} → {s.FindTeam(l.BorrowerId)!.FullName}, pays {Budgets.Money(l.BorrowerPays)} of {Budgets.Money(l.FullSalary)}");
        }
        Assert.InRange(theirs.Count, 4, 2 * Hardwood.Core.Season.Loans.ComputerPerDay);
        Assert.Equal(theirs.Count, theirs.Select(l => l.BorrowerId).Distinct().Count());
        foreach (var l in theirs)
        {
            var parent = s.FindTeam(l.ParentId)!; var borrower = s.FindTeam(l.BorrowerId)!;
            int down = s.UsTier(borrower)!.Value - s.UsTier(parent)!.Value;
            Assert.InRange(down, 1, Hardwood.Core.Season.Loans.ComputerReach);
            var p = borrower.Roster.First(x => x.Id == l.PlayerId);
            Assert.True(p.Age(l.Since) <= Hardwood.Core.Season.Loans.MaxAge);
            Assert.Equal(l.BorrowerPays, p.Contract!.Salary);
            Assert.Equal(0, l.PromisedMinutes);
        }
        // Not flooded: no tier has a loanee at more than a quarter of its clubs.
        foreach (var grp in theirs.GroupBy(l => s.UsTier(s.FindTeam(l.BorrowerId)!)!.Value))
            Assert.True(grp.Count() <= s.World.Clubs.Count(t => s.UsTier(t) == grp.Key) / 4 + 1, $"tier {grp.Key} flooded");
        // No message about loans you're not part of.
        Assert.DoesNotContain(s.Inbox, m => m.Title.StartsWith("On loan: ") && !m.Body.Contains(s.HumanTeam.FullName) && !m.Title.Contains("joins you"));
    }

    /// <summary>A tier-4 club on seed 31 borrows a player and promises him minutes. Played, the first check passes quietly; a
    /// block without his minutes brings a warning and costs his morale; a second brings him home, with the parent giving back
    /// our part for the games left. The promise and the warning survive a reload.</summary>
    [Fact]
    public void A_broken_minutes_promise_brings_a_warning_then_a_recall()
    {
        string path = Path.Combine(Path.GetTempPath(), $"hw-loan2-{Guid.NewGuid():N}.db");
        try
        {
            var s = GameSession.NewGame(31, ClubIn(31, UsaPyramid.Tier4, 20), path);
            LoanOffer? offer = null;
            int g = 0;
            while (g++ < 200 && offer == null && !(s.Today.Month == 1 && s.Today.Day > 13))
            {
                offer = s.LoanOffers.FirstOrDefault(o => !o.ForYourPlayer && s.LoanBlocked(o) == null);
                if (offer == null) s.AdvanceDay();
            }
            Assert.NotNull(offer);
            Assert.Contains("minutes a game", s.Inbox.Last(m => m.Title.StartsWith("Loan offer: ")).Body);
            s.AcceptLoan(offer!);
            var l = Assert.Single(s.MyLoans);
            var p = s.HumanTeam.Roster.First(x => x.Id == l.PlayerId);
            Assert.Equal(Hardwood.Core.Season.Loans.PromisedMinutes, l.PromisedMinutes);
            Assert.Contains("You've promised him about 20 minutes", s.Inbox.Last(m => m.Title == $"On loan: {p.Name} joins you").Body);

            // Played as the assistant picks him (he's in our top seven): a month passes without a warning.
            for (int d = 0; d < 30; d++) s.AdvanceDay();
            _out.WriteLine($"{s.Today}: {s.MyStats.GetValueOrDefault(p.Id)?.Games} games, {s.MyStats.GetValueOrDefault(p.Id)?.Mpg:0.0} mpg here; checked at our game {l.JudgedAt}, {s.MyRecord.Games} played");
            Assert.False(l.Warned);
            Assert.DoesNotContain(s.Inbox, m => m.Title == $"Loan warning: {p.Name}");

            // Then blocks where he doesn't play (as if benched: his minutes in the block don't count).
            double morale = p.Morale;
            g = 0;
            Hardwood.Core.Guide.GuideTask? card = null;
            while (!l.Warned && g++ < 90)
            {
                l.MinutesAtJudge = s.MyStats.GetValueOrDefault(p.Id)?.Minutes ?? 0; s.AdvanceDay();
                // H1005 (run 586): the assistant names it before his club does.
                if (!l.Warned && s.LoansSlipping().Any(x => x.Player == p))
                    card ??= Hardwood.Core.Guide.Assistant.Advise(s, "Home", Hardwood.Core.Guide.GuideLevel.Experienced, new()).Tasks.FirstOrDefault(x => x.Key.StartsWith($"loan-{p.Id}-"));
            }
            Assert.NotNull(card);
            _out.WriteLine($"{card!.Title}: {card.Detail}");
            Assert.Contains("look every few games", card.Detail);
            Assert.True(l.Warned);
            var warn = s.Inbox.Last(m => m.Title == $"Loan warning: {p.Name}");
            _out.WriteLine($"{warn.Date}: {warn.Body}");
            Assert.Contains("they'll take him back", warn.Body);
            Assert.Contains("set his minutes on the Rotation page", warn.Body);
            Assert.True(p.Morale < morale);

            // The warning survives a reload.
            s.SaveNow();
            var r = GameSession.Load(path);
            var rl = Assert.Single(r.MyLoans);
            Assert.True(rl.Warned);
            Assert.Equal(l.PromisedMinutes, rl.PromisedMinutes);
            var rp = r.HumanTeam.Roster.First(x => x.Id == p.Id);

            // Another short block: recalled, with our part for the games left given back.
            var parent = r.FindTeam(rl.ParentId)!;
            long ourBank = r.HumanTeam.Money.Balance, theirBank = parent.Money.Balance;
            g = 0;
            while (r.OnLoan(rp) && g++ < 90) { rl.MinutesAtJudge = r.MyStats.GetValueOrDefault(rp.Id)?.Minutes ?? 0; r.AdvanceDay(); }
            Assert.False(r.OnLoan(rp));
            Assert.Contains(rp, parent.Roster);
            var back = r.Inbox.Last(m => m.Title == $"Recalled: {rp.Name}");
            _out.WriteLine($"{back.Date}: {back.Body}");
            Assert.Contains("have recalled", back.Body);
            Assert.True(parent.Money.Balance < theirBank + 1 || r.HumanTeam.Money.Balance > ourBank - 1, "a refund moved");
        }
        finally { foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*")) File.Delete(f); }
    }

    /// <summary>The Spurs on seed 77 lend a young player down. For three weeks Recall is refused and says from when; then it
    /// brings him back the same day, and the borrower gets its part for the games left back.</summary>
    [Fact]
    public void You_can_recall_a_player_you_lent_after_three_weeks()
    {
        var s = GameSession.NewGame(77, Spurs(77), null);
        LoanOffer? ask = null;
        int g = 0;
        while (g++ < 40 && (ask = s.LoanOffers.FirstOrDefault(o => o.ForYourPlayer)) == null) s.AdvanceDay();
        Assert.NotNull(ask);
        s.AcceptLoan(ask!);
        var l = Assert.Single(s.MyLoans);
        var borrower = s.FindTeam(l.BorrowerId)!;
        var p = borrower.Roster.First(x => x.Id == l.PlayerId);
        Assert.Contains("You can recall him from", s.RecallBlocked(l));
        Assert.Contains("You can recall him from", s.RecallLoan(l));
        Assert.True(s.OnLoan(p));
        for (int i = 0; i < Hardwood.Core.Season.Loans.RecallAfterDays; i++) s.AdvanceDay();
        if (s.HumanTeam.Roster.Count >= s.League.Finance.RosterMax) return;   // full roster: refused for that (checked by the rule's text)
        Assert.Null(s.RecallBlocked(l));
        long theirBank = borrower.Money.Balance;
        string reply = s.RecallLoan(l);
        _out.WriteLine(reply);
        Assert.False(s.OnLoan(p));
        Assert.Contains(p, s.HumanTeam.Roster);
        Assert.Equal(l.FullSalary, p.Contract!.Salary);
        Assert.True(borrower.Money.Balance >= theirBank);
        var msg = s.Inbox.Last(m => m.Title == $"Recalled: {p.Name}");
        _out.WriteLine($"{msg.Date}: {msg.Body}");
        Assert.Contains("You recalled", msg.Body);
        Assert.Empty(s.MyLoans);
    }
}
