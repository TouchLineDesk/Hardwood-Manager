using Avalonia.Headless.XUnit;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Engine;

/// <summary>
/// S3 part 2 (run 505; Danny, Dec 21: tiredness "shown in plain words on Squad, Rotation, Pre-game and the live panel", and
/// "resting a star is a real decision"): on the second night of a back-to-back a tired starter reads "Tired" (or "Worn out")
/// on Squad and Rotation, Pre-game's keys and rest tile name him, and the assistant flags him as a heads-up (not NEEDS YOU),
/// leaving the rest to the coach. A fresh man still reads "Fit".
/// </summary>
public class TirednessShownTests
{
    private readonly ITestOutputHelper _out;
    public TirednessShownTests(ITestOutputHelper output) => _out = output;

    /// <summary>A Boston career played to the morning of a back-to-back's second night, with its five as the rotation's
    /// starters and the first of them carrying a heavy night (0.2 after yesterday's game).</summary>
    private static (GameSession s, Player tired, Player fresh) SecondNight()
    {
        var s = GameSession.NewGame(2026, RealWorldData.NewWorld(2026).Item1.Teams.First(t => t.Abbreviation == "BOS").Id, null);
        for (int i = 0; i < 160 && !(s.NextMyGame is { } g && g.Date == s.Today && s.NextIsBackToBack); i++) s.AdvanceDay();
        Assert.True(s.NextMyGame is { } n && n.Date == s.Today && s.NextIsBackToBack, "reached a back-to-back's second night");
        var team = s.HumanTeam;
        var five = Lineups.StartingFive(team, s.Today);
        team.DepthChart = new DepthChart { Starters = five.Select(p => p.Id).ToList(), MinutesTargets = team.Roster.Where(p => p.IsAvailable(s.Today)).Take(9).ToDictionary(p => p.Id, p => five.Contains(p) ? 32.0 : 16.0) };
        foreach (var p in team.Roster) { p.Tired = 0; p.TiredTip = 0; p.TiredOn = null; }
        var tired = five[0];
        tired.Tired = 0.2; tired.TiredTip = 0; tired.TiredOn = s.Today.AddDays(-1);
        return (s, tired, five[1]);
    }

    [AvaloniaFact]
    public void A_tired_starter_is_named_on_every_page_and_the_rest_is_your_call()
    {
        var (s, tired, fresh) = SecondNight();
        double t = s.TirednessOf(tired);
        _out.WriteLine($"{s.Today}: {tired.Name} {t:0.000} {s.TiredWordOf(tired)}; {fresh.Name} {s.TiredWordOf(fresh)}");
        Assert.True(t >= GameSession.TiredShownFrom);
        Assert.Contains(s.TiredWordOf(tired), new[] { "Tired", "Worn out" });
        Assert.Equal("Fresh", s.TiredWordOf(fresh));

        // The assistant: a heads-up that names him and the back-to-back, pointing at Rotation; it rests nobody itself.
        var task = Hardwood.Core.Guide.Assistant.Tasks(s, Hardwood.Core.Guide.GuideStage.Experienced, new Hardwood.Core.Guide.GuideProgress())
            .Single(x => x.Key.StartsWith("tired-", StringComparison.Ordinal));
        _out.WriteLine($"{task.Priority} {task.Title} · {task.Detail}");
        Assert.False(task.NeedsYou);
        Assert.Contains(tired.Name, task.Title);
        Assert.Contains("tonight's game, the second night running", task.Title);
        Assert.Contains("your call", task.Detail);
        Assert.Equal("Rotation", task.Page);
        Assert.Equal(32.0, s.HumanTeam.DepthChart!.MinutesTargets[tired.Id]);

        // Squad: the status cell.
        var team = s.HumanTeam;
        var cells = SquadCells.For(s, team, tired, PlayerRow.From(tired, s), team.DepthChart, Array.Empty<int>());
        var freshCells = SquadCells.For(s, team, fresh, PlayerRow.From(fresh, s), team.DepthChart, Array.Empty<int>());
        _out.WriteLine($"Squad: {cells.Status} · {cells.StatusTip}");
        Assert.Equal(s.TiredWordOf(tired), cells.Status);
        Assert.Contains("days off", cells.StatusTip);
        Assert.Equal("Fit", freshCells.Status);

        // Rotation: the court card's tag and the minutes note.
        var vm = new MainViewModel(); vm.AttachSession(s);
        var rot = new RotationViewModel(vm); rot.Refresh();
        var row = rot.Rows.Single(r => r.Player == tired);
        _out.WriteLine($"Rotation: {row.Tag} · {row.Note}");
        Assert.EndsWith(s.TiredWordOf(tired).ToUpperInvariant(), row.Tag);
        Assert.Equal(s.TiredWordOf(tired), row.Note);
        Assert.DoesNotContain("TIRED", rot.Rows.Single(r => r.Player == fresh).Tag);

        // Pre-game: a key and the rest tile.
        var pre = new PreGameViewModel(vm); pre.Refresh();
        foreach (var k in pre.Keys) _out.WriteLine($"key {k.Icon} {k.Text}");
        var rest = pre.Tiles.First(x => x.Label == "REST");
        _out.WriteLine($"REST {rest.Value} · {rest.Sub} · {rest.Tip}");
        Assert.Contains(pre.Keys, k => k.Icon == "−" && k.Text.StartsWith("Tired legs: ", StringComparison.Ordinal) && k.Text.Contains(tired.LastName));
        Assert.Equal("Back-to-back", rest.Value);
        Assert.Contains(tired.Name, rest.Tip);
        Assert.DoesNotContain("doesn't change the odds", rest.Tip);
    }

    [AvaloniaFact]
    public void A_fresh_squad_gets_no_card_and_no_key()
    {
        var (s, tired, _) = SecondNight();
        tired.Tired = 0; tired.TiredOn = null;
        Assert.DoesNotContain(Hardwood.Core.Guide.Assistant.Tasks(s, Hardwood.Core.Guide.GuideStage.Experienced, new Hardwood.Core.Guide.GuideProgress()),
            x => x.Key.StartsWith("tired-", StringComparison.Ordinal));
        var vm = new MainViewModel(); vm.AttachSession(s);
        var pre = new PreGameViewModel(vm); pre.Refresh();
        Assert.DoesNotContain(pre.Keys, k => k.Text.StartsWith("Tired legs", StringComparison.Ordinal));
        Assert.Contains("Nobody in your rotation is tired", pre.Tiles.First(x => x.Label == "REST").Tip);
        Assert.Equal(0, s.DaysToFresh(tired, s.Today));
        // Review: read on today after he played today, the pages show what tonight left him with (not what he carried in).
        tired.Tired = 0.2; tired.TiredTip = 0; tired.TiredOn = s.Today;
        Assert.Equal(0.2, s.TirednessOf(tired, s.Today), 3);
        Assert.Equal(0, s.TirednessOn(tired, s.Today));   // the live panel and a replay keep the carried-in value
        Assert.True(s.DaysToFresh(tired, s.Today) >= 2);
    }
}
