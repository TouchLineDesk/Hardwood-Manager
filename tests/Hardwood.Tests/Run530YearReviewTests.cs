using Avalonia;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 530, broadcast package item (6), your year in review (notebook note <c>danny-broadcast-graphics-dec22</c>): the season the
/// board has just reviewed, told from what the save keeps, on the Profile page until the next season starts.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run530YearReviewTests
{
    private readonly ITestOutputHelper _out;
    public Run530YearReviewTests(ITestOutputHelper o) => _out = o;

    private static string Text(YearReview y) => string.Join("\n", y.Cards.Select(c => $"[{c.Kicker}] {c.Big} | {c.Line} | {c.Small}"));

    [Theory]
    [InlineData("Margaret Bancroft is delighted: the team won the championship.", "DELIGHTED")]
    [InlineData("X is giving you another season, but expects much better. Consider this a final warning.", "FINAL WARNING")]
    [InlineData("X is pleased with the league title, but not with the EuroLeague season.", "PLEASED")]
    [InlineData("X expected more. The final warning stands.", "FINAL WARNING")]
    [InlineData("X accepts the result, but there is ground to make up.", "ACCEPTED")]
    [InlineData("X hasn't forgotten last season, and that bought you time. It won't happen twice.", "GIVEN TIME")]
    [InlineData("X has decided to make a change. You have been sacked.", "SACKED")]
    [InlineData("X shrugs.", null)]
    public void The_headline_is_the_verdicts_own_word(string verdict, string? big) => Assert.Equal(big, YearReview.WordFor(verdict));

    [Fact]
    public void Nothing_to_look_back_on_before_the_review()
    {
        var s = GameSession.NewGame(530, 1, null);
        Assert.False(YearReview.Ready(s));
        Assert.Null(YearReview.Build(s));
        for (int i = 0; i < 20; i++) s.AdvanceDay();
        Assert.Null(YearReview.Build(s));
    }

    [Avalonia.Headless.XUnit.AvaloniaTheory]
    [InlineData("OKC")]
    [InlineData("tier")]
    [InlineData("abroad")]
    [InlineData("college")]
    public void The_year_is_on_the_profile_page_from_the_review_to_the_next_season(string who)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run530-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        YearReviewBoard.Motion = false;
        var problems = new List<string>();
        MainWindow? window = null;
        var oldSink = Avalonia.Logging.Logger.Sink;
        var sink = new BugFinder.BindingSink();
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            Avalonia.Logging.Logger.Sink = sink;
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "2026";
            if (who == "abroad") start.PlayLeague = start.PlayLeagues.First(x => x.Contains("ACB") || x.Contains("Spain"));
            if (who == "tier") start.PlayLeague = start.PlayLeagues.First(x => x.Contains("American Basketball"));
            if (who == "college") start.PlayLeague = start.PlayLeagues.First(x => x.StartsWith("College"));
            start.SelectedTeam = start.Teams.FirstOrDefault(t => t.Team.Abbreviation == (who == "college" ? "UNC" : who)) ?? start.Teams[0];
            start.NewGame();
            var s = vm.Session!;
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
            if (dir != null) Directory.CreateDirectory(dir);
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window!.UpdateLayout(); } }
            ProfileViewModel Open()
            {
                vm.AfterTick(); vm.Navigate("Home"); vm.Navigate(MainViewModel.YearReviewPage); Settle();
                return Assert.IsType<ProfileViewModel>(vm.CurrentPage);
            }

            Assert.False(Open().HasYear);
            Assert.DoesNotContain(((ProfileViewModel)vm.CurrentPage!).Tabs, t => t.Label == MainViewModel.YearReviewPage);
            int guard = 0;
            // This case is about a champion's year. The season is played as it is (the page needs a defeat to show too); for the
            // playoffs the club is made unbeatable, rather than counted on to win its seeded world.
            bool lifted = who != "OKC";
            while (!s.ReviewedThisSeason && guard++ < 400)
            {
                s.AdvanceDay();
                if (lifted || s.Phase != SessionPhase.Postseason) continue;
                lifted = true;
                foreach (var man in s.HumanTeam.Roster) foreach (var a in AttrInfo.All) man.Attributes[a] = 20;
            }
            var first = YearReview.Build(s)!;
            _out.WriteLine($"{who}: reviewed {s.Today} {s.Phase}\n{Text(first)}");
            s.SaveNow();
            Assert.Equal(Text(first), Text(YearReview.Build(GameSession.Load(path))!));   // a reload tells the same year
            while (s.Phase != SessionPhase.Offseason && guard++ < 400) s.AdvanceDay();
            var y = YearReview.Build(s)!;
            _out.WriteLine($"{who}: summer {s.Today}\n{Text(y)}");

            // Every card, true to the season log and the games.
            var log = s.Coach.SeasonLog.Last();
            Assert.Equal(6, y.Cards.Count);
            Assert.Equal($"{log.Wins}–{log.Losses}", y[YearReview.Kind.Record]!.Big);
            Assert.Contains("at home", y[YearReview.Kind.Record]!.Small);
            string score(MyGame g) => g.Won ? $"{s.HumanTeam.Abbreviation} {g.Us}, {g.Opponent.Abbreviation} {g.Them}" : $"{g.Opponent.Abbreviation} {g.Them}, {s.HumanTeam.Abbreviation} {g.Us}";
            var games = s.MyGames().Where(g => g.Played).ToList();
            Assert.Contains(games, g => g.Won && score(g) == y[YearReview.Kind.Night]!.Big);
            Assert.Contains(games, g => !g.Won && score(g) == y[YearReview.Kind.Hurt]!.Big);
            Assert.All(y.Cards, c => { Assert.DoesNotContain("  ", c.Line + "|" + c.Small); Assert.NotEmpty(c.Line); });
            var review = s.Inbox.Last(m => m.Title == "Season review");
            Assert.Equal(MainViewModel.YearReviewPage, InboxRules.Link(s, review).page);
            Assert.StartsWith(y[YearReview.Kind.Board]!.Line, review.Body.Split('\n').First(l => l.StartsWith(s.HumanTeam.Owner.Name)));
            // Reading changes nothing, and a reload tells the same year.
            Assert.Equal(Text(y), Text(YearReview.Build(s)!));
            s.SaveNow();
            // A college save no longer holds the graduates' box lines, so a scorer may go unnamed there, never misnamed.
            string Told(YearReview r) => who == "college" ? string.Join("\n", r.Cards.Select(c => $"{c.Big} | {c.Line}")) : Text(r);
            var again = YearReview.Build(GameSession.Load(path))!;
            Assert.Equal(Told(y), Told(again));
            if (who == "college") foreach (var c in new[] { YearReview.Kind.Night, YearReview.Kind.Hurt }) { _out.WriteLine($"  reloaded {again[c]!.Small}"); Assert.All(again[c]!.Small.Split(". ", StringSplitOptions.RemoveEmptyEntries), x => Assert.Contains(x.TrimEnd('.'), y[c]!.Small)); }

            switch (who)
            {
                case "OKC":
                    Assert.Contains("Champions.", y[YearReview.Kind.Night]!.Line);
                    Assert.Contains("of the Finals.", y[YearReview.Kind.Night]!.Line);
                    Assert.Equal("DO IT AGAIN", y[YearReview.Kind.Next]!.Big);
                    // One of your best sold in the season is the one that hurt, with the night he came back at you.
                    var gone = games.Where(g => g.Result != null && g.Date.Month is 2 or 3 && g.Competition == s.League.Name).First();
                    var him = (gone.Result!.Home.Team == gone.Opponent ? gone.Result.Home : gone.Result.Away).Lines.Where(l => l.Points > 0).MaxBy(l => l.Points)!;
                    s.TransferLog.Add(new TransferRecord(gone.Date.AddDays(-10), him.Player.Id, him.Player.Name, s.HumanTeam.Id, s.HumanTeam.FullName, gone.Opponent.Id, gone.Opponent.FullName, 12_400_000, 2, 1));
                    var hurt = YearReview.Build(s)![YearReview.Kind.Hurt]!;
                    _out.WriteLine($"{hurt.Big} | {hurt.Line} | {hurt.Small}");
                    Assert.Equal(him.Player.Name.ToUpperInvariant(), hurt.Big);
                    Assert.Contains("$12.4", hurt.Line);
                    Assert.Matches(@"^He scored \d+ against you on ", hurt.Small);
                    s.TransferLog.RemoveAt(s.TransferLog.Count - 1);
                    // H1062 (bug run B9): sold to a club you never met again, the page crashed: "Sequence contains no elements".
                    var far = s.World.Competitions.First(c => c.Profile.Country == "Spain").Clubs[0];
                    Assert.DoesNotContain(games, g => g.Opponent == far);
                    s.TransferLog.Add(new TransferRecord(gone.Date.AddDays(-10), him.Player.Id, him.Player.Name, s.HumanTeam.Id, s.HumanTeam.FullName, far.Id, far.FullName, 12_400_000, 2, 1));
                    hurt = YearReview.Build(s)![YearReview.Kind.Hurt]!;
                    _out.WriteLine($"{hurt.Big} | {hurt.Line} | {hurt.Small}");
                    Assert.Contains($"Sold to {far.TheFullName} on ", hurt.Line);
                    Assert.Matches(@"^He was your .+\.$", hurt.Small);
                    Assert.True(Open().HasYear);   // and the page opens on it
                    s.TransferLog.RemoveAt(s.TransferLog.Count - 1);
                    break;
                case "tier":
                    // Review: a man bought late doesn't bring his old club's numbers; the card's line is his box scores for you.
                    var star = y[YearReview.Kind.Player]!.Who!;
                    var own = games.Where(g => g.Competition != NationalCup.Name).Select(g => (g.Result!.Home.Team == s.HumanTeam ? g.Result.Home : g.Result.Away).Lines.FirstOrDefault(l => l.Player == star && l.Seconds > 0)).OfType<Hardwood.Core.Engine.PlayerLine>().ToList();
                    Assert.StartsWith(own.Average(l => (double)l.Points).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " points", y[YearReview.Kind.Player]!.Line);
                    if (s.GoingDown()) Assert.Equal("COME BACK UP", y[YearReview.Kind.Next]!.Big);
                    break;
                case "college":
                    Assert.Equal("THE ATHLETIC DIRECTOR SAYS", y[YearReview.Kind.Board]!.Kicker);
                    // The same men, before the summer takes them off the roster and after.
                    Assert.Equal(first[YearReview.Kind.Next]!.Small.Split(": ")[1].Split(' ').Length, y[YearReview.Kind.Next]!.Small.Split(": ")[1].Split(' ').Length);
                    Assert.Contains(" graduated this summer: ", y[YearReview.Kind.Next]!.Small);
                    break;
            }
            // Without the message (deleted) the board's card reads the job itself.
            s.Inbox.Remove(review);
            var quiet = YearReview.Build(s)![YearReview.Kind.Board]!;
            Assert.True(quiet.Big is "GOAL MET" or "GOAL MISSED", quiet.Big);
            Assert.StartsWith("The goal was to ", quiet.Line);
            s.Inbox.Add(review);

            // On screen: every card at each size.
            var p = Open();
            Assert.True(p.HasYear && p.IsYear);
            Assert.True(p.YearDue);
            for (int i = 0; i < y.Cards.Count; i++)
            {
                Assert.Equal((i, y.Cards[i].Big), (p.YrIndex, p.YrBig));
                foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
                {
                    window.Width = w; window.Height = w == 1480 ? 900 : 800;
                    UiScale.Set(scale);
                    Settle();
                    foreach (var x in LayoutCheck.Scan(window)) problems.Add($"{who} {i} {w} {scale} | {x}");
                    Clear(window, problems, $"{who} {i} {w} {scale}");
                    if (dir != null) { using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run530-{who}-{i}-{w}-{scale * 100:0}.png")); }
                }
                UiScale.Set(1.0); window.Width = 1480; window.Height = 900; Settle();
                p.YrNextCommand.Execute(null); Settle();
            }
            Assert.Equal(0, p.YrIndex);   // Next goes round
            p.YrBackCommand.Execute(null); Assert.Equal(y.Cards.Count - 1, p.YrIndex);

            if (who == "abroad") Played(p, vm, Settle);

            // The show stays through the summer and goes with the new season.
            guard = 0;
            int season = s.League.Season;
            while (s.League.Season == season && guard++ < 40)
            {
                if (YearReview.Build(s) is { } later) { Assert.Equal(y[YearReview.Kind.Record], later[YearReview.Kind.Record]); Assert.DoesNotContain("runs out this summer.", later[YearReview.Kind.Next]!.Small); _out.WriteLine($"  {s.Today} {s.Offseason?.Phase}: {later[YearReview.Kind.Next]!.Small} | {later[YearReview.Kind.Player]!.Small}"); }
                else _out.WriteLine($"  {s.Today} {s.Offseason?.Phase}: gone");
                if (s.Offseason?.Phase == OffseasonPhase.ReSigning) foreach (var x in s.MyExpiring.ToList()) s.ReleaseExpiring(x);
                s.AdvanceOffseason();
            }
            p.Refresh(); Settle();
            Assert.False(p.HasYear);
            Assert.False(p.IsYear);
            Assert.DoesNotContain(p.Tabs, t => t.Label == MainViewModel.YearReviewPage);
        }
        finally
        {
            UiScale.Set(1.0);
            YearReviewBoard.Motion = false;
            Avalonia.Logging.Logger.Sink = oldSink;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            File.Delete(path);
            foreach (var x in problems) _out.WriteLine(x);
        }
        Assert.Empty(problems);
        Assert.Empty(sink.Errors);
    }

    [Fact]
    public void A_coach_sacked_at_his_review_keeps_his_cup_nights()
    {
        var s = GameSession.NewGame(2026, Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026).Item1.Teams.First(t => t.Abbreviation == "OKC").Id, null);
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && guard++ < 400) s.AdvanceDay();
        var cup = s.MyGames().Where(g => g.Competition == NationalCup.Name).ToList();
        Assert.NotEmpty(cup);
        var before = YearReview.Build(s)!;
        s.Fire();
        Assert.Empty(s.MyGames().Where(g => g.Competition == NationalCup.Name));
        var after = YearReview.Build(s)!;
        _out.WriteLine(Text(after));
        foreach (var k in new[] { YearReview.Kind.Record, YearReview.Kind.Night, YearReview.Kind.Hurt }) Assert.Equal(before[k], after[k]);
        // Every game counted, the cup's too: the only true "closest of your N defeats", and the cup itself when it was won.
        int lost = s.MyGames().Concat(cup).Count(g => g.Played && !g.Won);
        if (after[YearReview.Kind.Hurt]!.Line.StartsWith("Lost by")) Assert.Contains($"of your {lost} defeats", after[YearReview.Kind.Hurt]!.Line);
        Assert.Equal(s.League.NationalCup.Winners.Any(w => w.Season == s.League.Season && w.WinnerId == s.HumanTeam.Id), Text(after).Contains(NationalCup.Name));
        Assert.Equal("START AGAIN", after[YearReview.Kind.Next]!.Big);
        Assert.False(s.Employed);
    }

    /// <summary>The headline fits its row and the text stays clear of the buttons (a panel's overlaps aren't the layout scan's).</summary>
    private static void Clear(MainWindow window, List<string> problems, string where)
    {
        var board = window.GetVisualDescendants().OfType<YearReviewBoard>().Last();
        T Part<T>(string name) where T : Avalonia.Controls.Control => board.GetVisualDescendants().OfType<T>().First(c => c.Name == name);
        var panel = Part<Avalonia.Controls.Panel>("Board");
        Avalonia.Rect At(Avalonia.Controls.Control c) => new(c.TranslatePoint(default, panel)!.Value, c.Bounds.Size);
        var big = At(Part<Avalonia.Controls.TextBlock>("YrBigText"));
        if (big.Right > panel.Width - 38) problems.Add($"{where}: headline runs off ({big.Right:0} of {panel.Width})");
        var text = At(Part<Avalonia.Controls.StackPanel>("YrText")); var buttons = At(Part<Avalonia.Controls.StackPanel>("YrButtons")); var foot = At(Part<Avalonia.Controls.TextBlock>("YrFoot"));
        if (text.Bottom > buttons.Top) problems.Add($"{where}: text reaches the buttons ({text.Bottom:0} > {buttons.Top:0})");
        if (buttons.Intersects(foot)) problems.Add($"{where}: the buttons run into the footer");
    }

    /// <summary>The show starts once by itself when the tab is on screen, moves on, stops on the last card and starts again when asked.</summary>
    private static void Played(ProfileViewModel p, MainViewModel vm, Action settle)
    {
        vm.Navigate("Home"); settle();
        p.View = 0; p.YearDue = true; YearReviewBoard.Motion = true;
        vm.Navigate("Profile"); settle();
        Assert.False(p.YrPlaying);
        p.View = ProfileViewModel.YearTab; settle();
        Assert.True(p.YrPlaying); Assert.False(p.YearDue);
        p.YrBars[2].Go.Execute(null); settle();   // a press stops it
        Assert.False(p.YrPlaying); Assert.Equal(2, p.YrIndex);
        p.YrToggleCommand.Execute(null); settle();
        Assert.Equal("Pause", p.YrPlayText);
        for (int i = p.YrIndex; i < p.YrBars.Count - 1; i++) { p.YearTimeUp(); Assert.Equal(i + 1, p.YrIndex); Assert.True(p.YrPlaying); }
        p.YearTimeUp(); settle();
        Assert.False(p.YrPlaying); Assert.Equal("Play again", p.YrPlayText);
        p.YrToggleCommand.Execute(null); settle();
        Assert.True(p.YrPlaying); Assert.Equal(0, p.YrIndex);
        vm.Navigate("Home"); settle();   // leaving stops the clock
        Assert.False(p.YrPlaying);
        YearReviewBoard.Motion = false;
        vm.Navigate("Profile"); settle();
    }
}
