namespace Hardwood.Core.College;

/// <summary>K106 (run 578): what a program won in its conference in a season: the regular season (alone or level with others) and the tournament.</summary>
/// <param name="Conference">The conference's short name ("A-10").</param>
public sealed record ConferenceHonour(string Conference, bool Regular, bool Shared, bool Tournament)
{
    public bool Any => Regular || Tournament;
    /// <summary>"won the A-10 and its tournament", "shared the A-10 title", "won the A-10 tournament"; "" for nothing.</summary>
    public string Line => !Any ? "" : Regular ? $"{(Shared ? $"shared the {Conference} title" : $"won the {Conference}")}{(Tournament ? (Shared ? " and won its tournament" : " and its tournament") : "")}" : $"won the {Conference} tournament";
}

public sealed partial class CollegeAwards
{
    /// <summary>K106 (run 578): each conference's regular-season winners (more than one when they finished level) and its tournament's winner, by the
    /// conference's key. Null in a season finished before run 578: the game doesn't know, so it claims nothing.</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, List<int>>? ConferenceWinners { get; init; }
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, int>? TournamentWinners { get; init; }
}

public sealed partial class CollegeSeason
{
    /// <summary>K106 (run 578): the program whose coach has been told it won its conference (0: nobody yet, and then not written).</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int LeagueTitleTold { get; set; }
}

public sealed partial class CollegeWorld
{
    /// <summary>
    /// Whoever has won a conference's regular season: the team nobody can catch, or everyone level at the top once the last of them has finished; empty while it is open. Read from the games, no draw.
    /// <paramref name="winnerOf"/> says who won a game (null: not played), so a page can ask what one game would settle.
    /// </summary>
    public List<int> ConferenceWinners(string key, Func<CollegeGame, int?>? winnerOf = null)
    {
        winnerOf ??= g => g.WinnerId;
        var rows = InConference(key).ToDictionary(t => t.Id, _ => (W: 0, L: 0, Left: 0));
        foreach (var g in Season.Games)
        {
            if (g.Stage != "Conference" || !rows.TryGetValue(g.HomeId, out var h) || !rows.TryGetValue(g.AwayId, out var a)) continue;
            var w = winnerOf(g);
            rows[g.HomeId] = w == null ? h with { Left = h.Left + 1 } : w == g.HomeId ? h with { W = h.W + 1 } : h with { L = h.L + 1 };
            rows[g.AwayId] = w == null ? a with { Left = a.Left + 1 } : w == g.AwayId ? a with { W = a.W + 1 } : a with { L = a.L + 1 };
        }
        // Worst and best finishing share, compared as fractions so that level is level.
        static int Cmp(int aw, int an, int bw, int bn) => ((long)aw * bn).CompareTo((long)bw * an);
        var list = rows.Where(r => r.Value.W + r.Value.L + r.Value.Left > 0).Select(r => (Id: r.Key, r.Value.W, Best: r.Value.W + r.Value.Left, N: r.Value.W + r.Value.L + r.Value.Left, r.Value.Left)).OrderBy(r => r.Id).ToList();
        foreach (var me in list)
            if (list.All(o => o.Id == me.Id || Cmp(me.W, me.N, o.Best, o.N) > 0)) return new() { me.Id };
        var top = list.Where(me => list.All(o => Cmp(me.W, me.N, o.Best, o.N) >= 0)).ToList();
        return top.Count > 1 && list.Where(o => top.Any(t => Cmp(o.Best, o.N, t.W, t.N) >= 0)).All(o => o.Left == 0) ? top.Select(t => t.Id).ToList() : new();
    }

    /// <summary>What a program won in its conference in a season, this one or one on record; nothing (<see cref="ConferenceHonour.Any"/> false) when it won none or the game doesn't know.</summary>
    public ConferenceHonour ConferenceHonourOf(int program, int year)
    {
        var a = Awards.LastOrDefault(x => x.Year == year);
        if (a == null && year == Season.Year && ConferenceOf.TryGetValue(program, out var key))
        {
            var won = ConferenceWinners(key); string name = ConferenceShortName(key);
            return new(name, won.Contains(program), won.Count > 1, Season.EventWinners.TryGetValue($"{name} tournament", out var t) && t == program);
        }
        string? regular = a?.ConferenceWinners?.FirstOrDefault(x => x.Value.Contains(program)).Key, cup = a?.TournamentWinners?.FirstOrDefault(x => x.Value == program).Key;
        return (regular ?? cup) is { } k ? new(ConferenceShortName(k), regular != null, regular != null && a!.ConferenceWinners![regular].Count > 1, cup != null) : new("", false, false, false);
    }

    /// <summary>Whether a win for <paramref name="program"/> in this conference game is what gives it the title, the game recorded or not.</summary>
    public bool SettlesConference(CollegeGame game, int program)
    {
        if (game.Stage != "Conference" || !ConferenceOf.TryGetValue(program, out var key)) return false;
        return ConferenceWinners(key, g => g == game ? program : g.WinnerId).Contains(program) && !ConferenceWinners(key, g => g == game ? null : g.WinnerId).Contains(program);
    }
}
