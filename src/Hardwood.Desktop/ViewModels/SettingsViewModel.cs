using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>In-game Settings page: the assistant, face and logo packs.</summary>
public sealed partial class SettingsViewModel : PageViewModel
{
    public override string Title => "Settings";
    private readonly Func<IEnumerable<(string league, IEnumerable<Core.Model.Team> teams)>>? _clubs;
    private readonly Action? _back;
    private GraphicsSettingsViewModel? _graphics;
    /// <summary>The packs. Built when its section is first opened: on the start screen it needs a world's clubs to match against.</summary>
    public GraphicsSettingsViewModel Graphics => _graphics ??= _clubs != null ? new GraphicsSettingsViewModel(_clubs)
        : new GraphicsSettingsViewModel(() => Leagues(Shell), () => Shell.RequestPortraits(), () => Shell.Session, () => Shell.AfterTick());
    /// <summary>The assistant's switch and level (decisions #115-118).</summary>
    public GuideViewModel Guide => Shell.Guide;

    /// <param name="clubs">On the start screen: the clubs a new career would have (in a career, the career's own).</param>
    /// <param name="back">On the start screen: back to it.</param>
    public SettingsViewModel(MainViewModel shell, Func<IEnumerable<(string league, IEnumerable<Core.Model.Team> teams)>>? clubs = null, Action? back = null) : base(shell)
    {
        _clubs = clubs; _back = back;
        SectionsDrawn(); RefreshDrawn();
    }

