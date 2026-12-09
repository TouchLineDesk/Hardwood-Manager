using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Hardwood.Core.Season;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 382: the seventh bug-fix batch (H519 zone words mid-season, H518 a division read as a conference, H388 unread
/// mail that "needs you", H521 the channel's initials read as a team, H462 pale away numbers, H141 the chemistry tile).</summary>
[Collection(SharedUiState.Name)]
public class Run382BugBatchTests
{
    private readonly ITestOutputHelper _out;
    public Run382BugBatchTests(ITestOutputHelper o) => _out = o;

    private static (MainViewModel vm, MainWindow w) Open(GameSession s)
    {
        var vm = new MainViewModel(); vm.AttachSession(s);
        var w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
        w.Show();
        return (vm, w);
    }

    /// <summary>H519, H518: in December the table is a place, not a fate; and a division is named as a division.</summary>
    [AvaloniaFact]
    public void Mid_season_the_table_says_places_and_divisions()
    {
        var s = GameSession.NewGame(382, 1, null);
        while (s.Today < new DateOnly(2026, 12, 1)) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        Assert.True(HomeViewModel.TableOpen(s));
        var (vm, w) = Open(s);
        try
        {
            vm.Navigate("Home"); Dispatcher.UIThread.RunJobs();
            var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
            var tips = home.Stand.Select(r => r.ZoneTip).Where(t => t.Length > 0).ToList();
            _out.WriteLine(string.Join(" | ", tips.Distinct()));
            Assert.NotEmpty(tips);
            Assert.DoesNotContain(tips, t => t is "relegated" or "playoffs" or "promoted" or "division winner: promoted");
            Assert.Contains(tips, t => t.EndsWith("place", StringComparison.Ordinal));
            var record = home.Tiles.First(t => t.Key == "RECORD");
            _out.WriteLine(record.Sub);
            Assert.DoesNotContain("relegated", record.Sub);

            var other = s.League.Teams.First(t => t != s.HumanTeam);
            vm.ShowTeam(other); Dispatcher.UIThread.RunJobs();
            var team = Assert.IsType<TeamViewModel>(vm.CurrentPage);
            _out.WriteLine(team.StandingLine);
            Assert.Matches(@"^\d+(st|nd|rd|th) in the \w[\w ]* division \((East|West)\)", team.StandingLine);
        }
        finally { w.Close(); }
    }

    /// <summary>H519: once the regular season is over the words are the fate again.</summary>
    [Fact]
    public void The_table_closes_when_the_regular_season_ends()
    {
        var s = GameSession.NewGame(382, 1, null);
        int guard = 0;
        while (s.Phase == SessionPhase.Preseason || s.Phase == SessionPhase.RegularSeason)
        {
            foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
            s.AdvanceDay();
            if (++guard > 400) break;
        }
        Assert.False(HomeViewModel.TableOpen(s));
    }

    /// <summary>H388: unread mail doesn't hold the game, so the assistant doesn't say it "needs you".</summary>
    [Fact]
    public void Unread_mail_is_worth_reading_not_needing_you()
    {
        var s = GameSession.NewGame(382, 1, null);
        s.Post("A note from the owner", "Read when you can.", "Board");
        var progress = new Hardwood.Core.Guide.GuideProgress();
        var task = Hardwood.Core.Guide.Assistant.Tasks(s, Hardwood.Core.Guide.GuideStage.Experienced, progress).FirstOrDefault(t => t.Key.StartsWith("inbox-"));
        Assert.NotNull(task);
        Assert.Contains("worth reading", task!.Title);
        Assert.DoesNotContain("need", task.Title);
    }

    /// <summary>H521: the channel's bug and the strip's tag say TV.</summary>
    [Fact]
    public void A_channel_reads_as_a_channel()
    {
        Assert.Equal("BCC TV", BroadcastLook.AsChannel("BCC"));
        Assert.Equal("CCG TV", BroadcastLook.AsChannel("CCG TV"));
        Assert.Equal("", BroadcastLook.AsChannel(""));
    }

    /// <summary>H462: a silver trim on a white away shirt gives way to a dark number; a navy trim keeps its colour.</summary>
    [Fact]
    public void Away_numbers_read_on_a_white_shirt()
    {
        var white = Colors.White;
        Assert.Equal(Color.Parse("#14171C"), MatchCourt.AwayNumberOn(white, Color.Parse("#C4CED4")));
        var navy = Color.Parse("#0C2340");
        Assert.Equal(navy, MatchCourt.AwayNumberOn(white, navy));
    }
}
