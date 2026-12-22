namespace Hardwood.Core.College;

/// <summary>
/// Run 518 (broadcast package item 5, Danny's canvas board "Bubble watch", `danny-broadcast-graphics-dec22`): the March Madness
/// bubble on one night, read from the season's own results. Four columns: the last four at-large teams with a bye (straight
/// into the Round of 64), the last four in (the First Four), the first four out and the next four out, each with its record,
/// NET rank and Q1 record as they stood. Before the night's games the board is the field that morning; with the results in it
/// is the field after them, and every team whose place changed is marked (in, out, up, down). Nothing is saved and nothing is
/// invented: both fields are <see cref="CollegeWorld.ProjectionsOn"/>-style projections from the results before them, and on
/// Selection Sunday's results the board is the real selection.
/// </summary>
public sealed record BubbleWatch(DateOnly Date, bool Results, DateOnly SelectionSunday, bool Selected,
                                 IReadOnlyList<BubbleWatch.Column> Columns, IReadOnlyList<BubbleWatch.Game> Games, BubbleWatch.Burst? Banner)
{
    /// <summary>The board's four columns, best first.</summary>
    public enum Band { Bye, LastIn, FirstOut, NextOut }

    /// <summary>A team's place on a night: in the field above the bubble, on one of the four bands, or out of sight below it.</summary>
    public enum Place { Safe, Bye, LastIn, FirstOut, NextOut, Below }

    /// <summary>How the night moved a team: into the field, out of it, up or down a band (None before the results).</summary>
    public enum Mark { None, In, Out, Up, Down }

    public sealed record Team(int Id, string School, int W, int L, int Net, string Q1, Mark Move, bool Mine)
    {
        public string Record => $"{W}-{L}";
        /// <summary>"▲ IN", "▼ OUT", "▲ UP", "▼ DOWN": an arrow and a word, never colour alone.</summary>
        public string MarkText => Move switch { Mark.In => "▲ IN", Mark.Out => "▼ OUT", Mark.Up => "▲ UP", Mark.Down => "▼ DOWN", _ => "" };
    }

    public sealed record Column(Band Band, string Title, IReadOnlyList<Team> Teams);

    /// <summary>A bubble team's game that night: before, who plays whom; after, the score.</summary>
    public sealed record Game(string Head, string Line, bool Played);

    /// <summary>The banner the results raise: BUBBLE BURST when a conference champion from outside the field stole a bid,
    /// otherwise ON THE MOVE when the field changed.</summary>
    public sealed record Burst(string Title, string Text, bool Stolen);

    /// <summary>Your program's place in the board's field ("No. 3 seed (projected ACC champions)", "First four out", "Out"),
    /// empty when you coach no program.</summary>
    public string MyStatus { get; init; } = "";

    public Column Of(Band b) => Columns.First(c => c.Band == b);
    public int DaysToSelection => SelectionSunday.DayNumber - Date.DayNumber;
    /// <summary>Teams on the board whose place the night changed.</summary>
    public IEnumerable<Team> Moved => Columns.SelectMany(c => c.Teams).Where(t => t.Move != Mark.None);

    public static string Title(Band b) => b switch
    {
        Band.Bye => "LAST FOUR BYES",
        Band.LastIn => "LAST FOUR IN",
        Band.FirstOut => "FIRST FOUR OUT",
        _ => "NEXT FOUR OUT",
    };

    public static string Words(Place p) => p switch
    {
        Place.Safe => "safely in",
        Place.Bye => "a last-four bye",
        Place.LastIn => "last four in",
        Place.FirstOut => "first four out",
        Place.NextOut => "next four out",
        _ => "off the bubble",
    };
}

public sealed partial class CollegeWorld
{
    /// <summary>The season as it stood on the morning of <paramref name="day"/>: the results before it, the ratings with the
    /// later results taken back out, and no tournament winners crowned on or after it. A copy; nothing in the season changes.</summary>
    private CollegeSeason SeasonOn(DateOnly day)
    {
        var past = Sketch(Season);
        foreach (var g in past.Games.Where(g => g.Played && g.Date >= day).OrderByDescending(g => g.Date).ToList()) TakeBack(past.Elo, g);
        past = Sketch(past, past.Games.Where(g => g.Played && g.Date < day).ToList());
        foreach (var ev in Season.Games.Where(g => g.Event != null && g.Date >= day).Select(g => g.Event!).Distinct()) past.EventWinners.Remove(ev);
        return past;
    }

