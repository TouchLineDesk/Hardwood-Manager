using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>Run 357: which competition a game belongs to, as its mark. One rule for the pre-game page, the score bug, the box
/// score, Home and the Schedule. It reads the game's own labels; nothing is drawn at random or saved.</summary>
public sealed partial class GameSession
{
    /// <summary>The mark of one of your club's games.</summary>
    public CompetitionBrand BrandFor(MyGame g)
    {
        if (InCollege)
            return g.Group == ScheduleFilter.Conference && MyConference is { } c ? CompetitionBrand.Conference(c)
                : g.Group == ScheduleFilter.NonConference ? CompetitionBrand.Ncaa() : CompetitionBrand.CollegeEvent(g.Competition, g.Date.Year);
        if (g.Competition == NbaCup.Name || g.Stage == NbaCup.Name) return CompetitionBrand.Cup();
        if (g.Competition == NationalCup.Name) return CompetitionBrand.NationalCup();   // run 499
        if (g.Competition == League.Name) return LeagueBrand(Names.Brand.TopShort, Names.Brand.TopShort, g.Stage, true);
        var p = World.Competitions.FirstOrDefault(x => x.Profile.Name == g.Competition)?.Profile;
        return p == null ? CompetitionBrand.League(g.Competition, "") : ProfileBrand(p, g.Stage);
    }

    /// <summary>The mark of the game being played live now (your nation's, or your club's).</summary>
    public CompetitionBrand BrandTonight(Team home, Team away)
    {
        if (LiveNational != null) return CompetitionBrand.National(LiveTournamentTitle ?? "FIBA Qualifiers");
        if (_liveCup != null) return CompetitionBrand.Cup();
        if (_liveNationalCup != null) return CompetitionBrand.NationalCup();   // run 499
        if (_liveSeries is { } se) return LeagueBrand(Names.Brand.TopShort, Names.Brand.TopShort, se.Round, true);
        if (_liveWorld is { } w) return ProfileBrand(w.comp.Profile, w.fixture.Stage);
        var opp = home == HumanTeam ? away : home;
        if (!Watching && MyGames().FirstOrDefault(g => g.Date == Today && g.Opponent == opp) is { } mine) return BrandFor(mine);
        return InCollege && !Watching ? CompetitionBrand.Ncaa() : LeagueBrand(Names.Brand.TopShort, Names.Brand.TopShort, ScheduleFilter.Regular, true);
    }

    private static CompetitionBrand LeagueBrand(string name, string sh, string stage, bool top) =>
        stage == ScheduleFilter.Regular ? CompetitionBrand.League(name, sh, top) : CompetitionBrand.Playoffs(name, sh, stage, top);

    private static CompetitionBrand ProfileBrand(CompetitionProfile p, string stage) =>
        p.Kind == CompetitionKind.Continental ? CompetitionBrand.Continental(p.Name, p.Short) : LeagueBrand(p.Name, p.Short, stage, false);

    /// <summary>The logo-file names of the game's round (a playoff series, a cup knockout, March Madness), or of the division
    /// or conference your club plays in; "" when there's none, or when it would repeat <see cref="BrandFor"/>.</summary>
    public string RoundLogoNames(MyGame g)
    {
        var shown = BrandFor(g).Names.Split('|');
        return string.Join("|", RoundNamesOf(g).Split('|').Where(n => !shown.Contains(n, StringComparer.OrdinalIgnoreCase)));   // review: the Finals' logo showed twice
    }
    private string RoundNamesOf(MyGame g)
    {
        if (InCollege)
            return g.Group == ScheduleFilter.Conference ? "" : g.Group == ScheduleFilter.NonConference ? MyConference is { } c ? CompetitionBrand.Conference(c).Names : ""
                : g.Stage == ScheduleFilter.Regular ? "" : CompetitionBrand.RoundNames(g.Competition, g.Stage);
        if (g.Competition == NbaCup.Name) return CompetitionBrand.RoundNames(NbaCup.Name, g.Stage);
        if (g.Competition == NationalCup.Name) return CompetitionBrand.RoundNames(NationalCup.Name, g.Stage);
        string said = g.Competition == League.Name ? Names.Brand.TopShort : g.Competition;
        return g.Stage is ScheduleFilter.Regular || g.Stage == NbaCup.Name ? (InNabl ? CompetitionBrand.DivisionNames(said, HumanTeam.Division) : "") : CompetitionBrand.RoundNames(said, g.Stage);
    }
}
