using System.Globalization;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Core.College;

/// <summary>A building the coach can add to, as the campus log names it (the number is saved).</summary>
public enum CampusPart { Arena = 0, Gym = 1, Center = 2 }

/// <summary>A new level, the day it opened, and what else was being built that day.</summary>
public sealed record CampusOpening(DateOnly Day, CampusPart Part, int Level, FacilityKind? Pending = null, double Progress = 0);

/// <summary>A season as it stood the day the title was decided (<paramref name="Day"/>): the program's record, the last poll, the average home crowd, how far March went, and what was being built. <paramref name="Joined"/>: the coach came with games already played.</summary>
public sealed record CampusSeason(int Year, DateOnly Day, int Wins, int Losses, int? Rank, int PrestigeRank, double Fill, int Crowd, int Reached, int Seats, FacilityKind? Pending = null, double Progress = 0, bool Fading = false, bool Joined = false);

/// <summary>
/// Visual run V13 (`danny-campus-dec24`, slice 2): what the campus timeline is drawn from: what stood when the log began, what opened since and when, and each season's crowd and rank. One for the program you coach, kept with its books
/// (<see cref="ProgramBooks.Campus"/>, optional: an older save has none and starts one the day it loads). It is written from what happened and nothing in the game reads it but the Campus page.
/// </summary>
public sealed class CampusLog
{
    /// <summary>The first day it covers, and whether that is the day the coach was hired (else the save is older than the log).</summary>
    public DateOnly Since { get; set; }
    public bool FromHire { get; set; }
    /// <summary>The levels and the seats on that day. While the program's books haven't been opened (not <see cref="Settled"/>) they are what the books would open at.</summary>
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
    /// <summary>The project already under way on the first day.</summary>
    public FacilityKind? SincePending { get; set; }
    /// <summary>Visual run V15: the program's prestige rank on the first day, and the best one known then (Main Street follows them). Missing in a log begun before that.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? SinceRank { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? BestRank { get; set; }

    /// <summary>Main Street as it stood on a day, by the last rank written down before it; empty when none was.</summary>
    internal IReadOnlyList<CampusShop> StreetOn(DateOnly day)
    {
        var known = Seasons.Where(x => x.Day <= day && x.PrestigeRank > 0).OrderBy(x => x.Day).ToList(); int now = known.Count > 0 ? known[^1].PrestigeRank : SinceRank ?? 0;
        return now == 0 ? Array.Empty<CampusShop>() : CampusShop.Street(now, known.Select(x => x.PrestigeRank).Append(BestRank ?? now).Min(), known.Count > 0 && known[^1].Fading);
    }

    public int LevelOn(CampusPart part, DateOnly day) => Opened.Where(o => o.Part == part && o.Day <= day).Select(o => o.Level).Append(part switch { CampusPart.Arena => Arena, CampusPart.Gym => Gym, _ => Center }).Max();

    /// <summary>The program's log for this spell, or null: one from before you were hired (an earlier spell of yours) is over.</summary>
    public static CampusLog? Of(GameSession s, Team t) => t.Money.Program.Campus is { } log && t == s.HumanTeam && log.Since >= s.Job.HiredOn ? log : null;

