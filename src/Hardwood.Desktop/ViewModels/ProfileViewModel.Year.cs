using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 530: one bar of the year's progress row; pressing it goes to its card.</summary>
public sealed partial class YearBar : ObservableObject
{
    /// <summary>0 to 1.</summary>
    [ObservableProperty] private double _fill;
    [ObservableProperty] private IBrush _track = Brushes.Transparent;
    [ObservableProperty] private IBrush _ink = Brushes.White;
    public string Tip { get; init; } = "";
    public required IRelayCommand Go { get; init; }
}

/// <summary>
/// Run 530 (broadcast package item 6, `danny-broadcast-graphics-dec22`; Danny's canvas board "Your year in review",
/// https://claude.ai/artifact/EzNwPrfUmBRxh6VdBcueZv): the Profile page's "Year in review" tab, from your season review until the
/// next season starts: full-screen cards that play one after another. Read from <see cref="YearReview"/>.
/// </summary>
public sealed partial class ProfileViewModel
{
    public const int YearTab = 4;
    public bool IsYear => View == YearTab;
    [ObservableProperty] private bool _hasYear;
    [ObservableProperty] private string _yrKicker = "";
    [ObservableProperty] private string _yrBig = "";
    [ObservableProperty] private string _yrLine = "";
    [ObservableProperty] private string _yrSmall = "";
    [ObservableProperty] private string _yrFooter = "";
    [ObservableProperty] private IBrush _yrFill = Brushes.Transparent;
    [ObservableProperty] private IBrush _yrInk = Brushes.White;
    [ObservableProperty] private IBrush _yrAccent = Brushes.White;
    [ObservableProperty] private IBrush _yrSub = Brushes.White;
    [ObservableProperty] private IBrush _yrNextBg = Brushes.White;
    [ObservableProperty] private IBrush _yrNextFg = Brushes.Black;
    [ObservableProperty] private bool _yrHasPlayer;
    [ObservableProperty] private IReadOnlyList<YearBar> _yrBars = Array.Empty<YearBar>();
    /// <summary>The cards go by on their own; the view runs the clock.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(YrPlayText))] private bool _yrPlaying;
    public string YrPlayText => YrPlaying ? "Pause" : YrIndex >= YrBars.Count - 1 && YrBars.Count > 0 ? "Play again" : "Play";
    /// <summary>Bumped when another card is up, so the view plays its entrance.</summary>
    [ObservableProperty] private int _yrStamp;
    /// <summary>A show the viewer hasn't seen yet (the page is filled before its view exists): it starts by itself, once.</summary>
    public bool YearDue { get; set; }
    public int YrIndex { get; private set; }
    /// <summary>The canvas's size for this card's headline, before the view fits it to the width.</summary>
    public double YrBigSize { get; private set; } = 140;
    /// <summary>How long the card stays up while playing: the canvas's 4.5 seconds, longer when there is more to read.</summary>
    public TimeSpan YrStay => TimeSpan.FromSeconds(Math.Max(4.5, 1.5 + (YrLine.Length + YrSmall.Length) / 18.0));

    private YearReview? _year;
    private string? _yearShown;

    private void BuildYear()
    {
        var s = Session;
        HasYear = YearReview.Ready(s);
        // The review is gone (the next season has begun) while its tab was open.
        if (!HasYear) { _year = null; _yearShown = null; YearDue = false; YrPlaying = false; YrBars = Array.Empty<YearBar>(); if (IsYear) View = 0; return; }
        if (!IsYear) return;   // built when the tab is open: it reads every game of yours
        string key = $"{s.Seed}|{s.Coach.Name}|{s.League.Season}|{s.HumanTeam.Id}";
        bool fresh = key != _yearShown;
        var on = fresh || _year is not { } old || YrIndex >= old.Cards.Count ? (YearReview.Kind?)null : old.Cards[YrIndex].Kind;
        _year = YearReview.Build(s);
        if (_year is not { Cards.Count: > 0 } y) { HasYear = false; View = 0; return; }
        _yearShown = key;
        YrFooter = $"HSN · YOUR {JobRecords.Season(y.Season)}";
        // The cards can change under an open tab (a message deleted): the bars follow, and the card you're on stays.
        if (fresh || !YrBars.Select(b => b.Tip).SequenceEqual(y.Cards.Select(c => Sentence(c.Kicker))))
        {
            YrBars = y.Cards.Select((c, i) => new YearBar { Tip = Sentence(c.Kicker), Go = new RelayCommand(() => ShowCard(i, stop: true)) }).ToList();
            YrIndex = Math.Max(0, y.Cards.ToList().FindIndex(c => c.Kind == on));
        }
        if (fresh) { YearDue = true; YrPlaying = false; }
        DrawCard();
        if (fresh) YrStamp++;
    }

