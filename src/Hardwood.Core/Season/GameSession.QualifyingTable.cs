using Hardwood.Core.International;

namespace Hardwood.Core.Season;

/// <summary>Run 366: one nation in your qualifying group. <see cref="InPlace"/> asks the rule that fills the tournament's field.</summary>
public sealed record QualifyingRow(int Pos, string Code, string Name, int Won, int Lost, int Diff, bool InPlace, bool Mine);

/// <summary>Run 366: your nation's qualifying group as it stands. <see cref="Started"/>: the cycle has results; <see cref="Done"/>:
/// its last window is played.</summary>
public sealed record QualifyingGroup(string Target, string Group, IReadOnlyList<QualifyingRow> Rows, bool Started, bool Done)
{
    public QualifyingRow? Mine => Rows.FirstOrDefault(r => r.Mine);
    /// <summary>"World Cup" / "EuroBasket".</summary>
    public string Event { get; init; } = "";
}

public sealed partial class GameSession
{
    /// <summary>
    /// Run 366: your nation's qualifying group: the cycle whose tournament hasn't been played yet, or the next window's. Who holds a
    /// place comes from the tournaments' own field rule (<see cref="WorldCup.Field"/>, <see cref="Continentals"/>), read from the
    /// table today. Reads only. Null with no national job or no group.
    /// </summary>
    public QualifyingGroup? MyQualifyingGroup(IReadOnlyList<NationalTeam> ranked)
    {
        if (NationalJobState.Code is not { } code) return null;
        var h = World.International;
        bool Played(string target) => int.TryParse(target.AsSpan(0, 4), out int y)
            && (target == Qualifying.WorldCupTarget(y) ? h.WorldCups.Any(w => w.Year == y) : h.Continentals.Any(w => w.Year == y));
        var cycle = h.Cycles.FirstOrDefault(c => !Played(c.Target));
        if (cycle == null)
        {
            var next = FibaCalendar.From(Today, 2).FirstOrDefault(e => e.Kind == FibaEventKind.Window && e.End > Today && h.Windows.All(w => w.Key != Qualifying.KeyOf(e)));
            if (next == null) return null;
            cycle = Qualifying.CycleFor(h, next, ranked, keep: false);
        }
        var group = cycle.Groups.FirstOrDefault(g => g.Value.Contains(code));
        if (group.Value == null || !int.TryParse(cycle.Target.AsSpan(0, 4), out int year)) return null;
        var games = Qualifying.GamesOf(h, cycle.Target);
        bool started = games.Games.Count > 0;
        var zone = NationalTeams.ByCode(code)!.Zone;
        var order = Qualifying.ZoneOrder(h, cycle.Target, ranked.ToDictionary(t => t.Nation.Code, t => t.Points));
        HashSet<string> field;
        string name;
        if (cycle.Target == Qualifying.WorldCupTarget(year))
        {
            name = "World Cup";
            field = WorldCup.Field(ranked, WorldCup.EventIn(year)?.Where ?? "", order).Select(t => t.Nation.Code).ToHashSet();
        }
        else
        {
            var spec = Continentals.Events.First(e => e.Zone == zone);
            name = spec.Prefix.Replace("FIBA ", "");
            field = Continentals.Field(ranked, spec.Zone, spec.Size, order).Select(t => t.Nation.Code).ToHashSet();
        }
        var rows = WorldCup.Table(games, group.Value, g => g.Round == group.Key).Select((c, i) =>
        {
            var r = WorldCup.Record(games, c, g => g.Round == group.Key);
            return new QualifyingRow(i + 1, c, NationalTeams.ByCode(c)?.Name ?? c, r.W, r.L, r.Diff, field.Contains(c), c == code);
        }).ToList();
        var plan = Qualifying.CycleWindows(cycle.Target, cycle.FirstWindow);
        bool done = started && plan.Count > 0 && plan.All(k => h.Windows.Any(w => w.Key == k));
        return new QualifyingGroup(cycle.Target, group.Key, rows, started, done) { Event = name };
    }
}
