using Hardwood.Core;
using Hardwood.Core.Jobs;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Polish;

/// <summary>Run 500 (bug-fix and polish, process §0000000000): H312 (owners and athletic directors from a handful of names) and
/// H291 (owners abroad have English names); H625 (a relegation sacking says why no warning came); H646 (the assistant's
/// scholarship card names the Recruiting page's switch as it reads and says what he does).</summary>
public class PolishBatch500Tests
{
    private readonly ITestOutputHelper _out;
    public PolishBatch500Tests(ITestOutputHelper o) => _out = o;

    [Theory]
    [InlineData(31UL)]
    [InlineData(77UL)]
    public void Every_owner_in_a_world_has_a_name_of_his_own(ulong seed)
    {
        var s = GameSession.NewGame(seed, 1, null);
        var all = s.League.Teams.Concat(s.World.Clubs).Concat(s.World.College?.Programs ?? Enumerable.Empty<Hardwood.Core.Model.Team>()).ToList();
        var names = all.Select(t => t.Owner.Name).ToList();
        Assert.All(names, n => Assert.False(string.IsNullOrWhiteSpace(n)));
        Assert.Equal(names.Count, names.Distinct().Count());
        // H312: the NBA's 30 owners have 30 surnames.
        var nbaLast = s.League.Teams.Select(t => t.Owner.Name[(t.Owner.Name.IndexOf(' ') + 1)..]).ToList();
        Assert.Equal(nbaLast.Count, nbaLast.Distinct().Count());
        _out.WriteLine($"{names.Count} owners, {names.Select(n => n[(n.IndexOf(' ') + 1)..]).Distinct().Count()} surnames");
    }

    [Fact]
    public void An_owner_abroad_has_his_own_countrys_name()
    {
        var s = GameSession.NewGame(31, 1, null);
        foreach (var key in new[] { Competitions.Spain, WorldLeagues.Lithuania, WorldLeagues.Italy })
        {
            var comp = s.World.Competitions.First(c => c.Key == key);
            var (first, last) = Board.OwnerPool(comp.Profile.Country);
            foreach (var t in comp.Clubs)
            {
                var n = Hardwood.Core.Names.Written.Plain(t.Owner.Name);   // H275: the lists are in plain letters
                int sp = n.IndexOf(' ');
                Assert.Contains(n[..sp], first);
                Assert.Contains(n[(sp + 1)..], last);
            }
            // In one league no two owners share a surname (H291: the LKL had Lindqvist, Whitmore and Holloway twice each).
            var lasts = comp.Clubs.Select(t => t.Owner.Name[(t.Owner.Name.IndexOf(' ') + 1)..]).ToList();
            Assert.Equal(lasts.Count, lasts.Distinct().Count());
            _out.WriteLine($"{comp.Profile.Name}: {string.Join(", ", comp.Clubs.Take(5).Select(t => $"{t.Name} = {t.Owner.Name}"))}");
        }
        // The American list is no longer the LKL's.
        var lkl = s.World.Competitions.First(c => c.Key == WorldLeagues.Lithuania);
        Assert.DoesNotContain(lkl.Clubs, t => Board.OwnerPool("USA").Last.Contains(t.Owner.Name[(t.Owner.Name.IndexOf(' ') + 1)..]));
        // A league across borders: each ABA League club's owner has its own country's names (Partizan's is Serbian).
        var aba = s.World.Competitions.First(c => c.Key == WorldLeagues.Aba);
        foreach (var t in aba.Clubs)
        {
            var (_, last) = Board.OwnerPool(Board.OwnerCountry(s.World, t));
            Assert.Contains(Hardwood.Core.Names.Written.Plain(t.Owner.Name[(t.Owner.Name.IndexOf(' ') + 1)..]), last);
            Assert.NotEqual("USA", Board.OwnerCountry(s.World, t));
        }
        _out.WriteLine("ABA: " + string.Join(", ", aba.Clubs.Take(6).Select(t => $"{t.Name} ({Board.OwnerCountry(s.World, t)}) = {t.Owner.Name}")));
    }

