using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Core.People;

/// <summary>W1 (run 221, `claude/world-stories-plan.md`): how a columnist sees the game.</summary>
public enum ColumnVoice
{
    /// <summary>The stats writer: ranks rosters by the numbers, owns up when the model misses.</summary>
    Numbers,
    /// <summary>The old-school columnist: trusts experience, never quite admits a miss.</summary>
    OldSchool,
    /// <summary>Your local beat writer: knows your team best and rates it a little high.</summary>
    Beat,
    /// <summary>The national college writer: reputation and programs first.</summary>
    College,
}

/// <summary>A fictional columnist (invented names and outlets only: no real journalist or paper, world-stories rules).</summary>
public sealed record Columnist(string Key, string Name, string Outlet, ColumnVoice Voice, bool She)
{
    public string He => She ? "she" : "he";
    public string HeCap => She ? "She" : "He";
    public string His => She ? "her" : "his";
    /// <summary>"Ryan Holt (The Possession Log)".</summary>
    public string Byline => $"{Name} ({Outlet})";
}

/// <summary>One columnist's preseason order of your table, kept so it can be judged at the end of the regular season.</summary>
public sealed class ColumnPicks
{
    /// <summary>The season it belongs to (the pros' season year; a college season's starting year).</summary>
    public int Season { get; set; }
    /// <summary>Your team when the picks were made (a verdict is only written for the team that was picked).</summary>
    public int TeamId { get; set; }
    public string Key { get; set; } = "";
    private string _name = "";
    /// <summary>The writer's name. Run 230 (Danny, Nov 27): a save made before the cast was renamed loads with today's names.</summary>
    public string Name { get => _name; set => _name = MediaCast.CurrentName(value); }
    public string Outlet { get; set; } = "";
    /// <summary>The table's name when picked ("East", "ACC", "Liga ACB").</summary>
    public string Table { get; set; } = "";
    /// <summary>Team ids, the pick for first place first.</summary>
    public List<int> Order { get; set; } = new();
    /// <summary>The regular season's final order (empty until judged).</summary>
    public List<int> Finished { get; set; } = new();
    public DateOnly Made { get; set; }
    public DateOnly? Judged { get; set; }

    public int PickOf(int teamId) => Order.IndexOf(teamId) + 1;
    public int FinishOf(int teamId) => Finished.IndexOf(teamId) + 1;
}

/// <summary>The columnists' saved picks (an optional part of the saved <see cref="MediaDesk"/>; older saves load with none).</summary>
public sealed class ColumnBook
{
    public List<ColumnPicks> Picks { get; set; } = new();
    /// <summary>The last power rankings in your results message (pros and abroad), and where they had you.</summary>
    public DateOnly LastRankings { get; set; }
    public int LastRank { get; set; }
    /// <summary>The team the last rankings were about (review: a job change starts the movement line afresh).</summary>
    public int LastRankTeamId { get; set; }

    public List<ColumnPicks> For(int season, int teamId) => Picks.Where(p => p.Season == season && p.TeamId == teamId).ToList();
}

/// <summary>
/// W1 (run 221): the media cast. Three fictional columnists per career, with steady voices: the stats writer, the
/// old-school columnist (pros) or the national college writer (college), and your local beat writer (one per team, by its
/// name). Before each season they pick your table; at the end of the regular season the picks are judged ("He picked you
/// 11th. You won the conference."). In pro careers the stats writer's power rankings ride in every fourth weekly results
/// message. Nothing here draws a random number: every "hunch" is a fixed hash of the career's seed, the season, the
/// writer and the team, so the shared streams and results are untouched.
/// </summary>
public static class MediaCast
{
    // Run 230 (Danny, Nov 27, `danny-columnist-names-nov27`): plain American names, all invented. Outlets unchanged.
    public static readonly Columnist Numbers = new("numbers", "Ryan Holt", "The Possession Log", ColumnVoice.Numbers, false);
    public static readonly Columnist OldSchool = new("oldschool", "Frank Mahoney", "the Courtside Sentinel", ColumnVoice.OldSchool, false);
    public static readonly Columnist CollegeWriter = new("college", "Mike Delaney", "Campus Hoops Weekly", ColumnVoice.College, false);

