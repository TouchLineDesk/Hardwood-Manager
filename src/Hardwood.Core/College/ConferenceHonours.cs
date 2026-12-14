using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;

namespace Hardwood.Core.College;

/// <summary>
/// K74 B (run 437, critic review #34): one conference's honours for one season, voted the day its regular season ends (when the
/// conference tournaments are drawn): three all-conference teams, the conference Player, Defensive Player and Freshman of the
/// Year. Names and programs are kept with the ids, as the national awards keep theirs. No random draw: the ballot is the
/// national awards' score (<see cref="CollegeWorld.Ballot"/>) on the season so far.
/// </summary>
public sealed class ConferenceHonours
{
    public int Year { get; init; }
    public string Conference { get; init; } = "";
    /// <summary>The first, second and third all-conference teams (five player ids each; fewer teams in a thin conference).</summary>
    public List<List<int>> Teams { get; init; } = new();
    public int? PlayerId { get; init; }
    public int? DefensiveId { get; init; }
    public int? FreshmanId { get; init; }
    public Dictionary<int, string> Names { get; init; } = new();
    public Dictionary<int, int> ProgramOf { get; init; } = new();
    /// <summary>Told in the coached program's results message (its own conference only).</summary>
    public bool Told { get; set; }

    public string NameOf(int id) => Names.TryGetValue(id, out var n) ? n : "-";

    /// <summary>The all-conference team a player is on (0 first, 1 second, 2 third; -1 none).</summary>
    public int TeamOf(int id) => Teams.FindIndex(t => t.Contains(id));

    /// <summary>A player's honours here, biggest first ("ACC Player of the Year", "All-ACC first team").</summary>
    public List<string> Of(int id, string shortName)
    {
        var list = new List<string>();
        if (PlayerId == id) list.Add($"{shortName} Player of the Year");
        if (DefensiveId == id) list.Add($"{shortName} Defensive Player of the Year");
        if (FreshmanId == id) list.Add($"{shortName} Freshman of the Year");
        int team = TeamOf(id);
        if (team >= 0) list.Add($"All-{shortName} {CollegeAwardsText.TeamName(team)}");
        return list;
    }
}

public sealed partial class CollegeWorld
{
    /// <summary>K74 (run 437): every conference's honours, oldest first (saved; missing before v0.423.0, when a season's
    /// all-conference first team and Player of the Year were only voted with the national awards).</summary>
    public List<ConferenceHonours> ConferenceHonoursList { get; set; } = new();

    /// <summary>A conference's honours for a season (null until its regular season has ended).</summary>
    public ConferenceHonours? HonoursOf(int year, string conference) =>
        ConferenceHonoursList.FirstOrDefault(h => h.Year == year && h.Conference == conference);

    /// <summary>
    /// K74 (run 437): every active conference's honours for this season, voted once, the day the conference tournaments are
    /// drawn (every conference game played). The all-conference teams use the national ballot's score and positions; the
    /// conference Defensive Player and Freshman of the Year its defence and freshman scores. No random draw.
    /// </summary>
    internal void VoteConferenceHonours()
    {
        var s = Season;
        if (ConferenceHonoursList.Any(h => h.Year == s.Year)) return;
        var b = new Ballot(this);
        foreach (var conf in Active.OrderBy(c => c.Key, StringComparer.Ordinal))
        {
            var mine = b.Field.Where(x => ConferenceOf.GetValueOrDefault(x.St.TeamId) == conf.Key).ToList();
            if (mine.Count == 0) continue;
            var teams = b.Teams(mine, 3).Where(t => t.Count > 0).ToList();
            int? Best(IEnumerable<(int Id, StatLine St)> pool, Func<int, StatLine, double> score) =>
                pool.Select(x => (x.Id, Score: score(x.Id, x.St))).Where(x => x.Score > 0)
                    .OrderByDescending(x => x.Score).ThenBy(x => x.Id).Select(x => (int?)x.Id).FirstOrDefault();
            int? poy = Best(mine, (_, st) => b.PlayerScore(st));
            int? dpoy = Best(mine, b.DefenseScore);
            int? fresh = Best(mine.Where(x => ClassYearOf(b.Players[x.Id], s.Year)?.Year == 1), (_, st) => b.PlayerScore(st));
            var ids = teams.SelectMany(t => t).Concat(new[] { poy, dpoy, fresh }.Where(x => x != null).Select(x => x!.Value)).Distinct().ToList();
            ConferenceHonoursList.Add(new ConferenceHonours
            {
                Year = s.Year, Conference = conf.Key, Teams = teams, PlayerId = poy, DefensiveId = dpoy, FreshmanId = fresh,
                Names = ids.ToDictionary(i => i, i => b.Players[i].Name),
                ProgramOf = ids.Where(i => b.Players[i].TeamId != null).ToDictionary(i => i, i => b.Players[i].TeamId!.Value),
            });
        }
    }

