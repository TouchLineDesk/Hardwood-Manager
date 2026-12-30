using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;

namespace Hardwood.Core.Season;

/// <summary>
/// H981 (run B2): the greats who leave the game get a word. LeBron James retired in the first summer of ten careers and the only story that
/// named him was an October line about his new job as a coach. One message a summer at most; reads only, no draws, nothing stored but the message.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>Career points that make a man one of the greats by themselves.</summary>
    public const int GreatPoints = 20_000;
    /// <summary>The farewell names this many men; a summer with more names the rest in one line.</summary>
    public const int FarewellsTold = 3;

    /// <summary>An MVP, 20,000 points, or a career past the Hall of Fame's line.</summary>
    internal static bool AmongTheGreats(Player p, CareerTotals c) =>
        c.Mvps > 0 || RealCareers.PointsKnown(p.Name, c) && c.Points >= GreatPoints || c.HallScore >= Offseason.HallLine;

    /// <summary>"LeBron James (SF, 42) retires after 24 seasons, the last with the Los Angeles Lakers: 43,000 points, … 4 titles, 4 MVPs."</summary>
    internal string FarewellLine(Player p, CareerTotals c, Team? last)
    {
        string seasons = RealCareers.SeasonsText(p.Name, c);
        bool withYou = Employed && last == HumanTeam;   // out of work, HumanTeam is still the club that let you go
        bool whole = !RealCareers.Unrecorded(p.Name);
        var stats = new List<string>();   // a real man's totals only where they are on record, not our estimate
        if (!whole || RealCareers.PointsKnown(p.Name, c)) stats.Add($"{c.Points:N0} points");
        if (!whole || RealCareers.RpgKnown(p.Name, c)) stats.Add($"{c.Rebounds:N0} rebounds");
        if (!whole || RealCareers.ApgKnown(p.Name, c)) stats.Add($"{c.Assists:N0} assists");
        var honours = new List<string>();
        void Won(int n, string one, string many) { if (n > 0) honours.Add(n == 1 ? $"1 {one}" : $"{n} {many}"); }
        // A career begun before v0.359.0 counts only the titles and All-Star Games won here (H496).
        bool counted = c.RealHonours || !RealCareers.Players.ContainsKey(p.Name);
        if (counted) Won(c.Titles, "title", "titles");
        Won(c.Mvps, "MVP award", "MVP awards");
        if (counted) Won(c.AllStars, "All-Star Game", "All-Star Games");
        return $"{p.Name} ({p.PrimaryPosition}, {p.Age(Today)}) retires{(seasons.Length > 0 ? $" after {seasons}" : "")}"
            + (last == null ? "" : withYou ? seasons.Length > 0 ? ", the last of them with you" : " as one of yours"
                : seasons.Length > 0 ? $", the last of them with {last.TheFullName}" : $". His last club was {last.TheFullName}") + "."
            + (stats.Count > 0 ? $" {(whole ? "Career" : "In the seasons played here")}: {string.Join(", ", stats)}." : "")
            + (honours.Count > 0 ? $" {string.Join(", ", honours)}." : "")
            + (League.HallPending.TryGetValue(p.Id, out int year) ? $" The Hall of Fame can call him in {year}." : "");
    }

    /// <summary>The summer's first day: the greats who retired from a top-league club. One of your own is in "Retirements" instead.</summary>
    private void PostGreatFarewells()
    {
        bool mine = Employed && InNabl;
        TellFarewells(Offseason!.Report.Retired.Where(p => !(mine && HumanTeamHad(p))), p => Stats.TryGetValue(p.Id, out var st) ? League.Teams.FirstOrDefault(t => t.Id == st.TeamId) : null);
    }

    /// <summary>The summer's end: the greats nobody signed, whether they stopped as fading stars (<see cref="World.GameWorld.FadedGreats"/>) or as
    /// leftovers of the market.</summary>
    private void TellUnsignedGreats()
    {
        var men = World.FadedGreats.Concat(Offseason?.Report.LeftUnsigned ?? new()).Distinct().ToList();
        World.FadedGreats.Clear();
        TellFarewells(men, _ => null, $" No {Names.Brand.Top} club offered him a deal this summer.");
    }

    internal void TellFarewells(IEnumerable<Player> men, Func<Player, Team?> last, string after = "")
    {
        var greats = men.Select(p => (P: p, C: League.Careers.GetValueOrDefault(p.Id))).Where(x => x.C != null && AmongTheGreats(x.P, x.C))
            .OrderByDescending(x => x.C!.HallScore).ThenBy(x => x.P.Id).ToList();
        if (greats.Count == 0) return;
        string title = greats.Count == 1 ? $"{greats[0].P.Name} retires" : greats.Count == 2 ? $"{greats[0].P.Name} and {greats[1].P.Name} retire"
            : $"{greats[0].P.Name} and {greats.Count - 1} other greats retire";
        var lines = greats.Take(FarewellsTold).Select(x => FarewellLine(x.P, x.C!, last(x.P)) + after).ToList();
        if (greats.Count > FarewellsTold) lines.Add($"Also leaving the game: {string.Join(", ", greats.Skip(FarewellsTold).Select(x => x.P.Name))}.");
        PostPro(title, string.Join("\n\n", lines), "League",
            greats.Count == 1 ? lines[0] : string.Join(", ", greats.Select(x => $"{x.P.Name} ({x.P.Age(Today)})")) + ".");   // the digest keeps one sentence: every name
    }
}
