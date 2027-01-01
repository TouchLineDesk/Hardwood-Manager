using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Xunit;

namespace Hardwood.Tests;

/// <summary>H1103 (run L6): the top bar's live line lost its last letters at some scores, in a bar with room to spare.</summary>
public class LogicL6TopBarLineTests
{
    [AvaloniaFact]
    public void The_top_bars_line_is_whole_at_every_score()
    {
        var line = new SnugText { FontSize = 11.5, MaxWidth = 320, TextTrimming = TextTrimming.CharacterEllipsis };
        var w = new Window { Width = 800, Height = 200, Content = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Children = { new StackPanel { Children = { line } } } } };
        w.Show();
        try
        {
            foreach (var who in new[] { "USA", "GSW", "VT", "LTU" })
                foreach (var when in new[] { "Halftime", "Q3" })
                    for (int us = 20; us < 60; us++)
                    {
                        line.Text = LiveGameViewModel.TopBarLine(true, who, when, false, us, us + 5); w.UpdateLayout();
                        Assert.False(line.TextLayout.TextLines[0].HasCollapsed, line.Text);
                    }
            line.Text = new string('W', 80); w.UpdateLayout();
            Assert.True(line.TextLayout.TextLines[0].HasCollapsed && line.Bounds.Width <= 320); // a line that is too long still trims
        }
        finally { w.Close(); }
    }
}
