using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Guide;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 569, K91 part 1: a college program that wins is asked for more (return to March, win a game there), the assistant says
/// when the booster fund covers a build, and the AD's weekly mood reads the conference table.</summary>
[Collection(SharedUiState.Name)]
public class Run569ProgramGoalsTests
{
    private readonly ITestOutputHelper _out;
    public Run569ProgramGoalsTests(ITestOutputHelper output) => _out = output;
    private static readonly Dictionary<int, PlayerSeasonStats> None = new();
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static GameSession Drake()
    {
        var probe = GameSession.NewGame(31, 1, null);
        return GameSession.NewGame(31, probe.World.College!.Programs.First(t => t.FullName.StartsWith("Drake", StringComparison.Ordinal)).Id, null);
    }

    private static Expectations Last(Team t, SeasonGoal goal, SeasonGoal achieved, int wins, int target = 16, MarchStep? march = null) =>
        new() { Season = 2026, Goal = goal, March = march, Achieved = achieved, Wins = wins, TargetWins = target, TeamId = t.Id, League = "college", Met = achieved >= goal };

    // ---- the goals

    [Fact]
    public void A_bid_raises_the_goal_a_step_at_a_time_and_a_miss_takes_it_back()
    {
        var s = Drake(); var t = s.HumanTeam; var ctx = s.ContextOf(t);
        t.Owner.Patience = 10; t.Owner.Ambition = 10;
        Expectations Next(Expectations was) => Board.NextExpectations(ctx, t, 2027, was, "college", 0, 0);
        string Text(Expectations e) => Board.GoalText(e, ctx);

        Assert.Equal(SeasonGoal.Develop, Board.SetExpectations(ctx, t, 2027).Goal);   // Drake's rank alone never asks for March
        // A bid that beat "build the program": be back.
        var back = Next(Last(t, SeasonGoal.Develop, SeasonGoal.Playoffs, 22));
        Assert.Equal((SeasonGoal.Playoffs, MarchStep.Return), (back.Goal, back.March!.Value));
        Assert.Equal("return to March Madness", Text(back));
        Assert.Equal("Return to March Madness", Board.GoalHeadline(back, ctx));
        Assert.Equal(Board.SetExpectations(ctx, t, 2027).TargetWins, back.TargetWins);   // the wins stay the rank's
        // Back again: win one there.
        var win = Next(Last(t, SeasonGoal.Playoffs, SeasonGoal.Playoffs, 21, 18, MarchStep.Return));
        Assert.Equal((SeasonGoal.Playoffs, MarchStep.WinAGame), (win.Goal, win.March!.Value));
        Assert.Equal("win a game in March Madness", Text(win));
        // A decent year out of it: be back; two, or a collapse: the rank's own goal, at what last season says.
        var miss = Next(Last(t, SeasonGoal.Playoffs, SeasonGoal.Develop, 16, 18, MarchStep.WinAGame));
        Assert.Equal((SeasonGoal.Playoffs, MarchStep.Return), (miss.Goal, miss.March!.Value));
        Assert.True(miss.Stretch);
        var twice = Next(Last(t, SeasonGoal.Playoffs, SeasonGoal.Develop, 13, 18, MarchStep.Return));
        Assert.Equal((SeasonGoal.Develop, (MarchStep?)null), (twice.Goal, twice.March));
        var fell = Next(Last(t, SeasonGoal.Playoffs, SeasonGoal.Develop, 7, 18, MarchStep.WinAGame));
        Assert.Equal((SeasonGoal.Develop, (MarchStep?)null), (fell.Goal, fell.March));
        Assert.True(fell.TargetWins <= 12, $"{fell.TargetWins}");
        // A bid stolen after a losing regular season asks for nothing more.
        var stolen = Next(Last(t, SeasonGoal.Develop, SeasonGoal.Playoffs, 12));
        Assert.Equal((SeasonGoal.Develop, (MarchStep?)null), (stolen.Goal, stolen.March));
        var again = Next(Last(t, SeasonGoal.Playoffs, SeasonGoal.Playoffs, 12, 18, MarchStep.Return));
        Assert.Equal(MarchStep.Return, again.March);   // nor does it raise a goal that was March already
        // Out in the First Four is a bid too.
        var four = Last(t, SeasonGoal.Develop, SeasonGoal.Develop, 22); four.InField = true;
        Assert.Equal(MarchStep.Return, Next(four).March);
        // The second look: a goal that had climbed to the Sweet 16 ends with a losing year; a good year without a bid asks to be back.
        var high = Last(t, SeasonGoal.SecondRound, SeasonGoal.Develop, 12, 17); high.Stretch = true;
        var down = Next(high);
        Assert.Equal((SeasonGoal.Develop, (MarchStep?)null, (bool?)null), (down.Goal, down.March, down.Stretch));
        Assert.True(down.TargetWins <= 15, $"{down.TargetWins}");
        var close = Last(t, SeasonGoal.Playoffs, SeasonGoal.Develop, 22, 17, MarchStep.Return); close.Stretch = true;
        var held = Next(close);
        Assert.Equal((SeasonGoal.Playoffs, (MarchStep?)MarchStep.Return, (bool?)true), (held.Goal, held.March, held.Stretch));
        // Another program's coach starts afresh.
        var other = Last(t, SeasonGoal.Playoffs, SeasonGoal.Playoffs, 21, 18, MarchStep.Return); other.TeamId = -1;
        Assert.Null(Next(other).March);
    }

