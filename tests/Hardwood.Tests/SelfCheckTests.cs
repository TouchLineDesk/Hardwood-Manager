using Hardwood.Desktop;
using Xunit;

namespace Hardwood.Tests;

/// <summary>S1 (run 606): the switch that makes the released program check itself. The check itself runs on Windows in CI
/// (tools/ci/start-check.ps1); these hold what keeps it away from a player's own careers.</summary>
public class SelfCheckTests
{
    [Fact]
    public void A_normal_start_is_not_a_check()
    {
        Assert.Null(SelfCheck.FolderFrom(Array.Empty<string>()));
        Assert.Null(SelfCheck.FolderFrom(new[] { @"C:\Saves\oakland.hwsave" }));
        Assert.Equal("out", SelfCheck.FolderFrom(new[] { SelfCheck.Switch, "out" }));
        Assert.Equal("", SelfCheck.FolderFrom(new[] { SelfCheck.Switch }));
    }

    [Fact]
    public void Only_a_new_or_empty_folder_is_used()
    {
        var dir = Path.Combine(Path.GetTempPath(), "hw-self-check-" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.False(SelfCheck.Usable(""));
            Assert.True(SelfCheck.Usable(dir));
            Directory.CreateDirectory(dir);
            Assert.True(SelfCheck.Usable(dir));
            File.WriteAllText(Path.Combine(dir, "oakland.hwsave"), "a career");
            Assert.False(SelfCheck.Usable(dir));
        }
        finally { Directory.Delete(dir, true); }
    }
}