    // Same lengths and the same she/he slots as the first cast, so a team keeps its beat writer's slot (the hash picks
    // indices) and an older save's name maps one to one (CurrentName).
    private static readonly (string first, bool she)[] BeatFirst =
    {
        ("Jake", false), ("Sarah", true), ("Chris", false), ("Amy", true), ("Matt", false), ("Katie", true),
        ("Steve", false), ("Lauren", true), ("Greg", false), ("Jenny", true), ("Dan", false), ("Megan", true),
    };
    private static readonly string[] BeatLast =
        { "Morrison", "Walker", "Sullivan", "Carter", "Kelly", "Fletcher", "Hughes", "Bennett", "Foster", "Mitchell", "Coleman", "Porter" };

    // The first cast (run 221), for saves made before run 230.
    private static readonly string[] OldBeatFirst = { "Marcus", "Elena", "Tom", "Rachel", "Andre", "Megan", "Luis", "Hannah", "Darnell", "Sofia", "Grant", "Noor" };
    private static readonly string[] OldBeatLast =
        { "Lindqvist", "Okafor", "Barrios", "Kowalczyk", "Ashby", "Delacroix", "Fairweather", "Novak", "Tremblay", "Haddad", "Castellanos", "Whitlock" };

    /// <summary>Every beat writer's name, for tests (no clash with a real journalist).</summary>
    public static IEnumerable<string> AllBeatNames => BeatFirst.SelectMany(f => BeatLast.Select(l => $"{f.first} {l}"));

    /// <summary>Today's name for a writer saved under the first cast's name (run 230); any other name is returned unchanged.</summary>
    public static string CurrentName(string? saved)
    {
        if (string.IsNullOrEmpty(saved)) return saved ?? "";
        switch (saved)
        {
            case "Priya Venkataraman": return Numbers.Name;
            case "Walt Brennecke": return OldSchool.Name;
            case "Dana Whitcombe": return CollegeWriter.Name;
        }
        int sp = saved.IndexOf(' ');
        if (sp <= 0) return saved;
        int fi = Array.IndexOf(OldBeatFirst, saved[..sp]), li = Array.IndexOf(OldBeatLast, saved[(sp + 1)..]);
        return fi >= 0 && li >= 0 ? $"{BeatFirst[fi].first} {BeatLast[li]}" : saved;
    }
    private static readonly string[] BeatPaper = { "Hoops Ledger", "Fast Break", "Baseline", "Tip-Off Daily" };

    /// <summary>Your team's beat writer: the same writer for the same team in every career (a hash of its full name).</summary>
    public static Columnist BeatWriter(Team t)
    {
        ulong h = Hash(World.RealClubs.PlainName(t.FullName));
        var (first, she) = BeatFirst[(int)(h % (ulong)BeatFirst.Length)];
        string last = BeatLast[(int)(h / 13 % (ulong)BeatLast.Length)];
        string paper = BeatPaper[(int)(h / 211 % (ulong)BeatPaper.Length)];
        return new Columnist("beat", $"{first} {last}", $"the {t.City} {paper}", ColumnVoice.Beat, she);
    }

    /// <summary>The career's cast: the beat writer first (he covers you), then the two national voices.</summary>
    public static List<Columnist> CastFor(Team t, bool college) =>
        college ? new() { BeatWriter(t), CollegeWriter, Numbers } : new() { BeatWriter(t), Numbers, OldSchool };

    /// <summary>
    /// A columnist's preseason order of a table, best first. Each writer weighs the same facts his own way (all in
    /// standard units within the table): roster strength (<paramref name="strength"/>), the program's standing
    /// (<paramref name="reputation"/>, college), the rotation's experience, a homer's lift for his own team, and a fixed
    /// hunch per team.
    /// </summary>
    public static List<int> Pick(Columnist w, IReadOnlyList<Team> table, Team ours, Func<Team, double> strength, Func<Team, double>? reputation,
        ulong seed, int season)
    {
        if (table.Count == 0) return new();
        var str = Z(table, strength);
        var rep = reputation != null ? Z(table, reputation) : str;
        var exp = Z(table, Experience);
        double Score(Team t)
        {
            double hunch = Hunch(seed, season, w.Key, t.Id);
            return w.Voice switch
            {
                ColumnVoice.Numbers => str[t.Id] + 0.25 * hunch,
                ColumnVoice.OldSchool => 0.7 * str[t.Id] + 0.3 * exp[t.Id] + 0.6 * hunch,
                ColumnVoice.Beat => str[t.Id] + (t.Id == ours.Id ? 0.35 : 0) + 0.45 * hunch,
                _ => 0.6 * rep[t.Id] + 0.4 * str[t.Id] + 0.5 * hunch,
            };
        }
        return table.Select(t => (t.Id, s: Score(t))).OrderByDescending(x => x.s).ThenBy(x => x.Id).Select(x => x.Id).ToList();
    }

