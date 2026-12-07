using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

public partial class StartView : UserControl
{
    public StartView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is not StartViewModel vm) return;
            // Each step opens at its top.
            vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(StartViewModel.Step)) StepScroll.Offset = default; };
        };
    }

    private void SeedLeft(object? sender, RoutedEventArgs e) => (DataContext as StartViewModel)?.CommitSeed();
    private void SeedKey(object? sender, Avalonia.Input.KeyEventArgs e) { if (e.Key == Avalonia.Input.Key.Enter) (DataContext as StartViewModel)?.CommitSeed(); }

    /// <summary>"Load from a file…": pick a save anywhere on the PC.</summary>
    private async void BrowseSave(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not StartViewModel vm || TopLevel.GetTopLevel(this)?.StorageProvider is not { } sp) return;
        var start = Directory.Exists(StartViewModel.CareersFolder) ? await sp.TryGetFolderFromPathAsync(StartViewModel.CareersFolder) : null;
        var picked = await sp.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Choose a career", SuggestedStartLocation = start,
            FileTypeFilter = new[] { new FilePickerFileType("Hardwood Manager careers") { Patterns = new[] { "*.hwsave" } }, FilePickerFileTypes.All },
        });
        if (picked.Count > 0 && picked[0].TryGetLocalPath() is { } path) vm.LoadPath = path;
    }
}
