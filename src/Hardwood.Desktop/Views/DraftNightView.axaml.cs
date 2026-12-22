using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Threading;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.Graphics;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

/// <summary>
/// Draft night's stage (B3, run 142; graphics-only since run 510, Danny Dec 22): places the screen, the side board and the
/// lecterns' crest cards on the empty rendered set, runs the on-the-clock countdown, and plays each beat's motion: the
/// screen snaps in (about 0.3 s) with the HSN light sweep, and a pick's reveal runs the gold "THE PICK IS IN" wipe.
/// </summary>
public partial class DraftNightView : UserControl
{
    /// <summary>Off in tests that measure the page mid-beat, so text is always where it ends up and the clock reads 4:00.</summary>
    public static bool Motion { get; set; } = true;

    private readonly BroadcastSet _set = BroadcastArt.Draft;
    /// <summary>The part of the 1920 × 1080 frame on the stage: the screen, the podium and the four lecterns.</summary>
    public static readonly Rect Crop = new(170, 90, 1600, 900);
    /// <summary>Where the lower third's foot sits on the stage (over the empty podium, clear of the crest cards).</summary>
    private const double PlateFoot = 882;
    private readonly List<(Border card, Border medal, TeamLogo logo, TextBlock kicker, TextBlock abbr)> _cards = new();
    private OffseasonViewModel? _vm;
    private DispatcherTimer? _beatTimer, _clockTimer;
    private DateTime _clockFrom;
    private readonly TranslateTransform _slide = new();
    private readonly TranslateTransform _sweepAt = new(-140, 0);
    private readonly TranslateTransform _bandAt = new(-1600, 0);
    // Run 515: the lottery reveal board's card slides home and the light sweep crosses it.
    private readonly TranslateTransform _bigSlide = new();
    private readonly TranslateTransform _bigSweepAt = new(-160, 0);

    public DraftNightView()
    {
        InitializeComponent();
        Backdrop.Source = _set.Frame;
        Canvas.SetLeft(Backdrop, -Crop.X); Canvas.SetTop(Backdrop, -Crop.Y);
        var r = _set.Screen.Translate(new Vector(-Crop.X, -Crop.Y));
        Canvas.SetLeft(ScreenPanel, r.X); Canvas.SetTop(ScreenPanel, r.Y);
        ScreenPanel.Width = r.Width; ScreenPanel.Height = r.Height;
        // The pick-is-in band crosses the screen's foot.
        Canvas.SetTop(PickInBand, r.Bottom - 36);
        PickInBand.RenderTransform = _bandAt;
        ScreenBody.RenderTransform = _slide;
        Sweep.RenderTransform = new TransformGroup { Children = { new SkewTransform(-20, 0), _sweepAt } };
        // The side board sits over the stage-right sign, from the screen's top down.
        Canvas.SetLeft(SideBoard, Crop.Width - 16 - SideBoard.Width); Canvas.SetTop(SideBoard, 12);
        SideBoard.MaxHeight = 470;
        // Without the frame's JSON (a stripped build), four cards along the stage.
        var cards = _set.Cards.Length > 0 ? _set.Cards : Enumerable.Range(0, 4).Select(i => new Rect(860 + i * 255, 800, 130, 92)).ToArray();
        foreach (var cr in cards)
        {
            var rr = cr.Translate(new Vector(-Crop.X, -Crop.Y));
            double m = Math.Max(28, rr.Height - 40);
            var logo = new TeamLogo { ShowRank = false, Width = m - 8, Height = m - 8, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
            var medal = new Border { Width = m, Height = m, CornerRadius = new CornerRadius(m / 2), Background = new SolidColorBrush(Color.Parse("#F4F6FA")), Child = logo, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
            var kicker = new TextBlock { FontSize = 13, FontWeight = FontWeight.Bold, LetterSpacing = 1, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center };
            var abbr = new TextBlock { FontFamily = BroadcastType.Headline, FontSize = 30, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center, Children = { medal, abbr } };
            var border = new Border
            {
                Width = rr.Width, Height = rr.Height, CornerRadius = new CornerRadius(3), Padding = new Thickness(4, 3),
                Child = new StackPanel { Spacing = 2, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, Children = { kicker, row } },
            };
            Canvas.SetLeft(border, rr.X); Canvas.SetTop(border, rr.Y);
            Cards.Children.Add(border);
            _cards.Add((border, medal, logo, kicker, abbr));
        }
        BigBody.RenderTransform = _bigSlide;
        BigSweep.RenderTransform = new TransformGroup { Children = { new SkewTransform(-20, 0), _bigSweepAt } };
        DataContextChanged += (_, _) => Hook();
        LowerThird.SizeChanged += (_, _) => PlacePlate();
        EnvelopeGrid.LayoutUpdated += (_, _) => SetColumns();
        BoardList.LayoutUpdated += (_, _) => SetColumns();
        DetachedFromVisualTree += (_, _) => { FinishBeat(); StopClock(); if (_vm != null) _vm.PropertyChanged -= OnVm; };
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnVm; _vm.PropertyChanged += OnVm; } RestartClock(); };
        PlacePlate();
    }

