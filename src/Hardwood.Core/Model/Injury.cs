namespace Hardwood.Core.Model;

public enum InjurySeverity { Minor, Moderate, Severe, SeasonEnding }

public sealed class Injury
{
    public required string Name { get; init; }
    public InjurySeverity Severity { get; init; }
    public DateOnly Occurred { get; init; }
    /// <summary>First day the player is available again.</summary>
    public DateOnly ReturnDate { get; init; }
    /// <summary>Permanent attribute damage already applied (for severe injuries), for display.</summary>
    public int AttributeLoss { get; init; }

    /// <summary>H944 (run 572): its name in the middle of a sentence: "sprained ankle", but "ACL tear" and "Achilles rupture".</summary>
    public string InWords => Name.Length == 0 || Name.StartsWith("ACL", StringComparison.Ordinal) || Name.StartsWith("Achilles", StringComparison.Ordinal)
        ? Name : char.ToLowerInvariant(Name[0]) + Name[1..];

    public int DaysOut(DateOnly today) => Math.Max(0, ReturnDate.DayNumber - today.DayNumber);
    public bool IsOut(DateOnly today) => today < ReturnDate;

    /// <summary>H1035 (bug run B7): the day he is back, with its year when it is most of a year off: an Achilles on May 3 2027, "out approximately
    /// 375 days (expected return May 12)", read as nine days. H1058 (bug run B9): next year's date has it from half a year off, when the same day this
    /// year is the nearer one: "back Jan 3" on Apr 5 read as three months ago.</summary>
    public string BackOn(DateOnly today) => DaysOut(today) >= YearFrom || DaysOut(today) > HalfYear && ReturnDate.Year != today.Year
        ? $"{ReturnDate:MMM d, yyyy}" : $"{ReturnDate:MMM d}";
    private const int YearFrom = 300, HalfYear = 182;

    public override string ToString() => $"{Name} ({Severity})";
}

/// <summary>Catalogue of injury types with day ranges; drawn from with severity weights.</summary>
public static class InjuryCatalogue
{
    public sealed record Kind(string Name, InjurySeverity Severity, int MinDays, int MaxDays, double Weight, bool Physical);

    public static readonly Kind[] Kinds =
    {
        new("Ankle sprain", InjurySeverity.Minor, 2, 10, 22, false),
        new("Knee soreness", InjurySeverity.Minor, 1, 7, 14, false),
        new("Back spasms", InjurySeverity.Minor, 2, 8, 10, false),
        new("Illness", InjurySeverity.Minor, 1, 4, 10, false),
        new("Hamstring strain", InjurySeverity.Moderate, 10, 25, 12, false),
        new("Calf strain", InjurySeverity.Moderate, 8, 21, 8, false),
        new("Groin strain", InjurySeverity.Moderate, 7, 20, 7, false),
        new("Wrist sprain", InjurySeverity.Moderate, 7, 18, 5, false),
        new("Concussion", InjurySeverity.Moderate, 5, 14, 4, false),
        new("Broken finger", InjurySeverity.Moderate, 14, 30, 4, false),
        new("High ankle sprain", InjurySeverity.Severe, 28, 50, 4, false),
        new("Meniscus tear", InjurySeverity.Severe, 40, 75, 3, true),
        new("Broken hand", InjurySeverity.Severe, 35, 55, 2, false),
        new("Stress fracture (foot)", InjurySeverity.Severe, 45, 90, 2, true),
        new("ACL tear", InjurySeverity.SeasonEnding, 240, 330, 1.2, true),
        new("Achilles rupture", InjurySeverity.SeasonEnding, 270, 365, 0.6, true),
    };

    /// <summary>D90 (run 427): the fewest days a Severe kind keeps a man out; a pro knock's longer stay stops short of it.</summary>
    public static readonly int ShortestSevere = Kinds.Where(k => k.Severity >= InjurySeverity.Severe).Min(k => k.MinDays);
}
