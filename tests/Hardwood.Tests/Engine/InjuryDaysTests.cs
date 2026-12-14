using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Engine;

/// <summary>D90 (Danny's notebook `danny-answers-dec12`, run 427): after H357 a pro club lost about 120 games a season to
/// injury (real 2024-25: 273-536). Danny's number is about 200: less than real, more than before. The count of injuries
/// stays where H357 put it (about 23 a club); a knock or strain (the Minor and Moderate kinds) now keeps a man out
/// <see cref="EngineConfig.InjuryDaysScale"/> times the catalogue's days, stopping a day short of the shortest Severe stay,
/// and a Severe injury <see cref="EngineConfig.SevereInjuryDaysScale"/> times. Season-ending kinds, the lasting attribute
/// loss, college and national tournaments are as they were; the knock rule and rest nights stand.</summary>
public sealed class InjuryDaysTests
{
    private readonly ITestOutputHelper _out;
    public InjuryDaysTests(ITestOutputHelper output) => _out = output;

    private sealed record Lost(double GamesMissedAClub, double InjuriesAClub);

    /// <summary>A real-world NBA regular season, measured as <c>hardwood availability</c> does: each injury costs the club's
    /// games from the day after it to the day before his return.</summary>
    private static Lost Season(EngineConfig cfg, ulong seed)
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026);
        var rng = new Rng(seed ^ 0xABCDEF);
        var schedule = ScheduleBuilder.Build(league, new DateOnly(2026, 10, 21), rng);
        var games = new SeasonSimulator(rng, cfg).Run(league, schedule).RegularSeason;
        var dates = games.SelectMany(g => new[] { (t: g.Home.Team, d: g.Date), (t: g.Away.Team, d: g.Date) })
            .Where(x => x.d != null).GroupBy(x => x.t).ToDictionary(x => x.Key, x => x.Select(y => y.d!.Value).ToList());
        int missed = 0;
        foreach (var g in games)
        foreach (var (pl, inj) in g.Injuries)
        {
            var team = g.Home.Lines.Any(l => l.Player == pl) ? g.Home.Team : g.Away.Team;
            missed += dates[team].Count(d => d > inj.Occurred && d < inj.ReturnDate);
        }
        int clubs = league.Teams.Count;
        return new(missed / (double)clubs, games.Sum(g => g.Injuries.Count) / (double)clubs);
    }

    [Fact]
    public void A_club_loses_about_200_games_to_injury()
    {
        var before = Season(new EngineConfig { InjuryDaysScale = 1.0, SevereInjuryDaysScale = 1.0 }, 77);
        var now = Season(EngineConfig.Default, 77);
        _out.WriteLine($"before: {before.GamesMissedAClub:0} games missed a club, {before.InjuriesAClub:0.0} injuries");
        _out.WriteLine($"now:    {now.GamesMissedAClub:0} games missed a club, {now.InjuriesAClub:0.0} injuries");
        Assert.InRange(before.GamesMissedAClub, 90, 150);   // about 111-125 on seeds 2026/77/31
        Assert.InRange(now.GamesMissedAClub, 160, 245);     // Danny's ~200 (191-204 on seeds 2026/77/31)
        Assert.InRange(now.InjuriesAClub, 15, 35);          // the count stays where H357 put it
    }

    private static void Restore(Player p, AttributeSet saved)
    {
        foreach (var a in Enum.GetValues<Attr>()) p.Attributes[a] = saved[a];
    }

    [Fact]
    public void Pro_injuries_last_longer_and_keep_their_order()
    {
        var cfg = EngineConfig.Default;
        Assert.Equal(2.3, cfg.InjuryDaysScale);
        Assert.Equal(1.4, cfg.SevereInjuryDaysScale);
        var plain = new EngineConfig { InjuryDaysScale = 1.0, SevereInjuryDaysScale = 1.0 };
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026);
        var p = league.Teams[0].Roster[0];
        var line = new PlayerLine { Player = p, Seconds = 36 * 60 };
        var day = new DateOnly(2026, 11, 10);
        int lighter = 0, longer = 0, longestKnock = 0, shortestSevere = int.MaxValue;
        for (int i = 0; i < 300; i++)
        {
            // Every roll lands; the same seed draws the same kind and the same days on each engine.
            var hot = new EngineConfig { InjuryBaseRate = 5, CollegeInjuryBaseRate = 5 };
            var hotPlain = new EngineConfig { InjuryBaseRate = 5, CollegeInjuryBaseRate = 5, InjuryDaysScale = 1.0, SevereInjuryDaysScale = 1.0 };
            var attrs = p.Attributes.Clone();
            p.Injury = null;
            var a = new InjuryEngine(hot).Roll(p, line, day, new Rng((ulong)(5000 + i)))!;
            Restore(p, attrs); p.Injury = null;
            var b = new InjuryEngine(hotPlain).Roll(p, line, day, new Rng((ulong)(5000 + i)))!;
            Restore(p, attrs); p.Injury = null;
            var c1 = new InjuryEngine(hot, college: true).Roll(p, line, day, new Rng((ulong)(5000 + i)))!;
            Restore(p, attrs); p.Injury = null;
            var c2 = new InjuryEngine(hotPlain, college: true).Roll(p, line, day, new Rng((ulong)(5000 + i)))!;
            Restore(p, attrs); p.Injury = null;

            Assert.Equal(b.Name, a.Name);
            Assert.Equal(b.AttributeLoss, a.AttributeLoss);              // lasting loss unchanged
            Assert.Equal(c2.DaysOut(day), c1.DaysOut(day));              // college keeps the catalogue's days
            if (a.Severity == InjurySeverity.SeasonEnding) Assert.Equal(b.DaysOut(day), a.DaysOut(day));
            else if (a.Severity == InjurySeverity.Severe)
            {
                Assert.Equal((int)Math.Round(b.DaysOut(day) * cfg.SevereInjuryDaysScale), a.DaysOut(day));
                shortestSevere = Math.Min(shortestSevere, a.DaysOut(day));
            }
            else
            {
                longestKnock = Math.Max(longestKnock, a.DaysOut(day));
                Assert.True(a.DaysOut(day) >= b.DaysOut(day));
                lighter++;
                if (a.DaysOut(day) > b.DaysOut(day)) longer++;
            }
        }
        _out.WriteLine($"knocks and strains: {lighter}, longer {longer}; longest knock {longestKnock} days, shortest Severe {shortestSevere}");
        // Review: a "Moderate" injury never outlasts the shortest Severe stay (28 days × 1.4).
        Assert.True(longestKnock < (int)Math.Round(InjuryCatalogue.ShortestSevere * cfg.SevereInjuryDaysScale), $"a knock lasted {longestKnock} days");
        Assert.True(lighter > 200 && longer > lighter * 0.7, $"{longer} of {lighter} lasted longer");
    }
}
