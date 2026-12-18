using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Derbies;

/// <summary>
/// Run 475 (USA depth plan L2; the critic's K81): named derbies. Clubs in one city or metro start as rivals (Heated), and at
/// tiers 3–5 clubs in one state too (Simmering). The studio names the derby (no "The United are in Milwaukee" for a same-city
/// game), the voice says 3+ derby lines, the floor is louder, and the weekly message and the Team page name it.
/// </summary>
public class DerbyTests
{
    private readonly ITestOutputHelper _out;
    public DerbyTests(ITestOutputHelper output) => _out = output;

    private static Team Club(int id, string city, string name) => new() { Id = id, City = city, Name = name, Abbreviation = name.ToUpperInvariant(), Division = "" };

    [Fact]
    public void Same_city_and_same_state_clubs_are_derbies_by_the_rules()
    {
        var mu = Club(1, "Milwaukee", "United"); var mb = Club(2, "Milwaukee", "BC"); var ken = Club(3, "Kenosha", "Kings"); var chi = Club(4, "Chicago", "Fire");
        var lal = Club(5, "Los Angeles", "Lakers"); var sbl = Club(6, "South Bay", "Lakers"); var nyk = Club(7, "New York", "Knicks"); var bkn = Club(8, "Brooklyn", "Nets");

        var d = Hardwood.Core.Season.Derbies.Between(mu, mb, 3, 3)!;
        Assert.Equal("the Milwaukee derby", d.Name);
        Assert.Equal("Milwaukee derby", d.Title);
        Assert.True(d.SameCity);
        Assert.Equal("the Los Angeles derby", Hardwood.Core.Season.Derbies.Between(lal, sbl, 1, 2)!.Name);   // a metro, at any level
        Assert.False(Hardwood.Core.Season.Derbies.Between(lal, sbl, 1, 2)!.SameCity);
        Assert.True(Hardwood.Core.Season.Derbies.Between(lal, sbl, 1, 2)!.SameMetro);
        Assert.True(Hardwood.Core.Season.Derbies.Between(nyk, bkn, 1, 1)!.SameCity);   // Brooklyn is New York
        Assert.Equal("the New York derby", Hardwood.Core.Season.Derbies.Between(nyk, bkn, 1, 1)!.Name);
        // One state: tiers 3-5 only.
        Assert.Equal("the Wisconsin derby", Hardwood.Core.Season.Derbies.Between(mu, ken, 4, 5)!.Name);
        Assert.False(Hardwood.Core.Season.Derbies.Between(mu, ken, 4, 5)!.SameCity);
        Assert.Null(Hardwood.Core.Season.Derbies.Between(mu, ken, 2, 3));
        Assert.Null(Hardwood.Core.Season.Derbies.Between(mu, chi, 3, 3));     // two states
        Assert.Null(Hardwood.Core.Season.Derbies.Between(mu, mb, 0, 3));      // outside the pyramid
    }

    /// <summary>A same-city pair in one US league of the world, the coach at the first.</summary>
    private (GameSession S, Team Rival, Derby D) CityDerbyCareer(ulong seed)
    {
        var probe = GameSession.NewGame(seed, humanTeamId: 1, savePath: null);
        foreach (var key in new[] { UsaPyramid.Tier3, UsaPyramid.Tier4, UsaPyramid.Tier5, UsaPyramid.Tier2 })
        {
            var clubs = probe.World.Competitions.First(c => c.Key == key).Clubs.OrderBy(t => t.Id).ToList();
            foreach (var a in clubs)
                foreach (var b in clubs)
                    if (a.Id < b.Id && probe.DerbyOf(a, b) is { SameMetro: true })
                    {
                        var s = GameSession.NewGame(seed, a.Id, null);
                        var rival = s.FindTeam(b.Id)!;
                        _out.WriteLine($"{key}: {a.FullName} v {b.FullName}");
                        return (s, rival, s.DerbyOf(s.HumanTeam, rival)!);
                    }
        }
        throw new InvalidOperationException("no same-city pair in the pyramid");
    }

