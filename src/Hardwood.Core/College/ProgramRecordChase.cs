using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.College;

/// <summary>A record-chase story for the inbox: its told-once key, title and body.</summary>
public sealed record ChaseStory(string Key, string Title, string Body);

/// <summary>
/// W7 of the world stories plan (run 251): your program's record chases. As one of your players closes in on a record in the
/// program's book (<see cref="ProgramLegacy"/>: this career's seasons only), the inbox follows it: a "record watch" when he comes
/// within reach, and the record itself when he passes it. Read-only, no random draw, nothing changes in the sim.
/// <list type="bullet">
/// <item><b>Career records</b> (points, rebounds, assists): the best finished career in the book, once it means something
/// (<see cref="Columns"/>' floors: 1,000 points, 500 rebounds, 300 assists). A current player's total is his book career plus
/// this season so far. A teammate already past the mark is the one to beat.</item>
/// <item><b>The single-season scoring record:</b> the book's best past season, from 500 points.</item>
/// <item>Each story is told once (<see cref="ProgramBooks.Chases"/>). A record a player passed before this season (an older
/// save) is marked told without a story: the news would be a season late.</item>
/// </list>
/// </summary>
public static class ProgramRecordChase
{
    /// <summary>The career columns: key, unit, the record's name, the holder's title, the value, the floor and how near is "in reach".</summary>
    public static readonly (string Key, string Unit, string Record, string Leader, Func<LegacyCareer, int> Of, int Floor, int Near)[] Columns =
    {
        ("pts", "points", "scoring record", "all-time leading scorer", c => c.Pts, 1000, 100),
        ("reb", "rebounds", "rebounding record", "all-time leading rebounder", c => c.Reb, 500, 50),
        ("ast", "assists", "assists record", "all-time assists leader", c => c.Ast, 300, 30),
    };

    /// <summary>The single-season scoring record's floor and how near is "in reach".</summary>
    public const int SeasonFloor = 500, SeasonNear = 60;

