using CommunityToolkit.Mvvm.Input;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Visual run V4: pixel players or real faces on the cards and the small portraits.</summary>
public sealed partial class GraphicsSettingsViewModel
{
    public bool PixelCards => AppSettings.Current.PixelCards;
    public bool FaceCards => !PixelCards;
    public string CardsNote => PixelCards ? "Drawn by the game, the same men as in the pixel match. A photo or face on this PC sets a player's skin tone; without one, a real player's is a guess."
        : !Core.Portraits.FaceLibrary.LooksLikePack(FaceFolder) ? "No face pack was found, so whoever has no face yet stays a pixel player. Choose the pack's folder below to see real faces."
        : "Faces from your face pack, and photos from your graphics folders.";

    [RelayCommand]
    private void ChooseCards(string which)
    {
        if (PixelCards == (which == "pixel")) return;
        AppSettings.Current.PixelCards = which == "pixel";
        AppSettings.Current.Save();
        OnPropertyChanged(nameof(PixelCards)); OnPropertyChanged(nameof(FaceCards)); OnPropertyChanged(nameof(CardsNote));
        UpdateFaceStatus();
        Controls.Portraits.Redraw();
        _changed?.Invoke();
    }
}
