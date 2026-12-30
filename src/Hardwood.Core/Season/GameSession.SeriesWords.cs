using System.Globalization;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>K114 (bug run B1): a series is told by what decided it: who was out, their best man and the margin. San Antonio were swept with six men out,
/// and the letter named one of them, the press asked about "5 losses in a row", and the result was four scores. Words only: nothing here is drawn or kept.</summary>
public sealed partial class GameSession
{
    /// <summary>A man of the rotation plays at least this many minutes a game.</summary>
    public const double RotationMinutes = 15;

    private bool InRotation(Player p) => MyStats.TryGetValue(p.Id, out var s) && s.Games > 0 && s.Mpg >= RotationMinutes;

    private sealed record SeriesNight(DateOnly Date, int Us, int Them, TeamBox? Box, TeamBox? Theirs);

    /// <summary>Your last series, in the NBA or in your own league, with its games; null without one.</summary>
    private (Team Opp, bool Won, bool Complete, int Ours, int Theirs, int Need, List<SeriesNight> Games)? MySeriesStory()
    {
        if (!Employed || InCollege) return null;
        // An NBA club's promotion playoff is played in the tier below's calendar, after its own season.
        if (InNabl && World.Competitions.FirstOrDefault(k => k.Key == UsaPyramid.Tier2) is { } below && UsaPyramid.PromotionSeriesOf(World, HumanTeam.Id) is { } fight) return Story(below, fight);
        if (InNabl)
        {
            if (HumanSeries is not { } s) return null;
            bool high = s.Higher == HumanTeam;
            return (high ? s.Lower : s.Higher, s.Winner == HumanTeam, s.Complete, high ? s.HigherWins : s.LowerWins, high ? s.LowerWins : s.HigherWins, s.WinsNeeded, Nights(s));
        }
        if (HumanLeague is not { } c || c.Season.Series.LastOrDefault(x => x.HighId == HumanTeam.Id || x.LowId == HumanTeam.Id) is not { } x) return null;
        return Story(c, x);
    }

    private (Team Opp, bool Won, bool Complete, int Ours, int Theirs, int Need, List<SeriesNight> Games)? Story(WorldCompetition c, SeriesState x)
    {
        bool top = x.HighId == HumanTeam.Id;
        return World.FixtureTeam(top ? x.LowId : x.HighId) is not { } opp ? null
            : (opp, x.WinnerId == HumanTeam.Id, x.Complete, top ? x.HighWins : x.LowWins, top ? x.LowWins : x.HighWins, x.WinsNeeded, Nights(c, x));
    }

    private List<SeriesNight> Nights(Series s) => s.Games.Where(g => g.Date != null).Select(g =>
    {
        var (us, them) = g.Home.Team == HumanTeam ? (g.Home, g.Away) : (g.Away, g.Home);
        return new SeriesNight(g.Date!.Value, us.Points, them.Points, us, them);
    }).ToList();

    private List<SeriesNight> Nights(WorldCompetition c, SeriesState x) => c.Season.Fixtures.Where(f => f.SeriesId == x.Id && f.Played).OrderBy(f => f.Date).ThenBy(f => f.Index).Select(f =>
    {
        bool home = f.HomeId == HumanTeam.Id;
        var box = AbroadResults.GetValueOrDefault(Key(c, f));
        return new SeriesNight(f.Date, (home ? f.HomePts : f.AwayPts)!.Value, (home ? f.AwayPts : f.HomePts)!.Value,
            box == null ? null : box.Home.Team == HumanTeam ? box.Home : box.Away, box == null ? null : box.Home.Team == HumanTeam ? box.Away : box.Home);
    }).ToList();

    /// <summary>The rotation men hurt for any of these nights, and how many of them each missed (most first, then the better man).</summary>
    private List<(Player Man, int Missed)> MissedNights(List<SeriesNight> games) => HumanTeam.Roster.Where(InRotation)
        .Select(p => (Man: p, Missed: games.Count(g => (p.Injury is { } now ? p.InjuryHistory.Append(now) : p.InjuryHistory).Any(i => i.Occurred < g.Date && g.Date < i.ReturnDate) && g.Box?.Lines.Any(l => l.Player.Id == p.Id && l.Seconds > 0) != true)))
        .Where(x => x.Missed > 0).OrderByDescending(x => x.Missed).ThenByDescending(x => x.Man.CurrentAbility).ThenBy(x => x.Man.Id).ToList();

    /// <summary>"Victor Wembanyama and Devin Vassell (all 4 games); Stephon Castle (2 of 4 games)".</summary>
    private string MissedWords(List<SeriesNight> games) => string.Join("; ", MissedNights(games).GroupBy(x => x.Missed)
        .Select(g => NameList(g.Select(x => x.Man.Name).ToList()) + (games.Count == 1 ? "" : g.Key == games.Count ? $" ({(games.Count == 2 ? "both games" : $"all {games.Count} games")})" : $" ({g.Key} of {games.Count} games)")));

    /// <summary>"They were 11.5 points a game better. Nikola Jokić averaged 31 for them. You were without Victor Wembanyama (all 4 games)."</summary>
    private string SeriesDecided(List<SeriesNight> games)
    {
        var words = new List<string>();
        if (games.Count > 1)
        {
            double by = games.Average(g => g.Us - g.Them);
            string points = Math.Abs(by).ToString("0.#", CultureInfo.InvariantCulture);
            if (Math.Abs(by) >= 1) words.Add($"{(by > 0 ? "You" : "They")} were {points} point{(points == "1" ? "" : "s")} a game better.");
            var best = games.Where(g => g.Theirs != null).SelectMany(g => g.Theirs!.Lines).Where(l => l.Seconds > 0).GroupBy(l => l.Player.Id)
                .OrderByDescending(g => g.Sum(l => l.Points)).ThenBy(g => g.Key).FirstOrDefault();
            if (best != null) words.Add($"{best.First().Player.Name} averaged {best.Average(l => l.Points).ToString("0", CultureInfo.InvariantCulture)} for them.");
        }
        if (MissedWords(games) is { Length: > 0 } out1) words.Add($"You were without {out1}.");
        return string.Join(" ", words);
    }

    /// <summary>The press on a losing run while you are behind in a series: the series, not the streak. Null otherwise.</summary>
    internal (string Title, string Question)? SeriesPress()
    {
        if (MyGamesDone || MySeriesStory() is not { Complete: false } s || s.Theirs <= s.Ours) return null;
        string score = $"{s.Ours}-{s.Theirs}";
        var hurt = HumanTeam.Roster.Where(p => p.IsHurt(Today.AddDays(1)) && InRotation(p)).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).FirstOrDefault();
        return ($"down {score} to {s.Opp.Abbreviation}", $"\"Down {score} to {s.Opp.TheFullName}{(s.Theirs == s.Need - 1 ? ", and the next loss ends it" : "")}. {(hurt != null ? $"Can you come back without {hurt.Name}?" : "How do you turn this around?")}\"");
    }

    /// <summary>The review's line on a series lost with men of the rotation out; "" otherwise. It explains, it doesn't change the verdict.</summary>
    private string HurtInDefeatLine() => MySeriesStory() is { Complete: true, Won: false } s && MissedWords(s.Games) is { Length: > 0 } men
        ? $"\nInjuries: you lost the last {(s.Need == 1 ? "game" : "series")}, to {s.Opp.TheFullName}, without {men}." : "";
}
