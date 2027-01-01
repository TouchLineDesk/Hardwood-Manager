using Hardwood.Core.Model;

namespace Hardwood.Core.Graphics;

/// <summary>One piece of a drawn emblem, in a 100 x 100 box (SVG path data).</summary>
/// <param name="Ink">Ink (the emblem's colour), Accent (the second colour) or Body (the badge's own colour, to cut a detail out).</param>
/// <param name="Width">0: filled; more: a line this wide.</param>
public sealed record MarkPart(MarkInk Ink, double Width, string Path);
public enum MarkInk { Ink, Accent, Body }

/// <summary>The jersey's cut: where the second colour goes.</summary>
public enum KitCut { Classic, Hem, Pinstripe, SidePanel, Yoke, Strata, Slash, Hoops }

/// <summary>A pattern in a pro floor's wood, tone on tone.</summary>
public enum FloorPattern { Plain, Rings, Sash, Strata, Chevrons, Diamonds, Checks, Sunburst }

/// <summary>A pro club's floor: the wood, the pattern in it and the lanes. Stable for a club; draws no random number.</summary>
public sealed record FloorLook(College.WoodTone Wood, FloorPattern Pattern, bool PaintedLanes, bool SecondLanes, string Arena);

/// <summary>
/// Run 376 (Danny, Dec 8: "i want every club in the entire game to have jerseys, logos, courts"): the look the game draws for a
/// club that has no file in the player's packs. All of it is original art made of plain shapes: an emblem that suits the
/// nickname, a badge, a jersey cut and a floor. A real club abroad or a college gets a general emblem with its letters, never a
/// copy of its crest. Everything comes from the club's name and colours (FNV-1a), so it never changes and isn't saved.
/// </summary>
public static class ClubIdentity
{
    public const int Frames = 7, Fields = 5;

    /// <summary>The badges' outlines in a 100 x 100 box: shield, disc, hexagon, pennant, soft square, kite and octagon.</summary>
    public static readonly string[] FramePaths =
    {
        "M8 6H92V50C92 76 72 90 50 97C28 90 8 76 8 50Z",
        "M50 3A47 47 0 1 1 50 97A47 47 0 1 1 50 3Z",
        "M50 2L92 26V74L50 98L8 74V26Z",
        "M10 4H90V94L50 78L10 94Z",
        "M24 5H76Q95 5 95 24V76Q95 95 76 95H24Q5 95 5 76V24Q5 5 24 5Z",
        "M50 2L94 20L86 66L50 98L14 66L6 20Z",
        "M30 3H70L97 30V70L70 97H30L3 70V30Z",
    };

    /// <summary>The tone-on-tone field behind the emblem: plain, halves, a band, a chevron, rays.</summary>
    public static readonly string[] FieldPaths =
    {
        "", "M50 0H100V100H50Z", "M0 100L100 0V40L40 100Z", "M0 62L50 34L100 62V100L50 72L0 100Z",
        "M50 50L20 0H42ZM50 50L58 0H80ZM50 50L100 20V42ZM50 50L100 58V80ZM50 50L80 100H58ZM50 50L42 100H20ZM50 50L0 80V58ZM50 50L0 42V20Z",
    };

