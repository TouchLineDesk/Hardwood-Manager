using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V19 (`claude/danny-pixel-100-ideas-dec28.md`, 47, 49, 51, 94, 95): a jump into each other at the timeout after a run, a look at the man dunked on in a rivalry game, the handshakes after the horn, the title card before
/// a big night's tip and the player of the game's own card at the end. In play they are poses; the walks are the picture's own, when the game has nobody anywhere.
/// </summary>
public sealed partial class PixelMatch
{
    // ---------------------------------------------------------------- in play
    /// <summary>A man on his way faster than this (ft/s) has turned from the man he was looking at.</summary>
    private const double StareUnder = 11;
    private void Feud() { if (_beats != null && _arena.House.Night is { Rivalry: true }) PixelGestures.Stares(_beats); }
    private PixelBeats? _bumped;
    /// <summary>As the huddle forms: by then the page has said how the score stood when this trip began.</summary>
    private void Celebrate(ChoreoFrame f) { if (_beats is not { Script.HuddleAt: { } at } beats || ReferenceEquals(_bumped, beats) || f.Time < at - 0.2) return; _bumped = beats; PixelGestures.Bumps(beats, People.Run); }
    /// <summary>The two of them rock back from each other, then lean in at the top of their jump until their chests meet.</summary>
    private void Meet(ChoreoFrame f, Pose[] poses)
    {
        for (int i = 0; i < 10; i++) if (poses[i].Act == Act.Bump && _beats?.Of(i, f.Time) is { Act: Act.Bump, With: >= 0 } b)
        {
            double gap = (f.Players[b.With].X - f.Players[i].X) * PixelArena.FootX, since = f.Time - b.At, back = Math.Clamp(1 - Math.Abs(since + 0.3) / 0.22, 0, 1), after = Math.Clamp(1 - Math.Abs(since - 0.24) / 0.2, 0, 1), u = Math.Clamp(1 - Math.Abs(since) / 0.2, 0, 1); poses[i] = poses[i] with { Rock = Math.Sign(gap) * (Math.Clamp((Math.Abs(gap) - 8) / 2, 0.5, 5) * u - 3 * Math.Max(back, after)) };
        }
    }

    // ---------------------------------------------------------------- after the horn
    /// <summary>How long the two lines take to form, and how far apart the men in one stand (ft).</summary>
    public const double FormFor = 1.9, LineGap = 3.4;
    /// <summary>Both sides line up at half court and walk past each other with a hand out, the coaches last. A man who is hurt goes to his chair, and one from the bench has his place.</summary>
    private void Handshakes(PixelStage s, PixelStage.Actor[] ten, ChoreoFrame f, double t, double end)
    {
        var n = s.Program.Night; s.Board.Add((t, end, $"FINAL: {PixelFont.Plain(n.AwayCode)} {f.AwayScore}, {PixelFont.Plain(n.HomeCode)} {f.HomeScore}")); s.Cheers.Add((t, s.Program.HomeWon, 1.1)); double starts = t + FormFor, over = end - 0.3;
        for (int side = 0; side < 2; side++)
        {
            bool home = side == 0; int dir = home ? 1 : -1; var line = new List<PixelStage.Actor>();
            foreach (var a in ten.Where(a => a.Home == home)) if (People.Hurt.ContainsKey(a.Who!)) a.Goes = a.Go(t + 0.1, SeatOf(a.Who!, home), 6); else line.Add(a);
            // (Nearest the middle first, so nobody crosses another on the way there.)
            line = line.OrderBy(a => a.Place(t).X * dir).ThenBy(a => a.Slot).ToList();
            var bench = f.Script?.Input is { Dressed: { } all, HomeDressed: { } ours } ? all.Where(q => ours.Contains(q) == home && Array.IndexOf(s.Five, q) < 0 && !People.Hurt.ContainsKey(q) && !People.Carrying.ContainsKey(q)).OrderByDescending(q => q.CurrentAbility).ThenBy(q => q.Id).Take(5 - line.Count).ToList() : new();
            foreach (var q in bench) { var a = new PixelStage.Actor(SeatOf(q, home)) { Art = Of(q, home).Art, Who = q, Home = home }; s.Cast.Add(a); _benches.Out.Add(q); line.Add(a); }
            var coach = new PixelStage.Actor(new((home ? PixelSideline.TableLeft + PixelSideline.TableWide + 14 : PixelSideline.TableLeft - 14) / 6.0 - PixelArena.X0 / 6.0, -1.7)) { Art = _side.CoachOf(side), Home = home }; s.Cast.Add(coach); _side.CoachOut[side] = true; line.Add(coach);
            double row = home ? 22 : 26.5, far = 2 * 2.5 + 2 * 5 * LineGap + 3;   // (the far row is the home side's; the last of one goes by the last of the other)
            for (int i = 0; i < line.Count; i++)
            {
                double x = 47 + dir * (2.5 + i * LineGap); line[i].GoBy(t + 0.05 + i * 0.04, starts - 0.1, new(x, row), 24); line[i].Looks.Add((t, -dir, 0.1)); line[i].Walk(starts, over, new(x - dir * far / 2, row)); line[i].Does.Add((starts - 0.2, over, Act.Slap, 0)); line[i].Looks.Add((over, 0, 1));
            }
        }
    }

