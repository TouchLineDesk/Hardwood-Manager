using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

/// <summary>Visual run V12: on a wide page the picked building's card lies over an empty top corner of the picture, the one away from that building; on a narrow one (a small window, big text) it goes under the picture.</summary>
public partial class CampusView : UserControl
{
    public const double CardOverMin = 1000;
    /// <summary>Visual run V13: how long Play stands at each stop. The timer runs only while it plays and the page is on screen.</summary>
    public static readonly TimeSpan Stop = TimeSpan.FromSeconds(1.6);
    private readonly DispatcherTimer _play = new() { Interval = Stop }; private CampusViewModel? _vm;
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e); if (_vm != null) _vm.PropertyChanged -= Heard; _vm = DataContext as CampusViewModel; if (_vm != null) _vm.PropertyChanged += Heard; Run();
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); if (_vm != null) { _vm.PropertyChanged -= Heard; _vm.PropertyChanged += Heard; } Run(); }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { base.OnDetachedFromVisualTree(e); _play.Stop(); if (_vm != null) { _vm.PropertyChanged -= Heard; _vm.Playing = false; } }
    private void Heard(object? sender, System.ComponentModel.PropertyChangedEventArgs e) { if (e.PropertyName == nameof(CampusViewModel.Playing)) Run(); }
    private void Run() { if (_vm?.Playing == true) _play.Start(); else _play.Stop(); }

    public CampusView() { InitializeComponent(); _play.Tick += (_, _) => _vm?.Tick(); CampusStage.SizeChanged += (_, e) => Place(e.NewSize.Width); CampusPicture.PropertyChanged += (_, e) => { if (e.Property == CampusMap.PickedProperty) Place(CampusStage.Bounds.Width); }; }

    /// <summary>Visual run V15: Enter in the name box is the button.</summary>
    private void NameKey(object? sender, Avalonia.Input.KeyEventArgs e) { if (e.Key == Avalonia.Input.Key.Enter) { _vm?.NameArenaCommand.Execute(null); e.Handled = true; } }

    private void SectionKey(object? sender, Avalonia.Input.KeyEventArgs e) { if (e.Key == Avalonia.Input.Key.Enter) { _vm?.NameSectionCommand.Execute(null); e.Handled = true; } }

    private void Place(double width)
    {
        bool over = width >= CardOverMin;
        Grid.SetRow(CampusCard, over ? 0 : 1); CampusCard.Width = over ? 290 : double.NaN; CampusCard.Margin = over ? new Thickness(12, 12, 12, 0) : new Thickness(0, 10, 0, 0);
        Grid.SetRow(CampusCustom, over ? 0 : 1); (CampusCustom.Width, CampusCustom.Margin) = (CampusCard.Width, CampusCard.Margin); CampusCustom.HorizontalAlignment = over ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;
        CampusCard.HorizontalAlignment = !over ? HorizontalAlignment.Stretch : CampusPicture.Picked == CampusSpot.Practice ? HorizontalAlignment.Left : HorizontalAlignment.Right;
    }
}