    /// <summary>The emblems. "F" ink, "A" accent, "B" cut out; a number after the letter is a line's width.</summary>
    private static readonly Dictionary<string, string> Art = new()
    {
        ["anchor"] = "S9:M50 26V88M30 38H70|S7:M50 8A8 8 0 1 1 50 24A8 8 0 1 1 50 8|S9:M14 58L22 76L50 90L78 76L86 58|A:M4 64L14 46L26 62ZM96 64L86 46L74 62Z",
        ["derrick"] = "S7:M42 18H58L78 88H22Z|S4:M38 34L66 50L30 62L74 80M62 34L34 50L70 62L26 80|A:M40 4H60V18H40Z|F:M12 86H88V95H12Z",
        ["tree"] = "A:M43 74H57V96H43Z|F:M50 4L72 34H60L80 58H64L88 82H12L36 58H20L40 34H28Z",
        ["axe"] = "S9:M28 92L66 22|F:M52 10L80 4Q100 28 88 58Q76 42 60 40Z|A:M44 14L54 8L62 38L52 34Z",
        ["lantern"] = "S7:M36 22Q36 4 50 4Q64 4 64 22|F:M50 14L76 34H24Z|S7:M30 38H70L64 80H36Z|F:M26 82H74V94H26Z|A:M50 44Q62 60 50 74Q38 60 50 44Z",
        ["canyon"] = "A:M62 12A14 14 0 1 1 62 40A14 14 0 1 1 62 12|F:M2 36H30L36 54H46L50 94H2ZM98 46H78L70 62H62L56 94H98Z|B4:M2 52H36M2 68H47M98 62H70M98 78H59",
        ["sail"] = "F:M54 6V66H90Q84 30 54 6Z|A:M46 22V66H14Q22 40 46 22Z|F:M6 74H94L80 94H24Z",
        ["wheel"] = "S7:M50 22A28 28 0 1 1 50 78A28 28 0 1 1 50 22|S6:M50 4V96M4 50H96M17 17L83 83M83 17L17 83|A:M50 39A11 11 0 1 1 50 61A11 11 0 1 1 50 39",
        ["compass"] = "S6:M50 6A44 44 0 1 1 50 94A44 44 0 1 1 50 6|F:M50 14L62 50H38Z|A:M50 86L62 50H38Z|S5:M8 50H24M76 50H92",
        ["hammer"] = "S10:M50 40V94|F:M18 10H74L90 24V42H18Z|A:M18 10H32V42H18Z",
        ["hammers"] = "S8:M26 92L70 30M74 92L30 30|F:M56 12L88 34L78 48L46 26Z|A:M44 12L12 34L22 48L54 26Z",
        ["pick"] = "S9:M50 24V94|F:M4 40Q50 -14 96 40Q50 12 4 40Z|A:M38 14H62V34H38Z",
        ["gear"] = "F:M43 4H57L60 18L70 22L82 14L90 24L82 34L86 43L96 46V58L84 60L80 70L86 82L76 90L66 82L57 86L54 97H42L40 85L30 80L18 88L10 78L18 67L14 57L4 54V42L16 40L20 30L13 19L23 11L33 19L41 16Z|B:M50 30A20 20 0 1 1 50 70A20 20 0 1 1 50 30|A:M50 40A10 10 0 1 1 50 60A10 10 0 1 1 50 40",
        ["wings"] = "F:M50 34L60 24L96 12Q94 34 78 46L86 48Q76 62 62 62L56 78L64 94H36L44 78L38 62Q24 62 14 48L22 46Q6 34 4 12L40 24Z|A:M50 12Q60 14 58 26L50 38L42 26Q40 14 50 12Z",
        ["falcon"] = "F:M14 34Q22 8 52 8Q84 10 90 44Q92 72 74 94Q74 74 60 66Q44 70 34 60L46 56Q30 50 14 34Z|A:M14 34Q4 42 8 58Q18 48 34 48Z|B:M44 26L60 30L48 36Z",
        ["wader"] = "F:M34 14Q46 4 54 14Q58 24 50 34Q46 42 58 46Q82 48 92 68Q70 72 52 66Q34 58 38 38Q42 28 34 24Z|A:M36 13L4 24L36 25Z|S5:M56 66L50 94M68 68V94",
        ["owl"] = "F:M14 6L34 18H66L86 6V56Q84 84 50 96Q16 84 14 56Z|B:M33 26A14 14 0 1 1 33 54A14 14 0 1 1 33 26M67 26A14 14 0 1 1 67 54A14 14 0 1 1 67 26|A:M33 34A6 6 0 1 1 33 46A6 6 0 1 1 33 34M67 34A6 6 0 1 1 67 46A6 6 0 1 1 67 34M50 48L58 58L50 72L42 58Z",
        ["horseshoe"] = "S17:M28 90Q8 56 20 32Q32 14 50 14Q68 14 80 32Q92 56 72 90|F:M14 82H38V94H14ZM62 82H86V94H62Z|A:M50 10A4 4 0 1 1 50 18A4 4 0 1 1 50 10M21 40A4 4 0 1 1 21 48A4 4 0 1 1 21 40M79 40A4 4 0 1 1 79 48A4 4 0 1 1 79 40M22 62A4 4 0 1 1 22 70A4 4 0 1 1 22 62M78 62A4 4 0 1 1 78 70A4 4 0 1 1 78 62",
        ["horns"] = "A:M28 36Q4 34 6 6Q18 24 38 24ZM72 36Q96 34 94 6Q82 24 62 24Z|F:M30 24Q50 10 70 24L80 46L68 58L62 88Q50 98 38 88L32 58L20 46Z|B:M32 46L44 52L34 56ZM68 46L56 52L66 56ZM42 78H48V84H42ZM52 78H58V84H52Z",
        ["antlers"] = "S6:M42 60Q24 52 20 30L16 8M20 32L6 22M24 42L36 22M58 60Q76 52 80 30L84 8M80 32L94 22M76 42L64 22|F:M36 56H64L60 82L50 96L40 82Z|A:M34 58L18 62L36 70ZM66 58L82 62L64 70Z",
        ["snake"] = "S12:M26 88H66Q84 86 80 72Q76 60 50 60Q24 60 24 46Q24 32 48 32H58|F:M54 14Q82 10 92 30Q82 46 56 44Z|A:M90 28L99 22L97 30L99 38ZM10 82H26V94H10Z|B:M70 22A4 4 0 1 1 70 30A4 4 0 1 1 70 22",
        ["paw"] = "F:M50 46Q74 50 80 74Q80 92 62 88Q50 82 38 88Q20 92 20 74Q26 50 50 46Z|A:M36 8Q48 10 46 28Q42 42 32 36Q24 20 36 8ZM64 8Q52 10 54 28Q58 42 68 36Q76 20 64 8ZM12 32Q24 30 26 44Q26 58 16 56Q4 46 12 32ZM88 32Q76 30 74 44Q74 58 84 56Q96 46 88 32Z",
        ["fox"] = "F:M8 6L36 26H64L92 6L88 50L50 96L12 50Z|A:M12 50L36 54L50 96ZM88 50L64 54L50 96Z|B:M26 40L42 48L30 50ZM74 40L58 48L70 50ZM44 84H56L50 94Z",
        ["hound"] = "F:M10 18L30 10H70L90 18L82 48L86 70L66 92H34L14 70L18 48Z|A:M10 18L4 50L18 48ZM90 18L96 50L82 48ZM40 50H60L56 62H44Z|B:M26 36L42 42L28 46ZM74 36L58 42L72 46Z|B4:M50 62V72M24 72Q50 64 76 72",
        ["jaws"] = "F:M4 40Q40 8 96 32L92 46L84 40L78 50L70 42L62 52L54 44L46 54L38 46L30 56Z|F:M16 70L30 64L40 74L48 62L56 72L64 60L72 70L80 58L94 62Q80 90 34 86Z|A:M36 22A6 6 0 1 1 36 34A6 6 0 1 1 36 22",
        ["fish"] = "F:M4 50Q32 14 70 42L96 20Q88 50 96 80L70 58Q32 86 4 50Z|B4:M34 34Q44 50 34 66M48 34Q58 50 48 66|A:M18 42A5 5 0 1 1 18 52A5 5 0 1 1 18 42M40 26L58 12L62 34Z",
        ["ray"] = "F:M50 8L62 18L98 46L64 62L54 72H46L36 62L2 46L38 18Z|S5:M50 70Q44 84 58 96|A:M36 34A4 4 0 1 1 36 42A4 4 0 1 1 36 34M64 34A4 4 0 1 1 64 42A4 4 0 1 1 64 34",
        ["trident"] = "S9:M50 24V96M18 26V40Q20 60 50 60Q80 60 82 40V26|F:M50 2L62 26H38ZM18 8L30 30H6ZM82 8L94 30H70Z|A:M36 70H64V79H36Z",
        ["swords"] = "S8:M16 8L76 76M84 8L24 76|A:M58 78L82 54L88 62L66 86ZM42 78L18 54L12 62L34 86Z|S8:M76 76L88 92M24 76L12 92",
        ["helm"] = "F:M50 12Q86 14 86 54V94H62L58 58H42L38 94H14V54Q14 14 50 12Z|B:M20 42H44V50H20ZM56 42H80V50H56Z|A:M46 2H54V54H46Z",
        ["crested"] = "A:M18 34Q26 2 62 4Q94 8 96 40L84 44Q80 18 56 16Q34 16 28 38Z|F:M28 40Q34 20 56 20Q80 22 80 50V92H58L50 72L58 60H36L30 84L18 78L24 56Z|B:M34 46H56L48 54H34Z",
        ["lance"] = "S7:M16 96L80 10|F:M74 2L92 0L88 18Z|A:M66 28L92 48L72 52L74 68L46 56Z",
        ["tower"] = "F:M22 8H36V18H44V8H56V18H64V8H78V36H70V80H82V94H18V80H30V36H22Z|B:M42 94V70Q50 58 58 70V94ZM46 42H54V54H46Z|A:M22 28H78V36H22Z",
        ["wall"] = "F:M8 22H26V34H41V22H59V34H74V22H92V86H8Z|B4:M8 50H92M8 68H92M30 34V50M54 34V50M78 34V50M42 50V68M66 50V68M18 50V68M30 68V86M54 68V86M78 68V86|A:M4 86H96V95H4Z",
        ["flame"] = "F:M54 2Q60 24 78 40Q94 62 78 82Q66 98 46 96Q18 92 18 64Q18 48 30 36Q32 48 40 50Q36 22 54 2Z|A:M52 48Q68 62 62 78Q56 90 44 84Q34 74 44 62Q50 56 52 48Z",
        ["storm"] = "S11:M10 14H88M20 34H80M30 54H70M40 73H62|A:M44 84H58L48 99Z",
        ["star"] = "F:M50 2L62 36H98L69 57L80 92L50 71L20 92L31 57L2 36H38Z|A:M50 34A14 14 0 1 1 50 62A14 14 0 1 1 50 34",
        ["mask"] = "F:M2 30Q26 20 50 34Q74 20 98 30Q98 66 72 68Q58 66 50 54Q42 66 28 68Q2 66 2 30Z|B:M18 42Q32 36 42 48Q28 56 18 42ZM82 42Q68 36 58 48Q72 56 82 42Z|A:M50 34L58 10L66 28ZM50 34L42 10L34 28Z",
        ["bolt"] = "F:M60 2L16 56H44L34 98L84 40H54Z|A:M86 8L70 28H82L78 42L96 20H86Z",
        ["bow"] = "S8:M30 6Q92 24 92 50Q92 76 30 94|S3:M30 6L22 50L30 94|S6:M6 50H80|F:M76 38L98 50L76 62Z|A:M2 40H14L22 50L14 60H2L10 50Z",
        ["dragon"] = "F:M8 14L46 30L66 6L64 34L94 30L76 52L90 76L62 68L50 96L40 66L10 72L28 50Z|B:M46 42L62 46L48 52Z|A:M28 50L10 72L40 66Z",
        ["wheat"] = "S5:M50 96V20|F:M50 4Q60 16 50 28Q40 16 50 4ZM54 40Q56 24 74 20Q74 38 54 40ZM54 60Q56 44 78 38Q76 58 54 60ZM54 80Q58 62 80 58Q78 78 54 80Z|A:M46 40Q44 24 26 20Q26 38 46 40ZM46 60Q44 44 22 38Q24 58 46 60ZM46 80Q42 62 20 58Q22 78 46 80Z",
        ["mill"] = "F:M38 46H62L70 96H30Z|A:M46 40L52 2L66 6L54 42ZM54 40L92 46L88 60L52 48ZM52 48L46 80L34 78L46 46ZM46 46L8 36L12 22L48 40Z|B:M44 96V78H56V96Z",
        ["train"] = "F:M26 8H74L84 30V74H16V30Z|B:M28 24H46V44H28ZM54 24H72V44H54Z|A:M50 50A9 9 0 1 1 50 68A9 9 0 1 1 50 50|F:M8 78H92L78 96H22Z",
        ["peaks"] = "F:M2 88L38 18L58 56L70 38L98 88Z|A:M38 18L50 42L42 38L36 46L28 38ZM70 38L80 56L72 52L64 56Z",
        ["wave"] = "F:M4 64Q10 16 52 14Q84 16 88 44Q74 28 60 38Q48 52 64 64Q78 70 96 64V78H4Z|A:M4 84H96V93H4Z",
        ["sun"] = "F:M50 26A24 24 0 1 1 50 74A24 24 0 1 1 50 26|A:M50 2L57 18H43ZM50 98L57 82H43ZM2 50L18 43V57ZM98 50L82 43V57ZM16 16L32 23L23 32ZM84 16L68 23L77 32ZM16 84L32 77L23 68ZM84 84L68 77L77 68Z",
        ["quill"] = "F:M92 4Q40 8 24 62L40 70Q84 56 92 4Z|S5:M8 96L66 32|A:M4 88H44V96H4Z",
        ["crown"] = "F:M6 26L28 50L50 14L72 50L94 26L84 76H16Z|A:M16 82H84V93H16ZM50 4A6 6 0 1 1 50 16A6 6 0 1 1 50 4",
        ["bridge"] = "S6:M4 70H96M26 16V88M74 16V88M4 46Q18 42 26 18Q36 60 50 60Q64 60 74 18Q82 42 96 46|A:M4 82Q16 76 27 82T50 82T73 82T96 82V92H4Z",
        ["ball"] = "F:M50 6A44 44 0 1 1 50 94A44 44 0 1 1 50 6|B5:M50 6V94M6 50H94M20 16Q44 50 20 84M80 16Q56 50 80 84",
        ["laurel"] = "S5:M44 92Q8 76 16 24M56 92Q92 76 84 24|F:M16 34Q4 28 8 14Q22 18 16 34ZM14 54Q2 50 2 36Q16 38 14 54ZM20 72Q6 72 4 58Q18 56 20 72ZM84 34Q96 28 92 14Q78 18 84 34ZM86 54Q98 50 98 36Q84 38 86 54ZM80 72Q94 72 96 58Q82 56 80 72Z|A:M50 20L57 40H78L61 52L67 72L50 60L33 72L39 52L22 40H43Z",
        ["light"] = "F:M38 34H62L70 94H30Z|A:M36 14H64V30H36ZM68 14L98 4V40L68 30ZM32 14L2 4V40L32 30Z|F:M34 10L50 2L66 10Z|B:M36 50H64L65 60H35ZM34 74H66L67 84H33Z",
        ["bell"] = "F:M50 10Q76 14 76 46Q76 66 90 78H10Q24 66 24 46Q24 14 50 10Z|A:M40 82H60Q58 96 50 96Q42 96 40 82ZM46 2H54V12H46Z",
        ["leaf"] = "F:M50 2L60 22L78 16L74 38L94 44L76 60L80 74L54 70V96H46V70L20 74L24 60L6 44L26 38L22 16L40 22Z",
        ["key"] = "S10:M50 8A19 19 0 1 1 50 46A19 19 0 1 1 50 8M50 46V94|A:M54 62H76V72H54ZM54 80H70V90H54Z",
        ["book"] = "F:M4 20Q28 12 48 24V88Q28 76 4 84ZM96 20Q72 12 52 24V88Q72 76 96 84Z|A:M50 2L58 14H42Z|B4:M14 38Q28 34 40 40M14 54Q28 50 40 56M86 38Q72 34 60 40M86 54Q72 50 60 56",
        ["torch"] = "F:M34 48H66L58 96H42Z|A:M52 2Q56 14 68 22Q76 34 66 44H34Q24 32 34 20Q38 26 42 26Q42 12 52 2Z",
        ["diamond"] = "F:M26 14H74L98 42L50 96L2 42Z|B4:M2 42H98M26 14L36 42L50 96L64 42L74 14M36 42L50 14L64 42",
    };

