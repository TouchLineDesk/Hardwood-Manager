using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Core.People;

public enum TalkTopic { Praise, Criticise, PromiseMinutes, DiscussRole, AskWhatsWrong, PromiseTrade, RefuseTrade, ConvinceToStay, AskForPatience }

public sealed record TalkResult(string Reply, double MoraleChange, bool Positive);

/// <summary>
/// One-on-one conversations between the coach and a player (decision #64). What works depends on who he is:
/// professionals take criticism well, hot-heads don't; ambitious players with egos want minutes and money; loyal
/// players can be talked out of a trade request. Broken promises cost trust for three months.
/// </summary>
public static class Talks
{
    public const int CooldownDays = 7;

    public static string Label(TalkTopic t) => t switch
    {
        TalkTopic.Praise => "Praise his play",
        TalkTopic.Criticise => "Criticise his play",
        TalkTopic.PromiseMinutes => "Promise more minutes",
        TalkTopic.DiscussRole => "Discuss his role",
        TalkTopic.AskWhatsWrong => "Ask how he's feeling",
        TalkTopic.PromiseTrade => "Promise to sell him",
        TalkTopic.RefuseTrade => "Refuse to sell him",
        TalkTopic.AskForPatience => "His time will come",
        _ => "Convince him to stay",
    };

    /// <param name="college">H76 (run 97): programs don't trade, so a college player who wants out can only be talked round.</param>
    public static IEnumerable<TalkTopic> Available(Player p, bool college = false) => p.TradeRequested
        ? college ? new[] { TalkTopic.ConvinceToStay, TalkTopic.AskWhatsWrong }
                  : new[] { TalkTopic.ConvinceToStay, TalkTopic.PromiseTrade, TalkTopic.RefuseTrade, TalkTopic.AskWhatsWrong }
        : college ? new[] { TalkTopic.AskWhatsWrong, TalkTopic.Praise, TalkTopic.Criticise, TalkTopic.DiscussRole, TalkTopic.PromiseMinutes, TalkTopic.AskForPatience }
                  : new[] { TalkTopic.AskWhatsWrong, TalkTopic.Praise, TalkTopic.Criticise, TalkTopic.DiscussRole, TalkTopic.PromiseMinutes };

    /// <summary>Why the coach can't talk to him right now, or null.</summary>
    public static string? Unavailable(Player p, DateOnly today) =>
        p.LastTalk is { } last && today.DayNumber - last.DayNumber < CooldownDays
            ? $"You spoke to him {Ago(today.DayNumber - last.DayNumber)}; give it a week."
            : null;

    /// <summary>Run 602 (H775): why this talk makes no sense today, or null: a man who is out for weeks can't be promised minutes.</summary>
    public static string? Unavailable(Player p, TalkTopic topic, DateOnly today) => Unavailable(p, today)
        ?? (topic == TalkTopic.PromiseMinutes && PeopleEngine.LongHurt(p, today) ? $"He can't play until {p.Injury!.BackOn(today)}." : null);

    private static string Ago(int days) => days <= 0 ? "today" : days == 1 ? "yesterday" : $"{days} days ago";

    /// <summary>
    /// K9 (run 165, college): asking a player to wait his turn. A freshman or sophomore who is professional or loyal (11+)
    /// takes it well; a junior only if he's loyal (13+); a senior in his last season hears it as a brush-off. No dice.
    /// Review (run 165): it only lands with a player short of his minutes, and only once in <see cref="PatienceDays"/>: said
    /// again, it rings hollow. A kept word gives its own lasting lift (<see cref="PatienceReason"/>), not the usual talk boost.
    /// </summary>
    public static TalkResult Patience(Player p, DateOnly today, double mpg = 0, double expected = 99)
    {
        var h = p.Hidden;
        string name = p.FirstName;
        if (mpg >= expected) return new($"{name} looks puzzled. \"Coach, I'm already playing.\"", 0, false);
        if (p.BoostReason == PatienceReason && p.BoostUntil is { } bu && bu > today)
            return new($"{name} sighs. \"You told me that already, coach.\"", -2, false);
        int year = (College.CollegeWorld.ClassYearOf(p, College.CollegeWorld.SchoolYear(today))
                    ?? College.CollegeWorld.ClassYearOf(p, College.CollegeWorld.SchoolYear(today) + 1))?.Year ?? 2;
        return year switch
        {
            4 => new($"{name} shakes his head. \"Coach, this is my last year. I don't have time to wait.\"", -6, false),
            3 => h.Loyalty >= 13
                ? new($"{name} nods. \"I'll keep working. Next year is mine.\"", 5, true)
                : new($"{name} isn't convinced. \"I've waited two years already.\"", -3, false),
            _ => h.Professionalism >= 11 || h.Loyalty >= 11
                ? new($"{name} takes it to heart. \"Okay, coach. I'll earn it in practice.\"", 8, true)
                : new($"{name} hears you, but he came here to play. \"How long?\"", -1, false),
        };
    }

    /// <summary>The lift a player keeps after "His time will come" lands, and how long before it can be said again.</summary>
    public const string PatienceReason = "Waiting his turn";
    public const int PatienceDays = 56;

