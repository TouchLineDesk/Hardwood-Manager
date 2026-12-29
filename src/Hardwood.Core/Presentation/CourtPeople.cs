using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Presentation;

/// <summary>What hurts, as far as a picture needs it.</summary>
public enum Knock { Leg, Arm, Other }

/// <summary>
/// Visual run V7 (`claude/danny-pixel-match-view-dec25.md`, PV5): what the game knows of the men in it, for the pixel view: who wears the armband, who has hit how many in a row, who has been on tonight and who is
/// hurt. Read as the trip on screen begins, so never ahead of the picture. Nothing here changes the game or is saved.
/// </summary>
public sealed record CourtPeople
{
    /// <summary>Makes in a row (field goals, no miss between) from which a man is drawn with a glow. It says what he has done, not that he is likelier to hit the next: the engine has no such thing.</summary>
    public const int HotFrom = 4;
    public static readonly CourtPeople None = new();

    /// <summary>The captains (a program or a national side names them; the game has none for a professional club).</summary>
    public IReadOnlySet<int> Captains { get; init; } = new HashSet<int>();
    /// <summary>Field goals made in a row, over the plays in <see cref="Counted"/>.</summary>
    public IReadOnlyDictionary<Player, int> Row { get; init; } = new Dictionary<Player, int>();
    /// <summary>The plays <see cref="Row"/> already holds. A trip that has just finished is both here and on the screen, so the picture adds only those that aren't.</summary>
    public IReadOnlySet<PlayEvent> Counted { get; init; } = new HashSet<PlayEvent>();
    /// <summary>The game's last play, once it is over: the last horn is that one's.</summary>
    public PlayEvent? End { get; init; }
    /// <summary>Everybody who has been on the floor tonight.</summary>
    public IReadOnlySet<Player> Played { get; init; } = new HashSet<Player>();
    /// <summary>Visual run V11: the last trip each man was on the floor for, as far as the picture has shown.</summary>
    public IReadOnlyDictionary<Player, int> LastOn { get; init; } = new Dictionary<Player, int>();
    /// <summary>Visual run V19: the points one side has scored without an answer, up to the last play shown: + the home side's, − the visitors'.</summary>
    public int Run { get; init; }
    /// <summary>Men who dressed with an injury (a side short of bodies).</summary>
    public IReadOnlyDictionary<Player, Knock> Carrying { get; init; } = new Dictionary<Player, Knock>();
    /// <summary>Men the engine found hurt when the game ended (it doesn't say in which play): shown after the last horn only.</summary>
    public IReadOnlyDictionary<Player, Knock> Hurt { get; init; } = new Dictionary<Player, Knock>();

    /// <summary>What an injury's name says of where it is.</summary>
    public static Knock Of(string injury) => Has(injury, "ankle", "knee", "hamstring", "calf", "groin", "meniscus", "foot", "ACL", "achilles") ? Knock.Leg : Has(injury, "wrist", "finger", "hand") ? Knock.Arm : Knock.Other;
    private static bool Has(string s, params string[] any) => any.Any(a => s.Contains(a, StringComparison.OrdinalIgnoreCase));

    /// <summary>One more shot in a man's row.</summary>
    public static int Next(int row, bool made) => made ? row + 1 : 0;

    /// <param name="shown">The plays the picture has shown.</param>
    /// <param name="played">The box as it stood when this trip began.</param>
    public static CourtPeople Read(Team home, Team away, IReadOnlyCollection<PlayEvent> shown, IEnumerable<PlayerLine> played, IEnumerable<(Player Who, Injury What)> hurt, DateOnly today, PlayEvent? end = null)
    {
        var row = new Dictionary<Player, int>(); var counted = new HashSet<PlayEvent>(shown, ReferenceEqualityComparer.Instance);
        foreach (var e in shown) if (e.Kind == PlayKind.Shot && e.Actor is { } p) row[p] = Next(row.GetValueOrDefault(p), e.Made);
        int run = 0, h = 0, a = 0; foreach (var e in shown) { int up = e.HomeScore - h - (e.AwayScore - a); (h, a) = (e.HomeScore, e.AwayScore); if (up != 0) run = Math.Sign(run) == Math.Sign(up) ? run + up : up; }
        return new CourtPeople
        {
            Run = run,
            Captains = home.CaptainIds.Concat(away.CaptainIds).ToHashSet(), Row = row, Counted = counted, End = end, Played = played.Where(l => l.Seconds > 0).Select(l => l.Player).ToHashSet(),
            Carrying = home.Roster.Concat(away.Roster).Where(p => p.Injury is { } i && i.Occurred < today && i.IsOut(today)).ToDictionary(p => p, p => Of(p.Injury!.Name)),
            Hurt = hurt.GroupBy(h => h.Who).ToDictionary(g => g.Key, g => Of(g.First().What.Name)),
        };
    }
}
