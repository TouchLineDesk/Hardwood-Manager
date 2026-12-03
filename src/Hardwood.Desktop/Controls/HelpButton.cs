using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// Run 307 (tactics overhaul slice T4, the first hour): a small round "?" beside a page's title. Pressing it opens a short
/// list of lines in a flyout, so a page's explanation lives one press away instead of in a paragraph under the title
/// (Danny's standing rule `danny-less-text-fm-layout-dec2`).
/// </summary>
public sealed class HelpButton : Button
{
    protected override System.Type StyleKeyOverride => typeof(Button);

    public static readonly StyledProperty<string> TitleProperty = AvaloniaProperty.Register<HelpButton, string>(nameof(Title), "How it works");
    public static readonly StyledProperty<string[]?> LinesProperty = AvaloniaProperty.Register<HelpButton, string[]?>(nameof(Lines));

    public string Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string[]? Lines { get => GetValue(LinesProperty); set => SetValue(LinesProperty, value); }

    /// <summary>The flyout last opened (tests read it).</summary>
    public Flyout? Opened { get; private set; }

    public HelpButton()
    {
        Content = new TextBlock { Text = "?", FontWeight = FontWeight.Bold, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        Width = 22; Height = 22; MinWidth = 22; MinHeight = 22;
        Padding = new Thickness(0);
        CornerRadius = new CornerRadius(11);
        HorizontalContentAlignment = HorizontalAlignment.Center;
        VerticalContentAlignment = VerticalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        ToolTip.SetTip(this, "How it works");
    }

    /// <summary>The flyout's content: the title, then one wrapped line per point.</summary>
    public StackPanel Build()
    {
        var panel = new StackPanel { Spacing = 6, MaxWidth = 340 };
        panel.Children.Add(new TextBlock { Text = Title.ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeight.SemiBold, LetterSpacing = 1, Opacity = 0.75 });
        foreach (var line in Lines ?? System.Array.Empty<string>())
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            row.Children.Add(new TextBlock { Text = "•", Margin = new Thickness(0, 0, 6, 0) });
            var t = new TextBlock { Text = line, TextWrapping = TextWrapping.Wrap, FontSize = 12.5 };
            Grid.SetColumn(t, 1);
            row.Children.Add(t);
            panel.Children.Add(row);
        }
        return panel;
    }

    protected override void OnClick()
    {
        base.OnClick();
        Opened = new Flyout { Content = Build(), Placement = PlacementMode.BottomEdgeAlignedLeft };
        Opened.ShowAt(this);
    }
}