    /// <summary>Run 601: what a talk that needs no dice and makes no promise brings (praise, criticism, his role, "his time will come"), before
    /// your man management. It changes nothing: <see cref="Hold"/> uses it, and so does the assistant when he says which talk suits a man.</summary>
    private static TalkResult Plain(Player p, Team team, TalkTopic topic, DateOnly today, PlayerSeasonStats? stats, bool college, string? lastSeason, bool early)
    {
        var h = p.Hidden;
        string name = p.FirstName;
        TalkResult r;
        switch (topic)
        {
            case TalkTopic.Praise:
            {
                bool playingWell = stats is { Games: >= 3 } && (stats.PlusMinus > 0 || stats.Ppg >= 12 || stats.Mpg >= PeopleEngine.ExpectedMinutes(p, team));
                int say = (p.Id + today.DayNumber / CooldownDays) % 3;
                // H506 (run 372): before he's played three games there's no bad form to admit to: last season answers, if it was a big one.
                if (stats is not { Games: >= 3 })
                    r = !early ? new($"{name} thanks you. \"I just want to get out there, coach.\"", 1, true)
                        : lastSeason == "the title" ? new(say switch
                        {
                            0 => $"{name} grins. \"Champions, coach. Let's do it again.\"",
                            1 => $"{name} nods. \"Last year was special. I want another one.\"",
                            _ => $"{name} laughs. \"I still watch that last game. Thanks, coach.\"",
                        }, 4, true)
                        : lastSeason != null ? new($"{name} is pleased you remember last season. \"I'm not done, coach.\"", 4, true)
                        : new(say switch
                        {
                            0 => $"{name} smiles. \"Season's only starting, coach. Judge me in a month.\"",
                            1 => $"{name} thanks you. \"Let me show you in the games first.\"",
                            _ => $"{name} appreciates it. \"I'm ready to go.\"",
                        }, 1, true);
                else r = playingWell
                    ? new($"{name} is pleased you noticed. \"Thanks, coach. I'll keep it going.\"", 6, true)
                    : new(say switch
                    {
                        0 => $"{name} shrugs it off. \"With respect, coach, I know I haven't been playing well.\"",
                        1 => $"{name} looks at the floor. \"We both know I can do better than that.\"",
                        _ => $"{name} raises an eyebrow. \"Did you watch the same games I did, coach?\"",
                    }, -1, false);
                break;
            }
            case TalkTopic.Criticise:
                r = h.Professionalism >= 13
                    ? new($"{name} takes it on board. \"You're right. I'll put the work in.\"", 3, true)
                    : h.Temperament <= 8
                        ? new($"{name} reacts angrily and storms out.", -10, false)
                        : new($"{name} doesn't like it, but nods. \"Fine.\"", -3, false);
                break;
            case TalkTopic.DiscussRole:
            {
                var role = team.Tactic.RoleOf(p);
                double stars = Roles.Stars(p, role);
                var best = Roles.Best(p);
                // H204 (run 203): in college, his own best role is "his game", whatever the absolute stars.
                int suits = college || Unicorns.RoleOf(p) == role ? Roles.Suitability(p, role, true) : 0;   // D99 (run 563): his gift is his game too
                r = stars >= 3.5 || suits > 0
                    ? new($"{name} is comfortable as a {Roles.Info(role).Name}. \"That's my game.\"", 4, true)
                    : college ? suits < 0
                        ? new($"{name} doesn't see himself as a {Roles.Info(role).Name}. \"I'm a {Roles.Info(best).Name}, coach.\"", -4, false)
                        : new($"{name} will do what's asked as a {Roles.Info(role).Name}, though he'd prefer {Roles.Info(best).Name}.", 1, true)
                    : stars < 2.5
                        ? new($"{name} doesn't see himself as a {Roles.Info(role).Name}. \"I'm a {Roles.Info(best).Name}, coach.\"", -4, false)
                        : new($"{name} will do what's asked as a {Roles.Info(role).Name}, though he'd prefer {Roles.Info(best).Name}.", 1, true);
                break;
            }
            default:
                r = Patience(p, today, stats is { Games: >= 3 } ? stats.Mpg : 0, PeopleEngine.ExpectedMinutes(p, team));
                break;
        }
        return r;
    }

    private static readonly TalkTopic[] PlainTopics = { TalkTopic.DiscussRole, TalkTopic.AskForPatience, TalkTopic.Praise, TalkTopic.Criticise };
    /// <summary>A talk worth suggesting lifts him at least this much.</summary>
    public const double WorthSaying = 3;

    /// <summary>Run 601: the talk a college player takes best today, among those that make no promise; asking how he feels when none of them would
    /// lift him by <see cref="WorthSaying"/>. Nothing is said yet: no mood, no random number and no promise moves.</summary>
    public static (TalkTopic Topic, double Lift) Suits(Player p, Team team, DateOnly today, PlayerSeasonStats? stats, string? lastSeason, bool early)
    {
        // H775 (run 602): a man who is out for weeks hears nothing about his play or about waiting his turn.
        var best = PlainTopics.Where(t => t == TalkTopic.DiscussRole || !PeopleEngine.LongHurt(p, today)).Select(t => (Topic: t, Lift: Plain(p, team, t, today, stats, true, lastSeason, early).MoraleChange)).MaxBy(x => x.Lift);
        return best.Lift >= WorthSaying ? best : (TalkTopic.AskWhatsWrong, 1);
    }

