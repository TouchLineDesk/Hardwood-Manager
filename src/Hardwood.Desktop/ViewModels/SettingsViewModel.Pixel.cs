using CommunityToolkit.Mvvm.Input;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Visual run V1: the picture a live match opens with: the discs, or the pixel people (a preview).</summary>
public sealed partial class SettingsViewModel
{
    public bool MatchPixels
    {
        get => AppSettings.Current.PixelMatch;
        set { if (AppSettings.Current.PixelMatch == value) return; AppSettings.Current.PixelMatch = value; AppSettings.Current.Save(); OnPropertyChanged(); OnPropertyChanged(nameof(MatchDiscs)); }
    }
    public bool MatchDiscs => !MatchPixels;
    /// <summary>The two buttons say what is chosen and send the choice; neither writes back when the other is cleared (bound both ways they switched each other for ever as the page opened).</summary>
    [RelayCommand] private void ChooseMatchView(string which) => MatchPixels = which == "pixel";
}
