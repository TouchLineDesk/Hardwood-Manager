using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V10 (`claude/danny-pixel-match-view-dec25.md`, PV8): the big moments, drawn in the same building with the same people: a banner raised on opening night, the seniors honoured, a former star welcomed back, the fives
/// introduced, and the trophy after the last horn. The game waits while one is on (<see cref="PixelProgram"/> says what and when); the ten end on the spots the tip has them on, so play begins without a jump.
/// </summary>
public sealed partial class PixelMatch
{
    private PixelStage? _stage; private readonly uint[] _bright = new uint[PixelArena.W * PixelArena.H]; private double _shownAt;
    /// <summary>The moment on the floor now, or null (tests read it).</summary>
    public PixelStage? Stage => _stage;
    /// <summary>Where the camera looks while one is on (art pixels along the picture).</summary>
    public double? Focus => _stage is { } s ? PixelArena.Sx(s.Focus(_shownAt)) : null;

    private void LeaveStage() { if (_stage == null) return; _stage = null; _benches.Out.Clear(); _side.CoachOut[0] = _side.CoachOut[1] = false; }

    private const double Row = 3.5; /// <summary>In front of his own bench, each in the order along the floor the tip has them in (so nobody crosses the others to get there).</summary>
    private static Spot RowOf(bool home, int rank) => new((home ? 62 : 14) + rank * 5, Row);
    private Spot SeatOf(Player p, bool home) => new((_benches.SeatOf(p, home) - PixelArena.X0) / (double)PixelArena.FootX, -1.5);

