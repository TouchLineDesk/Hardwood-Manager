using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Desktop.Audio;

namespace Hardwood.Desktop.ViewModels;

/// <summary>A row of the studio's numbers, ready to draw: the away and home sides either side of the label, a table's row
/// (place, name, value), or a line of its own across the whole width.</summary>
public sealed record DeskRowView(string Label, string Away, string Home, IBrush AwayBrush, IBrush HomeBrush, FontWeight AwayWeight, FontWeight HomeWeight, IBrush Fill, bool Table)
{
    public bool Whole => Label == "" && Home == "";
    public bool Sides => !Table && !Whole;
    public bool Listed => Table && !Whole;
    public bool HasLabel => Label != "";
}

/// <summary>Run 359: a segment of the run-down. Pressing it jumps to its first line.</summary>
public sealed record RunDownRow(string Mark, string Kicker, string Title, IBrush Dot, IBrush DotInk, IBrush KickerInk, IBrush Fill, IRelayCommand Pick);
public sealed record DeskPerson(string Name, string Role, string Bio, IBrush Colour);
public enum StudioCamera { Auto, Wide, Close, Graphic }
public sealed record CameraChip(string Label, IBrush Bg, IBrush Fg, IBrush Edge, IRelayCommand Pick);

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

    /// <summary>Run 359: a show as it airs, on its own set.</summary>
    public DeskReelViewModel(StudioProgram program, Team away, Team home, string plate, IStudioSpeech? speech = null) : this(program.Beats, away, home, plate, program.Look.Accent, speech, program) { }

    public DeskReelViewModel(IReadOnlyList<DeskBeat> beats, Team away, Team home, string plate, string accent = "#7C5CFF", IStudioSpeech? speech = null, StudioProgram? program = null)
    {
        Beats = beats.Count > 0 ? beats : new[] { new DeskBeat("HSN", plate, Array.Empty<DeskRow>(), null) };
        Program = program ?? new StudioProgram(StudioLook.For(BoxScoreViewModel.HouseLook.Package, null, false, home), plate.ToUpperInvariant(), StudioShow.Network, "",
            Beats.Where(b => b.Line != null).Select(b => b.Line!.Speaker).DistinctBy(a => (a.Key, a.Name)).ToList(), Beats, StudioShow.Network, Array.Empty<string>());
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
        foreach (var t in new[] { away, home }) if (t.Abbreviation != "" && t.Name != "") lex.Add(t.Abbreviation, ClubNames.Call(t, t == home ? away : home));   // K97 (run 546): not "Nets" for both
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
    /// <summary>Run 513: the reel left behind the final board is shown: its current line is spoken now.</summary>
    public void Resume() { _left = false; SpeakCurrent(); }
    /// <summary>The reel was left (<see cref="Leave"/>) and hasn't been touched since.</summary>
    public bool Left => _left;

    private static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));
    private static readonly IBrush Plain = B("#E6EDF3"), Good = B("#7FDCA0"), Bad = B("#F3A0A0"), None = B("#00000000"), KeyFill = B("#33F0A33A");

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Current), nameof(Kicker), nameof(Title), nameof(Rows), nameof(HasRows), nameof(HasSides), nameof(HasLine), nameof(Speaker), nameof(SpeakerRole),
        nameof(SpeakerAt), nameof(Text), nameof(Progress), nameof(CanNext), nameof(CanBack), nameof(Note), nameof(HasNote), nameof(RunDown), nameof(OnScreen), nameof(Shot), nameof(ShotLabel))]
    private int _index;

    /// <summary>Run 359: the set, the cast, the ticker and the series box.</summary>
    public StudioProgram Program { get; }
    public StudioLook Look => Program.Look;
    public DeskBeat Current => Beats[Index];
    public string Kicker => Current.Kicker;
    public string Title => Current.Title;
    public string Note => Current.Note;
    public bool HasNote => Current.Note != "";
    /// <summary>The clubs' names are the table's heading, so the old big screen's name row is left out.</summary>
    public IReadOnlyList<DeskRowView> Rows => Current.Rows.Where(r => r.Label != "" || r.Away != Away.FullName || r.Home != Home.FullName).Select(r => new DeskRowView(r.Label, r.Away, r.Home,
        !Current.List && r.Edge < 0 ? Good : Plain, r.Edge > 0 ? Good : Current.List && r.Edge < 0 ? Bad : Plain,
        !Current.List && r.Edge < 0 || Current.List && r.Key ? FontWeight.Bold : FontWeight.Normal, r.Edge > 0 ? FontWeight.Bold : FontWeight.Normal,
        r.Key ? KeyFill : None, Current.List)).ToList();
    public bool HasRows => Current.Rows.Count > 0;
    /// <summary>The numbers are the two sides', so the graphic heads them with the clubs' names.</summary>
    public bool HasSides => !Current.List && Current.Rows.Any(r => r.Label != "" || r.Home != "");
    public bool HasLine => Current.Line != null;
    public string Speaker => Current.Line?.Speaker.Name ?? Program.ShowName;
    public string SpeakerRole => Current.Line?.Speaker.Role ?? Program.Look.Package.Name;
    public int SpeakerAt => Current.Line is { } l ? Program.Cast.ToList().FindIndex(a => a.Key == l.Speaker.Key && a.Name == l.Speaker.Name) : -1;
    public string Text => Current.Line?.Text ?? "";

    // ---------------------------------------------------------------- the page round the picture
    public string ShowName => Program.ShowName;
    public string OnScreen => $"{Kicker} · ON SCREEN";
    public IBrush PanelEdge => B(Look.Frame);
    public string Length => $"{Segments.Count} segments · about {Program.Minutes} min";
    public bool HasSeries => Program.SeriesTitle != "";
    public bool Snowing => Look is { Stage: StudioStage.Holiday, Motif: "snow" };
    public IReadOnlyList<DeskPerson> People => Program.Cast.Select(a => new DeskPerson(a.Name, a.Role, a.Bio, B(a.Colour))).ToList();
    /// <summary>The city, or the whole name when both clubs share one (Belgrade, Istanbul, Los Angeles).</summary>
    public static string Head(Team t, Team other) => t.City.Length == 0 || t.City == other.City ? t.FullName : t.City;
    public string AwayHead => Head(Away, Home).ToUpperInvariant();
    public string HomeHead => Head(Home, Away).ToUpperInvariant();

    private List<(int From, int To)>? _segments;
    /// <summary>The run-down's segments: the beats in a row with the same kicker.</summary>
    public IReadOnlyList<(int From, int To)> Segments
    {
        get
        {
            if (_segments != null) return _segments;
            _segments = new();
            for (int i = 0; i < Beats.Count; i++)
                if (i > 0 && Beats[i].Kicker == Beats[i - 1].Kicker) _segments[^1] = (_segments[^1].From, i); else _segments.Add((i, i));
            return _segments;
        }
    }
    private static readonly IBrush Dim = B("#9AA3B2"), DotBg = B("#262C38"), DoneBg = B("#1E3A2A"), DoneInk = B("#7FDCA0"), DarkInk = B("#0F1218"), Here = B("#1D222C");
    public IReadOnlyList<RunDownRow> RunDown => Segments.Select((s, i) =>
    {
        bool now = Index >= s.From && Index <= s.To, done = Index > s.To;
        return new RunDownRow((i + 1).ToString(), Beats[s.From].Kicker, Beats[s.From].Title, done ? DoneBg : now ? Accent : DotBg, done ? DoneInk : now ? DarkInk : Dim, now ? Accent : Dim, now ? Here : None,
            new RelayCommand(() => { _left = false; Index = s.From; }));
    }).ToList();

    // ---------------------------------------------------------------- the camera
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Shot), nameof(ShotLabel), nameof(Cameras))] private StudioCamera _camera;
    /// <summary>The shot on air. The director opens a segment wide, or on its numbers full screen when there are three or more that
    /// haven't been up yet; each line after that is a close-up of the speaker.</summary>
    public StudioCamera Shot
    {
        get
        {
            if (Camera != StudioCamera.Auto) return Camera == StudioCamera.Close && SpeakerAt < 0 ? StudioCamera.Wide : Camera;
            if (Index == 0) return StudioCamera.Wide;
            if (Beats[Index - 1].Kicker == Current.Kicker) return SpeakerAt < 0 ? StudioCamera.Graphic : StudioCamera.Close;
            return Current.Rows.Count >= 3 && !ReferenceEquals(Current.Rows, Beats[0].Rows) ? StudioCamera.Graphic : StudioCamera.Wide;
        }
    }
    public string ShotLabel => (Camera == StudioCamera.Auto ? "Director: " : "") + (Shot switch { StudioCamera.Close => $"close-up on {Speaker}", StudioCamera.Graphic => "full-screen graphic", _ => "wide shot of the desk" });
    public IReadOnlyList<CameraChip> Cameras => new[] { (StudioCamera.Auto, "Auto"), (StudioCamera.Wide, "Wide"), (StudioCamera.Close, "Close-up"), (StudioCamera.Graphic, "Graphic") }
        .Select(c => new CameraChip(c.Item2, Camera == c.Item1 ? DotBg : None, Camera == c.Item1 ? Plain : Dim, B(Camera == c.Item1 ? "#6B7383" : "#2C3340"), new RelayCommand(() => Camera = c.Item1))).ToList();

    public string Progress => $"Line {Index + 1} of {Beats.Count}";
    public bool CanBack => Index > 0;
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
