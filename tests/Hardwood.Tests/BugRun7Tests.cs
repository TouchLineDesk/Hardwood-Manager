using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Bug run B7: a word is never split in the middle where a page is narrow (H869), and a man out for a year has his year (H1035).</summary>
[Collection(SharedUiState.Name)]
public class BugRun7Tests
{
    private readonly ITestOutputHelper _out;
    public BugRun7Tests(ITestOutputHelper output) => _out = output;

    private static void Settle(Window w) { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }

    /// <summary>The visible texts with a line that ends in the middle of a word ("MO" / "RG").</summary>
    private static List<string> SplitWords(Window w)
    {
        var found = new List<string>();
        foreach (var t in w.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.Text is { Length: > 0 } && t.TextLayout.TextLines.Count > 1))
            foreach (var line in t.TextLayout.TextLines.SkipLast(1))
            {
                int end = line.FirstTextSourceIndex + line.Length;
                if (end > 0 && end < t.Text!.Length && char.IsLetterOrDigit(t.Text[end - 1]) && char.IsLetterOrDigit(t.Text[end]))
                    found.Add($"\"{t.Text[..end]}\" / \"{t.Text[end..]}\" ({t.Bounds.Width:0} px)");
            }
        return found.Distinct().ToList();
    }

    private void With(ulong seed, Func<League, Hardwood.Core.World.GameWorld, Team> club, Action<MainWindow, MainViewModel, GameSession> body)
    {
        var (league, world) = RealWorldData.NewWorld(seed);
        var s = GameSession.NewGame(seed, club(league, world).Id, savePath: null);
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
            window.Show(); vm.AttachSession(s); window.ApplyScale(1.3); window.Width = 1280; window.Height = 800; Settle(window);
            body(window, vm, s);
        }
        finally
        {
            window?.Close();
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }

    private static void Play(GameSession s, Func<bool> until)
    {
        for (int i = 0; i < 400 && !until(); i++)
        {
            foreach (var d in s.OpenDecisions.ToList()) if (d.Options.Count > 0) s.Answer(d.Id, d.SafeOption);
            if (s.CallUpStopDue) s.ConfirmCallUp();
            s.AdvanceDay();
        }
        Assert.True(until());
    }

    [AvaloniaFact]
    public void A_schools_code_in_the_narrow_bracket_is_one_word() => With(230, (_, w) => w.College!.Programs.First(t => t.City == "Duke"), (win, vm, s) =>
    {
        var cw = s.World.College!;
        Play(s, () => cw.Season.Games.Any(g => g.Event == CollegeWorld.Madness && g.Round == 2 && g.Played));
        vm.AfterTick(); vm.Navigate("College"); Settle(win);
        var page = (CollegeViewModel)vm.CurrentPage!;
        // The Top 25's five cards and their schools' names sit in the same control.
        Assert.True(win.GetVisualDescendants().OfType<WholeWords>().Count(x => x.IsEffectivelyVisible) >= 5);
        Assert.Empty(SplitWords(win));
        page.Tab = 2;
        var problems = new List<string>(); int codes = 0;
        foreach (var region in MadnessBracket.Regions)
        {
            page.BracketView = region; Settle(win);
            var board = win.GetVisualDescendants().OfType<Border>().First(b => b.Name == "RegionBracket");
            Assert.True(board.Classes.Contains("narrow"), "the bracket shows the schools' names here");
            var shown = board.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text).ToHashSet();
            foreach (var side in page.RegionRounds.SelectMany(r => r.Games).SelectMany(g => new[] { g.A, g.B }))
            {
                if (side.Team == null) { if (side.Name.Length > 0) Assert.Contains(side.Name, shown); continue; }
                Assert.Contains(side.Team.Abbreviation, shown); codes++;
            }
            problems.AddRange(SplitWords(win).Select(p => $"{region}: {p}"));
            if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } dir) { Directory.CreateDirectory(dir); win.CaptureRenderedFrame()?.Dispose(); using var f = win.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"b7-{region}.png")); }
        }
        Assert.True(codes >= 80, $"{codes} codes");
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    });

    [AvaloniaFact]
    public void A_long_name_in_a_narrow_place_keeps_its_words_whole()
    {
        var (league, world) = RealWorldData.NewWorld(231);
        var schools = world.College!.Programs.Select(t => t.City).Distinct().ToList();
        var men = league.Teams.SelectMany(t => t.Roster).ToList();
        var panel = new WrapPanel();
        foreach (var x in schools) panel.Children.Add(new WholeWords { Width = 60, Size = 12.5, Child = new TextBlock { Text = x, FontWeight = Avalonia.Media.FontWeight.Bold, TextWrapping = Avalonia.Media.TextWrapping.Wrap } });
        foreach (var p in men) panel.Children.Add(new WholeWords { Width = 81, Size = 14, Child = new PlayerLink { Player = p, Wrap = true, FontWeight = Avalonia.Media.FontWeight.Bold } });
        var plain = new TextBlock { Text = "Tennessee", Width = 60, FontSize = 12.5, FontWeight = Avalonia.Media.FontWeight.Bold, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        var window = new Window { Width = 1200, Height = 900, Content = new StackPanel { Children = { plain, panel } } };
        try
        {
            window.Show(); Settle(window);
            Assert.Equal(1, SplitWords(window).Count);   // the plain one: the check sees a split word
            var sizes = panel.Children.Cast<WholeWords>().Select(w => (w.Size, Now: w.Child!.GetValue(Avalonia.Controls.Documents.TextElement.FontSizeProperty))).ToList();
            Assert.Contains(sizes, x => x.Now < x.Size);
            Assert.Contains(sizes, x => x.Now == x.Size);
            var one = (WholeWords)panel.Children[0]; ((TextBlock)one.Child!).Text = "Massachusetts"; Settle(window);
            Assert.True(one.Child!.GetValue(Avalonia.Controls.Documents.TextElement.FontSizeProperty) < 12.5);   // new words, looked at again
            one.Width = 400; Settle(window);
            Assert.Equal(12.5, one.Child!.GetValue(Avalonia.Controls.Documents.TextElement.FontSizeProperty));   // room again: full size again
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void A_cup_tie_from_before_you_came_says_so_on_its_tile() => With(31, (_, w) => w[Hardwood.Core.World.UsaPyramid.Tier4].Clubs[0], (win, vm, s) =>
    {
        Play(s, () => s.Today >= new DateOnly(2026, 11, 25));
        var club = s.World[Hardwood.Core.World.UsaPyramid.Tier4].Clubs.First(t => t != s.HumanTeam && s.NationalCupNow!.Ties.Any(x => x.Played && x.Has(t.Id)));
        s.Job.Vacancies.Add(new Hardwood.Core.Jobs.Vacancy { TeamId = club.Id, Opened = s.Today, Status = "offered", DecideOn = s.Today.AddDays(7) });
        Assert.Null(s.AcceptOffer(club.Id));
        vm.AfterTick(); vm.Navigate("Schedule & Results"); Settle(win);
        var page = (ScheduleViewModel)vm.CurrentPage!;
        var tie = page.Games.First(g => g.Played && g.HasEvent); var game = page.Games.First(g => g.Played && !g.HasEvent);
        Assert.Equal("First round · before you came", tie.TileEvent);
        Assert.Equal("Before you came", game.TileFoot);
        Assert.StartsWith(ScheduleViewModel.NotCoachedText, tie.TileTip.Split('\n')[^1]);
        Assert.Contains(tie.Competition, tie.TileTip);
        // A league-phase night in Europe, or a college showcase, has no round to name: the event's own name stays.
        var abroad = new GameRow { Game = tie.Game with { Stage = "Regular season" }, Competition = "EuroLeague", BeforeYou = ScheduleViewModel.BeforeYouTile };
        Assert.Equal("EuroLeague · before you came", abroad.TileEvent);
        Assert.All(page.Games.Where(g => !g.Played && g.HasEvent), g => Assert.Equal(g.Competition, g.TileEvent));
        foreach (var words in new[] { tie.TileEvent, game.TileFoot })
        {
            var text = win.GetVisualDescendants().OfType<TextBlock>().First(t => t.IsEffectivelyVisible && t.Text == words);
            Assert.False(text.TextLayout.TextLines[0].HasCollapsed, words);
        }
        if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } dir) { win.CaptureRenderedFrame()?.Dispose(); using var f = win.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, "b7-tiles.png")); }
    });

    [AvaloniaFact]
    public void A_long_surname_is_whole_on_his_own_page() => With(231, (l, _) => l.Teams.First(t => t.Abbreviation == "SAS"), (win, vm, s) =>
    {
        foreach (var name in new[] { "Victor Wembanyama", "Sandro Mamukelashvili", "Shai Gilgeous-Alexander", "Giannis Antetokounmpo" })
        {
            vm.ShowPlayer(s.League.Teams.SelectMany(t => t.Roster).First(p => p.Name == name)); Settle(win);
            var title = win.GetVisualDescendants().OfType<TextBlock>().First(t => t.Name == "PlayerName" && t.IsEffectivelyVisible);
            Assert.Equal(name, title.Text);
            Assert.DoesNotContain(SplitWords(win), p => name.Contains(p.Split('"')[1].Split(' ')[^1]));
            Assert.InRange(title.FontSize, 26 * WholeWords.Least, 26);
        }
    });

    [Fact]
    public void The_first_branch_of_the_tree_is_told_in_one_letter()
    {
        var s = GameSession.NewGame(209, RealWorldData.NewWorld(209).Item2.College!.Programs.First(t => t.City == "Duke").Id, savePath: null);
        var cw = s.World.College!;
        var branch = new TreeBranch { Name = "Josh Kato", Program = "Washington State Cougars" };
        cw.MyCareer.Tree.Add(branch);
        s.PostCoachingLegacy(cw, new(), branch);
        var told = s.Inbox.Where(m => (m.Title + m.Body).Contains("Josh Kato")).ToList();
        Assert.Contains("first branch of your coaching tree", Assert.Single(told).Body);
        Assert.True(cw.MyCareer.Has("tree-1"));   // the milestone is still in his book
        s.PostCoachingLegacy(cw, new(), null);
        Assert.Single(s.Inbox, m => (m.Title + m.Body).Contains("Josh Kato"));
    }

    [Fact]
    public void A_man_out_for_a_year_comes_back_in_a_named_year()
    {
        Injury Hurt(DateOnly back) => new() { Name = "Achilles rupture", Occurred = new(2027, 5, 3), ReturnDate = back };
        var day = new DateOnly(2027, 5, 3);
        Assert.Equal($"{new DateOnly(2028, 5, 12):MMM d, yyyy}", Hurt(new(2028, 5, 12)).BackOn(day));
        Assert.Equal($"{new DateOnly(2027, 5, 12):MMM d}", Hurt(new(2027, 5, 12)).BackOn(day));
        Assert.Equal($"{new DateOnly(2028, 1, 10):MMM d, yyyy}", Hurt(new(2028, 1, 10)).BackOn(day));   // H1058 (run B9): "back Jan 10" in May read as last January
        Assert.Equal($"{new DateOnly(2027, 10, 20):MMM d}", Hurt(new(2027, 10, 20)).BackOn(day));
        Assert.Equal($"{new DateOnly(2028, 4, 20):MMM d}", Hurt(new(2028, 4, 20)).BackOn(new(2027, 11, 20)));   // next spring, from autumn: nothing else it could be
        Assert.Equal($"{new DateOnly(2028, 5, 12):MMM d}", Hurt(new(2028, 5, 12)).BackOn(new(2028, 4, 1)));   // a month to go: no year needed
    }

    /// <summary>Opt in (HW_SPLIT=1): every menu page of three careers in December at 1280 and 130%, for words split in the middle.</summary>
    [AvaloniaFact]
    public void Hunt_for_split_words()
    {
        if (Environment.GetEnvironmentVariable("HW_SPLIT") != "1") return;
        foreach (var (name, pick) in new (string, Func<League, Hardwood.Core.World.GameWorld, Team>)[] { ("NBA", (l, _) => l.Teams.First(t => t.Abbreviation == "MIN")), ("College", (_, w) => w.College!.Programs.First(t => t.City == "Duke")), ("Abroad", (_, w) => w.Competitions.SelectMany(c => c.Clubs).First(t => t.FullName.Contains("Žalgiris"))) })
            With(231, pick, (win, vm, s) =>
            {
                Play(s, () => s.Today >= new DateOnly(2026, 12, 20));
                vm.AfterTick();
                foreach (var nav in vm.Nav.Select(n => n.Name).ToList())
                {
                    if (vm.IsClosed(nav)) continue;
                    try { vm.Navigate(nav); } catch (Exception e) { _out.WriteLine($"{name} {nav}: {e.Message}"); continue; }
                    Settle(win);
                    var tabs = win.GetVisualDescendants().OfType<TabControl>().FirstOrDefault(t => t.IsEffectivelyVisible);
                    for (int i = 0; i < Math.Max(1, tabs?.ItemCount ?? 1); i++)
                    {
                        if (tabs != null) { if (tabs.ContainerFromIndex(i) is TabItem { IsVisible: false }) continue; tabs.SelectedIndex = i; Settle(win); }
                        foreach (var p in SplitWords(win)) _out.WriteLine($"{name} | {nav} #{i} | {p}");
                    }
                }
                foreach (var man in s.League.Teams.SelectMany(t => t.Roster).Concat(s.HumanTeam.Roster).Distinct().OrderByDescending(p => p.Name.Split(' ', '-').Max(x => x.Length)).ThenBy(p => p.Id).Take(12))
                {
                    vm.ShowPlayer(man); Settle(win);
                    foreach (var p in SplitWords(win)) _out.WriteLine($"{name} | page of {man.Name} | {p}");
                }
            });
    }
}