    // ---------------------------------------------------------------- who goes where
    private PixelStage Build(PixelProgram p, ChoreoFrame f)
    {
        _side.TrainerOut[0] = _side.TrainerOut[1] = false; var s = new PixelStage(p, f.Who.ToArray()); var ten = new PixelStage.Actor[10]; var waits = new double[10]; bool split = p.Night.Shared; var rank = Enumerable.Range(0, 10).Select(i => Enumerable.Range(i / 5 * 5, 5).Count(j => f.Players[j].X < f.Players[i].X || f.Players[j].X == f.Players[i].X && j < i)).ToArray();
        for (int i = 0; i < 10; i++) { bool home = i < 5; s.Cast.Add(ten[i] = new(p.Pregame ? RowOf(home, rank[i]) : f.Players[i]) { Art = Of(f.Who[i], home).Art, Who = f.Who[i], Slot = i, Home = home }); }
        PixelStage.Actor Extra(Player who, bool home, double comes, double goes, PixelStage.Prop holds = PixelStage.Prop.None) { var a = new PixelStage.Actor(SeatOf(who, home)) { Art = Of(who, home).Art, Who = who, Home = home, Comes = comes, Goes = goes, Holds = holds }; s.Cast.Add(a); _benches.Out.Add(who); return a; }
        bool tunnel = p.Pregame && Tunnel.Open && !split && p.First is MomentKind.Banner or MomentKind.Lineups && (p.First == MomentKind.Banner || p.OneByOne); if (tunnel) for (int i = 0; i < 5; i++) ten[i] = FromTheTunnel(s, i);
        foreach (var part in p.Parts)
        {
            double t = part.From, end = part.To;
            switch (part.Kind)
            {
                case MomentKind.Banner:
                    // The home five stand in a line under it with their backs to us and watch it go up; the visitors look on from their bench.
                    for (int i = 0; i < 5; i++) { double there = tunnel ? Out(s, ten[i], t + 0.1 + (4 - rank[i]) * 0.32, new(37 + rank[i] * 5, 25)) : ten[i].Go(t + 0.05 * i, new(37 + rank[i] * 5, 25), 15); ten[i].Looks.Add((there, 0, -1)); ten[i].Does.Add((t + 4.2 + i * 0.07, t + 6.2, Act.Cheer, 0)); }
                    s.House.AddRange(new[] { (t, 0.0), (t + 0.9, 0.85), (end - 1, 0.85), (end, 0.0) }); s.Pools.Add(new(t + 0.5, end - 0.6, _ => new(47, 11), 150));
                    foreach (var r in p.Night.Raise.Take(1)) s.Board.Add((t, end, r.Word)); s.Cheers.Add((t + 1.4, true, 0.75)); s.Cheers.Add((t + 3, true, 1.35)); s.Confetti = t + 3; break;
                case MomentKind.Seniors:
                {
                    var them = p.Night.Seniors; double gap = Math.Min(8, 46.0 / Math.Max(1, them.Count)), x0 = 47 - (them.Count - 1) * gap / 2; s.House.AddRange(new[] { (t, 0.0), (t + 0.8, 0.6), (end - 0.7, 0.6), (end, 0.0) }); s.Board.Add((t, end, "THANK YOU SENIORS"));
                    for (int i = 0; i < them.Count; i++)
                    {
                        // (The first named stands nearest the bench, so he is there first.) A senior who starts leaves his place in the ten for the while of it.
                        int slot = Array.IndexOf(s.Five, them[i], 0, 5); var spot = new Spot(x0 + (them.Count - 1 - i) * gap, 23); double sets = t + 0.1 + i * 0.12;
                        var a = new PixelStage.Actor(slot >= 0 ? ten[slot].Place(t) : SeatOf(them[i], true)) { Art = Of(them[i], true).Art, Who = them[i], Home = true, Comes = t, Goes = end, Holds = PixelStage.Prop.Frame }; s.Cast.Add(a); double there = a.Go(sets, spot, 16);
                        if (slot >= 0) { ten[slot].Go(t, spot, 1000); ten[slot].Gone.Add((t, end)); waits[slot] = end; } else { _benches.Out.Add(them[i]); a.Goes = double.MaxValue; a.GoBy(end - 1.2, Math.Min(p.Length - 0.05, end + 3), SeatOf(them[i], true)); }
                        var card = p.Cards.First(c => c.Who == them[i] && c.From >= t && c.To <= end + 0.01); s.Pools.Add(new(card.From, card.To, _ => spot, 26)); s.Cheers.Add((card.From, true, 1)); if (!split) s.Cheers.Add((card.From, false, 0.35));
                    }
                    break;
                }
                case MomentKind.Return when p.Night.Back is { } back:
                {
                    int slot = Array.IndexOf(s.Five, back.Who, 5, 5); var spot = new Spot(43, 21); var a = slot >= 0 ? ten[slot] : Extra(back.Who, false, double.MinValue, double.MaxValue); double far = slot < 0 ? spot.DistanceTo(SeatOf(back.Who, false)) : 0;
                    // Run 588: from a chair at the far end he comes on quicker and leaves sooner (he was still arriving when it was time to go, and ran back at 31 ft/s).
                    double there = a.Go(t + 0.1, spot, Math.Max(9, far * 1.25 / 3));
                    double by = Math.Min(p.Length - 0.05, end + 3), off = Math.Min(end - 0.8, by - far / 15);
                    a.Does.Add((there + 0.2, there + 1.7, Act.Signal, 0)); a.Does.Add((there + 2.3, off + 0.3, Act.Cheer, 0)); if (slot < 0) a.GoBy(off, by, SeatOf(back.Who, false));
                    for (int i = 0; i < 5; i++) ten[i].Looks.Add((t, -1, 0.4)); s.House.AddRange(new[] { (t, 0.0), (t + 0.7, 0.7), (end - 0.6, 0.7), (end, 0.0) }); s.Pools.Add(new(t + 0.2, end - 0.2, a.Place, 28)); s.Board.Add((t, end, "WELCOME BACK")); s.Cheers.Add((t + 0.8, true, 1.2)); s.Cheers.Add((t + 2.6, true, 1.2)); s.Cheers.Add((t + 1, false, 0.8)); break;
                }
                case MomentKind.Lineups when p.OneByOne:
                {
                    double dark = t + (split ? 0.1 : tunnel ? 1.7 : 2.4); s.House.AddRange(new[] { (dark, 0.0), (dark + 0.5, 0.9), (end - 0.5, 0.9), (end, 0.0) }); s.Board.Add((t, end, PixelFont.Plain(split ? p.Prize.Length > 0 ? p.Prize : "STARTING FIVES" : p.Night.HomeName)));
                    // The visitors first, together and with the lights up.
                    if (!split) { for (int i = 5; i < 10; i++) { double there = ten[i].Go(t + 0.1 + (i - 5) * 0.16, new(22 + rank[i] * 4.6, 21), 14); ten[i].Does.Add((there, there + 0.7, Act.Signal, 0)); } s.Cheers.Add((t + 0.3, false, 1.1)); }
                    foreach (var c in p.Cards.Where(c => c.From >= t && c.From < end))
                    {
                        var a = ten[c.Slot]; bool home = c.Slot < 5; int k = c.Slot % 5; var spot = new Spot((home ? 53.6 : 22) + rank[c.Slot] * 4.6, 21); double there = tunnel && home ? Out(s, a, c.From - 1.1 - 0.17 * k, spot) : a.Go(c.From - 0.35, spot, 21);
                        a.Does.Add((there, Math.Max(there + 0.4, c.To + 0.1), k % 2 == 0 ? Act.Cheer : Act.Signal, k % 2 == 0 ? 5 : 0)); s.Pools.Add(new(c.From - (tunnel && home ? 0.7 : 0.3), c.To - 0.25, a.Place, 26)); s.Cheers.Add((c.From + 0.1, home, 1.25));
                    }
                    if (split) s.Pools.Insert(0, new(dark, p.Cards[0].From - 0.3, _ => new(31, 21), 60)); for (int i = 0; i < 5; i++) { ten[i].Does.Add((end - 0.4, end + 0.2, Act.Cheer, 4)); }
                    break;
                }
                case MomentKind.Lineups:
                    s.House.AddRange(new[] { (t, 0.0), (t + 0.4, 0.75), (end - 0.4, 0.75), (end, 0.0) }); s.Board.Add((t, end, PixelFont.Plain(p.Night.HomeName))); s.Pools.Add(new(t + 0.1, end - 0.2, _ => new(57, 22), 96)); s.Cheers.Add((t + 0.3, true, 1.3));
                    for (int i = 0; i < 5; i++) { double there = ten[i].Go(t + 0.05 + i * 0.12, new(45 + rank[i] * 6, 22), 17); ten[i].Does.Add((there + 0.1, end - 0.3, Act.Cheer, 5)); } break;
                case MomentKind.Trophy: Trophy(s, ten, f, t, end); break;
                case MomentKind.Handshake: Handshakes(s, ten, f, t, end); break;
                case MomentKind.Podium: Podium(s, ten, t, end); break;
                case MomentKind.Mob: Mob(s, ten, f, t, end); break;
                case MomentKind.Star: s.House.AddRange(new[] { (t, 0.0), (t + 0.5, 0.6) }); s.Board.Add((t, end + 1, "PLAYER OF THE GAME")); if (p.Star is { } best) s.Cheers.Add((t + 0.2, best.Home, 1.2)); break;
            }
        }
        ToTheirSeats(s, p);
        // The ten to the centre circle, where the tip has them.
        if (p.Pregame) for (int i = 0; i < 10; i++) ten[i].GoBy(Math.Max(waits[i], p.Parts[^1].To - (p.OneByOne && p.First == MomentKind.Lineups ? 0 : i < 5 && p.Parts[^1].Kind == MomentKind.Lineups ? 0.2 : 1.2)), p.Length - 0.05, f.Players[i]);
        return s;
    }

