namespace Hardwood.Core.College;

/// <summary>
/// The March Madness field as the committee would pick it today (C4 part 1, #191): automatic bids for the conference
/// tournament champions (or, before the tournaments, each conference's leader), at-large bids by rating, seed lines and
/// the bubble. On Selection Sunday the real field is picked the same way, so the last projection is the bracket.
/// </summary>
public sealed class BracketProjection
{
    /// <summary>The 68 teams, best first (seed order).</summary>
    public List<int> Field { get; init; } = new();
    public Dictionary<int, int> Seeds { get; init; } = new();
    /// <summary>Automatic bids: the team and its conference's short name.</summary>
    public Dictionary<int, string> AutoBids { get; init; } = new();
    /// <summary>The four weakest at-large teams in the field, best first.</summary>
    public List<int> LastFourIn { get; init; } = new();
    public List<int> FirstFourOut { get; init; } = new();
    public List<int> NextFourOut { get; init; } = new();
    /// <summary>Run 360: the at-large teams in the field, best first (empty once the real field is picked).</summary>
    public List<int> AtLarge { get; init; } = new();
    /// <summary>Run 360: the teams outside the field in the committee's order (empty once the real field is picked).</summary>
    public List<int> Waiting { get; init; } = new();
    /// <summary>True once the real field is picked (the projection is then the bracket).</summary>
    public bool Final { get; init; }
    /// <summary>Conferences whose tournament champion (the automatic bid) is decided.</summary>
    public int AutoBidsDecided { get; init; }

    public bool In(int id) => Seeds.ContainsKey(id);

    /// <summary>Where a program stands: "No. 3 seed", "Last four in (No. 11 seed)", "First four out", "Next four out" or "Out".</summary>
    public string StatusOf(int id)
    {
        if (Seeds.TryGetValue(id, out var seed))
        {
            if (LastFourIn.Contains(id)) return $"Last four in (No. {seed} seed)";
            return $"No. {seed} seed" + (AutoBids.TryGetValue(id, out var conf) ? $" ({(Final ? "" : "projected ")}{conf} champions)" : "");
        }
        if (FirstFourOut.Contains(id)) return "First four out";
        if (NextFourOut.Contains(id)) return "Next four out";
        return "Out";
    }
}

public sealed partial class CollegeWorld
{
    public const int FieldSize = 68;

    /// <summary>A conference's automatic bid today: its tournament champion once decided, otherwise its regular-season leader.</summary>
    public int AutoBidHolder(ConferenceInfo conf) => AutoBidHolder(conf, Season);

    private int AutoBidHolder(ConferenceInfo conf, CollegeSeason s)
    {
        string ev = $"{conf.Short} tournament";
        if (s.EventWinners.TryGetValue(ev, out var w)) return w;
        // Run 360: a leader already knocked out of its tournament can't have the bid: it goes to the best-placed team still in it.
        // (Selection Sunday waits for every tournament, so the real field never reads this.)
        var beaten = s.Games.Where(g => g.Event == ev && g.Played).Select(g => g.WinnerId == g.HomeId ? g.AwayId : g.HomeId).ToHashSet();
        var table = ConferenceTable(conf.Key, s);
        return table.Where(r => !beaten.Contains(r.TeamId)).Select(r => (int?)r.TeamId).FirstOrDefault() ?? table[0].TeamId;
    }

    /// <summary>
    /// The field from these automatic bids: the best-rated at-large teams fill it to 68, lines 1-15 hold four teams each
    /// and the bottom eight are the First Four's 16-seeds. <see cref="Select"/> picks the real field with this, so a
    /// projection made once the conference tournaments are over is exactly the bracket.
    /// </summary>
    /// <summary>How much of its conference's strength a real world's selection rating carries (R3).</summary>
    public static double ScheduleWeight = 0.5;

