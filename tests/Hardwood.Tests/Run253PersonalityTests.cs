using Hardwood.Core;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 253: W7b of `claude/world-stories-plan.md`, personalities (loyal, mercenary, mentor, late bloomer, homebody).</summary>
public class Run253PersonalityTests
{
    private readonly ITestOutputHelper _out;
    public Run253PersonalityTests(ITestOutputHelper output) => _out = output;

    private static readonly DateOnly On = new(2026, 7, 1);

    private static Player Make(int id = 1, int age = 26, int ca = 120, int pa = 150, int loyalty = 10, int ambition = 10,
                               int prof = 10, int temper = 10, int adapt = 10)
    {
        var p = new Player
        {
            Id = id, FirstName = "Test", LastName = $"Player{id}", BirthDate = On.AddYears(-age).AddDays(-10),
            CurrentAbility = ca, PotentialAbility = pa, HeightCm = 200, WingspanCm = 205, WeightKg = 100,
        };
        p.Hidden.Loyalty = loyalty; p.Hidden.Ambition = ambition; p.Hidden.Professionalism = prof;
        p.Hidden.Temperament = temper; p.Hidden.Adaptability = adapt;
        return p;
    }

    private static int FirstId(Func<Player, bool> want, bool late)
    {
        for (int id = 1; id < 10_000; id++)
            if (Personalities.IsLateBloomer(Make(id)) == late && want(Make(id))) return id;
        throw new InvalidOperationException();
    }

    [Fact]
    public void Each_personality_comes_from_the_traits_he_already_has()
    {
        int plain = FirstId(_ => true, late: false);
        Assert.Empty(Personalities.Of(Make(plain), On));
        Assert.Equal(new[] { Personality.Loyal }, Personalities.Of(Make(plain, loyalty: 16), On));
        Assert.Empty(Personalities.Of(Make(plain, loyalty: 15), On));
        Assert.Equal(new[] { Personality.Mercenary }, Personalities.Of(Make(plain, loyalty: 6, ambition: 14), On));
        Assert.Empty(Personalities.Of(Make(plain, loyalty: 6, ambition: 13), On));
        Assert.Equal(new[] { Personality.Mentor }, Personalities.Of(Make(plain, age: 29, prof: 15, temper: 11), On));
        Assert.Empty(Personalities.Of(Make(plain, age: 28, prof: 15, temper: 11), On)); // too young to mentor
        Assert.Empty(Personalities.Of(Make(plain, age: 31, prof: 15, temper: 10), On)); // a hothead doesn't
        Assert.Equal(new[] { Personality.Homebody }, Personalities.Of(Make(plain, adapt: 5), On));

        int late = FirstId(_ => true, late: true);
        Assert.Equal(new[] { Personality.LateBloomer }, Personalities.Of(Make(late, age: 22), On));
        Assert.Empty(Personalities.Of(Make(late, age: 28), On)); // the label goes once his late growth is behind him
        Assert.True(Personalities.IsLateBloomer(Make(late, age: 28)));   // ...but he still was one
    }

    [Fact]
    public void About_one_in_twelve_are_late_bloomers_and_the_hash_is_stable()
    {
        int n = Enumerable.Range(1, 12_000).Count(id => Personalities.IsLateBloomer(Make(id)));
        _out.WriteLine($"late bloomers: {n} of 12000");
        Assert.InRange(n, 850, 1150);
        Assert.Equal(Personalities.IsLateBloomer(Make(4242)), Personalities.IsLateBloomer(Make(4242)));
    }

    [Fact]
    public void A_mercenary_asks_more_to_renew_and_a_homebody_less()
    {
        int id = FirstId(_ => true, late: false);
        var club = new Team { Id = 1, City = "C", Name = "N", Abbreviation = "CCC", Division = "D" };
        for (int i = 0; i < 8; i++) club.Roster.Add(Make(100 + i, ca: 120));
        var fin = Finance.HardCapDefault;
        long Ask(Player p, bool renewal) => ContractTalks.Demand(p, club, On, 1, fin, renewal).Wage;

        var plain = Make(id, loyalty: 8, ambition: 14);   // ambitious but not a mercenary
        var merc = Make(id, loyalty: 6, ambition: 14);
        var home = Make(id, loyalty: 8, ambition: 14, adapt: 5);
        Assert.True(Ask(merc, true) > Ask(plain, true));
        Assert.InRange(Ask(merc, true) / (double)Ask(plain, true), 1.04, 1.08);
        Assert.True(Ask(home, true) < Ask(plain, true));
        // Only a renewal: a new club pays them the same.
        Assert.Equal(Ask(plain, false), Ask(merc, false));
        Assert.Equal(Ask(plain, false), Ask(home, false));
        // Review (PR #321): at the league's maximum the premium can't show, so the without-personality ask is the same and
        // the inbox note (which compares the two) stays quiet.
        var star = Make(id, age: 28, ca: 195, pa: 199, loyalty: 6, ambition: 14);
        long Ask2(bool who) => ContractTalks.Demand(star, club, On, 1, fin, true, personality: who).Wage;
        Assert.Equal(Ask2(false), Ask2(true));
        Assert.True(ContractTalks.Demand(merc, club, On, 1, fin, true, personality: false).Wage < Ask(merc, true));
    }

