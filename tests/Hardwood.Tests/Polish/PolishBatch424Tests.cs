using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>The polish batch of Dec 13 (hunt 73): a final warning stands through a season that missed again without failing
/// outright (H562); a board that never warned during the season warns before it sacks (H563); unread mail isn't NEEDS YOU
/// (H388); Staff &amp; Training's Profile always shows a change (H570); and the Lows H565, H553, H558, H559.</summary>
[Collection(SharedUiState.Name)]
public class PolishBatch424Tests
{
    private readonly ITestOutputHelper _out;
    public PolishBatch424Tests(ITestOutputHelper o) => _out = o;
    private static readonly Dictionary<int, PlayerSeasonStats> None = new();

    private static (LeagueContext gl, LeagueContext abroad, Team team) World(int patience)
    {
        var league = new WorldGenerator(new Rng(3)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        GameWorld.Generate(league, 3, Array.Empty<string>(), new DateOnly(2026, 10, 1));
        Board.EnsureOwnersAndCoaches(league, 3);
        var team = league.Teams.First();
        team.Owner.Patience = patience;
        return (new LeagueContext("NBA G League", league.Teams, 62, 16, false, null, -10, 2),
                new LeagueContext("LKL", league.Teams, 36, 8, false, null, -20, 1), team);
    }

    /// <summary>H562: the Aces were warned, went 31-31 against 38 in the rebuild year (not "failed": a .500 record), then 27-35
    /// and were kept with "Next season has to be better". The warning now stands through the .500 season, so 27-35 ends it.</summary>
    [Fact]
    public void A_final_warning_stands_through_a_season_that_missed_again()
    {
        var (gl, _, team) = World(patience: 19);
        var job = new JobState
        {
            Current = new Expectations { Season = 2027, Goal = SeasonGoal.Playoffs, TargetWins = 38 },
            Confidence = 38, HiredSeason = 2025, WarnedSeason = 2026, WarningLevel = 1, ProtectedSeason = 2027, ProtectedReason = "rebuild", RebuildUsed = true,
        };
        var (_, body1, sacked1) = Board.SeasonReview(job, new Coach(), gl, team, SeasonGoal.Develop, 31, 31, None, new DateOnly(2028, 5, 7), 2027);
        _out.WriteLine(body1);
        Assert.False(sacked1, body1);
        Assert.Contains("final warning stands", body1);
        Assert.Equal(2027, job.WarnedSeason);

        job.Current = new Expectations { Season = 2028, Goal = SeasonGoal.Playoffs, TargetWins = 37 };
        job.Confidence = 26; job.WarningLevel = 1;
        var (title2, body2, sacked2) = Board.SeasonReview(job, new Coach(), gl, team, SeasonGoal.Develop, 27, 35, None, new DateOnly(2029, 5, 7), 2028);
        _out.WriteLine(body2);
        Assert.True(sacked2, body2);
        Assert.Equal("You have been sacked", title2);
        Assert.Contains("gave you a final warning last season", body2);

        // The words sit before the confidence line.
        Assert.Equal("A. The final warning stands. Board confidence: 30/100.", Board.WarningStands("A. Board confidence: 30/100."));
    }

    /// <summary>H562's edge: a warned season that reached its win target lets the warning lapse, as before (run 319).</summary>
    [Fact]
    public void A_warned_season_on_target_still_lets_the_warning_lapse()
    {
        var (gl, _, team) = World(patience: 19);
        var job = new JobState { Current = new Expectations { Season = 2027, Goal = SeasonGoal.Playoffs, TargetWins = 31 }, Confidence = 30, HiredSeason = 2025, WarnedSeason = 2026 };
        var (_, body, sacked) = Board.SeasonReview(job, new Coach(), gl, team, SeasonGoal.Develop, 34, 28, None, new DateOnly(2028, 5, 7), 2027);
        Assert.False(sacked, body);
        Assert.DoesNotContain("final warning", body);

        // Review: a winning season short of a high target lets it lapse too (a clearly winning season is never the road to a sack).
        var won = new JobState { Current = new Expectations { Season = 2027, Goal = SeasonGoal.Title, TargetWins = 47 }, Confidence = 22, HiredSeason = 2025, WarnedSeason = 2026, WarningLevel = 1 };
        var (_, body2, sacked2) = Board.SeasonReview(won, new Coach(), gl, team, SeasonGoal.Develop, 38, 24, None, new DateOnly(2028, 5, 7), 2027);
        _out.WriteLine(body2);
        Assert.False(sacked2, body2);
        Assert.DoesNotContain("final warning stands", body2);
    }

    /// <summary>H563: Lietkabelis' owner was satisfied at 10-26, raised the goal and sacked at 10-26 with no warning between. With
    /// no warning during the season, the review warns first; once warned during the season, it can sack.</summary>
    [Fact]
    public void A_board_that_never_warned_this_season_warns_before_it_sacks()
    {
        var (_, abroad, team) = World(patience: 8);
        JobState Job(int level) => new()
        {
            Current = new Expectations { Season = 2027, Goal = SeasonGoal.Playoffs, TargetWins = 14 },
            Confidence = 12, SeasonStartConfidence = 68, SeasonStartSeason = 2027, HiredSeason = 2025, WarningLevel = level,
        };
        var quiet = Job(0);
        var (title, body, sacked) = Board.SeasonReview(quiet, new Coach(), abroad, team, SeasonGoal.Develop, 10, 26, None, new DateOnly(2028, 5, 8), 2027);
        _out.WriteLine(body);
        Assert.False(sacked, body);
        Assert.Equal("Season review", title);
        Assert.Contains("Consider this a final warning", body);
        Assert.DoesNotContain("What you did before this season", body);
        Assert.Equal(2027, quiet.WarnedSeason);

        var told = Job(2);
        var (_, body2, sacked2) = Board.SeasonReview(told, new Coach(), abroad, team, SeasonGoal.Develop, 10, 26, None, new DateOnly(2028, 5, 8), 2027);
        _out.WriteLine(body2);
        Assert.True(sacked2, body2);

        // Warned at the last review, no second warning: the next failed season ends it.
        var again = Job(0); again.WarnedSeason = 2026;
        Assert.True(Board.SeasonReview(again, new Coach(), abroad, team, SeasonGoal.Develop, 10, 26, None, new DateOnly(2028, 5, 8), 2027).sacked);
    }

    /// <summary>H388: unread mail is worth reading, not NEEDS YOU (the Inbox says "Nothing waiting on you").</summary>
    [Fact]
    public void Unread_mail_is_not_needs_you()
    {
        Assert.False(new Hardwood.Core.Guide.GuideTask("inbox-12", 22, "3 unread messages worth reading", "", "Inbox").NeedsYou);
        Assert.True(new Hardwood.Core.Guide.GuideTask("board-3", 12, "The board is losing patience", "", "Board").NeedsYou);
        Assert.False(new Hardwood.Core.Guide.GuideTask("scout-x", 30, "Next up", "", "Tactics").NeedsYou);
    }

    /// <summary>H565: a shared record names each holder with his own date.</summary>
    [Fact]
    public void A_shared_record_names_each_holder_with_his_date()
    {
        var shared = new RealMark { Value = 11, Holder = "Larry Kenon; Kendall Gill", When = "Dec 26, 1976; Apr 3, 1999" };
        Assert.Equal("Larry Kenon (Dec 26, 1976) and Kendall Gill (Apr 3, 1999)", shared.HolderWhen());
        Assert.Equal("Wilt Chamberlain (Mar 2, 1962)", new RealMark { Value = 100, Holder = "Wilt Chamberlain", When = "Mar 2, 1962" }.HolderWhen());
        Assert.Equal("A (1), B (2) and C (3)", new RealMark { Holder = "A; B; C", When = "1; 2; 3" }.HolderWhen());
    }

    /// <summary>H553: one point is "1 pt".</summary>
    [Fact]
    public void One_point_is_one_pt()
    {
        Assert.Equal("1 pt", Hardwood.Core.Presentation.GameCalls.Pts(1));
        Assert.Equal("0 pts", Hardwood.Core.Presentation.GameCalls.Pts(0));
        Assert.Equal("23 pts", Hardwood.Core.Presentation.GameCalls.Pts(23));
    }

    /// <summary>H558: a released player's bar names the club in full ("Memphis Hustle"), not the nickname.</summary>
    [Fact]
    public void The_release_bar_names_the_club_in_full()
    {
        var (probe, _) = RealWorldData.NewWorld(2026);
        var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, Path.Combine(Path.GetTempPath(), $"hw-424-{Guid.NewGuid():N}.hwsave"));
        var p = s.HumanTeam.Roster.OrderBy(x => x.CurrentAbility).First();
        s.Waive(p, ignoreMinimum: true);
        var why = s.WaiverBar(p);
        _out.WriteLine(why ?? "(none)");
        Assert.NotNull(why);
        Assert.Contains($"sign for {s.HumanTeam.FullName} again", why);
        Assert.Contains(s.Inbox, m => m.Body.Contains($"sign for {s.HumanTeam.FullName} again"));
    }