    private static string Sentence(string kicker) => kicker.Length == 0 ? "" : kicker[..1] + kicker[1..].ToLowerInvariant();

    /// <summary>Puts a card up. A press stops the show; the clock's own steps don't.</summary>
    private void ShowCard(int i, bool stop)
    {
        if (_year is not { } y || i < 0 || i >= y.Cards.Count) return;
        if (stop) YrPlaying = false;
        YearDue = false;
        YrIndex = i;
        DrawCard();
        YrStamp++;
    }

    [RelayCommand] private void YrBack() => ShowCard(YrIndex == 0 ? YrBars.Count - 1 : YrIndex - 1, stop: true);
    [RelayCommand] private void YrNext() => ShowCard((YrIndex + 1) % Math.Max(1, YrBars.Count), stop: true);
    [RelayCommand]
    private void YrToggle()
    {
        if (YrPlaying) { YrPlaying = false; return; }
        if (YrIndex >= YrBars.Count - 1) ShowCard(0, stop: false);
        YrPlaying = true;
    }
    [RelayCommand] private void YrPlayer() { if (_year?.Cards[YrIndex].Who is { } p) { YrPlaying = false; Shell.ShowPlayerCard(p); } }

    /// <summary>The clock: this card's time is up. The show stops on the last one.</summary>
    public void YearTimeUp()
    {
        if (YrIndex < YrBars.Count - 1) ShowCard(YrIndex + 1, stop: false);
        else YrPlaying = false;
    }

    private void DrawCard()
    {
        var y = _year!;
        YrIndex = Math.Clamp(YrIndex, 0, y.Cards.Count - 1);
        var c = y.Cards[YrIndex];
        static IBrush B(string hex) => Drawn.B(hex);
        IBrush white = Brushes.White;
        (YrFill, YrInk, YrAccent, YrSub, YrBigSize) = c.Kind switch
        {
            YearReview.Kind.Record => GameNightViewModel.Colours(y.Team) is var (fill, ink, accent, _) ? (fill, ink, accent, ink, 220d) : default,
            YearReview.Kind.Night => (B("#F2B632"), B("#141007"), B("#3D2F08"), B("#3D2F08"), 120d),
            YearReview.Kind.Player => (B("#13233F"), white, B("#6EA8FF"), B("#C9D6F0"), 140d),
            YearReview.Kind.Hurt => (B("#5A1A22"), white, B("#FFB3B3"), B("#F0C9CD"), 140d),
            YearReview.Kind.Board => (B("#1D2433"), white, B("#F2B632"), B("#C3CAD6"), 150d),
            _ => (B("#0B0F19"), white, B("#F2B632"), B("#AEB7C6"), 160d),
        };
        bool dark = YrInk is ISolidColorBrush k && GameNightViewModel.Luma(k.Color) > 0.5;   // white type: a dark card
        YrNextBg = dark ? white : B("#0B0F19"); YrNextFg = dark ? B("#0B0F19") : white;
        YrKicker = c.Kicker; YrBig = c.Big; YrLine = c.Line; YrSmall = c.Small;
        YrHasPlayer = c.Who != null;
        for (int i = 0; i < YrBars.Count; i++)
        {
            YrBars[i].Fill = i <= YrIndex ? 1 : 0;
            YrBars[i].Track = B(dark ? "#40FFFFFF" : "#40000000"); YrBars[i].Ink = YrInk;
        }
        OnPropertyChanged(nameof(YrPlayText));
    }
}
