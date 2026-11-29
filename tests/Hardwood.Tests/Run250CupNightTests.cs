using Avalonia.VisualTree;
using Avalonia.Headless;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 250 (K48, critic #26): an NBA Cup group night looks and sounds like one. The studio names the cup and the
/// group, leads its standings watch with the group's table and says what tonight means; the floor wears the cup; the tip
/// and the final horn name it. H255: the cup's bulletins reach a coach outside the top league as world news.</summary>
public class Run250CupNightTests
{
    private readonly ITestOutputHelper _out;
    public Run250CupNightTests(ITestOutputHelper output) => _out = output;

    private static int ProId(ulong seed) => Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026).League.Teams[5].Id;

    private static NbaCup.GroupLine L(int id, int w, int l, int left) => new(id, w, l, left);

    [Fact]
    public void A_clubs_fate_is_strict_on_both_ends()
    {
        // Groups of four (no wildcard), after one night: 1 and 3 won.
        var lines = new List<NbaCup.GroupLine> { L(1, 1, 0, 2), L(3, 1, 0, 2), L(2, 0, 1, 2), L(4, 0, 1, 2) };
        Assert.All(lines, r => Assert.Equal(NbaCup.Fate.Alive, NbaCup.FateOf(lines, r.TeamId, false)));
        // Night two: 1 beats 3, 2 beats 4.
        var two = NbaCup.After(NbaCup.After(lines, 1, 3), 2, 4);
        Assert.Equal(NbaCup.Fate.Alive, NbaCup.FateOf(two, 1, false));   // 2-0; 3 and 2 can still reach 2
        Assert.Equal(NbaCup.Fate.Out, NbaCup.FateOf(two, 4, false));     // 0-2: can reach 1, others have 1+ ... and 1 has 2
        // Night three: 1 beats 2: 3-0, nobody else can reach 3.
        var three = NbaCup.After(two, 1, 2);
        Assert.Equal(NbaCup.Fate.WonGroup, NbaCup.FateOf(three, 1, false));
        // A 2-1 tie with head-to-head left open is never called won.
        var tie = new List<NbaCup.GroupLine> { L(1, 2, 1, 0), L(2, 2, 1, 0), L(3, 1, 2, 0), L(4, 1, 2, 0) };
        Assert.Equal(NbaCup.Fate.Alive, NbaCup.FateOf(tie, 1, false));
        // Groups of five: one club above your best leaves the wildcard; two put you out.
        var five = new List<NbaCup.GroupLine> { L(1, 3, 0, 1), L(2, 1, 2, 1), L(3, 2, 1, 1), L(4, 1, 2, 1), L(5, 0, 3, 1) };
        Assert.Equal(NbaCup.Fate.RunnerUpOnly, NbaCup.FateOf(five, 2, true));
        Assert.Equal(NbaCup.Fate.Out, NbaCup.FateOf(five, 5, true));
        Assert.Equal(NbaCup.Fate.Alive, NbaCup.FateOf(five, 3, true));
    }

    [Fact]
    public void The_studio_names_a_group_night_and_leads_with_the_group()
    {
        var s = GameSession.NewGame(31, ProId(31), null);
        var us = s.HumanTeam;
        var cupGames = s.Schedule.Where(g => s.IsCupGame(g) && (g.Home == us || g.Away == us)).OrderBy(g => g.Date).ToList();
        Assert.Equal(3, cupGames.Count);
        var first = cupGames[0];
        var night = Assert.IsType<GameSession.CupNight>(s.CupGroupNight(first.Home, first.Away, first.Date));
        Assert.Equal(1, night.Night);
        Assert.Equal(3, night.Nights);
        Assert.Null(s.CupGroupNight(first.Away, first.Home, first.Date));   // home and away matter
        var show = s.BuildStudioShow(first.Home, first.Away, first.Date);
        string open = string.Join("\n", show.Segments[0].Lines.Select(l => l.Text));
        _out.WriteLine($"{show.ShowName} · {show.SetLine}\n{open}\n{show.Impact[0].Title}: {string.Join(", ", show.Impact[0].Rows.Select(r => $"{r.Place}. {r.Team.Abbreviation} {r.Record} {r.Back} {r.Zone}"))}\n{string.Join("\n", show.ImpactLines.Select(l => l.Text))}");
        Assert.Equal($"HSN {NbaCup.Name}", show.ShowName);
        Assert.Equal($"{NbaCup.Name} · {night.Group.Name} · group night 1 of 3", show.SetLine);
        Assert.Equal(show.ShowName, show.Segments[0].Title);
        Assert.Contains($"Welcome to {NbaCup.Name} night on HSN", open);
        Assert.Contains("play tonight: 3 group games to play", show.Stakes);
        Assert.Contains(show.Stakes, open);
        Assert.Equal($"{NbaCup.Name} · {night.Group.Name}", show.Impact[0].Title);
        Assert.Equal(4, show.Impact[0].Rows.Count);
        Assert.Equal(2, show.Impact[0].Rows.Count(r => r.Tonight));
        Assert.Contains("Only the group winner goes through", show.ImpactLines[0].Text);
        // An ordinary night keeps the ordinary show.
        var plain = s.Schedule.First(g => !s.IsCupGame(g) && (g.Home == us || g.Away == us) && g.Date > first.Date);
        var ps = s.BuildStudioShow(plain.Home, plain.Away, plain.Date);
        Assert.NotEqual($"HSN {NbaCup.Name}", ps.ShowName);
        Assert.DoesNotContain(ps.Impact, t => t.Title.StartsWith(NbaCup.Name));
    }

    [Fact]
    public void The_last_group_night_says_what_a_win_or_a_loss_does_and_the_final_horn_says_what_it_did()
    {
        var s = GameSession.NewGame(31, ProId(31), null);
        s.Job.Current!.TargetWins = 0;
        var us = s.HumanTeam;
        var last = s.Schedule.Where(g => s.IsCupGame(g) && (g.Home == us || g.Away == us)).OrderBy(g => g.Date).Last();
        while (s.Today < last.Date) s.AdvanceDay();
        var night = Assert.IsType<GameSession.CupNight>(s.CupGroupNight(last.Home, last.Away, last.Date));
        Assert.Equal(3, night.Night);
        var them = last.Home == us ? last.Away : last.Home;
        string ours = s.CupStakes(night, us, them), theirs = s.CupStakes(night, them, us);
        _out.WriteLine($"{string.Join(", ", night.Table.Select(r => $"{r.Team.Abbreviation} {r.Wins}-{r.Losses}"))}\n{ours}\n{theirs}");
        Assert.All(night.Lines, l => Assert.Equal(l.Wins + l.Losses + l.Left, 3));
        // On the last night nobody has a game left after tonight's, so every stake is settled one way or the other.
        foreach (var (t, o, said) in new[] { (us, them, ours), (them, us, theirs) })
        {
            var now = NbaCup.FateOf(night.Lines, t.Id, false);
            if (now == NbaCup.Fate.Out) Assert.Contains("already out", said);
            else if (now == NbaCup.Fate.WonGroup) Assert.Contains("already won", said);
            else Assert.Matches("Win tonight and|Lose tonight and|are \\d-\\d in", said);
        }
        // The final horn: what the result did, whichever way it goes.
        foreach (var (w, l) in new[] { (us, them), (them, us) })
        {
            string line = s.CupResult(night, w, l, w.Name, l.Name);
            _out.WriteLine(line);
            Assert.Contains(NbaCup.Name, line);
        }
        // Played and recorded (a sim to the end): the same calls, tonight not counted twice.
        var before = (s.CupResult(night, last.Home, last.Away, "H", "A"), s.CupResult(night, last.Away, last.Home, "A", "H"));
        s.AdvanceDay();
        var r = s.Results[night.Index];
        var done = s.CupGroupNight(last.Home, last.Away, last.Date)!;
        Assert.All(done.Lines, l => Assert.Equal(0, l.Left));
        var (w2, l2) = r.Home.Points > r.Away.Points ? (last.Home, last.Away) : (last.Away, last.Home);
        // (The group's other game tonight is recorded now too, so the line may differ from before; the count must not.)
        string after = s.CupResult(done, w2, l2, "W", "L");
        var wl = done.Lines.First(x => x.TeamId == w2.Id);
        _out.WriteLine(after);
        Assert.Contains(NbaCup.Name, after);
        if (after.Contains(" go to ")) Assert.EndsWith($"W go to {wl.Wins}-{wl.Losses} in the group", after);
        Assert.Equal(3, wl.Wins + wl.Losses);
        var calls = GameCalls.Final(Array.Empty<Hardwood.Core.Engine.PlayEvent>(), "Home", "Away", 101, 99, 4,
            new GameCalls.Occasion(Cup: before.Item1));
        Assert.Equal(2, calls.Count);
        Assert.Contains(NbaCup.Name, calls[1]);
    }

    [Fact]
    public void The_floor_wears_the_cup_on_a_group_night()
    {
        var s = GameSession.NewGame(31, ProId(31), null);
        var us = s.HumanTeam;
        var first = s.Schedule.Where(g => s.IsCupGame(g) && (g.Home == us || g.Away == us)).OrderBy(g => g.Date).First();
        while (s.Today < first.Date) s.AdvanceDay();
        var night = s.CupGroupNight(first.Home, first.Away, s.Today)!;
        var dress = Hardwood.Desktop.ViewModels.LiveGameViewModel.DressFor(s, first.Home, first.Away, null);
        _out.WriteLine($"{dress.Sideline} | {dress.BoardLine} | {dress.TableText}");
        Assert.Equal($"{NbaCup.Name.ToUpperInvariant()} · {night.Group.Name.ToUpperInvariant()}", dress.Sideline);
        Assert.Contains(NbaCup.Name.ToUpperInvariant(), dress.BoardLine);
        Assert.Equal(first.Home, dress.CrestTeam);   // the home club's own floor
        Assert.Equal(first.Home.PrimaryColor, dress.Paint);
        Assert.True(dress.Crowd >= 0.9);
    }

    [Fact]
    public void H255_the_cup_bulletins_reach_a_g_league_coach_as_world_news()
    {
        int clubId = GameSession.NewGame(2026, humanTeamId: 1, savePath: null).World[UsaPyramid.Tier2].Clubs[0].Id;
        var s = GameSession.NewGame(2026, clubId, null);
        s.Job.Current!.TargetWins = 0;
        Assert.False(s.InNabl);
        var end = NbaCup.GroupNights(2026)[0].AddDays(2);
        while (s.Today < end) s.AdvanceDay();
        Assert.NotNull(s.Cup);
        Assert.True(s.Cup!.GroupsPosted);
        Assert.DoesNotContain(s.Inbox, m => m.Title.StartsWith($"The {NbaCup.Name}") && m.Category != "World");
    }
}

