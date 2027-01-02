using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 611: a UI test's window is drawn whatever ran before it (<see cref="TestAppBuilder"/>).</summary>
public class Run611DrawingTests
{
    private sealed class Painted : Control
    {
        public int Times;
        public override void Render(DrawingContext context) { Times++; context.FillRectangle(Brushes.Red, new Rect(Bounds.Size)); }
    }

    /// <summary>Each turn has a rendering state of its own, apart from the one for what happens between tests, and leaves its window open.</summary>
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void A_window_is_drawn_whatever_an_earlier_test_left_behind(int turn)
    {
        var scopes = TestAppBuilder.Scopes().ToList();
        Assert.True(scopes.Count > 1);
        var mine = scopes[0][TestAppBuilder.RenderingState] as Func<object?>; var between = scopes[^1][TestAppBuilder.RenderingState] as Func<object?>;
        Assert.NotNull(mine?.Invoke()); Assert.NotNull(between?.Invoke()); Assert.NotSame(mine!(), between!());
        Assert.Same(mine(), TestAppBuilder.RenderingState.GetProperty("Instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(null));

        var box = new Painted(); var w = new Window { Width = 200, Height = 100, Content = box };
        w.Show();
        w.CaptureRenderedFrame()?.Dispose();
        Assert.True(box.Times > 0, $"turn {turn}: never drawn");
    }
}
