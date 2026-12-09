using Avalonia.Media;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 361: the colours the Profile, History and Awards mock-ups share (`danny-profile-mockup-dec5`, `danny-history-awards-mockup-dec5`).</summary>
internal static class Drawn
{
    public static IBrush B(string hex) => new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Color.Parse(hex));
    public static readonly IBrush Gold = B("#C9A24A"), SoftGold = B("#E2C172"), GoldBg = B("#2A2414"), GoldLine = B("#5A4520"), Green = B("#7FDCA0"), GreenBar = B("#3F8F5F"), GreenBg = B("#1E3A2A"),
        Red = B("#F3A0A0"), RedBar = B("#A04040"), Amber = B("#F0C56A"), AmberBg = B("#3A2E14"), AmberBar = B("#B08A3A"), Grey = B("#C8CDD6"), Muted = B("#9AA3B2"), Ink = B("#E8EBF0"), Bar = B("#6B7383"),
        Track = B("#262C38"), Line = B("#262C38"), Card = B("#171B23"), Row = B("#1D222C"), Blue = B("#9CC4FF"), BlueBg = B("#1D2433"), DarkInk = B("#14110A"), PillLine = B("#2C3340");

    /// <summary>A banner in a club's colour, fading into the page's card colour.</summary>
    public static IBrush Banner(Team? club)
    {
        var c = club != null ? ThemeService.AccentFor(club) : ThemeService.DefaultAccent;
        Color Mix(double k) => Color.FromRgb((byte)(23 + (c.R - 23) * k), (byte)(27 + (c.G - 27) * k), (byte)(35 + (c.B - 35) * k));
        return new LinearGradientBrush
        {
            StartPoint = new Avalonia.RelativePoint(0, 0, Avalonia.RelativeUnit.Relative), EndPoint = new Avalonia.RelativePoint(1, 0.3, Avalonia.RelativeUnit.Relative),
            GradientStops = { new GradientStop(Mix(0.26), 0), new GradientStop(Mix(0.16), 0.4), new GradientStop(Mix(0), 0.85) },
        };
    }
    public static IBrush Accent(Team? club) => new SolidColorBrush(club != null ? ThemeService.AccentFor(club) : ThemeService.DefaultAccent);
    public static string Plural(int n, string one, string? many = null) => $"{n} {(n == 1 ? one : many ?? one + "s")}";
    public static string Ord(int n) => n + ((n % 100) is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });
    public static string Pct(int w, int l) => (w / (double)Math.Max(1, w + l)).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture).TrimStart('0') is { Length: > 0 } t && w < w + l ? t : w > 0 ? "1.000" : ".000";
}

/// <summary>Run 361: a round filter or year pill (<paramref name="Solid"/>: gold when on, as the year and record pills are drawn).</summary>
public sealed record DrawnPill(string Label, bool On, IRelayCommand Go, bool Solid = false, string? Tip = null)
{
    public IBrush Bg => !On ? Drawn.Row : Solid ? Drawn.Gold : Drawn.GoldBg;
    public IBrush Fg => !On ? Drawn.Grey : Solid ? Drawn.DarkInk : Drawn.Gold;
    public IBrush Edge => On ? Drawn.Gold : Drawn.PillLine;
}

/// <summary>Run 361: a labelled number on a banner.</summary>
public sealed record DrawnFact(string Key, string Value, IBrush Fg, string Tip = "");

/// <summary>Run 361: a step on the way to something: its tick, its bar (0-100) and its count.</summary>
public sealed record DrawnStep(string Label, bool Done, double Fill, string Value)
{
    public string Mark => Done ? "✓" : "";
    public IBrush DotBg => Done ? Drawn.GreenBg : Drawn.Track;
    public IBrush BarBrush => Done ? Drawn.GreenBar : Drawn.AmberBar;
}
