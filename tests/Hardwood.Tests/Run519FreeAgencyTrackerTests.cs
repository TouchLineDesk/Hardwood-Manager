using Avalonia.Headless;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;
using static Hardwood.Core.Season.FreeAgencyTracker;

namespace Hardwood.Tests;

/// <summary>
/// Run 519 (broadcast package item 5; Danny's canvas board "Free agency tracker"): the summer's top ten free agents as the market
/// opened, each with where he stands now, the headline deal as the AGREED card, and your wage room. Read from the career; the
/// class is saved so a reload mid-summer still knows who they were and where they came from.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run519FreeAgencyTrackerTests
{
    private readonly ITestOutputHelper _out;
    public Run519FreeAgencyTrackerTests(ITestOutputHelper output) => _out = output;

    private static Team Club(int id, string city) => new() { Id = id, City = city, Name = "Club", Abbreviation = city[..3].ToUpperInvariant(), Division = "D" };
    private static Player Man(int id, int ca, int pa = 0) => new() { Id = id, FirstName = "P", LastName = $"N{id}", CurrentAbility = ca, PotentialAbility = Math.Max(ca, pa), BirthDate = new DateOnly(1998, 1, 1) };

    [Fact]
    public void The_class_is_the_pools_best_ten_with_the_club_each_left()
    {
        var old = Club(3, "Oldtown");
        var pool = Enumerable.Range(1, 14).Select(i => Man(i, 100 + i)).ToList();
        pool.Add(Man(99, 114, 160));   // ties on ability go to the higher potential
        var c = Snap(2027, new DateOnly(2027, 7, 1), pool, p => p.Id % 2 == 0 ? old : null);
        Assert.Equal(ClassSize, c.Entries.Count);
        Assert.Equal(new[] { 99, 14, 13, 12, 11, 10, 9, 8, 7, 6 }, c.Entries.Select(e => e.PlayerId));
        Assert.Equal("Oldtown Club", c.Entries[1].LastClub);
        Assert.Equal(0, c.Entries[2].LastClubId);
        Assert.Equal("", c.Entries[2].LastClub);
    }

    [Fact]
    public void Each_man_reads_where_he_stands_and_the_card_is_yours_first_then_the_biggest_deal()
    {
        var me = Club(1, "Mine"); var old = Club(2, "Oldtown"); var other = Club(3, "Elsewhere");
        var men = Enumerable.Range(1, 5).Select(i => Man(i, 150 - i)).ToDictionary(p => p.Id);
        var c = new FreeAgencyClass(2027, new DateOnly(2027, 7, 1), men.Keys.Select(id => new FreeAgencyClassEntry(id, id == 4 ? me.Id : old.Id, id == 4 ? me.FullName : old.FullName)).ToList());
        men[1].Contract = new Contract { Salary = 40_000_000, Years = 4, StartSeason = 2027 };   // signed elsewhere
        men[2].Contract = new Contract { Salary = 20_000_000, Years = 2, StartSeason = 2027 };   // back to his club
        men[3].Contract = new Contract { Salary = 9_000_000, Years = 3, StartSeason = 2027 };    // yours
        men[5].Contract = new Contract { Salary = 5_000_000, Years = 2, StartSeason = 2025 };    // an old deal: no deal shown
        var clubs = new Dictionary<int, Team> { [1] = other, [2] = old, [3] = me, [5] = other };
        var b = Read(c, new DateOnly(2027, 7, 1), id => men.GetValueOrDefault(id), p => clubs.GetValueOrDefault(p.Id), _ => false, me, closed: false);
        Assert.Equal(new[] { Status.Signed, Status.ReSigned, Status.Yours, Status.Market, Status.Signed }, b.Rows.Select(r => r.Status));
        Assert.Equal("SIGNED · YOU", b.Rows[2].Chip);
        Assert.Equal("Club · $40M × 4 yrs", b.Rows[0].Line);   // the short name on the row
        Assert.True(b.Rows[3].LeftYou);
        Assert.Equal("Last with Mine Club", b.Rows[3].Line);
        Assert.False(b.Rows[4].HasDeal);
        Assert.Equal("Club", b.Rows[4].Line);
        Assert.Equal(4, b.Signed); Assert.Equal(1, b.OnMarket);
        // Your own signing takes the AGREED card over a bigger deal elsewhere.
        Assert.Same(b.Rows[2], b.Agreed);
        Assert.Equal("Leaves Oldtown Club. $9.0M × 3 yrs, No. 3 on the board.", AgreedLine(b.Agreed!));
        // Without yours, the biggest wage.
        var nobody = Read(c, new DateOnly(2027, 7, 1), id => men.GetValueOrDefault(id), p => clubs.GetValueOrDefault(p.Id), _ => false, Club(9, "Other"), closed: true);
        Assert.Same(nobody.Rows[0], nobody.Agreed);
        Assert.Equal("Leaves Oldtown Club. $40M × 4 yrs, the best free agent of the summer.", AgreedLine(nobody.Agreed!));
        Assert.Equal("Stays with Oldtown Club. $20M × 2 yrs, No. 2 on the board.", AgreedLine(nobody.Rows[1]));
        // Review (run 519): your own man back from the market stays, he doesn't leave you.
        var back = Read(c with { Entries = c.Entries.Select(e => e.PlayerId == 3 ? e with { LastClubId = me.Id, LastClub = me.FullName } : e).ToList() },
            new DateOnly(2027, 7, 1), id => men.GetValueOrDefault(id), p => clubs.GetValueOrDefault(p.Id), _ => false, me, closed: false);
        Assert.Equal("RE-SIGNED · YOU", back.Rows[2].Chip);
        Assert.True(CameBack(back.Rows[2]));
        Assert.Equal("Stays with Mine Club. $9.0M × 3 yrs, No. 3 on the board.", AgreedLine(back.Agreed!));
        // A retired man says so; a man the world no longer has drops off.
        var gone = Read(c, new DateOnly(2027, 7, 1), id => id == 2 ? null : men.GetValueOrDefault(id), p => clubs.GetValueOrDefault(p.Id), p => p.Id == 1, me, closed: false);
        Assert.Equal(4, gone.Rows.Count);
        Assert.Equal(Status.Retired, gone.Rows[0].Status);
        Assert.Equal(new[] { 1, 2, 3, 4 }, gone.Rows.Select(r => r.Rank));
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void A_real_summer_fills_the_board_keeps_it_through_a_reload_and_fits()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run519-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        bool oldMotion = FreeAgencyTrackerView.Motion;
        FreeAgencyTrackerView.Motion = false;
        var problems = new List<string>();
        MainWindow? window = null;
        try
        {
            // The finder's `nba-contender` career (seed 2026, San Antonio), to its first free agency.
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "SAS").Id, path);
            int guard = 0;
            while (s.Phase != SessionPhase.Offseason && guard++ < 3000) s.AdvanceDay();
            Assert.Null(s.FreeAgencyBoard());   // the market hasn't opened
            while (s.Offseason!.Phase < OffseasonPhase.FreeAgency && guard++ < 3100) s.AdvanceOffseason();
            Assert.Equal(OffseasonPhase.FreeAgency, s.Offseason.Phase);
            var b = Assert.IsType<Board>(s.FreeAgencyBoard());
            Assert.Equal(ClassSize, b.Rows.Count);
            Assert.True(b.Rows.Zip(b.Rows.Skip(1)).All(x => x.First.Player.CurrentAbility >= x.Second.Player.CurrentAbility));
            Assert.True(b.Signed > 0);
            Assert.All(b.Rows.Where(r => r.HasDeal), r => Assert.Equal(s.Offseason.Season + 1, r.Player.Contract!.StartSeason));
            foreach (var r in b.Rows) _out.WriteLine($"{r.Rank}. {r.Player.Name} ({r.Player.CurrentAbility}) from '{r.LastClub}': {r.Chip} {r.Line}");
            _out.WriteLine($"agreed: {b.Agreed?.Player.Name} {(b.Agreed is { } a ? AgreedLine(a) : "")} · {s.FreeAgencyRoomLine()}");

            // A reload mid-summer keeps the class and where each came from.
            s.SaveNow();
            var l = GameSession.Load(path);
            var lb = Assert.IsType<Board>(l.FreeAgencyBoard());
            Assert.Equal(b.Rows.Select(r => (r.Player.Id, r.LastClub, r.Status)), lb.Rows.Select(r => (r.Player.Id, r.LastClub, r.Status)));

            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(l);
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window!.UpdateLayout(); } }
            void Look(string name)
            {
                foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
                {
                    window!.Width = w; window.Height = w == 1480 ? 900 : 800;
                    UiScale.Set(scale);
                    Settle();
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{name} {w}/{scale} | {p}");
                    if (dir != null) { using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run519-{name}-{w}-{(int)(scale * 100)}.png")); }
                }
                UiScale.Set(1.0); window!.Width = 1480; window.Height = 900; Settle();
            }
            vm.Navigate("Offseason"); Settle();
            var off = Assert.IsType<OffseasonViewModel>(vm.CurrentPage);
            var tab = Assert.Single(off.Tabs, t => t.Label == "Free agency tracker");
            tab.Go.Execute(null); Settle();
            Assert.True(off.IsTracker);
            Assert.False(off.IsPage);
            Assert.Equal(5, off.TrackerLeft.Count); Assert.Equal(5, off.TrackerRight.Count);
            Assert.StartsWith($"HSN · {l.Offseason!.Season + 1} FREE AGENCY · JULY 1", off.TrackerKicker);
            Assert.Contains(" SIGNED · ", off.TrackerProgress);
            Assert.True(off.HasTrackerRoom);
            Assert.Equal(b.Agreed != null, off.HasAgreed);
            _out.WriteLine($"{off.TrackerKicker} | {off.TrackerProgress} | {off.TrackerRoom} {off.TrackerRoomLine} | {off.AgreedKicker} {off.AgreedName} {off.AgreedLine}");
            Look("open");
            // Run 528: the board was filled before its view was on screen, so its entrance is still owed; opening it plays it once.
            Assert.True(off.TrackerEntranceDue);
            off.Tabs.First(t => t.Label != "Free agency tracker").Go.Execute(null); Settle();
            FreeAgencyTrackerView.Motion = true; Settle();
            Assert.True(off.TrackerEntranceDue);   // hidden behind another tab: still owed
            off.Tabs.Single(t => t.Label == "Free agency tracker").Go.Execute(null); Settle();
            Assert.False(off.TrackerEntranceDue);
            FreeAgencyTrackerView.Motion = false;

            // The summer's close: the board stays until the new season, with the fill's signings in.
            l.AdvanceOffseason();
            if (l.Phase == SessionPhase.Offseason && l.FreeAgencyBoard() is { } closed)
                _out.WriteLine($"close: {closed.Signed} signed, {closed.OnMarket} on the market, closed={closed.Closed}");
        }
        finally
        {
            UiScale.Set(1.0);
            FreeAgencyTrackerView.Motion = oldMotion;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
        Assert.Empty(problems);
    }
}
