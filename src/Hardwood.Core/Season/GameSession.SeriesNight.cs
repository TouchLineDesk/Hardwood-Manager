using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// K82 (run 502, critic #38–#39): a playoff series game's voice knows the series. Playoff Game 4 and Game 5 had 0 lines about
/// the series in about 1,400 each (the bug and the studio knew). The tip names the game, the series score and what tonight
/// does; the second half opens with it; five minutes from the end it says what the leader is about to win; the final horn
/// says where the series stands. Words only: read from the series as it stood at the tip, and nothing is drawn.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>K82: a series as it stood before tonight's game, from the home side's view. <see cref="Need"/> is the wins
    /// that take it; <see cref="Title"/> is the competition's last round.</summary>
    public sealed record SeriesAtTip(string Round, int HomeWins, int AwayWins, int Need, bool Title, PromotionPrize? Promotion = null)
    {
        public int Game => HomeWins + AwayWins + 1;
        /// <summary>H931 (run 570): the series for third place: it has a winner, but no champion.</summary>
        public bool ForThird => Round == Postseason.ThirdFinal;
    }

    /// <summary>K82: tonight's live series game (the top league's playoffs, or a league or continental series abroad), as it
    /// stood at the tip; null for anything else, a single-game round included.</summary>
    public SeriesAtTip? LiveSeriesAtTip(Team home, Team away)
    {
        if (_liveSeries is { } se && !se.Complete && se.WinsNeeded > 1 && (se.Higher == home || se.Lower == home))
        {
            bool higherHome = se.Higher == home;
            return new SeriesAtTip(se.Round, higherHome ? se.HigherWins : se.LowerWins, higherHome ? se.LowerWins : se.HigherWins, se.WinsNeeded,
                se.Round == "Finals");
        }
        if (_liveWorld is { } w && w.fixture.SeriesId is { } id && w.comp.Season.Series.FirstOrDefault(s => s.Id == id) is { } ss
            && !ss.Complete && ss.WinsNeeded > 1 && (ss.HighId == home.Id || ss.LowId == home.Id))
        {
            bool highHome = ss.HighId == home.Id;
            int last = w.comp.Season.Series.Count == 0 ? 0 : w.comp.Season.Series.Max(s => s.RoundIndex);
            return new SeriesAtTip(ss.Round, highHome ? ss.HighWins : ss.LowWins, highHome ? ss.LowWins : ss.HighWins, ss.WinsNeeded,
                ss.RoundIndex >= last && !Postseason.IsThirdPlace(ss.Round) && ss.Round.Contains("Final", StringComparison.OrdinalIgnoreCase) && !ss.Round.Contains("Semi", StringComparison.OrdinalIgnoreCase)
                    && !ss.Round.Contains("Quarter", StringComparison.OrdinalIgnoreCase) && !ss.Round.Contains("Conference", StringComparison.OrdinalIgnoreCase),
                UsaPyramid.IsPromotion(ss.Round) ? new PromotionPrize($"the {Hardwood.Core.Names.Brand.Top}", Tier2Name, highHome) : null);   // K98 (run 554)
        }
        return null;
    }

    /// <summary>K82 (bug run B9): the score bug's line with the series as tonight's result leaves it: "… · GAME 2 · SET LEAD 1-0" becomes
    /// "… · GAME 2 · SET WIN 2-0", and Game 1, which had nothing to say, gets its "LEAD 1-0".</summary>
    public static string SlotAfter(string slot, SeriesAtTip s, Team home, Team away, bool homeWon)
    {
        int hw = s.HomeWins + (homeWon ? 1 : 0), aw = s.AwayWins + (homeWon ? 0 : 1);
        if (s.HomeWins + s.AwayWins > 0 && slot.LastIndexOf(" · ", StringComparison.Ordinal) is > 0 and var cut
            && slot.EndsWith($" {Math.Max(s.HomeWins, s.AwayWins)}-{Math.Min(s.HomeWins, s.AwayWins)}", StringComparison.Ordinal)) slot = slot[..cut];
        string leader = (hw > aw ? home : away).Abbreviation.ToUpperInvariant(), score = $"{Math.Max(hw, aw)}-{Math.Min(hw, aw)}";
        return $"{slot} · {(hw == aw ? "SERIES" : Math.Max(hw, aw) >= s.Need ? $"{leader} WIN" : $"{leader} LEAD")} {score}";
    }

    private static string SeriesStatus(SeriesAtTip s, string home, string away, int hw, int aw) =>
        hw + aw == 0 ? "the series starts tonight"
        : hw == aw ? $"the series tied {hw}-{aw}"
        : hw > aw ? $"{home} lead the series {hw}-{aw}" : $"{away} lead the series {aw}-{hw}";

    /// <summary>"the title", "a place in the NBA" (a promotion playoff), or "the series".</summary>
    private static string Prize(SeriesAtTip s) => s.Promotion is { } p ? $"a place in {p.Up}" : s.Title ? "the title" : s.ForThird ? "third place" : "the series";

    /// <summary>K98 (run 554): what winning a promotion playoff does for a side: "go up to the NBA", or "stay in the NBA".</summary>
    private static string Fate(PromotionPrize p, bool home) => home == p.HomeFromBelow ? $"go up to {p.Up}" : $"stay in {p.Up}";

    /// <summary>K82: the tip's line: the round, the game, the series score and what tonight does.</summary>
    public static string SeriesTipLine(SeriesAtTip s, string home, string away)
    {
        int hw = s.HomeWins, aw = s.AwayWins, close = s.Need - 1;
        string head = $"{s.Round}, Game {s.Game}: {SeriesStatus(s, home, away, hw, aw)}.";
        string stakes = s.Promotion is { } p && hw + aw == 0 ? $"First to {s.Need} plays in {p.Up} next season; the loser plays in {p.Down}."
            : s.Promotion is { } q && hw == close && aw == close ? $"Game {s.Game} decides it: the winner plays in {q.Up} next season, the loser in {q.Down}."
            : s.Promotion is { } r && hw == close ? $"Win tonight and {home} {Fate(r, true)}; {away} have to win to stay alive."
            : s.Promotion is { } t && aw == close ? $"Win tonight and {away} {Fate(t, false)}; {home} have to win to stay alive."
            : hw == close && aw == close ? $"Game {s.Game} decides it: win or go home, and the winner takes {Prize(s)}."
            : hw == close ? $"Win tonight and {home} take {Prize(s)}; {away} have to win to stay alive."
            : aw == close ? $"Win tonight and {away} take {Prize(s)}; {home} have to win to stay alive."
            : hw == aw ? (hw == 0 ? $"First to {s.Need} takes {Prize(s)}." : $"Tonight's winner goes {hw + 1}-{aw} up, {s.Need - hw - 1} {(s.Need - hw - 1 == 1 ? "win" : "wins")} from {Prize(s)}.")
            : hw > aw ? $"{home} can go {hw + 1}-{aw} up; {away} can make it {hw}-{aw + 1}."
            : $"{away} can go {aw + 1}-{hw} up; {home} can make it {aw}-{hw + 1}.";
        return $"{head} {stakes}";
    }

    /// <summary>K82: the second half's first line: the game, the series and the score.</summary>
    public static string SeriesSecondHalfLine(SeriesAtTip s, string home, string away, int homePts, int awayPts)
    {
        string now = homePts == awayPts ? $"it's level at {homePts}" : homePts > awayPts ? $"{home} lead {homePts}-{awayPts}" : $"{away} lead {awayPts}-{homePts}";
        return $"Second half of Game {s.Game}, {SeriesStatus(s, home, away, s.HomeWins, s.AwayWins)}, and {now}.{(s.Promotion is { } p ? $" A place in {p.Up} is on the line." : "")}";
    }

    /// <summary>K82: five minutes from the end of a close game: what the side ahead is about to take. Null in a blowout
    /// (more than 15) or a tie.</summary>
    public static string? SeriesLateLine(SeriesAtTip s, string home, string away, int homePts, int awayPts)
    {
        if (homePts == awayPts || Math.Abs(homePts - awayPts) > 15) return null;
        bool homeAhead = homePts > awayPts;
        string lead = homeAhead ? home : away, trail = homeAhead ? away : home;
        int lw = (homeAhead ? s.HomeWins : s.AwayWins) + 1, tw = homeAhead ? s.AwayWins : s.HomeWins;
        string what = lw >= s.Need ? (s.Promotion != null ? Prize(s) : s.Title || s.ForThird ? Prize(s) : $"winning the series {lw}-{tw}")
            : lw == tw ? $"levelling the series {lw}-{tw}"
            : lw > tw ? $"a {lw}-{tw} series lead" : $"cutting it to {tw}-{lw}";
        string tail = tw == s.Need - 1 && lw < s.Need ? $" {trail} are five minutes from {(s.Promotion != null ? Prize(s) : s.Title || s.ForThird ? Prize(s) : "the next round")} the other way." : "";
        return $"Five minutes to play in Game {s.Game}, and {lead} are five minutes from {what}." + (lw >= s.Need ? $" {trail} need a run." : tail);
    }

    /// <summary>K82: the final horn's line: where the series stands now. The crown is the winner's verb for a title won.</summary>
    public static (string Line, string? Crown) SeriesResultLine(SeriesAtTip s, string home, string away, bool homeWon)
    {
        int hw = s.HomeWins + (homeWon ? 1 : 0), aw = s.AwayWins + (homeWon ? 0 : 1);
        string w = homeWon ? home : away, l = homeWon ? away : home;
        int ww = Math.Max(hw, aw), lw = Math.Min(hw, aw);
        // K98 (run 554): the last words of a promotion playoff are about the leagues, and the call is "MAINE ARE GOING UP!".
        if (ww >= s.Need && s.Promotion is { } p)
            return homeWon == p.HomeFromBelow
                ? ($"{w} win the promotion playoff {ww}-{lw} and go up to {p.Up}; {l} go down to {p.Down}", "are going up")
                : ($"{w} win the promotion playoff {ww}-{lw} and stay in {p.Up}; {l} stay in {p.Down}", "stay up");
        if (ww >= s.Need)
            return s.ForThird ? ($"{w} win the {s.Round.ToLowerInvariant()} {ww}-{lw} and finish third; {Possessive(l)} season is over", null)
                : s.Title ? ($"{w} win the {s.Round} {ww}-{lw}; {Possessive(l)} season is over", "are champions")
                : ($"{w} win the series {ww}-{lw}; {Possessive(l)} season is over", null);
        if (hw == aw) return ($"The series is tied {hw}-{aw}, first to {s.Need}", null);
        string leader = hw > aw ? home : away;
        return ww == s.Need - 1
            ? ($"{leader} lead the series {ww}-{lw}, one win from {Prize(s)}", null)
            : ($"{leader} lead the series {ww}-{lw}", null);
    }
}