    private void Hook()
    {
        if (_vm != null) _vm.PropertyChanged -= OnVm;
        _vm = DataContext as OffseasonViewModel;
        if (_vm != null) _vm.PropertyChanged += OnVm;
        FillCards(); SetColumns(); RestartClock(); PaintReveal();
    }

    /// <summary>Run 515: the reveal board's progress bar and the big card's colour, with ink that reads on it.</summary>
    private void PaintReveal()
    {
        if (_vm == null) return;
        RevealBar.Width = Math.Round(Math.Clamp(_vm.RevealFill, 0, 1) * 604);
        var fill = Color.TryParse(_vm.BigFill, out var c) ? c : Color.Parse("#1A2030");
        bool light = Luma(fill) > 0.55;
        BigCard.Background = new SolidColorBrush(fill);
        var ink = light ? Color.Parse("#101318") : Colors.White;
        var gold = _vm.BigCrest == null ? Color.Parse("#F2B632") : light ? Color.Parse("#101318") : Color.Parse("#F2C94C");
        BigTeamText.Foreground = new SolidColorBrush(ink);
        BigLineText.Foreground = new SolidColorBrush(light ? Color.Parse("#1E2430") : Color.Parse("#E6EAF0"));
        BigPickText.Foreground = new SolidColorBrush(gold);
        BigKickerText.Foreground = new SolidColorBrush(gold);
    }