    /// <summary>The day the field is picked: Selection Sunday, or in a season started before v0.192.0 (fixed day numbers) the
    /// last day of the conference tournaments (run 518 review).</summary>
    public DateOnly SelectionDay()
    {
        if (Season.Weekdays) return MarchCalendar.SelectionSunday(Season.Year);
        var last = Season.Games.Where(g => g.Stage == "Conference tournament").Select(g => (DateOnly?)g.Date).Max();
        return last ?? MarchCalendar.ConferenceTournament(Season.Year, false)[^1];
    }

    /// <summary>A game the bubble reads: anything before March Madness and the NIT.</summary>
    public static bool IsBubbleGame(CollegeGame g) => g.Stage is not (Madness or Nit);

    /// <summary>The nights the bubble can be read on: every college game day up to Selection Sunday (regular season and the
    /// conference tournaments), played or still to come.</summary>
    public List<DateOnly> BubbleNights()
    {
        var sunday = SelectionDay();
        return Season.Games.Where(g => g.Date <= sunday && IsBubbleGame(g)).Select(g => g.Date).Distinct().OrderBy(d => d).ToList();
    }

    /// <summary>The night the board opens on: today's before the tip when today has games to play, otherwise the last night
    /// with results (Selection Sunday's once the field is picked). Null before the season has a schedule.</summary>
    public (DateOnly Date, bool Results)? BubbleNight(DateOnly today)
    {
        var nights = BubbleNights();
        if (nights.Count == 0) return null;
        bool Played(DateOnly d) => Season.Games.Any(g => g.Date == d && g.Played && IsBubbleGame(g));
        if (nights.Contains(today) && Season.Games.Any(g => g.Date == today && !g.Played && IsBubbleGame(g))) return (today, false);
        var done = nights.Where(d => d <= today && Played(d)).ToList();
        if (done.Count > 0) return (done[^1], true);
        return (nights.FirstOrDefault(d => d >= today, nights[0]), false);
    }

    /// <summary>
    /// The bubble on <paramref name="date"/>: before its games (the field that morning) or with its results in (the field the
    /// morning after, or the real selection on Selection Sunday). <paramref name="results"/> is ignored for a night with nothing
    /// played yet.
    /// </summary>
    public BubbleWatch Bubble(DateOnly date, bool results)
    {
        var sunday = SelectionDay();
        bool played = Season.Games.Any(g => g.Date == date && g.Played && IsBubbleGame(g));
        results &= played;
        var morning = SeasonOn(date);
        var before = ProjectNow(morning);
        CollegeSeason now;
        BracketProjection field;
        if (results && Season.Selected && date >= sunday) { now = SeasonOn(date.AddDays(1)); field = Bracketology(); }
        else if (results) { now = SeasonOn(date.AddDays(1)); field = ProjectNow(now); }
        else { now = morning; field = before; }

        var placeBefore = Places(before);
        var placeNow = Places(field);
        var net = NetOn(now);
        var records = Records(now);
        int me = ManagedProgramId ?? -1;

        BubbleWatch.Mark MarkOf(int id)
        {
            if (!results) return BubbleWatch.Mark.None;
            bool wasIn = before.Seeds.ContainsKey(id), isIn = field.Seeds.ContainsKey(id);
            if (!wasIn && isIn) return BubbleWatch.Mark.In;
            if (wasIn && !isIn) return BubbleWatch.Mark.Out;
            var a = placeBefore.GetValueOrDefault(id, BubbleWatch.Place.Below);
            var b = placeNow.GetValueOrDefault(id, BubbleWatch.Place.Below);
            return b < a ? BubbleWatch.Mark.Up : b > a ? BubbleWatch.Mark.Down : BubbleWatch.Mark.None;
        }
        BubbleWatch.Team Card(int id)
        {
            var (w, l) = records.GetValueOrDefault(id);
            return new(id, Program(id)?.City ?? "?", w, l, net.GetValueOrDefault(id), QuadsOn(now, net, id).Of(1), MarkOf(id), id == me);
        }
        var bands = Bands(field);
        var columns = new[] { BubbleWatch.Band.Bye, BubbleWatch.Band.LastIn, BubbleWatch.Band.FirstOut, BubbleWatch.Band.NextOut }
            .Select(b => new BubbleWatch.Column(b, BubbleWatch.Title(b), bands[b].Select(Card).ToList())).ToList();

        // The night's games for the teams on the bubble (either field), bubble-on-bubble first, then by the best place involved.
        var watched = new HashSet<int>(Bands(before).Values.SelectMany(x => x).Concat(bands.Values.SelectMany(x => x)));
        string Status(int id, Dictionary<int, BubbleWatch.Place> places) => BubbleWatch.Words(places.GetValueOrDefault(id, BubbleWatch.Place.Below));
        var games = Season.Games.Where(g => g.Date == date && IsBubbleGame(g) && (watched.Contains(g.HomeId) || watched.Contains(g.AwayId)))
            .OrderByDescending(g => (watched.Contains(g.HomeId) ? 1 : 0) + (watched.Contains(g.AwayId) ? 1 : 0))
            .ThenBy(g => Math.Min((int)placeBefore.GetValueOrDefault(g.HomeId, BubbleWatch.Place.Below), (int)placeBefore.GetValueOrDefault(g.AwayId, BubbleWatch.Place.Below)))
            .ThenBy(g => g.HomeId).Take(4).Select(g =>
            {
                string home = Program(g.HomeId)?.City ?? "?", away = Program(g.AwayId)?.City ?? "?";
                var sides = new[] { g.AwayId, g.HomeId }.Where(watched.Contains).ToList();
                if (!(results && g.Played))
                    return new BubbleWatch.Game(g.IsNeutral() ? $"{away} v {home}" : $"{away} at {home}",
                        string.Join(" · ", sides.Select(id => $"{Program(id)?.City}: {Status(id, placeBefore)}")) + (g.Event != null ? $" · {g.Event}" : ""), false);
                int win = g.WinnerId!.Value, lose = win == g.HomeId ? g.AwayId : g.HomeId;
                int wp = Math.Max(g.HomePts!.Value, g.AwayPts!.Value), lp = Math.Min(g.HomePts!.Value, g.AwayPts!.Value);
                var changes = sides.Where(id => MarkOf(id) != BubbleWatch.Mark.None)
                    .Select(id => $"{Program(id)?.City}: {Status(id, placeBefore)} → {Status(id, placeNow)}").ToList();
                return new BubbleWatch.Game($"{Program(win)?.City} {wp}, {Program(lose)?.City} {lp}",
                    changes.Count > 0 ? string.Join(" · ", changes) : "No change on the bubble", true);
            }).ToList();

        return new BubbleWatch(date, results, sunday, results && Season.Selected && date >= sunday, columns, games, results ? BurstOf(date, before, field) : null)
        {
            MyStatus = me >= 0 && Program(me) != null ? field.StatusOf(me) : "",
        };
    }

