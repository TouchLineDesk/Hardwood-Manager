using System.Globalization;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 533 (broadcast package item 6, Danny's canvas board "All-Star starters", `danny-broadcast-graphics-dec22`): the top
/// league's ten All-Star starters, two guards and three frontcourt men a conference, and the order HSN turns their cards over:
/// East and West in turn from the centre back to the first guard, each conference's captain last. Read from
/// <see cref="GameSession.Midseason"/>; nothing is saved here and nothing random is drawn. The game has no fan vote, so a card
/// carries the man's season instead of a vote count.
/// </summary>
public sealed record AllStarShow(int Year, IReadOnlyList<AllStarShow.Starter> East, IReadOnlyList<AllStarShow.Starter> West,
                                 IReadOnlyList<AllStarShow.Starter> Order, string Score, string Mvp)
{
    /// <summary>The starters lead each conference's list (<see cref="AwardsEngine.AllStar"/>).</summary>
    public const int Five = 5;
    /// <summary>Days after the game that an unseen board still opens on its closed cards; later it opens on all ten.</summary>
    public const int FreshDays = 7;

    /// <summary>One starter. <see cref="Club"/> is the club he is with (a man released since: the one he played for). <see cref="Lines"/>: his season so far.</summary>
    public sealed record Starter(Player Player, Team? Club, string Pos, int? Number, IReadOnlyList<string> Lines, bool Captain, bool Mine)
    {
        /// <summary>H754 (run 536): hurt on the day, so he was picked but didn't play; <see cref="StandIn"/> took his place in the five.</summary>
        public bool Out { get; init; }
        public Player? StandIn { get; init; }
    }

    private static bool Guard(Player p) => p.PrimaryPosition is Position.PG or Position.SG;

    /// <summary>H754: who comes into the five for each hurt starter of one conference: the best-ranked fit reserve of his kind (guard or
    /// frontcourt), else the best-ranked one left.</summary>
    public static IReadOnlyDictionary<int, Player> StandIns(SeasonAwards a, IReadOnlyList<int> side, Func<int, Player?> find)
    {
        var bench = side.Skip(Five).Where(id => !a.AllStarsOut.Contains(id)).Select(find).OfType<Player>().ToList();
        var d = new Dictionary<int, Player>();
        foreach (var p in side.Take(Five).Where(a.AllStarsOut.Contains).Select(find).OfType<Player>())
            if ((bench.FirstOrDefault(x => Guard(x) == Guard(p)) ?? bench.FirstOrDefault()) is { } next) { d[p.Id] = next; bench.Remove(next); }
        return d;
    }

    public static bool Starts(SeasonAwards a, int id) => a.AllStarsEast.Take(Five).Contains(id) || a.AllStarsWest.Take(Five).Contains(id);

    /// <summary>The week the reveal is news.</summary>
    public static bool Fresh(GameSession s) => s.Today <= s.AllStarDate.AddDays(FreshDays);

    /// <summary>This season's message about the game, whose link opens the board.</summary>
    public static bool IsStory(GameSession s, InboxMessage m) =>
        m.Category == "League" && m.Title == "All-Star Game" && s.Midseason != null && s.Phase != SessionPhase.Offseason && m.Date >= s.AllStarDate;

    /// <summary>The board, or null before the teams are picked (or when a conference couldn't field five).</summary>
    public static AllStarShow? Build(GameSession s)
    {
        if (s.Midseason is not { } a || s.Phase == SessionPhase.Offseason) return null;
        var east = Side(s, a, a.AllStarsEast);
        var west = Side(s, a, a.AllStarsWest);
        if (east.Count < Five || west.Count < Five) return null;
        var (e, w) = (Turn(east), Turn(west));
        var order = Enumerable.Range(0, Five).SelectMany(i => new[] { e[i], w[i] }).ToList();
        return new AllStarShow(a.Season + 1, east, west, order, a.AllStarGame, a.AllStarMvpId is { } m ? s.AnyPlayer(m)?.Name ?? "" : "");
    }

    /// <summary>The last card first, the captain at the end.</summary>
    private static List<Starter> Turn(IReadOnlyList<Starter> side) => side.Reverse().OrderBy(x => x.Captain).ToList();

    /// <summary>Guards, forwards, then centres, each as they were ranked.</summary>
    private static List<Starter> Side(GameSession s, SeasonAwards a, IReadOnlyList<int> ids) =>
        ids.Take(Five).Select(s.AnyPlayer).OfType<Player>().Select(p => Make(s, a, p) with { Out = a.AllStarsOut.Contains(p.Id), StandIn = StandIns(a, ids, s.AnyPlayer).GetValueOrDefault(p.Id) }).OrderBy(x => "GFC".IndexOf(x.Pos, StringComparison.Ordinal)).ToList();

    private static Starter Make(GameSession s, SeasonAwards a, Player p)
    {
        var st = s.Stats.GetValueOrDefault(p.Id);
        // His club today: the season's stats keep the club he started it with, even after a move.
        var club = s.FindTeam(p.TeamId ?? st?.TeamId ?? -1);
        bool guard = Guard(p);
        string pos = guard ? "G" : p.PrimaryPosition == Position.C ? "C" : "F";
        string N(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
        var lines = st is { Games: > 0 } ? new[] { $"{N(st.Ppg)} pts", guard ? $"{N(st.Apg)} ast" : $"{N(st.Rpg)} reb" } : Array.Empty<string>();
        // The match view's number (the game keeps none); a man released since has no shirt.
        int? number = club != null && ShirtNumbers.For(club, s.RetiredShirtsOf(club)).TryGetValue(p, out var n) ? n : null;
        return new Starter(p, club, pos, number, lines, a.AllStarCaptains.Contains(p.Id), s.Employed && p.TeamId == s.HumanTeam.Id);
    }
}