    private BracketProjection Project(IReadOnlyDictionary<int, string> auto, bool final, int decided, CollegeSeason? season = null)
    {
        // R3: with 32 real conferences, a champion of a weak one runs up its rating against weak opponents. The committee
        // weighs the schedule: a real world's rating counts half the gap between the program's conference and the average,
        // so weak-conference champions seed 13-16 and the strong at-large teams fill lines 10-12, as in the real bracket.
        // Run 193: this rating is the NET (SelectionRating), which the bubble's quadrants rank by.
        var Rating = SelectionRating(season ?? Season);
        var autoIds = auto.Keys.ToHashSet();
        // H130 (run 133): the committee doesn't take an at-large team at .500 or worse (Cincinnati went in at 14-14 as an
        // 8-seed). Before any game, everyone is eligible (the preseason projection).
        var records = Records(season ?? Season);   // run 360: one pass over the games (the March page projects a dozen fields)
        bool Winning(int id) { var (w, l) = records.GetValueOrDefault(id); return w + l == 0 || w > l; }
        var others = Programs.Select(t => t.Id).Where(i => !autoIds.Contains(i))
            .OrderByDescending(Winning).ThenByDescending(Rating).ToList();
        int atLargeCount = FieldSize - autoIds.Count;
        var atLarge = others.Take(atLargeCount).ToList();
        var field = autoIds.Concat(atLarge).OrderByDescending(Rating).ToList();
        var lastFour = atLarge.Skip(Math.Max(0, atLarge.Count - 4)).ToList();
        var seeds = new Dictionary<int, int>();
        if (IsReal && lastFour.Count == 4 && field.Count == FieldSize)
        {
            // The real First Four (C4 part 2, #305): the last four at-large teams play for two 11-seeds, and the four
            // lowest-rated other teams (the weakest automatic qualifiers) for two 16-seeds. Lines 11 and 16 hold six teams.
            var rest = field.Where(i => !lastFour.Contains(i)).ToList();
            var lowFour = rest.Skip(rest.Count - 4).ToList();
            rest = rest.Take(rest.Count - 4).ToList();
            for (int i = 0; i < rest.Count; i++)
                seeds[rest[i]] = i < 40 ? i / 4 + 1 : i < 42 ? 11 : i < 58 ? (i - 42) / 4 + 12 : 16;
            foreach (var i in lastFour) seeds[i] = 11;
            foreach (var i in lowFour) seeds[i] = 16;
        }
        else
            for (int i = 0; i < field.Count; i++) seeds[field[i]] = i < 60 ? i / 4 + 1 : 16;
        return new BracketProjection
        {
            Field = field, Seeds = seeds, AutoBids = new Dictionary<int, string>(auto), Final = final, AutoBidsDecided = decided,
            LastFourIn = lastFour,
            FirstFourOut = others.Skip(atLargeCount).Take(4).ToList(),
            NextFourOut = others.Skip(atLargeCount + 4).Take(4).ToList(),
            AtLarge = atLarge, Waiting = others.Skip(atLargeCount).ToList(),
        };
    }

    /// <summary>
    /// Bracketology: the field if it were picked today. After Selection Sunday it is the real field, with the bubble as
    /// it stood on the day (kept in the season).
    /// </summary>
    public BracketProjection Bracketology()
    {
        var s = Season;
        if (s.Selected)
        {
            // Seasons picked before v0.50.0 kept no order or bubble: seed lines, then today's rating.
            var field = s.SelectionOrder.Count == s.Seeds.Count ? s.SelectionOrder.ToList()
                      : s.Seeds.Keys.OrderBy(i => s.Seeds[i]).ThenByDescending(i => s.Elo.GetValueOrDefault(i, 1500)).ToList();
            return new BracketProjection
            {
                Field = field, Seeds = new(s.Seeds), Final = true, AutoBidsDecided = Active.Count(),
                AutoBids = Active.Where(c => s.ConferenceChampions.ContainsKey(c.Key)).GroupBy(c => s.ConferenceChampions[c.Key])
                                 .ToDictionary(g => g.Key, g => g.First().Short),
                LastFourIn = s.LastFourIn.ToList(), FirstFourOut = s.FirstFourOut.ToList(), NextFourOut = s.NextFourOut.ToList(),
            };
        }
        return ProjectNow();
    }

    /// <summary>The field if it were picked today, ignoring any real selection (tests compare it with Selection Sunday's).</summary>
    public BracketProjection ProjectNow() => ProjectNow(Season);

    /// <summary>H866 (run 556): whether a projected champion could still go in at large if it lost its tournament: a winning record, and a rating no
    /// worse than the last team the projection has on the bubble (the next four out).</summary>
    public bool AtLargeHope(BracketProjection p, int id)
    {
        var (w, l) = Records(Season).GetValueOrDefault(id);
        if (w <= l) return false;
        var rating = SelectionRating(Season);
        return p.NextFourOut.Count == 0 || rating(id) >= rating(p.NextFourOut[^1]);
    }

    private BracketProjection ProjectNow(CollegeSeason s)
    {
        var auto = new Dictionary<int, string>();
        int decided = 0;
        foreach (var conf in Active)
        {
            if (s.EventWinners.ContainsKey($"{conf.Short} tournament")) decided++;
            auto.TryAdd(AutoBidHolder(conf, s), conf.Short);
        }
        return Project(auto, final: false, decided, s);
    }