    [Theory]
    [InlineData(31UL)]
    [InlineData(77UL)]
    public void A_city_derby_is_named_from_the_studio_to_the_weekly_message(ulong seed)
    {
        var (s, rival, d) = CityDerbyCareer(seed);
        Assert.Matches(@"^the .+ derby$", d.Name);
        // They start as rivals: Heated from day one.
        var heat = s.RivalryWith(rival);
        Assert.NotNull(heat);
        Assert.True(heat!.Level >= RivalryRules.ToldFrom, $"heat {heat.Heat}");
        // The Team page names it, both ways.
        Assert.Contains(s.DerbyLines(rival), x => x.Value.StartsWith(d.Title) && x.Value.Contains(s.HumanTeam.FullName));
        Assert.Contains(s.DerbyLines(s.HumanTeam), x => x.Value.Contains(rival.FullName));

        // The first meeting: the studio names the derby, and never says "are in <our own city>".
        var game = s.MyGames().Where(g => g.Opponent == rival).OrderBy(g => g.Date).First();
        var (home, away) = game.Home ? (s.HumanTeam, rival) : (rival, s.HumanTeam);
        var show = s.StudioPregame(s.BuildStudioShow(home, away, game.Date));
        string said = string.Join("\n", show.Beats.Select(b => b.Line?.Text ?? ""));
        _out.WriteLine($"{game.Date:MMM d} {show.ShowName}: {show.Beats[0].Line?.Text}");
        Assert.Contains(d.Name, said);
        Assert.DoesNotContain($"are in {s.HumanTeam.City}", said);
        Assert.DoesNotContain($"are in {rival.City}", said);

        // Play to the night: the voice's tip lines, the second half and the result call name it.
        while (s.Today < game.Date) s.AdvanceDay();
        var tip = s.DerbyTip(home, away);
        Assert.Equal(2, tip.Count);
        Assert.Contains(d.Name, tip[0]);
        Assert.Contains(d.Name, s.DerbySecondHalf(home, away, 50, 47)!);
        Assert.Equal(d.Title, s.DerbyTitle(home, away));
        foreach (var l in tip) _out.WriteLine($"  voice: {l}");

        // The weekly message tells the result.
        var played = s.MyGames().Count(g => g.Played);
        for (int i = 0; i < 10; i++) s.AdvanceDay();
        var week = s.Inbox.Where(m => GameSession.IsResultsTitle(m.Title)).FirstOrDefault(m => m.Body.Contains(d.Name));
        Assert.NotNull(week);
        _out.WriteLine(week!.Body.Split('\n').First(l => l.Contains(d.Name)));
        Assert.Matches($@"· (Won|Lost) {System.Text.RegularExpressions.Regex.Escape(d.Name)}", week.Body);
        // And the record is kept: the next derby says it.
        Assert.NotNull(s.DerbyRecordLine(rival, d));
        _out.WriteLine(s.DerbyRecordLine(rival, d));
    }

    [Fact]
    public void An_nba_city_derby_is_heated_but_an_ordinary_division_rival_is_not()
    {
        var probe = GameSession.NewGame(31, humanTeamId: 1, savePath: null);
        var lakers = probe.League.Teams.First(t => t.FullName == "Los Angeles Lakers");
        var s = GameSession.NewGame(31, lakers.Id, null);
        var clippers = s.League.Teams.First(t => t.FullName == "Los Angeles Clippers");
        Assert.Equal("the Los Angeles derby", s.DerbyOf(s.HumanTeam, clippers)!.Name);
        Assert.True(s.RivalryWith(clippers)!.Level >= RivalryRules.ToldFrom);
        var other = s.League.Teams.First(t => t != s.HumanTeam && t != clippers && t.Division == s.HumanTeam.Division);
        Assert.Null(s.DerbyOf(s.HumanTeam, other));
        Assert.Equal(10, s.RivalryFloor(s.HumanTeam.Id, other.Id));
    }

    [Fact]
    public void A_great_derby_abroad_keeps_its_heat_and_isnt_called_a_state_derby()
    {
        var probe = GameSession.NewGame(31, humanTeamId: 1, savePath: null);
        var madrid = probe.World.Clubs.First(t => t.FullName == "Real Madrid");
        var s = GameSession.NewGame(31, madrid.Id, null);
        var barca = s.World.Clubs.First(t => t.FullName == "FC Barcelona");
        var d = s.DerbyOf(s.HumanTeam, barca)!;
        Assert.True(d.Abroad);
        Assert.Equal(Hardwood.Core.Season.Derbies.CityFloor, s.RivalryFloor(s.HumanTeam.Id, barca.Id));
        Assert.DoesNotContain("one state", string.Join(" ", s.DerbyTip(s.HumanTeam, barca)));
        _out.WriteLine(string.Join(" | ", s.DerbyTip(s.HumanTeam, barca)));
    }
}
