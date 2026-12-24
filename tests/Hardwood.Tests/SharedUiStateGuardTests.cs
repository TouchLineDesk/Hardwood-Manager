using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// Run 538: test classes run in parallel, and one that swaps the app's settings outside <see cref="SharedUiState"/> changes them under
/// whichever test is running beside it (four did: the eleven-minute portrait test lost its redraw to one of them on CI).
/// </summary>
public class SharedUiStateGuardTests
{
    private static string Here([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

    [Fact]
    public void Every_test_class_that_swaps_the_apps_settings_is_in_the_shared_collection()
    {
        var files = Directory.GetFiles(Here(), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && Path.GetFileName(f) != "SharedUiStateGuardTests.cs").ToList();
        var swaps = files.Select(f => (File: f, Text: File.ReadAllText(f))).Where(x => Regex.IsMatch(x.Text, @"AppSettings\.(Use\(|FilePath\s*=[^=])")).ToList();
        Assert.True(swaps.Count > 50, $"only {swaps.Count} found: the search is broken");
        var loose = swaps.Where(x => Regex.IsMatch(x.Text, @"\[(Fact|Theory|AvaloniaFact|AvaloniaTheory|Avalonia\.Headless\.XUnit\.)") && !x.Text.Contains("[Collection(SharedUiState.Name)]"))
            .Select(x => Path.GetRelativePath(Here(), x.File)).ToList();
        Assert.True(loose.Count == 0, "Add [Collection(SharedUiState.Name)] to: " + string.Join(", ", loose));
    }
}