    /// <summary>The mean age of a team's eight best players (the old-school columnist trusts a veteran rotation).</summary>
    public static double Experience(Team t)
    {
        var top = t.Roster.OrderByDescending(p => p.CurrentAbility).Take(8).ToList();
        return top.Count == 0 ? 0 : top.Average(p => -p.BirthDate.DayNumber / 365.25);
    }

    /// <summary>The stats writer's power score: winning percentage, then point difference a game.</summary>
    public static double PowerScore(TeamRecord r) => r.Games == 0 ? 0 : r.WinPct * 100 + r.PointDiff * 1.5;

    private static Dictionary<int, double> Z(IReadOnlyList<Team> table, Func<Team, double> f)
    {
        var v = table.ToDictionary(t => t.Id, f);
        double mean = v.Values.Average(), sd = Math.Sqrt(v.Values.Average(x => (x - mean) * (x - mean)));
        return v.ToDictionary(kv => kv.Key, kv => sd < 1e-9 ? 0 : (kv.Value - mean) / sd);
    }

    /// <summary>A fixed "hunch" in about −1…1 (the sum of two even draws from a hash, so middling hunches are commonest).</summary>
    public static double Hunch(ulong seed, int season, string key, int teamId)
    {
        ulong h = Mix(seed ^ Hash($"{season}:{key}:{teamId}"));
        double a = (h & 0xFFFFFFFF) / (double)0xFFFFFFFF, b = (h >> 32) / (double)0xFFFFFFFF;
        return a + b - 1;
    }

    /// <summary>FNV-1a (stable across processes, unlike <c>string.GetHashCode</c>) with a final mix, so near names spread.</summary>
    public static ulong Hash(string s)
    {
        ulong h = 14695981039346656037UL;
        foreach (char c in s) { h ^= c; h *= 1099511628211UL; }
        return Mix(h);
    }

