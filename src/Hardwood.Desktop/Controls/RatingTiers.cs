using Avalonia.Media;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// Run 342 (queue item 1, Danny's `danny-staff-player-mockup-approved-dec5`): the five tiers every 1–20 rating is drawn in
/// (player attributes, staff ratings, coach attributes, strengths bars). Only the extremes are filled, so a glance shows
/// where a player is elite and where he is lacking:
/// 17–20 Elite = a solid green chip (#22C55E, dark text); 14–16 Good = a bright white number; 10–13 Average = a dim grey
/// number; 7–9 Weak = an amber chip (#F59E0B, dark text); 1–6 Poor = a red chip (#EF4444, white text). Bars use the same tiers.
/// </summary>
public static class RatingTiers
{
    public enum Tier { Poor, Weak, Average, Good, Elite }

    public static Tier Of(int value) => value switch
    {
        >= 17 => Tier.Elite,
        >= 14 => Tier.Good,
        >= 10 => Tier.Average,
        >= 7 => Tier.Weak,
        _ => Tier.Poor,
    };

    /// <summary>The tier's word, for tooltips ("Elite").</summary>
    public static string Word(int value) => Of(value).ToString();

    /// <summary>The number's ink: dark on the filled chips, white or grey on the plain ones.</summary>
    public static string Ink(int value) => Of(value) switch
    {
        Tier.Elite => "#0B1A10",
        Tier.Good => "#F4F6FA",
        Tier.Average => "#8B96A5",
        Tier.Weak => "#1F1400",
        _ => "#FFFFFF",
    };

    /// <summary>The chip behind the number: filled for Elite, Weak and Poor only; transparent otherwise.</summary>
    public static string Fill(int value) => Of(value) switch
    {
        Tier.Elite => "#22C55E",
        Tier.Weak => "#F59E0B",
        Tier.Poor => "#EF4444",
        _ => "#00000000",
    };

    /// <summary>The bar's colour for the same value.</summary>
    public static string Bar(int value) => Of(value) switch
    {
        Tier.Elite => "#22C55E",
        Tier.Good => "#D9DEE7",
        Tier.Average => "#5B6372",
        Tier.Weak => "#F59E0B",
        _ => "#EF4444",
    };

    public static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex));
}