    /// <summary>Writes down what is new since the last call: the same day twice writes nothing twice. No random draw.</summary>
    internal static void Note(GameSession s)
    {
        var c = s.World.College!; var t = s.HumanTeam; var b = t.Money.Program; var today = s.Today;
        var (arena, gym, center) = CampusRead.LevelsOf(c, t);
        if (Of(s, t) is not { } log)
        {
            int rank = c.PrestigeRanks().GetValueOrDefault(t.Id);
            b.Campus = log = new CampusLog { Since = today, FromHire = today.DayNumber - s.Job.HiredOn.DayNumber <= 1, Arena = arena, Gym = gym, Center = center, Seats = t.ArenaCapacity, Settled = b.Ready, Pending = b.Pending, SincePending = b.Pending, SinceRank = rank, BestRank = c.BestRank(t, null, rank) };
        }
        // A log begun before Main Street: what the program's long-run standing had built (its rank on the first day stays unknown).
        log.BestRank ??= c.BestRank(t, null, c.Programs.Count);
        // Books first opened after a summer can open higher than the campus stood at the hire: that is a new level like any other. Lower, and the picture never stood higher.
        if (!log.Settled) { log.Arena = Math.Min(log.Arena, b.Ready ? b.ArenaBase : arena); log.Gym = Math.Min(log.Gym, b.Ready ? b.GymBase : gym); log.Settled = b.Ready; }
        if (b.Pending != log.Pending) { log.Pending = b.Pending; log.OrderedOn = b.Pending == null ? null : today; }
        foreach (var (part, level) in new[] { (CampusPart.Arena, arena), (CampusPart.Gym, gym), (CampusPart.Center, center) })
            for (int l = log.LevelOn(part, today) + 1; l <= level; l++) log.Opened.Add(new(today, part, l, b.Pending, b.Pending == null ? 0 : CampusRead.ProgressOn(today, log.OrderedOn)));
        if (c.Season.ChampionId == null || s.Job.HiredSeason > c.Season.Year || log.Seasons.Any(x => x.Year == c.Season.Year)) return;
        var home = c.GamesOf(t.Id).Where(g => g.Played && g.HomeId == t.Id && !g.IsNeutral()).Select(c.CrowdAt).ToList(); var r = CampusRead.Of(s, t);
        // The day the title was decided, though this is written the day after, or weeks later in a save that had no log.
        var final = c.Season.Games.Where(g => g.Played && g.Event == CollegeWorld.Madness).Select(g => g.Date).DefaultIfEmpty(today.AddDays(-1)).Max();
        log.Seasons.Add(new(c.Season.Year, final, r.Record.W, r.Record.L, r.Rank, r.PrestigeRank, home.Count == 0 ? 0 : home.Average(x => x.Fill), home.Count == 0 ? 0 : (int)Math.Round(home.Average(x => Math.Min(t.ArenaCapacity, x.Count)) / 10) * 10,
            c.MadnessReached(t.Id), t.ArenaCapacity, r.Pending, r.Progress, r.Fading, c.GamesOf(t.Id).Any(g => g.Played && g.Date <= s.Job.HiredOn)));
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
    internal static int LastMarch(DateOnly d) => d > MarchCalendar.FinalFour(d.Year - 1).AddDays(2) ? d.Year : d.Year - 1;

    public static CampusTimeline Of(GameSession s)
    {
        var c = s.World.College!; var t = s.HumanTeam; var b = t.Money.Program; var now = CampusRead.Of(s, t); var site = b.NewArena; var hired = s.Job.HiredOn;
        var log = CampusLog.Of(s, t) ?? new CampusLog { Since = s.Today, FromHire = s.Today == hired, Arena = now.Arena, Gym = now.Gym, Center = now.Center, Seats = now.Seats, Settled = true };
        string? state = c.IsReal ? RealWorld.RealColleges.StateOf(t.City) : null; var frames = new List<CampusFrame>(); string note = "";
        // A past day of a project still going up: a part of what stands today (its slipped summers aren't kept by the year).
        double Site(DateOnly day) => site?.Ground is not { } ground || day < ground ? 0 : site.Opened != null ? NewArena.ProgressOn(site, day) : Math.Max(.08, now.NewArena * (day.DayNumber - ground.DayNumber) / Math.Max(1.0, s.Today.DayNumber - ground.DayNumber));
        // A past day: no game to come, no crowd nobody wrote down, and only the banners that hung then.
        CampusRead Then(DateOnly day, int arena, int gym, int center, int seats, int march, CampusSeason? x = null, FacilityKind? pending = null, double progress = 0) => now with
        {
            Arena = arena, Gym = gym, Center = center, Seats = seats, Pending = x?.Pending ?? pending, Progress = x?.Progress ?? progress, Fill = x?.Fill ?? 0, NextFill = x?.Fill ?? 0, Next = null, NextCrowd = 0, BigNight = false, Tonight = false, Trucks = 0, Tents = false, Camping = false,
            NewArena = Site(day), ArenaName = site is { Opened: { } o } && day < o ? now.OldName : now.ArenaName,
            Fading = x?.Fading ?? false, Time = now.Look.Time ?? CampusRead.TimeOf(day, state), Street = log.StreetOn(day), Life = x is { Reached: >= 7 } ? new CampusLife(Parade: CampusLife.NationalTitle) : CampusLife.Quiet, Record = x == null ? (0, 0) : (x.Wins, x.Losses), Rank = x?.Rank, PrestigeRank = x?.PrestigeRank ?? 0, Banners = CampusRead.BannersOf(c, t, march), Memory = now.Memory.On(day, march),
        };
        const string HiredTitle = "The day you were hired"; bool drawn = true;   // drawn: what stood before the log began is known
        string Came(bool joined) => joined ? $"you came on {On(hired)}" : ""; double started = log.SincePending == null ? 0 : CampusRead.ProgressOn(log.Since);
        if (log.FromHire) frames.Add(new(hired, HiredTitle, On(hired), Then(hired, log.Arena, log.Gym, log.Center, log.Seats, LastMarch(hired), pending: log.SincePending, progress: started)));
        else
        {
            // An older save: the books hold the levels they opened at, not the days anything was built since. A second spell's books opened before it.
            var (arena0, gym0) = b.Ready ? (b.ArenaBase, b.GymBase) : (log.Arena, log.Gym);
            bool first = s.Coach.History.All(j => j.TeamId != t.Id), same = first && arena0 == log.Arena && gym0 == log.Gym && log.Center == 0; drawn = same;
            if (first) frames.Add(new(hired, HiredTitle, On(hired), Then(hired, arena0, gym0, 0, log.Seats, LastMarch(hired))));
            if (same) foreach (var a in c.Awards.Where(a => a.Year >= s.Job.HiredSeason && log.Seasons.All(x => x.Year != a.Year)).OrderBy(a => a.Year))
                if (a.Records.GetValueOrDefault(t.Id) is { Length: >= 3 } rec && rec[0] + rec[1] > 0 && new DateOnly(a.Year + 1, 4, 9) is var end && end <= log.Since)
                    frames.Add(new(end, SeasonName(a.Year), Sentence($"{rec[0]}-{rec[1]}", MarchOf(rec[2]), Came(a.Year == s.Job.HiredSeason && hired > new DateOnly(a.Year, 11, 10))), Then(end, log.Arena, log.Gym, log.Center, log.Seats, a.Year + 1) with { Record = (rec[0], rec[1]) }));
            note = same ? $"This save began keeping crowds and ranks on {On(log.Since)}. The car park is empty where none was kept."
                : $"This save didn't keep the days buildings opened before {On(log.Since)}, so the time before that isn't shown.";
            if (!same && log.Since < s.Today) frames.Add(new(log.Since, "The first day on record", On(log.Since), Then(log.Since, log.Arena, log.Gym, log.Center, log.Seats, LastMarch(log.Since), pending: log.SincePending, progress: started)));
        }
        // A season that was over before the log began is drawn only when what stood then is known.
        var stops = log.Seasons.Where(x => drawn || x.Day >= log.Since).Select(x => (x.Day, Season: (CampusSeason?)x, New: new List<CampusOpening>()))
            .Concat(log.Opened.GroupBy(o => o.Day).Select(g => (Day: g.Key, Season: (CampusSeason?)null, New: g.GroupBy(o => o.Part).Select(p => p.MaxBy(o => o.Level)!).ToList()))).OrderBy(x => x.Day).ThenBy(x => x.Season == null ? 1 : 0);
        int seats = log.Seats;
        foreach (var (day, x, opened) in stops)
        {
            if (x != null) seats = x.Seats; else if (site?.Opened is { } moved && day >= moved) seats = Math.Max(seats, site.Seats);   // run 575: the new building's, before a season there is written down
            int L(CampusPart p) => log.LevelOn(p, day); int march = log.Seasons.Where(y => y.Day <= day).Select(y => y.Year + 1).Append(LastMarch(day)).Max();
            var r = Then(day, L(CampusPart.Arena), L(CampusPart.Gym), L(CampusPart.Center), seats, march, x, opened.LastOrDefault()?.Pending, opened.LastOrDefault()?.Progress ?? 0);
            if (x != null) frames.Add(new(day, SeasonName(x.Year), Sentence($"{x.Wins}-{x.Losses}", x.Rank is { } n ? $"No. {n} in the last poll" : "", MarchOf(x.Reached), x.Crowd > 0 ? $"{x.Crowd.ToString("N0", CultureInfo.InvariantCulture)} at an average home game" : "", Came(x.Joined)), r, x));
            else frames.Add(new(day, string.Join(", ", opened.Select(o => $"{NameOf(o.Part)} level {o.Level}")), $"Opened {On(day)}", r));
        }
        // Run 575: the days a brand-new arena was begun and opened, from the project itself.
        foreach (var (day, title) in new[] { (site?.Ground, "Ground broken on a new arena"), (site?.Opened, "The new arena opened") })
            if (day is { } d && d >= frames[0].Day && d <= s.Today && frames.FindLastIndex(f => f.Day <= d) is >= 0 and var at && frames[at].Read is var was)
                frames.Insert(at + 1, new(d, title, On(d), Then(d, was.Arena, was.Gym, was.Center, d == site!.Opened ? site.Seats : was.Seats, LastMarch(d), pending: was.Pending, progress: was.Progress)));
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
