using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Threading;

namespace Hardwood.Desktop.Views;

/// <summary>
/// Run 514 (broadcast package item 3, `danny-broadcast-graphics-dec22`): the team-colour three-bar replay wipe from the
/// art-direction canvas. Three slanted bars (the side's colour, gold, the other side's colour) cross the area left to right in
/// about 0.55 s. Every frame is computed from the clock; with <see cref="GameNightBoard.Motion"/> off (tests) nothing moves and
/// nothing shows. It never takes a click.
/// </summary>
public sealed class ReplayWipe : Canvas
{
    public const double Duration = 550;
    private static readonly IBrush Gold = new SolidColorBrush(Color.Parse("#F2B632"));
    private readonly Rectangle[] _bars = new Rectangle[3];
    private readonly TranslateTransform[] _at = new TranslateTransform[3];
    private DispatcherTimer? _timer;

    public ReplayWipe()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
        for (int i = 0; i < 3; i++)
        {
            _at[i] = new TranslateTransform();
            _bars[i] = new Rectangle { IsVisible = false, RenderTransform = new TransformGroup { Children = { new SkewTransform(-18, 0), _at[i] } } };
            Children.Add(_bars[i]);
        }
        DetachedFromVisualTree += (_, _) => Stop();
    }

    /// <summary>Wipe once in <paramref name="side"/>'s colour, gold and <paramref name="other"/>'s.</summary>
    public void Play(IBrush side, IBrush other)
    {
        // Before its first layout (a board just put up) the stage's own size stands in.
        double W = Bounds.Width > 0 ? Bounds.Width : Parent is Control { Width: > 0 } pw ? pw.Width : 0;
        double H = Bounds.Height > 0 ? Bounds.Height : Parent is Control { Height: > 0 } ph ? ph.Height : 0;
        if (!GameNightBoard.Motion || VisualRoot == null || W <= 0 || H <= 0) { Stop(); return; }
        var fills = new[] { side, Gold, other };
        double w = Math.Max(120, W * 0.22), h = H + 40;
        for (int i = 0; i < 3; i++) { _at[i].X = -w * 1.6 - i * 70; _bars[i].Fill = fills[i]; _bars[i].Width = w; _bars[i].Height = h; _bars[i].IsVisible = true; SetTop(_bars[i], -20); }
        _timer?.Stop();
        var start = DateTime.UtcNow;
        double travel = W + w * 2 + 3 * 70;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) =>
        {
            double ms = (DateTime.UtcNow - start).TotalMilliseconds;
            for (int i = 0; i < 3; i++)
            {
                double t = Math.Clamp((ms - i * 50) / (Duration - 100), 0, 1);
                double ease = t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;
                _at[i].X = -w * 1.6 - i * 70 + ease * travel;
            }
            if (ms >= Duration) Stop();
        });
        _timer.Start();
    }

    private void Stop()
    {
        _timer?.Stop();
        _timer = null;
        foreach (var b in _bars) b.IsVisible = false;
    }
}