    /// <summary>
    /// The chases to tell today for <paramref name="program"/> (each key is added to <paramref name="told"/>, with or without a
    /// story). Empty once the season has been counted into the book (the night of the national final).
    /// </summary>
    public static List<ChaseStory> Check(ProgramLegacy book, CollegeSeason season, Team program, List<string> told)
    {
        var stories = new List<ChaseStory>();
        if (book.LastYear >= season.Year) return stories;
        var careers = book.Careers.Where(c => !c.Done).ToDictionary(c => c.PlayerId);
        var finished = book.Careers.Where(c => c.Done).ToList();
        // This season's lines for the program's current players, in a fixed order.
        var roster = program.Roster.OrderBy(p => p.Id).ToList();
        StatLine Line(Player p) => season.Stats.TryGetValue(p.Id, out var st) && st.TeamId == program.Id ? st : new StatLine();
        string since = $"the program's book counts every season since {ProgramLegacy.Span(book.FirstYear, book.FirstYear)}";

        foreach (var (key, unit, record, leader, of, floor, near) in Columns)
        {
            var best = finished.Where(c => of(c) >= floor).OrderByDescending(of).ThenBy(c => c.First).FirstOrDefault();
            if (best == null) continue;
            int mark = of(best);
            int Before(Player p) => careers.TryGetValue(p.Id, out var c) ? of(c) : 0;
            int Now(Player p) => Before(p) + key switch { "pts" => Line(p).Pts, "reb" => Line(p).Reb, _ => Line(p).Ast };
            var live = roster.Select(p => (P: p, Before: Before(p), Now: Now(p))).ToList();
            foreach (var x in live)
            {
                string kWatch = $"{key}-{x.P.Id}-watch", kBroken = $"{key}-{x.P.Id}-broken";
                if (told.Contains(kBroken)) continue;
                // The mark to beat: the record, or a teammate already past it this season.
                var rival = live.Where(o => o.P.Id != x.P.Id && o.Now > mark).OrderByDescending(o => o.Now).Select(o => (int?)o.Now).FirstOrDefault();
                var rivalName = rival == null ? null : live.First(o => o.P.Id != x.P.Id && o.Now == rival).P.Name;
                int target = rival ?? mark;
                if (x.Now > target)
                {
                    told.Add(kBroken);
                    if (!told.Contains(kWatch)) told.Add(kWatch);
                    if (x.Before > mark) continue; // passed it before this season: told a season late, so not told
                    string past = rivalName != null ? $"past teammate {rivalName} ({target:N0}), who passed {best.Name}'s {mark:N0} ({best.Years}) earlier this season"
                        : $"past {best.Name}'s {mark:N0} ({best.Years})";
                    stories.Add(new ChaseStory(kBroken, $"Program record: {x.P.Name} is the program's {leader}",
                        $"{x.P.Name} now has {x.Now:N0} career {unit} for {program.FullName}, {past}: the most in the program's record book ({since}).\n\n"
                        + "The Legacy tab on the Team page adds this season's numbers the night of the national final."));
                    continue;
                }
                if (told.Contains(kWatch) || rivalName != null || x.Now < mark - near) continue;
                told.Add(kWatch);
                if (x.Before >= mark - near) continue; // in reach before this season began (an older save): not news now
                stories.Add(new ChaseStory(kWatch, $"Record watch: {x.P.Name} closes in on the program's {record}",
                    $"{x.P.Name} has {x.Now:N0} career {unit} for {program.FullName}, {mark - x.Now:N0} short of {best.Name}'s program record of {mark:N0} ({best.Years}; {since})."));
            }
        }

        // The single-season scoring record.
        var top = book.Seasons.Where(s => s.Year < season.Year && s.Pts >= SeasonFloor).OrderByDescending(s => s.Pts).ThenBy(s => s.Year).FirstOrDefault();
        if (top != null)
        {
            var live = roster.Select(p => (P: p, Now: Line(p).Pts)).ToList();
            foreach (var x in live)
            {
                string kWatch = $"spts-{x.P.Id}-{season.Year}-watch", kBroken = $"spts-{x.P.Id}-{season.Year}-broken";
                if (told.Contains(kBroken)) continue;
                var rival = live.Where(o => o.P.Id != x.P.Id && o.Now > top.Pts).OrderByDescending(o => o.Now).FirstOrDefault();
                int target = rival.P != null ? rival.Now : top.Pts;
                string seasonText = ProgramLegacy.Span(top.Year, top.Year);
                if (x.Now > target)
                {
                    told.Add(kBroken);
                    if (!told.Contains(kWatch)) told.Add(kWatch);
                    string holder = top.PlayerId == x.P.Id ? "his own" : $"{top.Name}'s";
                    string past = rival.P != null ? $"past teammate {rival.P.Name} ({target:N0}), who had already passed {holder} {top.Pts:N0} ({seasonText})"
                        : $"past {holder} {top.Pts:N0} ({seasonText})";
                    stories.Add(new ChaseStory(kBroken, $"Program record: {x.P.Name} sets the single-season scoring mark ({x.Now:N0} points)",
                        $"{x.P.Name} has {x.Now:N0} points this season for {program.FullName}, {past}: the most in a season in the program's record book ({since}). And the season isn't over."));
                    continue;
                }
                if (told.Contains(kWatch) || rival.P != null || x.Now < top.Pts - SeasonNear) continue;
                told.Add(kWatch);
                string whose = top.PlayerId == x.P.Id ? "his own" : $"{top.Name}'s";
                stories.Add(new ChaseStory(kWatch, $"Record watch: {x.P.Name} chases the program's single-season scoring record",
                    $"{x.P.Name} has {x.Now:N0} points this season for {program.FullName}, {top.Pts - x.Now:N0} short of {whose} program record of {top.Pts:N0} ({seasonText}; {since})."));
            }
        }
        return stories;
    }
}