    /// <summary>Which emblem a nickname wears (a word anywhere in the club's name).</summary>
    private static readonly (string Art, string Words)[] ByWord =
    {
        ("anchor", "anchors mariners marineros navy"), ("sail", "keelers seahawks admirals"), ("wheel", "skippers navigators ferrymen voyagers midshipmen commodores privateers buccaneers"),
        ("compass", "pathfinders wayfarers mapmakers drifters explorers pioneers"), ("derrick", "roughnecks riggers oilers"), ("tree", "pines redwoods"), ("axe", "lumberjacks sawyers axers"),
        ("lantern", "lamplighters signalmen"), ("canyon", "canyoneers trailmen"), ("hammer", "hammers foundry quarrymen stonecutters"), ("gear", "riveters boilermakers engineers"),
        ("pick", "miners prospectors 49ers"), ("wall", "ironclads wardens"), ("tower", "sentinels citadel towers castellanos"), ("falcon", "ospreys kestrels peregrines hawks falcons"),
        ("wings", "harriers stormbirds eagles albatrosses flyers condors"), ("wader", "herons sandpipers cormorants kingfishers pelicans"), ("owl", "owls"),
        ("horseshoe", "mustangs stallions wranglers broncos cowboys"), ("horns", "bison bulls longhorns buffaloes thundering bulls"), ("antlers", "elks bucks stags"), ("snake", "copperheads rattlers snakes"),
        ("hound", "bulldogs ridgebacks huskies terriers danes hounds salukis"), ("fox", "foxes wolves wolfpack seawolves fox"), ("jaws", "gators"), ("fish", "steelheads sharks"), ("ray", "stingrays"),
        ("trident", "tritons neptunas poseidon"), ("swords", "marauders raiders musketeers corsairs"), ("helm", "knights crusaders"), ("crested", "spartans trojans titans hoplites gladiators"), ("lance", "lancers"),
        ("star", "outlaws sheriffs stars"), ("mask", "bandits"), ("bolt", "shockers thunder"), ("storm", "cyclones hurricanes storm"), ("bow", "archers bowmen"), ("dragon", "dragons"),
        ("wheat", "harvesters cornhuskers"), ("mill", "millers windmills"), ("train", "express horses railway lokomotiv"), ("peaks", "highlanders ridgerunners mountaineers rockets"),
        ("wave", "rivermen shoremen coasters wave tide"), ("sun", "sunbirds suns"), ("flame", "blaze flames fire phoenix"), ("paw", "tigers lions panthers wildcats bears bruins cougars bobcats bearcats grizzlies jaguars leopards catamounts tigres leones"),
        ("crown", "kings royals monarchs"), ("quill", "statesmen governors"),
    };
    private static readonly Dictionary<string, string> WordArt = ByWord.SelectMany(x => x.Words.Split(' ').Select(w => (w, x.Art))).GroupBy(x => x.w).ToDictionary(g => g.Key, g => g.First().Art, StringComparer.OrdinalIgnoreCase);
    /// <summary>For a club whose name says nothing to draw ("United", "Murcia"): general emblems.</summary>
    private static readonly string[] General = { "ball", "crown", "bridge", "tower", "laurel", "light", "bell", "leaf", "key", "torch", "diamond", "peaks", "wave", "sun", "star", "gear", "wings", "wheel", "tree", "compass" };