    private void OnVm(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(OffseasonViewModel.RepCards)) FillCards();
        else if (e.PropertyName is nameof(OffseasonViewModel.EnvelopeColumns) or nameof(OffseasonViewModel.BoardColumns)) SetColumns();
        else if (e.PropertyName == nameof(OffseasonViewModel.NightStep)) { PaintReveal(); PlayBeat(); RestartClock(); }
        else if (e.PropertyName is nameof(OffseasonViewModel.BigFill) or nameof(OffseasonViewModel.RevealFill) or nameof(OffseasonViewModel.BigCrest)) PaintReveal();
    }

    private void SetColumns()
    {
        if (_vm != null && EnvelopeGrid.ItemsPanelRoot is UniformGrid g && g.Columns != _vm.EnvelopeColumns) g.Columns = _vm.EnvelopeColumns;
        if (_vm != null && BoardList.ItemsPanelRoot is UniformGrid b && b.Columns != _vm.BoardColumns) b.Columns = _vm.BoardColumns;
    }

    /// <summary>A sealed card is dark with a gold "?"; a revealed one takes the club's flat primary colour, its crest
    /// medallion and its abbreviation, in ink that reads on that colour.</summary>
    private void FillCards()
    {
        var reps = _vm?.RepCards ?? new List<RepCard>();
        for (int i = 0; i < _cards.Count; i++)
        {
            var rep = i < reps.Count ? reps[i] : null;
            var (card, medal, logo, kicker, abbr) = _cards[i];
            card.IsVisible = rep != null;
            if (rep == null) continue;
            var team = rep.Team;
            var fill = team != null && Color.TryParse(team.PrimaryColor, out var c) ? c : Color.Parse("#1A1F2A");
            var ink = team == null ? Color.Parse("#F2B632") : Luma(fill) > 0.55 ? Color.Parse("#101318") : Colors.White;
            card.Background = new SolidColorBrush(fill);
            kicker.Text = rep.Kicker;
            kicker.Foreground = new SolidColorBrush(team == null ? Color.Parse("#C9D1D9") : ink);
            logo.Team = team;
            medal.IsVisible = team != null;
            abbr.Text = team?.Abbreviation ?? "?";
            abbr.Foreground = new SolidColorBrush(ink);
        }
    }

    private static double Luma(Color c) => (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;

    /// <summary>The lower third grows upward from its foot over the empty podium.</summary>
    private void PlacePlate() => Canvas.SetTop(LowerThird, PlateFoot - Math.Max(LowerThird.Bounds.Height, 90));

    /// <summary>The screen's snap-in: contents fade up from 25% and slide 40 px home in 300 ms (ease-out), the light sweep
    /// crosses in 700 ms; on a pick's reveal the gold band wipes in (200 ms), holds, and wipes out by 900 ms. Every frame
    /// is computed from the clock, so a slow machine ends on time.</summary>
    private void PlayBeat()
    {
        if (!Motion || !IsEffectivelyVisible) { FinishBeat(); return; }
        _beatTimer?.Stop();
        var start = DateTime.UtcNow;
        bool band = _vm?.NightPickIn == true;
        Sweep.IsVisible = true;
        BigSweep.IsVisible = _vm?.NightOnLottery == true;
        PickInBand.IsVisible = band;
        static double s0(double ms) => Math.Clamp((ms - 120) / 700.0, 0, 1);
        double w = ScreenPanel.Width, bw = PickInBand.Width;
        _beatTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) =>
        {
            double ms = (DateTime.UtcNow - start).TotalMilliseconds;
            double t = Math.Clamp(ms / 300.0, 0, 1), ease = 1 - Math.Pow(1 - t, 3);
            ScreenBody.Opacity = 0.25 + 0.75 * ease;
            _slide.X = -40 * (1 - ease);
            BigBody.Opacity = ScreenBody.Opacity;
            _bigSlide.X = 40 * (1 - ease);
            _bigSweepAt.X = -160 + s0(ms) * (BigCard.Width + 320);
            double s = Math.Clamp((ms - 120) / 700.0, 0, 1);
            _sweepAt.X = -140 + s * (w + 280);
            if (band)
            {
                double inn = Math.Clamp(ms / 200.0, 0, 1), outt = Math.Clamp((ms - 700) / 200.0, 0, 1);
                _bandAt.X = -bw * (1 - (1 - Math.Pow(1 - inn, 3))) + bw * outt * outt;
            }
            if (ms >= 920) FinishBeat();
        });
        _beatTimer.Start();
    }

    private void FinishBeat()
    {
        _beatTimer?.Stop();
        _beatTimer = null;
        ScreenBody.Opacity = 1;
        _slide.X = 0;
        BigBody.Opacity = 1;
        _bigSlide.X = 0;
        BigSweep.IsVisible = false;
        _bigSweepAt.X = -160;
        Sweep.IsVisible = false;
        _sweepAt.X = -140;
        PickInBand.IsVisible = false;
        _bandAt.X = -PickInBand.Width;
    }

    /// <summary>The show's clock: four minutes from each beat that puts a club on the clock, counting down once a second
    /// and holding at 0:00. Presentation only: the picks are already made, and Next moves on whatever it reads. It holds
    /// at 4:00 on your own clock (nothing picks for you when it runs out) and runs only while the stage is on screen.</summary>
    private void RestartClock()
    {
        StopClock();
        ClockText.Text = Clock(OffseasonViewModel.SecondsPerPick);
        if (!Motion || _vm is not { NightShowsClock: true, ClockRuns: true } || !IsEffectivelyVisible) return;
        _clockFrom = DateTime.UtcNow;
        _clockTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(250), DispatcherPriority.Background, (_, _) =>
        {
            int left = OffseasonViewModel.SecondsPerPick - (int)(DateTime.UtcNow - _clockFrom).TotalSeconds;
            ClockText.Text = Clock(left);
            if (left <= 0) StopClock();
        });
        _clockTimer.Start();
    }

    private void StopClock() { _clockTimer?.Stop(); _clockTimer = null; }

    public static string Clock(int seconds)
    {
        seconds = Math.Max(0, seconds);
        return $"{seconds / 60}:{seconds % 60:00}";
    }
}
