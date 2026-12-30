using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Names;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// K82's other half (run 562, critic #44): a one-game knockout says what is at stake. A EuroLeague play-in with the loser out had 0 of
/// 1,130 commentary lines about it, because <see cref="LiveSeriesAtTip"/> speaks only for a round that needs more than one win. The same
/// four lines (the tip, the second half, five minutes left, the horn), the final board and the postgame desk. Words only: read from the
/// round as it stood at the tip, and nothing is drawn.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>A single knockout game: the competition and the round as they are said, what the winner and the loser get ("goes to
    /// the semi-final" and "go to the semi-final"), the prize as a noun, and the last round.</summary>
    /// <param name="LoserStays">The loser plays again (the play-in's 7 v 8).</param>
    public sealed record OneGameAtTip(string Event, string Round, string WinnerGoes, string WinnersGo, string Prize, string LoserIs, string LosersAre,
        bool Title = false, bool LoserStays = false, bool IsCup = false);

    /// <summary>Tonight's single knockout game between these two clubs, or null (a series, a league night, college and national games,
    /// which have their own voice).</summary>
    public OneGameAtTip? OneGameTonight(Team home, Team away)
    {
        if (InCollege && !Watching) return null;
        bool Pair(int a, int b) => a == home.Id && b == away.Id || a == away.Id && b == home.Id;
        if (_liveCup is { } cup && Pair(cup.HomeId, cup.AwayId))
            return CupGame(NbaCup.Name, cup.Round.ToLowerInvariant(), cup.Round == NbaCup.Final ? null : cup.Round == NbaCup.SemiFinal ? "final" : "semi-final");
        if (_liveNationalCup is { } tie && Pair(tie.HomeId, tie.AwayId))
            return CupGame(NationalCup.Name, NationalCup.Word(tie.Round), tie.Round >= NationalCup.Final ? null : NationalCup.Word(tie.Round + 1));
        if (_liveSeries is { WinsNeeded: 1 } se && Pair(se.Higher.Id, se.Lower.Id))
            return se.Round.EndsWith("7/8", StringComparison.Ordinal) ? PlayIn(Brand.TopShort, 1, 7, 8, "seed", out_: "")
                : se.Round.EndsWith("9/10", StringComparison.Ordinal) ? PlayIn(Brand.TopShort, 2, 7, 8, "seed", out_: "")
                : IsPlayIn(se.Round) ? PlayIn(Brand.TopShort, 3, 7, 8, "seed", out_: "") : null;
        var found = _liveWorld ?? World.Playing.SelectMany(c => c.Season.Fixtures.Where(f => f.Date == Today && f.SeriesId != null && Pair(f.HomeId, f.AwayId)).Select(f => ((WorldCompetition comp, Fixture fixture)?)(c, f))).FirstOrDefault();
        if (found is not { } w || !Pair(w.fixture.HomeId, w.fixture.AwayId) || w.comp.Season.Series.FirstOrDefault(s => s.Id == w.fixture.SeriesId) is not { BestOf: 1 } ss) return null;
        var p = w.comp.Profile;
        string name = p.Name, outOf = p.Kind == CompetitionKind.Continental ? $" of the {name}" : "";
        int last = p.Playoffs.Length == 0 ? 8 : p.Playoffs[0].Teams;
        if (ss.Round is GameWorld.PlayInHigh or GameWorld.PlayInLow or GameWorld.PlayInFinal)
            return PlayIn(name, ss.Round == GameWorld.PlayInHigh ? 1 : ss.Round == GameWorld.PlayInLow ? 2 : 3, last - 1, last, "place", outOf);
        int at = Array.FindIndex(p.Playoffs, r => r.Name == ss.Round);
        if (at < 0) return null;   // a third-place or bronze game: nothing to go on to
        return at == p.Playoffs.Length - 1
            ? new(name, Single(ss.Round), "takes the title", "take the title", "the title", "finishes second", "finish second", Title: true)
            : Through(name, Single(ss.Round), Single(p.Playoffs[at + 1].Name), outOf, plural: p.Playoffs[at + 1].BestOf > 1 || p.Playoffs[at + 1].Teams > 2);
    }

    private static OneGameAtTip CupGame(string name, string round, string? next) => next == null
        ? new(name, round, "lifts the cup", "lift the cup", "the cup", "goes home with nothing", "go home with nothing", Title: true, IsCup: true)
        : Through(name, round, next, $" of the {name}", plural: false) with { IsCup = true };

    private static OneGameAtTip Through(string name, string round, string next, string outOf, bool plural)
    {
        string to = $"the {next}{(plural && next.EndsWith("final", StringComparison.Ordinal) && next != "final" ? "s" : "")}";
        return new(name, round, $"goes to {to}", $"go to {to}", to, $"is out{outOf}", $"are out{outOf}");
    }

    /// <summary>The play-in's three games: 1 = the one with two lives, 2 = the way to the last game, 3 = the last game.</summary>
    private static OneGameAtTip PlayIn(string name, int game, int high, int last, string word, string out_)
    {
        string the = word == "seed" ? "the " : "", h = $"{the}{Ordinal(high)} {word}", l = $"{the}{Ordinal(last)} {word}";
        return game switch
        {
            1 => new(name, "play-in", $"takes {h} and a place in the playoffs", $"take {h} and a place in the playoffs", $"{h} and the playoffs",
                $"gets one more game, for {l}", $"get one more game, for {l}", LoserStays: true),
            2 => new(name, "play-in", $"plays on for {l}", $"go on to play for {l}", $"a last game for {l}", $"is out{out_}", $"are out{out_}"),
            _ => new(name, "play-in", $"takes {l}, the last in the playoffs", $"take {l}, the last in the playoffs", $"{l} and the playoffs", $"is out{out_}", $"are out{out_}"),
        };
    }

    /// <summary>"Final Four semi-finals" → "Final Four semi-final".</summary>
    private static string Single(string round)
    {
        string r = round.ToLowerInvariant().Replace("final four", "Final Four");
        return r.EndsWith("finals", StringComparison.Ordinal) ? r[..^1] : r;
    }

    public static string OneGameTipLine(OneGameAtTip g) =>
        g.Title ? $"The {g.Event} {g.Round}, one game: the winner {g.WinnerGoes}."
        : $"{g.Event} {g.Round}, one game: the winner {g.WinnerGoes}; the loser {g.LoserIs}.";

    public static string OneGameSecondHalfLine(OneGameAtTip g, string home, string away, int homePts, int awayPts)
    {
        string now = homePts == awayPts ? $"it's level at {homePts}" : homePts > awayPts ? $"{home} lead {homePts}-{awayPts}" : $"{away} lead {awayPts}-{homePts}";
        return $"One half left in this {g.Event} {g.Round}, and {now}. The winner {g.WinnerGoes}{(g.Title ? "" : $"; the loser {g.LoserIs}")}.";
    }

    /// <summary>Five minutes from the end; null in a blowout (more than 15).</summary>
    public static string? OneGameLateLine(OneGameAtTip g, string home, string away, int homePts, int awayPts)
    {
        if (Math.Abs(homePts - awayPts) > 15) return null;
        if (homePts == awayPts) return $"Five minutes to play, level at {homePts}, and {g.Prize} for whoever wins it.";
        var (lead, trail) = homePts > awayPts ? (home, away) : (away, home);
        return $"Five minutes to play, and {lead} are five minutes from {g.Prize}. {trail} need a run"
            + (g.Title ? "." : g.LoserStays ? ", or it comes down to one more game." : $", or they {g.LosersAre}.");
    }

    /// <summary>The horn: what each side goes on to. The crown is the winner's verb for a title won.</summary>
    public static (string Line, string? Crown) OneGameResultLine(OneGameAtTip g, string home, string away, bool homeWon)
    {
        string w = homeWon ? home : away, l = homeWon ? away : home;
        return g.Title ? ($"One game for {g.Prize}, and it goes to {w}; {l} {g.LosersAre}", g.IsCup ? $"win the {g.Event}" : $"are {g.Event} champions")
            : ($"{w} {g.WinnersGo}; {l} {g.LosersAre}", null);
    }

    /// <summary>Your side's outcome in a sentence for the desk ("Panathinaikos are out of the EuroLeague."), and in two or three
    /// words for each side ("Through", "Out").</summary>
    public static string OneGameOutcome(OneGameAtTip g, string us, bool won) =>
        g.Title ? won ? $"{us} win the {g.Event}!" : $"{us} lose the {g.Event} {g.Round}."
        : $"{us} {(won ? g.WinnersGo : g.LosersAre)}.";
    public static string OneGameWord(OneGameAtTip g, bool won) =>
        won ? g.Title ? "Champions" : "Through" : g.Title ? "Runners-up" : g.LoserStays ? "One more game" : "Out";
}