    // ---- visual run V22: out of the tunnel
    /// <summary>One of the home five in the dark of the tunnel, until it is his turn.</summary>
    private PixelStage.Actor FromTheTunnel(PixelStage s, int i) { var old = s.Cast[i]; return s.Cast[i] = new(PixelTunnel.Inside) { Art = old.Art, Who = old.Who, Slot = i, Home = true, Comes = double.MaxValue }; }
    /// <summary>He comes through the smoke with his hands out to the people over the way, round the corner of the stand and on to the floor.</summary>
    private static double Out(PixelStage s, PixelStage.Actor a, double at, Spot spot) { a.Comes = at; s.Jets.Add(at); s.Jets.Sort(); a.Does.Add((at, at + 0.42, Act.Five, 0)); return a.Run(at, 26, PixelTunnel.Corner, spot); }

    /// <summary>The winners run together at half court; a man from the league brings the cup from the table; the captain, or the best of them, lifts it, then the coach, then the man beside them. The losers walk off.</summary>
    private void Trophy(PixelStage s, PixelStage.Actor[] ten, ChoreoFrame f, double t, double end)
    {
        bool home = s.Program.HomeWon; int side = home ? 0 : 1, first = home ? 0 : 5; string prize = PixelFont.Plain(s.Program.Prize);
        for (int i = 0; i < 5; i++) { var l = ten[5 - first + i]; double off = l.Go(t + 0.2 + i * 0.2, new(home ? 27 - i * 4 : 67 + i * 4, -1.5), 5.5); l.Goes = off; l.Looks.Add((off, 0, -1)); }
        var five = Enumerable.Range(first, 5).Select(i => ten[i]).ToList(); bool Fit(PixelStage.Actor a) => !People.Hurt.ContainsKey(a.Who!); var captain = five.FirstOrDefault(a => Fit(a) && People.Captains.Contains(a.Who!.Id)) ?? five.OrderByDescending(Fit).ThenByDescending(a => a.Who!.CurrentAbility).ThenBy(a => a.Who!.Id).First();
        var front = five.Where(a => a != captain).OrderByDescending(Fit).ToList(); double[] xs = { 52.5, 36.5, 57.5, 31.5 }; captain.Go(t + 0.1, new(47, 27), 14);
        for (int i = 0; i < 4; i++) Joy(front[i], front[i].Go(t + 0.1 + i * 0.1, new(xs[i], 27.5 - i / 2 * 0.9), 14), i);
        // The rest of the squad behind them, from the bench.
        var bench = (f.Script?.Input is { Dressed: { } all, HomeDressed: { } ours } ? all.Where(q => ours.Contains(q) == home && Array.IndexOf(s.Five, q) < 0).OrderByDescending(q => q.CurrentAbility).ThenBy(q => q.Id).Take(8) : Enumerable.Empty<Player>()).ToList();
        for (int i = 0; i < bench.Count; i++) { var a = OffTheBench(s, bench[i], home); Joy(a, a.Go(t + 0.15 + i * 0.12, new(29.5 + (i % 2 == 0 ? i / 2 : bench.Count - 1 - i / 2) * (35.0 / Math.Max(1, bench.Count - 1)), 21.5), 15), i + 5); }
        var coach = new PixelStage.Actor(new((side == 0 ? PixelSideline.TableLeft + PixelSideline.TableWide + 14 : PixelSideline.TableLeft - 14) / 6.0 - PixelArena.X0 / 6.0, -1.7)) { Art = _side.CoachOf(side), Home = home }; s.Cast.Add(coach); _side.CoachOut[side] = true; coach.Go(t + 0.6, new(41.7, 27.3), 8);
        var man = new PixelStage.Actor(new(47, -1.5)) { Art = _giver ??= new PixelMan(PixelLook(_arena.House.Seed), new PixelKit(Hex("#1F2A44"), Hex("#C9A24A"), PixelHead.Ink, Suit: true, Shorts: Hex("#1F2A44")), -1) }; s.Cast.Add(man);
        // Through the gap behind them, round to the captain's hand, and away again.
        man.Go(t + 0.9, new(47, 24.4), 11); double give = Math.Max(t + 3.6, man.Go(0, new(47, 24.4))); man.Goes = man.Go(give + 0.4, new(52, -1.5), 12);
        s.Prize.Add((t, man, false)); s.Prize.Add((give, captain, true)); s.Prize.Add((give + 3.8, coach, true)); s.Prize.Add((give + 6.9, front[0], true)); s.Prize.Add((give + 9.3, captain, true));
        s.Confetti = give + 0.2; s.Board.Add((t, end, PixelFont.Width(prize, true) < 260 ? prize : "CHAMPIONS")); s.House.AddRange(new[] { (t, 0.0), (t + 1.2, 0.42) }); s.Pools.Add(new(t + 0.3, end + 1, _ => new(47, 25), 150));
        for (double at = t; at < end; at += 1.1) s.Cheers.Add((at, home, 1.05)); foreach (double at in new[] { give, give + 3.8, give + 6.9 }) s.Cheers.Add((at, home, 1.5));
        if (_n(s) is { Split: true }) return; if (!home) s.Cheers.RemoveAll(c => c.Home);

        void Joy(PixelStage.Actor a, double there, int i) { for (double at = there + i % 3 * 0.2; at < end; at += 2.4 + i % 4 * 0.3) a.Does.Add((at, at + 1.3 + i % 2 * 0.5, i % 5 == 4 || !Fit(a) ? Act.Signal : Act.Cheer, i % 3 == 2 || !Fit(a) ? 0 : 6)); }   // (a hurt man waves)
        static ArenaNight _n(PixelStage s) => s.Program.Night;
    }
    private PixelMan? _giver;
    private static Core.Portraits.PlayerLook PixelLook(int seed) => Core.Portraits.PlayerLook.Of(9_400_000 + seed % 7919, Ethnicity.Caucasian, 58, 181, 84) with { Gear = 0, Dye = -1, DyedTips = false, Extras = 1 };

