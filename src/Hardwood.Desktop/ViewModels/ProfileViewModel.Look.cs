using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Jobs;
using Hardwood.Core.Portraits;

namespace Hardwood.Desktop.ViewModels;

/// <summary>One choice of your look: what it is, what is chosen, and the way to the next one.</summary>
public sealed record LookRow(string Label, string Value, IBrush? Swatch, IRelayCommand Back, IRelayCommand Next)
{
    public bool HasSwatch => Swatch != null;
    public string BackTip => $"{Label}: the one before"; public string NextTip => $"{Label}: the next one";
}

/// <summary>Visual run V7 (`claude/danny-pixel-match-view-dec25.md`, PV5): how you look on the sideline in the pixel match. It is kept with your coach the next time the game saves, and changes nothing but the picture.</summary>
public sealed partial class ProfileViewModel
{
    [ObservableProperty] private CoachLook? _look;
    [ObservableProperty] private List<LookRow> _lookRows = new();
    [ObservableProperty] private bool _lookChosen;
    [ObservableProperty] private string _lookClub = "#2A2E3E";
    [ObservableProperty] private string _lookTrim = "#F4F1EA";

    private void BuildLook()
    {
        var s = Session; var l = CoachLook.Of(s.Coach, s.Today);
        Look = l; LookChosen = s.Coach.Look != null; if (s.Employed) (LookClub, LookTrim) = (s.HumanTeam.PrimaryColor, s.HumanTeam.SecondaryColor);
        LookRow Row(string label, string[] names, int at, Func<int, CoachLook> set, IBrush? swatch = null)
        {
            int n = names.Length; void Go(int to) { s.Coach.Look = set((to + n) % n); BuildLook(); }
            return new LookRow(label, names[at], swatch, new RelayCommand(() => Go(at - 1)), new RelayCommand(() => Go(at + 1)));
        }
        IBrush Paint(string hex) => new SolidColorBrush(Color.Parse(hex));
        LookRows = new List<LookRow>
        {
            Row("Skin", CoachLook.SkinNames, l.Skin, i => l with { Skin = i }, Paint(PlayerLook.Skins[l.Skin])),
            Row("Hair", CoachLook.CutNames, (int)l.Cut, i => l with { Cut = (HairCut)i }),
            Row("Hair colour", CoachLook.HairNames, l.Hair, i => l with { Hair = i }, Paint(PlayerLook.Hairs[l.Hair])),
            Row("Gray", CoachLook.Grays, l.Gray, i => l with { Gray = i }),
            Row("Beard", CoachLook.BeardNames, (int)l.Beard, i => l with { Beard = (BeardCut)i }),
            Row("Glasses", new[] { "No", "Yes" }, l.Glasses ? 1 : 0, i => l with { Glasses = i == 1 }),
            Row("Build", CoachLook.Builds, l.Build, i => l with { Build = i }),
            Row("Clothes", CoachLook.Wears, (int)l.Wear, i => l with { Wear = (CoachWear)i }),
            Row(l.Wear == CoachWear.ShirtAndTie ? "Tie" : "Colour", CoachLook.Colours.Select(c => c.Name).ToArray(), l.Colour, i => l with { Colour = i }, Paint(l.Colour == 0 ? LookClub : CoachLook.Colours[l.Colour].Hex)),
        };
    }
    /// <summary>Back to the look the game gives him.</summary>
    [RelayCommand] private void ForgetLook() { Session.Coach.Look = null; BuildLook(); }
}