    /// <summary>The emblem's name for a club.</summary>
    public static string ArtOf(Team t)
    {
        // An NBA or G League team's emblem never draws its nickname: a red bull or a hawk in a ring would be too near the real logo.
        bool real = GraphicsPack.ProKey(t) != null || World.GLeagueClubs.Of(t) != null;
        if (!real) foreach (var w in t.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Reverse())
            if (WordArt.TryGetValue(w, out var a)) return a;
        return General[Pick(t, "art", General.Length)];
    }

    /// <summary>True when the nickname itself chose the emblem.</summary>
    public static bool Named(string nickname) => nickname.Split(' ').Any(w => WordArt.ContainsKey(w));

    private static readonly Dictionary<string, IReadOnlyList<MarkPart>> Parsed = Art.ToDictionary(a => a.Key, a => (IReadOnlyList<MarkPart>)a.Value.Split('|').Select(Part).ToList());
    public static IReadOnlyList<MarkPart> Parts(string art) => Parsed[art];
    public static IEnumerable<string> AllArt => Parsed.Keys;
    private static MarkPart Part(string s)
    {
        int colon = s.IndexOf(':');
        double width = colon > 1 ? double.Parse(s[1..colon], System.Globalization.CultureInfo.InvariantCulture) : 0;
        return new(s[0] switch { 'A' => MarkInk.Accent, 'B' => MarkInk.Body, _ => MarkInk.Ink }, width, s[(colon + 1)..]);
    }

