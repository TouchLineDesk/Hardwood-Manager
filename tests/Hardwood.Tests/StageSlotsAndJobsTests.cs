using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Hardwood.Core.College;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Hunt 71's polish batch: the top bar's college stage is your program's own (H535: "invitational" only when you're in one);
/// the Invitationals hub's slots say what fills them once bidding has closed (H540: hosting or the draw, not "Open"); a club
/// with a EuroLeague licence isn't offered a weaker league's club as a bigger job (H538); and the small wording fixes.
/// </summary>
[Collection(SharedUiState.Name)]
public class StageSlotsAndJobsTests
{
    private readonly ITestOutputHelper _out;
    public StageSlotsAndJobsTests(ITestOutputHelper o) => _out = o;

    private static GameSession CollegeCareer(ulong seed, string city)
    {
        var (_, world) = RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        return GameSession.NewGame(seed, world.College!.Programs.First(t => t.City == city).Id, null);
    }

    private static void Settle(Window w) { for (int i = 0; i < 4; i++) { Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }

    /// <summary>H535: through the non-conference season, a program's stage reads "Invitational" only when its own next game is
    /// one, and some days the world is in an invitational while a program's next game is something else.</summary>
    [Fact]
    public void The_college_stage_is_your_own_programs()
    {
        var s = CollegeCareer(9, "William & Mary");
        var cw = s.World.College!;
        int split = 0, checkedDays = 0;
        for (int i = 0; i < 400 && s.Today < new DateOnly(cw.Season.Year + 1, 1, 10); i++)
        {
            foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
            s.AdvanceDay();
            foreach (var t in cw.Programs)
            {
                var next = cw.GamesOf(t.Id).FirstOrDefault(g => !g.Played);
                if (next == null || next.Event is CollegeWorld.Madness or CollegeWorld.Nit) continue;
                string mine = cw.StageTextFor(t.Id);
                Assert.Equal(next.Stage == "Showcase" ? "Non-conference" : next.Stage, mine);
                if (cw.StageText == "Invitational" && mine != "Invitational") split++;
            }
            checkedDays++;
        }
        _out.WriteLine($"days {checkedDays}, program-days where the world was in an invitational and the program wasn't: {split}");
        Assert.True(split > 0);
    }

    /// <summary>H540: once bidding has closed and the fields are set, the hub's bracket and showcase slots never read "Open";
    /// a program the draw placed reads "In" with the event's name.</summary>
    [AvaloniaFact]
    public void The_slots_say_what_fills_them_after_bidding()
    {
        var s = CollegeCareer(9, "William & Mary");
        var cw = s.World.College!;
        var vm = new MainViewModel(); vm.AttachSession(s);
        var w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
        w.Show(); Settle(w);
        try
        {
            int season = s.InvitationalSeasonNow;
            var set = CollegeWorld.FieldsSetOn(season).AddDays(3);
            for (int i = 0; i < 300 && s.Today < set; i++) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
            vm.AfterTick();
            vm.Navigate("Invitationals"); Settle(w);
            var page = Assert.IsType<InvitationalsViewModel>(vm.CurrentPage);
            season = s.InvitationalSeasonNow;
            var fields = cw.EventsOf(season).ToDictionary(e => e.Key, e => cw.Field(e, season, s.Today));
            var drawn = cw.SlotTakenBy(s.HumanTeam.Id, InvitationalKind.Bracket, season, fields);
            var tile = page.Tiles.Single(t => t.Label == "BRACKET SLOT");
            var showTile = page.Tiles.Single(t => t.Label == "SHOWCASE SLOT");
            _out.WriteLine($"{s.Today}: {tile.Value} · {tile.Sub} | {showTile.Value} · {showTile.Sub} | drawn {drawn}");
            Assert.NotEqual("Open", tile.Value);
            Assert.NotEqual("Open", showTile.Value);
            Assert.DoesNotContain(page.Slate, x => x.Name == "Open");
            if (drawn is { } d1)
            {
                Assert.Equal("In", tile.Value);
                Assert.Contains(d1.Name, tile.Sub);
                Assert.DoesNotContain(page.Cards, k => k.Event.IsBracket && k.CanBid);
            }
            else Assert.Contains("No event this season", tile.Sub);
            // Every program the draw placed has its slot filled by that event.
            var placed = cw.EventsOf(season).SelectMany(e => fields[e.Key].Where(r => r.Status == BidStatus.Drawn).Select(r => (e, r.ProgramId))).ToList();
            _out.WriteLine($"drawn places: {placed.Count}");
            foreach (var (e, id) in placed)
                Assert.NotNull(cw.SlotTakenBy(id, e.Kind, season, fields));
        }
        finally { w.Close(); }
    }

    /// <summary>H538: at Žalgiris (a EuroLeague licence) a club abroad without one is never a step up, however the tables
    /// rank them; a licensed club still can be.</summary>
    [Fact]
    public void A_licensed_club_is_not_offered_weaker_leagues_as_bigger_jobs()
    {
        var (_, world) = RealWorldData.NewWorld(77);
        var zal = world.Competitions.SelectMany(c => c.Clubs).First(t => t.Name == "Zalgiris");
        var s = GameSession.NewGame(77, zal.Id, null);
        Assert.True(s.HoldsLicence(s.HumanTeam));
        var abroad = s.World.Competitions.Where(c => GameSession.LevelOf(c.Key) == 0 && c.Profile.Kind == CompetitionKind.Domestic)
            .SelectMany(c => c.Clubs).Where(t => t != s.HumanTeam).Distinct().ToList();
        var unlicensed = abroad.Where(t => !s.HoldsLicence(t)).ToList();
        Assert.NotEmpty(unlicensed);
        Assert.DoesNotContain(unlicensed, t => s.IsStepUp(t));
        Assert.Contains(abroad, t => s.HoldsLicence(t));
        var breakers = abroad.FirstOrDefault(t => t.Name.Contains("Breakers"));
        if (breakers != null) Assert.False(s.IsStepUp(breakers));
    }

    /// <summary>The small ones: "1 day" (H543), no ".." on the Program page (H544), the card's contract line doesn't repeat
    /// "no club" (H545).</summary>
    [Fact]
    public void The_small_wording_fixes()
    {
        Assert.Equal("The season hasn't started", BoardViewModel.PaceLine(0, 0, 30, 18, false).TrimEnd('.'));
        var src = File.ReadAllText(Path.Combine(RepoRoot(), "src/Hardwood.Desktop/ViewModels/PlayerCardViewModel.cs"));
        Assert.DoesNotContain("Not with a club yet", src);
        var squad = File.ReadAllText(Path.Combine(RepoRoot(), "src/Hardwood.Desktop/ViewModels/SquadHeader.cs"));
        Assert.Contains("== 1 ? \"\" : \"s\"", squad);
    }

    private static string RepoRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, "VERSION"))) d = d.Parent;
        return d!.FullName;
    }
}
