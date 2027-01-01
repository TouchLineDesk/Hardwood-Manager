using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;

namespace Hardwood.Core.Graphics;

/// <summary>What a costume at the side of the floor is.</summary>
public enum MascotKind { Cat, Bear, Dog, Wolf, Fox, Eagle, Owl, Bull, Ram, Horse, Deer, Gator, Fish, Knight, Miner, Tree, Otter, Crab, Star, Robot, Turtle, Dragon,
    Pirate, Cowboy, Viking, King, Sailor, Farmer, Patriot, Devil, Bee, Duck, Penguin, Songbird, Rooster, Phoenix, Snake, Rabbit, Badger, Moose, Kangaroo, Storm, Sun }

/// <summary>
/// Visual run V2: which mascot a club has: from its nickname, else from where it plays (V5: by the kind of place, at home and abroad). Every one is the game's own drawing in the club's colours. A real NBA or G League club's never draws its nickname (as with
/// <see cref="ClubIdentity.ArtOf"/>), and comes from kinds none of those clubs really has, so it can't be taken for the real one.
/// </summary>
public static class Mascots
{
    private static readonly (MascotKind Kind, string Words)[] ByWord =
    {
        (MascotKind.Cat, "tigers lions panthers wildcats cougars bobcats bearcats jaguars leopards catamounts tigres leones bengals lynx bearkats panteras löwen"), (MascotKind.Bear, "bears bruins grizzlies osos"),
        (MascotKind.Dog, "bulldogs huskies terriers danes retrievers greyhounds salukis hounds ridgebacks"), (MascotKind.Wolf, "wolves wolfpack seawolves lobos coyotes wolf"), (MascotKind.Fox, "foxes fox"),
        (MascotKind.Eagle, "eagles hawks falcons ospreys seahawks redhawks skyhawks warhawks harriers kestrels peregrines condors flyers hawkeyes thunderbirds griffins sakers"), (MascotKind.Owl, "owls"),
        (MascotKind.Bull, "bulls bison bisons buffaloes longhorns herd toreros matadors"), (MascotKind.Ram, "rams highlanders mountaineers ridgerunners hilltoppers"), (MascotKind.Horse, "mustangs broncos stallions broncs racers chargers wranglers"),
        (MascotKind.Deer, "stags elks bucks antelopes"), (MascotKind.Gator, "gators"), (MascotKind.Fish, "sharks dolphins steelheads stingrays sturgeons whales dorados seahorses"), (MascotKind.Knight, "knights spartans trojans titans crusaders lancers paladins gladiators"),
        (MascotKind.Miner, "miners 49ers prospectors quarrymen mineros gambusinos roughnecks riggers"), (MascotKind.Tree, "lumberjacks sycamores pines redwoods sawyers axers buckeyes"), (MascotKind.Otter, "beavers rivermen"), (MascotKind.Robot, "engineers riveters rockets ironclads robots"),
        (MascotKind.Star, "stars"), (MascotKind.Turtle, "terrapins"), (MascotKind.Dragon, "dragons loongs"), (MascotKind.Crab, "anchors shoremen cangrejeros"),
        // Visual run V5: twenty-one more kinds, so far fewer clubs fall back on the general ones. A people's name (the Aztecs, the Utes) is never a costume: those clubs get a general one.
        (MascotKind.Pirate, "pirates buccaneers raiders corsairs b-corsairs privateers marauders piratas"), (MascotKind.Cowboy, "cowboys vaqueros gauchos outlaws sheriffs bandits drifters"), (MascotKind.Viking, "vikings norse"),
        (MascotKind.King, "kings royals monarchs king"), (MascotKind.Sailor, "mariners commodores admirals midshipmen navigators skippers ferrymen voyagers keelers sailors capitanes"), (MascotKind.Farmer, "aggies harvesters cornhuskers shockers millers"),
        (MascotKind.Patriot, "patriots minutemen colonials revolutionaries colonels musketeers cavaliers"), (MascotKind.Devil, "devils demons diablos"), (MascotKind.Bee, "hornets jackets abejas"), (MascotKind.Duck, "ducks cormorants sandpipers"),
        (MascotKind.Penguin, "penguins"), (MascotKind.Songbird, "cardinals redbirds bluejays jayhawks roadrunners peacocks grouses"), (MascotKind.Rooster, "gamecocks chanticleers hens"), (MascotKind.Phoenix, "phoenix neophoenix flames blaze fire"),
        (MascotKind.Snake, "rattlers copperheads taipans"), (MascotKind.Rabbit, "jackrabbits"), (MascotKind.Badger, "badgers wolverines"), (MascotKind.Kangaroo, "roos kangoeroes"), (MascotKind.Storm, "cyclones hurricanes hurricane storm thunders bolts"), (MascotKind.Sun, "suns soles"),
    };
    private static readonly Dictionary<string, MascotKind> Word = ByWord.SelectMany(x => x.Words.Split(' ').Select(w => (w, x.Kind))).ToDictionary(x => x.w, x => x.Kind, StringComparer.OrdinalIgnoreCase);