    /// <summary>H570 and H559: on Staff &amp; Training the picked man's row reads "Shown" and every pick moves the page; the
    /// Team page's HOME tile before any game says "no games played yet" once.</summary>
    [AvaloniaFact]
    public void Profile_on_the_staff_table_always_changes_what_you_see()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        try
        {
            var (probe, _) = RealWorldData.NewWorld(2026);
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "SAS").Id, Path.Combine(Path.GetTempPath(), $"hw-424-{Guid.NewGuid():N}.hwsave"));
            var vm = new MainViewModel();
            var window = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { window.UpdateLayout(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
            vm.Navigate("Staff & Training"); Settle();
            var st = Assert.IsType<StaffViewModel>(vm.CurrentPage);
            var first = st.Lines.First(l => l.Who != null && !l.Gold);
            Assert.Equal("Profile", first.Button);
            first.Go!.Execute(null); Settle();
            Assert.NotNull(st.SelectedOurs);
            Assert.Equal("Shown", st.Lines.First(l => l.Who == first.Who).Button);
            Assert.All(st.Lines.Where(l => l.Who != null && l.Who != first.Who && !l.Gold), l => Assert.Equal("Profile", l.Button));
            var pick = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "StaffPick");
            Assert.True(pick.IsEffectivelyVisible);

            // Another man: the label moves with the pick.
            var second = st.Lines.FirstOrDefault(l => l.Who != null && l.Who != first.Who && !l.Gold);
            if (second != null)
            {
                second.Go!.Execute(null); Settle();
                Assert.Equal("Shown", st.Lines.First(l => l.Who == second.Who).Button);
                Assert.Equal("Profile", st.Lines.First(l => l.Who == first.Who).Button);
                Assert.DoesNotContain("His panel is open", st.Lines.First(l => l.Who == first.Who).ButtonTip);
            }
            // A press on "Shown" closes the panel (the finder saw it change nothing).
            var open = st.Lines.First(l => l.Button == "Shown");
            open.Go!.Execute(null); Settle();
            Assert.Null(st.SelectedOurs);
            first.Go!.Execute(null); Settle();
            st.ClosePickCommand.Execute(null); Settle();
            Assert.All(st.Lines.Where(l => l.Who != null && !l.Gold), l => Assert.Equal("Profile", l.Button));

            vm.ShowTeam(s.HumanTeam); Settle();
            var team = Assert.IsType<TeamViewModel>(vm.CurrentPage);
            var home = team.Tiles.FirstOrDefault(t => t.Label == "HOME");
            if (home != null) { _out.WriteLine($"HOME {home.Value} · {home.Note}"); Assert.DoesNotContain("no games away yet", home.Note); }
            window.Close();
        }
        finally { AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
}
