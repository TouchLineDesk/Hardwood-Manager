using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// Money buys things, part 1 (item M, #281): your club's facilities. Each summer the front office brings the owner's
/// fundable projects to the Board page; you approve or decline them, or let the general manager decide (D10, #249).
/// </summary>
public sealed partial class GameSession
{
    /// <summary>Your club runs facilities (pro clubs only; college programs come in part 2).</summary>
    public bool HasFacilities => Employed && !InCollege;
    /// <summary>Your club's facilities (anything left from the retired academy, #291, is dropped as you look).</summary>
    public ClubFacilities MyFacilities { get { var f = HumanTeam.Money.Facilities; f.DropRetired(); return f; } }

    /// <summary>Run 360: what your facilities cost to run, as the summer's books charge it (Budgets.Summer: the league's real size counts).</summary>
    public long MyRunningCosts
    {
        get
        {
            double scale = InNabl ? 1 : HumanLeague?.Profile.SalaryScale ?? 1;
            IReadOnlyList<Team> clubs = InNabl ? League.Teams : HumanLeague?.Clubs ?? (IReadOnlyList<Team>)Array.Empty<Team>();
            long lr = clubs.Count == 0 ? MyLeagueRevenue : (long)(MyLeagueRevenue * Budgets.MarketFactor(clubs, scale));
            // L5 (run 485): as the summer charges it (Budgets.Summer): a tight lower division's running costs are at its share.
            return Franchise.Upkeep(MyFacilities, yours: true, leagueRevenue: HumanTeam.Money.Tight ? (long)(lr * Budgets.TightRevenue) : lr);
        }
    }

    /// <summary>The league revenue facility prices are quoted in (your league's average club).</summary>
    public long MyLeagueRevenue => Budgets.LeagueRevenue(InNabl ? 1 : HumanLeague?.Profile.SalaryScale ?? 1);

    /// <summary>Only your club waits for your answer; everyone else's owner decides (and yours too when you delegate).</summary>
    private void MarkFacilityDecider()
    {
        foreach (var t in League.Teams) t.Money.Facilities.YouDecide = false;
        foreach (var t in World.Clubs) t.Money.Facilities.YouDecide = false;
        if (HasFacilities) HumanTeam.Money.Facilities.YouDecide = !Delegated.Facilities;
        // Scouting was removed (Dec 11, 2026): an analytics project proposed to your club before then is dropped (no money moves).
        if (HasFacilities) HumanTeam.Money.Facilities.Proposals.RemoveAll(p => p.Kind == FacilityKind.Analytics);
    }

    /// <summary>Let the general manager decide (or take it back). Takes effect from the next summer; today's proposals stay yours.</summary>
    public void DelegateFacilities(bool on)
    {
        Delegated.Facilities = on;
        if (HasFacilities) MyFacilities.YouDecide = !on;
    }

    /// <summary>What the owner will put into facilities now (his cash above the reserve he keeps).</summary>
    public long FacilityBudget => HasFacilities ? Franchise.Spendable(HumanTeam) : 0;

    /// <summary>Approve a proposal: the first payment comes out of the bank now. Null on success, or why not.</summary>
    public string? ApproveFacility(int index)
    {
        if (!HasFacilities) return "Only a pro club has facilities to build.";
        var f = MyFacilities;
        if (index < 0 || index >= f.Proposals.Count) return "That proposal has gone.";
        var p = f.Proposals[index];
        if (f.IsBuilding(p.Kind)) return $"{Franchise.Info(p.Kind).Name} is already being built.";
        if (p.Instalment > FacilityBudget)
            return FacilityBudget > 0
                ? $"The owner won't fund it now: it needs {Franchise.Money(p.Instalment)}, and the owner only spends what's above a {Franchise.Money(Franchise.Reserve(HumanTeam))} reserve ({Franchise.Money(FacilityBudget)} this summer)."
                : $"The owner won't fund it now: it needs {Franchise.Money(p.Instalment)}, and the owner funds nothing until the bank ({Franchise.Money(HumanTeam.Money.Balance)}) is above a {Franchise.Money(Franchise.Reserve(HumanTeam))} reserve.";
        f.Proposals.RemoveAt(index);
        Franchise.Start(HumanTeam, p);
        f.LastNews.RemoveAt(f.LastNews.Count - 1); // the summer's news is the summer's; this one is yours
        // What's left must still be fundable.
        f.Proposals.RemoveAll(x => x.Instalment > FacilityBudget);
        SaveNow();
        return null;
    }

    /// <summary>Turn a proposal down: it comes back next summer if it's still the best use of the money.</summary>
    public void DeclineFacility(int index)
    {
        if (!HasFacilities) return;
        var f = MyFacilities;
        if (index >= 0 && index < f.Proposals.Count) f.Proposals.RemoveAt(index);
        SaveNow();
    }