    public static TalkResult Hold(Player p, Team team, TalkTopic topic, DateOnly today, double winPct, PlayerSeasonStats? stats,
                                  Finance finance, List<Promise> promises, Rng rng, Jobs.Coach? coach = null, bool college = false, string? lastSeason = null, bool early = true)
    {
        var h = p.Hidden;
        string name = p.FirstName;
        TalkResult r;
        switch (topic)
        {
            case TalkTopic.Praise or TalkTopic.Criticise or TalkTopic.DiscussRole:
                r = Plain(p, team, topic, today, stats, college, lastSeason, early);
                break;
            case TalkTopic.PromiseMinutes:
            {
                if (p.DistrustUntil is { } d && d > today) { r = new($"{name} laughs. \"You said that last time.\"", -3, false); break; }
                if (promises.Any(x => x.PlayerId == p.Id && x.Kind != Promise.Move)) { r = new($"{name}: \"You already promised me. Let's see it.\"", 0, false); break; }
                double now = stats?.Mpg ?? 0;
                double target = Math.Min(34, Math.Max(PeopleEngine.ExpectedMinutes(p, team), now + 5));
                promises.Add(new Promise { PlayerId = p.Id, TeamId = team.Id, TargetMpg = target, GamesAtStart = stats?.Games ?? 0, MinutesAtStart = stats?.Minutes ?? 0, Made = today });
                r = new($"{name} brightens up. \"I'll hold you to that.\" You've promised him about {target:0} minutes a game over his next 10 games. Set his minutes on the Rotation page.", 10, true);
                break;
            }
            case TalkTopic.AskWhatsWrong:
            {
                var worst = PeopleEngine.Factors(p, team, winPct, stats, finance, today, college: college).Where(x => x.effect < 0).OrderBy(x => x.effect).Take(2).ToList();
                // Run 276: an unhappy player with no single reason no longer says "All good, coach".
                r = worst.Count == 0
                    ? p.Morale < 50
                        ? new($"{name} says he's {PeopleEngine.Mood(p.Morale).ToLower()}, but can't put a finger on why. \"Just a rough patch, coach.\"", 1, true)
                        : new($"{name} says he's {PeopleEngine.Mood(p.Morale).ToLower()}. \"All good, coach.\"", 1, true)
                    : new($"{name} opens up: {string.Join("; ", worst.Select(x => x.reason.ToLower()))}.", 1, true);
                break;
            }
            case TalkTopic.PromiseTrade:
                if (p.DistrustUntil is { } dt && dt > today) { r = new($"{name}: \"I'll believe it when I see it.\"", -2, false); break; }
                promises.RemoveAll(x => x.PlayerId == p.Id);
                promises.Add(new Promise { PlayerId = p.Id, TeamId = team.Id, Made = today, Kind = "trade" });
                r = new($"{name} thanks you. He expects to be moved within 30 days.", 10, true);
                break;
            case TalkTopic.RefuseTrade:
                if (h.Ego >= 15) team.Chemistry = Math.Max(0, team.Chemistry - 5);
                r = new($"{name} is not happy. \"Then I'll make you regret it.\"" + (h.Ego >= 15 ? " The locker room has noticed his mood." : ""), -10, false);
                break;
            case TalkTopic.AskForPatience:
                r = Plain(p, team, topic, today, stats, college, lastSeason, early);
                if (r.Positive) PeopleEngine.Boost(p, r.MoraleChange * 0.6, today.AddDays(PatienceDays), PatienceReason, today);
                break;
            default: // ConvinceToStay
            {
                double chance = 0.2 + h.Loyalty / 40.0 + (winPct - 0.5) * 0.8 - (h.Ambition - 10) / 50.0;
                if (rng.Chance(Math.Clamp(chance, 0.05, 0.85)))
                {
                    p.TradeRequested = false; p.UnhappyWeeks = 0; p.ComplaintStage = 0; p.ComplaintDate = null;
                    r = new($"After a long talk, {name} agrees to stay and withdraws his request to leave.", 12, true);
                }
                else r = new($"{name} listens, but his mind is made up. He still wants out.", -5, false);
                break;
            }
        }
        // Man management: good talkers get more out of a good conversation and lose less in a bad one.
        if (coach != null) r = r with { MoraleChange = Math.Round(r.MoraleChange * coach.TalkMultiplier(r.MoraleChange >= 0), 1) };
        p.Morale = Math.Clamp(p.Morale + r.MoraleChange, 0, 100);
        // A conversation that lands lasts a few weeks rather than fading within days (critic review #3).
        if (r.Positive && r.MoraleChange >= 3 && topic != TalkTopic.AskForPatience) PeopleEngine.Boost(p, Math.Min(10, r.MoraleChange * 0.8), today.AddDays(28), "Encouraged by your talk", today);
        p.LastTalk = today;
        return r;
    }
}
