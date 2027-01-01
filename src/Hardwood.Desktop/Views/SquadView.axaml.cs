using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

public partial class SquadView : UserControl
{
    /// <summary>Room the cards need beside the side panel: the chemistry dial and its bars, or two cards side by side.</summary>
    public const double MainNeed = 440;

    public SquadView()
    {
        InitializeComponent();
        var reflow = Controls.Reflow.Watch(Page, Main, Side, gap: 12, leftNeed: () => MainNeed);
        // Stacked, the side panel spans the page and the whole page scrolls (the cards and the table show in full).
        reflow.Stacking += stacked =>
        {
            Side.Width = stacked ? double.NaN : 300;
            // The cards' row sizes to its content while the page scrolls (a star row there let the table's row come up short).
            Page.RowDefinitions[0].Height = stacked ? Avalonia.Controls.GridLength.Auto : new Avalonia.Controls.GridLength(1, Avalonia.Controls.GridUnitType.Star);
            PageScroll.VerticalScrollBarVisibility = stacked ? Avalonia.Controls.Primitives.ScrollBarVisibility.Auto : Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled;
        };
        DataContextChanged += (_, _) => { if (this.IsAttachedToVisualTree()) Follow(DataContext as SquadViewModel); };
    }

    // Run 601: with little room the talks are under the cards, out of sight, so "Talk to him" seemed to do nothing. The page's view model
    // outlives its views: one that has left the window lets go of it.
    private SquadViewModel? _vm;
    private void Follow(SquadViewModel? vm)
    {
        if (ReferenceEquals(vm, _vm)) return;
        if (_vm != null) _vm.TalkOpened -= ShowTalk;
        _vm = vm;
        if (vm != null) { vm.TalkOpened += ShowTalk; if (vm.TalkAsked) ShowTalk(); }
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); Follow(DataContext as SquadViewModel); }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { base.OnDetachedFromVisualTree(e); Follow(null); }

    private void ShowTalk() => Dispatcher.UIThread.Post(() =>
    {
        if (_vm is not { TalkAsked: true } vm || !IsEffectivelyVisible) return;   // the window holds each page twice, one of them hidden
        vm.TalkAsked = false;
        TalkPanel.BringIntoView();
    }, DispatcherPriority.Loaded);

    /// <summary>N1b (run 325): a national player's name opens his profile.</summary>
    private void OnNationPlayer(object? sender, RoutedEventArgs e)
    {
        if (DataContext is SquadViewModel vm && (sender as Control)?.DataContext is NationalSquadRow row) vm.Shell.ShowPlayerCard(row.Player);
    }

    /// <summary>Run 74: a player's card picks him for the side panel (his reasons and the talk buttons).</summary>
    private void OnCardClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is SquadViewModel vm && (sender as Control)?.DataContext is MoodRow row) vm.Pick(row);
    }
}
