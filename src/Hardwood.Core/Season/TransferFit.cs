using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>Where a transfer target would stand at your club: he starts, plays, could later, fills the bench, or isn't at its level.</summary>
public enum FitKind { Starts, Rotation, Later, Depth, Below }

/// <summary>"Fits you?" for one player: the kind, and the line the Transactions page shows.</summary>
public sealed record FitInfo(FitKind Kind, string Text)
{
    /// <summary>He'd play: a starter or one of the nine.</summary>
    public bool Improves => Kind is FitKind.Starts or FitKind.Rotation;
}

/// <summary>
/// Run 364 (`danny-transactions-mockup-dec5`, "Fits you?"): a target's place in your squad now, and what his potential allows
/// later. It reads your starting five by the engine's own rule (<see cref="Lineups"/>, everyone fit) and your players' ability;
/// "later" is only said of a player of 24 or under whose potential passes the man ahead of him. Reads nothing random.
/// </summary>
public sealed class TransferFit
{
    /// <summary>The players a coach really uses: a man outside the best nine is depth.</summary>
    public const int RotationSize = 9;
    public const int LaterAge = 24;

    private readonly List<Player> _roster;
    private readonly Player?[] _starters = new Player?[5];
    private readonly int _max, _ninth, _level;
    private readonly DateOnly _today;
    private readonly bool _coachPicked;
    private readonly List<Player> _dressed;

    /// <param name="level">H727 (run 550): the ability of a ninth man at the clubs around you (<see cref="LevelOf"/>), used only
    /// while you have fewer than nine men: with four signed, 8,038 of 8,102 players "improved the rotation".</param>
    public TransferFit(Team team, int rosterMax, DateOnly today, int level = 0)
    {
        _today = today; _max = rosterMax;
        _roster = team.Roster.OrderByDescending(p => p.CurrentAbility).ToList();
        var chart = team.DepthChart;
        _coachPicked = chart is { Starters.Count: 5 };
        _dressed = Lineups.Dressed(team, null);
        var five = Lineups.Starters(chart, _dressed);
        // The chart keeps its own slots; a five with no chart is drawn by position.
        var bySlot = chart is { Starters.Count: 5 } && chart.Starters.All(id => five.Any(p => p.Id == id))
            ? chart.Starters.Select(id => five.First(p => p.Id == id)).ToList() : five.Count == 5 ? Lineups.BySlot(five) : five;
        if (bySlot.Count == 5) for (int i = 0; i < 5; i++) _starters[i] = bySlot[i];
        else foreach (var p in bySlot) _starters[(int)p.PrimaryPosition] ??= p;
        _ninth = _roster.Count >= RotationSize ? _roster[RotationSize - 1].CurrentAbility : level;
        _level = _roster.Count >= RotationSize ? 0 : level;
    }

    /// <summary>Your squad's fit today, against your league's level while the roster is short.</summary>
    public static TransferFit Of(GameSession s, int? rosterMax = null) =>
        new(s.HumanTeam, rosterMax ?? s.MyRosterMax, s.Today, s.HumanTeam.Roster.Count >= RotationSize ? 0 : LevelOf(s.MyTable.Select(r => r.Team).Where(t => t != s.HumanTeam)));

    /// <summary>The middle club's ninth man, among the clubs that have one; 0 when none has.</summary>
    public static int LevelOf(IEnumerable<Team> clubs)
    {
        var ninth = clubs.Where(t => t.Roster.Count >= RotationSize)
            .Select(t => t.Roster.Select(p => p.CurrentAbility).OrderByDescending(x => x).ElementAt(RotationSize - 1)).OrderBy(x => x).ToList();
        return ninth.Count == 0 ? 0 : ninth[ninth.Count / 2];
    }

    /// <summary>The man who starts at a position, or null.</summary>
    public Player? StarterAt(Position pos) => _starters[(int)pos];

    public FitInfo For(Player p)
    {
        var pos = p.PrimaryPosition;
        var ahead = StarterAt(pos);
        bool below = p.CurrentAbility < _level;   // H727: an empty place isn't a reason by itself; a man better than your starter still is
        if (ahead == null ? !below : p.CurrentAbility > ahead.CurrentAbility)
            return new(FitKind.Starts, ahead == null ? $"Would start at {pos}" : $"Would start at {pos}, ahead of {ahead.LastName}");
        // Run 588 (K113): a forward who slides over to a place he doesn't play makes way for a man who does. The rule for who starts says whether.
        if (!below && !_coachPicked && ahead != null && Lineups.SlotFit(ahead, pos) < 2 && ahead.CurrentAbility - p.CurrentAbility <= Lineups.StarterGap
            && Lineups.Starters(null, Lineups.BestFirst(_dressed.Append(p)).ToList()).Contains(p))
            return new(FitKind.Starts, $"Would start at {pos}");
        if (p.SecondaryPosition is { } second && second != pos && (StarterAt(second) is { } other ? p.CurrentAbility > other.CurrentAbility : !below))
            return new(FitKind.Starts, $"Would start at {second}");
        bool young = p.Age(_today) <= LaterAge;
        int rank = _roster.Count(x => x.CurrentAbility >= p.CurrentAbility) + 1;
        if (!below && ahead != null && rank <= RotationSize)
        {
            var behind = _roster.FirstOrDefault(x => x.PrimaryPosition == pos && !_starters.Contains(x) && x.CurrentAbility < p.CurrentAbility);
            string now = behind != null ? $"Backup {pos}, ahead of {behind.LastName}" : $"Bench {pos}: your {Nth(rank)} man";
            return new(FitKind.Rotation, young && p.PotentialAbility > ahead.CurrentAbility ? $"Backup {pos} now, could start later" : now);
        }
        if (young && p.PotentialAbility > (ahead?.CurrentAbility ?? _level)) return new(FitKind.Later, "Bench now, could start later");
        if (young && p.PotentialAbility > _ninth) return new(FitKind.Later, "Bench now, rotation later");
        return rank <= _max ? new(FitKind.Depth, $"Depth: your {Nth(rank)} man") : new(FitKind.Below, "Below your level");
    }

    private static string Nth(int n) => n + (n % 100 is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });
}