    /// <summary>The banner: who came in and who went out, and why when the board can say (a bid stolen, a head-to-head).</summary>
    private BubbleWatch.Burst? BurstOf(DateOnly date, BracketProjection before, BracketProjection after)
    {
        var came = after.Field.Where(id => !before.Seeds.ContainsKey(id)).ToList();
        var went = before.Field.Where(id => !after.Seeds.ContainsKey(id)).ToList();
        // A one-bid league changing its (projected) champion is the conference's news, not the bubble's: its old holder goes
        // out and its new one comes in, and no at-large place moves. Those pairs leave the banner.
        // (Unless the old holder lands on the bubble: then it is bubble news.)
        var onBoard = Bands(after).Values.SelectMany(x => x).ToHashSet();
        foreach (var conf in Active)
        {
            int? h0 = before.AutoBids.Where(kv => kv.Value == conf.Short).Select(kv => (int?)kv.Key).FirstOrDefault();
            int? h1 = after.AutoBids.Where(kv => kv.Value == conf.Short).Select(kv => (int?)kv.Key).FirstOrDefault();
            if (h0 is { } a && h1 is { } b && a != b && went.Contains(a) && came.Contains(b) && !onBoard.Contains(a)) { went.Remove(a); came.Remove(b); }
        }
        if (came.Count == 0 && went.Count == 0) return null;
        string Names(IReadOnlyList<int> ids)
        {
            var n = ids.Take(3).Select(id => Program(id)?.City ?? "?").ToList();
            if (ids.Count > 3) return $"{string.Join(", ", n)} and {ids.Count - 3} more";
            return n.Count <= 1 ? string.Join("", n) : $"{string.Join(", ", n.Take(n.Count - 1))} and {n[^1]}";
        }
        // A thief: a champion crowned tonight from outside the morning's field, while its conference's projected holder
        // still goes in at large, so one at-large place is gone.
        var parts = new List<string>();
        bool stolen = false;
        foreach (var conf in Active)
        {
            string ev = $"{conf.Short} tournament";
            if (!Season.EventWinners.TryGetValue(ev, out var champ) || !came.Contains(champ)) continue;
            // Crowned tonight: the tournament's last game was tonight's.
            var lastDay = Season.Games.Where(g => g.Event == ev && g.Played).Select(g => (DateOnly?)g.Date).Max();
            if (lastDay != date) continue;
            int? held = before.AutoBids.Where(kv => kv.Value == conf.Short).Select(kv => (int?)kv.Key).FirstOrDefault();
            if (held is { } h && h != champ && after.Seeds.ContainsKey(h))
            {
                stolen = true;
                parts.Add($"{Program(champ)?.City} stole a bid by winning the {conf.Short} tournament ({Program(h)?.City} still goes in at large)");
            }
            else parts.Add($"{Program(champ)?.City} won the {conf.Short} tournament");
        }
        foreach (var g in Season.Games.Where(g => g.Date == date && g.Played && IsBubbleGame(g)))
        {
            int win = g.WinnerId!.Value, lose = win == g.HomeId ? g.AwayId : g.HomeId;
            if (came.Contains(win) && went.Contains(lose)) parts.Add($"{Program(win)?.City} beat {Program(lose)?.City}");
        }
        string moves = (came.Count > 0 ? $"{Names(came)} {(came.Count == 1 ? "jumps" : "jump")} in" : "")
                     + (came.Count > 0 && went.Count > 0 ? ", " : "")
                     + (went.Count > 0 ? $"{Names(went)} {(went.Count == 1 ? "drops" : "drop")} out" : "");
        string text = parts.Count > 0 ? $"{moves}: {string.Join("; ", parts.Take(2))}" : moves;
        return new BubbleWatch.Burst(stolen && went.Count > 0 ? "BUBBLE BURST" : "ON THE MOVE", text, stolen);
    }