    // ---------------------------------------------------------------- the two cards
    private PixelCanvas? _split; private PixelProgram? _splitOf; private uint[]? _under;
    private readonly Dictionary<(Player, int), PixelCanvas> _faces = new();
    private PixelCanvas Face(Player p, bool home, int looks)
    {
        if (_faces.TryGetValue((p, looks), out var c)) return c; var look = _look(p); var kit = home ? _home : _away; return _faces[(p, looks)] = PixelPortrait.Draw(look, kit, _number(p).ToString(System.Globalization.CultureInfo.InvariantCulture), PixelMan.BandOf(look, kit), looks);
    }
    private static void Large(PixelCanvas to, PixelCanvas s, int x, int y, int k) { for (int j = 0; j < s.H; j++) for (int i = 0; i < s.W; i++) if (s.Px[j * s.W + i] is not 0 and var c) to.Rect(x + i * k, y + j * k, k, k, c); }
    private static readonly int[,] Weave = { { 0, 8, 2, 10 }, { 12, 4, 14, 6 }, { 3, 11, 1, 9 }, { 15, 7, 13, 5 } };
    /// <summary>A flat colour that goes from light to dark in dithered steps, two pixels to a dot.</summary>
    private static uint Dither(uint[] steps, double u, int x, int y) { double v = Math.Clamp(u, 0, 0.999) * (steps.Length - 1); int i = (int)v; return steps[v - i > (Weave[y / 2 & 3, x / 2 & 3] + 0.5) / 16 ? i + 1 : i]; }
    private static uint[] Steps(uint c) => Luma(c) > 0.72 ? new[] { c, Mix(c, Hex("#6E7390"), 0.35), Mix(c, Hex("#4A4E6C"), 0.62) } : Luma(c) < 0.06 ? new[] { Hex("#4A4E6C"), Hex("#2B2D44"), Hex("#17161F") } : new[] { Lit(c, 0.34), c, Shade(c, 0.55) };

    /// <summary>A name in one line of large letters if it fits, else broken at its hyphen or a space, else in small ones.</summary>
    public static (string[] Lines, int K) NameLines(string name, int room)
    {
        name = PixelFont.Plain(name); if (PixelFont.Width(name, true, 2) <= room) return (new[] { name }, 2);
        foreach (int at in Enumerable.Range(1, Math.Max(0, name.Length - 2)).Where(i => name[i] is '-' or ' ').OrderBy(i => Math.Abs(i - name.Length / 2))) { string a = name[..(at + (name[at] == '-' ? 1 : 0))], b = name[(at + 1)..]; if (Math.Max(PixelFont.Width(a, true, 2), PixelFont.Width(b, true, 2)) <= room) return (new[] { a, b }, 2); }
        return (new[] { name }, 1);
    }

