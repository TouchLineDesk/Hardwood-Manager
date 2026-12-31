using Avalonia;
using Avalonia.Controls;

namespace Hardwood.Desktop.Views;

/// <summary>What a page does in a window shorter than <see cref="MainWindow.MinPageHeight"/> (H512, run B6), so one bar moves it.</summary>
public enum ShortWindow
{
    /// <summary>The page keeps the shell's minimum height, and the shell scrolls it.</summary>
    Shell,
    /// <summary>The page takes the window's height: its own list is the one scroll area (Leagues, College, Standings, The summer and more).</summary>
    Fit,
    /// <summary>As <see cref="Fit"/>, but under <see cref="MainWindow.GrowBelow"/> the page is as tall as what is on it: its lists show in full, and the shell
    /// scrolls the whole page (the Squad tabs and the Team page, whose tiles leave a list little room).</summary>
    Grow,
}

/// <summary>Set on a page's root: <c>v:PageFit.Short="Grow"</c>.</summary>
public static class PageFit
{
    public static readonly AttachedProperty<ShortWindow> ShortProperty = AvaloniaProperty.RegisterAttached<UserControl, ShortWindow>("Short", typeof(PageFit));
    /// <summary>The least height a <see cref="ShortWindow.Fit"/> page can be read at (B11): in a window shorter still the shell scrolls it, so nothing is out of reach.</summary>
    public static readonly AttachedProperty<double> LeastProperty = AvaloniaProperty.RegisterAttached<UserControl, double>("Least", typeof(PageFit));
    static PageFit() => LeastProperty.Changed.AddClassHandler<UserControl>((page, _) => (TopLevel.GetTopLevel(page) as MainWindow)?.FitPage());
    public static double GetLeast(UserControl page) => page.GetValue(LeastProperty);
    public static void SetLeast(UserControl page, double value) => page.SetValue(LeastProperty, value);
    public static ShortWindow GetShort(UserControl page) => page.GetValue(ShortProperty);
    public static void SetShort(UserControl page, ShortWindow value) => page.SetValue(ShortProperty, value);
}
