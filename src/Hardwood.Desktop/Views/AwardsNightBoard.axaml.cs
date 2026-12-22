using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Threading;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

/// <summary>
/// The awards studio's motion (run 511): the board snaps in (contents up from 25% and 40 px home in 300 ms, ease-out) with
/// the HSN light sweep on each new beat, and the winner's beat drops gold confetti over about 1.6 s. Every frame is computed
/// from the clock, so a slow machine ends on time; with <see cref="Motion"/> off (tests) each beat shows where it ends up.
/// </summary>
public partial class AwardsNightBoard : UserControl
{
    /// <summary>Off in tests that measure the page mid-beat.</summary>
    public static bool Motion { get; set; } = true;

    public const int ConfettiPieces = 90;
    private readonly List<(Rectangle piece, double x, double y, double fall, double spin)> _confetti = new();
    private readonly TranslateTransform _slide = new();
    private readonly TranslateTransform _sweepAt = new(-160, 0);
    private DispatcherTimer? _timer;
    private AwardsViewModel? _vm;
    private int _beatPlayed = -1;

    public AwardsNightBoard()
    {
        InitializeComponent();
        DrawWall();
        MakeConfetti();
        Body.RenderTransform = _slide;
        Sweep.RenderTransform = new TransformGroup { Children = { new SkewTransform(-20, 0), _sweepAt } };
        DataContextChanged += (_, _) => Hook();
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnVm; _vm.PropertyChanged += OnVm; } Settle(); };
        DetachedFromVisualTree += (_, _) => { Finish(); if (_vm != null) _vm.PropertyChanged -= OnVm; };
    }

    private void Hook()
    {
        if (_vm != null) _vm.PropertyChanged -= OnVm;
        _vm = DataContext as AwardsViewModel;
        if (_vm != null) _vm.PropertyChanged += OnVm;
        Settle();
    }

    private void OnVm(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AwardsViewModel.NightBeat)) Play();
    }

    /// <summary>The empty set: slanted light bars across the LED wall, in the HSN navy with a gold one; no people.</summary>
    private void DrawWall()
    {
        var bars = new (double x, double w, string fill)[] { (60, 140, "#0F1828"), (260, 60, "#121D31"), (1100, 180, "#0F1828"), (1330, 50, "#3A2E14"), (1420, 120, "#121D31") };
        foreach (var (x, w, fill) in bars)
        {
            var r = new Rectangle { Width = w, Height = 560, Fill = new SolidColorBrush(Color.Parse(fill)), RenderTransform = new SkewTransform(-20, 0) };
            Canvas.SetLeft(r, x); Canvas.SetTop(r, 0);
            Wall.Children.Add(r);
        }
        var rule = new Rectangle { Width = 1600, Height = 2, Fill = new SolidColorBrush(Color.Parse("#2A3550")) };
        Canvas.SetTop(rule, 60);
        Wall.Children.Add(rule);
    }

    /// <summary>Ninety gold and white slips from a fixed seed (the same fall every time), each with its resting place along
    /// the top of the wall, above the cards and the plate.</summary>
    private void MakeConfetti()
    {
        var rng = new Random(511);
        string[] colours = { "#F2B632", "#F2B632", "#F7D27A", "#FFFFFF", "#C9971F" };
        for (int i = 0; i < ConfettiPieces; i++)
        {
            var piece = new Rectangle
            {
                Width = 8 + rng.Next(8), Height = 4 + rng.Next(6), Fill = new SolidColorBrush(Color.Parse(colours[rng.Next(colours.Length)])),
                RenderTransform = new RotateTransform(rng.Next(360)), IsVisible = false,
            };
            double x = rng.NextDouble() * 1600, y = 4 + rng.NextDouble() * 46;   // they settle along the wall's top rule, clear of the text
            Confetti.Children.Add(piece);
            _confetti.Add((piece, x, y, 0.4 + rng.NextDouble() * 0.6, rng.Next(-360, 360)));
            Canvas.SetLeft(piece, x); Canvas.SetTop(piece, y);
        }
    }

    /// <summary>Shows the current beat as it ends up (no motion): used on attach and when motion is off.</summary>
    private void Settle()
    {
        Finish();
        if (_vm != null) _beatPlayed = _vm.NightBeat;
    }

    private void Play()
    {
        if (_vm == null) return;
        if (_vm.NightBeat == _beatPlayed) return;
        _beatPlayed = _vm.NightBeat;
        if (!Motion || !IsEffectivelyVisible) { Finish(); return; }
        _timer?.Stop();
        var start = DateTime.UtcNow;
        bool winner = _vm.NightOnWinner;
        Sweep.IsVisible = true;
        foreach (var c in _confetti) c.piece.IsVisible = winner;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) =>
        {
            double ms = (DateTime.UtcNow - start).TotalMilliseconds;
            double t = Math.Clamp(ms / 300.0, 0, 1), ease = 1 - Math.Pow(1 - t, 3);
            Body.Opacity = 0.25 + 0.75 * ease;
            _slide.X = -40 * (1 - ease);
            double s = Math.Clamp((ms - 120) / 700.0, 0, 1);
            _sweepAt.X = -160 + s * (1600 + 320);
            if (winner)
                foreach (var (piece, x, y, fall, spin) in _confetti)
                {
                    double f = Math.Clamp(ms / (1600.0 * fall + 400), 0, 1), fe = 1 - Math.Pow(1 - f, 2);
                    Canvas.SetTop(piece, -260 * fall + (y + 260 * fall) * fe);
                    Canvas.SetLeft(piece, x + Math.Sin(ms / 220.0 + x) * 10 * (1 - fe));
                    if (piece.RenderTransform is RotateTransform rt) rt.Angle = spin * fe;
                }
            if (ms >= (winner ? 2000 : 920)) Finish();
        });
        _timer.Start();
    }

    private void Finish()
    {
        _timer?.Stop();
        _timer = null;
        Body.Opacity = 1;
        _slide.X = 0;
        Sweep.IsVisible = false;
        _sweepAt.X = -160;
        bool winner = _vm?.NightOnWinner == true;
        foreach (var (piece, x, y, _, spin) in _confetti)
        {
            piece.IsVisible = winner;
            Canvas.SetLeft(piece, x); Canvas.SetTop(piece, y);
            if (piece.RenderTransform is RotateTransform rt) rt.Angle = spin;
        }
    }
}
