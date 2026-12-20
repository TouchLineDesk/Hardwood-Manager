using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>One club's game night: the date, and whether it was a top-league regular-season game (the only kind that may
/// sit on a back-to-back).</summary>
public readonly record struct ClubNight(int ClubId, DateOnly Date, bool TopLeagueRegular, string What);

/// <summary>A night that breaks Danny's limit.</summary>
public sealed record CalendarBreach(int ClubId, string Club, string Rule, DateOnly From, DateOnly To, string What)
{
    public override string ToString() => $"{Club}: {Rule} {From:MMM d yyyy}..{To:MMM d} ({What})";
}

/// <summary>
/// S4 (run 470, Danny's USA depth plan, `danny-usa-depth-dec17`): Danny's limit on every pro club's calendar, anywhere in the
/// world: at most three games in any five days; back-to-backs only in the top league's regular season (the NBA Cup's group
/// nights are regular-season games); never three days running. Two games on one day is always a breach. College programs
/// aren't checked (their conference tournaments and March are played on consecutive days, as the real ones are).
/// </summary>
public static class CalendarCheck
{
    /// <summary>The most games a club may play in any five days.</summary>
    public const int MostInFive = 3;

    /// <summary>Every pro club's game nights this season: the top league's schedule, its cup knockouts and postseason, and every
    /// competition in the world (domestic leagues and their playoffs, the promotion playoff, continental cups).
    /// <paramref name="playedOnly"/> leaves out games not yet played.</summary>
    public static List<ClubNight> Nights(GameSession s, bool playedOnly = false)
    {
        var nights = new List<ClubNight>();
        foreach (var g in s.Schedule)
        {
            if (playedOnly && g.Date > s.Today) continue;
            nights.Add(new(g.Home.Id, g.Date, true, "regular season"));
            nights.Add(new(g.Away.Id, g.Date, true, "regular season"));
        }
        if (s.Cup is { } cup)
            foreach (var t in cup.Ties.Where(t => !playedOnly || t.Played))
            {
                nights.Add(new(t.HomeId, t.Date, false, "cup " + t.Round));
                nights.Add(new(t.AwayId, t.Date, false, "cup " + t.Round));
            }
        if (s.NationalCupNow is { } nc)   // L11 (run 496)
            foreach (var t in nc.Ties.Where(t => !playedOnly || t.Played))
            {
                nights.Add(new(t.HomeId, t.Date, false, "National Cup " + NationalCup.Rounds[t.Round]));
                nights.Add(new(t.AwayId, t.Date, false, "National Cup " + NationalCup.Rounds[t.Round]));
            }
        if (s.Postseason is { } ps)
            foreach (var x in ps.Series)
            foreach (var g in x.Games)
            {
                if (g.Date is not { } d) continue;
                nights.Add(new(g.Home.Team.Id, d, false, x.Round));
                nights.Add(new(g.Away.Team.Id, d, false, x.Round));
            }
        foreach (var c in s.World.Playing)
            foreach (var f in c.Season.Fixtures)
            {
                if (playedOnly && !f.Played) continue;
                string what = $"{c.Profile.Short} {f.Stage}";
                nights.Add(new(f.HomeId, f.Date, false, what));
                nights.Add(new(f.AwayId, f.Date, false, what));
            }
        return nights;
    }

    /// <summary>The breaches of Danny's limit in <paramref name="nights"/>.</summary>
    public static List<CalendarBreach> Breaches(IEnumerable<ClubNight> nights, Func<int, string> name)
    {
        var breaches = new List<CalendarBreach>();
        foreach (var club in nights.GroupBy(n => n.ClubId))
        {
            var l = club.OrderBy(n => n.Date).ToList();
            for (int i = 1; i < l.Count; i++)
            {
                int gap = l[i].Date.DayNumber - l[i - 1].Date.DayNumber;
                if (gap == 0) breaches.Add(new(club.Key, name(club.Key), "two games in a day", l[i - 1].Date, l[i].Date, $"{l[i - 1].What} + {l[i].What}"));
                else if (gap == 1 && !(l[i].TopLeagueRegular && l[i - 1].TopLeagueRegular))
                    breaches.Add(new(club.Key, name(club.Key), "back-to-back", l[i - 1].Date, l[i].Date, $"{l[i - 1].What} + {l[i].What}"));
                if (i >= 2 && l[i].Date.DayNumber - l[i - 2].Date.DayNumber == 2 && gap == 1)
                    breaches.Add(new(club.Key, name(club.Key), "three days running", l[i - 2].Date, l[i].Date, l[i].What));
                if (i >= MostInFive && l[i].Date.DayNumber - l[i - MostInFive].Date.DayNumber < 5)
                    breaches.Add(new(club.Key, name(club.Key), "four games in five days", l[i - MostInFive].Date, l[i].Date, $"{l[i - MostInFive].What} .. {l[i].What}"));
            }
        }
        return breaches;
    }

    /// <summary>This season's breaches for every pro club in <paramref name="s"/>'s world.</summary>
    public static List<CalendarBreach> Breaches(GameSession s, bool playedOnly = false) =>
        Breaches(Nights(s, playedOnly), id => s.FindTeam(id)?.FullName ?? $"club {id}");
}
