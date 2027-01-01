using System.IO.Compression;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Guide;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Bug run B16: the small things after a season's last game, the summer's releases and the assistant's odd plans.</summary>
[Collection(SharedUiState.Name)]
public class BugRun16Tests
{
    private readonly ITestOutputHelper _out;
    public BugRun16Tests(ITestOutputHelper o) => _out = o;

    private static void WithSave(string fixture, Action<GameSession> test)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-b16-{Guid.NewGuid():N}.hwsave");
        try
        {
            using (var from = new GZipStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "SaveFixtures", fixture)), CompressionMode.Decompress))
            using (var to = File.Create(path)) from.CopyTo(to);
            test(GameSession.Load(path));
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); try { File.Delete(path); } catch (IOException) { } }
    }

    private static void OnScreen(GameSession s, Action<MainViewModel, MainWindow, Action> test)
    {
        var vm = new MainViewModel(); var win = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
        void Settle() { for (int i = 0; i < 4; i++) { Dispatcher.UIThread.RunJobs(); win.UpdateLayout(); } }
        try { win.Show(); vm.AttachSession(s); Settle(); test(vm, win, Settle); }
        finally { UiScale.Set(1.0); win.Close(); }
    }

    private static void Play(GameSession s, Func<bool> until, int most = 200)
    {
        for (int i = 0; i < most && !until(); i++) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        Assert.True(until());
    }

    private static void Shot(MainWindow win, string name)
    {
        if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is not { Length: > 0 } dir) return;
        using var f = win.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"b16-{name}.png"));
    }

    /// <summary>H1091: in the summer Transactions releases a man from a short squad, as the summer page does; in January it still wants the minimum.</summary>
    [AvaloniaFact]
    public void The_summer_lets_a_short_squad_release()
    {
        WithSave("career-summer-v0558.hwsave.gz", s => OnScreen(s, (vm, win, settle) =>
        {
            Assert.Equal(SessionPhase.Offseason, s.Phase);
            foreach (var p in s.HumanTeam.Roster.OrderBy(p => p.CurrentAbility).ToList())
                if (s.HumanTeam.Roster.Count > s.MyRosterMin) Assert.Null(s.Waive(p, ignoreMinimum: true));
            var tx = new TransactionsViewModel(vm); tx.Refresh();
            var row = tx.Ours.First(r => s.LoanOf(r.Player) == null);
            tx.Waive(row); Assert.True(tx.ConfirmingWaive, tx.WaiveStatus);
            tx.ConfirmWaive();
            Assert.Equal($"Released {row.Name}.", tx.WaiveStatus);
            Assert.DoesNotContain(row.Player, s.HumanTeam.Roster);
        }));
        WithSave("career-pro-v0558.hwsave.gz", s =>
        {
            Assert.True(s.RosterMinimumHolds);
            foreach (var p in s.HumanTeam.Roster.OrderBy(p => p.CurrentAbility).ToList())
                if (s.HumanTeam.Roster.Count > s.MyRosterMin) s.Waive(p);
            Assert.Contains("at least", s.Waive(s.HumanTeam.Roster.First(p => s.LoanOf(p) == null)));
        });
    }

    /// <summary>H1094 and H1095: the pre-game show opens the day before a playoff game, and a pro's Legacy tab has no row of college zeros.</summary>
    [AvaloniaFact]
    public void A_pro_coach_in_the_playoffs()
    {
        WithSave("career-pro-v0558.hwsave.gz", s =>
        {
            Play(s, () => s.Phase == SessionPhase.Postseason && s.NextMyGame == null && s.NextClubGame is { } g && g.Date > s.Today, 150);
            OnScreen(s, (vm, win, settle) =>
            {
                vm.ShowStudio(); settle();
                var show = Assert.IsType<StudioShowViewModel>(vm.CurrentPage);
                Assert.Contains(s.NextClubGame!.Opponent, new[] { show.Show.Home, show.Show.Away });
                Shot(win, "studio");
                vm.Navigate("Profile"); settle();
                var page = Assert.IsType<ProfileViewModel>(vm.CurrentPage);
                page.View = 3; page.Refresh(); settle();
                Assert.Empty(page.LegacyFacts);
                Assert.Contains(win.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text?.StartsWith("This list starts with a college job") == true);
                Assert.DoesNotContain(win.GetVisualDescendants().OfType<Border>(), b => b.Name == "HallCasePanel" && b.IsEffectivelyVisible);
                Shot(win, "legacy");
                Assert.StartsWith(s.PlayoffsReached >= Hardwood.Core.Jobs.SeasonGoal.Playoffs ? "1 trip " : "0 trips", page.Facts.Single(f => f.Key == "PLAYOFFS").Value);   // H1103
            });
        });
    }

    /// <summary>H1096, H1098 and K73: a college spring after the last game: no complaint about minutes, the same unhappy men in the tile and the list,
    /// and a clash in the locker room holds nothing.</summary>
    [AvaloniaFact]
    public void After_the_last_college_game()
    {
        WithSave("college-v0194.hwsave.gz", s =>
        {
            Player Upset()
            {
                var p = s.HumanTeam.Roster.First(x => !s.World.College!.FinalYear(s.HumanTeam).Contains(x));
                p.Morale = 10; p.UnhappyWeeks = 30; p.ComplaintStage = 1; p.BoostUntil = null; p.BoostReason = null; return p;
            }
            bool Told(Player p) => s.Inbox.Any(m => m.Title == $"{p.Name} takes it to the dressing room" && m.Date >= s.Today.AddDays(-8));
            var early = Upset();
            for (int i = 0; i < 7; i++) s.AdvanceDay();
            Assert.True(Told(early));   // in January he does

            var clash = new PendingDecision { Kind = "locker", Topic = "feud", Title = "Locker room: a clash", Text = "Two men clash.", Options = new() { new() { Label = "Talk", Hint = "-" } } };
            void Ask()
            {
                clash.Id = s.Media.NextId++; clash.TeamId = s.HumanTeam.Id; clash.Created = s.Today; clash.Expires = s.Today.AddDays(7); clash.Chosen = null;
                clash.MessageId = s.Inbox.Max(m => m.Id); s.Media.Decisions.Add(clash);
            }
            Ask(); Assert.Contains(clash, s.WaitingQuestions()); s.Media.Decisions.Remove(clash);

            Play(s, () => s.MyGamesDone);
            Assert.Null(s.World.College!.Season.ChampionId);   // out of March, the final still to come: where the clash held the game
            Ask(); Assert.DoesNotContain(clash, s.WaitingQuestions()); s.Media.Decisions.Remove(clash);
            Play(s, () => s.World.College!.Season.ChampionId != null);
            Ask();
            Assert.Contains(clash, s.OpenDecisions);
            Assert.DoesNotContain(clash, s.WaitingQuestions());
            Assert.DoesNotContain(Assistant.Tasks(s, GuideStage.Strategy, new GuideProgress()), t => t.Title == clash.Title);
            Assert.False(InboxRules.IsQuestion(s, s.Inbox.First(m => m.Id == clash.MessageId)));
            s.Media.Decisions.Remove(clash);

            var late = Upset();
            for (int i = 0; i < 7; i++) s.AdvanceDay();
            Assert.False(Told(late));

            var senior = s.HumanTeam.Roster.First(s.CollegeCareerOver);
            senior.Morale = 20;
            OnScreen(s, (vm, win, settle) =>
            {
                vm.Navigate("Squad"); settle();
                var squad = Assert.IsType<SquadViewModel>(vm.CurrentPage);
                var unsettled = squad.Lanes.FirstOrDefault(l => l.Title.StartsWith("Unsettled"));
                var tile = squad.Header.Tiles.First(t => t.Key == "UNHAPPY");
                Assert.Equal(tile.Value, (unsettled?.Rows.Count ?? 0).ToString());
                Assert.DoesNotContain(squad.Lanes.Where(l => !l.Title.StartsWith("Leaving")).SelectMany(l => l.Rows), r => r.Player == senior);
                Assert.Contains(squad.Lanes.Single(l => l.Title.StartsWith("Leaving")).Rows, r => r.Player == senior);
                Assert.Equal(s.HumanTeam.Roster.Count, squad.Lanes.Sum(l => l.Rows.Count));
                Assert.DoesNotContain("before it spreads", unsettled?.Note ?? "");
                Shot(win, "morale");
                s.HumanTeam.Roster.First(p => !s.CollegeCareerOver(p)).Morale = 10;
                Assert.DoesNotContain(Assistant.Tasks(s, GuideStage.Strategy, new GuideProgress()), t => t.Key.StartsWith("morale-"));
            });
        });
    }

    /// <summary>H1097: "his first 32 college games" was one season, of a man who was a sophomore before the career began.</summary>
    [Theory]
    [InlineData(1, "in 32 games last season", "first 32")]
    [InlineData(2, "in 32 games over the last two seasons", "first 32")]
    [InlineData(3, "over his first 32 college games", "last season")]
    public void A_breakout_says_what_the_game_knows(int seasons, string says, string not)
    {
        var (_, world) = RealWorldData.NewWorld(16);
        var t = world.College!.Programs[0]; var p = t.Roster[0];
        var st = new Hardwood.Core.World.StatLine { TeamId = t.Id, G = 20, Gs = 20, Pts = 400, Min = 600 };
        var body = PlayerStories.InSeason(p, t, st, new ClassYear(4, "", "", true), null, false, false, 32, 170, seasons).Single(x => x.Key == "breakout").Body;
        Assert.Contains(says, body); Assert.DoesNotContain(not, body); Assert.Contains("5.3 points", body);
    }

    /// <summary>H894: when the assistant's system is a star or more below the best on his own page, the banner names the better one.</summary>
    [AvaloniaFact]
    public void The_banner_says_when_another_system_suits_them_better()
    {
        var (_, world) = RealWorldData.NewWorld(2026);
        var s = GameSession.NewGame(2026, world.College!.Programs.First(t => t.FullName.Contains("Detroit Mercy")).Id, null);
        foreach (var x in s.HumanTeam.Staff) x.Coaching = 1;   // he gets more than half of his calls wrong, whatever the seed
        s.HandOverGames();
        int odd = 0, fine = 0;
        OnScreen(s, (vm, win, settle) =>
        {
            for (int i = 0; i < 90 && (odd < 2 || fine < 2); i++)
            {
                vm.Navigate("Tactics"); settle();
                var t = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
                double best = t.SystemCards.Max(c => c.Stars), his = t.SystemCards.Single(c => c.Selected).Stars;
                bool says = t.AssistantBannerLine.Contains("suits these players better");
                Assert.Equal(best - his >= 1 - 1e-9, says);
                if (says)
                {
                    Assert.Contains(t.SystemCards.First(c => c.Stars == best).Name + " suits", t.AssistantBannerLine);
                    if (odd++ == 0) { _out.WriteLine($"{s.Today}: {t.AssistantBannerLine}"); Shot(win, "banner"); }
                }
                else fine++;
                foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
                s.AdvanceDay(); vm.Navigate("Home");
            }
        });
        Assert.True(odd > 0, $"{odd} odd, {fine} fine");
    }

    /// <summary>H1099: on a narrow page the date line and the title keep clear of the countdown, and no banner leaves no hole.</summary>
    [AvaloniaFact]
    public void The_narrow_bubble_board_has_room_for_its_date()
    {
        var (_, world) = RealWorldData.NewWorld(9);
        var s = GameSession.NewGame(9, world.College!.Programs.First(t => t.FullName.Contains("William & Mary")).Id, null);
        bool motion = BubbleWatchView.Motion; BubbleWatchView.Motion = false;
        try
        {
            OnScreen(s, (vm, win, settle) =>
            {
                win.Width = 1280; win.Height = 800; UiScale.Set(1.3); settle();
                vm.Navigate(MainViewModel.BubbleWatchPage); settle();
                var v = win.GetVisualDescendants().OfType<BubbleWatchView>().Single(x => x.IsEffectivelyVisible);
                Assert.True(v.Narrow);
                T Named<T>(string n) where T : Control => v.GetVisualDescendants().OfType<T>().First(c => c.Name == n);
                var board = Named<Canvas>("Board");
                Avalonia.Rect At(Control c) => new(c.TranslatePoint(default, board)!.Value, c.Bounds.Size);
                var days = At(Named<Border>("BwDays")); var kicker = At(Named<TextBlock>("BwKicker")); var head = At(Named<StackPanel>("BwHead")); var body = At(Named<Border>("Body"));
                var title = Named<StackPanel>("BwHead").Children.OfType<TextBlock>().Last();
                _out.WriteLine($"{((BubbleWatchViewModel)v.DataContext!).Kicker}: kicker {kicker}, days {days}, head {head}, body {body}");
                Assert.True(days.Top >= kicker.Bottom, "the countdown is beside the date line");
                Assert.True(title.TranslatePoint(default, board)!.Value.X + title.TextLayout.Width + 12 <= days.Left, "the title reaches the countdown");
                Assert.InRange(body.Top - Math.Max(days.Bottom, head.Bottom), 4, 30);
                Shot(win, "bubble");
                var banner = Named<Border>("BwBanner"); double top = body.Top;
                banner.SetCurrentValue(Visual.IsVisibleProperty, true); settle();
                Assert.True(At(banner).Top >= days.Bottom && At(Named<Border>("Body")).Top >= At(banner).Bottom, "the banner has no room");
                banner.SetCurrentValue(Visual.IsVisibleProperty, false); settle();
                Assert.Equal(top, At(Named<Border>("Body")).Top);
                UiScale.Set(1.0); win.Width = 1480; settle();
                Assert.False(v.Narrow);
                Assert.Equal((44.0, 172.0, 720.0), (At(Named<Border>("BwDays")).Top, At(Named<Border>("Body")).Top, board.Height));
                win.Width = 1280; UiScale.Set(1.3); settle();
                // H1100: the Development view's last columns are on the page at this size.
                vm.Navigate("Roster"); settle();
                ((RosterViewModel)vm.CurrentPage!).PickView("Development"); settle();
                Shot(win, "development");
                var grid = win.GetVisualDescendants().OfType<DataGrid>().First(g => g.IsEffectivelyVisible);
                foreach (var h in grid.GetVisualDescendants().OfType<DataGridColumnHeader>().Where(h => h.IsEffectivelyVisible && h.Content as string == "ROOM TO GROW"))
                    Assert.True(h.TranslatePoint(new(h.Bounds.Width, 0), grid)!.Value.X <= grid.Bounds.Width + 1, "ROOM TO GROW is cut");
            });
        }
        finally { BubbleWatchView.Motion = motion; }
    }
}
