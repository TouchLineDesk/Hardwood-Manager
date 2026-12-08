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
            vm.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(StartViewModel.Step)) StepScroll.Offset = default;
                if (e.PropertyName == nameof(StartViewModel.PickCards)) { PickScroll.Offset = default; if (vm.PickerOpen) Later(PickSearch); }   // a pressed pill is redrawn: the keyboard stays in the dialog
                // The page behind a dialog is off, so the keyboard goes to the dialog.
                if (e.PropertyName == nameof(StartViewModel.PickerOpen) && vm.Step4) Later(vm.PickerOpen ? PickSearch : ChangeTeam);
                if (e.PropertyName == nameof(StartViewModel.LeaguesOpen) && vm.Step4) Later(vm.LeaguesOpen ? LeaguesDone : EditLeagues);
            };
        };
        KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Escape && DataContext is StartViewModel { NoDialog: false } vm) { vm.CloseDialogs(); e.Handled = true; } };
    }

    private static void Later(Control c) => Avalonia.Threading.Dispatcher.UIThread.Post(() => c.Focus());

    /// <summary>A press on the dimmed page around a dialog closes it.</summary>
    private void OnScrim(object? sender, Avalonia.Input.PointerPressedEventArgs e) { if (e.Source == sender) (DataContext as StartViewModel)?.CloseDialogs(); }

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
