using Hardwood.Core.International;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 434 (Danny's queue `danny-queue-428-437-dec14`): the live group draw and the medal ceremony. The World Cup and the
/// continental championships are drawn on their day in late April (<see cref="TournamentDraws.DayIn"/>) from the field and
/// stream they will be played from, so the groups shown are the groups played; the news names the group of death. A career
/// that never lives the draw's day (it starts later) plays the same draw at the jump, and watches it afterwards from the record.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>The draws waiting for their tournament (World Cup, then the continental championships in calendar order).</summary>
    public IReadOnlyList<TournamentDraw> UpcomingDraws() => World.International.Draws ?? (IReadOnlyList<TournamentDraw>)Array.Empty<TournamentDraw>();

    /// <summary>Every played World Cup, Olympics, continental championship and U23 Nations Cup's draw, newest first.</summary>
    public List<TournamentDraw> PlayedDraws()
    {
        var h = World.International;
        return h.WorldCups.Concat(h.Olympics).Concat(h.Continentals).Concat(h.U23Cups)
            .Where(r => r.Final != null)
            .Select(r => TournamentDraw.FromRecord(r, r.Title)).Where(d => d != null).Select(d => d!)
            .OrderByDescending(d => d.Day).ThenBy(d => d.Title, StringComparer.Ordinal).ToList();
    }

    /// <summary>The day's hook: on (or after) the draw day, before the first tournament starts, make the year's draws once.</summary>
    private void TournamentDrawDay()
    {
        if (TournamentDraws.DayIn(Today.Year) is not { } day || Today < day || _drawsTriedFor == Today.Year) return;
        _drawsTriedFor = Today.Year; // review: a year whose field can't be drawn (a small world) isn't rebuilt every day
        MakeDraws(Today.Year, post: Today == day); // review: a draw made late (a save from an older build) isn't "made today"
    }

    private int _drawsTriedFor;

    /// <summary>Make the year's World Cup and continental draws, if not made and not yet played. <paramref name="post"/>: tell the news.</summary>
    internal void MakeDraws(int year, bool post)
    {
        var h = World.International;
        if (TournamentDraws.DayIn(year) is not { } drawDay) return;
        var made = new List<TournamentDraw>();
        if (WorldCup.EventIn(year) is { } wc && Today < wc.Start && !h.WorldCups.Any(w => w.Year == year)
            && h.Draws?.Any(d => d.Key == wc.Name) != true && WorldCup.Setup(this, year) is { } set)
        {
            var groups = WorldCup.Draw(set.Field, set.Rng).Select(g => g.Select(t => t.Nation.Code).ToList()).ToList();
            made.Add(TournamentDraw.Make(wc.Name, wc.Name, year, Min(drawDay, Today), wc.Where, set.Field, groups));
        }
        if (FibaCalendar.IsContinentalYear(year) && !h.Continentals.Any(c => c.Year == year))
            foreach (var ev in FibaCalendar.InYear(year).Where(e => e.Kind == FibaEventKind.Continental).OrderBy(e => e.Start))
            {
                if (Today >= ev.Start || h.Draws?.Any(d => d.Key == ev.Name) == true) continue;
                var (field, size) = Continentals.FieldFor(this, ev);
                if (field.Count < 4) continue;
                var zone = field[0].Nation.Zone;
                made.Add(TournamentDraw.Make(ev.Name, ev.Name, year, Min(drawDay, Today), ev.Where, field,
                    Continentals.Draw(field, size, Continentals.StreamOf(this, year, zone)))); // H586: the stream it's played from
            }
        if (made.Count == 0) return;
        (h.Draws ??= new()).AddRange(made);
        if (post) PostDraws(made);
    }

    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;

    /// <summary>Run 434: a played tournament's saved draw is in its record now.</summary>
    private void PruneDraws()
    {
        var h = World.International;
        if (h.Draws == null) return;
        var played = h.WorldCups.Concat(h.Continentals).Select(r => r.Title).ToHashSet();
        // Review: a drawn event that never played (its field shrank) goes once its dates are past.
        h.Draws.RemoveAll(d => played.Contains(d.Key) || d.Year < Today.Year - 1
                               || FibaCalendar.InYear(d.Year).FirstOrDefault(e => e.Name == d.Key) is { } ev && ev.End < Today);
        if (h.Draws.Count == 0) h.Draws = null;
    }

    /// <summary>
    /// The draw's news (the news budget, `danny-safeguards-dec14`): the national coach whose nation was drawn gets a message of
    /// his own; everyone else reads the group of death in the weekly "Around the world".
    /// </summary>
    private void PostDraws(IReadOnlyList<TournamentDraw> made)
    {
        string mine = NationalJobState.Code ?? "";
        foreach (var d in made)
        {
            int death = d.DeathGroup;
            string deathLine = death < 0 ? "" : $"The group of death is {d.GroupLine(death)}.";
            int yours = mine == "" ? -1 : d.Groups.FindIndex(g => g.Contains(mine));
            if (yours >= 0)
            {
                var rivals = d.Groups[yours].Where(c => c != mine).Select(c => d.RankOf(c) > 0 ? $"{d.NameOf(c)} (No. {d.RankOf(c)})" : d.NameOf(c)).ToList();
                string body = $"The {d.Short} draw was made today: {d.NameOf(mine)} are in {WorldCup.GroupName(yours)} with {Joined(rivals)}."
                              + (yours == death ? " It's the group of death." : deathLine != "" ? $" {deathLine}" : "")
                              + "\n\nAll the groups: " + string.Join("; ", Enumerable.Range(0, d.Groups.Count).Select(d.GroupLine)) + "."
                              + "\n\nWatch the draw, pot by pot, on the International page.";
                Post($"{d.Short} draw: {d.NameOf(mine)} in {WorldCup.GroupName(yours)}", body, "World");
            }
            else if (deathLine != "")
                // H588 (run 436): the digest prints "title: body", so the body names the teams, not the group again.
                PostWorld($"The {d.Short} draw: {WorldCup.GroupName(death)} is the group of death",
                    $"{d.TeamsLine(death)}. The draw is on the International page.");
        }
    }

    private static string Joined(IReadOnlyList<string> items) => items.Count <= 1 ? string.Join("", items)
        : string.Join(", ", items.Take(items.Count - 1)) + " and " + items[^1];

    /// <summary>Run 434 (the medal ceremony): the played tournaments with a final, newest first (senior, U23 and youth).</summary>
    public List<WorldCupRecord> CeremonyRecords()
    {
        var h = World.International;
        return h.WorldCups.Concat(h.Olympics).Concat(h.Continentals).Concat(h.U23Cups).Concat(h.YouthCups)
            .Where(r => r.Final != null)
            .OrderByDescending(r => FinalDay(r)).ThenBy(r => r.Title, StringComparer.Ordinal).ToList();
    }

    /// <summary>The newest senior tournament (World Cup, Olympics or continental) whose ceremony hasn't been shown, or null.</summary>
    public WorldCupRecord? UnseenCeremony()
    {
        var seen = World.International.CeremoniesSeen;
        return CeremonyRecords().FirstOrDefault(r => r.Kind is "" or "Olympics" or "Continental" && seen?.Contains(r.Short) != true
                                                     && FinalDay(r) <= Today && FinalDay(r) >= Today.AddDays(-200));
    }

    /// <summary>The ceremony was shown: it and every other senior tournament of the same summer (four continentals end in one
    /// jump) won't open by themselves again.</summary>
    public void MarkCeremonySeen(WorldCupRecord rec)
    {
        var l = World.International.CeremoniesSeen ??= new();
        foreach (var r in CeremonyRecords().Where(r => r == rec || r.Year == rec.Year && r.Kind is "" or "Olympics" or "Continental"))
            if (!l.Contains(r.Short)) l.Add(r.Short);
    }

    internal static DateOnly FinalDay(WorldCupRecord r) => r.Final is { } f
        && DateOnly.TryParseExact($"{f.Day} {r.Year}", "MMM d yyyy", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)
        ? d : new DateOnly(r.Year, 9, 1);
}
