namespace Hardwood.Core.College;

/// <summary>Run 277 (Danny's Dec 1 note `-nonconference`): one option of the non-conference plan in plain words.</summary>
/// <param name="Title">The option as the page names it.</param>
/// <param name="What">What it is.</param>
/// <param name="Changes">What it changes for this program, with its own numbers.</param>
public sealed record ScheduleOptionGuide(string Title, string What, string Changes);

/// <summary>Run 277: the non-conference plan explained for one program, with a recommendation built from its own numbers.</summary>
public sealed record NonConferenceGuide(
    string Standing,
    IReadOnlyList<ScheduleOptionGuide> Mixes,
    ScheduleOptionGuide Holiday,
    ScheduleOptionGuide Showcase,
    string Unchanged,
    ScheduleMix RecommendedMix,
    bool RecommendShowcase,
    string Recommendation,
    string Why);

public sealed partial class CollegeWorld
{
    /// <summary>Run 277: the margin the guide's "a win" and "a loss" assume (a typical college result).</summary>
    public const int GuideMargin = 10;
    /// <summary>Run 277: a program at or inside this NET rank is in at-large range; the bubble runs to <see cref="GuideBubbleNet"/>.</summary>
    public const int GuideSafeNet = 30, GuideBubbleNet = 75, GuideLongShotNet = 150;

    /// <summary>The win chance of a side rated <paramref name="me"/> against <paramref name="opp"/> (the rating's own formula).</summary>
    private static double WinChance(double me, double opp, double edge) => 1 / (1 + Math.Pow(10, (opp - me - edge) / 400));

    /// <summary>K107 (run 574): the rating points one certain result by <see cref="GuideMargin"/> is worth on Selection Sunday, as one of a
    /// season's thirty games (<see cref="ResultsRatings"/>: the scale over the pull of the other results; run 591: measured at 34 against another league, 29 in its own).</summary>
    public const double ResultWorth = 32;

    /// <summary>What a result by <see cref="GuideMargin"/> points moves the committee's rating by the end of the season.</summary>
    private static double Swing(double me, double opp, double edge, bool win) => ResultWorth * ((win ? 1 : 0) - WinChance(me, opp, edge));

    /// <summary>How many NET places a rating move of <paramref name="delta"/> is worth for <paramref name="id"/> today.</summary>
    private int NetPlaces(int id, double delta, Func<int, double> rating)
    {
        double now = rating(id), then = now + delta;
        return delta >= 0
            ? Programs.Count(t => t.Id != id && rating(t.Id) >= now && rating(t.Id) < then)
            : -Programs.Count(t => t.Id != id && rating(t.Id) < now && rating(t.Id) >= then);
    }

    private static string Signed(int n) => n > 0 ? $"+{n}" : n.ToString();
    private static string Pct(double p) => $"{Math.Round(p * 100):0}%";
    private static string Places(int n) => Math.Abs(n) == 1 ? "place" : "places";

