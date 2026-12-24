using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

/// <summary>
/// Run 535: the signing-day board. The canvas's motion, computed from the clock: the card rises 30 px and fades in over 0.35 s,
/// the school's band opens from its middle after 0.15 s, and the program he joins flashes gold in the rankings and fades in 1.2 s.
/// </summary>
public partial class SigningDayView : UserControl
{
    /// <summary>Off in tests and screenshots: the board is drawn at rest.</summary>
    public static bool Motion { get; set; } = true;
    /// <summary>As the bubble board (H705): on a narrower page the board is 800 wide, so its text stays readable.</summary>
    public const double NarrowBelow = BubbleWatchView.NarrowBelow;
    public bool Narrow { get; private set; }
    private SigningDayModel? _vm;
    private DispatcherTimer? _timer;
    private List<Border> _flashes = new();
    private bool _pending;

    public SigningDayView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_vm != null) _vm.PropertyChanged -= OnVm;
            _vm = DataContext as SigningDayModel;
            if (_vm != null) _vm.PropertyChanged += OnVm;
            Due();
        };
        DetachedFromVisualTree += (_, _) => { Finish(); if (_vm != null) _vm.PropertyChanged -= OnVm; };
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnVm; _vm.PropertyChanged += OnVm; } Lay(); Due(); };
        SizeChanged += (_, e) => { Narrow = e.NewSize.Width < NarrowBelow; Lay(); };
        SdRanks.Loaded += (_, _) => Lay();
        SdRows.Loaded += (_, _) => Lay();
    }

    private void Lay()
    {
        Board.Width = Narrow ? 800 : 1280;
        Board.Classes.Set("narrow", Narrow);
        SdBody.Margin = Narrow ? new Thickness(24, 20, 24, 24) : new Thickness(48, 28, 48, 32);
        SdTitle.FontSize = Narrow ? 32 : 44;
        SdGrid.ColumnDefinitions = new ColumnDefinitions(Narrow ? "*" : "700,32,452");
        Grid.SetColumn(SdRankBox, Narrow ? 0 : 2);
        Grid.SetRow(SdRankBox, Narrow ? 1 : 0);
        SdRankBox.Margin = new Thickness(0, Narrow ? 16 : 0, 0, 0);
        SdCard.MinHeight = Narrow ? 380 : 452;
        if (SdRanks.ItemsPanelRoot is UniformGrid ranks) ranks.Columns = Narrow ? 2 : 1;
        if (SdRows.ItemsPanelRoot is UniformGrid rows) rows.Columns = Narrow ? 2 : 3;
    }

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SigningDayModel.Stamp)) { SdScroll.Offset = default; Due(); }   // a name in the list: back up to the card
        else if (e.PropertyName == nameof(SigningDayModel.HasMan)) Finish();   // started over: nothing keeps moving
    }

    /// <summary>Plays the entrance the board owes, once it is on screen.</summary>
    private void Due()
    {
        if (_pending || _vm is not { EntranceDue: true }) return;
        _pending = true;
        Dispatcher.UIThread.Post(() => { _pending = false; Play(); }, DispatcherPriority.Loaded);
    }

    private static double Ease(double t) => 1 - Math.Pow(1 - Math.Clamp(t, 0, 1), 3);

    private void Play()
    {
        Finish();
        if (_vm is not { EntranceDue: true } || !Motion || !IsEffectivelyVisible || this.GetVisualRoot() == null) return;
        _vm.EntranceDue = false;
        _flashes = SdRanks.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("sdFlash") && b.DataContext is SigningRank { Fresh: true }).ToList();
        var start = DateTime.UtcNow;
        Frame(0);
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) =>
        {
            double ms = (DateTime.UtcNow - start).TotalMilliseconds;
            if (ms >= 1200) Finish(); else Frame(ms);
        });
        _timer.Start();
    }

    private void Frame(double ms)
    {
        double card = Ease(ms / 350);
        SdCard.Opacity = card;
        SdCard.RenderTransform = new TranslateTransform(0, 30 * (1 - card));
        SdBand.RenderTransform = new ScaleTransform(Ease((ms - 150) / 450), 1);
        foreach (var f in _flashes) f.Opacity = Math.Pow(1 - Math.Clamp(ms / 1200, 0, 1), 2);
    }

    private void Finish()
    {
        _timer?.Stop();
        _timer = null;
        SdCard.Opacity = 1;
        SdCard.RenderTransform = SdBand.RenderTransform = null;
        foreach (var f in _flashes) f.Opacity = 0;
        _flashes = new();
    }
}