    /// <summary>Save now (D74 B, #635): the game also saves every 7 days, at phase changes and on quit.</summary>
    public bool CanSave => Shell.Session?.Save != null && !Shell.IsBusy;
    public string SaveNote
    {
        get
        {
            var s = Shell.Session;
            if (s?.Save == null) return "This career has no save file.";
            if (s.LastSaved == default) return "Not saved yet.";
            return $"Last saved on {s.LastSaved:MMM d, yyyy} in the game ({s.LastSavedAt:h:mm:ss tt} on your clock). The game saves every {GameSession.SaveEveryDays} days, whenever the season moves on, after your decisions, and when you go to the main menu or close the window; a crash loses at most the days since the last save.";
        }
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void SaveCareer()
    {
        if (!CanSave) return;
        Shell.Session!.SaveNow();
        OnPropertyChanged(nameof(SaveNote));
        Shell.RefreshHeader();
        RefreshDrawn();
    }

    /// <summary>M6 (run 153): the master switch and volume for the live game's crowd (the live view's speaker button
    /// changes the same settings).</summary>
    public bool SoundOn
    {
        get => AppSettings.Current.SoundOn;
        set { if (AppSettings.Current.SoundOn == value) return; AppSettings.Current.SoundOn = value; AppSettings.Current.Save(); OnPropertyChanged(); SoundDrawn(); }
    }
    public double SoundVolume
    {
        get => Math.Round(AppSettings.Current.SoundVolume * 100);
        set
        {
            double v = Math.Clamp(value / 100.0, 0, 1);
            if (Math.Abs(AppSettings.Current.SoundVolume - v) < 0.001) return;
            AppSettings.Current.SoundVolume = v; AppSettings.Current.Save();
            OnPropertyChanged(); OnPropertyChanged(nameof(SoundVolumeText));
        }
    }
    public string SoundVolumeText => $"{SoundVolume:0}%";

    /// <summary>Run 241 (V2 of the voice plan): the studio shows' voices, when the optional voice pack is installed.</summary>
    public bool StudioVoices
    {
        get => AppSettings.Current.StudioVoices;
        set { if (AppSettings.Current.StudioVoices == value) return; AppSettings.Current.StudioVoices = value; AppSettings.Current.Save(); OnPropertyChanged(); }
    }
    public double StudioVoiceVolume
    {
        get => Math.Round(AppSettings.Current.StudioVoiceVolume * 100);
        set
        {
            double v = Math.Clamp(value / 100.0, 0, 1);
            if (Math.Abs(AppSettings.Current.StudioVoiceVolume - v) < 0.001) return;
            AppSettings.Current.StudioVoiceVolume = v; AppSettings.Current.Save();
            OnPropertyChanged(); OnPropertyChanged(nameof(StudioVoiceVolumeText));
        }
    }
    public string StudioVoiceVolumeText => $"{StudioVoiceVolume:0}%";
    /// <summary>The pace: 1.0× (each voice's own) or 1.15×.</summary>
    public bool StudioVoiceFast
    {
        get => AppSettings.Current.StudioVoiceFast;
        set { if (AppSettings.Current.StudioVoiceFast == value) return; AppSettings.Current.StudioVoiceFast = value; AppSettings.Current.Save(); OnPropertyChanged(); }
    }
    private string? _voicePackStatus;
    /// <summary>Whether the voice pack is installed and checked, or why not (checked in the background).</summary>
    public string VoicePackStatus
    {
        get
        {
            if (_voicePackStatus != null) return _voicePackStatus;
            if (Hardwood.Desktop.Audio.StudioSpeech.StatusIfReady is { } now) return _voicePackStatus = now;
            _ = Hardwood.Desktop.Audio.StudioSpeech.StatusAsync().ContinueWith(t =>
                Avalonia.Threading.Dispatcher.UIThread.Post(() => { _voicePackStatus = t.Result; OnPropertyChanged(nameof(VoicePackStatus)); SoundDrawn(); }));
            return "Checking the voice pack…";
        }
    }
    public const string VoicePackUrl = "https://github.com/TouchLineDesk/Hardwood-Manager/releases/tag/voicepack-v1";

    /// <summary>Fight songs A (run 161): Danny's own song files (tier 3), which play instead of the composed songs.</summary>
    public string FightSongsText
    {
        get
        {
            int n = Audio.FightSongLibrary.CustomCount();
            return $"Custom fight songs: {(n == 0 ? "none" : n.ToString())} found";
        }
    }
    public string FightSongsFolder => Audio.FightSongLibrary.CustomFolder;

    /// <summary>Run 296 (A3): Danny's own band recordings (pregame, timeout, sting, halftime, postgame), found by name.</summary>
    public string BandText => Audio.BandLibrary.CountLine();
    public string BandFolder => Audio.BandLibrary.CustomFolder;
    public string BandTip => $"{BandFolder}\nFiles named band-pregame-*, band-timeout-*, band-sting-*, band-halftime-* or band-postgame-* (.ogg, .wav or .mp3) play at that moment of a college home game, in place of the fight song. With none, the band plays as before.";

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void OpenBand()
    {
        try
        {
            Directory.CreateDirectory(BandFolder);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(BandFolder) { UseShellExecute = true });
        }
        catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("Settings.OpenBand", e); }
        OnPropertyChanged(nameof(BandText));
    }

    /// <summary>Fight songs B (run 167): the real public-domain songs the band knows so far (tier 1).</summary>
    public string RealFightSongsText
    {
        get
        {
            var real = Hardwood.Core.Presentation.RealFightSongs.All.Values.OrderBy(s => s.Program).ToList();
            return real.Count == 0 ? "" : $"Real fight songs so far ({real.Count}): " + string.Join(", ", real.Select(s => $"{s.Program}, {s.Describe()}")) + ".";
        }
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void OpenFightSongs()
    {
        try
        {
            Directory.CreateDirectory(FightSongsFolder);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(FightSongsFolder) { UseShellExecute = true });
        }
        catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("Settings.OpenFightSongs", e); }
        Audio.FightSongLibrary.Forget();
        OnPropertyChanged(nameof(FightSongsText));
    }

    /// <summary>The top league and every competition in the world, for logo matching and the team list.</summary>
    public static IEnumerable<(string league, IEnumerable<Core.Model.Team> teams)> Leagues(MainViewModel shell)
    {
        if (shell.Session is not { } s) yield break;
        yield return (Hardwood.Core.Names.Brand.Top, s.League.Teams);
        foreach (var c in s.World.Competitions.Where(c => c.Profile.Kind != Core.World.CompetitionKind.Continental))
            yield return (c.Profile.Name, c.Clubs);
        if (s.World.College is { } cw) yield return (StartViewModel.CollegeChoice, cw.Programs);
    }

    public override void Refresh()
    {
        OnPropertyChanged(nameof(SaveNote));
        OnPropertyChanged(nameof(CanSave));
        RefreshDrawn();
        if (_graphics == null) return;
        Graphics.UpdateFaceStatus();
        Graphics.UpdateLogoStatus();
        Graphics.UpdateNameStatus();
    }
}
