using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// Fan culture (run 455, <c>danny-choices-dec16</c>): your pro club's fans this season, worked out from your results every time
/// it is asked (no save change, no random draw), and told without new messages (the news budget, <c>danny-safeguards-dec14</c>):
/// the stands ride the weekly results message as an "In the stands" section, as the milestones do. Each club's fan favourite is
/// read from its roster. College keeps its own crowds (tradition, students and the band).
/// </summary>
public sealed partial class GameSession
{
    /// <summary>Whether a club is in its first season at a level it went up to last summer (a club that went down gets a
    /// parachute; one that went up has none: <see cref="Budgets.Rescale"/>).</summary>
    public static bool FirstSeasonUp(Team t) => t.Money is { SeasonsAtLevel: 0, ParachuteYears: 0 };

    /// <summary>Whether your club's fans are followed this season: a pro club, in work.
    /// Review (PR #536): not in the summer (the finished season's mood would sit on Home and the Board all summer).</summary>
    public bool FansFollowed => Employed && !InCollege && HumanTeam.Division != "FIBA" && Phase != SessionPhase.Offseason;

    /// <summary>A league home night of your club: at home, not neutral, the league's regular season (not a cup knockout, the
    /// playoffs or a continental night, which keep their own full houses).</summary>
    private bool IsFanNight(MyGame g) => g.Home && !g.Neutral && g.Group == ScheduleFilter.Regular && g.Competition == (InNabl ? League.Name : HumanLeagueName);

    /// <summary>Tonight's league home game of your club, not yet played (null when tonight isn't one).</summary>
    private MyGame? FanNightTonight() => MyGames().FirstOrDefault(g => g.Date == Today && !g.Played && IsFanNight(g));

    /// <summary>Your club's results this season, oldest first (every competition: a cup loss stings too).</summary>
    private List<MyGame> FanGames() => MyGames().Where(g => g.Played).OrderBy(g => g.Date).ToList();

    /// <summary>Your league season's home nights so far, each with the mood at the tip, the house and the sell-out run.</summary>
    public List<FanNight> FanNights()
    {
        var nights = new List<FanNight>();
        if (!FansFollowed) return nights;
        var me = HumanTeam;
        bool up = FirstSeasonUp(me);
        var results = new List<bool>();
        int streak = 0;
        foreach (var g in FanGames())
        {
            if (IsFanNight(g))
            {
                double mood = FanCulture.Mood(me.Money.FanBase, results, up);
                double fill = FanCulture.Fill(me.Money.FanBase, mood);
                bool sold = FanCulture.SoldOut(fill);
                streak = sold ? streak + 1 : 0;
                nights.Add(new FanNight(g.Date, g.Opponent, mood, fill, FanCulture.Crowd(me.ArenaCapacity, fill, me.Id, g.Date, g.Opponent.Id), sold, g.Won, streak));
            }
            results.Add(g.Won);
        }
        return nights;
    }

    /// <summary>Your fans' mood now (after every game played), or null outside a pro job.</summary>
    public double? MyFanMood()
    {
        if (!FansFollowed) return null;
        return FanCulture.WithLocals(FanCulture.Mood(HumanTeam.Money.FanBase, FanGames().Select(g => g.Won).ToList(), FirstSeasonUp(HumanTeam)), MyLocals().Count);
    }

    /// <summary>Your home sell-outs in a row (the last home night's run; 0 before a home game).</summary>
    public int MySellOutStreak() => FanNights().LastOrDefault()?.Streak ?? 0;

    /// <summary>The share of the seats tonight's home crowd fills at your club's league home game (the arena's crowd), or null
    /// when it isn't one (the arena then draws its usual house).</summary>
    public double? FanFillTonight(Team home)
    {
        if (!FansFollowed || home != HumanTeam || FanNightTonight() == null || MyFanMood() is not { } mood) return null;
        return FanCulture.Fill(home.Money.FanBase, mood);
    }

    /// <summary>A club's fan favourite: the roster's most loved (ability, seasons on his deal, a local), or null for an empty
    /// roster, a national side or a college program.</summary>
    public Player? FanFavourite(Team t) => FansOrder(t).FirstOrDefault();

    /// <summary>A club's men from the most loved to the least (<see cref="FanCulture.Favour"/>); empty for a national side or a college program.</summary>
    public IReadOnlyList<Player> FansOrder(Team t)
    {
        if (t.Roster.Count == 0 || t.Division == "FIBA" || IsCollegeProgram(t)) return Array.Empty<Player>();
        var place = PlaceOf(t);
        int season = League.Season;
        return t.Roster
            .Select(p => (p, s: FanCulture.Favour(p.CurrentAbility, p.Contract is { } c ? season - c.StartSeason : 0, IsHome(RootsOf(p), place))))
            .OrderByDescending(x => x.s).ThenBy(x => x.p.Id).Select(x => x.p).ToList();
    }