    // ---------------------------------------------------------------- the picture
    /// <summary>Draws a big moment at a time of its own; <paramref name="f"/> is the game's frame as it waits (before the tip) or stands (after the horn).</summary>
    public PixelCanvas Draw(ChoreoFrame f, PixelProgram p, double at)
    {
        var to = Frame; var a = _arena; at = Math.Clamp(at, 0, p.Length);
        if (_stage is not { } s || s.Program != p || !s.Five.SequenceEqual(f.Who)) { LeaveStage(); if (!ReferenceEquals(_beats?.Script, f.Script) && f.Script != null) { _beats = new PixelBeats(f.Script); NewTrip(f); } _benches.Draw(to, f, People, _been, _lastOn, _joy, !p.Pregame, RealClock); _stage = s = Build(p, f); _shownAt = at; }
        double dt = Math.Clamp(at - _shownAt, 0, 0.25); _shownAt = at; Clock += dt; double clock = RealClock + at; var joy = new[] { s.JoyOf(true, at), s.JoyOf(false, at) }; string says = ""; foreach (var b in s.Board) if (at >= b.From && at < b.To) says = b.Says;

        // The building and everybody in it, then the lights go down on all of that, then the men the moment is about.
        Array.Copy(a.Still.Px, to.Px, to.Px.Length); Crowd.Draw(to, false, joy, _none, clock); Guests.Draw(to, joy, clock); a.Hall.Screen(to, f.HomeScore, f.AwayScore, f.Clock, says, clock); PixelNight.Lights(to, a.House.Night?.Theme, clock);
        foreach (var flag in a.Flags) flag.Draw(to, joy[flag.Home ? 0 : 1], clock); foreach (var ph in _photographers) ph.Draw(to, 0, 0, 0, 0, clock);
        foreach (var sign in a.Signs) if (sign.Up(joy[sign.Home ? 0 : 1], clock, a.Signs.Count / 2)) sign.Draw(to, joy[sign.Home ? 0 : 1], clock);
        _side.Far(to, f, joy, _none, says, clock); _benches.Draw(to, f, People, _been, _lastOn, joy, !p.Pregame, clock); Table(to); _side.Coaches(to, f, joy, _none, clock);
        Hoop(to, false, f); Hoop(to, true, f); Net(to, false, f); Net(to, true, f); _side.Near(to, f, joy, p.First != MomentKind.Return, clock); Crowd.Draw(to, true, joy, _none, clock);
        double down = s.Down(at); Tunnel.Draw(to, joy[0], s.Jets.Count > 0 && at < s.Jets[^1] + 2 ? 1 : 0, 0, clock); Lights(to, s, at, down); if (s.Jets.Count > 0) Tunnel.Show(to, s.Jets, at, down); if (down > 0.3) Phones(to, clock, down);

        bool OnFloor(int x, int y) => x >= PixelArena.X0 && x < PixelArena.X0 + PixelArena.CourtW && y > PixelArena.Y0 && y < PixelArena.Y0 + PixelArena.CourtH;
        if (at > s.Confetti) Paper(to, s, at, true);
        var storm = p.Pregame ? new() : Crowd.Runners().OrderBy(r => r.Y).ThenBy(r => r.What).ToList(); int next = 0; var props = s.Props.OrderBy(q => q.Y).ToList(); int prop = 0;   // (visual run V19: the students who ran on, among the men)
        foreach (var m in s.Cast.Where(m => m.On(at) && !m.Gone.Any(g => at >= g.From && at < g.To)).Select(m => (M: m, At: m.Place(at))).OrderBy(x => x.At.Y).ThenBy(x => x.M.Slot))
        {
            var (man, spot) = m; double x = PixelArena.Sx(spot.X), y = PixelArena.Sy(spot.Y), step = man.Up?.Invoke(at) ?? 0; while (prop < props.Count && props[prop].Y < spot.Y) props[prop++].Draw(to, at); while (next < storm.Count && storm[next].Y < y) Crowd.Runner(to, storm[next++].What, clock); var (vx, vy) = man.Speed(at); double v = Math.Sqrt(vx * vx + vy * vy); (double X, double Y) face = (0, 1); foreach (var l in man.Looks) if (at >= l.T) face = (l.X, l.Y);
            if (v > 1.5) face = Math.Abs(vx * PixelArena.FootX) > Math.Abs(vy * PixelArena.FootY) * 0.8 ? (Math.Sign(vx), 0.2) : (vx * 0.05, Math.Sign(vy)); var act = Act.Idle; double hop = 0;
            foreach (var d in man.Does) if (v < 7 || d.Act is Act.Slap or Act.Five || d.Hop < 0) if (at >= d.From && at < d.To) { act = d.Act; hop = d.Hop > 0 ? Math.Abs(Math.Sin((at - d.From) * 7.5)) * d.Hop : 0; }
            (double, double)? hands = null; int prize = Holding(s, at); bool his = prize >= 0 && s.Prize[prize].Who == man;
            if (his) { var h = Lift(s, prize, at); (act, hop, hands) = (Act.Hold, 0, (s.Prize[prize].High ? 0 : 8, -h)); } else if (man.Holds == PixelStage.Prop.Frame) (act, hop, hands) = (Act.Hold, 0, (0, -man.Art.WaistAt - 1));
            bool lit = down < 0.05 || s.Pools.Any(q => at >= q.From - 0.1 && at < q.To && Inside(q, at, spot)); y -= step; Shadow(to, x, y, 7 - Math.Min(3, hop / 5)); man.Gait.Step(x, y + step, vx, vy, 0, 0, face.X, face.Y, PixelMan.StandWide(act), false, hop > 1, dt);
            man.Art.Glow = 0; man.Art.Draw(to, x, y, new Pose(act, 0, hop, 0, Math.Clamp(v / 11, 0, 1), face.X, face.Y, hands, man.Gait) { Points = act == Act.Slap ? (0, man.Home ? 1 : -1) : act == Act.Five ? (at * 5 % 2 < 1 ? 1 : -1, -0.6) : null }, Clock, lit ? 1 : 1 - 0.55 * down); if (lit && step < 1) man.Art.Reflect(to, x, y, hop, OnFloor); if (man.Medal is { } medal && at >= medal.From && v < 1.5) Hang(to, R(x), R(y - hop), man.Art, medal.Metal, medal.Ribbon);
            if (man.Holds == PixelStage.Prop.Frame) Framed(to, R(x), R(y) - man.Art.WaistAt + 5, man);
            if (his) Cup(to, s, prize, at);
        }
        while (next < storm.Count) Crowd.Runner(to, storm[next++].What, clock); while (prop < props.Count) props[prop++].Draw(to, at);
        foreach (var part in p.Parts) if (part.Kind == MomentKind.Banner && at >= part.From && at < part.To) Cloths(to, p.Night, at - part.From);
        if (at > s.Confetti) Paper(to, s, at, false);
        if (p.CardAt(at) is { } card && s.Cast.LastOrDefault(m => m.Who == card.Who && m.On(at) && !m.Gone.Any(g => at >= g.From && at < g.To)) is { } named) Plate(to, card, named.Place(s.Jets.Count > 0 && card.Slot is >= 0 and < 5 ? card.To + 3 : at));
        if (p.First == MomentKind.Podium) Captions(to, at - p.Main.From); else if (p.Prize.Length > 0) Title(to, PixelFont.Plain(p.Prize), p.HomeWon ? p.Night.HomeName : p.Night.AwayName, at - p.Main.From);
        if (p.At(at) is { Kind: MomentKind.Versus or MomentKind.Star } full) { if (full.Kind == MomentKind.Versus) FaceToFace(to, p, at - full.From, full.To - full.From); else BestMan(to, p, at - full.From, f); }
        // (It comes up out of the dark: the men were somewhere else a moment ago.)
        if (p.Pregame && at < 0.4) { double k = at / 0.4; for (int i = 0; i < to.Px.Length; i++) to.Px[i] = Mul(to.Px[i], k); }
        BallAt = (PixelArena.Sx(s.Focus(at)), PixelArena.Sy(25)); return to;
    }
    private static readonly double[] _none = new double[2];

