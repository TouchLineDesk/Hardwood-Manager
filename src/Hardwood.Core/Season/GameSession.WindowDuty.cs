using Hardwood.Core.International;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 471 (USA depth plan, the window half of S2 + S4; `danny-usa-depth-dec17`: "a player called up for a FIBA window misses his
/// club's games that week (outside the NBA)"). Until now the window twelves were picked and their games quick-played while every
/// man in them carried on playing for his club ("Club seasons carried on"). Now, on the eve of a window (the day after your own
/// call-up's deadline), every nation's twelve is named once and kept in the save (<see cref="InternationalHistory.Duty"/>): each
/// player in it whose club is outside the NBA (the NBA keeps its players, K42) is away from the eve of his nation's first game of
/// the window to its last. His club plays those nights without him (<see cref="Player.PlaysFor"/>: the lineups, the quick results
/// and the studio all read it); his nation still has him. Your club's page and the assistant say who is away and until when, and
/// one message names the games he misses. Nothing here draws: the twelves are the same pure pick the window plays with.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>Run 471: a called-up player joins his nation the day before its first game of the window.</summary>
    public const int DutyTravelDays = 1;

    /// <summary>Run 471: once a day, after the call-up's deadline is settled: name the twelves of a window about to start (once),
    /// and drop a window's record once it has been played.</summary>
    private void WindowDutyDay()
    {
        var h = World.International;
        // Review: kept until the window is played, so a window whose last game is early isn't named (and told) again.
        if (h.Duty is { } duty && duty.RemoveAll(d => h.Windows.Any(w => w.Key == d.Key)) > 0 && duty.Count == 0)
            h.Duty = null;
        foreach (var w in FibaCalendar.InYear(Today.Year).Where(e => e.Kind == FibaEventKind.Window && Today >= e.Start.AddDays(-1) && Today < e.End))
        {
            string key = Qualifying.KeyOf(w);
            if (h.Windows.Any(x => x.Key == key)) continue;
            if (h.Duty?.FirstOrDefault(d => d.Key == key) is { } named)
            {
                // Review: a twelve changed mid-window (a withdrawn pick replaced, a man fit again) sends its new men too.
                if (Today >= w.Start && DutyFor(w) is { } now)
                {
                    var have = named.Lines.Select(l => l.PlayerId).ToHashSet();
                    var added = now.Lines.Where(l => !have.Contains(l.PlayerId)).ToList();
                    if (added.Count > 0) { named.Lines.AddRange(added); SyncWindowDuty(); TellWindowDuty(new WindowDuty { Key = key, Lines = added }); }
                }
                continue;
            }
            var record = DutyFor(w);
            if (record == null) continue;
            (h.Duty ??= new()).Add(record);
            SyncWindowDuty();
            TellWindowDuty(record);
        }
    }

    /// <summary>Run 471: the window's twelves as they affect the clubs, or null when the window isn't played (too few ranked
    /// teams). Pure: reads the ranking, the cycle's groups (not kept) and the window's twelves (<see cref="NationalTeams.For"/>).</summary>
    internal WindowDuty? DutyFor(FibaEvent w)
    {
        var h = World.International;
        var full = NationalTeams.For(this, w.Start);
        var ranked = FibaRanking.Apply(full, FibaRanking.Current(h, full));
        if (ranked.Count(t => t.Rank > 0) < 2) return null; // as PlayFibaWindows: no window to play
        var fixtures = Qualifying.FixturesOf(Qualifying.CycleFor(h, w, ranked, keep: false), w);
        var squads = NationalTeams.For(this, w.Start, window: true);
        var record = new WindowDuty { Key = Qualifying.KeyOf(w) };
        foreach (var t in squads)
        {
            string code = t.Nation.Code;
            var days = fixtures.Where(f => f.Home == code || f.Away == code).Select(f => f.Day).ToList();
            if (days.Count == 0) continue; // a bye, or not ranked: nobody travels
            var from = days.Min().AddDays(-DutyTravelDays);
            var until = days.Max();
            foreach (var x in t.Squad)
            {
                if (x.Club is not { } club || NationalTeams.HeldForWindows(this, club)) continue; // a free agent, or an NBA club's man
                record.Lines.Add(new DutyLine(x.Player.Id, club.Id, t.Nation.Name, from, until));
            }
        }
        return record;
    }

    /// <summary>Run 471: copy the saved duty onto the players (on load and when a window's twelves are named). Players not in a
    /// record keep whatever old dates they had, which are past and so mean nothing.</summary>
    public void SyncWindowDuty()
    {
        if (World.International.Duty is not { Count: > 0 } duty) return;
        var people = InternationalPeople();
        foreach (var l in duty.SelectMany(d => d.Lines))
        {
            if (!people.TryGetValue(l.PlayerId, out var p)) continue;
            p.AwayFrom = l.From; p.AwayUntil = l.Until; p.AwayClubId = l.ClubId; p.AwayWith = l.Nation;
        }
    }

    /// <summary>Run 471: your players away with their nations now or in the window about to start, earliest back first.</summary>
    public IReadOnlyList<Player> MyPlayersOnDuty =>
        !Employed ? Array.Empty<Player>()
        : HumanTeam.Roster.Where(p => p.AwayClubId != null && p.AwayUntil is { } u && u >= Today).OrderBy(p => p.AwayUntil).ThenBy(p => p.Name).ToList();

    /// <summary>Run 471: your club's games a player misses while he's away.</summary>
    public IReadOnlyList<MyGame> GamesMissed(Player p) =>
        p.AwayFrom is not { } f || p.AwayUntil is not { } u || p.AwayClubId == null || !Employed
            ? Array.Empty<MyGame>()
            : MyGames().Where(g => !g.Played && g.Date >= f && g.Date <= u && g.Date >= Today).OrderBy(g => g.Date).ToList();

    /// <summary>Run 471: one message when your players' nations call them up for a window: who, with whom, until when, and the
    /// games each misses.</summary>
    private void TellWindowDuty(WindowDuty record)
    {
        if (!Employed) return;
        var ids = HumanTeam.Roster.Select(p => p.Id).ToHashSet();
        var mine = record.Lines.Where(l => ids.Contains(l.PlayerId)).ToList();
        if (mine.Count == 0) return;
        var lines = new List<string>();
        int missedAll = 0;
        foreach (var l in mine.OrderBy(l => l.From).ThenBy(l => l.PlayerId))
        {
            if (HumanTeam.Roster.FirstOrDefault(p => p.Id == l.PlayerId) is not { } p) continue;
            var missed = GamesMissed(p);
            missedAll += missed.Count;
            string games = missed.Count == 0 ? "no games of ours"
                : missed.Count == 1 ? $"1 game ({GameLine(missed[0])})" : $"{missed.Count} games ({string.Join(", ", missed.Select(GameLine))})";
            lines.Add($"{p.Name} ({l.Nation}): away {l.From:MMM d}–{l.Until:MMM d}, misses {games}.");
        }
        if (lines.Count == 0) return;
        string title = lines.Count == 1 ? $"International duty: {HumanTeam.Roster.First(p => p.Id == mine[0].PlayerId).Name} is away until {mine[0].Until:MMM d}"
            : $"International duty: {lines.Count} players away for the FIBA window";
        string tail = missedAll == 0 ? $"We have no games while {(lines.Count == 1 ? "he's" : "they're")} away."
            : HumanTeam.DepthChart is { } ? "The rotation starts the best fit in an away man's place and shares out his minutes; change it on the Rotation page if you prefer. He's back for the first game after his date."
            : lines.Count == 1 ? "Your assistant plays around him, and he's back for the first game after his date."
            : "Your assistant plays around them, and they're back for the first game after their date.";
        Post(title, "FIBA window call-ups. Clubs outside the NBA release their players for the window.\n" + string.Join("\n", lines) + "\n" + tail, "Squad");
    }

    private static string GameLine(MyGame g) => $"{g.Date:MMM d} {(g.Home ? "v" : "at")} {g.Opponent.FullName}";
}
