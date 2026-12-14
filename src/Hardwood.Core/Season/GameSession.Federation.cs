using System.Globalization;
using Hardwood.Core.International;

namespace Hardwood.Core.Season;

/// <summary>N6 (run 428): one event of your spell on the Federation page: a qualifying window or a tournament.</summary>
/// <param name="Verdict">A tournament's federation verdict (the words <see cref="NationalGames.Review"/> gives); "" for a window.</param>
/// <param name="Mood">What it did to the federation's confidence (+/−).</param>
public sealed record FederationEvent(string Name, DateOnly End, int Won, int Lost, string Result, string Verdict, int Mood, bool Tournament);

/// <summary>N6 (run 428): the national federation's view of your spell, built from the saved results (nothing new is saved).</summary>
/// <param name="Confidence">0–100: 60 when hired, moved by every window and tournament since (<see cref="GameSession.FederationMood"/>).
/// It is a read of the federation's mood: the sack itself is decided by each tournament's own rule (<see cref="SackRule"/>).</param>
public sealed record FederationReport(
    string Code, string Name, int Rank, DateOnly Since, DateOnly? Until, bool Sacked,
    int Won, int Lost, int Confidence, string Band, IReadOnlyList<FederationEvent> Events,
    string Next, DateOnly? NextDay, string Ask, string SackRule)
{
    public string Record => $"{Won}-{Lost}";
}

public sealed partial class GameSession
{
    /// <summary>N6: where the federation's confidence starts on the day you're hired.</summary>
    public const int FederationStart = 60;

    /// <summary>N6: confidence moved by a tournament's verdict (the words of <see cref="NationalGames.Review"/>).</summary>
    public static int FederationMood(string verdict) => verdict switch
    {
        "delighted" => 20, "pleased" => 12, "satisfied" => 3, "disappointed" => -15, "has seen enough" => -40, _ => 0,
    };

    /// <summary>N6: confidence moved by a qualifying window: +2 a win, −2 a loss, at most 8 either way.</summary>
    public static int WindowMood(int won, int lost) => Math.Clamp(2 * (won - lost), -8, 8);

    /// <summary>N6: the band word for a confidence: Secure 70+, Stable 50+, Wobbly 30+, else Critical.</summary>
    public static string FederationBand(int c) => c >= 70 ? "Secure" : c >= 50 ? "Stable" : c >= 30 ? "Wobbly" : "Critical";

    /// <summary>N6: the rule <see cref="NationalGames.Review"/> sacks by, in words.</summary>
    public const string FederationSackRule =
        "Only a tournament can end the job: out in the group while seeded in the field's top quarter, or finishing half the field or more below your seed. "
        + "Within two places of your seed the federation is satisfied; a medal delights it. Qualifying windows move its mood, never the job.";

    /// <summary>
    /// N6 (run 428): the Federation page: your nation's target, your record, the federation's confidence and what the next window or
    /// tournament asks; or, out of the job, the last spell (with the sack if it ended that way). Reads only. Null when you have never
    /// coached a nation.
    /// </summary>
    /// <param name="ranked">The world ranking already built (<see cref="NationalTeams.Ranked"/>, a world-wide pass), or null to build it.</param>
    public FederationReport? Federation(IReadOnlyList<NationalTeam>? ranked = null)
    {
        var job = NationalJobState;
        string? code = job.Code;
        DateOnly from, to = Today; bool sacked = false; DateOnly? until = null; string name;
        if (code != null) { from = job.Since ?? Today; name = job.Name; }
        else if (job.Past.LastOrDefault() is { } last) { code = last.Code; from = last.From; to = last.To; until = last.To; sacked = last.Sacked; name = last.Name; }
        else return null;

        var events = FederationEvents(code, from, to);
        events.Sort((a, b) => a.End.CompareTo(b.End));
        int conf = FederationStart;
        foreach (var e in events) conf = Math.Clamp(conf + e.Mood, 0, 100);
        if (sacked) conf = Math.Min(conf, 20);

        ranked ??= NationalTeams.Ranked(this);
        var nation = ranked.FirstOrDefault(t => t.Nation.Code == code);
        int rank = nation?.Rank ?? 0;
        // Review (run 428): still in the job decides the branch, even when the nation can't field a pool this year.
        var (next, nextDay, ask) = code == job.Code ? (nation != null ? FederationNext(nation, ranked)
                : ("", (DateOnly?)null, "Your nation can't field twelve this year: the federation waits for the next qualifying cycle.")) : ("", (DateOnly?)null,
            sacked ? "The federation ended your spell. Other nations may call from Oct 15, by reputation." : "You stepped down. Other nations may call from Oct 15, by reputation.");
        return new FederationReport(code, name, rank, from, until, sacked, events.Sum(e => e.Won), events.Sum(e => e.Lost), conf, FederationBand(conf),
            events, next, nextDay, ask, FederationSackRule);
    }

