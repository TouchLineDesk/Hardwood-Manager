using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Desktop.Audio;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 559 (MV4, Danny's rules `danny-movement-rules-dec25`; hunt 117's H887): the ball never jumps, a dribble is a dribble, a screen is a body,
/// each man plays his own way, and the NBA, college and the bottom of the pyramid all pass the same checks.</summary>
public class Run559LiveBallTests
{
    private readonly ITestOutputHelper _out;
    public Run559LiveBallTests(ITestOutputHelper output) => _out = output;

    /// <summary>Before run 559 on these six games: the ball moved over 4 ft in a frame 62 (NBA), 56 (college) and 46 (tier 5) times a game, 60 ft at worst; the
    /// screener was still going at 3 to 4 ft/s as his screen was used, and the man it was set on touched him about half the time.</summary>
    [Fact]
    public void The_ball_never_jumps_and_screens_are_bodies_at_every_level()
    {
        var by = new Dictionary<string, LiveBallProbe.Stats>(); ulong seed = 3; int guards = 0, seen = 0;
        foreach (var (level, h, a, rules) in LiveBallProbe.Levels())
        {
            if (!by.TryGetValue(level, out var st)) by[level] = st = new();
            LiveBallProbe.Read(st, h, a, rules, seed++);
        }
        foreach (var (level, st) in by)
        {
            _out.WriteLine($"{level}: {st}");
            var ranks = new List<int>();
            foreach (var l in LiveBallProbe.Stars(st, ranks)) _out.WriteLine("   " + l);
            Assert.True(st.Jumps.Count == 0 && st.Farthest < 4, $"{level}: {string.Join("; ", st.Jumps.Select(j => $"{j.Key} {j.Value.Count}"))}, worst {st.Farthest:0.0} ft");
            Assert.True(st.Fast <= 15 * st.Games, $"{level}: {st.Fast} frames over 70 ft/s");
            Assert.Equal(0, st.Astray);
            Assert.True(st.Contact.Count >= 20 && st.Contact.Count(d => d < 2.4) >= 0.7 * st.Contact.Count, $"{level}: {st}");
            Assert.True(DriveKickProbe.Stats.Q(st.SetSpeed, .5) < 1.8, $"{level}: the screener at {DriveKickProbe.Stats.Q(st.SetSpeed, .5):0.0} ft/s");
            foreach (var side in st.Men.GroupBy(m => (m.Game, m.Side)))
            {
                var star = side.OrderByDescending(m => m.Who.Overall).First();
                if (star.Who.PrimaryPosition != Position.PG) continue;
                guards++; if (side.Count(m => m.Score > star.Score) == 0) seen++;
            }
        }
        // With names off, a star who runs the offence is the man the eye goes to.
        Assert.True(guards >= 3 && seen >= guards - 1, $"{seen} of {guards} star guards stand out most");
    }

    /// <summary>A man dribbles, changes hands on a bounce and picks it up once; the ball is on the floor at each bounce and mostly away from his defender; what
    /// is heard is what is drawn.</summary>
    [Fact]
    public void A_dribble_is_a_dribble()
    {
        int bounces = 0, up = 0, frames = 0, away = 0, changes = 0;
        var (h, a) = DriveKickProbe.MadeUp(3);
        DriveKickProbe.Play(h, a, Rules.Nba, 3, c =>
        {
            foreach (var b in c.Drawn!.Bounces.Where(b => b.T < c.Length))
            {
                bounces++; if (c.Sample(b.T).BallZ > 0.12) up++;
                if (b.Holder < 0) continue;
                // On the side away from the man on him.
                double t = b.T + 0.2; var f = c.Sample(Math.Min(t, c.Length)); if (f.Holder != b.Holder) continue;
                var me = f.Players[b.Holder]; var d = Enumerable.Range(b.Holder < 5 ? 5 : 0, 5).Select(k => f.Players[k]).OrderBy(p => p.DistanceTo(me)).First();
                if (d.DistanceTo(me) > 5 || Math.Abs(d.Y - me.Y) < 1) continue;
                frames++; if ((f.Ball.Y - me.Y) * (d.Y - me.Y) < 0) away++;
            }
            changes += c.Drawn.Changes.Sum();
            var heard = Reactions.Court(c, band: false).Where(q => q.Kind == Cue.Bounce).Select(q => q.T).ToList();
            foreach (var b in c.Drawn.Bounces.Where(b => b.T < c.Length)) Assert.Contains(heard, t => Math.Abs(t - b.T) < 1e-6);
        }, stoppages: true);
        _out.WriteLine($"{bounces} bounces, {up} off the floor; {changes} changes of hands; away from his man {away} of {frames}");
        Assert.True(bounces > 1200, $"{bounces} bounces");
        Assert.True(up <= bounces * 0.01, $"{up} of {bounces} bounces in the air");
        Assert.True(changes > 100, $"{changes} changes");
        Assert.True(away > frames * 0.6, $"away from his man {away} of {frames}");
    }

