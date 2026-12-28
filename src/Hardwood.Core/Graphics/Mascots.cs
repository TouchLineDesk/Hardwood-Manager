using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;

namespace Hardwood.Core.Graphics;

/// <summary>What a costume at the side of the floor is.</summary>
public enum MascotKind { Cat, Bear, Dog, Wolf, Fox, Eagle, Owl, Bull, Ram, Horse, Deer, Gator, Fish, Knight, Miner, Tree, Otter, Crab, Star, Robot, Turtle, Dragon }

/// <summary>
/// Visual run V2: which mascot a club has: from its nickname, else from where it plays. Every one is the game's own drawing in the club's colours. A real NBA or G League club's never draws its nickname (as with
/// <see cref="ClubIdentity.ArtOf"/>), and comes from kinds none of those clubs really has, so it can't be taken for the real one.
/// </summary>
public static class Mascots
{
    private static readonly (MascotKind Kind, string Words)[] ByWord =
    {
        (MascotKind.Cat, "tigers lions panthers wildcats cougars bobcats bearcats jaguars leopards catamounts tigres leones bengals lynx"), (MascotKind.Bear, "bears bruins grizzlies"),
        (MascotKind.Dog, "bulldogs huskies terriers danes retrievers greyhounds salukis hounds ridgebacks"), (MascotKind.Wolf, "wolves wolfpack seawolves lobos coyotes wolf"), (MascotKind.Fox, "foxes fox"),
        (MascotKind.Eagle, "eagles hawks falcons ospreys seahawks redhawks skyhawks warhawks harriers kestrels peregrines condors flyers"), (MascotKind.Owl, "owls"),
        (MascotKind.Bull, "bulls bison bisons buffaloes longhorns herd"), (MascotKind.Ram, "rams highlanders mountaineers ridgerunners"), (MascotKind.Horse, "mustangs broncos stallions broncs racers chargers wranglers"),
        (MascotKind.Deer, "stags elks bucks antelopes"), (MascotKind.Gator, "gators"), (MascotKind.Fish, "sharks dolphins steelheads"), (MascotKind.Knight, "knights spartans trojans titans crusaders lancers paladins gladiators"),
        (MascotKind.Miner, "miners 49ers prospectors quarrymen"), (MascotKind.Tree, "lumberjacks sycamores pines redwoods sawyers axers"), (MascotKind.Otter, "beavers rivermen"), (MascotKind.Robot, "engineers riveters rockets"),
        (MascotKind.Star, "stars"), (MascotKind.Turtle, "terrapins"), (MascotKind.Dragon, "dragons"), (MascotKind.Crab, "mariners anchors shoremen"),
    };
    private static readonly Dictionary<string, MascotKind> Word = ByWord.SelectMany(x => x.Words.Split(' ').Select(w => (w, x.Kind))).ToDictionary(x => x.w, x => x.Kind, StringComparer.OrdinalIgnoreCase);

    /// <summary>For a club whose nickname says nothing to draw, or mustn't be drawn: none of these is an NBA or G League club's real mascot.</summary>
    public static readonly MascotKind[] General = { MascotKind.Otter, MascotKind.Owl, MascotKind.Star, MascotKind.Robot, MascotKind.Fox, MascotKind.Turtle, MascotKind.Ram, MascotKind.Tree, MascotKind.Crab };
    private const string Coast = " MA RI CT NY NJ DE MD VA NC SC GA FL AL LA TX CA OR WA ME NH HI ", Hills = " CO UT ID MT WY NV AZ NM WV VT TN KY AK ";

    public static MascotKind Of(Team t)
    {
        bool real = GraphicsPack.ProKey(t) != null || GLeagueClubs.Of(t) != null;
        if (!real) foreach (var w in t.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Reverse()) if (Word.TryGetValue(w, out var k)) return k;
        string? state = !real && RealColleges.Programs.Any(p => p.School == t.City && p.Nickname == t.Name) ? RealColleges.StateOf(t.City) : Derbies.State(t);
        var from = General.Where(k => k switch { MascotKind.Crab => state != null && Coast.Contains($" {state} "), MascotKind.Ram => state != null && Hills.Contains($" {state} "), MascotKind.Tree => t.City != "Stanford", _ => true }).ToList();
        uint h = 2166136261; foreach (char c in $"{t.City}|{t.Name}|mascot") h = unchecked((h ^ c) * 16777619);
        h ^= h >> 15; return from[(int)(h % (uint)from.Count)];
    }
}