    [Fact]
    public void The_owner_draw_leaves_patience_ambition_and_the_coach_as_they_were()
    {
        // Only the names changed: an owner's two name draws are still the first two on his club's stream.
        var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var (league2, world2) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        Board.EnsureOwnersAndCoaches(league, world, 31);
        Board.EnsureOwnersAndCoaches(league2.Teams.Concat(world2.Clubs), 31);   // the old per-list call
        var a = league.Teams.Concat(world.Clubs).ToList();
        var b = league2.Teams.Concat(world2.Clubs).ToDictionary(t => t.Id);
        int abroad = 0, same = 0;
        foreach (var t in a)
        {
            Assert.Equal(b[t.Id].Owner.Patience, t.Owner.Patience);
            Assert.Equal(b[t.Id].Owner.Ambition, t.Owner.Ambition);
            // H939 (run 570): abroad his name is then made from that draw, his country and his club; the draw itself is the same.
            string country = Board.OwnerCountry(world, t);
            if (country == "USA") { Assert.Equal(b[t.Id].CoachName, t.CoachName); continue; }
            abroad++; if (Board.LocalCoachName(b[t.Id].CoachName, country, t.Id) == t.CoachName) same++;   // the rest: that name was a player's or an owner's
        }
        _out.WriteLine($"{same} of {abroad} coaches abroad follow from the old draw");
        Assert.True(abroad > 100 && same > abroad * 0.75);
    }

    [Fact]
    public void An_older_saves_owners_keep_their_names()
    {
        var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(9, 2026, GameSession.DefaultFullSim);
        league.Teams[0].Owner = new Owner { Name = "Leonard Merriweather", Patience = 7, Ambition = 12 };
        Board.EnsureOwnersAndCoaches(league, world, 9);
        Assert.Equal("Leonard Merriweather", league.Teams[0].Owner.Name);
        Assert.DoesNotContain(league.Teams.Skip(1).Concat(world.Clubs), t => t.Owner.Name == "Leonard Merriweather");
    }

    [Fact]
    public void A_relegation_sacking_says_why_no_warning_came()
    {
        var league = new Hardwood.Core.Generation.WorldGenerator(new Rng(3)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        GameWorld.Generate(league, 3, Array.Empty<string>(), new DateOnly(2026, 10, 1));
        Board.EnsureOwnersAndCoaches(league, 3);
        var ctx = LeagueContext.Nabl(league);
        var team = league.Teams.First();
        team.Owner.Patience = 10;
        var job = new JobState { Current = new Expectations { Season = 2028, Goal = SeasonGoal.Develop, TargetWins = 30 }, Confidence = 30, HiredSeason = 2025 };
        var (title, body, sacked) = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.Develop, 28, 54, new Dictionary<int, PlayerSeasonStats>(), new DateOnly(2029, 5, 7), 2028, relegated: true);
        _out.WriteLine(body);
        Assert.True(sacked, body);
        Assert.Equal("You have been sacked", title);
        Assert.Contains("takes the club down on a losing record (28-54); a relegation isn't warned first", body);
    }

    [Fact]
    public void The_scholarship_card_names_the_switch_as_the_Recruiting_page_reads_it()
    {
        var src = File.ReadAllText(Path.Combine(RepoRoot(), "src", "Hardwood.Core", "Guide", "Assistant.cs"));
        Assert.DoesNotContain("My assistant uses the hours I leave", src);
        Assert.Contains("\\\"Assistant uses my leftover hours\\\" there: each Monday he offers", src);
        var page = File.ReadAllText(Path.Combine(RepoRoot(), "src", "Hardwood.Desktop", "Views", "CollegeView.axaml"));
        Assert.Contains("Content=\"Assistant uses my leftover hours\"", page);
    }

    [Fact]
    public void The_start_screens_owners_are_the_careers_with_leagues_left_out()
    {
        // Review: the clash re-draws share one taken-set, so the career draws before any league is left out, as the preview does.
        var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        Board.EnsureOwnersAndCoaches(league, world, 31);
        var shown = league.Teams.Concat(world.Clubs).Concat(world.College!.Programs).ToDictionary(t => t.Id, t => t.Owner.Name);
        var s = GameSession.NewGame(31, league.Teams[0].Id, null, leftOut: new[] { WorldLeagues.Japan, WorldLeagues.Korea, WorldLeagues.Philippines, WorldLeagues.Mexico, WorldLeagues.Poland });
        var career = s.League.Teams.Concat(s.World.Clubs).Concat(s.World.College!.Programs).ToList();
        Assert.True(career.Count < shown.Count);
        Assert.All(career, t => Assert.Equal(shown[t.Id], t.Owner.Name));
    }

    private static string RepoRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, "Hardwood.sln"))) d = d.Parent;
        return d!.FullName;
    }
}