    public static string Frame(Team t) => FramePaths[Pick(t, "frame", Frames)];
    public static string Field(Team t) => FieldPaths[Pick(t, "field", Fields)];
    public static KitCut Kit(Team t) => (KitCut)Pick(t, "kit", Enum.GetValues<KitCut>().Length);

    /// <summary>A pro club's floor.</summary>
    public static FloorLook Floor(Team t)
    {
        var wood = Pick(t, "wood", 10) switch { < 4 => College.WoodTone.Natural, < 8 => College.WoodTone.Light, _ => College.WoodTone.Dark };
        string arena = RealWorld.RealWorldData.Teams.Concat(RealWorld.RealWorldData.Expansion).FirstOrDefault(r => r.City == t.City && r.Name == t.Name)?.Arena
            ?? World.RealClubs.ArenaOf(t) ?? "";
        int lanes = Pick(t, "lanes", 10);
        return new(wood, (FloorPattern)Pick(t, "floor", Enum.GetValues<FloorPattern>().Length), lanes > 1, lanes > 6, arena.ToUpperInvariant());
    }

    /// <summary>The emblem's two inks on the badge: the second colour where it stands out from the first, else white or near-black.</summary>
    public static (string Ink, string Accent) Inks(string primary, string secondary)
    {
        double p = Luma(primary), s = Luma(secondary);
        string plain = p > 0.55 ? "#14171C" : "#FFFFFF";
        return Math.Abs(p - s) >= 0.3 ? (plain, Math.Abs(Luma(plain) - s) < 0.12 ? plain : secondary) : (plain, Mix(plain, primary, 0.3));
    }

