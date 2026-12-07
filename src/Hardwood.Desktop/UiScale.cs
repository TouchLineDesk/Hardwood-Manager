using Avalonia.Media;

namespace Hardwood.Desktop;

/// <summary>
/// The text and interface size setting (roadmap 1): one scale for the whole window, so every font, chart and column
/// grows together and pages reflow rather than clip. Stored in <see cref="AppSettings.UiScale"/>.
/// </summary>
public static class UiScale
{
    /// <summary>Run 369 (as drawn): up to 175%. Over <see cref="Always"/> the window must be wide enough (<see cref="NeedsWidth"/>); in a
    /// narrower one the game shows the biggest size that fits.</summary>
    public const double Min = 0.9, Max = 1.75, Always = 1.3;
    public static readonly int[] Percents = { 90, 100, 115, 130, 150, 175 };

    /// <summary>The narrowest layout every page is checked at: a 1280 px window at 130%.</summary>
    public const double NarrowestLayout = 1280 / 1.3;
    /// <summary>The window width a size needs (0: any).</summary>
    public static double NeedsWidth(double scale) => scale <= Always + 0.001 ? 0 : Math.Ceiling(NarrowestLayout * scale);
    /// <summary>The size shown in a window this wide.</summary>
    public static double Fit(double scale, double windowWidth) =>
        Clamp(scale) <= Always || !double.IsFinite(windowWidth) || windowWidth <= 0 ? Clamp(scale) : Math.Min(Clamp(scale), Math.Max(Always, windowWidth / NarrowestLayout));

    /// <summary>Raised when the size changes, so open windows can rescale.</summary>
    public static event Action<double>? Changed;

    public static double Clamp(double scale) => double.IsFinite(scale) ? Math.Clamp(scale, Min, Max) : 1.0;

    public static double Current => Clamp(AppSettings.Current.UiScale);

    public static ITransform Transform(double scale) => new ScaleTransform(Clamp(scale), Clamp(scale));

    public static void Set(double scale)
    {
        scale = Clamp(scale);
        var settings = AppSettings.Current;
        if (Math.Abs(settings.UiScale - scale) < 0.001) return;
        settings.UiScale = scale;
        settings.Save();
        Changed?.Invoke(scale);
    }

    public static string Label(int percent) => percent == 100 ? "100% (standard)" : $"{percent}%";
}
