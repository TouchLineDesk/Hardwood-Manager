using Hardwood.Core.College;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// Run 275, Danny in chat during the run: "remove a player from my recruiting board does nothing". My board lists everyone you've
/// offered as well as everyone on it, so "Board +/-" on an offered prospect cleared only his board flag and he stayed there as
/// "Offered", and the reply went into the next prospect's panel. Now removing him takes him off the board and withdraws an open offer
/// (his interest stays); a commitment to you stands; the button says what it will do; the reply shows above the board.
/// </summary>
[Collection(SharedUiState.Name)]   // it swaps AppSettings, app-wide state
public class Run275BoardRemoveTests
{
    private static GameSession Miami()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
        int id = world.College!.Programs.First(p => p.FullName.StartsWith("Miami (FL)")).Id;
        return GameSession.NewGame(2026, id, null);
    }

    [Fact]
    public void Removing_an_offered_prospect_takes_him_off_and_withdraws_the_offer()
    {
        var s = Miami();
        var c = s.TrailWorld!; var me = s.HumanTeam;
        var (p, r) = c.Fits(me, c.SeniorClass, want: 3)[0];
        Assert.Contains("on your board", s.BoardProspect(p));
        Assert.True(r.OnBoard);
        Assert.Contains("off your board.", s.BoardProspect(p));   // plain board: off, nothing else
        Assert.False(r.OnBoard);

        s.ScoutProspect(p); s.OfferProspect(p);
        Assert.True(r.Offered && r.OnBoard);
        double interest = r.Interest;
        var reply = s.BoardProspect(p);
        Assert.Contains("offer to him is withdrawn", reply);
        Assert.False(r.OnBoard); Assert.False(r.Offered);
        Assert.Equal(interest, r.Interest);                       // his interest stays
        Assert.Equal(me.Id, r.CourtedBy);

        // Review (High): pulling and re-offering doesn't farm interest.
        Assert.Contains("no new lift", s.OfferProspect(p));
        Assert.True(r.Offered);
        Assert.Equal(interest, r.Interest);
        s.BoardProspect(p);
        Assert.False(r.Offered);

        // Review (Medium): a starting-role promise can't be taken back, so he keeps the offer and his place.
        var (q, rq) = c.Fits(me, c.SeniorClass, want: 3)[1];
        s.ScoutProspect(q); s.OfferProspect(q); rq.Promised = true;
        Assert.Contains("can't be taken back", s.BoardProspect(q));
        Assert.True(rq.Offered && rq.OnBoard);

        // A prospect committed to you stays in your class.
        r.CommittedTo = me.Id; r.OnBoard = true;
        Assert.Contains("committed to you", s.BoardProspect(p));
        Assert.True(r.OnBoard); Assert.Equal(me.Id, r.CommittedTo);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void On_the_page_the_prospect_leaves_My_board_and_the_reply_shows_above_it()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            var s = Miami();
            var c = s.TrailWorld!; var me = s.HumanTeam;
            var fits = c.Fits(me, c.SeniorClass, want: 3);
            foreach (var (fp, _) in fits.Take(2)) { s.ScoutProspect(fp); s.OfferProspect(fp); }
            var p = fits[0].p;

            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
            window.Show();
            vm.AttachSession(s);
            var w = window;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            vm.Navigate("College"); Settle();
            var col = (CollegeViewModel)vm.CurrentPage!;
            col.TrailView = "My board"; Settle();
            col.SelectedTrail = col.TrailRows.First(x => x.Player == p); Settle();
            Assert.Equal("Offered", col.SelectedTrail!.Status);
            Assert.Equal("Remove from board", col.BoardTrailText);
            Assert.Contains("withdraws your scholarship offer", col.BoardTrailTip);

            col.BoardTrailCommand.Execute(null); Settle();
            Assert.DoesNotContain(col.TrailRows, x => x.Player == p);
            Assert.True(col.HasTrailBoardReply);
            Assert.Contains($"{p.Name} is off your board", col.TrailBoardReply);
            Assert.NotEqual(p, col.SelectedTrail?.Player);

            // Every other view: he reads Open and the button offers to add him back.
            col.TrailView = "All uncommitted"; Settle();
            Assert.False(col.HasTrailBoardReply);
            var row = col.TrailRows.First(x => x.Player == p);
            col.SelectedTrail = row; Settle();
            Assert.Equal("Open", row.Status);
            Assert.Equal("Add to board", col.BoardTrailText);

            // Review (Medium): a verbal commit elsewhere who holds your (flip) offer reads "Committed: City" but is on your
            // board, so the button offers to remove him; a commitment to you reads "In your class".
            var r2 = c.RecruitOf(fits[1].p)!;
            var other = c.Programs.First(t => t != me);
            r2.CommittedTo = other.Id; r2.FlipOffer = true;
            col.TrailView = "My board"; Settle();
            col.SelectedTrail = col.TrailRows.First(x => x.Player == fits[1].p); Settle();
            Assert.StartsWith("Committed:", col.SelectedTrail!.Status);
            Assert.Equal("Remove from board", col.BoardTrailText);
            r2.CommittedTo = me.Id; r2.FlipOffer = false;
            col.TrailView = "Committed to you"; Settle();
            col.SelectedTrail = col.TrailRows.First(x => x.Player == fits[1].p); Settle();
            Assert.Equal("In your class", col.BoardTrailText);
        }
        finally
        {
            window?.Close();
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
        }
    }
}
