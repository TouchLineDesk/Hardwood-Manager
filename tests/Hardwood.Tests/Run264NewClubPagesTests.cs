using Hardwood.Core.Jobs;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// Run 264 (bug hunt H274, Medium; H277, Medium, seen 3×). After a new job the Roster page opened on the old club (finder
/// `fired` 31: "Dallas Mavericks" on the first day at Indiana, "Indiana Pacers" on the first day at Portland City), because
/// the shell keeps each page it builds and the Roster keeps the club it was built for. And the other clubs' offers sat in
/// the inbox under the Welcome as if they were still open ("Job offer: Leuven Bears" the day after taking Portland City).
/// Now a change of club rebuilds the kept pages, the Roster says when it shows another club (with a way back), and the
/// offers that lapsed say so.
/// </summary>
[Collection(SharedUiState.Name)]   // it swaps AppSettings, app-wide state
public class Run264NewClubPagesTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void H274_after_a_new_job_the_Roster_opens_on_the_new_club_and_H277_the_other_offers_lapse()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run264-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        try
        {
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "DAL").Id, path);
            var dal = s.HumanTeam;
            var vm = new MainViewModel();
            var window = new MainWindow { DataContext = vm, Width = 1280, Height = 860 };
            window.Show();
            vm.AttachSession(s);

            // Your own club: no "viewing" line and no way-back button.
            vm.Navigate("Roster");
            var roster = Assert.IsType<RosterViewModel>(vm.CurrentPage);
            Assert.Same(dal, roster.Team);
            Assert.False(roster.ViewingOther);
            Assert.Equal("", roster.Summary);

            // Another club: the page says so, and the button brings yours back.
            var bos = s.League.Teams.First(t => t.Abbreviation == "BOS");
            roster.Team = bos;
            Assert.True(roster.ViewingOther);
            Assert.StartsWith($"Viewing {bos.TheFullName}, not your club · ", roster.Summary);
            Assert.Equal("Back to my club", roster.BackToMineText);
            roster.BackToMineCommand.Execute(null);
            Assert.Same(dal, roster.Team);
            Assert.False(roster.ViewingOther);

            // Sacked, two offers come in; you take Indiana while still on the Roster page.
            s.Fire();
            vm.AfterTick();
            // Review (PR #334): out of work, the old club isn't "my club", so no way-back button or "not your club" line.
            roster.Team = bos;
            Assert.False(roster.ViewingOther);
            Assert.DoesNotContain("not your club", roster.Summary);
            roster.Team = dal;
            var nykEarly = s.League.Teams.First(t => t.Abbreviation == "NYK");
            s.Post($"Job offer: {nykEarly.FullName}", "An earlier offer from the same search, answered or expired.", "Board");
            var ind = s.League.Teams.First(t => t.Abbreviation == "IND");
            var nyk = s.League.Teams.First(t => t.Abbreviation == "NYK");
            foreach (var t in new[] { ind, nyk })
            {
                s.Job.Vacancies.Add(new Vacancy { TeamId = t.Id, Opened = s.Today, Status = "offered", DecideOn = s.Today.AddDays(7) });
                s.Post($"Job offer: {t.FullName}", $"{t.Owner.Name} wants you as head coach of {t.TheFullName}. Accept or decline on the Board page within a week.", "Board");
            }
            vm.Navigate("Roster");
            var before = vm.CurrentPage;
            Assert.Null(s.AcceptOffer(ind.Id));
            vm.AfterTick();

            var now = Assert.IsType<RosterViewModel>(vm.CurrentPage);
            Assert.NotSame(before, now);                       // rebuilt for the new club
            Assert.Same(ind, now.Team);
            Assert.Contains(ind, now.Teams);
            Assert.Equal("", now.Summary);
            Assert.All(now.Rows, r => Assert.Equal(ind.Id, r.Player.TeamId));
            Assert.Same(now, vm.Page("Roster"));
            Assert.NotSame(before, vm.Page("Roster"));

            // H277: the Knicks' offer lapsed and says so; Indiana's (the one you took) is unchanged.
            // Review (PR #334): the Knicks' older message from the same search keeps its words; only the newest lapses.
            Assert.Single(s.Inbox, m => m.Title == $"Job offer: {nyk.FullName}" && m.Body.StartsWith("An earlier offer"));
            var knicks = s.Inbox.Single(m => m.Title.StartsWith($"Job offer: {nyk.FullName}") && !m.Body.Contains("An earlier offer"));
            Assert.Equal($"Job offer: {nyk.FullName}{GameSession.LapsedSuffix}", knicks.Title);
            Assert.StartsWith($"Lapsed: you took the job at {ind.TheFullName} on ", knicks.Body);
            Assert.True(knicks.Read);
            Assert.Equal($"Job offer: {ind.FullName}", s.Inbox.Single(m => m.Title.StartsWith($"Job offer: {ind.FullName}")).Title);

            // Taking a job from the Board keeps the Board page itself, so its "You have a new job." line stays.
            s.Fire();
            vm.AfterTick();
            var mia = s.League.Teams.First(t => t.Abbreviation == "MIA");
            s.Job.Vacancies.Add(new Vacancy { TeamId = mia.Id, Opened = s.Today, Status = "offered", DecideOn = s.Today.AddDays(7) });
            vm.Navigate("Board");
            var board = vm.CurrentPage;
            Assert.Null(s.AcceptOffer(mia.Id));
            vm.AfterTick();
            Assert.Same(board, vm.CurrentPage);
            Assert.Same(board, vm.Page("Board"));
            Assert.Same(mia, Assert.IsType<RosterViewModel>(vm.Page("Roster")).Team);

            // An offer from an earlier job search keeps its words: the Knicks' message isn't lapsed twice.
            Assert.Single(s.Inbox, m => m.Title == $"Job offer: {nyk.FullName}{GameSession.LapsedSuffix}");
            window.Close();
        }
        finally
        {
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*")) File.Delete(f);
            foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileNameWithoutExtension(path) + ".bak*")) File.Delete(f);
        }
    }
}
