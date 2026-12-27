using System.Globalization;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.World;

namespace Hardwood.Tests;

/// <summary>Run 559 (MV4, Danny's rules `danny-movement-rules-dec25`): the ball itself, the bodies on a screen and the man who stands out, read from
/// what is drawn, 25 frames a second.</summary>
public static class LiveBallProbe
{
    public const double Dt = 0.04;

    public sealed class Stats
    {
        public int Games, Trips, Frames;
        /// <summary>Frames where the ball moved more than 4 ft (hunt 117's H887), by what it was doing; the farthest move; frames over 2.8 ft (70 ft/s).</summary>
        public readonly SortedDictionary<string, List<double>> Jumps = new();
        public double Farthest; public int Fast;
        /// <summary>Ball and passer or catcher far apart while he "has" it.</summary>
        public int Astray;
        // Screens: how near the screened man's defender comes to the screener, how fast the screener moves as it is set.
        public readonly List<double> Contact = new(), SetSpeed = new(), Lost = new();
        // The men: what a viewer sees of each, by game side.
        public readonly List<Seen> Men = new();
        public double Speed90(Func<Seen, bool> who) => DriveKickProbe.Stats.Q(Men.Where(who).Select(m => m.Top).ToList(), .5);
        public override string ToString() => string.Create(CultureInfo.InvariantCulture,
            $"{Games} games, {Trips} trips | ball over 4 ft a frame: {Jumps.Values.Sum(v => v.Count) / (double)Games:0.0} a game (worst {Farthest:0.0}), over 2.8 ft {Fast / (double)Games:0.0}; astray {Astray} | screens {Contact.Count}: nearest {Q(Contact, .5):0.0}/{Q(Contact, .9):0.0} ft, touched {Contact.Count(d => d < 2.4) / (double)Math.Max(1, Contact.Count):P0}, screener at {Q(SetSpeed, .5):0.0}/{Q(SetSpeed, .9):0.0} ft/s, room won {Q(Lost, .5):0.0} ft");
        private static double Q(List<double> v, double q) => DriveKickProbe.Stats.Q(v, q);
    }

    /// <summary>What can be seen of a man over a game: his share of his side's half court with the ball, his top speed (95th percentile), how far his
    /// defender is from him when he has it going to the rim, and how often he goes by him.</summary>
    public sealed class Seen
    {
        public required Player Who; public int Side, Game; public double Ball, On, Top, Moves; public List<double> V = new();
        public double Score;
    }

    public static void Read(Stats st, Team h, Team a, Rules rules, ulong seed, Action<Choreography>? each = null)
    {
        int game = st.Games++;
        Spot? last = null; var men = new Dictionary<Player, Seen>();
        DriveKickProbe.Play(h, a, rules, seed, c =>
        {
            st.Trips++; each?.Invoke(c);
            string was = "the trip's start";
            for (double t = 0; t < c.Length; t += Dt)
            {
                var f = c.Sample(t); st.Frames++;
                var seg = c.Ball.FirstOrDefault(b => t >= b.T0 && t < b.T1);
                string now = seg == null ? "none" : seg.Mode + (seg.FreeThrow ? " FT" : "");
                if (last is { } l && !(t == 0 && c.Input.How == PossessionStart.PeriodStart))
                {
                    double d = f.Ball.DistanceTo(l);
                    if (d > 4) { string k = t == 0 ? "between trips" : $"{was} > {now}"; if (!st.Jumps.TryGetValue(k, out var v)) st.Jumps[k] = v = new(); v.Add(d); }
                    if (d > 2.8) st.Fast++;
                    st.Farthest = Math.Max(st.Farthest, d);
                }
                if (f.Holder >= 0 && f.Ball.DistanceTo(f.Players[f.Holder]) > 2.6) st.Astray++;
                last = f.Ball; was = now;
            }
            Screens(c, st); Men(c, st, men, game);
        }, stoppages: true);
        st.Men.AddRange(men.Values.Where(m => m.On > 60));
    }

    private static void Screens(Choreography c, Stats st)
    {
        if (c.Play is not SetPlay p) return;
        int off = c.HomeOffense ? 0 : 5, def = 5 - off;
        foreach (var m in p.Picks.Where(x => x.T < p.PlayAt - SetPlay.TooLate))
        {
            if (c.GuardsAt(m.T) is not { } g || (c.HomeOffense ? c.Input.AwayDouble : c.Input.HomeDouble)) continue;
            int d = def + Array.IndexOf(g, m.Man), s = off + m.Screener, u = off + m.Man;
            double near = double.MaxValue;
            for (double t = m.T - 0.4; t <= m.T + 1; t += 0.05) near = Math.Min(near, c.PositionOf(d, t).DistanceTo(c.PositionOf(s, t)));
            st.Contact.Add(near);
            var v = c.VelocityOf(s, m.T); st.SetSpeed.Add(Math.Sqrt(v.X * v.X + v.Y * v.Y));
            double Gap(double t) => c.PositionOf(d, t).DistanceTo(c.PositionOf(u, t));
            st.Lost.Add(Enumerable.Range(6, 8).Max(k => Gap(m.T + k * 0.1)) - Gap(m.T));
        }
    }

