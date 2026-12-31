using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting.Unicode;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// H1016 (run B6): Avalonia 11.2's line breaker may end a line inside a number, or between it and its sign, once a sentence has a stop, a colon or a
/// comma before it: "Watch: Owen Harper (1 / 6.2 a game)", "Fee: $ / 16.5M". A word joiner (no width, nothing drawn) at that spot keeps the number whole. Only
/// text that wraps and would break there is touched.
/// </summary>
public static class WholeNumbers
{
    /// <summary>U+FEFF, not U+2060: the line rule is the same, and Inter has it (a missing one would put a piece of the line in another font).</summary>
    public const char Joiner = '\uFEFF';

    public static void Register()
    {
        TextBlock.TextProperty.Changed.AddClassHandler<TextBlock>((t, _) => Keep(t));
        TextBlock.TextWrappingProperty.Changed.AddClassHandler<TextBlock>((t, _) => Keep(t));
    }

    private static void Keep(TextBlock t)
    {
        if (t.TextWrapping == TextWrapping.NoWrap || t.Text is not { } text) return;
        var whole = Whole(text);
        if (whole != text) t.SetCurrentValue(TextBlock.TextProperty, whole);
    }

    /// <summary>The text with a joiner wherever a line could end inside a number or between it and the sign or bracket before it.</summary>
    public static string Whole(string text)
    {
        if (!Risky(text)) return text;
        List<int>? at = null;
        var breaks = new LineBreakEnumerator(text);
        while (breaks.MoveNext(out var b))
            if (b.PositionWrap is var i && i > 0 && i < text.Length && Holds(text, i)) (at ??= new()).Add(i);
        if (at == null) return text;
        for (int k = at.Count - 1; k >= 0; k--) text = text.Insert(at[k], Joiner.ToString());
        return text;
    }

    private const string Leads = "($+-#\"[";
    /// <summary>Whether the characters either side of <paramref name="i"/> belong to one number: "1|6", "$|16", "(|$16", " -|16" (not "20-|16").</summary>
    private static bool Holds(string s, int i) =>
        (char.IsAsciiDigit(s[i]) || s[i] is '$' or '+' or '-') && (char.IsAsciiDigit(s[i - 1]) && char.IsAsciiDigit(s[i])
            || Leads.Contains(s[i - 1]) && (i == 1 || char.IsWhiteSpace(s[i - 2]) || Leads.Contains(s[i - 2])));

    private static bool Risky(string s)
    {
        for (int i = 0; i + 1 < s.Length; i++)
            if (Leads.Contains(s[i]) && (char.IsAsciiDigit(s[i + 1]) || s[i + 1] is '$' or '+' or '-')) return true;
        return false;
    }
}
