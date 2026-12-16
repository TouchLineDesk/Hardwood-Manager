using Hardwood.Core;
using Hardwood.Core.Audit;
using Hardwood.Core.College;
using Hardwood.Core.Persistence;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.CollegeCareer;

/// <summary>
/// Run 457 (Danny's `danny-choices-dec16`: CINDERELLAS REMEMBERED): a low seed's deep March run is kept with its season, listed
/// as program legend, named the night it's made, and recalled when the program is back in March.
/// </summary>
public class CinderellasRememberedTests
{
    private readonly ITestOutputHelper _out;
    public CinderellasRememberedTests(ITestOutputHelper output) => _out = output;

    private static CollegeGame Win(int round, int w, int l) =>
        new() { HomeId = w, AwayId = l, Event = CollegeWorld.Madness, Stage = CollegeWorld.Madness, Round = round, HomePts = 70, AwayPts = 65 };
    private static CollegeGame Tip(int round, int h, int a) =>
        new() { HomeId = h, AwayId = a, Event = CollegeWorld.Madness, Stage = CollegeWorld.Madness, Round = round };

    [Fact]
    public void A_twelve_seeds_sweet_16_is_kept_saved_and_recalled_on_its_return_to_March()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(5, 2026, GameSession.DefaultFullSim);
        var cw = world.College!;
        var ids = cw.Programs.Select(p => p.Id).Take(6).ToList();
        int dog = ids[0], five = ids[1], four = ids[2], one = ids[3], eleven = ids[4], six = ids[5];
        var s = cw.Season;
        s.Seeds.Clear(); s.Bracket.Clear(); s.Games.RemoveAll(g => g.Event == CollegeWorld.Madness);
        s.Seeds[dog] = 12; s.Seeds[five] = 5; s.Seeds[four] = 4; s.Seeds[one] = 1; s.Seeds[eleven] = 11; s.Seeds[six] = 6;
        s.Bracket.AddRange(ids);
        s.Games.Add(Win(1, dog, five)); s.Games.Add(Win(2, dog, four)); s.Games.Add(Win(3, one, dog));   // 12-seed to the Sweet 16
        s.Games.Add(Win(1, eleven, six)); s.Games.Add(Win(2, one, eleven));                               // an 11 out in the Round of 32: no legend

        var runs = MarchLegends.Of(cw);
        Assert.Single(runs);
        var run = runs[0];
        Assert.Equal((dog, 12, 3), (run.Id, run.Seed, run.Reached));
        Assert.Equal(new[] { $"5 {cw.Program(five)!.City}", $"4 {cw.Program(four)!.City}" }, run.Beaten);
        Assert.Equal($"Legends made this March: 12 {cw.Program(dog)!.FullName} (the Sweet 16).", MarchLegends.MadeLine(runs, one));
        Assert.Null(MarchLegends.MadeLine(runs, dog));   // the champion's own title says "Cinderella's crown"

        // Kept with the season (an optional field: older seasons read null), through a save.
        cw.History.Add(new CollegeChampion(s.Year - 1, one, "x", five, "y") { Cinderellas = runs });
        cw.History.Add(new CollegeChampion(s.Year - 2, one, "x", five, "y"));
        var back = SaveFile.FromJson<List<CollegeChampion>>(SaveFile.ToJson(cw.History))!;
        Assert.Null(back[^1].Cinderellas);
        Assert.Equal(run.Beaten, back[^2].Cinderellas![0].Beaten);
        Assert.Single(MarchLegends.For(back, dog));
        Assert.Empty(MarchLegends.For(back, dog, beforeYear: s.Year - 1));   // a season's own run isn't "remembered" yet

        // Back in March: the field's story and the tip of its first March game (not the next round's).
        string? field = MarchLegends.FieldLine(cw);
        _out.WriteLine(field);
        Assert.Equal($"Back in March: 12 {cw.Program(dog)!.FullName}, remembered for {s.Year}, as a 12-seed to the Sweet 16.", field);
        var a = cw.Program(dog)!; var b = cw.Program(five)!;
        s.Games.RemoveAll(g => g.Event == CollegeWorld.Madness);
        var first = Tip(1, five, dog); s.Games.Add(first);
        var stakes = CollegeNights.Stakes(cw, first, b, a, b.City, a.City);
        stakes.ForEach(_out.WriteLine);
        Assert.Contains($"{a.City} are back in March, remembered for {s.Year}, as a 12-seed to the Sweet 16, past 5 {b.City} and 4 {cw.Program(four)!.City}.", stakes);
        s.Games[^1] = Win(1, dog, five);
        var second = Tip(2, dog, four); s.Games.Add(second);
        Assert.DoesNotContain(CollegeNights.Stakes(cw, second, a, b, a.City, b.City), l => l.Contains("back in March"));

        // A First Four team is remembered at the First Four, not again in the Round of 64 (review).
        s.Games.RemoveAll(g => g.Event == CollegeWorld.Madness);
        var c6 = cw.Program(six)!;
        var playIn = Tip(0, six, dog); s.Games.Add(playIn);
        Assert.Contains(CollegeNights.Stakes(cw, playIn, c6, a, c6.City, a.City), l => l.Contains("back in March"));
        s.Games[^1] = Win(0, dog, six);
        var r64 = Tip(1, five, dog); s.Games.Add(r64);
        Assert.DoesNotContain(CollegeNights.Stakes(cw, r64, b, a, b.City, a.City), l => l.Contains("back in March"));
    }

    [Fact]
    public void Played_Marches_keep_every_Cinderella_and_name_them_in_the_champions_story()
    {
        int kept = 0, recalled = 0;
        foreach (ulong seed in new ulong[] { 31, 2026 })
        {
            var (_, _, cw) = MadnessAudit.RunWorld(seed, 4);
            foreach (var h in cw.History)
                foreach (var r in h.Cinderellas ?? new())
                {
                    kept++;
                    Assert.True(CollegeWorld.IsCinderella(r.Seed, r.Reached), $"{h.Year}: {r.Seed} {r.Name} reached {r.Reached}");
                    Assert.True(r.Reached >= 3 && r.Beaten.Count == Math.Min(r.Reached, 6) - 1 + (r.Reached >= 7 ? 1 : 0), $"{r.Name}: {r.Reached} with {r.Beaten.Count} wins");
                    _out.WriteLine($"seed {seed} {MarchLegends.MarchOf(h.Year)}: {r.Seed} {r.Name} {MarchLegends.Stage(r.Reached)}, past {string.Join(", ", r.Beaten)}");
                }
            recalled += cw.History.SelectMany(h => h.Cinderellas ?? new()).Select(r => r.Id).Distinct()
                .Count(id => cw.History.Count(h => h.Cinderellas?.Any(r => r.Id == id) == true) > 1);
        }
        _out.WriteLine($"legend runs kept: {kept} in 8 Marches; programs with two: {recalled}");
        Assert.True(kept >= 2, $"only {kept} Cinderella runs in 8 Marches");
    }
}