    private static bool Inside(PixelStage.Pool q, double t, Spot at) { var c = q.At(t); double dx = (at.X - c.X) * PixelArena.FootX / q.Wide, dy = (at.Y - c.Y) * PixelArena.FootY / (q.Wide * 0.45); return dx * dx + dy * dy < 1.3; }

    /// <summary>The house at a part of its light, and the pools on the floor at all of theirs, each with its beam from the roof.</summary>
    private void Lights(PixelCanvas c, PixelStage s, double t, double down)
    {
        if (down <= 0.01) return; int k = (int)(256 * (1 - 0.7 * down)); var px = c.Px; Array.Copy(px, _bright, px.Length);
        for (int i = 0; i < px.Length; i++) { uint p = px[i]; px[i] = 0xFF000000 | ((p & 0xFF00FF) * (uint)k >> 8 & 0xFF00FF) | ((p & 0xFF00) * (uint)k >> 8 & 0xFF00); }
        foreach (var q in s.Pools)
        {
            if (t < q.From || t >= q.To) continue; double on = Math.Clamp(Math.Min(t - q.From, q.To - t) / 0.15, 0, 1); var at = q.At(t); double cx = PixelArena.Sx(at.X), cy = PixelArena.Sy(at.Y), rx = q.Wide, ry = q.Wide * 0.45;
            // The beam, a faint cone from over the far stands.
            if (q.Wide < 60) for (int y = 0; y < cy; y++) { double u = y / cy, w = 3 + (rx - 3) * u, mid = cx + (1 - u) * (cx < PixelArena.W / 2.0 ? 90 : -90); for (int x = R(mid - w); x <= mid + w; x++) if ((uint)x < (uint)c.W) c.Px[y * c.W + x] = Mix(c.Px[y * c.W + x], 0xFFFFF4DC, 0.13 * on); }
            for (int y = Math.Max(0, R(cy - ry)); y <= Math.Min(c.H - 1, cy + ry); y++) for (int x = Math.Max(0, R(cx - rx)); x <= Math.Min(c.W - 1, cx + rx); x++)
            {
                double dx = (x - cx) / rx, dy = (y - cy) / ry, d = dx * dx + dy * dy; if (d >= 1) continue; int i = y * c.W + x; double g = d < 0.72 ? 1 : (1 - d) / 0.28; c.Px[i] = Mix(c.Px[i], q.Wide < 60 ? Mix(_bright[i], 0xFFFFF4DC, 0.16) : _bright[i], g * on);
            }
        }
    }