    /// <summary>The summer's facilities letter: what opened or dated, and the proposals (or what the GM approved).</summary>
    private void FacilitiesSummerNews()
    {
        if (!HasFacilities) return;
        var f = MyFacilities;
        var lines = new List<string>();
        string books = BooksStory();
        if (books != "") lines.Add(books);
        if (f.LastNews.Count > 0) lines.Add(string.Join("\n", f.LastNews.Select(n => n.StartsWith("Approved: ") ? "Your general manager approved " + n["Approved: ".Length..] : n)));
        lines.Add(books != "" ? $"The owner keeps {Franchise.Money(Franchise.Reserve(HumanTeam))} in reserve before funding a project."
            : $"Running costs this season: {Franchise.Money(f.LastUpkeep)}. Bank: {Franchise.Money(HumanTeam.Money.Balance)}; the owner keeps {Franchise.Money(Franchise.Reserve(HumanTeam))} in reserve.");
        // H751 (run 560): the owner's money goes out on the finished season's books. A club that changes league that summer hears what it starts on.
        if (f.LastDistribution > 0 && MoveWithBank() is { Length: > 0 } move) lines.Add(move);
        if (f.YouDecide)
        {
            if (f.Proposals.Count > 0)
                lines.Add("The front office proposes (the owner will fund any of these):\n" + string.Join("\n", f.Proposals.Select(p => "• " + Franchise.Describe(p) + ": " + Franchise.Info(p.Kind).Effect.ToLower())) +
                          "\n\nApprove or decline them on the Board page, or tick \"Let the GM decide\" there.");
            // H851 (run 554): an empty list isn't always an empty bank ($7.3M above the reserve in Minsk).
            else lines.Add(FacilityBudget is > 0 and var spare ? $"No proposals this summer: there is {Franchise.Money(spare)} above the reserve, and no project the owner would back fits that."
                : "No proposals this summer: the owner has nothing above the reserve to put into facilities.");
        }
        Post(books != "" ? "The summer's books and the facilities" : "Facilities: the summer meeting", string.Join("\n\n", lines), "Board");
    }

    /// <summary>H751 (run 560): "You go up to the NBA with $29.3M in the bank ...", in the summer a club changes league; empty otherwise.</summary>
    internal string MoveWithBank()
    {
        // As MyPromotion reads it, without its day's cache: this is asked while the summer is still opening.
        string? SummerPromotion() => !ShowsLastSeason && GoingUp() && HumanLeague is { } c
            && !(c.Key == Hardwood.Core.World.UsaPyramid.Tier2 && Hardwood.Core.World.UsaPyramid.PromotionSeriesOf(World, HumanTeam.Id) is { Complete: false }) ? TierNameAbove(c) : null;
        if (!Employed || InCollege) return "";
        string bank = Franchise.Money(HumanTeam.Money.Balance);
        return SummerPromotion() is { } up ? $"You go up to {Names.Words.TheLeague(up)} with {bank} in the bank. That and the new league's income pay next season's wages: what the owner took doesn't come back."
            : RelegatedTo() is { } down ? $"You go down to {Names.Words.TheLeague(down)} with {bank} in the bank. Down there a season brings in far less, so that is the cushion for the way back."
            : "";
    }

    /// <summary>
    /// L5 part 2 (run 487): in a lower division, where money is tight, the summer meeting opens with the season's books as a
    /// story: what came in, what the wages and staff cost, the running costs, the profit or loss, and how the owner (a benefactor,
    /// careful, or a businessman) answered it. Empty elsewhere, and in an older save whose books closed before this was kept.
    /// </summary>
    public string BooksStory()
    {
        if (!HasFacilities) return "";
        var t = HumanTeam; var m = t.Money; var f = m.Facilities;
        if (!m.Tight || f.LastIncome <= 0) return "";
        long result = f.LastIncome - f.LastWages - f.LastUpkeep;
        string M(long v) => Franchise.Money(v);
        var sb = new System.Text.StringBuilder();
        sb.Append($"The books for the season: {M(f.LastIncome)} came in; player wages and staff cost {M(f.LastWages)} and the facilities {(f.LastUpkeep < 1_000 ? "next to nothing" : M(f.LastUpkeep))} to run, ");
        sb.Append(result >= 0 ? $"a profit of {M(result)}." : $"a loss of {M(-result)}.");
        if (f.LastInvested > 0) sb.Append($" Building work took another {M(f.LastInvested)}.");
        sb.Append($" {t.Owner.Name} is {Franchise.StyleWords(t)}");
        sb.Append(Franchise.StyleOf(t.Owner) switch
        {
            Franchise.MoneyStyle.Benefactor => f.LastOwnerIn > 0 ? $", and put in {M(f.LastOwnerIn)} this summer." : ", though this summer the club didn't need the help.",
            Franchise.MoneyStyle.Careful => m.Balance < 0 ? ", and with the club owing money, the wage budget has been cut." : $", and keeps up to {Franchise.CarefulTightKeep * 100:0}% of a season's revenue in the bank.",
            _ => f.LastDistribution > 0 ? $", and took {M(f.LastDistribution)} out of the club." : ", and found nothing above the cushion to take out.",
        });
        sb.Append(m.Balance >= 0 ? $" The bank holds {M(m.Balance)}." : $" The club owes {M(-m.Balance)}.");
        sb.Append(m.Balance < 0 ? " Next season the gate, the results and any player you sell decide whether that debt grows."
            : " Next season's budget is set from this season's income: a sale or a promotion is how the club gets more.");
        return sb.ToString();
    }
}
