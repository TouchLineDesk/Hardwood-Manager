namespace Hardwood.Core.Names;

/// <summary>Small words in a sentence.</summary>
public static class Words
{
    /// <summary>"A", "A and B", "A, B and C" (H1041, bug run B8: "Zion Williamson, Dejounte Murray used the relegation release").</summary>
    public static string And(IEnumerable<string> items)
    {
        var x = items.ToList();
        return x.Count < 2 ? string.Concat(x) : $"{string.Join(", ", x.Take(x.Count - 1))} and {x[^1]}";
    }

    /// <summary>A league's name in a sentence: "the NBA G League" (H1041: "Dallas Mavericks drop into NBA G League").</summary>
    public static string TheLeague(string name) => name.StartsWith("The ", StringComparison.OrdinalIgnoreCase) ? name : $"the {name}";
}