[Collection(SharedUiState.Name)]   // it swaps AppSettings, app-wide state
public class Run250CupNightUiTests
{
    private readonly ITestOutputHelper _out;
    public Run250CupNightUiTests(ITestOutputHelper output) => _out = output;

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void A_cup_night_studio_and_live_game_name_the_cup_at_1280()
    {
        var oldSettings = Hardwood.Desktop.AppSettings.Current; var oldPath = Hardwood.Desktop.AppSettings.FilePath;
        Hardwood.Desktop.AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        Hardwood.Desktop.AppSettings.Use(new Hardwood.Desktop.AppSettings { AutoPortraits = false });
        Hardwood.Desktop.Views.MainWindow? window = null;
        try
        {
            int id = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026).League.Teams[5].Id;
            var s = GameSession.NewGame(31, id, null);
            s.Job.Current!.TargetWins = 0;
            var us = s.HumanTeam;
            var first = s.Schedule.Where(g => s.IsCupGame(g) && (g.Home == us || g.Away == us)).OrderBy(g => g.Date).First();
            var vm = new Hardwood.Desktop.ViewModels.MainViewModel();
            window = new Hardwood.Desktop.Views.MainWindow { DataContext = vm, Width = 1280, Height = 800 };
            window.Show();
            vm.AttachSession(s);
            var w = window;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            while (s.Today < first.Date) s.AdvanceDay();
            vm.AfterTick();
            Assert.True(s.HumanPlaysToday);
            var (game, played) = s.BeginLiveDay();
            var studio = new Hardwood.Desktop.ViewModels.StudioShowViewModel(vm, game, played);
            vm.CurrentPage = studio; Settle();
            Assert.Equal($"HSN {NbaCup.Name}", studio.Show.ShowName);
            Assert.StartsWith($"{NbaCup.Name}: green through", studio.Legend);
            Assert.Equal($"{NbaCup.Name} · {s.CupGroupNight(first.Home, first.Away, first.Date)!.Group.Name}", studio.Impact[0].Title);
            var cut = LayoutCheck.Scan(w).ToList();
            _out.WriteLine("cut: " + string.Join(" | ", cut));
            var dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR");
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
                using var frame = w.CaptureRenderedFrame();
                frame?.Save(Path.Combine(dir, "run250-cup-studio.png"));
            }
            studio.TipOff(); Settle();
            var live = Assert.IsType<Hardwood.Desktop.ViewModels.LiveGameViewModel>(vm.CurrentPage);
            _out.WriteLine(live.Commentary + " | " + live.FloorDress.Sideline);
            Assert.Contains($"{NbaCup.Name} night", live.Commentary);
            Assert.StartsWith(NbaCup.Name.ToUpperInvariant(), live.FloorDress.Sideline);
            if (!string.IsNullOrEmpty(dir))
            {
                using var frame = w.CaptureRenderedFrame();
                frame?.Save(Path.Combine(dir, "run250-cup-court.png"));
            }
            Assert.Empty(cut);
        }
        finally
        {
            window?.Close();
            Hardwood.Desktop.AppSettings.FilePath = oldPath; Hardwood.Desktop.AppSettings.Use(oldSettings);
        }
    }
}