    /// <summary>The review: the contender's rule (22 wins of 30) jumped from "return" to the Sweet 16, even after "win a game" was missed.</summary>
    [Fact]
    public void Twenty_two_wins_do_not_skip_the_step()
    {
        var s = Drake(); var t = s.HumanTeam; var ctx = s.ContextOf(t);
        t.Owner.Patience = 10; t.Owner.Ambition = 10;
        var job = new JobState { Confidence = 70, HiredSeason = 2020, Current = new Expectations { Season = 2026, Goal = SeasonGoal.Develop, TargetWins = 16, TeamId = t.Id, League = "college" } };
        var asked = new List<string>();
        // (wins, the round reached, games won in March): five good years.
        foreach (var (wins, round, won) in new[] { (22, 1, 0), (24, 1, 0), (24, 1, 0), (23, 2, 1), (22, 3, 2) })
        {
            int year = job.Current!.Season;
            var (_, body, _) = Board.SeasonReview(job, new Coach(), ctx, t, Board.Achieved(round), wins, 30 - wins, None, new DateOnly(year + 1, 4, 7), year,
                madnessRound: round, seed: 12, conferencePlace: 1, marchWins: won);
            _out.WriteLine(body);
            job.Current = Board.NextExpectations(ctx, t, year + 1, job.Current, "college", 0, 0);
            asked.Add(Board.GoalText(job.Current, ctx));
        }
        _out.WriteLine(string.Join(" / ", asked));
        Assert.Equal(new[] { "return to March Madness", "win a game in March Madness", "win a game in March Madness", "reach the Sweet 16" }, asked.Take(4));
    }

    [Fact]
    public void Missing_a_raised_goal_costs_no_more_than_no_progress()
    {
        var s = Drake(); var t = s.HumanTeam; var ctx = s.ContextOf(t); t.Owner.Patience = 3;
        double After(Expectations e)
        {
            var job = new JobState { Confidence = 60, HiredSeason = 2024, Current = e };
            Board.SeasonReview(job, new Coach(), ctx, t, SeasonGoal.Develop, 12, 18, None, new DateOnly(2028, 4, 3), 2027);
            return job.Confidence;
        }
        Expectations E(SeasonGoal g, MarchStep? m, bool? stretch) => new() { Season = 2027, Goal = g, March = m, Stretch = stretch, TargetWins = 16, TeamId = t.Id, League = "college" };
        Assert.Equal(After(E(SeasonGoal.Develop, null, null)), After(E(SeasonGoal.Playoffs, MarchStep.Return, true)));
        Assert.True(After(E(SeasonGoal.Playoffs, null, null)) < 52);   // the rank's own goal costs as before
    }

    [Fact]
    public void A_program_asked_for_the_sweet_16_keeps_that_goal()
    {
        var s = Drake(); var cw = s.World.College!;
        var t = cw.Programs.Where(p => p.Id != s.HumanTeam.Id).First(p => { p.Owner.Patience = 10; return Board.SetExpectations(s.ContextOf(p), p, 2027).Goal == SeasonGoal.SecondRound; });
        var e = Board.NextExpectations(s.ContextOf(t), t, 2027, Last(t, SeasonGoal.SecondRound, SeasonGoal.SecondRound, 24, 23), "college", 0, 0);
        Assert.True(e.Goal >= SeasonGoal.SecondRound);
        Assert.Null(e.March);
    }