    /// <summary>The at-large teams in a field, best first (the projection's own list, or the selection's order without its
    /// automatic bids).</summary>
    private static List<int> AtLargeOf(BracketProjection p) =>
        p.AtLarge.Count > 0 ? p.AtLarge.ToList() : p.Field.Where(id => !p.AutoBids.ContainsKey(id)).ToList();

    /// <summary>The four bands of a field: the last four byes are the four at-large teams just above the last four in.</summary>
    private static Dictionary<BubbleWatch.Band, List<int>> Bands(BracketProjection p)
    {
        var atLarge = AtLargeOf(p).Where(id => !p.LastFourIn.Contains(id)).ToList();
        return new()
        {
            [BubbleWatch.Band.Bye] = atLarge.Skip(Math.Max(0, atLarge.Count - 4)).ToList(),
            [BubbleWatch.Band.LastIn] = p.LastFourIn.ToList(),
            [BubbleWatch.Band.FirstOut] = p.FirstFourOut.ToList(),
            [BubbleWatch.Band.NextOut] = p.NextFourOut.ToList(),
        };
    }

    private static Dictionary<int, BubbleWatch.Place> Places(BracketProjection p)
    {
        var d = p.Field.ToDictionary(id => id, _ => BubbleWatch.Place.Safe);
        foreach (var (band, ids) in Bands(p))
            foreach (var id in ids) d[id] = band switch
            {
                BubbleWatch.Band.Bye => BubbleWatch.Place.Bye,
                BubbleWatch.Band.LastIn => BubbleWatch.Place.LastIn,
                BubbleWatch.Band.FirstOut => BubbleWatch.Place.FirstOut,
                _ => BubbleWatch.Place.NextOut,
            };
        return d;
    }

    /// <summary>Every program's NET rank in a (past) season, the same order as <see cref="NetRanks"/>.</summary>
    private Dictionary<int, int> NetOn(CollegeSeason s)
    {
        var rating = SelectionRating(s);
        return Programs.Select(t => t.Id).OrderByDescending(rating).ThenBy(id => id).Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i + 1);
    }

    /// <summary>A program's record by quadrant in a (past) season, on that season's NET.</summary>
    private static QuadRecord QuadsOn(CollegeSeason s, IReadOnlyDictionary<int, int> net, int id)
    {
        int[] w = new int[4], l = new int[4];
        foreach (var g in s.Games)
        {
            if (!g.Played || (g.HomeId != id && g.AwayId != id)) continue;
            int opp = g.HomeId == id ? g.AwayId : g.HomeId;
            if (!net.TryGetValue(opp, out var r)) continue;
            int q = Quad(r, Venue(g, id)) - 1;
            if (g.WinnerId == id) w[q]++; else l[q]++;
        }
        return new QuadRecord(w, l);
    }
}