    /// <summary>N6 (run 428; N6b run 433 moved it here for the almanac): your nation's windows and tournaments between two days,
    /// from the saved records, oldest first.</summary>
    public List<FederationEvent> FederationEvents(string code, DateOnly from, DateOnly to)
    {
        var h = World.International;
        var events = new List<FederationEvent>();
        var inv = CultureInfo.InvariantCulture;
        foreach (var w in h.Windows)
        {
            if (!DateOnly.TryParseExact(w.Key + "-01", "yyyy-MM-dd", inv, DateTimeStyles.None, out var month)) continue;
            int year = month.Year;
            var mine = w.Games.Where(g => (g.Home == code || g.Away == code)
                && DateOnly.TryParseExact($"{g.Day} {year}", "MMM d yyyy", inv, DateTimeStyles.None, out var d) && d >= from && d <= to).ToList();
            if (mine.Count == 0) continue;
            int won = mine.Count(g => g.Winner == code);
            var end = DateOnly.ParseExact($"{mine[^1].Day} {year}", "MMM d yyyy", inv);
            events.Add(new FederationEvent($"{month.ToString("MMMM yyyy", inv)} window", end, won, mine.Count - won,
                $"{won}-{mine.Count - won} · {w.Target} qualifying", "", WindowMood(won, mine.Count - won), false));
        }
        // Review (run 428): an Olympic qualifying tournament is never judged (ReviewTournaments sees only the Olympics, World
        // Cups and continentals): its games count, with no verdict and no mood. U23 cups are never the senior federation's.
        var judged = h.WorldCups.Concat(h.Olympics).Concat(h.Continentals).ToHashSet();
        foreach (var rec in h.WorldCups.Concat(h.Olympics).Concat(h.Continentals).Concat(h.OlympicQualifiers))
        {
            if (rec.Teams.All(t => t.Code != code) || rec.Games.Count == 0) continue;
            // The tournament's last day (its final's; a record without one, its last game's).
            var lastGame = rec.Final ?? rec.Games[^1];
            if (!DateOnly.TryParseExact($"{lastGame.Day} {rec.Year}", "MMM d yyyy", inv, DateTimeStyles.None, out var end)) continue;
            if (end < from || end > to.AddDays(1)) continue;
            bool major = rec.Kind is "" or "WorldCup" or "Olympics";
            var (_, wasSacked, verdict) = judged.Contains(rec) ? NationalGames.Review(rec, code, major) : (0.0, false, "");
            var mine = rec.Games.Where(g => g.Home == code || g.Away == code).ToList();
            int won = mine.Count(g => g.Winner == code);
            int seed = NationalGames.SeedPlace(rec, code);
            events.Add(new FederationEvent(rec.Short, end, won, mine.Count - won,
                $"{Placing(rec, code)} · seeded {Ordinal(seed)} of {rec.Teams.Count}" + (verdict == "" ? " · not judged" : ""),
                wasSacked ? "has seen enough" : verdict, FederationMood(wasSacked ? "has seen enough" : verdict), true));
        }
        events.Sort((a, b) => a.End.CompareTo(b.End));
        return events;
    }