    /// <summary>The title card: the building's two sides in their colours, the best man of each five looking at the other, their names under them. It comes on at once and breaks up in blocks over the introductions.</summary>
    private void FaceToFace(PixelCanvas to, PixelProgram p, double t, double lasts)
    {
        const double opens = 0.5, slide = 0.4; var n = p.Night; double open = (t - (lasts - opens)) / opens; if (open >= 1) return; int mid = PixelArena.W / 2;
        if (open > 0) { _under ??= new uint[to.Px.Length]; Array.Copy(to.Px, _under, _under.Length); }
        if (_split == null || !ReferenceEquals(_splitOf, p))
        {
            _splitOf = p; _split = new(to.W, to.H); uint[] left = Steps(Hex(n.AwayColour)), right = Steps(Hex(n.HomeColour));
            for (int y = 0; y < to.H; y++) for (int x = 0; x < to.W; x++)
            {
                // The seam leans, a bright line in ink; rays go out from behind each of them.
                double seam = mid + (208 - y) * 0.28, d = x - seam; if (Math.Abs(d) < 5) { _split.Set(x, y, Math.Abs(d) < 2.5 ? PixelHead.White : PixelHead.Ink); continue; }
                bool l = d < 0; double cx = l ? 390 : 610, dx = (x - cx) / 210, dy = (y - 200) / 190.0, far = Math.Sqrt(dx * dx + dy * dy), ray = Math.Sin(Math.Atan2(dy, dx) * 14) > 0 ? 0.16 : 0; _split.Set(x, y, Dither(l ? left : right, far * 0.8 + ray, x, y));
            }
        }
        Array.Copy(_split.Px, to.Px, to.Px.Length); double in_ = Ease(t / slide); int off = R((1 - in_) * 260);
        foreach (bool home in new[] { false, true })
        {
            var who = home ? p.Faces.Home : p.Faces.Away; int cx = home ? 610 : 390, x = cx + (home ? off : -off); Large(to, Face(who, home, home ? -1 : 1), x - PixelPortrait.W, 108, 2);
            // His plate: a dark band to the edge of the picture, with his number and place, and his name.
            var (lines, k) = NameLines(who.LastName.Length > 0 ? who.LastName : who.FirstName, 200); int top = 290, deep = 17 + lines.Length * 17, l = home ? mid + 4 + off : 0, w = home ? to.W - l : mid - 4 - off; to.Rect(l, top, w, deep, PixelHead.Ink); to.Rect(l, top, w, 2, Gold); to.Rect(l, top + deep - 2, w, 2, Gold);
            string at = $"NO. {_number(who)} · {PlaceOf(who)}"; PixelFont.Draw(to, at, x - PixelFont.Width(at, true) / 2, top + 5, Gold, true); for (int i = 0; i < lines.Length; i++) PixelFont.Draw(to, lines[i], x - PixelFont.Width(lines[i], true, k) / 2, top + 15 + i * 17 + (k == 1 ? 3 : 0), PixelHead.White, true, k);
            string club = PixelFont.Plain(home ? n.HomeName : n.AwayName); int ck = PixelFont.Width(club, true, 2) <= 200 ? 2 : 1, out_ = Math.Clamp((200 - PixelFont.Width(club, true, ck)) / 2, 0, 24); Outlined(to, club, x + (home ? out_ : -out_), 93, PixelHead.White, true, ck);   // (outwards, clear of the night's name between them)
        }
        string night = PixelFont.Plain(NightOf(n)); if (night.Length > 0) { int k = PixelFont.Width(night, true, 2) <= 380 ? 2 : 1; to.Rect(mid - PixelFont.Width(night, true, k) / 2 - 8, 71, PixelFont.Width(night, true, k) + 16, 7 * k + 5, PixelHead.Ink); PixelFont.Draw(to, night, mid - PixelFont.Width(night, true, k) / 2, 74, Gold, true, k); }
        if (t > slide) { int big = t < slide + 0.08 ? 8 : t < slide + 0.16 ? 6 : 5; Outlined(to, "VS", mid + 2, 205 - big * 7 / 2, Gold, true, big); }
        if (t is > slide and < slide + 0.12) for (int i = 0; i < to.Px.Length; i++) to.Px[i] = Mix(to.Px[i], PixelHead.White, 0.55);
        if (open <= 0) return;
        for (int by = 0; by <= to.H / Block; by++) for (int bx = 0; bx <= to.W / Block; bx++) if ((bx * 7 + by * 13 + bx * by) % 16 / 16.0 < open) for (int y = by * Block; y < Math.Min(to.H, (by + 1) * Block); y++) { int x = bx * Block, w = Math.Min(Block, to.W - x); if (w > 0) Array.Copy(_under!, y * to.W + x, to.Px, y * to.W + x, w); }
    }
    private static readonly uint Gold = Hex("#FFD35C");
    /// <summary>What the title card calls the night, or "".</summary>
    public static string NightOf(ArenaNight n) => n.Theme.Title is { Length: > 0 and <= 30 } t ? t : n.Theme.Short.Length > 0 ? n.Theme.Short : n.Rivalry ? "RIVALRY NIGHT" : n.Theme.Kind == NightKind.Opener ? "OPENING NIGHT" : "";
    private static string PlaceOf(Player p) => p.PrimaryPosition switch { Position.PG => "POINT GUARD", Position.SG => "SHOOTING GUARD", Position.SF => "SMALL FORWARD", Position.PF => "POWER FORWARD", _ => "CENTER" };

