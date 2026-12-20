using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>Run 491 (USA depth plan L8): why a free agent is on the market: an undrafted college senior, or a veteran his club let go.</summary>
public enum UnwantedKind { None, UndraftedSenior, ReleasedVeteran }

/// <summary>
/// Run 491 (USA depth plan L8, <c>danny-usa-depth-dec17</c>): unwanted players and local players for a lower US club.
/// <list type="bullet">
/// <item><b>The unwanted market:</b> free agents are labelled as undrafted seniors (a college graduate nobody drafted, from the
/// last two classes) or released veterans (28+, with the club that let him go when the game knows it), on Transactions and
/// in a once-a-season message in the league season's first week for a coach in the US lower divisions: the ones who would come, fit the owner's wages and
/// would play for you. A veteran released during the season who would play for you gets a short message (three a season at
/// most). Nothing here is saved or draws a random number.</item>
/// <item><b>Local players:</b> a player who grew up where your club plays already asks 3% less of you (D88 A,
/// <see cref="TieShare"/>); now he draws fans too: each local on your roster lifts your league home crowd's mood
/// (<see cref="FanCulture.LocalDraw"/>) from now on (tonight's house; past nights keep the crowds they had), and the pre-game
/// crowd line names him. The draw changes the house, not the money.</item>
/// </list>
/// </summary>
public sealed partial class GameSession
{
    /// <summary>The most players the season's market message names.</summary>
    public const int UnwantedListed = 6;
    /// <summary>The most "Let go" messages (a veteran just let go who would play for you) a season.</summary>
    public const int ReleasedPerSeason = 3;
    /// <summary>From this age a free agent who isn't an undrafted senior is a released veteran.</summary>
    public const int VeteranAge = 28;

    /// <summary>The free agents seen at the end of yesterday (not saved: the first day after a load only remembers).</summary>
    private HashSet<int>? _poolSeen;

    /// <summary>Whether you coach a club in the US lower divisions (the G League to tier 5).</summary>
    public bool InUsaLowerLeague => Employed && !InCollege && !InNabl && HumanLeague is { } c && UsaPyramid.IsNational(c.Key);

    /// <summary>Why this free agent is on the market (<see cref="UnwantedKind.None"/> for anyone else, or a player under contract).</summary>
    public UnwantedKind UnwantedKindOf(Player p)
    {
        if (p.TeamId != null || p.Contract != null) return UnwantedKind.None;
        if (p.Draft == null && p.RookieSeason is int r && r >= League.Season - 1 && p.Age(Today) <= 24 && RootsOf(p).College != null)
            return UnwantedKind.UndraftedSenior;
        return p.Age(Today) >= VeteranAge ? UnwantedKind.ReleasedVeteran : UnwantedKind.None;
    }

    /// <summary>The free agent's label on Transactions and in the messages: "Undrafted senior (class of 2027)", "Veteran let go by
    /// the Iowa Wolves" (released, or his deal ran out), "Unsigned veteran" (no club on record); plus "hometown" when he grew up
    /// where your club plays. "" when there is nothing to say.</summary>
    public string UnwantedLabel(Player p)
    {
        string what = UnwantedKindOf(p) switch
        {
            UnwantedKind.UndraftedSenior => $"Undrafted senior (class of {p.RookieSeason})",
            UnwantedKind.ReleasedVeteran => LetGoByYou(p) ? "Veteran you let go"
                : LastClubOf(p) is { } last ? $"Veteran let go by {last.TheFullName}" : "Unsigned veteran",
            _ => "",
        };
        if (!IsLocal(p)) return what;
        return what.Length == 0 ? "Hometown" : $"{what} · hometown";
    }

    /// <summary>Review (PR #572): a player your club released or let go (he is never offered back to you as "unwanted").</summary>
    private bool LetGoByYou(Player p) =>
        Employed && (WaivedPlayers.Any(w => w.PlayerId == p.Id && w.ClubId == HumanTeam.Id) || LastClubOf(p) == HumanTeam);

    /// <summary>Whether a player grew up where your pro club plays (never for a college program, a national side or out of work).</summary>
    public bool IsLocal(Player p) => Employed && !InCollege && HumanTeam.Division != "FIBA" && IsHome(RootsOf(p), PlaceOf(HumanTeam));

