using Avalonia.Media;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.Graphics;

/// <summary>
/// The broadcast package's type (Danny, Dec 22: Anton headlines over Inter body). Anton is bundled under
/// <c>Assets/Fonts</c> (SIL Open Font License 1.1) in the same collection as the bracket's condensed faces.
/// </summary>
public static class BroadcastType
{
    private static FontFamily? _headline;
    private static FontManager? _for;

    /// <summary>Anton, or the default face if the bundled collection can't be loaded. Checked again whenever the font
    /// manager changes (a test's headless app), since the collection is registered per font manager.</summary>
    public static FontFamily Headline
    {
        get
        {
            var probe = MadnessBracketView.Condensed;   // registers fonts:hardwood with the current font manager
            var fm = FontManager.Current;
            if (_headline != null && ReferenceEquals(fm, _for)) return _headline;
            _for = fm;
            var anton = new FontFamily("fonts:hardwood#Anton");
            _headline = ReferenceEquals(probe, FontFamily.Default)
                || !fm.TryGetGlyphTypeface(new Typeface(anton), out _) ? FontFamily.Default : anton;
            return _headline;
        }
    }
}
