using Hardwood.Core.College;
using Hardwood.Core.Graphics;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;

namespace Hardwood.Core.Presentation;

/// <summary>What is stained into the wood of a club's own floor in the pixel view.</summary>
public enum WoodArt { None, Skyline, State, TwoTone }

/// <summary>A floor's own picture: a skyline made up for the town (none of its buildings is a real one), the outline of the state, or a second tone of wood inside the arcs.</summary>
/// <param name="State">The state's two letters, for its outline; else "".</param>
/// <param name="Place">The kind of place (<see cref="TownBoard.Place"/>), for what stands behind a skyline, or "".</param>
public sealed record FloorArt(WoodArt Kind, string State, string Place, int Seed);

/// <summary>A cup played on a painted floor of its own. <paramref name="Own"/>: in the home club's building, so the paint begins with its colours; else the cup's.</summary>
public sealed record CupLook(string Cup, bool Own, int Seed);

/// <summary>What sort of trophy stands in a club's case, the biggest first.</summary>
public enum CaseKind { National, League, Continental, Cup, Conference, FinalFour }
/// <param name="Label">Its few letters for the shelf ("NBA").</param>
/// <param name="Count">How many the game knows of. <paramref name="Last"/>: the year of the last one, where it knows only those since the career began; null: the number is all of them.</param>
/// <param name="Yours">You were the coach for at least one of them.</param>
public sealed record CaseCup(CaseKind Kind, string Label, int Count, bool Yours, int? Last = null);

/// <summary>
/// Visual run V22 (`claude/danny-pixel-100-ideas-dec28.md`, group 5): the building's own things: what the club has won, for the glass case by the tunnel, the picture in its wood, and the painted floor of a cup night. Read from the save;
/// nothing here is drawn at random, changes the game or is saved.
/// </summary>
public sealed partial record ArenaNight
{
    /// <summary>What the home club has won as far as the game knows, three kinds at most; null: nobody's own building, or a club whose past the game doesn't know, so no case. The case is the same size whatever is in it.</summary>
    public IReadOnlyList<CaseCup>? Case { get; init; }
    public FloorArt? Wood { get; init; }
    public CupLook? CupNight { get; init; }

    public const int CaseMost = 3;

    private ArenaNight WithBuilding(GameSession s, Team home, Team away, CollegeGame? game, bool college, bool nation)
    {
        if (nation) return this; var cup = CupOf(s, home, away, game, college);
        return this with { Case = Shared ? null : CaseOf(s, home, college), Wood = Shared || cup != null ? null : ArtOf(s, home, college), CupNight = cup };
    }

    /// <summary>The cup tonight is a night of, when it has a floor of its own: the two American cups, a continental cup's knockout rounds, a college's early-season event. The third-place games and the long league phase of a continental cup are played on the ordinary floor.</summary>
    private CupLook? CupOf(GameSession s, Team home, Team away, CollegeGame? game, bool college)
    {
        if (Theme.Kind is not (NightKind.Cup or NightKind.Final) || Theme.Floor == "3RD PLACE") return null;
        CupLook Look(string cup, bool own) => new(cup, own, Steady(own ? $"{cup}|{home.City}|{home.Name}" : cup));
        if (college) return game is { Event: { } ev } && Theme.Kind == NightKind.Cup && game.IsNeutral() ? Look(ev, false) : null;
        if (s.LiveSeriesAtTip(home, away) != null || s.LiveSeries != null) return null;
        if (s.LiveCup is { } tie) return Look(NbaCup.Name, !tie.Neutral);
        if (s.LiveNationalCup != null) return Look(NationalCup.Name, true);
        if (s.LiveCompetition is { Kind: CompetitionKind.Continental } comp) return s.World.FixturesOf(home.Id).Any(x => x.fixture.Date == s.Today && (x.fixture.AwayId == away.Id || x.fixture.HomeId == away.Id) && x.fixture.Stage != CompetitionSeason.RegularSeason) ? Look(comp.Name, false) : null;
        return s.InNabl && s.CupGroupNight(home, away, s.Today) != null ? Look(NbaCup.Name, true) : null;
    }
    private static int Steady(string of) { uint h = 2166136261; foreach (char c in of) h = unchecked((h ^ c) * 16777619); h ^= h >> 15; h = unchecked(h * 2246822519); return (int)((h ^ h >> 13) % 1_000_000); }