    private static void Men(Choreography c, Stats st, Dictionary<Player, Seen> men, int game)
    {
        if (DriveKickProbe.SetWindow(c) is not { } w) return;
        int off = c.HomeOffense ? 0 : 5;
        for (int i = off; i < off + 5; i++)
        {
            if (!men.TryGetValue(c.Players[i], out var s)) men[c.Players[i]] = s = new Seen { Who = c.Players[i], Side = off, Game = game };
            s.On += w.To - w.From; s.Moves += c.Drawn!.Changes[i];
        }
        for (double t = w.From; t < w.To; t += 0.1)
        {
            var f = c.Sample(t);
            for (int i = off; i < off + 5; i++) men[c.Players[i]].V.Add(f.Speeds[i]);
            if (f.Holder >= off && f.Holder < off + 5) men[c.Players[f.Holder]].Ball += 0.1;
        }
    }

    /// <summary>The blind test, by number: with names off, is the best man of a side the one the eye goes to? Each man is scored on what can be seen
    /// (time on the ball, top speed, changes of hands with it), against the others of his side.</summary>
    public static IEnumerable<string> Stars(Stats st, List<int>? ranks = null)
    {
        foreach (var side in st.Men.GroupBy(m => (m.Game, m.Side)))
        {
            var men = side.OrderByDescending(m => m.On).Take(8).ToList();
            foreach (var m in men) m.Top = DriveKickProbe.Stats.Q(m.V, .95);
            foreach (var what in new Func<Seen, double>[] { m => m.Ball / m.On, m => m.Top, m => m.Moves / m.On })
            {
                double mean = men.Average(what), sd = Math.Max(1e-6, Math.Sqrt(men.Average(m => Math.Pow(what(m) - mean, 2))));
                foreach (var m in men) m.Score += (what(m) - mean) / sd;
            }
            var star = men.OrderByDescending(m => m.Who.Overall).ThenByDescending(m => m.Who.CurrentAbility).First();
            int Rank(Func<Seen, double> f) => men.Count(m => f(m) > f(star)) + 1;
            ranks?.Add(Rank(m => m.Score));
            yield return string.Create(CultureInfo.InvariantCulture, $"game {side.Key.Game} side {side.Key.Side}: {star.Who.Name} ({star.Who.PrimaryPosition}, {star.Who.CurrentAbility}): stands out {Rank(m => m.Score)} of {men.Count} | ball {star.Ball / star.On:P0} (rank {Rank(m => m.Ball / m.On)}, the others {men.Where(m => m != star).Average(m => m.Ball / m.On):P0}), top {star.Top:0.0} ({Rank(m => m.Top)}, {men.Where(m => m != star).Average(m => m.Top):0.0}), changes a minute {star.Moves / star.On * 60:0.0} ({Rank(m => m.Moves / m.On)})");
        }
    }

    /// <summary>The games the check is made on: the NBA (real clubs), college and the bottom of the US pyramid.</summary>
    public static IEnumerable<(string Level, Team H, Team A, Rules Rules)> Levels(int pairs = 2)
    {
        var s = Hardwood.Core.Season.GameSession.NewGame(2026, 1, savePath: null);
        Team T(string x) => s.League.Teams.First(t => t.Abbreviation == x);
        foreach (var (h, a) in new[] { ("OKC", "DEN"), ("SAS", "OKC"), ("LAL", "MIL"), ("DAL", "MIN") }.Take(pairs)) yield return ("NBA", T(h), T(a), Rules.Nba);
        var col = s.World.College!.Programs.OrderByDescending(t => t.Roster.OrderByDescending(p => p.Overall).Take(8).Average(p => (double)p.Overall)).ToList();
        for (int k = 0; k < pairs; k++) yield return ("college", col[10 + 40 * k], col[12 + 40 * k], Rules.College);
        var low = s.World.Competitions.Where(c => UsaPyramid.Level(c.Key) == 5).SelectMany(c => c.Clubs).ToList();
        for (int k = 0; k < pairs; k++) yield return ("tier 5", low[4 * k], low[4 * k + 1], Rules.Nba);
    }
}
