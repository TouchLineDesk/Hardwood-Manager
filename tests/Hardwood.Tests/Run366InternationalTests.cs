using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 366 (queue item 15, `danny-international-mockup-approved-dec5`): the International page as drawn, and the call-up from every
/// eligible player: it opens empty four weeks before a window, is due the day before it, holds the game's buttons until it's
/// confirmed, and asks again when a confirmed pick is hurt.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run366InternationalTests
{
    private readonly ITestOutputHelper _out;
    public Run366InternationalTests(ITestOutputHelper output) => _out = output;

    private static readonly FibaEvent November = FibaCalendar.InYear(2026).First(e => e.Kind == FibaEventKind.Window && e.Start.Month == 11);

    private static GameSession Spurs(string code, string name)
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var s = GameSession.NewGame(2026, league.Teams.First(t => t.Abbreviation == "SAS").Id, null);
        while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
        s.NationalJobState.Offers.Clear();
        s.NationalJobState.Offers.Add(new NationalOffer(code, name, 1, s.Today, s.Today.AddDays(14)));
        Assert.True(s.AcceptNationalOffer(code));
        return s;
    }

    private static Player Find(GameSession s, int id) => s.AnyPlayer(id)!;
    /// <summary>H357 (run 391): the pros get hurt about 3.5 times as often, so a test about the call-up's own rules keeps the
    /// named men fit while the days pass (a natural injury would ask for a replacement the test isn't about).</summary>
    private static void AdvanceFit(GameSession s)
    {
        if (s.MyCallUp is { } c)
            foreach (var id in c.Twelve.Concat(c.Provisional).ToList())
                if (Find(s, id) is { Injury: not null } p && p.Injury.IsOut(s.Today.AddDays(1))) p.Injury = null;
        s.AdvanceDay();
    }

    private static void Hurt(GameSession s, int id, DateOnly back) =>
        Find(s, id).Injury = new Injury { Name = "Hamstring strain", Severity = InjurySeverity.Moderate, Occurred = s.Today, ReturnDate = back };

    [Fact]
    public void You_name_the_twelve_and_a_hurt_pick_comes_back_to_you()
    {
        var s = Spurs("FRA", "France");
        var job = s.NationalJobState;
        var summer = job.Picks.ToList();
        while (s.Today < November.Start.AddDays(-28)) { Assert.Null(s.MyCallUp); s.AdvanceDay(); }
        s.AdvanceDay();
        var c = s.MyCallUp!;
        Assert.Equal(new DateOnly(2026, 11, 22), c.Deadline);
        Assert.Equal(new DateOnly(2026, 11, 26), c.FirstGame);
        Assert.Empty(c.Twelve);
        Assert.False(s.CallUpStopDue);
        var wemby = s.HumanTeam.Roster.First(p => p.Name.Contains("Wembanyama"));
        Assert.Equal("Kept by Spurs", s.CallUpBlocked(wemby, s.HumanTeam));
        Assert.Equal("He isn't available for this call-up.", s.ToggleCallUpPick(wemby.Id));

        // Anyone in the pool, not only the best sixteen; confirm needs twelve.
        var pool = s.CallUpPool()!;
        _out.WriteLine($"{s.MyNation!.Pool.Count} eligible, {pool.Count} can be called up");
        var last = pool[^1].Player.Id;
        Assert.Null(s.ToggleCallUpPick(last));
        Assert.Equal("Pick 11 more to confirm.", s.ConfirmCallUp());
        foreach (var x in pool.Take(11)) Assert.Null(s.ToggleCallUpPick(x.Player.Id));
        Assert.Equal("Your twelve is full: drop someone first.", s.ToggleCallUpPick(pool[12].Player.Id));
        // Hurt now but back for the first game: he can go.
        Hurt(s, c.Twelve[1], November.Start.AddDays(2));
        Assert.Null(s.ConfirmCallUp());
        Assert.StartsWith("Your twelve is confirmed", s.ToggleCallUpPick(last));
        Assert.Equal(summer, job.Picks);

        // Hurt on the deadline: not swapped; the buttons wait.
        while (s.Today < c.Deadline) s.AdvanceDay();
        foreach (var id in c.Twelve) Find(s, id).Injury = null;
        int hurt = c.Twelve[3];
        Hurt(s, hurt, November.End.AddDays(9));
        s.AdvanceDay();
        Assert.False(c.Final);
        Assert.Contains(hurt, c.Twelve);
        Assert.True(s.CallUpStopDue);
        Assert.StartsWith("One of your twelve can't play", s.ConfirmCallUp());
        s.ReopenCallUp();
        Assert.Null(s.ToggleCallUpPick(hurt));
        int stand = s.CallUpPool()!.Select(x => x.Player.Id).First(id => !c.Twelve.Contains(id));
        Assert.Null(s.ToggleCallUpPick(stand));
        Assert.Null(s.ConfirmCallUp());
        Assert.False(s.CallUpStopDue);
        foreach (var id in c.Twelve) Find(s, id).Injury = null;
        s.AdvanceDay();
        Assert.True(c.Final);
        Assert.Contains(last, c.Twelve);
        Assert.Equal(12, c.Twelve.Distinct().Count());
        Assert.Equal(CallUps.CalledUpLift, Find(s, stand).International!.Effect);

        // Hurt in camp, after the twelve was named: the call-up reopens with a message.
        Assert.Equal(new DateOnly(2026, 11, 24), s.Today);
        Hurt(s, stand, November.End.AddDays(9));
        s.AdvanceDay();
        Assert.False(c.Final);
        Assert.Contains(s.Inbox, m => m.Title == "France: replace 1 of your twelve");
        Assert.True(s.CallUpStopDue);
        Assert.Equal(new DateOnly(2026, 11, 25), s.Today);
        s.ReopenCallUp();
        Assert.Null(s.ToggleCallUpPick(stand));
        int second = s.CallUpPool()!.Select(x => x.Player.Id).First(id => !c.Twelve.Contains(id));
        Assert.Null(s.ToggleCallUpPick(second));
        Assert.Null(s.ConfirmCallUp());
        // Hurt on the eve of the first game: still yours to replace. Driven on without an answer, the assistant settles it on game day.
        Hurt(s, second, November.End.AddDays(9));
        s.AdvanceDay();
        Assert.False(c.Final);
        Assert.True(s.CallUpStopDue);
        Assert.Equal(c.FirstGame, s.Today);
        s.AdvanceDay();
        Assert.True(c.Final);
        Assert.DoesNotContain(second, c.Twelve);
        Assert.Equal(12, c.Twelve.Distinct().Count());
        Assert.Equal(12, job.CallUpLines.Count(l => l.Reason.StartsWith("Called up by France")));
        Assert.Equal(12, job.Caps!.Count + c.Twelve.Count(id => !job.Caps.ContainsKey(id)));

        while (s.Today <= November.End) s.AdvanceDay();
        Assert.Null(s.MyCallUp);
        Assert.False(s.CallUpStopDue);
        Assert.Equal(summer, job.Picks);
        Assert.Equal(12, job.LastTwelve!.Count);
        Assert.Contains(job.Caps!, k => k.Value == 3);
        var group = s.MyQualifyingGroup(NationalTeams.Ranked(s))!;
        _out.WriteLine(string.Join("\n", group.Rows));
        Assert.True(group.Started);
        Assert.Equal(3, group.Mine!.Won + group.Mine.Lost);
        Assert.Contains(group.Rows, r => r.InPlace);
    }

    [Fact]
    public void A_career_driven_without_the_page_gets_the_assistants_twelve()
    {
        var s = Spurs("FRA", "France");
        while (s.Today < November.Start) s.AdvanceDay();
        var c = s.MyCallUp!;
        Assert.True(c.Final);
        Assert.Equal(12, c.Twelve.Count);
        Assert.False(s.CallUpStopDue);
    }

    [Fact]
    public void After_the_nations_last_game_nobody_is_asked_again()
    {
        // A four-window cycle, as every one after 2027's: this window gives a four-team group one game.
        var s = Spurs("FRA", "France");
        while (s.MyCallUp == null) s.AdvanceDay();
        s.World.International.Cycles.Single().FirstWindow = "2025-11";
        s.AdvanceDay();
        var game = Assert.Single(s.MyNationalWindowGames, g => g.Fixture.Key == "2026-11").Fixture.Day;
        Assert.Equal((game, game), s.MyWindowDays(November, NationalTeams.Ranked(s)));
        var c = s.MyCallUp!;
        Assert.Null(s.AssistantCallUp());
        Assert.Null(s.ConfirmCallUp());
        while (s.Today <= game) AdvanceFit(s);
        Assert.True(c.Final);
        Hurt(s, c.Twelve[0], November.End.AddDays(9));
        s.AdvanceDay();
        Assert.True(c.Final);
        Assert.False(s.CallUpStopDue);
        // H357 (run 391): a pick hurt in a club game before the window is asked about as before; after the game, nobody is.
        Assert.DoesNotContain(s.Inbox, m => m.Title.Contains("replace ") && m.Date > game);
    }

    [Fact]
    public void An_older_saves_sixteen_holds_then_cuts_four()
    {
        var s = Spurs("FRA", "France");
        while (s.MyCallUp == null) s.AdvanceDay();
        var c = s.MyCallUp!;
        (c.Provisional, c.Twelve) = CallUps.Name(s.CallUpPool()!, s.NationalJobState.Picks);
        while (s.Today < c.Deadline) AdvanceFit(s);
        Assert.True(s.CallUpStopDue);
        Assert.Null(s.ConfirmCallUp());
        Assert.False(s.CallUpStopDue);
        AdvanceFit(s);
        Assert.True(c.Final);
        Assert.Equal(4, c.Cut.Count);
    }

    [Fact]
    public void Your_picks_are_made_up_with_guards_and_bigs()
    {
        var pool = Enumerable.Range(1, 30).Select(i => new NationalPick(new Player { Id = i, FirstName = "P", LastName = $"{i}", CurrentAbility = 200 - i,
            PrimaryPosition = i <= 20 ? Position.SF : i <= 25 ? Position.PG : Position.C }, null, false, 25)).ToList();
        var twelve = CallUps.Fill(pool, new[] { 1, 2 });
        Assert.Equal(12, twelve.Distinct().Count());
        Assert.Equal(4, twelve.Count(id => id is > 20 and <= 25));
        Assert.Equal(3, twelve.Count(id => id > 25));
    }

    [AvaloniaTheory]
    [InlineData("FRA", "France")]
    [InlineData("USA", "USA")]
    public void The_page_and_the_call_up_as_drawn(string code, string name)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        try
        {
            var s = Spurs(code, name);
            while (s.MyCallUp == null) s.AdvanceDay();
            var vm = new MainViewModel();
            vm.AttachSession(s);
            vm.LiveGames = false;
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.Navigate("International"); Settle(window);
            var page = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            Assert.Equal(name, page.PageHead);
            Assert.Equal("Call-up open: pick your twelve by Nov 22.", page.PageLine);
            Assert.Equal(4, page.Tiles.Count);
            Assert.Equal("0 / 12", page.Tiles[2].Value);
            Assert.Equal(new[] { "Call-up opens", "Pick twelve", "Camp", "Games", "Back to club" }, page.Road.Select(r => r.Label));
            Assert.Equal(code == "USA" ? "Nov 28–30" : "Nov 26–30", page.Road[3].When); // the USA have a bye on the first game day
            Assert.NotEmpty(page.Group);
            page.ToggleHowCommand.Execute(null);
            Check(window, problems, $"{code}-main");
            page.ToggleHowCommand.Execute(null);
            page.OpenWorldCommand.Execute(null);
            Check(window, problems, $"{code}-world");

            // Every eligible player, filtered and sorted.
            page.OpenPicker(); Settle(window);
            int all = page.PickRows.Count;
            Assert.Equal(s.MyNation!.Pool.Count, all);
            _out.WriteLine($"{name}: {all} listed, {page.PickRows.Count(r => !r.Can)} locked");
            Assert.Contains(page.PickRows, r => r.Blocked.StartsWith("Kept by "));
            Check(window, problems, $"{code}-pick-empty");
            page.AgePills[1].Go.Execute(null);
            Assert.All(page.PickRows, r => Assert.True(r.Age < 23));
            page.PosPills[3].Go.Execute(null);
            Assert.All(page.PickRows, r => Assert.Equal('B', r.Kind));
            page.ResetFiltersCommand.Execute(null);
            Assert.Equal(all, page.PickRows.Count);
            page.AvailableOnly = true;
            Assert.All(page.PickRows, r => Assert.True(r.Can));
            page.AvailableOnly = false;
            page.Heads[3].Sort.Execute(null); // age, oldest first
            Assert.Equal(page.PickRows.Max(r => r.Age), page.PickRows[0].Age);
            page.Heads[4].Sort.Execute(null);
            page.PickQuery = page.PickRows[0].Player.LastName;
            Assert.NotEmpty(page.PickRows);
            page.PickQuery = "";

            // A pick keeps the list; the stop holds Continue on the deadline.
            var list = window.GetVisualDescendants().OfType<ListBox>().First(l => l.Name == "PickList");
            var before = page.PickRows;
            page.PickRows.First(r => r.Can).Toggle.Execute(null); Settle(window);
            Assert.Same(before, page.PickRows);
            Assert.Equal("1 / 12", page.PickedText);
            Assert.False(page.CanConfirm);
            Assert.True(list.Bounds.Height >= 260);
            while (s.Today < s.MyCallUp!.Deadline) s.AdvanceDay();
            vm.AfterTick(); BugFinderTestsAnswer(vm); vm.Navigate("Home"); Settle(window);
            Assert.Equal("Pick twelve first", vm.ContinueText);
            var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
            Assert.Equal($"Pick {name}'s twelve before the game moves on.", home.HomeHeadline);
            vm.SimWeekCommand.Execute(null); Settle(window);
            Assert.Same(page, vm.CurrentPage);
            Assert.True(page.Picking);
            Assert.Equal(new DateOnly(2026, 11, 22), s.Today);

            page.AssistantTwelveCommand.Execute(null); Settle(window);
            Assert.True(page.CanConfirm);
            Assert.Equal("Twelve picked. Confirm to lock them in.", page.PickFoot);
            Check(window, problems, $"{code}-pick-full");
            page.ConfirmTwelveCommand.Execute(null); Settle(window);
            Assert.DoesNotContain("twelve", vm.ContinueText);
            Assert.All(page.PickRows, r => Assert.False(r.Enabled));
            page.BackToMainCommand.Execute(null); Settle(window);
            Assert.Equal("confirmed", page.Tiles[2].Sub);
            while (s.Today <= November.End) s.AdvanceDay();
            vm.AfterTick(); Settle(window);
            Assert.Contains(page.Group, g => g.Status == "World Cup place");
            Check(window, problems, $"{code}-after");
            // No call-up open: the standing twelve.
            page.OpenPicker();
            Assert.Equal("Your standing twelve", page.PickHeadline);
            Assert.False(page.ShowConfirm);
            page.ResignNationCommand.Execute(null);
            Assert.False(page.Picking);
            Assert.True(page.ShowMain);
            Check(window, problems, $"{code}-nojob");
            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }
        finally { window?.Close(); AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }

    /// <summary>The other holds (questions, a hurt starter) answered, the call-up left as it is.</summary>
    private static void BugFinderTestsAnswer(MainViewModel vm)
    {
        var s = vm.Session!;
        foreach (var d in InboxRules.Questions(s)) s.Answer(d.Id, d.SafeOption);
        if (SquadRules.InjuredInRotation(s) != null) s.HumanTeam.DepthChart = RotationViewModel.Suggest(s.HumanTeam, RotationViewModel.SuggestDate(s, s.HumanTeam));
        vm.RefreshHeader();
    }

    private static void Check(MainWindow window, List<string> problems, string name)
    {
        var dir = Environment.GetEnvironmentVariable("HW_RUN366_SHOTS");
        foreach (var (width, height, scale) in new[] { (1480, 900, 1.0), (1280, 800, 1.0), (1280, 800, 1.3) })
        {
            window.Width = width; window.Height = height; window.ApplyScale(scale);
            Settle(window);
            foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{name} {width}px {scale:P0} | {p}");
            if (name.EndsWith("-main")) // the gold button, once, in the first screenful at every size
            {
                var gold = window.GetVisualDescendants().OfType<Button>().Where(b => b.Name is "PickTwelveButton" or "PickTwelveTop").Where(b => b.IsEffectivelyVisible).ToList();
                if (gold.Count != 1) problems.Add($"{name} {width}px {scale:P0} | {gold.Count} Pick buttons");
            }
            if (dir == null) continue;
            Directory.CreateDirectory(dir);
            window.CaptureRenderedFrame(); Settle(window);
            window.CaptureRenderedFrame()?.Save(Path.Combine(dir, $"{name}-{width}-{scale * 100:0}.png"));
        }
        window.ApplyScale(1.0); window.Width = 1480; window.Height = 900;
        Settle(window);
    }

    private static void Settle(MainWindow window)
    {
        for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
    }
}
