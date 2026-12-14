using Hardwood.Core.International;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.International;

/// <summary>Run 434 (`danny-queue-428-437-dec14`): the live group draw (made on its day in late April from the field and stream the
/// tournament plays, saved until it's played; the group of death in the news) and the medal ceremony's awards (the player
/// page's senior honours; the ceremony shown once after a new tournament).</summary>
public class DrawAndCeremonyTests
{
    private readonly ITestOutputHelper _out;
    public DrawAndCeremonyTests(ITestOutputHelper output) => _out = output;

    internal static void SetToday(GameSession s, DateOnly d) => typeof(GameSession).GetProperty(nameof(GameSession.Today))!.SetValue(s, d);

    [Fact]
    public void The_draw_day_is_a_saturday_in_late_april_of_a_world_cup_or_continental_year()
    {
        Assert.Equal(new DateOnly(2027, 4, 24), TournamentDraws.DayIn(2027));
        Assert.Equal(DayOfWeek.Saturday, TournamentDraws.DayIn(2029)!.Value.DayOfWeek);
        Assert.Null(TournamentDraws.DayIn(2028)); // the Olympic field waits for the qualifiers
        Assert.Null(TournamentDraws.DayIn(2026));
        Assert.True(TournamentDraws.DayIn(2031) < WorldCup.EventIn(2031)!.Start);
    }

    [Fact]
    public void The_world_cup_draw_is_made_on_its_day_pots_by_rank_and_the_tournament_plays_those_groups()
    {
        var s = FederationTests.NewCareer();
        SetToday(s, new DateOnly(2027, 4, 24));
        int digest = s.WorldDigest.Count;
        s.MakeDraws(2027, post: true);
        var d = Assert.Single(s.UpcomingDraws());
        Assert.Equal("FIBA Basketball World Cup 2027", d.Key);
        Assert.Equal(new DateOnly(2027, 4, 24), d.Day);
        Assert.Equal(8, d.Groups.Count);
        Assert.All(d.Groups, g => Assert.Equal(4, g.Count));
        Assert.Equal(4, d.Pots.Count);
        // Pots by world rank: every team in pot 1 ranks above every team in pot 2, and so on.
        for (int p = 1; p < d.Pots.Count; p++) Assert.True(d.Pots[p - 1].Max(d.RankOf) < d.Pots[p].Min(d.RankOf));
        // Each group has one team from each pot; the ceremony reveals all 32 in pot order.
        Assert.All(d.Groups, g => Assert.All(d.Pots, pot => Assert.Single(g, pot.Contains)));
        var steps = d.Steps;
        Assert.Equal(32, steps.Count);
        Assert.Equal(steps.Select(x => x.Pot).OrderBy(x => x), steps.Select(x => x.Pot));
        int death = d.DeathGroup;
        Assert.InRange(death, 0, 7);
        if (!s.InCollege) Assert.Contains(s.WorldDigest.Skip(digest), x => x.Title == $"The World Cup 2027 draw: {WorldCup.GroupName(death)} is the group of death");
        else Assert.Equal(digest, s.WorldDigest.Count); // K16: a college coach's digest is the college world's
        _out.WriteLine(string.Join("\n", Enumerable.Range(0, 8).Select(d.GroupLine)) + $"\ndeath: {WorldCup.GroupName(death)}");
        s.MakeDraws(2027, post: true); // once
        Assert.Single(s.UpcomingDraws());

        // The same draw from the same field and stream.
        var set = WorldCup.Setup(s, 2027)!.Value;
        Assert.Equal(d.Groups, WorldCup.Draw(set.Field, set.Rng).Select(g => g.Select(t => t.Nation.Code).ToList()).ToList());

        // The tournament plays the drawn groups (here two teams swapped across groups, as if the draw had come out so).
        (d.Groups[0][3], d.Groups[1][3]) = (d.Groups[1][3], d.Groups[0][3]);
        var drawn = d.Groups.Select(g => g.ToList()).ToList();
        s.PlayInternationalOverSummer(new DateOnly(2027, 5, 8), new DateOnly(2027, 10, 14));
        var rec = Assert.Single(s.World.International.WorldCups);
        Assert.Equal(drawn, rec.Groups);
        Assert.Empty(s.UpcomingDraws()); // in the record now
        var again = Assert.Single(s.PlayedDraws());
        Assert.Equal(drawn, again.Groups);
        Assert.Equal(d.Pots.Select(p => p.ToHashSet()).ToList(), again.Pots.Select(p => p.ToHashSet()).ToList());
    }

