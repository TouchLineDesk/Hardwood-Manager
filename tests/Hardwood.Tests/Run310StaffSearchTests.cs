using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 310 (Danny's `danny-staff-keep-going-dec3`): the staff shortlist is saved with the career. (The page itself: `Run368TrainingSearchTests`.)</summary>
[Collection(SharedUiState.Name)]
public class Run310StaffSearchTests
{
    [Fact]
    public void The_shortlist_is_saved_with_the_career_and_a_hire_takes_him_off_it()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var path = Path.Combine(Path.GetTempPath(), $"hw-run310-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
            Assert.Empty(s.League.StaffShortlist);
            var two = s.League.FreeStaff.OrderByDescending(x => x.KeyAttribute).Take(2).ToList();
            Assert.True(s.ToggleShortlist(two[0]));
            Assert.True(s.ToggleShortlist(two[1]));
            Assert.False(s.ToggleShortlist(two[1]));   // a second press takes him off
            Assert.True(s.ToggleShortlist(two[1]));
            Assert.True(s.IsShortlisted(two[0]));

            var loaded = GameSession.Load(path);
            Assert.Equal(new[] { two[0].Id, two[1].Id }, loaded.League.StaffShortlist);
            Assert.True(loaded.IsShortlisted(loaded.League.FreeStaff.First(x => x.Id == two[0].Id)));

            // Hiring a starred man takes him off the shortlist (he's yours now). Review: pick one who's known to say yes.
            var target = loaded.League.FreeStaff.First(x => loaded.Interview(x).Willing);
            if (!loaded.IsShortlisted(target)) loaded.ToggleShortlist(target);
            Assert.Contains("has joined", loaded.HireOnTerms(target));
            Assert.False(loaded.IsShortlisted(target));
            Assert.Contains(target, loaded.HumanTeam.Staff);
        }
        finally { try { File.Delete(path); } catch { } }
    }
}