    /// <summary>For a club whose nickname says nothing to draw, or mustn't be drawn: none of these is an NBA or G League club's real mascot.</summary>
    public static readonly MascotKind[] General = { MascotKind.Otter, MascotKind.Owl, MascotKind.Star, MascotKind.Robot, MascotKind.Fox, MascotKind.Turtle, MascotKind.Ram, MascotKind.Tree, MascotKind.Crab,
        MascotKind.Penguin, MascotKind.Moose, MascotKind.Duck, MascotKind.Rabbit, MascotKind.Songbird, MascotKind.Badger };
    private const string Coast = " MA RI CT NY NJ DE MD VA NC SC GA FL AL LA TX CA OR WA ME NH HI ", Hills = " CO UT ID MT WY NV AZ NM WV VT TN KY AK ", Snow = " ME NH VT NY MI WI MN ND SD MT WY AK ID ";

    public static MascotKind Of(Team t)
    {
        bool real = GraphicsPack.ProKey(t) != null || GLeagueClubs.Of(t) != null;
        if (!real) foreach (var w in t.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Reverse()) if (Word.TryGetValue(w, out var k)) return k;
        string? state = !real && RealColleges.Programs.Any(p => p.School == t.City && p.Nickname == t.Name) ? RealColleges.StateOf(t.City) : Derbies.State(t);
        string country = state == null ? Presentation.TownBoard.CountryOf(t) : "", place = Presentation.TownBoard.Place(state, country) ?? "";
        bool In(string all) => state != null && all.Contains($" {state} ");
        // (Nor does a real club get the kind its own nickname names: Salt Lake City's isn't a star.)
        var mine = t.Name.Split(' ').Select(w => Word.TryGetValue(w, out var k) ? k : (MascotKind?)null).ToHashSet();
        var from = General.Where(k => !mine.Contains(k) && k switch
        {
            MascotKind.Crab => In(Coast) || place == "warm", MascotKind.Duck => In(Coast) || place is "west" or "farm", MascotKind.Ram => In(Hills) || place is "warm" or "high",
            MascotKind.Moose => In(Snow) || place == "cold", MascotKind.Penguin => In(Snow) || place is "cold" or "down under" or "latin", MascotKind.Rabbit => place is "dry" or "east" or "farm" or "west", MascotKind.Badger => place is "farm" or "west" or "cold" or "wood",
            MascotKind.Songbird => place is "south" or "latin" or "africa" or "east" or "sea", MascotKind.Turtle => place is not ("cold" or "high"), MascotKind.Tree => t.City != "Stanford" && place is not ("dry" or "africa"), MascotKind.Robot => place is not ("south" or "warm" or "latin" or "africa"), _ => true,
        }).ToList();
        // France's own bird.
        if (country == "France") from.Add(MascotKind.Rooster);
        uint h = 2166136261; foreach (char c in Hardwood.Core.World.RealClubs.PlainName($"{t.City}|{t.Name}|mascot")) h = unchecked((h ^ c) * 16777619);
        h ^= h >> 15; return from[(int)(h % (uint)from.Count)];
    }
}