    [Fact]
    public void A_mentor_helps_his_young_teammates_train_once_per_club()
    {
        var team = new Team { Id = 1, City = "C", Name = "N", Abbreviation = "CCC", Division = "D" };
        var kid = Make(1, age: 21); var vet = Make(2, age: 27);
        team.Roster.Add(kid); team.Roster.Add(vet);
        double kidBefore = StaffEffects.TrainingQualityFor(team, kid, On), vetBefore = StaffEffects.TrainingQualityFor(team, vet, On);
        var mentor = Make(3, age: 32, prof: 17, temper: 14);
        team.Roster.Add(mentor);
        Assert.Equal(kidBefore + Personalities.MentorTraining, StaffEffects.TrainingQualityFor(team, kid, On), 6);
        Assert.Equal(vetBefore, StaffEffects.TrainingQualityFor(team, vet, On), 6);      // 24+: no change
        team.Roster.Add(Make(4, age: 34, prof: 16, temper: 12));                         // a second mentor adds nothing
        Assert.Equal(kidBefore + Personalities.MentorTraining, StaffEffects.TrainingQualityFor(team, kid, On), 6);
    }

    [Fact]
    public void A_late_bloomer_grows_less_early_and_more_from_24_to_27()
    {
        int late = FirstId(_ => true, late: true), plain = FirstId(_ => true, late: false);
        double G(int id, int age) => DevelopmentEngine.Expected(Make(id, age: age, ca: 110, pa: 160), age, 30, 10).Growth;
        Assert.Equal(G(plain, 21) * Personalities.EarlyGrowth, G(late, 21), 6);
        Assert.Equal(G(plain, 23), G(late, 23), 6);
        Assert.Equal(G(plain, 25) * Personalities.LateGrowth, G(late, 25), 6);
        Assert.Equal(G(plain, 29), G(late, 29), 6);
    }

    [Fact]
    public void A_loyal_player_takes_longer_to_ask_out()
    {
        Assert.Equal(Personalities.LoyalExtraWeeks, Personalities.ExtraPatienceWeeks(Make(loyalty: 17)));
        Assert.Equal(0, Personalities.ExtraPatienceWeeks(Make(loyalty: 12)));
    }

    [Theory]
    [InlineData(31UL)]
    [InlineData(2026UL)]
    public void A_new_world_has_a_few_of_each_and_asking_twice_agrees(ulong seed)
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026);
        var s = GameSession.NewGame(seed, probe.Teams[0].Id, null);
        var players = s.League.AllActivePlayers.ToList();
        var counts = Enum.GetValues<Personality>().ToDictionary(k => k, k => players.Count(p => Personalities.Of(p, s.Today).Contains(k)));
        _out.WriteLine($"seed {seed}, {players.Count} NBA players: " + string.Join(", ", counts.Select(c => $"{c.Key} {c.Value}")));
        _out.WriteLine("rosters with a mentor: " + s.League.Teams.Count(t => t.Roster.Any(p => Personalities.IsMentor(p, s.Today))) + " of " + s.League.Teams.Count);
        foreach (var k in Enum.GetValues<Personality>()) Assert.True(counts[k] > 0, $"no {k}");
        Assert.True(counts.Values.Sum() < players.Count, "most players have none");
        // Read-only: asking twice gives the same answer.
        Assert.Equal(players.Select(p => Personalities.Line(p, s.Today)), players.Select(p => Personalities.Line(p, s.Today)));
    }

    [Fact]
    public void The_player_page_names_your_own_players_personalities_and_hides_strangers_until_scouted()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31UL, 2026);
        var s = GameSession.NewGame(31UL, probe.Teams[0].Id, null);
        var mine = s.HumanTeam.Roster.FirstOrDefault(p => Personalities.Of(p, s.Today).Count > 0)
                   ?? s.League.Teams.SelectMany(t => t.Roster).First(p => Personalities.Of(p, s.Today).Count > 0);
        var line = Hardwood.Desktop.ViewModels.PlayerViewModel.PersonalityFor(s, mine, 1.0);
        _out.WriteLine(line);
        Assert.StartsWith("Personality · ", line);
        Assert.Contains(Personalities.Word(Personalities.Of(mine, s.Today)[0]), line);
        var stranger = s.League.Teams.Where(t => t != s.HumanTeam).SelectMany(t => t.Roster).First(p => Personalities.Of(p, s.Today).Count > 0);
        Assert.Equal("", Hardwood.Desktop.ViewModels.PlayerViewModel.PersonalityFor(s, stranger, 0.3));
        Assert.NotEqual("", Hardwood.Desktop.ViewModels.PlayerViewModel.PersonalityFor(s, stranger, 0.9));
        var none = s.HumanTeam.Roster.FirstOrDefault(p => Personalities.Of(p, s.Today).Count == 0);
        if (none != null) Assert.Equal("", Hardwood.Desktop.ViewModels.PlayerViewModel.PersonalityFor(s, none, 1.0));
    }
}