    /// <summary>Phone lights in the dark stands.</summary>
    private void Phones(PixelCanvas c, double clock, double down)
    {
        foreach (var fan in _arena.Fans) if (!fan.Gone && fan.Lot < 16 * down && Math.Sin(clock * 1.7 + fan.Lot * 2.3 + fan.X) > -0.7) { int x = fan.X + (fan.Lot % 2 == 0 ? 6 : -7), y = fan.Y - PixelFan.Foot + 6; c.Rect(x - 1, y, 3, 1, 0xFFA9D4FF); c.Rect(x, y - 1, 1, 3, 0xFFA9D4FF); c.Set(x, y, 0xFFFFFFFF); }
    }

    // ---- the words
    private static void Outlined(PixelCanvas c, string s, int mid, int y, uint col, bool big, int k)
    {
        int x = Math.Clamp(mid - PixelFont.Width(s, big, k) / 2, 4, Math.Max(4, PixelArena.W - 4 - PixelFont.Width(s, big, k)));
        for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= k; dy++) PixelFont.Draw(c, s, x + dx, y + dy, PixelHead.Ink, big, k); PixelFont.Draw(c, s, x, y, col, big, k);
    }
    /// <summary>His plate, on the floor in front of him.</summary>
    private void Plate(PixelCanvas c, PixelProgram.Card card, Spot at)
    {
        string name = PixelFont.Plain(card.Big); int k = PixelFont.Width(name, true, 3) <= 230 ? 3 : 2, x = R(PixelArena.Sx(Math.Clamp(at.X, 24, 70))), y = R(PixelArena.Sy(at.Y)) + 16;
        Outlined(c, PixelFont.Plain(card.Small), x, y, Hex("#FFD35C"), true, 1); Outlined(c, name, x, y + 12, PixelHead.White, true, k); if (card.Under.Length > 0) Outlined(c, PixelFont.Plain(card.Under), x, y + 16 + 7 * k, Hex("#FFD35C"), true, 1);
    }
    private static void Title(PixelCanvas c, string prize, string who, double t)
    {
        if (t < 1.4) return; int k = PixelFont.Width(prize, true, 3) <= 380 ? 3 : PixelFont.Width(prize, true, 2) <= 400 ? 2 : 1, y = R(PixelArena.Sy(35.5)), mid = PixelArena.W / 2; string side = PixelFont.Plain(who);
        Outlined(c, side, mid, y, PixelHead.White, true, 2); Outlined(c, prize, mid, y + 21, Hex("#FFD35C"), true, k);
    }

    // ---- the things
    /// <summary>The banners of last season, let down from the roof as they rise from the floor: they hang a few seconds for everybody to read, then go up out of the picture. Nothing stays behind.</summary>
    private void Cloths(PixelCanvas c, ArenaNight n, double t)
    {
        const int deep = 88, hold = 70, floor = 164; int count = n.Raise.Count, each = count == 1 ? 132 : 126; double rise = Ease((t - 0.7) / 1.9), gone = Ease((t - 5.4) / 1.3); if (t >= 6.75) return; int top = R(floor + (hold - floor) * rise - gone * (hold + deep + 14)), len = R(deep * Math.Clamp(rise * 1.25, 0, 1));
        for (int i = 0; i < count; i++)
        {
            var r = n.Raise[i]; int x = PixelArena.W / 2 - count * each / 2 + i * each + 4, w = each - 8; uint cloth = Hex(n.HomeColour), trim = Hex(n.HomeTrim), ink = PixelKit.InkOn(cloth), gold = PixelKit.Contrast(Hex("#F2C230"), cloth) >= 2.4 ? Hex("#F2C230") : ink;
            foreach (int rope in new[] { x + 8, x + w - 9 }) c.Rect(rope, 0, 1, Math.Max(0, top), Hex("#8E93AE"));
            c.Rect(x - 3, top - 4, w + 6, 5, PixelHead.Ink); c.Rect(x - 2, top - 3, w + 4, 3, Hex("#C9A24A")); if (len < 3) continue;
            for (int j = 0; j < len; j++)
            {
                // (A swallow's tail at the foot, and folds that run down it as it moves.)
                int cut = j > deep - 12 ? j - (deep - 12) : 0; for (int q = -1; q <= w; q++)
                {
                    int from = Math.Abs(q - w / 2); if (cut > 0 && from < cut * w / 24.0) continue; bool edge = q < 0 || q == w || j == deep - 1 || cut > 0 && from < (cut + 1) * w / 24.0 + 1; double fold = Math.Sin(q * 0.16 + j * 0.02 + t * 1.6); uint k = edge ? PixelHead.Ink : q < 3 || q >= w - 3 || j < 3 ? trim : cloth; c.Set(x + q, top + j, edge ? k : fold < -0.75 ? Mul(k, 0.88) : fold > 0.85 ? Lit(k, 0.07) : k);
                }
            }
            void Say(string s, int y, uint col, int big) { s = PixelFont.Plain(s); int k = big; while (k > 1 && PixelFont.Width(s, true, k) > w - 12) k--; bool tall = PixelFont.Width(s, true, k) <= w - 8; if (y + PixelFont.Height(tall, k) < len) PixelFont.Draw(c, s, x + (w - PixelFont.Width(s, tall, k)) / 2, top + y, col, tall, k); }
            Say(r.Event, 8, ink, 2); Say(r.Word, 25, gold, 2); if (len > 66) { var cup = PixelNight.Prize; c.Blit(cup, x + w / 2 - cup.W / 2, top + 41); } Say(r.Season, 67, ink, 1);
        }
    }
    private static double Ease(double u) { u = Math.Clamp(u, 0, 1); return u * u * (3 - 2 * u); }

    /// <summary>His shirt in a frame, and flowers in the crook of his arm.</summary>
    private void Framed(PixelCanvas c, int x, int y, PixelStage.Actor man)
    {
        var kit = _home; int l = x - 9, top = y - 8; c.Rect(l - 1, top - 1, 20, 19, PixelHead.Ink); c.Rect(l, top, 18, 17, Hex("#C9A24A")); c.Rect(l + 1, top + 1, 16, 15, Hex("#8A6420")); c.Rect(l + 2, top + 2, 14, 13, Luma(kit.Shirt) > 0.6 ? Hex("#39415A") : Hex("#EDE7DA"));
        c.Rect(l + 4, top + 4, 10, 10, kit.Shirt); c.Rect(l + 3, top + 4, 1, 4, kit.Shirt); c.Rect(l + 14, top + 4, 1, 4, kit.Shirt); c.Rect(l + 7, top + 4, 4, 1, kit.Trim); c.Rect(l + 4, top + 13, 10, 1, kit.Trim); string n = man.Art.Number; PixelFont.Draw(c, n, x - PixelFont.Width(n) / 2, top + 6, kit.Number);
        // Flowers.
        int fx = x + 12, fy = y - 7; c.Line(fx - 2, fy + 10, fx, fy, Hex("#3F8A4A"), 2); c.Line(fx + 1, fy + 10, fx + 3, fy + 1, Hex("#2F6E3A"), 1); c.Rect(fx - 3, fy + 5, 6, 5, PixelHead.White); c.Rect(fx - 3, fy + 8, 6, 1, kit.Trim); uint[] bloom = { Hex("#FF6FB0"), Hex("#FFD35C"), Hex("#E2374F"), PixelHead.White, Hex("#FF8A5C") };
        for (int i = 0; i < 5; i++) { int bx = fx - 4 + i * 2, by = fy - 1 - (i % 2 == 0 ? 0 : 3); c.Rect(bx - 1, by - 1, 4, 4, PixelHead.Ink); c.Rect(bx, by, 2, 2, bloom[i]); }
    }

    /// <summary>Who has the cup now, by his place in the list; −1: it is on the table.</summary>
    private static int Holding(PixelStage s, double t) { int at = -1; for (int i = 0; i < s.Prize.Count; i++) if (t >= s.Prize[i].From) at = i; return at; }
    /// <summary>How high it is held: at the waist, or up over his head and pumped.</summary>
    private static double Lift(PixelStage s, int i, double t) { var (from, who, high) = s.Prize[i]; if (!high) return who.Art.WaistAt + 4; double since = t - from, up = Ease((since - 0.35) / 0.35); return who.Art.WaistAt + 6 + (who.Art.ReachAt - who.Art.WaistAt - 5) * up - (up >= 1 ? 3 * (0.5 + 0.5 * Math.Sin(since * 8)) : 0); }
    private static void Cup(PixelCanvas c, PixelStage s, int i, double t)
    {
        (double X, double Y) Of(int k) { var p = s.Prize[k].Who.Place(t); return (PixelArena.Sx(p.X) + (s.Prize[k].High ? 0 : 8), PixelArena.Sy(p.Y) - Lift(s, k, t)); }
        var at = Of(i); if (i > 0 && t - s.Prize[i].From is < 0.35 and var since) { var was = Of(i - 1); double u = Ease(since / 0.35); at = (was.X + (at.X - was.X) * u, was.Y + (at.Y - was.Y) * u); }
        var art = PixelNight.Prize; c.Blit(art, R(at.X) - art.W / 2, R(at.Y) - art.H + 3);
        if (Math.Sin(t * 5) > 0.6) { int x = R(at.X) - 6, y = R(at.Y) - art.H + 6; c.Rect(x - 2, y, 5, 1, PixelHead.White); c.Rect(x, y - 2, 1, 5, PixelHead.White); }
    }

    /// <summary>Paper in the winners' colours: what has landed on the floor, and what is still in the air over everything.</summary>
    private void Paper(PixelCanvas c, PixelStage s, double t, bool landed)
    {
        var n = s.Program.Night; bool home = s.Program.Pregame || s.Program.HomeWon; uint[] inks = { Hex(home ? n.HomeColour : n.AwayColour), Hex(home ? n.HomeTrim : n.AwayTrim), Hex("#F2C230"), PixelHead.White, Lit(Hex(home ? n.HomeColour : n.AwayColour), 0.35) };
        double age = t - s.Confetti; int most = s.Program.Pregame ? 160 : home || n.Split ? 1500 : 500;
        for (int i = 0; i < most; i++)
        {
            uint h = unchecked((uint)(i + 1) * 2654435761u); h ^= h >> 15; h = unchecked(h * 2246822519u); h ^= h >> 13; double x0 = h % 1000, y1 = PixelArena.Y0 - 6 + (h >> 10) % (PixelArena.CourtH + 12), wait = (h >> 5) % 1000 / 1000.0 * (s.Program.Pregame ? 1.6 : 7), fall = 62 + (h >> 18) % 46, y = (age - wait) * fall; if (age < wait) continue; uint ink = inks[h % (uint)inks.Length];
            if (y >= y1) { if (landed && !s.Program.Pregame && x0 > PixelArena.X0 - 30 && x0 < PixelArena.X0 + PixelArena.CourtW + 30) c.Rect((int)x0, (int)y1, 2, 1, Mul(ink, 0.92)); continue; }
            if (landed) continue; int x = R(x0 + Math.Sin(t * 2.6 + i) * 6), turn = (int)(t * 9 + i) % 3; c.Rect(x, (int)y, turn == 0 ? 3 : 2, turn == 1 ? 1 : 2, turn == 2 ? Mul(ink, 0.8) : ink);
        }
    }
}
