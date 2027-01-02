using System.Xml.Linq;
using Xunit;

namespace Hardwood.Tests;

/// <summary>S3 (run 608): the compiler checks the screens' bindings, and a warning in the game's own code stops the build. Both are
/// settings that a later change could switch off, or step round, without anything turning red.</summary>
public class Run608CheckedBindingsTests
{
    private static string RepoRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, "Hardwood.sln"))) d = d.Parent;
        return d?.FullName ?? throw new DirectoryNotFoundException("the repo's root");
    }

    private static string? Setting(string file, string name) =>
        XDocument.Load(Path.Combine(RepoRoot(), file)).Descendants(name).LastOrDefault()?.Value;

    [Fact]
    public void The_build_checks_bindings_and_stops_on_a_warning()
    {
        Assert.Equal("true", Setting("src/Hardwood.Desktop/Hardwood.Desktop.csproj", "AvaloniaUseCompiledBindingsByDefault"));
        Assert.Equal("true", Setting("src/Directory.Build.props", "TreatWarningsAsErrors"));
        foreach (var project in Directory.GetFiles(Path.Combine(RepoRoot(), "src"), "*.csproj", SearchOption.AllDirectories))
        {
            var own = XDocument.Load(project).Descendants("TreatWarningsAsErrors").LastOrDefault()?.Value;
            Assert.True(own is null or "true", $"{Path.GetFileName(project)} switches TreatWarningsAsErrors off");
        }
    }

    /// <summary>A view reaches another control's view model with a cast, which the compiler checks:
    /// {Binding #Staff.((vm:StaffViewModel)DataContext).StarCommand}.</summary>
    [Fact]
    public void No_screen_steps_round_the_check()
    {
        var views = Directory.GetFiles(Path.Combine(RepoRoot(), "src", "Hardwood.Desktop"), "*.axaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")).ToList();
        Assert.True(views.Count > 60, $"only {views.Count} views found");
        var round = views.Where(f => File.ReadAllText(f) is var text
            && (text.Contains("ReflectionBinding") || System.Text.RegularExpressions.Regex.IsMatch(text, "CompileBindings\\s*=\\s*[\"']\\s*false", System.Text.RegularExpressions.RegexOptions.IgnoreCase)))
            .Select(Path.GetFileName).ToList();
        Assert.True(round.Count == 0, "bindings the compiler doesn't check in: " + string.Join(", ", round));
    }
}
