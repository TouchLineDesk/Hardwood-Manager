using Avalonia.Controls;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

public partial class SettingsView : UserControl
{
    private TopLevel? _top;
    public SettingsView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Tell();
        Body.SizeChanged += (_, e) => Fold(e.NewSize.Width < FoldBelow);
    }

    /// <summary>On a page narrower than this the sections' list goes above the section.</summary>
    public const double FoldBelow = 680;
    private bool _folded;
    private void Fold(bool fold)
    {
        if (fold == _folded) return;
        _folded = fold;
        Body.ColumnDefinitions[0].Width = new GridLength(fold ? 0 : 190); Body.ColumnDefinitions[1].Width = new GridLength(fold ? 0 : 18);
        Grid.SetColumnSpan(Menu, fold ? 3 : 1); Grid.SetRowSpan(Menu, fold ? 1 : 2);
        Menu.Margin = new Avalonia.Thickness(0, 0, 0, fold ? 12 : 0);
        Grid.SetRow(Pane, fold ? 1 : 0); Grid.SetRowSpan(Pane, fold ? 1 : 2);
    }

    private void Tell() { if (DataContext is SettingsViewModel vm && _top is { Bounds.Width: > 0 } top) vm.WindowWidth = top.Bounds.Width; }
    private void OnSize(object? sender, SizeChangedEventArgs e) => Tell();
    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _top = TopLevel.GetTopLevel(this);
        if (_top != null) _top.SizeChanged += OnSize;
        Tell();
    }
    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        if (_top != null) _top.SizeChanged -= OnSize;
        _top = null;
        base.OnDetachedFromVisualTree(e);
    }
}