    private static ulong Mix(ulong z)
    {
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    private static string Ord(int n) => AwardsEngine.Ordinal(n);

    /// <summary>H685 (run 544): a writer has three ways to say each thing and takes the next one each season, so no line comes back
    /// two years running (Usti's coach read the same three columns every September and every spring).</summary>
    private static string Say(int season, params string[] ways) => ways[(season % ways.Length + ways.Length) % ways.Length];

    /// <summary>The columnist's preseason line about your team, in his voice (<paramref name="season"/> picks the wording).</summary>
    public static string PreseasonLine(Columnist w, int pick, int of, string team, string table, int season = 0)
    {
        bool top = pick <= Math.Max(1, of / 5), bottom = pick > of - Math.Max(1, of / 4);
        string P = Ord(pick);
        string q = w.Voice switch
        {
            ColumnVoice.Numbers => top ? Say(season, $"The roster grades out near the top of the {table}. {P} is where the numbers put {team}.",
                    $"Run the season a thousand times and {team} are up there in most of them. {P}.",
                    $"There aren't many rosters in the {table} the model likes more. {P} for {team}.")
                : bottom ? Say(season, $"I ran it every way I could. The rotation projects {P} of {of}.",
                    $"The projection is {P} of {of}. I'd be happy to be wrong.",
                    $"There isn't a version of the model that likes this roster. {P} of {of}.")
                : Say(season, $"{team} project {P}: a middle-of-the-table rotation on paper.",
                    $"{P}. A few close games either way and that number looks silly.",
                    $"The model has them in the pack, and {P} is where it put them."),
            ColumnVoice.OldSchool => top ? Say(season, $"{team} have the bodies to win it. {P} and I won't lose sleep over it.",
                    $"They know how to play, and they know how to win. {P}.",
                    $"I like how this team goes about its business. {P}, and don't make me regret it.")
                : bottom ? Say(season, $"Too young, too soft. {P}, and that's being kind.",
                    $"Somebody has to finish down there. {P}.",
                    $"Show me one stop when it matters and I'll move them up. Until then, {P}.")
                : Say(season, $"{P}. Nobody wins anything in October.",
                    $"{P}. Good enough to scare you, not good enough to scare me.",
                    $"Ask me again when it's cold out. For now, {P}."),
            ColumnVoice.Beat => top ? Say(season, $"I've watched every practice. This group is good enough to finish {P}, and I don't say that lightly.",
                    $"Expectations are high in this town, and they should be. I have {team} {P}.",
                    $"I tried to talk myself out of it and couldn't. {P} for {team}.")
                : bottom ? Say(season, $"It's going to be a long winter. I have {team} {P}.",
                    $"Bring patience to the arena this year. {P} is where I have {team}.",
                    $"I'd love to write something kinder, but I see {team} {P}.")
                : Say(season, $"I have {team} {P}. Another year like last and the questions start.",
                    $"{P} for {team}. I can see it going better than that, and I can see it going worse.",
                    $"Nobody I talk to agrees about this team, so I'll split the difference: {P}."),
            _ => top ? Say(season, $"{team} are a real contender in the {table}. I have them {P}.",
                    $"If you want to win the {table}, you'll have to go through {team}. {P}.",
                    $"This is a program that expects to be near the top of the {table}, and I agree: {P}.")
                : bottom ? Say(season, $"A rebuilding year: {P} of {of} in the {table}.",
                    $"The {table} is no place to be short of players. {P} of {of}.",
                    $"I don't see enough here to climb the {table} yet. {P} of {of}.")
                : Say(season, $"{P} in the {table}: good enough to be in the conversation, not yet at the top of it.",
                    $"A few good weeks could change my mind, but I start {team} {P} in the {table}.",
                    $"The middle of the {table} is crowded, and that's where I see {team}: {P}."),
        };
        return $"{w.Name} ({w.Outlet}): \"{Sentences(q)}\"";
    }

    /// <summary>The verdict on a columnist's call about your team, in his voice ("He picked you 11th. You won the conference.").</summary>
    public static string VerdictLine(Columnist w, int pick, int finish, string team, string table, int of = 0, bool college = true, int season = 0)
    {
        int delta = pick - finish; // positive: better than picked
        // Three steps each way: about right (within two places), a clear miss (3-4), a big miss (5+, or a title from 4th or lower).
        int step = delta >= 5 || (finish == 1 && pick >= 4) ? 2 : delta >= 3 ? 1 : delta <= -5 ? -2 : delta <= -3 ? -1 : 0;
        // Review (PR): the big-miss lines speak of a good team let down, so they need a pick in the top half.
        if (step == -2 && of > 0 && pick > of / 2) step = -1;
        // Review (PR): first place in a pro or overseas regular season isn't the title, which the playoffs decide.
        string won = college ? $"You won the {table}." : $"You finished top of the {table}.";
        string fact = pick == 1 && finish == 1 ? (college ? $"{w.Name} ({w.Outlet}) picked you to win the {table}, and you did."
                : $"{w.Name} ({w.Outlet}) picked you to finish top of the {table}, and you did.")
            : finish == 1 ? $"{w.Name} ({w.Outlet}) picked you {Ord(pick)}. {won}"
            : $"{w.Name} ({w.Outlet}) picked you {Ord(pick)}. You finished {Ord(finish)}.";
        bool exact = delta == 0;
        string q = (w.Voice, step) switch
        {
            (ColumnVoice.Numbers, 2) => Say(season, $"My model had {team} {Ord(pick)}. The model was wrong, and I'll say so: they were far better than their numbers.",
                $"{Ord(pick)} was a bad miss, and it was mine. They beat almost everything I measure.",
                "I've gone back through the inputs twice. This team simply played far above them."),
            (ColumnVoice.Numbers, 1) => Say(season, "Better than the model said. I'll be looking at why.",
                "They finished above their projection, and by enough that it isn't noise.",
                "The model was low on them. That goes in the notes for next year."),
            (ColumnVoice.Numbers, -1) => Say(season, "A little under what the roster projected.",
                "Below the projection, and not all of it is bad luck.",
                "The roster said better than this. The results didn't."),
            (ColumnVoice.Numbers, -2) => Say(season, $"I had them {Ord(pick)}. On paper this roster was much better than {Ord(finish)}. Something didn't translate.",
                "A bad miss. The talent graded out and the season didn't.",
                $"Nothing in the numbers in October pointed to {Ord(finish)}."),
            (ColumnVoice.Numbers, _) => exact ? Say(season, "Exactly where the numbers said. The model will take it.",
                    "The projection landed on the number. Enjoy it, it won't happen every year.",
                    "No error at all on this one. I've printed it out.")
                : Say(season, "About where the numbers said. The model will take it.",
                    "Within a place or two, which is as close as October gets.",
                    "A small error, and I'll live with small errors."),
            (ColumnVoice.OldSchool, 2) => Say(season, "I was wrong about them. Good for them. Don't expect me to make a habit of it.",
                "They made me look foolish. I've had worse company.",
                "Didn't see it. Should have. They play the game the right way."),
            (ColumnVoice.OldSchool, 1) => Say(season, "Tougher than I gave them credit for.",
                "They won games I didn't think they had in them.",
                "I'll tip my cap. Once."),
            (ColumnVoice.OldSchool, -1) => Say(season, "Soft. I've seen it before.",
                "They let games go that a serious team wins.",
                "I expected more fight than that."),
            (ColumnVoice.OldSchool, -2) => Say(season, "I said they'd be good. They weren't tough enough to be.",
                "All that talent and nobody to take a charge.",
                "I expected a good deal more, and I don't say that about everybody."),
            (ColumnVoice.OldSchool, _) => exact ? Say(season, "Told you so.",
                    "Right on the nose. Forty years of watching will do that.",
                    "You can check the column. I'll wait.")
                : Say(season, "Close enough. I'll take it.",
                    "Near enough for a man without a computer.",
                    "A place here, a place there. I'm not sending the column back."),
            (ColumnVoice.Beat, 2) => Say(season, "I'd like my October column back. Nobody in this town saw that coming, me included.",
                "I have never been so glad to be wrong in print.",
                "I had it all wrong in October, and I've enjoyed every week of finding out."),
            (ColumnVoice.Beat, 1) => Say(season, "Better than I wrote in October, and I'm glad to say so.",
                "They gave this town more than I promised it.",
                "I undersold them, and a few of you have written in to say so."),
            (ColumnVoice.Beat, -1) => Say(season, "Not quite what I expected in October.",
                "There was a better season in this group than the one we got.",
                "It got away from them, and I'm still not sure when."),
            (ColumnVoice.Beat, -2) => Say(season, "I believed in this group. The season said otherwise, and the questions start now.",
                "I expected a good deal more than this, and so did they.",
                "Whatever I saw in October, it never turned into wins. It's going to be a noisy summer."),
            (ColumnVoice.Beat, _) => exact ? Say(season, "Just what I wrote in October. This town knew what it had.",
                    "I called it to the place, and I'll be hard to live with for a week.",
                    "October's column holds up word for word.")
                : Say(season, "Close to what I wrote in October. This town knew what it had.",
                    "A place or two off my October column. No complaints here.",
                    "Near enough to October's guess, though it felt like a longer road than that."),
            (_, 2) => Say(season, $"One of the stories of the season in the {table}.",
                "I didn't give them enough credit, and they reminded me of it all season.",
                "The best coaching jobs are the ones I don't see coming."),
            (_, 1) => Say(season, "A step ahead of where I had them.",
                $"They made up ground in the {table} that I didn't expect.",
                "A better program than I gave them credit for in the autumn."),
            (_, -1) => Say(season, "A step short of where I had them.",
                $"They slipped in the {table}, and I hadn't seen it coming.",
                "I thought this group had a little more in it."),
            (_, -2) => Say(season, "A disappointing year for a program with that kind of talent.",
                $"I had higher hopes for them in the {table} than this.",
                "A season to learn from, and there's plenty in it."),
            _ => exact ? Say(season, "Right where they belonged.",
                    $"I had the {table} wrong in places, but not here.",
                    "Some programs are what you think they are.")
                : Say(season, "Close to where they belonged.",
                    "Within a couple of places, which I'll take in this league.",
                    "About the season I expected from them."),
        };
        return $"{fact} \"{Sentences(q)}\"";
    }

    /// <summary>H1049 (bug run B10): a quote that begins with the club ("the Houston Rockets are ...") begins with a capital.</summary>
    private static string Sentences(string q) => q.StartsWith("the ", StringComparison.Ordinal) ? "T" + q[1..] : q;
}
