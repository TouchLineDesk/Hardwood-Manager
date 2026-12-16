using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Fan culture (run 455, `danny-choices-dec16`): the fans' mood from the results, the house it fills, sell-out runs,
/// fans turning on a losing coach, a city falling for a promoted club, and each club's fan favourite. Told in the results
/// message's "In the stands" section, never a message of its own.</summary>
public class FanCultureTests
{
    private readonly ITestOutputHelper _out;
    public FanCultureTests(ITestOutputHelper output) => _out = output;

    private static List<bool> Results(string s) => s.Select(c => c == 'W').ToList();

    [Fact]
    public void The_mood_reads_the_form_and_the_runs_and_fills_the_house()
    {
        Assert.Equal(50, FanCulture.Mood(50, Array.Empty<bool>(), false));
        Assert.Equal(62, FanCulture.Mood(50, Array.Empty<bool>(), true));                      // the honeymoon
        Assert.Equal(85, FanCulture.Mood(50, Results(new string('W', 41)), true));             // 41 games in: form +25, run capped +10, no honeymoon
        Assert.Equal(52.5, FanCulture.Mood(50, Results("W"), false));                          // one game counts a tenth of the form
        Assert.Equal(7, FanCulture.Mood(50, Results("LLLLLLLLLLLL"), false));                 // form −25, run capped −18
        Assert.Equal(-6, FanCulture.Run(Results("WWLLLLLL")));
        Assert.Equal(2, FanCulture.Run(Results("LWW")));

        Assert.Equal(0.75, FanCulture.Fill(50, 50));
        Assert.Equal(0.45, FanCulture.Fill(10, 0));
        Assert.Equal(1.0, FanCulture.Fill(95, 70));
        Assert.True(FanCulture.SoldOut(FanCulture.Fill(90, 60)));
        Assert.False(FanCulture.SoldOut(FanCulture.Fill(50, 80)));
        Assert.Equal(13_420, FanCulture.Crowd(17_890, 0.75));

        Assert.Equal("Buzzing", FanCulture.Word(85));
        Assert.Equal("Turning", FanCulture.Word(20));
        Assert.Equal(3, FanCulture.SummerLift(true, 0.46));
        Assert.Equal(0, FanCulture.SummerLift(true, 0.40));
        Assert.Equal(0, FanCulture.SummerLift(false, 0.70));
        Assert.True(FanCulture.Favour(120, 4, true) > FanCulture.Favour(140, 0, false));       // a local veteran over a newcomer
        Assert.True(FanCulture.Favour(160, 0, false) > FanCulture.Favour(120, 4, true));       // but a star is a star
    }

    [Fact]
    public void A_promoted_club_keeps_some_of_its_new_following_at_the_summer()
    {
        Team Club(int id, int level) => new() { Id = id, City = "C" + id, Name = "N" + id, Abbreviation = "C" + id, Division = "D", ArenaCapacity = 12_000, Money = new ClubFinance { FanBase = 50, Ready = true, Revenue = 50_000_000, WageBudget = 30_000_000, SeasonsAtLevel = level } };
        var up = Club(901, 0); var settled = Club(902, 5);
        Budgets.Summer(new[] { up, settled }, 1.0, _ => 0.5, _ => false);
        Assert.Equal(settled.Money.FanBase + FanCulture.PromotedLift, up.Money.FanBase, 6);
    }

    [Fact]
    public void Your_home_nights_follow_your_results_and_the_stands_ride_the_results_message()
    {
        var s = GameSession.NewGame(31, 1, null);
        var me = s.HumanTeam;
        // A club in its first season up: the honeymoon, and the city's line after the first home game.
        me.Money.SeasonsAtLevel = 0; me.Money.ParachuteYears = 0;
        Assert.True(GameSession.FirstSeasonUp(me));
        Assert.True(s.FansFollowed);
        Assert.Equal(FanCulture.Resting(me.Money.FanBase) + FanCulture.Honeymoon, s.MyFanMood()!.Value, 1);

        int guard = 0;
        while (s.FanNights().Count < 6 && guard++ < 60) s.AdvanceDay();
        var nights = s.FanNights();
        Assert.True(nights.Count >= 6, $"home nights {nights.Count}");
        int homeLeague = s.MyGames().Count(g => g.Played && g.Home && !g.Neutral && g.Group == ScheduleFilter.Regular);
        Assert.Equal(homeLeague, nights.Count);
        foreach (var n in nights)
        {
            Assert.InRange(n.Mood, 0, 100);
            Assert.Equal(FanCulture.Fill(me.Money.FanBase, n.Mood), n.Fill);
            Assert.InRange(n.Crowd, (int)(me.ArenaCapacity * 0.44), me.ArenaCapacity);
        }
        for (int i = 1; i < nights.Count; i++) Assert.Equal(nights[i].SoldOut ? nights[i - 1].Streak + 1 : 0, nights[i].Streak);
        Assert.Equal(nights[^1].Streak, s.MySellOutStreak());
        _out.WriteLine(string.Join("\n", nights.Select(n => $"{n.Date} v {n.Opponent.Abbreviation} mood {n.Mood} fill {n.Fill} crowd {n.Crowd} run {n.Streak}")));

        // Told once, in a results message, not a message of its own.
        var told = s.Inbox.Where(m => m.Body.Contains("The city has fallen for")).ToList();
        while (told.Count == 0 && guard++ < 90) { s.AdvanceDay(); told = s.Inbox.Where(m => m.Body.Contains("The city has fallen for")).ToList(); }
        var msg = Assert.Single(told);
        // Review (PR #536): told once, and never again in the weeks after.
        var later = s.Today.AddDays(21);
        while (s.Today < later && guard++ < 200) s.AdvanceDay();
        Assert.Single(s.Inbox, m => m.Body.Contains("The city has fallen for"));
        Assert.True(GameSession.IsResultsTitle(msg.Title), msg.Title);
        Assert.Contains("In the stands:", msg.Body);
        Assert.DoesNotContain(s.Inbox, m => m.Title.Contains("fans", StringComparison.OrdinalIgnoreCase) && !GameSession.IsResultsTitle(m.Title));

        // Every pro club has a favourite from its own roster; the tip names yours at a home game.
        foreach (var t in s.League.Teams.Take(5)) Assert.Contains(s.FanFavourite(t)!, t.Roster);
        // The tip speaks only on tonight's league home night.
        var other = s.League.Teams.First(t => t != me);
        Assert.Empty(s.FanTip(other, me));
        while (s.MyGames().FirstOrDefault(g => g.Date == s.Today && !g.Played && g.Home) == null && guard++ < 300) s.AdvanceDay();
        var tonight = s.MyGames().First(g => g.Date == s.Today && !g.Played && g.Home);
        Assert.Contains(s.FanTip(me, tonight.Opponent), l => l.StartsWith("The crowd's favourite: "));
        Assert.Equal(FanCulture.Fill(me.Money.FanBase, s.MyFanMood()!.Value), s.FanFillTonight(me));
        Assert.Null(s.FanFillTonight(tonight.Opponent));
    }
}
