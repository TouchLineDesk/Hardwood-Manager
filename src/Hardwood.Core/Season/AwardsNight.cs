namespace Hardwood.Core.Season;

/// <summary>
/// The season's awards presented as an event night (Danny's `danny-choices-dec16`, run 454), pro and college. The awards
/// are voted as before (<see cref="AwardsEngine"/>, <see cref="College.CollegeAwards"/>); this is how the night reads: the
/// stage, who hands each award over, and a short acceptance line from each winner, picked by a stable hash of the man, the
/// award and the season (no random draw). The one awards message stays one message (critic review #4).
/// </summary>
public static class AwardsNight
{
    /// <summary>A winner's acceptance line for <paramref name="award"/> ("MVP", "DPOY", "ROY", "Sixth Man", "Coach",
    /// "Player of the Year", "Freshman", "Defensive", "MOP").</summary>
    /// <param name="noRingLine">Leave out "I want the one that comes with a ring" (he has won a title, or has retired).</param>
    public static string Speech(string name, string award, int season, string? club, bool noRingLine = false)
    {
        var lines = award switch
        {
            "MVP" or "Player of the Year" => new List<string>
            {
                "\"This is for the guys in that locker room. I just had the ball last.\"",
                "\"Every early morning in the gym, this is what it was for.\"",
                "\"I'm not done. I want the one that comes with a ring.\"",
                "\"My teammates made me look good every night. Thank you, all of you.\"",
                // H962 (run B2): four lines for every MVP night there is, so the same man said the same words, in one career after another.
                "\"Ask me in ten years what this means. Tonight I just want to call my family.\"",
                "\"I was tired in January. These guys wouldn't let me be tired.\"",
                "\"I read what they wrote about us in October. I kept the page.\"",
                "\"The coaches drew it up. I got to be the one in the photograph.\"",
                "\"There's a kid in a gym somewhere who thinks this is out of reach. It isn't.\"",
                "\"I got better at the boring things this year. That's the whole secret.\"",
                "\"I'll enjoy this until the morning. Then there's a shot I want to fix.\"",
            },
            "DPOY" or "Defensive" => new List<string>
            {
                "\"Nobody buys a ticket to watch defence. I'm glad somebody was watching.\"",
                "\"Stops win games. My coaches never let me forget it.\"",
                "\"This one's for every charge I took that didn't make the highlights.\"",
            },
            "ROY" or "Freshman" => new List<string>
            {
                "\"A year ago I was dreaming about this. I'm still not sure I'm awake.\"",
                "\"The veterans showed me how to be a pro. This belongs to them too.\"",
                "\"First year. I want to be better in the second.\"",
            },
            "Sixth Man" => new List<string>
            {
                "\"Doesn't matter who starts. Matters who finishes.\"",
                "\"Coach asked me to bring the spark off the bench. I just tried to do my job.\"",
            },
            "Coach" => new List<string>
            {
                "\"Coaches don't win awards. Players do, and they let us stand next to them.\"",
                "\"This belongs to my staff and to a group that never stopped listening.\"",
            },
            _ => new List<string>
            {
                "\"Biggest stage there is. We wanted the ball and we took it.\"",
                "\"I'll remember this weekend for the rest of my life.\"",
            },
        };
        // H913 (run 564): Jalen Duren, a champion two years before, wanted "the one that comes with a ring". The line's place in the
        // list is kept, so every other speech reads the same with or without it.
        if (noRingLine && lines.FindIndex(l => l.Contains("comes with a ring")) is var ring and >= 0)
            lines[ring] = "\"I'll remember who was in the gym with me when nobody was watching.\"";
        // H962: always twelve, so his line moves on by one each season and none comes back for a dozen years, whatever club he is at.
        if (award is "MVP" or "Player of the Year") lines.Add(club != null ? $"\"{club}, this is yours. You were loud every night.\"" : "\"Everybody who ever passed me the ball owns a piece of this.\"");
        uint h = 2166136261;
        foreach (char ch in $"{name}:{award}:awards") { h ^= ch; h *= 16777619; }
        return lines[(int)((h % (uint)lines.Count + (uint)season) % (uint)lines.Count)];   // the next line each season: his 2031 and 2033 speeches were the same words
    }

    /// <summary>H913: he has won a title (this one, or before; a real player's from before the game count too).</summary>
    public static bool HasRing(Model.League league, int? playerId) => playerId is { } i && league.Careers.TryGetValue(i, out var c) && c.Titles > 0;

    /// <summary>H913: the program won this title or one of the three before it, which a college player may have been part of.</summary>
    public static bool CollegeRing(College.CollegeWorld cw, int? programId, int year) =>
        programId is { } id && cw.History.Any(h => h.ChampionId == id && h.Year <= year && h.Year > year - 4);

    /// <summary>The night's opening line: "The NBA's awards night: the season's honours were handed out on stage tonight;
    /// Hall of Famer X presented the MVP." (no presenter when the Hall is empty).</summary>
    public static string Opening(string league, string? presenter) =>
        $"{league}'s awards night: the season's honours were handed out on stage tonight"
        + (presenter != null ? $"; Hall of Famer {presenter} presented the MVP." : ".");
}
