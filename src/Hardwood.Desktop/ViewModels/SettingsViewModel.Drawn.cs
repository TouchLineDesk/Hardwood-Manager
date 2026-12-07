using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Persistence;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 369: a section in the Settings page's list.</summary>
public sealed record SettingsSection(string Label, string Sub, bool On, IRelayCommand Go)
{
    public IBrush Bg => On ? Drawn.Row : Brushes.Transparent;
    public IBrush Fg => On ? Drawn.SoftGold : Drawn.Grey;
}

/// <summary>Run 369: a text size. Greyed while the window is too narrow for it.</summary>
public sealed record SizeChoice(int Percent, bool On, bool Enabled, string Why, IRelayCommand Go)
{
    public string Label => $"{Percent}%";
    public IBrush Bg => On ? Drawn.GoldBg : Drawn.Row;
    public IBrush Fg => On ? Drawn.Gold : Drawn.Grey;
    public IBrush Edge => On ? Drawn.Gold : Drawn.PillLine;
}

/// <summary>Run 369 (`danny-start-settings-mockup-dec5`): Settings as drawn: five sections, one on screen at a time.</summary>
public sealed partial class SettingsViewModel
{
    public const int DisplaySection = 0, AssistantSection = 1, SoundSection = 2, SavingSection = 3, PacksSection = 4;
    [ObservableProperty] private int _section;
    [ObservableProperty] private IReadOnlyList<SettingsSection> _sections = Array.Empty<SettingsSection>();
    public bool IsDisplay => Section == DisplaySection;
    public bool IsAssistant => Section == AssistantSection;
    public bool IsSound => Section == SoundSection;
    public bool IsSaving => Section == SavingSection;
    public bool IsPacks => Section == PacksSection;
    /// <summary>The packs while their section is open (they need the world's clubs, so not before).</summary>
    public GraphicsSettingsViewModel? OpenPacks => IsPacks ? Graphics : null;

    partial void OnSectionChanged(int value) { SectionsDrawn(); RefreshDrawn(); }
    private void SectionsDrawn()
    {
        Sections = new[] { ("Display", "Text size"), ("Your assistant", "Panel and tips"), ("Sound", "Crowd, band, voices"), ("Saving", "Save now, backups"), ("Graphics and packs", "Logos, faces, names") }
            .Select((x, i) => new SettingsSection(x.Item1, x.Item2, Section == i, new RelayCommand(() => Section = i))).ToList();
        foreach (var p in new[] { nameof(IsDisplay), nameof(IsAssistant), nameof(IsSound), nameof(IsSaving), nameof(IsPacks), nameof(OpenPacks) }) OnPropertyChanged(p);
    }

    /// <summary>On the start screen the page has its own way back.</summary>
    public bool HasBack => _back != null;
    [RelayCommand] private void Back() => _back?.Invoke();

    private void RefreshDrawn() { SizesDrawn(); LevelsDrawn(); SoundDrawn(); SavingDrawn(); }

    // ---- Display
    [ObservableProperty] private IReadOnlyList<SizeChoice> _sizes = Array.Empty<SizeChoice>();
    private double _windowWidth = 1480;
    /// <summary>The window's width (the view sets it): 150% and 175% need a wide one.</summary>
    public double WindowWidth { get => _windowWidth; set { if (Math.Abs(_windowWidth - value) < 1) return; _windowWidth = value; SizesDrawn(); } }
    public string SizeText => $"{Math.Round(UiScale.Current * 100):0}%" + (UiScale.Fit(UiScale.Current, WindowWidth) < UiScale.Current - 0.005 ? $" · shown at {Math.Floor(UiScale.Fit(UiScale.Current, WindowWidth) * 100):0}% in this window" : "");
    private void SizesDrawn()
    {
        int now = (int)Math.Round(UiScale.Current * 100);
        Sizes = UiScale.Percents.Select(p => new SizeChoice(p, p == now, p == now || WindowWidth >= UiScale.NeedsWidth(p / 100.0),
            $"Greyed out: {p}% needs a window at least {UiScale.NeedsWidth(p / 100.0):0} pixels wide. Make the window bigger first", new RelayCommand(() => SetSize(p)))).ToList();
        OnPropertyChanged(nameof(SizeText));
    }
    public void SetSize(int percent) { UiScale.Set(percent / 100.0); SizesDrawn(); }

