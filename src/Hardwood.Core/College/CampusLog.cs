using System.Globalization;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Core.College;

/// <summary>A building the coach can add to, as the campus log names it (the number is saved).</summary>
public enum CampusPart { Arena = 0, Gym = 1, Center = 2 }

/// <summary>A new level, and the day it opened.</summary>
public sealed record CampusOpening(DateOnly Day, CampusPart Part, int Level);

/// <summary>A season as it stood the day the title was decided: the record, the last poll, the average home crowd, how far March went, and what was being built.</summary>
public sealed record CampusSeason(int Year, DateOnly Day, int Wins, int Losses, int? Rank, int PrestigeRank, double Fill, int Crowd, int Reached, int Seats, FacilityKind? Pending = null, double Progress = 0, bool Fading = false);

/// <summary>
/// Visual run V13 (`danny-campus-dec24`, slice 2): what the campus timeline is drawn from: what stood when the log began, what opened since and when, and each season's crowd and rank. One for the program you coach, kept with its books
/// (<see cref="ProgramBooks.Campus"/>, optional: an older save has none and starts one the day it loads). It is written from what happened and nothing in the game reads it but the Campus page.
/// </summary>
public sealed class CampusLog
{
    /// <summary>The first day it covers, and whether that is the day the coach was hired (else the save is older than the log).</summary>
    public DateOnly Since { get; set; }
    public bool FromHire { get; set; }
    /// <summary>The levels and the seats on that day. Until the program's books are opened (<see cref="Settled"/>) they are what the books will open at.</summary>
    public int Arena { get; set; } = 1;
    public int Gym { get; set; } = 1;
    public int Center { get; set; }
    public int Seats { get; set; }
    public bool Settled { get; set; }
    public List<CampusOpening> Opened { get; set; } = new();
    public List<CampusSeason> Seasons { get; set; } = new();
    /// <summary>The project under way when the log was last written, and the day it was ordered (null: before the log began).</summary>
    public FacilityKind? Pending { get; set; }
    public DateOnly? OrderedOn { get; set; }

    public int LevelOn(CampusPart part, DateOnly day) => Opened.Where(o => o.Part == part && o.Day <= day).Select(o => o.Level).Append(part switch { CampusPart.Arena => Arena, CampusPart.Gym => Gym, _ => Center }).Max();

    /// <summary>The program's log for this spell, or null: one from before you were hired (an earlier spell of yours) is over.</summary>
    public static CampusLog? Of(GameSession s, Team t) => t.Money.Program.Campus is { } log && t == s.HumanTeam && log.Since >= s.Job.HiredOn ? log : null;

    /// <summary>Writes down what is new since the last call: the same day twice writes nothing twice. No random draw.</summary>
    internal static void Note(GameSession s)
    {
        var c = s.World.College!; var t = s.HumanTeam; var b = t.Money.Program; var today = s.Today;
        var (arena, gym, center) = CampusRead.LevelsOf(c, t);
        if (Of(s, t) is not { } log)
            b.Campus = log = new CampusLog { Since = today, FromHire = today.DayNumber - s.Job.HiredOn.DayNumber <= 1, Arena = arena, Gym = gym, Center = center, Seats = t.ArenaCapacity, Settled = b.Ready, Pending = b.Pending };
        if (!log.Settled) { (log.Arena, log.Gym) = b.Ready ? (b.ArenaBase, b.GymBase) : (arena, gym); log.Settled = b.Ready; }
        foreach (var (part, level) in new[] { (CampusPart.Arena, arena), (CampusPart.Gym, gym), (CampusPart.Center, center) })
            for (int l = log.LevelOn(part, today) + 1; l <= level; l++) log.Opened.Add(new(today, part, l));
        if (b.Pending != log.Pending) { log.Pending = b.Pending; log.OrderedOn = b.Pending == null ? null : today; }
        if (c.Season.ChampionId == null || s.Job.HiredSeason > c.Season.Year || log.Seasons.Any(x => x.Year == c.Season.Year)) return;
        var home = c.GamesOf(t.Id).Where(g => g.Played && g.HomeId == t.Id && !g.IsNeutral()).Select(c.CrowdAt).ToList(); var r = CampusRead.Of(s, t);
        log.Seasons.Add(new(c.Season.Year, today, r.Record.W, r.Record.L, r.Rank, r.PrestigeRank, home.Count == 0 ? 0 : home.Average(x => x.Fill), home.Count == 0 ? 0 : (int)Math.Round(home.Average(x => Math.Min(t.ArenaCapacity, x.Count)) / 10) * 10,
            c.MadnessReached(t.Id), t.ArenaCapacity, r.Pending, r.Progress, r.Fading));
    }
}

