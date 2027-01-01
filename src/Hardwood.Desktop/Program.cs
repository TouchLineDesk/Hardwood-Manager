using Avalonia;

namespace Hardwood.Desktop;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        CrashReport.Install();
        return SelfCheck.FolderFrom(args) is { } folder ? SelfCheck.Run(folder) : BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
