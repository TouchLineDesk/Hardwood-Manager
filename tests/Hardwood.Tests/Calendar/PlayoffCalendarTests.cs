using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Calendar;

/// <summary>
/// S1 (run 469, Danny's USA depth plan `danny-usa-depth-dec17`): the top league's playoffs have a calendar. A day off between
/// a series' games (a travel day before Game 3), a round waits for the round that feeds it plus a day off, and the Finals
/// open three weeks before draft night, so the season ends in mid-June ("there is no way a team can play 21 games in 21 days").
/// </summary>
public class PlayoffCalendarTests
{
    private readonly ITestOutputHelper _out;
    public PlayoffCalendarTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void The_rhythm_is_the_real_one_and_the_Finals_open_three_weeks_before_draft_night()
    {
        int[] Days(int wins, bool finals) { var d = new List<int> { 0 }; for (int g = 1; g < wins * 2 - 1; g++) d.Add(d[^1] + PlayoffCalendar.DaysAfter(g, wins, finals)); return d.ToArray(); }
        Assert.Equal(new[] { 0, 2, 5, 7, 9, 11, 13 }, Days(4, false));
        Assert.Equal(new[] { 0, 3, 6, 8, 11, 14, 17 }, Days(4, true));
        Assert.Equal(new[] { 0, 2, 4 }, Days(2, false));
        foreach (int y in new[] { 2027, 2028, 2029, 2030, 2031 })
        {
            var open = PlayoffCalendar.FinalsOpen(y);
            Assert.Equal(DayOfWeek.Thursday, open.DayOfWeek);
            Assert.InRange(open, new DateOnly(y, 5, 31), new DateOnly(y, 6, 6));
            Assert.True(open.AddDays(17) < SummerCalendar.DraftNight(y));   // a Game 7 is before draft night
        }
    }

    /// <summary>Every club's playoff nights from a finished bracket.</summary>
    private static Dictionary<Team, List<DateOnly>> NightsByClub(IEnumerable<Series> series)
    {
        var map = new Dictionary<Team, List<DateOnly>>();
        foreach (var s in series)
        foreach (var g in s.Games)
        foreach (var t in new[] { g.Home.Team, g.Away.Team })
        {
            if (!map.TryGetValue(t, out var l)) map[t] = l = new();
            l.Add(g.Date!.Value);
        }
        foreach (var l in map.Values) l.Sort();
        return map;
    }

    private static void AssertRested(Dictionary<Team, List<DateOnly>> nights)
    {
        foreach (var (t, l) in nights)
        {
            for (int i = 1; i < l.Count; i++)
                Assert.True(l[i].DayNumber - l[i - 1].DayNumber >= 2, $"{t.Abbreviation} played {l[i - 1]} and {l[i]}");
            // Danny's limit: at most three games in any five days.
            for (int i = 3; i < l.Count; i++)
                Assert.True(l[i].DayNumber - l[i - 3].DayNumber >= 5, $"{t.Abbreviation}: four games {l[i - 3]}..{l[i]}");
        }
    }

    [Theory]
    [InlineData(2026UL)]
    [InlineData(77UL)]
    public void A_real_world_postseason_rests_every_club_and_ends_in_mid_June(ulong seed)
    {
        var w = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026).League;
        var s = GameSession.NewGame(seed, w.Teams.First(t => t.Abbreviation == "BOS").Id, null);
        int guard = 0;
        while (s.Phase != SessionPhase.Postseason && guard++ < 400) s.AdvanceDay();
        Assert.Equal(SessionPhase.Postseason, s.Phase);
        var ended = s.Schedule.Max(g => g.Date);
        var ps = s.Postseason!;
        Assert.True(ps.Dated);
        Assert.All(ps.Series, x => Assert.Equal(ended.AddDays(PlayoffCalendar.FirstGap), x.NextOn));
        DateOnly? finalsStart = null;
        while (s.Phase == SessionPhase.Postseason && guard++ < 600)
        {
            s.AdvanceDay();
            if (finalsStart == null && ps.Series.FirstOrDefault(x => x.Round == "Finals") is { Games.Count: > 0 } f) finalsStart = f.Games[0].Date;
        }
        Assert.NotEqual(SessionPhase.Postseason, s.Phase);
        var nights = NightsByClub(ps.Series);
        AssertRested(nights);
        var finals = ps.Series.First(x => x.Round == "Finals");
        var last = finals.Games[^1].Date!.Value;
        int most = nights.Values.Max(l => l.Count);
        var span = nights.Values.Where(l => l.Count == most).Select(l => l[^1].DayNumber - l[0].DayNumber + 1).Max();
        _out.WriteLine($"seed {seed}: season ended {ended}, Finals {finalsStart}..{last} ({finals.Games.Count} games), most playoff games {most} over {span} days");
        Assert.Equal(PlayoffCalendar.FinalsOpen(ended.Year), finalsStart);
        Assert.InRange(last, new DateOnly(ended.Year, 6, 1), SummerCalendar.DraftNight(ended.Year).AddDays(-1));
    }

    [Fact]
    public void The_quick_simulator_keeps_the_same_calendar()
    {
        var nabl = Hardwood.Core.RealWorld.RealWorldData.NewWorld(3, 2026).League;
        Assert.True(Postseason.UsesDivisions(nabl));
        var rng = new Rng(11);
        var outcome = new SeasonSimulator(rng).Run(nabl, ScheduleBuilder.Build(nabl, new DateOnly(2026, 10, 21), rng));
        var series = outcome.Playoffs.Select(p => p.Series).ToList();
        var map = new Dictionary<Team, List<DateOnly>>();
        foreach (var g in series.SelectMany(x => x.Games))
        foreach (var t in new[] { g.Home.Team, g.Away.Team })
        {
            if (!map.TryGetValue(t, out var l)) map[t] = l = new();
            l.Add(g.Date!.Value);
        }
        foreach (var l in map.Values) l.Sort();
        AssertRested(map);
        var final = outcome.Playoffs.First(p => p.Round == "Finals").Series.Games[^1].Date!.Value;
        string Path() => string.Join("; ", outcome.Playoffs.Where(p => !Postseason.IsThirdPlace(p.Round)).Select(p => $"{p.Round} {p.Series.Games[0].Date}-{p.Series.Games[^1].Date}"));
        Assert.True(final.Month == 6, Path());
    }

    [Fact]
    public void A_reload_mid_playoffs_keeps_the_calendar()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-s1-{Guid.NewGuid():N}.hwsave");
        try
        {
            var w = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026).League;
            var s = GameSession.NewGame(31, w.Teams.First(t => t.Abbreviation == "OKC").Id, path);
            int guard = 0;
            while (s.Phase != SessionPhase.Postseason && guard++ < 400) s.AdvanceDay();
            // Into the first round, with games played and a series between games.
            while (guard++ < 600 && !(s.Postseason!.Stage == "First Round" && s.Postseason.Series.Any(x => x.Games.Count >= 3 && !x.Complete))) s.AdvanceDay();
            s.SaveNow();
            var before = s.Postseason!.Series.Select(x => x.NextOn).ToList();
            var l = GameSession.Load(path);
            Assert.Equal(before, l.Postseason!.Series.Select(x => x.NextOn).ToList());
            // And it plays on the same days from here.
            for (int i = 0; i < 6; i++) { s.AdvanceDay(); l.AdvanceDay(); }
            Assert.Equal(s.Postseason!.Series.Select(x => x.NextOn).ToList(), l.Postseason!.Series.Select(x => x.NextOn).ToList());
        }
        finally { foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*")) File.Delete(f); }
    }
}
