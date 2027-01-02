using Avalonia;
using Avalonia.Controls;

namespace Hardwood.Tests;

/// <summary>
/// Run 610: notes every control that was given a transform while this is open, so a test can say "the entrance played" without
/// catching it half way. The boards' entrances run on the clock: on a busy machine one can be over before the test looks
/// (Run538's test failed that way once, in run 608).
/// </summary>
internal sealed class Moved : IDisposable
{
    private readonly HashSet<Control> _seen = new();
    private readonly IDisposable _watch;
    public Moved() => _watch = Visual.RenderTransformProperty.Changed.AddClassHandler<Control>((c, e) => { if (e.NewValue != null) _seen.Add(c); });
    public bool Did(Control c) => _seen.Contains(c);
    public void Dispose() => _watch.Dispose();
}