/// <summary>One stop on the timeline: the campus as it stood on <paramref name="Day"/>, a name for it, and a line on what happened.</summary>
public sealed record CampusFrame(DateOnly Day, string Title, string Line, CampusRead Read, CampusSeason? Season = null, bool Now = false);

/// <summary>Visual run V13: the coached program's campus from the day he was hired to today. Read only. What the save doesn't know isn't drawn, and <see cref="Note"/> says so.</summary>
public sealed record CampusTimeline(IReadOnlyList<CampusFrame> Frames, string Note)
{
    public static string NameOf(CampusPart p) => p switch { CampusPart.Arena => "Arena", CampusPart.Gym => "Practice gym", _ => "Academic center" };
    /// <summary>How a season's March ended, in a few words; "" when the program wasn't in the field.</summary>
    public static string MarchOf(int reached) => reached switch { >= 7 => "national champions", 6 => "lost the national final", 5 => "Final Four", 4 => "Elite Eight", 3 => "Sweet 16", 2 => "round of 32", 1 => "round of 64", 0 => "First Four", _ => "" };
    private static string SeasonName(int year) => $"{year}-{(year + 1) % 100:00}";
    private static string On(DateOnly d) => d.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture);
    /// <summary>The last tournament that was over on a day.</summary>
    internal static int LastMarch(DateOnly d) => d.Month > 4 || d.Month == 4 && d.Day >= 9 ? d.Year : d.Year - 1;

    public static CampusTimeline Of(GameSession s)
    {
        var c = s.World.College!; var t = s.HumanTeam; var b = t.Money.Program; var now = CampusRead.Of(s, t); var hired = s.Job.HiredOn;
        var log = CampusLog.Of(s, t) ?? new CampusLog { Since = s.Today, FromHire = s.Today == hired, Arena = now.Arena, Gym = now.Gym, Center = now.Center, Seats = now.Seats, Settled = true };
        string? state = c.IsReal ? RealWorld.RealColleges.StateOf(t.City) : null; var frames = new List<CampusFrame>(); string note = "";
        // A past day: no game to come, no crowd nobody wrote down, and only the banners that hung then.
        CampusRead Then(DateOnly day, int arena, int gym, int center, int seats, int march, CampusSeason? x = null) => now with
        {
            Arena = arena, Gym = gym, Center = center, Seats = seats, Pending = x?.Pending, Progress = x?.Progress ?? 0, Fill = x?.Fill ?? 0, NextFill = x?.Fill ?? 0, Next = null, NextCrowd = 0, BigNight = false, Tonight = false, Trucks = 0, Tents = false, Camping = false,
            Fading = x?.Fading ?? false, Time = CampusRead.TimeOf(day, state), Record = x == null ? (0, 0) : (x.Wins, x.Losses), Rank = x?.Rank, PrestigeRank = x?.PrestigeRank ?? 0, Banners = CampusRead.BannersOf(c, t, march),
        };
        const string HiredTitle = "The day you were hired";
        if (log.FromHire) frames.Add(new(hired, HiredTitle, On(hired), Then(hired, log.Arena, log.Gym, log.Center, log.Seats, LastMarch(hired))));
        else
        {
            // An older save: the books hold the levels they opened at, not the days anything was built since. A second spell's books opened before it.
            var (arena0, gym0) = b.Ready ? (b.ArenaBase, b.GymBase) : (log.Arena, log.Gym);
            bool first = s.Coach.History.All(j => j.TeamId != t.Id), same = first && arena0 == log.Arena && gym0 == log.Gym && log.Center == 0;
            if (first) frames.Add(new(hired, HiredTitle, On(hired), Then(hired, arena0, gym0, 0, log.Seats, LastMarch(hired))));
            if (same) foreach (var a in c.Awards.Where(a => a.Year >= s.Job.HiredSeason && log.Seasons.All(x => x.Year != a.Year)).OrderBy(a => a.Year))
                if (a.Records.GetValueOrDefault(t.Id) is { Length: >= 3 } rec && rec[0] + rec[1] > 0 && new DateOnly(a.Year + 1, 4, 9) is var end && end <= log.Since)
                    frames.Add(new(end, SeasonName(a.Year), Sentence($"{rec[0]}-{rec[1]}", MarchOf(rec[2])), Then(end, log.Arena, log.Gym, log.Center, log.Seats, a.Year + 1) with { Record = (rec[0], rec[1]) }));
            note = same ? $"This save began keeping crowds and ranks on {On(log.Since)}. Before that the car park is empty."
                : $"This save didn't keep the days buildings opened before {On(log.Since)}, so the time before that isn't shown.";
            if (!same && log.Since < s.Today) frames.Add(new(log.Since, "The first day on record", On(log.Since), Then(log.Since, log.Arena, log.Gym, log.Center, log.Seats, LastMarch(log.Since))));
        }
        var stops = log.Seasons.Select(x => (x.Day, Season: (CampusSeason?)x, New: new List<CampusOpening>()))
            .Concat(log.Opened.GroupBy(o => o.Day).Select(g => (Day: g.Key, Season: (CampusSeason?)null, New: g.GroupBy(o => o.Part).Select(p => p.MaxBy(o => o.Level)!).ToList()))).OrderBy(x => x.Day).ThenBy(x => x.Season == null ? 1 : 0);
        int seats = log.Seats;
        foreach (var (day, x, opened) in stops)
        {
            if (x != null) seats = x.Seats;
            // A season is drawn as it was when the title was decided; what opened later that same day is the next stop.
            int L(CampusPart p) => log.LevelOn(p, x == null ? day : day.AddDays(-1)); int march = log.Seasons.Where(y => y.Day <= day).Select(y => y.Year + 1).Append(LastMarch(day)).Max();
            var r = Then(day, L(CampusPart.Arena), L(CampusPart.Gym), L(CampusPart.Center), seats, march, x);
            if (x != null) frames.Add(new(day, SeasonName(x.Year), Sentence($"{x.Wins}-{x.Losses}", x.Rank is { } n ? $"No. {n} in the last poll" : "", MarchOf(x.Reached), x.Crowd > 0 ? $"{x.Crowd.ToString("N0", CultureInfo.InvariantCulture)} at an average home game" : ""), r, x));
            else frames.Add(new(day, string.Join(", ", opened.Select(o => $"{NameOf(o.Part)} level {o.Level}")), $"Opened {On(day)}", r));
        }
        frames.Add(new(s.Today, "Today", On(s.Today), now, Now: true));
        return new(frames, note);
    }

    private static string Sentence(params string[] parts) => string.Join(", ", parts.Where(p => p.Length > 0));
}

public sealed partial class CollegeWorld
{
    /// <summary>Visual run V13: <see cref="PastOf(Team)"/> as it read after the tournament of <paramref name="year"/> (this career's later ones left out).</summary>
    internal ProgramPast PastOf(Team t, int year) => PastOf(t, SaveMarch().ToDictionary(kv => kv.Key, kv => kv.Value.Where(m => m.Key <= year).ToDictionary(m => m.Key, m => m.Value)));
}