    [Fact]
    public void The_national_coach_hears_his_group_and_the_continental_draws_are_the_groups_played()
    {
        var s = FederationTests.NewCareer();
        string code = FederationTests.Hire(s);
        var day = TournamentDraws.DayIn(2029)!.Value;
        SetToday(s, day);
        s.MakeDraws(day.Year, post: true);
        var draws = s.UpcomingDraws();
        Assert.Equal(4, draws.Count);
        Assert.Equal(new[] { "FIBA Asia Cup 2029", "FIBA AfroBasket 2029", "FIBA AmeriCup 2029", "EuroBasket 2029" }, draws.Select(x => x.Key));
        var euro = draws.First(x => x.Key == "EuroBasket 2029");
        Assert.Equal(4, euro.Groups.Count);
        Assert.All(euro.Groups, g => Assert.InRange(g.Count, 5, 6)); // a field of 24, or fewer when the world models fewer European twelves
        Assert.All(euro.Groups, g => Assert.All(g, c => Assert.Single(euro.Pots, p => p.Contains(c))));
        if (draws.FirstOrDefault(x => x.Groups.Any(g => g.Contains(code))) is { } mine)
        {
            int g = mine.Groups.FindIndex(x => x.Contains(code));
            Assert.Contains(s.Inbox, m => m.Title == $"{mine.Short} draw: {mine.NameOf(code)} in {WorldCup.GroupName(g)}" && m.Body.Contains("Watch the draw"));
        }
        var before = draws.ToDictionary(x => x.Key, x => x.Groups.Select(g => g.ToList()).ToList());
        s.PlayInternationalOverSummer(new DateOnly(2029, 5, 8), new DateOnly(2029, 10, 14));
        var played = s.World.International.Continentals.Where(c => c.Year == 2029).ToList();
        Assert.Equal(4, played.Count);
        foreach (var c in played) Assert.Equal(before[c.Title], c.Groups);
        Assert.Empty(s.UpcomingDraws());
    }

    [Fact]
    public void A_team_gone_from_the_field_is_replaced_in_its_slot()
    {
        var drawn = new List<List<string>> { new() { "USA", "SRB", "JPN" }, new() { "GER", "AUS", "NZL" } };
        var kept = TournamentDraw.Keep(drawn, new[] { "USA", "GER", "SRB", "AUS", "JPN", "CHN" })!;
        Assert.Equal(new[] { "USA", "SRB", "JPN" }, kept[0]);
        Assert.Equal(new[] { "GER", "AUS", "CHN" }, kept[1]);
        Assert.Null(TournamentDraw.Keep(drawn, new[] { "BRA", "ARG" }));
    }

    [Fact]
    public void After_the_world_cup_its_medallists_carry_the_honours_and_the_ceremony_shows_once()
    {
        var s = FederationTests.NewCareer();
        s.PlayInternationalOverSummer(new DateOnly(2027, 5, 8), new DateOnly(2027, 10, 14));
        SetToday(s, new DateOnly(2027, 10, 14));
        var rec = Assert.Single(s.World.International.WorldCups);
        var mvp = rec.Mvp!;
        var honours = NationalHonours.Of(s.World.International, mvp.PlayerId);
        var wc = Assert.Single(honours, h => h.Rec == rec);
        Assert.Equal("gold", wc.Placing);
        Assert.True(wc.Mvp);
        Assert.Contains($"{rec.NameOf(rec.Gold)} World Cup 2027: gold, MVP", NationalHonours.Line(honours));
        var gold = rec.Teams.First(t => t.Code == rec.Gold).Squad.First(id => id != mvp.PlayerId && rec.AllStarFive.All(p => p.PlayerId != id));
        Assert.Contains("World Cup 2027: gold", NationalHonours.Line(NationalHonours.Of(s.World.International, gold)));
        var out1 = rec.Teams.First(t => GameSession.Placing(rec, t.Code).StartsWith("out in the group")).Squad[0];
        Assert.DoesNotContain("World Cup", NationalHonours.Line(NationalHonours.Of(s.World.International, out1))); // medals and awards only

        Assert.Same(rec, s.UnseenCeremony());
        s.MarkCeremonySeen(rec);
        Assert.Null(s.UnseenCeremony());
        Assert.Contains(rec, s.CeremonyRecords());
    }
}
