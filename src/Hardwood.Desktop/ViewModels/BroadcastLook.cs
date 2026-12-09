using Avalonia;
using Avalonia.Media;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 356: a broadcast package's colours as brushes, for the score bug, the strip and the box score's banner.</summary>
public sealed record BroadcastLook(BroadcastPackage Package)
{
    private static IBrush B(string c) => new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Color.Parse(c));
    public string Code => Package.Code;
    public string Name => Package.Name;
    /// <summary>H521 (run 382): the strip's tag names the channel as a channel ("BCC TV"): bare initials read as a team.</summary>
    public string TickLabel => Package.TickLabel == Package.Code ? AsChannel(Package.Code) : Package.TickLabel;
    /// <summary>A channel's letters with "TV" after them, unless they already say so ("CCG TV").</summary>
    public static string AsChannel(string code) => code.Length == 0 || code.Split(' ').Contains("TV") ? code : code + " TV";
    public IBrush Edge { get; } = B(Package.BugEdge);
    public IBrush Top { get; } = B(Package.BugTop);
    public IBrush TopInk { get; } = B(Package.BugTopInk);
    public IBrush Clock { get; } = B(Package.ClockBack);
    public IBrush Accent { get; } = B(Package.Accent);
    public IBrush Tick { get; } = B(Package.TickBack);
    public CornerRadius Radius => new(Package.Rounded ? 8 : 3);
}