    /// <summary>The region (0-3, see <see cref="MadnessBracket.Regions"/>) a team plays in, or -1.</summary>
    public int RegionOf(int teamId)
    {
        var s = Season;
        int i = s.Bracket.IndexOf(teamId);
        if (i < 0)
            i = s.Games.FirstOrDefault(g => g.Event == Madness && g.Round == 0 && (g.HomeId == teamId || g.AwayId == teamId))?.Slot ?? -1;
        return i < 0 ? -1 : i / 16;
    }

    /// <summary>The Selection Sunday message for the coached program: its seed, region and first game, or why it was left out.</summary>
    private void SelectionNews(BracketProjection p)
    {
        if (ManagedProgramId is not { } me || Program(me) is not { } t) return;
        var s = Season;
        string Named(int id) => Program(id)?.FullName ?? "?";
        if (p.Seeds.TryGetValue(me, out var seed))
        {
            int region = RegionOf(me);
            string regionName = region >= 0 ? MadnessBracket.Regions[region] : "";
            var first = s.Games.Where(g => g.Event == Madness && (g.HomeId == me || g.AwayId == me)).OrderBy(g => g.Round).FirstOrDefault();
            string how = p.AutoBids.TryGetValue(me, out var conf) ? $"an automatic bid as {conf} tournament champions" : "an at-large bid";
            string opener;
            if (first != null)
            {
                int opp = first.HomeId == me ? first.AwayId : first.HomeId;
                int next = s.Bracket[first.Slot ^ 1];
                opener = $"First Four, {first.Date:ddd MMM d}: vs No. {seed} {Named(opp)}. The winner plays No. {s.Seeds.GetValueOrDefault(next)} {Named(next)}.";
            }
            else
            {
                int slot = s.Bracket.IndexOf(me), pair = slot ^ 1;
                int opp = s.Bracket[pair];
                var date = s.RoundDates[Madness][1].AddDays(slot < 32 ? 0 : 1);
                opener = opp > 0 ? $"Round of 64, {date:ddd MMM d}: vs No. {s.Seeds[opp]} {Named(opp)}."
                                 : $"Round of 64, {date:ddd MMM d}: vs the winner of a First Four game{Pair(pair)}.";   // H941 (run 572): it said No. 16 to a 6 seed
                // The two who meet for that place, with their seed.
                string Pair(int at) => s.Games.FirstOrDefault(g => g.Event == Madness && g.Round == 0 && g.Slot == at) is { } f
                    ? $" (No. {17 - seed}: {Named(f.HomeId)} or {Named(f.AwayId)})" : $" (No. {17 - seed})";
            }
            string tag = seed <= 4 ? "a protected seed" : seed >= 12 ? "a long shot, if a dangerous one" : p.LastFourIn.Contains(me) ? "one of the last four in" : "";
            // Run 166 (calendar moments): Selection Sunday as your own moment, the team's watch party.
            string party = p.LastFourIn.Contains(me)
                ? "The team watched the show together, and the room held its breath region after region until our name came up: then it erupted."
                : p.AutoBids.ContainsKey(me) && seed >= 12 ? "The team watched the show together with the conference trophy on the table, and cheered every second of the reveal."
                : seed <= 4 ? "The team watched the show together; the cheer was for the draw as much as the seed."
                : "The team watched the show together and the room erupted when our name came up.";
            CoachNews.Add(($"Selection Sunday: we're a No. {seed} seed",
                $"{t.FullName} are the No. {seed} seed in the {regionName} region, with {how}{(tag.Length > 0 ? $": {tag}" : "")}.\n{party}\n{opener}\nThe reveal, region by region, and the whole bracket are on the College page (March Madness → Selection Sunday)."));
        }
        else
        {
            string why = p.FirstFourOut.Contains(me) ? "We were among the first four left out: one or two more wins would have done it."
                       : p.NextFourOut.Contains(me) ? "We were among the next four out, close but not close enough."
                       : "We weren't near the bubble this year.";
            string last = p.LastFourIn.Count > 0 ? $" The last team in was {Named(p.LastFourIn[^1])}." : "";
            string party = p.FirstFourOut.Contains(me) || p.NextFourOut.Contains(me)
                ? "\nThe team watched the show together; by the last region the room had gone quiet." : "";
            CoachNews.Add(("Selection Sunday: we're left out", $"{t.FullName} weren't picked for March Madness. {why}{last}{party}{(NitInvite(me) is { Length: > 0 } nit ? nit : "\nThe NIT hasn't picked us either.")}"));
        }
    }
}