    /// <summary>The home crowd at the tip of your club's league home game: the house and why (a line, or none).</summary>
    public List<string> FanTip(Team home, Team away)
    {
        var lines = new List<string>();
        if (!FansFollowed || home != HumanTeam || FanNightTonight() == null || MyFanMood() is not { } mood) return lines;
        double fill = FanCulture.Fill(home.Money.FanBase, mood);
        int crowd = FanCulture.Crowd(home.ArenaCapacity, fill, home.Id, Today, away.Id);
        int streak = MySellOutStreak();
        string where = Hardwood.Core.World.RealClubs.ArenaOf(home) ?? "the arena";
        if (FanCulture.SoldOut(fill))
            lines.Add(streak > 0 ? $"A sell-out at {where}: {crowd:N0}, the {Ordinal(streak + 1)} full house in a row." : $"A sell-out at {where}: {crowd:N0}.");
        else if (mood < FanCulture.TurnLine)
            lines.Add($"Empty seats at {where}: {crowd:N0} of {home.ArenaCapacity:N0}, and the fans are turning on {Coach.Name}.");
        else if (FirstSeasonUp(home) && FanNights().Count < 3)
            lines.Add($"{crowd:N0} at {where}: the city has fallen for {home.TheFullName} in their first season up.");
        var fav = FanFavourite(home);
        if (fav != null)
            lines.Add(IsLocal(fav) ? $"The crowd's favourite: {fav.Name}, who grew up in {RootsOf(fav).Home}." : $"The crowd's favourite: {fav.Name}.");
        // Run 491 (L8): a local in the side draws his own following (the favourite's line already names him when he is it).
        if (MyLocals().FirstOrDefault(p => p != fav) is { } local)
            lines.Add($"{local.Name} grew up in {RootsOf(local).Home}: plenty here tonight came to see one of their own.");
        return lines;
    }

    /// <summary>The results message's "In the stands" section: your fans' nights since the last results message.</summary>
    /// <param name="span">The days the message covers (7, or 14 for "Last two weeks").</param>
    private string FanSection(int span)
    {
        if (!FansFollowed) return "";
        var nights = FanNights();
        if (nights.Count == 0) return "";
        // Review (PR #536): the nights since the last results message, never before the days this message covers (a cleaned
        // inbox mustn't re-tell the season), nor before you were hired (a predecessor's nights aren't yours to be told).
        var last = Inbox.Where(m => IsResultsTitle(m.Title) && m.Date < Today).Select(m => (DateOnly?)m.Date).Max();
        var since = Today.AddDays(-span);
        if (last is { } d && d > since) since = d;
        if (Job.HiredOn > since) since = Job.HiredOn;
        var lines = new List<string>();
        var me = HumanTeam;
        string where = Hardwood.Core.World.RealClubs.ArenaOf(me) ?? "the arena";
        int? turned = null;   // the night they turned, until they are back
        for (int i = 0; i < nights.Count; i++)
        {
            var n = nights[i];
            bool fresh = n.Date > since && n.Date <= Today;
            if (i == 0 && FirstSeasonUp(me) && fresh)
                lines.Add($"The city has fallen for {me.TheFullName}: {n.Crowd:N0} for the first home game up, against {n.Opponent.TheFullName}.");
            if (n.SoldOut && FanCulture.StreakMarks.Contains(n.Streak) && fresh)
                lines.Add($"A {Ordinal(n.Streak)} sell-out in a row at {where} ({n.Crowd:N0} against {n.Opponent.TheFullName}).");
            if (turned == null && n.Mood < FanCulture.TurnLine)
            {
                turned = i;
                if (fresh)
                    lines.Add($"The fans have turned: {n.Crowd:N0} of {me.ArenaCapacity:N0} against {n.Opponent.TheFullName}, and chants for a new coach. A run of wins brings them back.");
            }
            else if (turned != null && n.Mood >= 50)
            {
                // Review: back above 50 they are back, and a later slide below the line is a new turn.
                turned = null;
                if (fresh) lines.Add($"The fans are back: {n.Crowd:N0} against {n.Opponent.TheFullName}, and the boos have turned to cheers.");
            }
        }
        return lines.Count == 0 ? "" : "In the stands:\n" + string.Join("\n", lines.Select(l => $"• {l}"));
    }

}
