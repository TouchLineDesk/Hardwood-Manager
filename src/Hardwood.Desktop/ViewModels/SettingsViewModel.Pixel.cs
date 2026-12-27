namespace Hardwood.Desktop.ViewModels;

/// <summary>Visual run V1: the picture a live match opens with: the discs, or the pixel people (a preview).</summary>
public sealed partial class SettingsViewModel
{
    public bool MatchPixels
    {
        get => AppSettings.Current.PixelMatch;
        set { if (AppSettings.Current.PixelMatch == value) return; AppSettings.Current.PixelMatch = value; AppSettings.Current.Save(); OnPropertyChanged(); OnPropertyChanged(nameof(MatchDiscs)); }
    }
    public bool MatchDiscs { get => !MatchPixels; set => MatchPixels = !value; }
}
