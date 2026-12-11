using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop.ViewModels;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 164 (critic review #21 item 5; Danny's college order, step 2): the recruiting trail's first week. A three-step
/// guide (scout, offer, visit) that ticks itself off; the word on what a prospect cares about before the first scout
/// (right about 7 in 10, fixed per prospect); the reason he'd say no, on his card; and H178's offers-for-places line and
/// a detail pane that opens on the first card.
/// </summary>
[Collection(SharedUiState.Name)]
public class RecruitingGuideTests
{
    private readonly ITestOutputHelper _out;
    public RecruitingGuideTests(ITestOutputHelper o) => _out = o;

    private static GameSession Career(string name, ulong seed = 77)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        int id = world.College!.Programs.First(p => p.FullName.StartsWith(name)).Id;
        return GameSession.NewGame(seed, id, null);
    }

    [Fact]
    public void Every_recruits_card_says_what_he_cares_about_without_scouting()
    {
        // Scouting was removed (Danny, Dec 11, 2026): what a prospect cares about is known from the start, and a pitch
        // lands without a scout first.
        var s = Career("Providence");
        var c = s.TrailWorld!;
        var (p, r) = c.Fits(s.HumanTeam, c.RecruitingClass(s.Today), c.BoardFor(c.RecruitingClass(s.Today)), 10).First();
        Assert.True(r.Scouted);
        var row = new Hardwood.Desktop.ViewModels.TrailRow { Player = p, Cares = CollegeWorld.PriorityShort(CollegeWorld.PriorityOf(p)) };
        Assert.Equal(CollegeWorld.PriorityShort(CollegeWorld.PriorityOf(p)), row.CaresCell);
        Assert.Contains("That is what he cares about most", s.PitchProspect(p, CollegeWorld.PriorityOf(p)));
    }

    [Fact]
    public void The_guide_ticks_off_pitch_offer_and_visit_then_goes_away()
    {
        var s = Career("Providence");
        var c = s.TrailWorld!; var me = s.HumanTeam;
        int cls = c.RecruitingClass(s.Today);
        var steps = c.FirstWeekGuide(me, cls, s.Today);
        Assert.Equal(new[] { "Pitch a best fit", "Offer him a scholarship", "Visit him" }, steps.Select(x => x.Title));
        Assert.All(steps, x => Assert.False(x.Done));
        var (p, _) = c.Fits(me, cls, c.BoardFor(cls), 10).First();
        Assert.StartsWith("Your calls and visits now sell", s.PitchProspect(p, CollegeWorld.PriorityOf(p)));
        Assert.Equal(new[] { true, false, false }, c.FirstWeekGuide(me, cls, s.Today).Select(x => x.Done));
        Assert.StartsWith("You offered", s.OfferProspect(p));
        Assert.Equal(new[] { true, true, false }, c.FirstWeekGuide(me, cls, s.Today).Select(x => x.Done));
        Assert.StartsWith("You visited", s.HomeVisitProspect(p));
        Assert.All(c.FirstWeekGuide(me, cls, s.Today), x => Assert.True(x.Done));
        // Another class (not recruitable yet) has no guide.
        Assert.Empty(c.FirstWeekGuide(me, cls + 1, s.Today));
    }

    [Fact]
    public void A_prospect_says_why_he_would_turn_you_down()
    {
        var s = Career("Providence");
        var c = s.TrailWorld!; var me = s.HumanTeam;
        int cls = c.RecruitingClass(s.Today);
        var board = c.BoardFor(cls);
        var ranks = c.PrestigeRanks();
        var five = c.ClassOf(cls).Select(p => (p, r: c.Recruits[p.Id])).First(x => x.r.Stars == 5 && x.r.CommittedTo == null);
        var lean = c.LeaningTo(five.p, five.r, board);
        Assert.NotNull(lean); Assert.NotSame(me, lean);
        string no = c.SaysNo(me, five.p, five.r, board, lean, ranks);
        _out.WriteLine(no);
        Assert.StartsWith($"Says no: {lean!.City} leads by ", no);
        Assert.Matches(@"\(.+\)$", no);
        // Nobody can take him today (no lean) and no offer from you: the offer is the reason.
        Assert.Equal("No offer yet: he can't commit to you", c.SaysNo(me, five.p, five.r, board, null, ranks));
        // A rival leans ahead only because you haven't offered (you'd lead on appeal): the offer is the reason, not "leads by".
        CollegeWorld.Courting(five.r, me); five.r.Interest = 100; five.r.Scouted = true; five.r.Calls = 5; five.r.HomeVisit = true;
        five.r.Pitch = CollegeWorld.PriorityOf(five.p);
        var weak = c.Programs.OrderBy(t => c.Prestige[t.Id]).First(t => t != me);
        if (c.Appeal(me, five.p, five.r, board, null, ranks) > c.Appeal(weak, five.p, five.r, board, null, ranks))
            Assert.Equal("No offer yet: he can't commit to you", c.SaysNo(me, five.p, five.r, board, weak, ranks));
        // With an offer and leaning your way, nothing to say.
        five.r.Offered = true;
        Assert.Equal("", c.SaysNo(me, five.p, five.r, board, me, ranks));
    }

    [Fact]
    public void More_offers_than_places_says_who_takes_them()
    {
        Assert.Equal("5 offers out for 2 places: the first 2 to commit take them, and the rest can't commit to you once the class is full. ",
            CollegeViewModel.PlacesNote(5, 5, 2));
        Assert.Equal("3 offers out for 1 place: the first one to commit takes it, and the rest can't commit to you once the class is full. ",
            CollegeViewModel.PlacesNote(3, 4, 1));
        Assert.Equal("", CollegeViewModel.PlacesNote(2, 5, 2));
        Assert.Equal("", CollegeViewModel.PlacesNote(6, 5, 2)); // over the limit: OverOffersNote says it
        Assert.Equal("", CollegeViewModel.PlacesNote(3, 0, 0));
    }

    [AvaloniaFact]
    public void Day_one_on_the_recruiting_tab_has_the_guide_the_word_and_the_reasons()
    {
        var oldSettings = Hardwood.Desktop.AppSettings.Current; var oldPath = Hardwood.Desktop.AppSettings.FilePath;
        Hardwood.Desktop.AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        Hardwood.Desktop.AppSettings.Use(new Hardwood.Desktop.AppSettings { AutoPortraits = false });
        Hardwood.Desktop.Views.MainWindow? window = null;
        try
        {
            var s = Career("Providence");
            var vm = new MainViewModel();
            window = new Hardwood.Desktop.Views.MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            vm.Navigate("College");
            var col = Assert.IsType<CollegeViewModel>(vm.CurrentPage);
            void Settle() { for (int i = 0; i < 3; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window!.UpdateLayout(); } }
            col.Tab = 5; col.TrailView = "Best fits"; col.BoardView = "Cards"; Settle();
            Assert.True(col.HasTrailGuide);
            Assert.Equal(3, col.TrailGuide.Count);
            Assert.Contains("0 of 3 done", col.TrailGuideHeader);
            Assert.Contains("start with No.", col.TrailGuideHeader);
            // H178: the detail pane opens on the first card.
            Assert.True(col.HasTrail);
            Assert.Same(col.TrailCards[0], col.SelectedTrail);
            // What he cares about is on every card from the start (no scouting since Dec 11, 2026).
            Assert.All(col.TrailCards, x => Assert.StartsWith("Cares about ", x.CaresText));
            Assert.Contains(col.ProspectChips, ch => ch.Label == "Cares most about" && !ch.Value.EndsWith("?"));
            Assert.Contains("He cares most about", col.TrailPitchNote);
            _out.WriteLine(string.Join("\n", col.TrailCards.Take(8).Select(x => $"{x.Name}: {x.CaresText} · {x.NoReason}")));
            Assert.Contains(col.TrailCards, x => x.HasNoReason);
            Assert.Empty(LayoutCheck.Scan(window));
            var dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR");
            void Shot(string name)
            {
                if (string.IsNullOrEmpty(dir)) return;
                Directory.CreateDirectory(dir);
                using var frame = window!.CaptureRenderedFrame();
                frame?.Save(Path.Combine(dir, name));
            }
            Shot("run164-recruiting-day-one.png");
            // Pitch the first fit what he cares about (it's on his card): step 1 ticks off.
            col.TrailPitch = CollegeWorld.PitchName(CollegeWorld.PriorityOf(col.SelectedTrail!.Player)); Settle();
            Assert.StartsWith("Cares about ", col.SelectedTrail!.CaresText);
            Assert.Contains("1 of 3 done", col.TrailGuideHeader);
            Assert.Equal("✓", col.TrailGuide[0].Mark);
            col.OfferTrailCommand.Execute(null);
            col.HomeVisitTrailCommand.Execute(null); Settle();
            Assert.False(col.HasTrailGuide);
            Assert.Empty(LayoutCheck.Scan(window));
            Shot("run164-recruiting-after-first-week.png");
        }
        finally
        {
            window?.Close();
            Hardwood.Desktop.AppSettings.Use(oldSettings); Hardwood.Desktop.AppSettings.FilePath = oldPath;
        }
    }
}