    /// <summary>Which picture a club has in its wood: about two in three American pros a skyline or their state, some two tones, the rest the pattern they had. A school whose real floor is on record keeps it; one without has its state or none.</summary>
    internal static FloorArt? ArtOf(GameSession s, Team home, bool college)
    {
        int seed = ClubIdentity.Pick(home, "wood art", 1_000_000), pick = ClubIdentity.Pick(home, "wood art kind", 12); string state = StateOf(s, home) ?? (s.League.Teams.Contains(home) ? Derbies.State(home) ?? "" : ""); bool shape = StateShapes.Of(state).Count > 0;
        if (college) return shape && !CourtRecords.HasRecord(home.City) && CourtRecords.For(home).Wood != WoodTone.TwoTone && pick < 7 ? new(WoodArt.State, state, "", seed) : null;
        bool abroad = state.Length == 0, town = ArenaHall.SizeOf(home.ArenaCapacity) == HallSize.Arena; string place = TownBoard.Place(abroad ? null : state, TownBoard.CountryOf(home)) ?? "";
        var kind = abroad ? pick < 4 && town ? WoodArt.Skyline : pick is >= 4 and < 7 ? WoodArt.TwoTone : WoodArt.None : pick < 4 ? town ? WoodArt.Skyline : WoodArt.State : pick < 8 ? WoodArt.State : pick < 10 ? WoodArt.TwoTone : WoodArt.None;
        if (kind == WoodArt.State && !shape) kind = WoodArt.Skyline; return kind == WoodArt.None ? null : new(kind, kind == WoodArt.State ? state : "", place, seed);
    }

    /// <summary>
    /// What the club has won, by kind, as its own pages have it; null where there is nothing to show and the game keeps no history from before the career to say whether there ever was. A kind the game knows from the start of the sport (the top league, the
    /// national title, Final Fours) has its number; one it only knows since the career began has the year of the last, for a number would read as all of them.
    /// </summary>
    internal static IReadOnlyList<CaseCup>? CaseOf(GameSession s, Team home, bool college)
    {
        var mine = s.CoachedSeasons(toTheEnd: true); bool Me(int season) => mine.Contains((home.Id, season)); var x = new List<CaseCup>();
        void Ever(CaseKind kind, string label, int count, IEnumerable<int> seasons) { if (count > 0) x.Add(new(kind, label, count, seasons.Any(Me))); }
        void Since(CaseKind kind, string label, List<int> seasons) { if (seasons.Count > 0) x.Add(new(kind, label, seasons.Count, seasons.Any(Me), seasons.Max() + 1)); }
        if (college)
        {
            var cw = s.World.College!; var past = cw.PastOf(home); Ever(CaseKind.National, "NCAA", past.Titles, past.TitleYears.Select(y => y - 1));
            Since(CaseKind.Conference, "CONF", cw.Awards.Select(a => a.Year).Append(cw.Season.Year).Distinct().Where(y => cw.ConferenceHonourOf(home.Id, y) is var h && (h.Regular || h.Tournament)).ToList());
            Ever(CaseKind.FinalFour, "F4", past.FinalFours, past.FinalFourYears.Select(y => y - 1)); return x.Take(CaseMost).ToList();
        }
        bool nba = s.League.Teams.Contains(home); if (nba || s.PyramidLevelOf(home) > 0) { var top = Eras.ProTitleYears(s, home); Ever(CaseKind.League, Names.Brand.TopShort, top.Count, top.Select(y => y - 1)); }
        List<int> Of(CompetitionKind kind) => s.World.Competitions.Where(c => c.Profile.Kind == kind).SelectMany(c => c.History).Where(r => r.ChampionId == home.Id).Select(r => r.Season).ToList();
        Since(CaseKind.Continental, "INTL", Of(CompetitionKind.Continental)); Since(CaseKind.League, "LEAGUE", Of(CompetitionKind.Domestic));
        // (Whose a cup is, his own book says: it is won in the middle of a season.)
        var cups = s.League.Cup.Winners.Where(w => w.WinnerId == home.Id).Select(w => NbaCup.KnockoutNights(w.Season).final.Year).Concat(s.League.NationalCup.Winners.Where(w => w.WinnerId == home.Id).Select(w => NationalCup.Nominal(w.Season, NationalCup.Final).Year)).ToList();
        if (cups.Count > 0) x.Add(new(CaseKind.Cup, "CUP", cups.Count, s.CoachCups().Any(c => c.TeamId == home.Id && c.Cup != Postseason.ThirdPlaceName), cups.Max()));
        // Where there are more kinds than places, the first stays, and then yours.
        return x.Count == 0 && !nba ? null : x.Take(1).Concat(x.Skip(1).OrderByDescending(c => c.Yours)).Take(CaseMost).ToList();
    }
}
