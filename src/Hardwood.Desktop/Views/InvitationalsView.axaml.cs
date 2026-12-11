using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

public partial class InvitationalsView : UserControl
{
    public InvitationalsView() => InitializeComponent();

    private InvitationalsViewModel? Vm => DataContext as InvitationalsViewModel;

    /// <summary>I3: a typed hex code is applied when the box loses focus or Enter is pressed.</summary>
    private void MainHexDone(object? sender, RoutedEventArgs e) { if (sender is TextBox t && t.Text is { } s && Vm is { } vm && s != vm.MainHex) vm.SetHex(true, s); }
    private void TrimHexDone(object? sender, RoutedEventArgs e) { if (sender is TextBox t && t.Text is { } s && Vm is { } vm && s != vm.TrimHex) vm.SetHex(false, s); }
    private void MainHexKey(object? sender, KeyEventArgs e) { if (e.Key == Key.Enter) MainHexDone(sender, e); }
    private void TrimHexKey(object? sender, KeyEventArgs e) { if (e.Key == Key.Enter) TrimHexDone(sender, e); }

    /// <summary>I3: "Upload logo…": a PNG, JPG or WebP (SVG is turned away with the reason), copied into the careers folder.</summary>
    private async void UploadLogo(object? sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm || TopLevel.GetTopLevel(this)?.StorageProvider is not { } sp) return;
        var picked = await sp.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Choose your event's logo",
            FileTypeFilter = new[] { new FilePickerFileType("Images") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.webp", "*.svg" } }, FilePickerFileTypes.All },
        });
        if (picked.Count > 0 && picked[0].TryGetLocalPath() is { } path) vm.BuilderNote = vm.UseLogo(path) ?? "";
    }
}
