using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Hardwood.Core.Model;
using Hardwood.Desktop.Graphics;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 369: a pack card's tag ("✓ IN USE").</summary>
public sealed record PackTag(string Text, IBrush Bg, IBrush Fg)
{
    public static readonly PackTag InUse = new("✓ IN USE", Drawn.GreenBg, Drawn.Green), Default = new("DEFAULT", Drawn.Track, Drawn.Grey), Missing = new("NOT INSTALLED", Drawn.AmberBg, Drawn.Amber);
}

/// <summary>Run 369: how much of something a pack covers.</summary>
public sealed record PackBar(string Label, int Have, int Of)
{
    public string Value => $"{Have} of {Of}";
    public double Fill => Of == 0 ? 0 : 100.0 * Have / Of;
    public IBrush Bar => Fill >= 90 ? Drawn.GreenBar : Drawn.AmberBar;
}

/// <summary>Run 369 (`danny-start-settings-mockup-dec5`): a card per pack, with what it covers.</summary>
public sealed partial class GraphicsSettingsViewModel
{
    [ObservableProperty] private PackTag _logoTag = PackTag.Default;
    [ObservableProperty] private PackTag _faceTag = PackTag.Default;
    [ObservableProperty] private PackTag _nameTag = PackTag.Default;
    [ObservableProperty] private IReadOnlyList<PackBar> _logoBars = Array.Empty<PackBar>();
    [ObservableProperty] private IReadOnlyList<PackBar> _faceBars = Array.Empty<PackBar>();
    [ObservableProperty] private string _faceNote = "";
    public PackTag VoiceTag => Directory.Exists(Audio.StudioSpeech.PackFolder) ? PackTag.InUse : PackTag.Missing;
    public string VoiceText => Directory.Exists(Audio.StudioSpeech.PackFolder) ? "Speaks the studio shows. Its switch is under Sound." : "Optional: speaks the studio shows.";

    private void LogosDrawn(List<(string league, List<Team> teams)> leagues)
    {
        bool any = LogoPackService.Pack.FileCount > 0 || !GraphicsPackService.Pack.IsEmpty;
        LogoTag = any ? PackTag.InUse : PackTag.Default;
        PackBar? Bar(string label, IEnumerable<Team> teams) => teams.DistinctBy(t => t.Id).ToList() is { Count: > 0 } l ? new PackBar(label, LogoPackService.Matched(l), l.Count) : null;
        string top = Hardwood.Core.Names.Brand.Top;
        LogoBars = !any ? Array.Empty<PackBar>() : new[]
        {
            Bar($"{top} clubs", leagues.Where(l => l.league == top).SelectMany(l => l.teams)),
            Bar("College", leagues.Where(l => l.league == StartViewModel.CollegeChoice).SelectMany(l => l.teams)),
            Bar("Other clubs", leagues.Where(l => l.league != top && l.league != StartViewModel.CollegeChoice).SelectMany(l => l.teams)),
        }.OfType<PackBar>().ToList();
    }

    private void FacesDrawn()
    {
        FaceTag = Hardwood.Core.Portraits.FaceLibrary.LooksLikePack(FaceFolder) ? PackTag.InUse : PackTag.Missing;
        var pack = GraphicsPackService.Pack;
        var players = pack.ProPhotos.Count == 0 ? new() : _leagues().Where(l => l.league == Hardwood.Core.Names.Brand.Top).SelectMany(l => l.teams).SelectMany(t => t.Roster).ToList();
        FaceBars = players.Count == 0 ? Array.Empty<PackBar>() : new[] { new PackBar("NBA photos", players.Count(p => pack.PhotoFor(p) != null), players.Count) };
    }
}
