using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>A player you released while he was under contract, and the day he may sign for that club again (H338).</summary>
public sealed record WaivedPlayer(int PlayerId, int ClubId, DateOnly Until);

/// <summary>What releasing a player costs your club (H279): the wages he has already earned this season, which the books
/// still owe, and half of what's left on his deal.</summary>
public readonly record struct ReleaseCost(long Earned, long Left, long Charge)
{
    public static readonly ReleaseCost None = new(0, 0, 0);
    /// <summary>What releasing him saves against keeping him: the other half of what's left.</summary>
    public long Saved => Left - Left / 2;
}

/// <summary>
/// H279 + H338 (D87 B, Danny Dec 11): waiving a player costs half of what's left on his contract, and a player you waive
/// can't sign straight back.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>How long a released player can't sign for the club that released him (H338).</summary>
    public const int WaiverBarDays = 365;

    /// <summary>H338: players you released under contract, with the day each may sign for that club again. Saved with the
    /// transfers (older saves have none).</summary>
    public List<WaivedPlayer> WaivedPlayers { get; } = new();

    /// <summary>
    /// H279: what releasing this player of yours would cost. The club's books charge a season's wages when the summer closes
    /// them (<see cref="Budgets.Summer"/>), for whoever is on the roster then, so before that a released player's wages for
    /// this season would vanish from the books. He keeps what he has earned (the share of your games already played) and
    /// half of what's left: the rest of this season and every season after it. Once the summer has counted deals down,
    /// what's left is <c>Years</c> full seasons. A deal that is up (or no deal) costs nothing.
    /// </summary>
    public ReleaseCost ReleaseCostOf(Player p)
    {
        if (!Employed || InCollege || p.Contract is not { } c || c.Salary <= 0 || MyExpiring.Contains(p)) return ReleaseCost.None;
        var team = HumanTeam;
        double earnedShare = 0, leftSeasons;
        if (ContractsCounted(team)) leftSeasons = Math.Max(0, c.Years);
        else
        {
            double share = ShareOfSeasonLeft();
            earnedShare = Math.Max(0, ShareOfSeasonLeft(ArrivedOn(p)) - share);   // H737 (run 532): from the day he came, not your club's first game
            leftSeasons = Math.Max(0, share + Math.Max(0, c.Years - 1));
        }
        long earned = RoundMoney(c.Salary * earnedShare);
        long left = RoundMoney(c.Salary * leftSeasons);
        return new ReleaseCost(earned, left, earned + left / 2);
    }

    /// <summary>The share of your club's games this season still to play (1 before the first, 0 after the last). Games not
    /// drawn yet (later playoff rounds) aren't counted.</summary>
    /// <param name="on">Given, the share still to play that morning.</param>
    private double ShareOfSeasonLeft(DateOnly? on = null)
    {
        var games = MyGames();
        if (games.Count == 0) return Phase == SessionPhase.Offseason ? 0 : 1;
        return games.Count(g => on is { } d ? g.Date >= d || !g.Played : !g.Played) / (double)games.Count;
    }

    /// <summary>H737 (run 532): the day a player of yours came by transfer, or the first day there is (a summer signing, or a
    /// free agent: his day isn't kept).</summary>
    private DateOnly ArrivedOn(Player p) => TransferLog.LastOrDefault(t => t.PlayerId == p.Id && t.ToTeamId == HumanTeam.Id)?.Date ?? DateOnly.MinValue;

    private static long RoundMoney(double v) => (long)Math.Round(v / 10_000) * 10_000;

    /// <summary>The release question's cost sentence, or "" when releasing him costs nothing.</summary>
    public string ReleaseCostLine(Player p)
    {
        var cost = ReleaseCostOf(p);
        if (cost.Charge <= 0) return "";
        if (cost.Left <= 0) return $"It costs {Budgets.Money(cost.Charge)} from the club's bank: his wages for this season, which the club owes anyway.";
        string earned = cost.Earned > 0 ? $"the {Budgets.Money(cost.Earned)} he has earned this season and " : "";
        return $"It costs {Budgets.Money(cost.Charge)} from the club's bank: {earned}half of the {Budgets.Money(cost.Left)} left on his deal.";
    }

    /// <summary>H338: why this free agent can't sign for your club yet (you released him), or null.</summary>
    public string? WaiverBar(Player p)
    {
        if (!Employed) return null;
        var bar = WaivedPlayers.LastOrDefault(w => w.PlayerId == p.Id && w.ClubId == HumanTeam.Id);
        if (bar == null || Today >= bar.Until) return null;
        return $"You released {p.Name}: he can't sign for {HumanTeam.FullName} again until {bar.Until:MMM d, yyyy}.";
    }

    /// <summary>H338 (review): the bar as a rule the summer's signings read (the sporting director, the minimum fill).</summary>
    private bool BarredFromYou(Player p) => WaiverBar(p) != null;

    /// <summary>Releases end on their own day; old entries are dropped.</summary>
    private void PruneWaivers() => WaivedPlayers.RemoveAll(w => Today >= w.Until);

    /// <summary>Charges the release and bars him from signing straight back (called by <see cref="Waive"/> for a player
    /// under contract).</summary>
    private ReleaseCost ChargeRelease(Player p)
    {
        var cost = ReleaseCostOf(p);
        if (cost.Charge > 0) HumanTeam.Money.Balance -= cost.Charge;
        PruneWaivers();
        WaivedPlayers.Add(new WaivedPlayer(p.Id, HumanTeam.Id, Today.AddDays(WaiverBarDays)));
        return cost;
    }
}
