using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Desktop.Audio;

namespace Hardwood.Desktop.ViewModels;

/// <summary>A row of the studio's big screen, ready to draw.</summary>
public sealed record DeskRowView(string Label, string Away, string Home, IBrush AwayBrush, IBrush HomeBrush, FontWeight AwayWeight, FontWeight HomeWeight, IBrush Fill, double Size = 22)
{
    public double LabelSize => Size - 3;
    public bool HasLabel => Label != "";
    /// <summary>A line of its own (around college): it takes the screen's whole width.</summary>
    public int Span => Label == "" && Home == "" ? 3 : 1;
}

/// <summary>
/// A show on the HSN studio set (B4a, run 143): the pre-game show and the halftime desk play their beats one at a time on
/// the big screen, with the speaker's line in a bubble. Next, Autorun and Skip to the end, as on the Selection Show.
/// Run 241 (V2 of the voice plan): with the voice pack installed each beat's line is also spoken in its speaker's
/// voice (<see cref="StudioVoiceCast"/>), made ahead in the background; Autorun waits for the voice, and Skip,
/// Continue and leaving the show stop it at once. Without the pack nothing changes. Run 242 (V3): names from the
/// pronunciation list (<see cref="SpeechNames"/>), each voice's own pace, and a longer pause when the speaker changes.
/// </summary>
public sealed partial class DeskReelViewModel : ObservableObject
{
    public IReadOnlyList<DeskBeat> Beats { get; }
    public Team Away { get; }
    public Team Home { get; }
    /// <summary>The words on the desk's front panel ("SELECTION SHOW" in the render; painted over by the game).</summary>
    public string Plate { get; }
    public IBrush Accent { get; }
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(3.5) };
    private readonly IStudioSpeech? _speech;
    private readonly SpeechLexicon _lexicon;
    private readonly float _speed;
    private DateTime _beatAt = DateTime.UtcNow, _quietAt = DateTime.UtcNow;
    private bool _quiet;
    private bool _left;

    /// <summary>Autorun with a voice: the next beat comes this long after the line has been spoken when the same
    /// person speaks next (V3, run 242)...</summary>
    public static readonly TimeSpan SameSpeakerGap = TimeSpan.FromSeconds(0.45);
    /// <summary>...and this long when someone else takes the next line, a beat for the hand-off.</summary>
    public static readonly TimeSpan NewSpeakerGap = TimeSpan.FromSeconds(0.9);
    /// <summary>Autorun: a beat with no line (or no voice) stays up this long.</summary>
    public static readonly TimeSpan BeatTime = TimeSpan.FromSeconds(3.5);

    public DeskReelViewModel(IReadOnlyList<DeskBeat> beats, Team away, Team home, string plate, string accent = "#7C5CFF", IStudioSpeech? speech = null)
    {
        Beats = beats.Count > 0 ? beats : new[] { new DeskBeat("HSN", plate, Array.Empty<DeskRow>(), null) };
        Away = away; Home = home; Plate = plate.ToUpperInvariant(); Accent = B(accent);
        _speech = speech;
        _speed = StudioSpeech.Speed;
        _lexicon = Lexicon(away, home);
        if (_speech != null) _timer.Interval = TimeSpan.FromSeconds(0.25);
        _timer.Tick += (_, _) => Tick(DateTime.UtcNow);
        if (_speech != null)
        {
            _speech.Prepare(Beats.Where(b => b.Line != null).Select(b => Spoken(b.Line!)).ToList(), _speed);
            SpeakCurrent();
        }
    }

    /// <summary>The show speaks (a voice pack is installed and Studio voices is on).</summary>
    public bool Voiced => _speech != null;

    /// <summary>What the speaker says for a line, and in which voice.</summary>
    public (string Said, string Voice) Spoken(StudioLine line) => (SpeechText.Say(line.Text, _lexicon), StudioVoiceCast.For(line.Speaker));

    /// <summary>Tonight's clubs by their abbreviations ("BOS" is said "Celtics"), on top of the pronunciation list
    /// (<see cref="SpeechNames"/>, V3).</summary>
    public static SpeechLexicon Lexicon(Team away, Team home)
    {
        var lex = SpeechNames.Lexicon();
        foreach (var t in new[] { away, home }) if (t.Abbreviation != "" && t.Name != "") lex.Add(t.Abbreviation, t.Name);
        return lex;
    }

    private void SpeakCurrent()
    {
        _beatAt = DateTime.UtcNow;
        if (_speech == null || _left) return;
        if (Current.Line is { } line) { var (said, voice) = Spoken(line); _speech.Say(said, voice, _speed); }
        else _speech.Stop();
    }

    partial void OnIndexChanged(int value)
    {
        if (_quiet) { _beatAt = DateTime.UtcNow; return; }
        SpeakCurrent();
    }

    /// <summary>Autorun's clock (the timer's tick; tests call it with their own time). Without a voice: next beat every
    /// tick. With one: once the line has been said and a short gap has passed (the show waits for a slow line).</summary>
    public void Tick(DateTime now)
    {
        if (!Autorunning) return;
        if (_speech != null)
        {
            if (_speech.Busy) { _quietAt = now; return; }
            var gap = GapAfter(Index);
            if (now - _quietAt < gap) return;
            if (now - _beatAt < (Current.Line != null ? gap : BeatTime)) return;
            _quietAt = now;
        }
        if (CanNext) { Next(); _beatAt = now; } else StopAutorun();
    }

    /// <summary>The pause after beat <paramref name="index"/>'s line before the next one (V3): longer when the next line
    /// is someone else's.</summary>
    public TimeSpan GapAfter(int index)
    {
        var here = index >= 0 && index < Beats.Count ? Beats[index].Line?.Speaker : null;
        var next = index + 1 < Beats.Count ? Beats[index + 1].Line?.Speaker : null;
        return here != null && next != null && (here.Key, here.Name) != (next.Key, next.Name) ? NewSpeakerGap : SameSpeakerGap;
    }

    /// <summary>Stop the voice at once (Skip, Continue, the desk put away). The text stays where it is.</summary>
    public void Silence() => _speech?.Stop();

    /// <summary>The show's page has gone (review, run 241): Autorun stops and the voice stays quiet until a button on
    /// this reel is pressed again.</summary>
    public void Leave() { _left = true; StopAutorun(); Silence(); }
    /// <summary>The reel was left (<see cref="Leave"/>) and hasn't been touched since.</summary>
    public bool Left => _left;

    private static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));
    private static readonly IBrush Plain = B("#E6EDF3"), Good = B("#3FB950"), None = B("#00000000"), KeyFill = B("#33F0A33A");

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Current), nameof(Kicker), nameof(Title), nameof(Rows), nameof(HasLine), nameof(Speaker),
        nameof(SpeakerBrush), nameof(Text), nameof(BubbleLeft), nameof(Progress), nameof(CanNext), nameof(Note), nameof(HasNote), nameof(RowSize), nameof(LabelSize))]
    private int _index;

    public DeskBeat Current => Beats[Index];
    public string Kicker => Current.Kicker;
    public string Title => Current.Title;
    public string Note => Current.Note;
    public bool HasNote => Current.Note != "";
    public IReadOnlyList<DeskRowView> Rows => Current.Rows.Select(r => new DeskRowView(r.Label, r.Away, r.Home,
        r.Edge < 0 ? Good : Plain, r.Edge > 0 ? Good : Plain,
        r.Edge < 0 ? FontWeight.Bold : FontWeight.Normal, r.Edge > 0 ? FontWeight.Bold : FontWeight.Normal,
        r.Key ? KeyFill : None, RowSize)).ToList();
    /// <summary>Bigger type when the screen has room (a short beat); the nine-row tale of the tape keeps 22.</summary>
    public double RowSize => Current.Rows.Count <= 6 ? 28 : 22;
    public double LabelSize => RowSize - 3;
    public bool HasLine => Current.Line != null;
    public string Speaker => Current.Line?.Speaker.Name ?? "";
    public IBrush SpeakerBrush => Current.Line is { } l ? B(l.Speaker.Colour == "#E6EDF3" ? "#7C5CFF" : l.Speaker.Colour) : Accent;
    public string Text => Current.Line?.Text ?? "";
    /// <summary>The host stands on the left of the set; every analyst speaks from the right.</summary>
    public bool BubbleLeft => Current.Line?.Speaker.Key is null or "host";
    public string Progress => $"{Index + 1} of {Beats.Count} · {Kicker.ToLowerInvariant()}";
    public bool CanNext => Index < Beats.Count - 1;

    [ObservableProperty] private bool _autorunning;
    public string AutorunText => Autorunning ? "Stop" : "Autorun";
    partial void OnAutorunningChanged(bool value) => OnPropertyChanged(nameof(AutorunText));

    [RelayCommand] public void Next() { _left = false; if (CanNext) Index++; }
    [RelayCommand] public void Back() { _left = false; if (Index > 0) Index--; }
    [RelayCommand]
    public void SkipToEnd()
    {
        StopAutorun();
        Silence();
        _quiet = true;
        try { Index = Beats.Count - 1; } finally { _quiet = false; }
    }
    [RelayCommand]
    public void Autorun()
    {
        if (Autorunning) { StopAutorun(); return; }
        _left = false;
        if (!CanNext) Index = 0;
        Autorunning = true; _quietAt = DateTime.UtcNow; _timer.Start();
    }
    public void StopAutorun() { _timer.Stop(); Autorunning = false; }
}