    /// <summary>The size of the player of the game's card (art pixels) and where it lands: inside what either camera shows, clear of the button under it.</summary>
    public const int StarW = 336, StarH = 216, StarTop = 92;
    private PixelCanvas? _starCard; private PixelProgram? _starOf;
    private void BestMan(PixelCanvas to, PixelProgram p, double t, ChoreoFrame f)
    {
        if (p.Star is not { } star) return; if (_starCard == null || !ReferenceEquals(_starOf, p)) (_starCard, _starOf) = (StarCard(p, star, f), p);
        double drop = Ease(t / 0.32); int x = (PixelArena.W - StarW) / 2, y = StarTop - R((1 - drop) * (StarTop + StarH)) + (t is > 0.32 and < 0.5 ? R(Math.Sin((t - 0.32) * 35) * 3 * (1 - (t - 0.32) / 0.18)) : 0);
        to.Rect(x + 5, y + 6, StarW, StarH, PixelHead.Ink); to.Blit(_starCard, x, y);
        // A glint goes round its edge.
        for (int i = 0; i < 3 && drop >= 1; i++) { double u = (t * 0.22 + i / 3.0) % 1 * 2 * (StarW + StarH); int gx = u < StarW ? (int)u : u < StarW + StarH ? StarW - 2 : u < 2 * StarW + StarH ? (int)(2 * StarW + StarH - u) : 1, gy = u < StarW ? 1 : u < StarW + StarH ? (int)(u - StarW) : u < 2 * StarW + StarH ? StarH - 2 : (int)(2 * (StarW + StarH) - u); to.Rect(x + gx - 3, y + gy, 7, 1, PixelHead.White); to.Rect(x + gx, y + gy - 3, 1, 7, PixelHead.White); }
    }
    private PixelCanvas StarCard(PixelProgram p, PixelStar s, ChoreoFrame f)
    {
        var n = p.Night; uint club = Hex(s.Home ? n.HomeColour : n.AwayColour), trim = Hex(s.Home ? n.HomeTrim : n.AwayTrim), edge = PixelKit.Contrast(trim, club) >= 1.5 ? trim : PixelHead.White; var steps = Steps(club); var c = new PixelCanvas(StarW, StarH); const int pic = 160, tx = 176, room = StarW - tx - 12;
        c.Rect(0, 0, StarW, StarH, PixelHead.Ink); c.Rect(1, 1, StarW - 2, StarH - 2, Gold); c.Rect(3, 3, StarW - 6, StarH - 6, PixelHead.Ink);
        for (int y = 5; y < StarH - 5; y++) for (int x = 5; x < pic + 5; x++) { double dx = (x - 85) / 105.0, dy = (y - 90) / 130.0; c.Set(x, y, Dither(steps, Math.Sqrt(dx * dx + dy * dy) * 0.85 + (Math.Sin(Math.Atan2(dy, dx) * 14) > 0 ? 0.14 : 0), x, y)); }
        var face = Face(s.Who, s.Home, 0); Large(c, face, 85 - face.W, StarH - 5 - face.H * 2, 2); c.Rect(pic + 5, 5, 3, StarH - 10, edge); c.Rect(5, StarH - 7, pic, 2, PixelHead.Ink);
        for (int y = 5; y < StarH - 5; y++) for (int x = pic + 8; x < StarW - 5; x++) c.Set(x, y, Dither(new[] { Hex("#2B2D4A"), Hex("#17161F") }, y / (double)StarH, x, y));
        PixelFont.Draw(c, "PLAYER OF", tx, 13, Gold, true, 2); PixelFont.Draw(c, "THE GAME", tx, 30, Gold, true, 2);
        var (lines, k) = NameLines(s.Who.LastName.Length > 0 ? s.Who.LastName : s.Who.FirstName, room); int at = 54; foreach (var l in lines) { PixelFont.Draw(c, l, tx, at + (k == 1 ? 4 : 0), PixelHead.White, true, k); at += 17; }
        PixelFont.Draw(c, $"NO. {_number(s.Who)} · {PixelFont.Plain(s.Club)}", tx, at + 2, Hex("#B9BEDC"), true); at += 14; c.Rect(tx, at, room, 1, Hex("#54597F")); at += 6;
        for (int i = 0; i < s.Stats.Count && i < 4; i++) { var (number, of) = s.Stats[i]; int x = tx + i % 2 * (room / 2 + 2), y = at + 4 + i / 2 * 44, big = PixelFont.Width(number, true, 3) <= room / 2 - 6 ? 3 : 2; PixelFont.Draw(c, number, x, y + (big == 2 ? 6 : 0), PixelHead.White, true, big); PixelFont.Draw(c, of, x, y + 24, Gold); }
        string score = $"{PixelFont.Plain(n.AwayCode)} {f.AwayScore}  {PixelFont.Plain(n.HomeCode)} {f.HomeScore}"; PixelFont.Draw(c, score, tx, StarH - 17, Hex("#B9BEDC"), true); return c;
    }
}