    public static double Luma(string hex) => hex.Length != 7 ? 0.5
        : (0.2126 * Convert.ToInt32(hex[1..3], 16) + 0.7152 * Convert.ToInt32(hex[3..5], 16) + 0.0722 * Convert.ToInt32(hex[5..7], 16)) / 255;

    /// <summary><paramref name="a"/> moved <paramref name="f"/> of the way to <paramref name="b"/>.</summary>
    public static string Mix(string a, string b, double f)
    {
        if (a.Length != 7 || b.Length != 7) return a;
        int C(int i) => (int)Math.Round(Convert.ToInt32(a.Substring(i, 2), 16) * (1 - f) + Convert.ToInt32(b.Substring(i, 2), 16) * f);
        return $"#{C(1):X2}{C(3):X2}{C(5):X2}";
    }

    /// <summary>FNV-1a over the club's name and what is being picked: the same in every process and every save.</summary>
    internal static int Pick(Team t, string what, int of)
    {
        uint h = 2166136261;
        foreach (char c in Hardwood.Core.World.RealClubs.PlainName($"{what}|{t.City}|{t.Name}")) h = (h ^ c) * 16777619;
        h ^= h >> 15; h *= 2246822519; h ^= h >> 13;   // the low bits of plain FNV follow the last letters too closely
        return (int)(h % (uint)of);
    }
}
