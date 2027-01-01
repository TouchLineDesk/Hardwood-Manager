using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>Players as people (decision #64): promises, moods, complaints and talks. (Moved out of GameSession.cs; no logic changes.)</summary>
public sealed partial class GameSession
{
    // ------------------------------------------------------------------------------------------
    // Players as people (decision #64)

    /// <summary>Promises the coach has made his players (more minutes, or a trade).</summary>
    public List<People.Promise> Promises { get; } = new();
    /// <summary>Weekly snapshot of your team's chemistry and average morale (for the trend charts).</summary>
    public List<People.MoodSnapshot> MoodHistory { get; } = new();

    /// <summary>H683 (run 520): a new career's first day: every club the weekly update moves (the NBA, and your own club
    /// wherever it is) starts with last season's continuity and each man's own mood (<see cref="People.PeopleEngine.SeedDayOne"/>).</summary>
    internal void SeedDayOneMoods()
    {
        foreach (var t in League.Teams) People.PeopleEngine.SeedDayOne(t, League.Finance, Today, League.Season);
        if (!InNabl)
            People.PeopleEngine.SeedDayOne(HumanTeam, League.Finance, Today, League.Season, HumanLeague?.Profile.SalaryScale ?? 1, InCollege);
    }

    private void WeeklyPeople()
    {
        List<People.PeopleEvent> events;
        if (InNabl)
            events = People.PeopleEngine.Weekly(League, Today, t => Standings[t].Games > 0 ? Standings[t].WinPct : 0.5, Stats, ControlledTeamId, Promises);
        else
        {
            // The NABL lives on; your club abroad gets the same weekly update, with wages judged by its league's market.
            People.PeopleEngine.Weekly(League, Today, t => Standings[t].Games > 0 ? Standings[t].WinPct : 0.5, Stats, null);
            var rec = MyRecord;
            events = People.PeopleEngine.Weekly(new[] { HumanTeam }, League.Finance, HumanLeague?.Profile.SalaryScale ?? 1, FindTeam, Today,
                _ => rec.Games > 0 ? rec.WinPct : 0.5, MyStats, ControlledTeamId, Promises, allowRequests: !InCollege, college: InCollege);
        }
        MoodHistory.Add(new People.MoodSnapshot(Today, Math.Round(HumanTeam.Chemistry, 1), Math.Round(HumanTeam.Roster.Select(p => p.Morale).DefaultIfEmpty(60).Average(), 1)));
        if (MoodHistory.Count > 120) MoodHistory.RemoveAt(0);
        foreach (var e in events)
        {
            string title = e.Kind switch
            {
                People.PeopleEventKind.TradeRequest => $"{e.Player.Name} asks to leave",
                People.PeopleEventKind.WantsTalk => $"{e.Player.Name} wants a word",
                People.PeopleEventKind.PromiseKept => $"Promise kept: {e.Player.Name}",
                People.PeopleEventKind.PromiseBroken => $"Promise broken: {e.Player.Name}",
                People.PeopleEventKind.Settled => $"{e.Player.Name} settles",
                People.PeopleEventKind.DressingRoom => "The dressing room",
                People.PeopleEventKind.Escalated => $"{e.Player.Name} takes it to the dressing room",
                People.PeopleEventKind.Soured => $"{e.Player.Name} has soured on you",
                _ => e.Player.Name,
            };
            string body = InCollege ? CollegeWording(e) : e.Text;
            // H1037 (run B7): in May there is no season left to see out.
            if (!InCollege && MyGamesDone) body = body.Replace(People.PeopleEngine.SeesItOut, "", StringComparison.Ordinal);
            // K37's leftover (run 220): once the college season is over (the title decided), nobody plays again until the
            // fall, so a minutes complaint isn't posted (a graduating senior "still wants a word" a month after the last
            // game). Text only: the mood itself moves as before.
            if (InCollege && e.Kind == People.PeopleEventKind.WantsTalk && World.College?.Season.ChampionId != null) continue;
            // H1096 (bug run B16): nor the next steps of a complaint (the dressing room, making his peace, souring), once your own games are over.
            if (InCollege && MyGamesDone && e.Kind is People.PeopleEventKind.WantsTalk or People.PeopleEventKind.Escalated or People.PeopleEventKind.Settled or People.PeopleEventKind.Soured) continue;
            if (TooLateToTell(e)) continue;
            // H836 (run 550): nor the monthly word from a dressing room with no game left to play.
            if (InCollege && e.Kind == People.PeopleEventKind.DressingRoom && MyGamesDone) continue;
            if (InCollege && e.Kind == People.PeopleEventKind.WantsTalk) (title, body) = OneComplaintThread(e.Player, title, body);
            Post(title, body, "Squad");
        }
        WeeklyMedia();
    }

    /// <summary>H1009 (bug run B1): for a pro, a word about his minutes with no game left to play, or the news that he settles when his complaint
    /// was never told. The mood itself moves as before.</summary>
    internal bool TooLateToTell(People.PeopleEvent e)
    {
        if (InCollege || !MyGamesDone) return false;
        if (e.Kind == People.PeopleEventKind.WantsTalk) return e.Text.Contains("Wants more minutes", StringComparison.Ordinal) || e.Text.Contains(People.PeopleEngine.MissesPlaying, StringComparison.Ordinal);
        return e.Kind == People.PeopleEventKind.Settled && e.Text.Contains("accepted his situation", StringComparison.Ordinal) && !Inbox.Any(m => m.Category == "Squad" && Today.DayNumber - m.Date.DayNumber < 300
            && (m.Title == $"{e.Player.Name} wants a word" || m.Title == $"{e.Player.Name} asks to leave"));
    }

    /// <summary>
    /// K37 (run 208): in college, one unhappy player's complaint is one inbox thread a season. A repeat replaces the earlier
    /// message (moved to the top) and says how long it has gone on and when he first raised it, instead of piling up
    /// "wants a word" thirteen times. Text only: nothing about the mood itself changes.
    /// </summary>
    public (string title, string body) OneComplaintThread(Player p, string title, string body)
    {
        var seasonStart = new DateOnly(Today.Month >= 8 ? Today.Year : Today.Year - 1, 8, 1);
        string first = $"{p.Name} wants a word", again = $"{p.Name} still wants a word";
        // Review (run 208): only the same unhappy spell is merged; after he has settled, a new complaint starts a new thread.
        var spellStart = Today.AddDays(-7 * (p.UnhappyWeeks + 1));
        var old = Inbox.FirstOrDefault(m => m.Category == "Squad" && m.Date >= seasonStart && m.Date >= spellStart && (m.Title == first || m.Title == again));
        if (old == null) return (title, body);
        var raised = System.Text.RegularExpressions.Regex.Match(old.Body, @"first raised on (\w+ \d+)") is { Success: true } mm
            ? mm.Groups[1].Value : old.Date.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture);
        Inbox.Remove(old);
        int weeks = Math.Max(1, p.UnhappyWeeks);
        return (again, $"{body} He has been unhappy for {weeks} week{(weeks == 1 ? "" : "s")} (first raised on {raised}). "
            + "Talk to him below (or on the Squad page)" + (body.Contains(People.PeopleEngine.MissesPlaying, StringComparison.Ordinal) ? ", or ask a team leader to have a word." : ", ask a team leader to have a word, or change what he's unhappy about (minutes, role)."));
    }

    /// <summary>
    /// H76 (run 97), then Danny's Nov 22 rule (no college transfers): a college player never asks out, so the only
    /// college-specific wording left is for an old save's settle message.
    /// </summary>
    public static string CollegeWording(People.PeopleEvent e) => e.Kind switch
    {
        People.PeopleEventKind.Settled when (e.Text.Contains("trade request") || e.Text.Contains("request to leave")) =>
            $"{e.Player.Name} has settled down and will see out the season.",
        _ => e.Text,
    };

    /// <summary>Danny, Nov 22: no college transfers. Clears any want-out flag a college player carries (old saves, or a move from the pros).</summary>
    public int ClearCollegeRequests()
    {
        if (World.College == null) return 0;
        int n = 0;
        foreach (var t in World.College.Programs)
            foreach (var p in t.Roster.Where(p => p.TradeRequested)) { p.TradeRequested = false; p.UnhappyWeeks = 0; n++; }
        Promises.RemoveAll(pr => pr.Kind == "trade" && World.College.Programs.Any(t => t.Id == pr.TeamId));
        return n;
    }

    /// <summary>H506 (run 372): what a player did last season, for praise before he's played this one ("the title", "an award", or null).
    /// Only with a season behind you at this club.</summary>
    private string? LastSeasonOf(Player p)
    {
        if (!Employed || !InNabl || League.History.LastOrDefault() is not { } h || h.Season < League.Season - 1 || Job.HiredSeason > h.Season) return null;
        // Review: a veteran's real old clubs (RealHonours) aren't last season, so for him only a running deal counts.
        bool here = p.Contract is { } deal && deal.StartSeason <= h.Season || League.Careers.TryGetValue(p.Id, out var c) && !c.RealHonours && c.GamesByTeam.ContainsKey(HumanTeam.Id);
        if (h.ChampionTeamId == HumanTeam.Id && here) return "the title";
        return h.FinalsMvpPlayerId == p.Id || h.Awards is { } a && (a.Mvp == p.Id || a.Dpoy == p.Id || a.Roy == p.Id || a.SixthMan == p.Id || a.AllLeague.Any(t => t.Contains(p.Id))) ? "an award" : null;
    }

    /// <summary>Run 601: the talk he'd take best today (see <see cref="People.Talks.Suits"/>), by the same facts as <see cref="Talk"/>. It says nothing to him.</summary>
    public (People.TalkTopic Topic, double Lift) SuggestedTalk(Player p) =>
        People.Talks.Suits(p, HumanTeam, Today, MyStats.GetValueOrDefault(p.Id), LastSeasonOf(p), early: MyRecord.Games < 5 || Phase == SessionPhase.Offseason);

    /// <summary>Hold a one-on-one conversation with one of your players. Returns his reply (or why you can't talk now).</summary>
    public People.TalkResult Talk(Player p, People.TalkTopic topic)
    {
        if (!Employed || p.TeamId != HumanTeam.Id) return new("He isn't one of your players.", 0, false);
        if (People.Talks.Unavailable(p, topic, Today) is { } why) return new(why, 0, false);
        MyStats.TryGetValue(p.Id, out var st);
        double wp = MyRecord.Games > 0 ? MyRecord.WinPct : 0.5;
        var r = People.Talks.Hold(p, HumanTeam, topic, Today, wp, st, League.Finance, Promises, _rng, Coach, InCollege, LastSeasonOf(p), early: MyRecord.Games < 5 || Phase == SessionPhase.Offseason);
        Coach.SeasonTalks++;
        SaveNow();
        return r;
    }
}