    /// <summary>
    /// The national awards' ballot (CS5, run 135), shared with the conference honours (K74, run 437): who is on it (18+ games
    /// for a rostered college player), each program's regular-season record, and the player, defence and team scores. No
    /// random draw (the national vote adds its own noise on top).
    /// </summary>
    internal sealed class Ballot
    {
        private readonly CollegeWorld _w;
        public Dictionary<int, Player> Players { get; }
        public List<(int Id, StatLine St)> Field { get; }
        public Dictionary<int, (int wins, int losses)> Regular { get; }

        public Ballot(CollegeWorld w)
        {
            _w = w;
            var s = w.Season;
            Players = w.Programs.SelectMany(t => t.Roster).GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());
            var players = Players;
            Field = s.Stats.Where(kv => kv.Value.G >= AwardGames && players.ContainsKey(kv.Key) && w.Program(kv.Value.TeamId) != null)
                .Select(kv => (Id: kv.Key, St: kv.Value)).ToList();
            Regular = w.Programs.ToDictionary(t => t.Id, t => w.RegularSeasonRecord(t.Id));
        }

        public double WinPct(int team) => Regular[team] is var (wins, l) && wins + l > 0 ? wins / (double)(wins + l) : 0;
        public int Wins(int team) => Regular[team].wins;

        public static double Production(StatLine st)
        {
            if (st.G == 0) return 0;
            double per = (st.Pts + 1.2 * st.Reb + 1.5 * st.Ast + 1.8 * st.Stl + 1.8 * st.Blk) / st.G;
            double fg = st.Fga == 0 ? 0.45 : (st.Fgm + 0.5 * st.Tpm) / (double)st.Fga; // effective field-goal %
            return per * (1 + Math.Clamp((fg - 0.50) * 1.5, -0.15, 0.15));
        }

        public double PlayerScore(StatLine st)
        {
            int rank = _w.PollPosition(st.TeamId);
            double team = (WinPct(st.TeamId) - 0.5) * 14 + (rank <= 25 ? (26 - rank) * 0.18 : 0);
            return (Production(st) + team) * Math.Min(1.0, st.G / 25.0);
        }

        public double DefenseScore(int id, StatLine st)
        {
            var p = Players[id];
            double rating = (p.Attributes[Attr.PerimeterDefense] + p.Attributes[Attr.InteriorDefense] + p.Attributes[Attr.HelpDefense]) / 3.0;
            double box = (st.Stl * 2.0 + st.Blk * 2.5 + st.Reb * 0.3) / Math.Max(1, st.G);
            return (rating * 0.9 + box * 1.4 + (WinPct(st.TeamId) - 0.5) * 6) * Math.Min(1.0, st.Mpg / 26.0);
        }

        /// <summary>The best on the Player of the Year score in teams of five: two guards, two forwards and a center a team.</summary>
        public List<List<int>> Teams(IEnumerable<(int Id, StatLine St)> pool, int count)
        {
            var ranked = pool.OrderByDescending(x => PlayerScore(x.St)).ThenBy(x => x.Id).Take(count * 5 + 10).Select(x => Players[x.Id]).ToList();
            var teams = new List<List<int>>();
            for (int k = 0; k < count && ranked.Count > 0; k++)
            {
                var five = new List<Player>();
                void Take(Func<Player, bool> pred, int n) { foreach (var p in ranked.Where(pred).Take(n).ToList()) { five.Add(p); ranked.Remove(p); } }
                Take(p => p.PrimaryPosition is Position.PG or Position.SG, 2);
                Take(p => p.PrimaryPosition is Position.SF or Position.PF, 2);
                Take(p => p.PrimaryPosition == Position.C, 1);
                Take(_ => true, 5 - five.Count);
                teams.Add(five.Select(p => p.Id).ToList());
            }
            return teams;
        }
    }
}
