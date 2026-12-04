namespace Hardwood.Core.Presentation;

/// <summary>
/// H345 (run 316): "a" or "an" before a word or a number as it is spoken ("an 8-0 run", "an 11-year deal",
/// "an 18-2 season", "an assistant coach", "an ankle sprain"). For numbers and plain words only: a word is judged by its
/// first letter, so initialisms ("an MVP") and words like "one-year" or "European" are not handled; callers don't pass them.
/// </summary>
public static class Articles
{
    /// <summary>"a" or "an" for <paramref name="next"/>, the word or number that follows.</summary>
    public static string For(string next)
    {
        if (string.IsNullOrEmpty(next)) return "a";
        char c = next[0];
        if (char.IsDigit(c))
        {
            int i = 0;
            while (i < next.Length && char.IsDigit(next[i])) i++;
            string digits = next[..i];
            // Spoken: eight, eighty-, eight hundred, eight thousand… all start with a vowel sound; so do eleven and eighteen
            // (and eleven/eighteen thousand: 11,000 and 18,500 are rare here, but read the same).
            if (c == '8') return "an";
            if (digits.Length is 2 or 5 && digits.StartsWith("11", StringComparison.Ordinal)) return "an";
            if (digits.Length is 2 or 5 && digits.StartsWith("18", StringComparison.Ordinal)) return "an";
            return "a";
        }
        return "aeiouAEIOU".IndexOf(c) >= 0 ? "an" : "a";
    }

    /// <summary>The phrase with its article: "an 8-0", "a 12-0", "an assistant coach".</summary>
    public static string With(string next) => $"{For(next)} {next}";

    /// <summary>The number with its article: "an 8", "an 11", "a 12".</summary>
    public static string With(int n) => With(n.ToString(System.Globalization.CultureInfo.InvariantCulture));
}