    /// <summary>Review: nobody runs with the ball in his hands (a hurried trip after a make was 50 ft without a bounce).</summary>
    [Fact]
    public void Nobody_travels()
    {
        double worst = 0; string where = "";
        foreach (int seed in new[] { 3, 7, 11, 14 })
        {
            var (h, a) = DriveKickProbe.MadeUp(seed);
            DriveKickProbe.Play(h, a, Rules.Nba, (ulong)seed, c =>
            {
                int has = -1; double ran = 0, from = 0; var beats = c.Drawn!.Bounces.Select(b => b.T).OrderBy(x => x).ToList();
                for (double t = 0.05; t < c.Length; t += 0.05)
                {
                    var f = c.Sample(t);
                    if (f.Holder != has || beats.Any(b => b > t - 0.05 && b <= t) || c.ClockAt(t - 0.05) - c.ClockAt(t) < 1e-6) { has = f.Holder; ran = 0; from = t; continue; }
                    if (has < 0) continue;
                    ran += c.PositionOf(has, t).DistanceTo(c.PositionOf(has, t - 0.05));
                    if (ran > worst) { worst = ran; where = $"seed {seed} trip {c.Input.Index}, from {from:0.0} to {t:0.0}"; }
                }
            }, stoppages: true);
        }
        _out.WriteLine($"farthest with the ball and no bounce {worst:0.0} ft ({where})");
        Assert.True(worst < 18, $"{worst:0.0} ft: {where}");
    }

    /// <summary>His own way of playing: a 19 for an 8 with the ball dribbles lower and quicker and changes hands more on the same trips; and a man who makes his
    /// own shot steps back for a mid-range one, another doesn't.</summary>
    [Fact]
    public void Each_man_plays_his_own_way()
    {
        var hands = new[] { Attr.BallHandling, Attr.Agility }; var craft = new[] { Attr.ShotCreation, Attr.Agility };
        double lo = 0, hi = 0; int n = 0, back8 = 0, back19 = 0;
        var (h, a) = DriveKickProbe.MadeUp(7);
        DriveKickProbe.Play(h, a, Rules.Nba, 7, c =>
        {
            if (c.Play == null || c.LastPlay) return;
            int s = (c.HomeOffense ? 0 : 5) + c.Play.Made.From; var man = c.Players[s];
            var roles = c.Players.ToDictionary(x => x, x => c.Input.RoleOf!(x));
            var input = c.Input with { RoleOf = x => roles[x] };
            T With<T>(Player p, Attr[] of, int v, Func<Choreography, T> read)
            {
                var kept = of.Select(x => p.Attributes[x]).ToArray(); foreach (var x in of) p.Attributes[x] = v;
                try { return read(PossessionChoreographer.Build(input)); } finally { for (int i = 0; i < of.Length; i++) p.Attributes[of[i]] = kept[i]; }
            }
            if (n < 60) { n++; lo += With(man, hands, 8, x => x.Drawn!.Changes[s]); hi += With(man, hands, 19, x => x.Drawn!.Changes[s]); }
            var shooter = c.Input.Events.FirstOrDefault(e => e.Kind != PlayKind.PeriodEnd) is { Kind: PlayKind.Shot, Zone: ShotZone.ShortMid or ShotZone.LongMid } e ? e.Actor : null;
            if (shooter == null) return;
            if (With(shooter, craft, 8, x => x.Play is SetPlay { StepsBack: true })) back8++;
            if (With(shooter, craft, 19, x => x.Play is SetPlay { StepsBack: true })) back19++;
        });
        _out.WriteLine($"{n} trips, 8 v 19: {lo / n:0.0} v {hi / n:0.0} changes of hands; stepped back {back8} v {back19}");
        Assert.True(hi > lo * 1.25, $"{lo} v {hi}");
        Assert.Equal(0, back8);
        Assert.True(back19 >= 3, $"{back19} step backs");
        h.Roster[0].Attributes[Attr.BallHandling] = 8; double slow = BallPath.Rhythm(h.Roster[0], 5), high = BallPath.High(h.Roster[0]);
        h.Roster[0].Attributes[Attr.BallHandling] = 19;
        Assert.True(BallPath.Rhythm(h.Roster[0], 5) < slow && BallPath.High(h.Roster[0]) < high);
    }
}
