using System.Runtime.CompilerServices;

namespace Hardwood.Tests;

/// <summary>Run 256's review: the test run's caught-error log goes to a temp file, never the developer's
/// Documents/Hardwood Manager/hardwood.log (the sound tests make the audio device fail on purpose).</summary>
internal static class TestLogSetup
{
    [ModuleInitializer]
    internal static void Init()
    {
        Hardwood.Core.Diagnostics.Log.FilePath = Path.Combine(Path.GetTempPath(), $"hw-tests-{Environment.ProcessId}", "hardwood.log");
        Hardwood.Desktop.Portraits.PortraitService.Off = true;   // visual run V4: the cards need no face pack now, and every test that opens a career would draw a league of them
    }
}
