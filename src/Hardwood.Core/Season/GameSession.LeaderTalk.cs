using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// Danny's Dec 1 note (`danny-playtest-dec1-would-like-a-word`, run 276): "'marcus cross would like a word' ok? so... what
/// now?" A message about an unhappy player carries its actions: talk to him right there, or ask a team leader to have a word.
/// The leader's talk uses no dice (the shared stream is untouched): whether it lands is read from the leader's leadership
/// and the player's personality, so asking again gives the same answer until something changes.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>A team-mate needs at least this leadership (1–20) to settle someone else.</summary>
    public const int LeaderPar = 12;
    /// <summary>What a leader's word must reach to land (see <see cref="LeaderScore"/>).</summary>
    public const double LeaderLands = 12.5;
    /// <summary>The lift a leader's word gives, and the lasting part (for four weeks).</summary>
    public const double LeaderLift = 6, LeaderBoost = 4;
    public const string LeaderBoostPrefix = "A word from ";
    /// <summary>Review (run 276, High): a team leader talks to the same player at most once in four weeks, whatever the outcome,
    /// kept on the player (saved), so deleting the result message or a later talk can't reopen it.</summary>
    public const int LeaderCooldownDays = 28;

    private static readonly string[] SubjectSuffixes = { " still wants a word", " wants a word", " takes it to the dressing room", " asks to leave", " requests a trade" };

    /// <summary>The player a "wants a word", "takes it to the dressing room" (K37 A) or "requests a trade" message is about, while he is still on your roster; else null.</summary>
    public Player? MessageSubject(InboxMessage m)
    {
        if (!Employed || m.Category != "Squad") return null;
        foreach (var suffix in SubjectSuffixes)
            if (m.Title.EndsWith(suffix, StringComparison.Ordinal))
            {
                string name = m.Title[..^suffix.Length];
                // Review (run 276): two players with the same name can't be told apart from a title, so neither is picked.
                var named = HumanTeam.Roster.Where(p => p.Name == name).Take(2).ToList();
                return named.Count == 1 ? named[0] : null;
            }
        return null;
    }

    /// <summary>
    /// The team-mate best placed to talk to him: a captain first (college), then the highest leadership. He must have
    /// <see cref="LeaderPar"/>+ leadership, be content himself (morale 50+) and not want out. Null when nobody qualifies.
    /// </summary>
    public Player? TeamLeader(Player about) =>
        !Employed ? null
        : HumanTeam.Roster
            .Where(x => x.Id != about.Id && x.Attributes[Attr.Leadership] >= LeaderPar && x.Morale >= 50 && !x.TradeRequested)
            .OrderByDescending(x => IsCaptain(x))
            .ThenByDescending(x => x.Attributes[Attr.Leadership])
            .ThenByDescending(x => x.Age(Today))
            .ThenBy(x => x.Id)
            .FirstOrDefault();

    /// <summary>
    /// How well the leader's word carries: his leadership, plus the player's professionalism, less his ego, plus a little
    /// for an even temper; a named captain counts one more.
    /// </summary>
    public double LeaderScore(Player leader, Player p)
    {
        var h = p.Hidden;
        return leader.Attributes[Attr.Leadership] + (h.Professionalism - 10) * 0.4 - (h.Ego - 10) * 0.4
               + (h.Temperament - 10) * 0.2 + (IsCaptain(leader) ? 1 : 0);
    }

    /// <summary>Why a team leader can't talk to him now, or null.</summary>
    public string? LeaderTalkBlocked(Player p)
    {
        if (!Employed || p.TeamId != HumanTeam.Id) return "He isn't one of your players.";
        string last = p.LastName;
        if (p.LastLeaderTalk is { } last2 && Today.DayNumber - last2.DayNumber < LeaderCooldownDays)
            return $"A team-mate spoke to {last} on {last2:MMM d}; it can't be tried again until {last2.AddDays(LeaderCooldownDays):MMM d}.";
        if (p.Morale >= 50 && !p.TradeRequested) return $"{last} is content now: there's nothing for a team-mate to settle.";
        if (TeamLeader(p) == null)
            return $"Nobody in the room can do it: a team leader needs leadership {LeaderPar}+ (of 20) and has to be happy himself.";
        return null;
    }

    /// <summary>The button's hint: who would go, and how it's likely to land.</summary>
    public string LeaderTalkHint(Player p)
    {
        if (LeaderTalkBlocked(p) is { } why) return why;
        var leader = TeamLeader(p)!;
        string role = IsCaptain(leader) ? "your captain" : "a team leader";
        bool lands = LeaderScore(leader, p) >= LeaderLands;
        return $"{leader.Name} ({role}, leadership {leader.Attributes[Attr.Leadership]} of 20) has a word with him. "
               + (lands ? $"{leader.LastName} thinks he can get through to him." : $"{leader.LastName} isn't sure {p.LastName} will take it from a team-mate.")
               + " It doesn't use your weekly talk.";
    }

    /// <summary>
    /// Ask the team leader to talk to an unhappy player. It lands or it doesn't (no dice); a word that lands lifts his mood
    /// (+6, with +4 lasting four weeks when no other lift is running), at most once in four weeks, never withdraws a trade request, and the result is posted to the inbox.
    /// </summary>
    public People.TalkResult AskLeaderToTalk(Player p)
    {
        if (LeaderTalkBlocked(p) is { } why) return new(why, 0, false);
        var leader = TeamLeader(p)!;
        string name = p.FirstName;
        People.TalkResult r;
        if (LeaderScore(leader, p) >= LeaderLands)
        {
            p.Morale = Math.Clamp(p.Morale + LeaderLift, 0, 100);
            // Review (run 276, Medium): the lasting part only when no other lift is running, so it never relabels one that
            // means something else (a settled player's, or "Waiting his turn").
            if (p.BoostUntil is not { } bu || bu <= Today)
                People.PeopleEngine.Boost(p, LeaderBoost, Today.AddDays(LeaderCooldownDays), LeaderBoostPrefix + leader.Name, Today);
            r = new($"{leader.Name} takes {name} aside after practice. {name} listens: \"He's right. I'll keep my head down and work.\" "
                    + $"His mood lifts (+{LeaderLift:0})."
                    + (p.TradeRequested && !InCollege ? " He still wants to leave, though: only you can settle that." : ""), LeaderLift, true);
        }
        else
            r = new($"{leader.Name} tries, but {name} isn't having it from a team-mate. \"This is between me and the coach.\" "
                    + "Nothing changes: talk to him yourself.", 0, false);
        p.LastLeaderTalk = Today;
        Post($"{leader.Name} spoke to {p.Name}", r.Reply, "Squad");
        SaveNow();
        return r;
    }
}