    [Theory]
    [InlineData(1, 0, 12, false)]   // in the field, out at once
    [InlineData(1, 1, 16, true)]    // won in the First Four, then out
    [InlineData(2, 1, 9, true)]     // won in the Round of 64
    [InlineData(0, 0, 16, false)]   // lost in the First Four
    [InlineData(-1, 0, 0, false)]   // not in the field
    public void Win_a_game_there_is_met_by_a_win_there(int round, int wins, int seed, bool met)
    {
        var s = Drake(); var ctx = s.ContextOf(s.HumanTeam);
        var e = Last(s.HumanTeam, SeasonGoal.Playoffs, SeasonGoal.Develop, 18, 18, MarchStep.WinAGame);
        var achieved = Board.Achieved(round);
        Assert.Equal(met, Board.Judge(e, ctx, achieved, 18, 12, seed: seed, madnessRound: round, marchWins: wins).GoalMet);
        // "Return" asks only for the field, the First Four included.
        e.March = MarchStep.Return;
        Assert.Equal(round >= 0, Board.Judge(e, ctx, achieved, 18, 12, seed: seed, madnessRound: round, marchWins: wins).GoalMet);
    }

    [Fact]
    public void The_step_is_an_optional_field()
    {
        var plain = JsonSerializer.Serialize(new Expectations { Goal = SeasonGoal.Playoffs });
        Assert.DoesNotContain("March", plain); Assert.DoesNotContain("Stretch", plain); Assert.DoesNotContain("InField", plain);
        Assert.Null(JsonSerializer.Deserialize<Expectations>(plain)!.March);
        Assert.Equal(MarchStep.WinAGame, JsonSerializer.Deserialize<Expectations>(JsonSerializer.Serialize(new Expectations { March = MarchStep.WinAGame }))!.March);
    }

    // ---- the conference table

    [Fact]
    public void The_table_pulls_the_AD_down_when_the_record_alone_would_not()
    {
        var s = Drake(); var t = s.HumanTeam; var ctx = s.ContextOf(t);
        t.Owner.Patience = 10;
        JobState Job() => new() { Confidence = 88, HiredSeason = 2024, Current = new Expectations { Season = 2027, Goal = SeasonGoal.Develop, TargetWins = 16, TeamId = t.Id, League = "college" } };
        var last = new ConferenceRace("MVC", 11, 11, 1, 5, 2);   // the critic's January: 9-7, 1-5, eleventh
        var day = new DateOnly(2028, 1, 20);
        var before = Board.Outlook(Job(), ctx, t, 9, 7, None, day)!;
        var now = Board.Outlook(Job(), ctx, t, 9, 7, None, day, race: last)!;
        _out.WriteLine($"level {before.Level:0} -> {now.Level:0}: {string.Join(" | ", now.Drivers.Select(d => $"{d.Label} {d.Points:0.0} {d.Text}"))}");
        Assert.Equal(88, before.Level, 1);   // "on target": it held at 88
        Assert.InRange(now.Level, 45, 65);
        Assert.Contains(now.Drivers, d => d.Label == "Conference table" && d.Text == "11th of 11 in the MVC at 1-5; by prestige you're 2nd");
        // A place or two below par costs a little, not all the goodwill of a team on its target.
        var third = Board.Outlook(Job(), ctx, t, 16, 8, None, day, race: new ConferenceRace("SEC", 3, 16, 10, 4, 1))!;
        Assert.InRange(third.Level, 82, 87.5);
        var job = Job();
        Board.Weekly(job, ctx, t, 9, 7, None, day, 2027, race: last);
        Assert.InRange(job.Confidence, 80, 87);   // weeks, not a night
    }

    [Fact]
    public void The_table_counts_only_what_the_pace_has_not_taken()
    {
        ConferenceRace R(int place, int expected, int w, int l) => new("MVC", place, 11, w, l, expected);
        Assert.Equal(0, Board.ConferencePoints(R(11, 2, 0, 3), 0));     // three games say nothing
        Assert.Equal(0, Board.ConferencePoints(R(3, 2, 5, 3), 0));      // a place either way is on par
        Assert.Equal(0, Board.ConferencePoints(R(11, 10, 1, 9), 0));    // last where last belongs
        Assert.Equal(-Board.TableCost, Board.ConferencePoints(R(11, 2, 1, 9), 0));
        Assert.Equal(-10, Board.ConferencePoints(R(11, 2, 1, 9), -5));
        Assert.Equal(0, Board.ConferencePoints(R(11, 2, 1, 9), -20));   // already charged by the pace
        Assert.Equal(Board.TableCredit, Board.ConferencePoints(R(1, 9, 10, 0), -20));
    }

    // ---- the booster fund