    /// <summary>
    /// Run 277: every non-conference choice in plain words (what it is, what it changes, in this program's own numbers) and
    /// which to pick. Read-only: it draws nothing and changes nothing (it may refresh the NET's cache). "A win" and "a loss" are by <see cref="GuideMargin"/>
    /// points, as one of a season's results (<see cref="Swing"/>); the NET places are counted on today's NET.
    /// </summary>
    public NonConferenceGuide? ScheduleGuide(int id)
    {
        if (Program(id) == null || Season.Elo.Count == 0) return null;
        var elo = Season.Elo;
        var rating = SelectionRating();
        double me = elo.GetValueOrDefault(id, 1500);
        int net = NetRank(id), of = Programs.Count;
        double prestige = Prestige.GetValueOrDefault(id, 50);
        double homeEdge = 60 * HomeCourtPoints(id) / 2.5;
        string myConf = ConferenceOf[id];
        var others = Programs.Where(t => t.Id != id && ConferenceOf[t.Id] != myConf).Select(t => t.Id).ToList();
        double Avg(IEnumerable<int> ids, double fallback) { var l = ids.Select(i => elo.GetValueOrDefault(i, 1500)).ToList(); return l.Count == 0 ? fallback : l.Average(); }
        var buyIds = others.Where(i => Prestige.GetValueOrDefault(i, 50) < BuyGameMaxPrestige).ToList();
        var powerIds = others.Where(i => Prestige.GetValueOrDefault(i, 50) >= PowerPrestige).ToList();
        double buy = Avg(buyIds, 1400), power = Avg(powerIds, 1600), draw = Avg(others, 1500);
        // The showcase pairs an asker with the best-rated program left from another conference (CollegeWorld's December draw).
        double showcase = others.Select(i => elo.GetValueOrDefault(i, 1500)).DefaultIfEmpty(1650).Max();
        int TypicalNet(IEnumerable<int> ids) { var r = ids.Select(NetRank).Where(n => n > 0).OrderBy(n => n).ToList(); return r.Count == 0 ? 0 : r[r.Count / 2]; }
        int buyNet = TypicalNet(buyIds), powerNet = TypicalNet(powerIds);

        // The draw (StartSeason): random programs from other conferences, and the bigger name usually hosts.
        double HomeShare(int o) => 0.5 + Math.Clamp((prestige - Prestige.GetValueOrDefault(o, 50)) / 50.0, -0.45, 0.45);
        double homeShare = others.Count == 0 ? 0.5 : others.Average(HomeShare);
        double pDraw = others.Count == 0 ? 0.5 : others.Average(o =>
        {
            double e = elo.GetValueOrDefault(o, 1500), h = HomeShare(o);
            return h * WinChance(me, e, homeEdge) + (1 - h) * WinChance(me, e, -homeEdge);
        });
        double pBuy = WinChance(me, buy, homeEdge);
        // A series is one home game and one away game over two seasons: the guide averages the two floors.
        double pPower = (WinChance(me, power, homeEdge) + WinChance(me, power, -homeEdge)) / 2;
        double pShow = WinChance(me, showcase, 0);
        int buyWin = NetPlaces(id, Swing(me, buy, homeEdge, true), rating), buyLoss = NetPlaces(id, Swing(me, buy, homeEdge, false), rating);
        int powWin = NetPlaces(id, Swing(me, power, 0, true), rating), powLoss = NetPlaces(id, Swing(me, power, 0, false), rating);
        int showWin = NetPlaces(id, Swing(me, showcase, 0, true), rating), showLoss = NetPlaces(id, Swing(me, showcase, 0, false), rating);

        string buyQuad = buyNet > 0 ? $"Quad {Quad(buyNet, 'H')}" : "low quadrants";
        string powerQuadHome = powerNet > 0 ? $"Quad {Quad(powerNet, 'H')}" : "Quad 1-2", powerQuadAway = powerNet > 0 ? $"Quad {Quad(powerNet, 'A')}" : "Quad 1";

        var mixes = new List<ScheduleOptionGuide>
        {
            new("The conference office's draw",
                "You leave the dates to the conference office, as every other program does: opponents from other conferences, and the bigger name usually hosts.",
                $"For you that's about {Pct(homeShare)} of them at home; you'd win about {Pct(pDraw)} of them. The AD's win target is set as usual."),
            new($"Buy games ({BuyGameCount} at home)",
                $"{BuyGameCount} low-majors (prestige under {BuyGameMaxPrestige:0}/100) come to play at your gym. In real college basketball the big school \"buys\" the game with a guarantee cheque; in this game no money changes hands.",
                $"You'd win about {Pct(pBuy)} of them. A win moves you about {Signed(buyWin)} NET {Places(buyWin)}; a loss about {Signed(buyLoss)} NET {Places(buyLoss)}, and it is a {buyQuad} loss{(buyNet == 0 || Quad(buyNet, 'H') >= 3 ? ", the kind of \"bad loss\" the committee holds against a bubble team" : "")}. " +
                $"The AD expects one more win for the easier slate (when {Math.Min(3, BuyGameCount)} or more are booked), and your strength of schedule falls."),
            new($"Home-and-homes ({NewSeriesCount} series)",
                $"You sign {NewSeriesCount} two-year series with power programs (prestige {PrestigeLetter(PowerPrestige)} or better): one game the season the plan is drawn, the return game the season after on the other floor.",
                $"You'd win about {Pct(pPower)} of them. A win moves you about {Signed(powWin)} NET {Places(powWin)}; a loss {(-powLoss * 2 < powWin ? "only " : "")}about {Signed(powLoss)} NET {Places(powLoss)}. " +
                $"At home they're usually {powerQuadHome} games, away {powerQuadAway}: the games the bubble's résumé line counts. The AD allows one win for them in a season you're on home-and-homes (when two or more are booked), and your strength of schedule rises. The return games are booked the season after whatever you pick then, and the AD only allows for them if you stay on home-and-homes."),
        };

        // Run 393 (I2): the holiday events are bid for on the Invitationals page (the old drop-down and showcase box are gone).
        var holiday = new ScheduleOptionGuide("Holiday events (the Invitationals page)",
            $"Bid for one bracket event (a field of 4 or 8 on a neutral floor; lose and you're out) and one showcase game, from {BidsOpen(Season.Year + 1):MMM d} to {BidsClose(Season.Year + 1):MMM d}. Each event has its own entry rules; the fields are set {FieldsSetOn(Season.Year + 1):MMM d}, and open places go to the conference office's draw.",
            $"No home edge for either side. A bigger event means better opponents, so bigger NET moves either way (a neutral win over a top-50 team is Quad 1). The AD allows one win for a season in a big event (an entry bar of prestige {BigEventPrestige:0} or more, or invite only). The appearance fee goes into the program fund.");

        var showcaseGuide = new ScheduleOptionGuide("A showcase game",
            "One extra game on a neutral floor, on one of the showcase nights (opening night to mid-December), against another program in the same card. Bid for it on the Invitationals page.",
            $"Against one of the best-rated programs you'd win about {Pct(pShow)} of the time. A win moves you about {Signed(showWin)} NET {Places(showWin)}; a loss about {Signed(showLoss)} NET {Places(showLoss)}. " +
            "It's one more game, so it can only add wins to the AD's count, but a loss counts against the winning record an at-large bid needs.");

        string unchanged = "Money moves mostly through your record: the program's money comes from the boosters, whose mood (and so their summer gift) follows your winning percentage, March runs and rivalry wins, not home dates or guarantee cheques; an invitational's appearance fee is the one cheque. " +
                           "Recruits don't read your schedule either, only your rating, which the results move (12 rating points are worth one point of a recruit's \"winning\" appeal). Extra games don't tire your players, though every game carries the usual injury risk.";

        // The pick. The NET moves on results against what was expected, so no slate lifts it by itself on average; what a
        // choice changes on average is the wins against the AD's target (and a winning record, which an at-large bid needs).
        double buyGain = BuyGameCount * (pBuy - pDraw) - 1;          // expected wins over the draw, less the AD's extra win
        double toughGain = 1 - NewSeriesCount * (pDraw - pPower);    // the AD's allowance, less the expected wins lost to the draw
        var gains = new (ScheduleMix Mix, double Gain)[] { (ScheduleMix.Balanced, 0.0), (ScheduleMix.BuyGames, buyGain), (ScheduleMix.Tough, toughGain) };
        var best = gains.OrderByDescending(x => x.Gain).First();
        bool contender = net > 0 && net <= GuideBubbleNet;
        ScheduleMix pick = contender && toughGain >= best.Gain - 0.3 ? ScheduleMix.Tough : best.Mix;
        string Wins(double x) => $"{(x >= 0 ? "+" : "")}{x:0.0}";
        string math = $"Against the AD's target, on average: buy games {Wins(buyGain)} wins, home-and-homes {Wins(toughGain)}, the draw 0.";
        string where = net <= 0 ? "You're not in the NET yet." : net <= GuideSafeNet ? $"You're {Ordinal(net)} in the NET: in at-large range, playing for a seed."
                     : net <= GuideBubbleNet ? $"You're {Ordinal(net)} in the NET: on the bubble." : net <= GuideLongShotNet ? $"You're {Ordinal(net)} in the NET: outside the bubble."
                     : $"You're {Ordinal(net)} in the NET: an at-large bid is a long way off, and your route to March is the conference tournament.";
        string why = pick == ScheduleMix.Tough && contender && pick != best.Mix
            ? $"{where} {math} {(toughGain < 0 ? "The series cost a little against the target" : "The series gain a little less against the target")}, but a win over a power program is worth {Signed(powWin)} NET {Places(powWin)} and the target barely moves."
            : $"{where} {math}";
        // The showcase: one more game, so it can only add to the wins the AD counts; it's worth it when a win is a real chance
        // or when NET places matter (a seed or the bubble). Otherwise it is mostly one more loss against a winning record.
        bool show = contender || pShow >= 0.25;
        string pickName = pick switch { ScheduleMix.BuyGames => mixes[1].Title, ScheduleMix.Tough => mixes[2].Title, _ => mixes[0].Title };
        string rec = $"Recommended for {Program(id)!.FullName}: {pickName}; " +
                     (show ? $"bid for a showcase on the Invitationals page ({Signed(showWin)} NET {Places(showWin)} for a win, {Signed(showLoss)} for a loss)." : $"skip the showcases (you'd win about {Pct(pShow)}: mostly one more loss against a winning record).");

        string standing = $"Where you stand today: {Ordinal(net)} of {of} in the NET (the committee's rating), prestige {PrestigeLetter(prestige)}. " +
                          "The committee takes at-large teams by the NET, and only with a winning record. The NET is a rating every result moves against what was expected: beating a strong team moves it most, losing to a weak one costs most, so a hard schedule doesn't lift it by itself; winning those games does. In the autumn it still leans on how strong each team looked in October; from about February only this season's results count. " +
                          "The bubble's quadrants sort games by the opponent's NET rank and the floor (Quad 1: at home against the top 30, neutral against the top 50, away against the top 75).";
        return new NonConferenceGuide(standing, mixes, holiday, showcaseGuide, unchanged, pick, show, rec, why);
    }

    private static string Ordinal(int n) => n <= 0 ? "unranked" : Presentation.GameCalls.Ordinal(n);
}
