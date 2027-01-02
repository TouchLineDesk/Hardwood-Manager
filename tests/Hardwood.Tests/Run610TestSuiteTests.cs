using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Hardwood.Core.RealWorld;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 610 (S4, `claude/process-plan-2027-01-01.md`): what keeps the suite steady.</summary>
public class Run610TestSuiteTests
{
    private static string Here([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

    /// <summary>A class that swaps the app's settings, the text size, a board's motion or the log sink does it for every test running
    /// beside it, unless it is in the collection that runs one at a time.</summary>
    [Fact]
    public void A_test_class_that_changes_app_wide_state_is_in_the_shared_collection()
    {
        var touches = new Regex(@"AppSettings\.(Use\(|FilePath\s*=[^=])|UiScale\.Set\(|\.Motion\s*=[^=]|Logger\.Sink\s*=[^=]|PixelCourt\.ForgetError\(");
        var head = new Regex(@"(?<attrs>(?:^(?:\[|//)[^\n]*\n)*)^(?:public |internal |sealed |static |partial |abstract )*class (?<name>\w+)", RegexOptions.Multiline);
        var outside = new List<string>(); int inside = 0;
        // A partial class has its attribute on one of its files.
        var files = Directory.EnumerateFiles(Here(), "*.cs", SearchOption.AllDirectories).Where(f => !Regex.IsMatch(f, @"[\\/](obj|bin)[\\/]")).Select(File.ReadAllText).ToList();
        var listed = files.SelectMany(s => head.Matches(s)).Where(m => m.Groups["attrs"].Value.Contains("[Collection(")).Select(m => m.Groups["name"].Value).ToHashSet();
        foreach (string s in files)
        {
            var classes = head.Matches(s);
            for (int i = 0; i < classes.Count; i++)
            {
                string body = s[classes[i].Index..(i + 1 < classes.Count ? classes[i + 1].Index : s.Length)], name = classes[i].Groups["name"].Value;
                if (name is nameof(Run610TestSuiteTests) or nameof(TestAppBuilder) || !touches.IsMatch(body)) continue;
                if (listed.Contains(name)) inside++; else outside.Add(name);
            }
        }
        Assert.True(inside > 300, $"only {inside} classes found: has the pattern gone out of date?");
        Assert.True(outside.Count == 0, "add [Collection(SharedUiState.Name)] to " + string.Join(", ", outside));
    }

    /// <summary>The short way for plain names gives the key the whole rule gives.</summary>
    [Fact]
    public void A_plain_names_key_is_the_whole_rules_key()
    {
        var names = new List<string>
        {
            "", " ", "-", "jr", "Jr.", "J.R. Smith", "P.J. Washington Jr.", "Shai Gilgeous-Alexander", "De'Aaron Fox", "O'Neal  III", "Ii Iv", "Robert Williams III",
            "--Karl--Anthony -- Towns ", "Larry Nance Jr", "Jr Jr Jr", "X2 Y3_z", "tab\there", "Sr. Ivory", "A-Jr-B", new string('a', 300) + " II", "Nikola Jokić", "Dāvis Bertāns",
        };
        var world = RealWorldData.NewWorld(610, 2026);
        names.AddRange(world.League.Teams.Concat(world.World.Clubs).SelectMany(t => t.Roster).Select(p => p.Name));
        names.AddRange(world.World.College!.Programs.Select(t => t.FullName));
        Assert.True(names.Count > 2000);
        foreach (string n in names) Assert.Equal(RealNames.FullKey(n), RealNames.Key(n));
    }
}