    // ---- Your assistant
    [ObservableProperty] private IReadOnlyList<CoachOption> _levels = Array.Empty<CoachOption>();
    public bool AssistantOn { get => Guide.On; set { if (Guide.On == value) return; Guide.On = value; OnPropertyChanged(); LevelsDrawn(); } }
    public double LevelsOpacity => Guide.On ? 1 : 0.4;
    public string AssistantNote => Guide.On ? "" : "The assistant is hidden. “How much it explains” is greyed out until you show it again.";
    public string HiddenTips => AppSettings.Current.GuideProgress.Dismissed.Count.ToString();
    private static readonly string[] LevelTexts =
    {
        "Starts with the basics, moves on to strategy as you play.", "What each page is for and what to do next, every time.",
        "Short pointers; assumes you know the game.", "Advice about your team and opponents, nothing else.",
    };
    private void LevelsDrawn()
    {
        Levels = GuideViewModel.Levels.Select((l, i) => new CoachOption(l, LevelTexts[i], Guide.Level == l, new RelayCommand(() => { Guide.Level = l; LevelsDrawn(); }))).ToList();
        foreach (var p in new[] { nameof(AssistantOn), nameof(LevelsOpacity), nameof(AssistantNote), nameof(HiddenTips) }) OnPropertyChanged(p);
    }
    [RelayCommand] private void ShowTips() { Guide.ResetDismissedCommand.Execute(null); OnPropertyChanged(nameof(HiddenTips)); }

    // ---- Sound
    [RelayCommand] private void Quieter() => SoundVolume = Math.Max(0, SoundVolume - 10);
    [RelayCommand] private void Louder() => SoundVolume = Math.Min(100, SoundVolume + 10);
    [RelayCommand] private void VoiceQuieter() => StudioVoiceVolume = Math.Max(0, StudioVoiceVolume - 10);
    [RelayCommand] private void VoiceLouder() => StudioVoiceVolume = Math.Min(100, StudioVoiceVolume + 10);
    public double SoundOpacity => SoundOn ? 1 : 0.4;
    public string SongsTag => SoundOn ? "ON · WITH THE CROWD" : "OFF · WITH THE CROWD";
    public IBrush SongsTagBg => SoundOn ? Drawn.GreenBg : Drawn.Track;
    public IBrush SongsTagFg => SoundOn ? Drawn.Green : Drawn.Grey;
    public string SongsNote => SoundOn ? "Your own recording wins: put “Duke.ogg” (the school's name; .ogg, .wav or .mp3) in the fight-songs folder." : "Fight songs play with the crowd. Turn the crowd on first.";
    public bool VoicesInstalled => Audio.StudioSpeech.StatusIfReady != null && Audio.StudioSpeech.Installed;
    public double VoicesOpacity => VoicesInstalled ? 1 : 0.45;
    public bool VoicesMissing => !VoicesInstalled;
    public const string VoiceSteps = "Download HardwoodManager-VoicePack-v1-win-x64.zip from the voicepack-v1 release and unzip it into the game's folder (it adds a “voice” folder).";
    public const string VoiceWhy = "Greyed out: the voice pack isn't installed";
    private void SoundDrawn()
    {
        _ = VoicePackStatus;   // starts the check
        foreach (var p in new[] { nameof(SoundOpacity), nameof(SongsTag), nameof(SongsTagBg), nameof(SongsTagFg), nameof(SongsNote), nameof(VoicesInstalled), nameof(VoicesOpacity), nameof(VoicesMissing) }) OnPropertyChanged(p);
    }

    // ---- Saving
    public string SaveFileName => Shell.Session?.Save is { } f ? Path.GetFileName(f.Path) : "No career open";
    public string SaveFolder => Shell.Session?.Save is { } f ? Path.GetDirectoryName(Path.GetFullPath(f.Path))! : StartViewModel.CareersFolder;
    public string SavedAgo => Shell.Session is { Save: not null } s && s.LastSavedAt != default ? $"Last saved {StartViewModel.Ago(s.LastSavedAt, DateTime.Now).ToLowerInvariant()}" : "";
    public string SaveWhy => Shell.Session?.Save == null ? "Greyed out: no career is open" : "Greyed out: the day is still being played";
    [ObservableProperty] private IReadOnlyList<DrawnFact> _backups = Array.Empty<DrawnFact>();
    public string NoBackups => Backups.Count > 0 ? "" : Shell.Session?.Save == null ? "Load a career to see its backups." : "None yet: the first one is kept the next time the game saves on a later day.";
    private void SavingDrawn()
    {
        Backups = IsSaving && Shell.Session?.Save is { } f ? SaveBackups.Offers(f.Path).Select(o => new DrawnFact(Path.GetFileName(o.Path), o.Day.ToString("MMM d, yyyy"), Drawn.Muted)).ToList() : Array.Empty<DrawnFact>();
        foreach (var p in new[] { nameof(SaveFileName), nameof(SaveFolder), nameof(SavedAgo), nameof(SaveWhy), nameof(NoBackups), nameof(CanSave) }) OnPropertyChanged(p);
    }
    [RelayCommand]
    private void OpenSaves()
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(SaveFolder) { UseShellExecute = true }); }
        catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("Settings.OpenSaves", e); }
    }
}
