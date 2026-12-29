using Hardwood.Core.Graphics;
using Hardwood.Core.Model;

namespace Hardwood.Core.College;

/// <summary>What the student section is known for (the number is saved).</summary>
public enum StudentTradition { None = 0, RollCall = 1, Bounce = 2, Keys = 3 }

/// <summary>
/// Visual run V16 (`danny-campus-extras-dec24`, 5): the student section's name and its one tradition, as its coach has chosen them (<see cref="CampusLook.Section"/>), and the words the commentary and the news use for them. A program where nobody chose
/// has none, and every line about its students reads as it always did. For show: no crowd, no home edge and no recruit follows from it.
/// </summary>
public sealed record StudentSection(string Name, StudentTradition Tradition)
{
    public const int NameMax = 24;
    /// <summary>The keys come out in the last minute of the last period with the home side this far ahead.</summary>
    public const int KeysLead = 9; public const double KeysClock = 60;

    /// <summary>The program's section, or null when it has no name.</summary>
    public static StudentSection? Of(Team program) => program.Money.Program.Look is { Section.Length: > 0 } look ? new(look.Section, look.Tradition) : null;

    /// <summary>A typed name, with no mark at its end: the sentences bring their own.</summary>
    public static string CleanName(string? typed) => CampusLook.Clean(typed, NameMax).TrimEnd('!', '.', ',', '-', '&', ' ');

    /// <summary>The name inside a sentence ("the Dog Pound").</summary>
    public string Said => Name.StartsWith("The ", StringComparison.OrdinalIgnoreCase) ? "the " + Name[4..] : Name;

    public static string TitleOf(StudentTradition t) => t switch { StudentTradition.RollCall => "Roll call", StudentTradition.Bounce => "The bounce", StudentTradition.Keys => "Keys out", _ => "None" };
    /// <summary>What they do, for the choice's tooltip.</summary>
    public static string About(StudentTradition t) => t switch
    {
        StudentTradition.RollCall => "At the tip they shout the name of every home starter until he waves.",
        StudentTradition.Bounce => "They bounce as one through every timeout.",
        StudentTradition.Keys => $"They jingle their keys in the last minute of a home win by {KeysLead} or more: time to drive home.",
        _ => "No tradition of their own.",
    };

    /// <summary>Before the tip: the roll call, by surname; null for any other tradition.</summary>
    public string? Tip(IEnumerable<Player> starters) => Tradition == StudentTradition.RollCall && starters.Select(p => p.LastName).ToList() is { Count: > 1 } five ? $"Roll call from {Said}: {string.Join(", ", five.SkipLast(1))} and {five[^1].TrimEnd('.')}." : null;
    /// <summary>At a timeout, once a half.</summary>
    public string? AtTimeout(int half) => Tradition != StudentTradition.Bounce ? null : half <= 1 ? $"No sitting down for {Said}: they bounce through every timeout." : $"More bouncing from {Said}, end to end.";
    /// <summary>As a trip starts in the last minute.</summary>
    public string? Late(bool lastPeriod, double clock, int homeLead) => Tradition == StudentTradition.Keys && lastPeriod && clock <= KeysClock && homeLead >= KeysLead ? $"Out come the keys from {Said}: time to drive home." : null;

    /// <summary>The first night of practice, for the inbox.</summary>
    public string? Midnight => Tradition switch
    {
        StudentTradition.RollCall => $"The roll call from {Said} goes through the whole roster.", StudentTradition.Bounce => $"The bouncing from {Said} starts before the first whistle.",
        StudentTradition.Keys => $"The keys stay in the pockets of {Said} until there is a game to win.", _ => null,
    };

    /// <summary>A name to start from, by the school's mascot.</summary>
    public static string Suggest(Team program) => Mascots.Of(program) switch
    {
        MascotKind.Dog => "The Dog Pound", MascotKind.Wolf or MascotKind.Fox or MascotKind.Bear or MascotKind.Badger or MascotKind.Cat => "The Den", MascotKind.Eagle or MascotKind.Owl or MascotKind.Songbird or MascotKind.Duck or MascotKind.Phoenix => "The Flock",
        MascotKind.Bull or MascotKind.Ram or MascotKind.Horse or MascotKind.Deer or MascotKind.Moose => "The Herd", MascotKind.Gator or MascotKind.Fish or MascotKind.Turtle or MascotKind.Crab or MascotKind.Otter => "The Deep End", MascotKind.Bee => "The Hive",
        MascotKind.Pirate or MascotKind.Sailor or MascotKind.Viking => "The Crew", MascotKind.Storm => "The Eye", MascotKind.Knight or MascotKind.King => "The Court Guard", _ => "The Sixth Man",
    };
}
