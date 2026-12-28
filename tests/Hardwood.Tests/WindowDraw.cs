using Hardwood.Core.International;
using Hardwood.Core.Season;

namespace Hardwood.Tests;

/// <summary>Run 563: the November window's draw follows how strong the nations are, so a change to made-up players' ratings can give France a bye. The tests
/// about the call-up's days and the clashes need France to play from the first day, twice on a day the Spurs play too: this finds a world where they do.</summary>
internal static class WindowDraw
{
    private static readonly Lazy<ulong> _seed = new(() =>
    {
        foreach (ulong seed in new ulong[] { 2026, 31, 77, 5, 9, 12 })
        {
            var s = With(seed, "FRA", "France", null);
            while (s.MyCallUp == null) s.AdvanceDay();
            if (s.MyNationalClashes.Count >= 2 && s.MyNationalWindowGames.Min(g => g.Fixture.Day) == new DateOnly(2026, 11, 26)) return seed;
        }
        throw new InvalidOperationException("no world where France plays from the 26th and clashes twice");
    });

    /// <summary>The Spurs' coach with a nation's job on October 16; France plays from November 26, and clashes twice, in November's window.</summary>
    public static GameSession Spurs(string code, string name, string? save = null) => With(code == "FRA" ? _seed.Value : 2026, code, name, save);

    private static GameSession With(ulong seed, string code, string name, string? save)
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
        var s = GameSession.NewGame(seed, league.Teams.First(t => t.Abbreviation == "SAS").Id, save);
        while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
        s.NationalJobState.Offers.Clear();
        s.NationalJobState.Offers.Add(new NationalOffer(code, name, 1, s.Today, s.Today.AddDays(14)));
        if (!s.AcceptNationalOffer(code)) throw new InvalidOperationException($"{name} said no");
        return s;
    }
}