    /// <summary>
    /// N6b (run 433): the almanac's "Your national team" lines for a season (its first year): every spell's windows and summer
    /// tournaments from Oct 1 of that year to Sep 30 of the next, so the summer after the season is in its edition. Reads only.
    /// </summary>
    public List<string> NationalAlmanacLines(int season)
    {
        var job = NationalJobState;
        var lines = new List<string>();
        var spells = job.Past.Select(p => (p.Code, p.Name, From: p.From, To: p.To, p.Sacked)).ToList();
        if (job.Code != null) spells.Add((job.Code, job.Name, job.Since ?? Today, Today, false));
        // Review: Oct 1 to Sep 30, so a September final is in one edition only.
        DateOnly start = new(season, 10, 1), end = new(season + 1, 9, 30);
        foreach (var sp in spells)
        {
            DateOnly from = sp.From > start ? sp.From : start, to = sp.To < end ? sp.To : end;
            if (from > to) continue;
            foreach (var e in FederationEvents(sp.Code, from, to).Where(e => e.End >= start && e.End <= end))
                lines.Add($"{sp.Name}, {e.Name}: {e.Result}" + (e.Verdict.Length > 0 ? $" · the federation {(e.Verdict == "has seen enough" ? "had seen enough" : $"was {e.Verdict}")}" : "") + ".");
            if (sp.Sacked && sp.To >= start && sp.To <= end) lines.Add($"{sp.Name} let you go on {sp.To.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)}.");
        }
        return lines;
    }

    /// <summary>N6: the next window or tournament your nation plays, and what the federation asks of it.</summary>
    private (string Next, DateOnly? Day, string Ask) FederationNext(NationalTeam me, IReadOnlyList<NationalTeam> ranked)
    {
        var group = MyQualifyingGroup(ranked);
        var inv = CultureInfo.InvariantCulture;
        // A summer tournament your nation is in (called up, or being played): it comes before anything else.
        if (MyCallUp is { Summer: true, Senior: true } cu)
            return (cu.Event, cu.Deadline,
                $"At the {cu.Event}: finish within two places of your seed (No. {me.Rank} in the world). Out in the group as a top-quarter seed ends the job.");
        if (group is { Done: true, Mine.InPlace: true } && int.TryParse(group.Target.AsSpan(0, 4), out int year))
        {
            var tour = FibaCalendar.InYear(year).FirstOrDefault(e => group.Event == "World Cup" ? e.Kind == FibaEventKind.WorldCup
                : e.Kind == FibaEventKind.Continental && e.Name.Contains(group.Event, StringComparison.Ordinal));
            if (tour != null && tour.End > Today)
                return ($"{year} {group.Event}", tour.Start,
                    $"Qualified. At the {group.Event}: finish within two places of your seed (No. {me.Rank} in the world). Out in the group as a top-quarter seed ends the job.");
        }
        var window = FibaCalendar.From(Today, 3).FirstOrDefault(e => e.Kind == FibaEventKind.Window && e.End > Today);
        if (group != null && group.Mine is { } m && !group.Done)
        {
            string place = !group.Started ? "no games played yet" : m.InPlace ? $"{Ordinal(m.Pos)}, in a place" : $"{Ordinal(m.Pos)}, outside the places";
            return (window != null ? $"{window.Start.ToString("MMMM", inv)} window" : group.Target, window?.Start,
                $"Qualify for the {group.Event} ({group.Group}: {place}). Windows move the federation's mood, not the job.");
        }
        if (group is { Done: true, Mine.InPlace: false })
            return (window != null ? $"{window.Start.ToString("MMMM", inv)} window" : "The next cycle", window?.Start,
                $"Missed the {group.Event}. The federation wants the next qualifying cycle; windows move its mood, not the job.");
        return (window != null ? $"{window.Start.ToString("MMMM", inv)} window" : "", window?.Start,
            "Win your qualifiers: windows move the federation's mood, not the job.");
    }
}