    /// <summary>Your roster's locals, best first (the crowd's draw).</summary>
    public List<Player> MyLocals() =>
        Employed && !InCollege && HumanTeam.Division != "FIBA"
            ? HumanTeam.Roster.Where(IsLocal).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).ToList()
            : new List<Player>();

    /// <summary>
    /// The unwanted players you could sign today: free agents who are undrafted seniors or released veterans, would talk to you,
    /// whose lowest terms the owner would fund, and who would play for you (a starter or one of your nine). Locals first among
    /// equals, then ability. Empty outside a US lower club.
    /// </summary>
    public List<Player> UnwantedMarket()
    {
        if (!InUsaLowerLeague) return new List<Player>();
        var fit = new TransferFit(HumanTeam, MyRosterMax, Today);
        return League.FreeAgents.Distinct()
            .Where(p => UnwantedKindOf(p) != UnwantedKind.None && !LetGoByYou(p) && WouldPlayAndCome(p, fit))
            .OrderByDescending(p => p.CurrentAbility + (IsLocal(p) ? 3 : 0)).ThenByDescending(p => p.PotentialAbility).ThenBy(p => p.Id)
            .ToList();
    }

    private bool WouldPlayAndCome(Player p, TransferFit fit) =>
        fit.For(p).Improves && CannotTalkWithRoom(p) == null && WageFit(p).CanFit && WaiverBar(p) == null;

    /// <summary>Run at the end of each day: the season's market message, and a veteran just released who would play for you.</summary>
    internal void UnwantedDay()
    {
        var pool = League.FreeAgents.Select(p => p.Id).ToHashSet();
        var seen = _poolSeen;
        _poolSeen = pool;
        if (!InUsaLowerLeague || Phase != SessionPhase.RegularSeason) return;
        // Review (PR #572): the season's message is an opening-week story (the market is only worked out in that week); later
        // arrivals are told one at a time as "Let go".
        if (OpeningWeek() && !Inbox.Any(m => m.Title.StartsWith("The unwanted market") && m.Date >= new DateOnly(League.Season, 8, 1)))
        {
            var (title, body) = UnwantedStory();
            if (title.Length > 0) { Post(title, body, "Roster"); return; }
        }
        if (seen == null) return;   // the first day after a load: no "new" arrivals to tell
        var fresh = League.FreeAgents.Where(p => !seen.Contains(p.Id) && UnwantedKindOf(p) == UnwantedKind.ReleasedVeteran && !LetGoByYou(p)).ToList();
        if (fresh.Count == 0) return;
        if (Inbox.Count(m => m.Title.StartsWith("Let go: ") && m.Date >= new DateOnly(League.Season, 8, 1)) >= ReleasedPerSeason) return;
        var fit = new TransferFit(HumanTeam, MyRosterMax, Today);
        var best = fresh.Where(p => WouldPlayAndCome(p, fit)).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).FirstOrDefault();
        if (best == null) return;
        Post($"Let go: {best.Name}", ReleasedBody(best, fit), "Roster");
    }

    /// <summary>Your league season's first week (its first regular-season game and the six days after).</summary>
    private bool OpeningWeek()
    {
        var first = MyGames().Where(g => g.Group == ScheduleFilter.Regular).Select(g => (DateOnly?)g.Date).Min();
        return first is { } d && Today >= d && Today <= d.AddDays(OpeningWeekDays - 1);
    }

    /// <summary>The days after opening night the season's market message may still come (a short first week of no games).</summary>
    public const int OpeningWeekDays = 7;

    /// <summary>The season's message for a lower US club: who is out there, and why each is. ("", "") when nobody would play for you.</summary>
    internal (string Title, string Body) UnwantedStory()
    {
        var market = UnwantedMarket();
        if (market.Count == 0) return ("", "");
        var fit = new TransferFit(HumanTeam, MyRosterMax, Today);
        int seniors = market.Count(p => UnwantedKindOf(p) == UnwantedKind.UndraftedSenior);
        int veterans = market.Count - seniors;
        var parts = new List<string>();
        if (seniors > 0) parts.Add(UPlural(seniors, "undrafted senior"));
        if (veterans > 0) parts.Add(UPlural(veterans, "veteran"));
        // Both kinds on the list: the best veterans, then the best seniors, filling up from either.
        var vets = market.Where(p => UnwantedKindOf(p) == UnwantedKind.ReleasedVeteran).ToList();
        var kids = market.Where(p => UnwantedKindOf(p) == UnwantedKind.UndraftedSenior).ToList();
        int takeVets = Math.Min(vets.Count, Math.Max(UnwantedListed - Math.Min(kids.Count, UnwantedListed / 3), UnwantedListed - kids.Count));
        var shown = vets.Take(takeVets).Concat(kids.Take(UnwantedListed - takeVets)).ToList();
        var lines = shown.Select(p => $"• {UnwantedLine(p, fit)}");
        int locals = market.Count(IsLocal);
        string localNote = locals > 0
            ? $"\n\n{UPlural(locals, "of them grew", "of them grew")} up near {HumanTeam.TheFullName}: a local asks {CareerTies.HomeShare * 100:0}% less of you, and the crowd turns out to see one of its own."
            : "";
        string body = (market.Count == 1 ? $"Nobody else signed him, but he would play for {HumanTeam.TheFullName}: " : $"Nobody else signed them, but they would play for {HumanTeam.TheFullName}: ")
            + $"{string.Join(" and ", parts)} "
            + $"{(market.Count == 1 ? "is" : "are")} still looking for a club, would talk to you, and fit the owner's wages.\n\n"
            + string.Join("\n", lines)
            + (market.Count > UnwantedListed ? $"\n…and {market.Count - UnwantedListed} more." : "")
            + localNote
            + "\n\nThey're on Transactions › Find players, under Free agents. No fee: straight to a contract.";
        return ("The unwanted market: players nobody signed", body);
    }

    private string ReleasedBody(Player p, TransferFit fit) =>
        $"{UnwantedLine(p, fit)}\n\nHe's a free agent today, would talk to you, and fits the owner's wages. No fee: straight to a contract "
        + "(Transactions › Find players, Free agents).";

    private string UnwantedLine(Player p, TransferFit fit)
    {
        string why = UnwantedLabel(p);
        return $"{p.Name} ({p.PrimaryPosition}, {p.Age(Today)}, ability {p.CurrentAbility}): {why}. {fit.For(p).Text}; asks {Budgets.Money(PeekDemand(p).Wage)}.";
    }

    private static string UPlural(int n, string one, string? many = null) => n == 1 ? $"1 {one}" : $"{n} {many ?? one + "s"}";
}
