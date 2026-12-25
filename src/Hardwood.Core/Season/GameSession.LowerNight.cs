using Hardwood.Core.Model;
using Hardwood.Core.World;
using static Hardwood.Core.Season.PromotionRace;

namespace Hardwood.Core.Season;

/// <summary>
/// L10 (run 494, USA depth plan: "a lower-league match night … a voice that knows the table"). On a league night in a US
/// division (tiers 2–5) the commentator says what tonight does to the table before the tip ("A win tonight puts the United
/// top of the Great Lakes: the promotion place"), the result call says what it did ("That takes the United top of the Great
/// Lakes"), and the score bug carries your place ("2ND IN GREAT LAKES · 1 GB"). Read from the division's games through
/// <see cref="PromotionRace"/>: tonight's other games are played after yours, so "unless they win too" names a club that
/// could still undo it. Nothing saved; no random numbers.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>L10: a table worth talking about: from this many league games played.</summary>
    internal const int TableTalkFrom = 8;

    /// <summary>Tonight's league game in your US division, its table before it, and the opponent; null outside one.</summary>
    private (PromotionRace.State Race, Team Opp)? TableTonight(Team home, Team away)
    {
        if (!Employed || InCollege || InNabl || (home != HumanTeam && away != HumanTeam)) return null;
        if (_liveWorld is not { } w || w.fixture.Stage != CompetitionSeason.RegularSeason || HumanLeague is not { } c || w.comp != c) return null;
        return TableBefore(c, home == HumanTeam ? away : home, Today);
    }

    /// <summary>The division's table before tonight's games (<paramref name="day"/>'s results not yet in), or null.</summary>
    internal (PromotionRace.State Race, Team Opp)? TableBefore(WorldCompetition c, Team opp, DateOnly day)
    {
        var r = PromotionRace.Of(c, HumanTeam, day.AddDays(-1));
        if (r == null || r.Fate != UsaPyramid.Fate.Open || r.Me.W + r.Me.L < TableTalkFrom || r.Me.Left == 0) return null;
        return (r, opp);
    }

    /// <summary>Where you'd stand after tonight's result if nobody else in the division played: first (or level at the top),
    /// bottom (or level with it), and the club that would lead or sit on the bottom.</summary>
    private sealed record TableAfter(bool Top, bool LevelTop, bool Bottom, bool LevelBottom, int Place, double Back, PromotionRace.Club Leader, PromotionRace.Club Last, PromotionRace.Club Me, IReadOnlyList<PromotionRace.Club> Order);

    private static TableAfter After(PromotionRace.State r, Team opp, bool win)
    {
        var order = r.Order.Select(o => o.Team == r.Me.Team ? o with { W = o.W + (win ? 1 : 0), L = o.L + (win ? 0 : 1), Left = o.Left - 1 }
            : o.Team == opp ? o with { W = o.W + (win ? 0 : 1), L = o.L + (win ? 1 : 0), Left = o.Left - 1 } : o).ToList();
        // Ties keep tonight's table order (point difference), as PromotionRace does.
        var sorted = order.Select((o, i) => (o, i)).OrderByDescending(x => x.o.Pct).ThenBy(x => x.i).Select(x => x.o).ToList();
        var me = sorted.First(o => o.Team == r.Me.Team);
        int place = sorted.IndexOf(me) + 1;
        var others = sorted.Where(o => o != me).ToList();
        var bestOther = others.MaxBy(o => o.Pct)!; var worstOther = others.MinBy(o => o.Pct)!;
        bool top = me.Pct > bestOther.Pct, levelTop = me.Pct == bestOther.Pct;
        bool bottom = r.Relegates && me.Pct < worstOther.Pct, levelBottom = r.Relegates && me.Pct == worstOther.Pct;
        double back = top ? 0 : Math.Max(0, GamesBack(me, sorted[0] == me ? sorted[1] : sorted[0]));
        return new(top, levelTop, bottom, levelBottom, place, back, top ? me : bestOther, bottom ? me : worstOther, me, sorted);
    }

    /// <summary>"the promotion place", or the tier-2 version when first goes to the promotion playoff.</summary>
    private string UpPrize(PromotionRace.State r) => r.Comp.Key == UsaPyramid.Tier2 && TopLeagueDropsToTier2() ? "first place and the promotion playoff" : "the promotion place";

    /// <summary>A club still to play tonight in the division (not you, not your opponent).</summary>
    private static bool PlaysToday(PromotionRace.State r, Team t, Team opp, DateOnly day) => t != opp && t != r.Me.Team
        && r.Comp.Season.Fixtures.Any(f => f.Date == day && f.Stage == CompetitionSeason.RegularSeason && (f.HomeId == t.Id || f.AwayId == t.Id));

    /// <summary>K97 (run 546): another club in tonight's table lines: by its city when it shares a nickname with either side.</summary>
    private string Rival(Team t, Team opp) => The(t, t != opp && Presentation.ClubNames.Clash(t, opp) ? opp : HumanTeam);

    /// <summary>Review (run 494): the clubs still to play tonight whose win would bring them level with you or past you at the
    /// top after your result: ", unless the Herd win too", ", unless one of the clubs chasing wins too", or "".</summary>
    private string TopHedge(PromotionRace.State r, Team opp, DateOnly day, TableAfter a)
    {
        var threats = a.Order.Where(c => c != a.Me && PlaysToday(r, c.Team, opp, day) && (double)(c.W + 1) / (c.W + c.L + 1) >= a.Me.Pct).ToList();
        return threats.Count == 0 ? "" : threats.Count == 1 ? $", unless {Rival(threats[0].Team, opp)} win too" : ", unless one of the clubs chasing wins too";
    }

    /// <summary>Review (run 494): off the bottom only holds if a club stays below you: when every club below you after your
    /// result still plays tonight and could climb level with a win, the line is hedged.</summary>
    private string BottomHedge(PromotionRace.State r, Team opp, DateOnly day, TableAfter a)
    {
        var below = a.Order.Where(c => c != a.Me && c.Pct < a.Me.Pct).ToList();
        if (below.Count == 0 || !below.All(c => PlaysToday(r, c.Team, opp, day) && (double)(c.W + 1) / (c.W + c.L + 1) >= a.Me.Pct)) return "";
        return below.Count == 1 ? $", unless {Rival(below[0].Team, opp)} win too" : ", unless the clubs below win too";
    }

    /// <summary>L10: the commentator's lines on the table before the tip (at most two; one when a derby is also told).</summary>
    public List<string> TableTip(Team home, Team away) => TableTonight(home, away) is { } t ? TableTipLines(t.Race, t.Opp, Today, DerbyOf(home, away) != null ? 1 : 2) : new();

    internal List<string> TableTipLines(PromotionRace.State r, Team opp, DateOnly day, int most = 2)
    {
        var lines = new List<(int Weight, string Text)>();
        string us = Cap(The(HumanTeam, opp)), div = $"the {r.Division}", prize = UpPrize(r);
        var win = After(r, opp, true); var loss = After(r, opp, false);
        string Could(PromotionRace.Club c) => PlaysToday(r, c.Team, opp, day) && c.Team != opp ? " can" : "";
        // The top of the division.
        if (r.UpAlive)
        {
            if (!r.First && win.Top) lines.Add((3, $"A win tonight puts {The(HumanTeam, opp)} top of {div}{TopHedge(r, opp, day, win)}: {prize}."));
            else if (!r.First && win.LevelTop) lines.Add((2, $"A win tonight pulls {The(HumanTeam, opp)} level with {Rival(win.Leader.Team, opp)} at the top of {div}{TopHedge(r, opp, day, win)}."));
            else if (r.First && r.Back < 0 && !loss.Top)
            {
                var chaser = loss.Leader;
                string by = Games(-r.Back);
                lines.Add((3, loss.LevelTop
                    ? $"{us} top {div} by {by}. Lose tonight and {Rival(chaser.Team, opp)}{Could(chaser)} draw level at the top."
                    : $"{us} top {div} by {by}. Lose tonight and {Rival(chaser.Team, opp)}{(Could(chaser).Length > 0 ? " can go top with a win" : " go top")}."));
            }
            else if (r.First) lines.Add((1, r.Back < 0 ? $"{us} top {div} by {Games(-r.Back)}, and a win keeps them in {prize}." : $"{us} are level at the top of {div}, and a win tonight is worth more than most."));
            else if (Worth(r)) lines.Add((1, $"{us} are {AwardsEngine.Ordinal(r.Place)} in {div}, {Games(r.Back)} back of {Rival(r.Leader.Team, opp)}, with {Games(r.Me.Left)} to play."));
        }
        // The bottom (tiers 2–4 send last down).
        if (r.DownAlive)
        {
            if (r.Bottom && !win.Bottom && !win.LevelBottom) lines.Add((3, $"A win tonight lifts {The(HumanTeam, opp)} off the bottom of {div}{BottomHedge(r, opp, day, win)}, out of the relegation place."));
            else if (r.Bottom && win.LevelBottom) lines.Add((2, $"A win tonight pulls {The(HumanTeam, opp)} level with {Rival(win.Last.Team, opp)} at the bottom of {div}."));
            else if (!r.Bottom && loss.Bottom) lines.Add((3, $"Lose tonight and {The(HumanTeam, opp)} drop to the bottom of {div}, the relegation place."));
            else if (!r.Bottom && loss.LevelBottom) lines.Add((2, $"Lose tonight and {The(HumanTeam, opp)} are level with {Rival(loss.Last.Team, opp)} at the bottom of {div}."));
            else if (r.Bottom) lines.Add((1, $"{us} are bottom of {div}, {Games(-r.AboveLast)} from safety, with {Games(r.Me.Left)} to play."));
            else if (Worth(r) && r.AboveLast <= 2) lines.Add((1, $"{us} are {Games(r.AboveLast)} clear of the bottom of {div}, with {Games(r.Me.Left)} to play."));
        }
        // A line about what tonight changes says enough: the plain where-they-stand lines go only on a night that changes nothing.
        if (lines.Any(l => l.Weight >= 2)) lines.RemoveAll(l => l.Weight < 2);
        return lines.OrderByDescending(l => l.Weight).Take(most).Select(l => l.Text).ToList();
    }

    /// <summary>L10: the result call's line on the table ("That takes the United top of the Great Lakes"), or null.</summary>
    public string? TableResult(Team home, Team away, bool homeWon) =>
        TableTonight(home, away) is { } t ? TableResultLine(t.Race, t.Opp, homeWon == (home == HumanTeam), Today) : null;

    internal string? TableResultLine(PromotionRace.State r, Team opp, bool won, DateOnly day)
    {
        var a = After(r, opp, won);
        string us = The(HumanTeam, opp), div = $"the {r.Division}";
        string still = TopHedge(r, opp, day, a).Length > 0 ? " for tonight at least" : "";
        if (a.Top && !r.First) return $"That takes {us} top of {div}{still}: {UpPrize(r)}";
        if (a.Top && r.First) return r.Back >= -1.5 ? $"{Cap(us)} stay top of {div}" : null;
        if (a.LevelTop && !(r.First && r.Back == 0)) return won ? $"That pulls {us} level at the top of {div}" : $"{Cap(us)} are caught at the top of {div}";
        if (r.First && !a.Top && !a.LevelTop) return $"{Cap(us)} lose top spot in {div}";
        if (r.Relegates)
        {
            if (r.Bottom && !a.Bottom && !a.LevelBottom) return $"That lifts {us} off the bottom of {div}{(BottomHedge(r, opp, day, a).Length > 0 ? " for tonight at least" : "")}";
            if (r.Bottom && a.LevelBottom && won) return $"That pulls {us} level at the bottom of {div}";
            if (!r.Bottom && a.Bottom) return $"{Cap(us)} drop to the bottom of {div}, the relegation place";
            if (!r.Bottom && r.AboveLast > 0 && a.LevelBottom) return $"{Cap(us)} are level with the bottom of {div} now";
        }
        return null;
    }

    /// <summary>L10: the score bug's place in the table ("2ND IN GREAT LAKES · 1 GB"), or "" outside a US division's league game.</summary>
    public string TableChip(Team home, Team away)
    {
        if (!Employed || InCollege || InNabl || (home != HumanTeam && away != HumanTeam)) return "";
        if (_liveWorld is not { } w || w.fixture.Stage != CompetitionSeason.RegularSeason || HumanLeague is not { } c || w.comp != c) return "";
        var r = PromotionRace.Of(c, HumanTeam, Today.AddDays(-1));
        if (r == null || r.Me.W + r.Me.L == 0) return "";
        string place = AwardsEngine.Ordinal(r.Place).ToUpperInvariant(), div = r.Division.ToUpperInvariant();
        return r.First ? r.Back < 0 ? $"1ST IN {div}" : $"TIED 1ST IN {div}" : $"{place} IN {div} · {r.Back:0.#} GB";
    }
}