    [Fact]
    public void The_assistant_says_when_the_fund_covers_a_build()
    {
        var s = Drake(); var t = s.HumanTeam; var progress = new GuideProgress { SeasonsPlayed = 1, DaysPlayed = 400 };
        GuideTask? Card() => Assistant.Tasks(s, GuideStage.Strategy, progress).FirstOrDefault(x => x.Key.StartsWith("fund-", StringComparison.Ordinal));
        for (int i = 0; i < 120 && FirstWeek.Owns(s, progress); i++) s.AdvanceDay();
        Assert.False(FirstWeek.Owns(s, progress));
        var books = s.MyProgramBooks;
        int arena = t.Money.Facilities.Arena.Level;
        books.Fund = ProgramBuilding.Cost(FacilityKind.Arena, arena);
        var card = Card();
        Assert.NotNull(card);
        _out.WriteLine($"{card!.Title} / {card.Detail}");
        Assert.Contains("arena", card.Title);
        Assert.Equal("Program", card.Page);
        Assert.False(card.NeedsYou);
        // Two days a phase, then quiet.
        int Shown() => Assistant.Advise(s, "Home", GuideLevel.StrategyOnly, progress).Tasks.Count(x => x.Key.StartsWith("fund-", StringComparison.Ordinal));
        int days = 0; for (int i = 0; i < 5; i++) { days += Shown(); s.AdvanceDay(); }
        Assert.Equal(2, days);
        // Too little for either, or a project under way: no card.
        books.Fund = 100_000; Assert.Null(Card());
        books.Fund = 20_000_000; books.Pending = FacilityKind.Practice; Assert.Null(Card());
        books.Pending = null; Assert.NotNull(Card());
        t.Money.Facilities.Arena.Level = 5;
        Assert.Contains("practice gym", Card()!.Title);
        t.Money.Facilities.Practice.Level = 5;
        Assert.Null(Card());
    }

    [Fact]
    public void Reading_the_fund_does_not_open_the_books()
    {
        var s = Drake(); var t = s.HumanTeam; double prestige = s.World.College!.Prestige[t.Id];
        Assert.False(t.Money.Program.Ready);
        var read = ProgramBuilding.Affordable(t, prestige);
        Assert.False(t.Money.Program.Ready);
        ProgramBuilding.Ensure(t, prestige);
        Assert.Equal(ProgramBuilding.Affordable(t, prestige), read);
    }

    // ---- the page

    [AvaloniaFact]
    public void The_program_page_shows_the_goal_and_the_table()
    {
        var s = Drake(); var cw = s.World.College!; var t = s.HumanTeam;
        int g = 0;
        while (g++ < 140 && (s.MyConferenceRace is not { } r || r.Wins + r.Losses < 8)) s.AdvanceDay();
        var race = s.MyConferenceRace!;
        Assert.Equal(cw.ConferenceRecord(t.Id), (race.Wins, race.Losses));
        // Put the program's prestige at the far end of where it stands, so the line shows whatever the season did.
        foreach (var o in cw.InConference(cw.ConferenceOf[t.Id]).Where(o => o != t)) cw.Prestige[o.Id] = race.Place > race.Of / 2 ? 10 : 90;
        s.Job.Current!.Goal = SeasonGoal.Playoffs; s.Job.Current.March = MarchStep.WinAGame; s.Job.Current.TargetWins = 12;
        race = s.MyConferenceRace!;
        _out.WriteLine(race.ToString());

        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        MainWindow? w = null;
        void Settle() { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } }
        try
        {
            var vm = new MainViewModel();
            w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            w.Show(); vm.AttachSession(s);
            foreach (var (width, scale) in new[] { (1480.0, 1.0), (1280, 1), (1280, 1.3) })
            {
                w.ApplyScale(scale); w.Width = width; w.Height = 900; Settle();
                foreach (var page in new[] { "Program", "Home" })
                {
                    vm.Navigate(page); Settle();
                    if (page == "Program")
                    {
                        var line = w.GetVisualDescendants().OfType<TextBlock>().Single(b => b.Name == "ConferenceTableLine");
                        Assert.True(line.IsEffectivelyVisible);
                        Assert.Contains($"{race.Wins}-{race.Losses}; by prestige you're", line.Text);
                        Assert.Contains(w.GetVisualDescendants().OfType<TextBlock>(), b => b.IsEffectivelyVisible && b.Text?.StartsWith("Win a game in March Madness", StringComparison.Ordinal) == true);
                    }
                    if (Dir is not { } dir) continue;
                    Directory.CreateDirectory(dir); w.CaptureRenderedFrame()?.Dispose();
                    using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run569-{page}-{width:0}-{scale * 100:0}.png"));
                }
            }
        }
        finally
        {
            w?.Close();
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }
}
