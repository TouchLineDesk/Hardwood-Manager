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
    private readonly int _max, _ninth;
    private readonly DateOnly _today;

    public TransferFit(Team team, int rosterMax, DateOnly today)
    {
        _today = today; _max = rosterMax;
        _roster = team.Roster.OrderByDescending(p => p.CurrentAbility).ToList();
        var chart = team.DepthChart;
        var five = Lineups.Starters(chart, Lineups.Dressed(team, null));
        // The chart keeps its own slots; a five with no chart is drawn by position.
        var bySlot = chart is { Starters.Count: 5 } && chart.Starters.All(id => five.Any(p => p.Id == id))
            ? chart.Starters.Select(id => five.First(p => p.Id == id)).ToList() : five.Count == 5 ? Lineups.BySlot(five) : five;
        if (bySlot.Count == 5) for (int i = 0; i < 5; i++) _starters[i] = bySlot[i];
        else foreach (var p in bySlot) _starters[(int)p.PrimaryPosition] ??= p;
        _ninth = _roster.Count >= RotationSize ? _roster[RotationSize - 1].CurrentAbility : 0;
    }

    /// <summary>The man who starts at a position, or null.</summary>
    public Player? StarterAt(Position pos) => _starters[(int)pos];

    public FitInfo For(Player p)
    {
        var pos = p.PrimaryPosition;
        var ahead = StarterAt(pos);
        if (ahead == null || p.CurrentAbility > ahead.CurrentAbility)
            return new(FitKind.Starts, ahead == null ? $"Would start at {pos}" : $"Would start at {pos}, ahead of {ahead.LastName}");
        if (p.SecondaryPosition is { } second && second != pos && (StarterAt(second) is not { } other || p.CurrentAbility > other.CurrentAbility))
            return new(FitKind.Starts, $"Would start at {second}");
        bool young = p.Age(_today) <= LaterAge;
        int rank = _roster.Count(x => x.CurrentAbility >= p.CurrentAbility) + 1;
        if (rank <= RotationSize)
        {
            var behind = _roster.FirstOrDefault(x => x.PrimaryPosition == pos && !_starters.Contains(x) && x.CurrentAbility < p.CurrentAbility);
            string now = behind != null ? $"Backup {pos}, ahead of {behind.LastName}" : $"Bench {pos}: your {Nth(rank)} man";
            return new(FitKind.Rotation, young && p.PotentialAbility > ahead.CurrentAbility ? $"Backup {pos} now, could start later" : now);
        }
        if (young && p.PotentialAbility > ahead.CurrentAbility) return new(FitKind.Later, "Bench now, could start later");
        if (young && p.PotentialAbility > _ninth) return new(FitKind.Later, "Bench now, rotation later");
        return rank <= _max ? new(FitKind.Depth, $"Depth: your {Nth(rank)} man") : new(FitKind.Below, "Below your level");
    }

    private static string Nth(int n) => n + (n % 100 is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });
}
