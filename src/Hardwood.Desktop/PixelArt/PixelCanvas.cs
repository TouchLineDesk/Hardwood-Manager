namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V1: a picture made of whole pixels (ARGB, 0 is clear), and the plain shapes everything is drawn with. No UI types.</summary>
public sealed class PixelCanvas
{
    public readonly int W, H;
    public readonly uint[] Px;
    public PixelCanvas(int w, int h) { W = w; H = h; Px = new uint[w * h]; }

    public static uint Rgb(int r, int g, int b) => 0xFF000000u | (uint)Math.Clamp(r, 0, 255) << 16 | (uint)Math.Clamp(g, 0, 255) << 8 | (uint)Math.Clamp(b, 0, 255);
    public static uint Hex(string h) => 0xFF000000u | Convert.ToUInt32(h.Length == 9 ? h[3..] : h[1..], 16);
    public static uint Mul(uint c, double k) => Rgb((int)((c >> 16 & 255) * k), (int)((c >> 8 & 255) * k), (int)((c & 255) * k));
    public static uint Mix(uint a, uint b, double t)
    {
        int F(int s) => (int)Math.Round((a >> s & 255) * (1 - t) + (b >> s & 255) * t);
        return Rgb(F(16), F(8), F(0));
    }
    public static double Luma(uint c) => (0.2126 * (c >> 16 & 255) + 0.7152 * (c >> 8 & 255) + 0.0722 * (c & 255)) / 255;
    /// <summary>A shadow of a colour leans to blue-violet, as in the old sixteen-colour games, rather than to gray.</summary>
    public static uint Shade(uint c, double k = 0.74) => Mix(Mul(c, k), 0xFF2A1840, 0.12);
    public static uint Lit(uint c, double t = 0.22) => Mix(c, 0xFFFFF4DC, t);

    public void Clear() => Array.Clear(Px);
    public void Set(int x, int y, uint c) { if ((uint)x < (uint)W && (uint)y < (uint)H) Px[y * W + x] = c; }
    public uint Get(int x, int y) => (uint)x < (uint)W && (uint)y < (uint)H ? Px[y * W + x] : 0;
    public void Rect(int x, int y, int w, int h, uint c)
    {
        int x0 = Math.Max(0, x), x1 = Math.Min(W, x + w), y0 = Math.Max(0, y), y1 = Math.Min(H, y + h);
        for (int j = y0; j < y1; j++) if (x1 > x0) Array.Fill(Px, c, j * W + x0, x1 - x0);
    }
    public void Frame(int x, int y, int w, int h, uint c) { Rect(x, y, w, 1, c); Rect(x, y + h - 1, w, 1, c); Rect(x, y, 1, h, c); Rect(x + w - 1, y, 1, h, c); }
    public void Dim(int x, int y, double k) { if ((uint)x < (uint)W && (uint)y < (uint)H) Px[y * W + x] = Mul(Px[y * W + x], k); }
    public void Line(double x0, double y0, double x1, double y1, uint c, int w = 1)
    {
        int n = (int)Math.Ceiling(Math.Max(1, Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0))));
        for (int i = 0; i <= n; i++) { int x = R(x0 + (x1 - x0) * i / n), y = R(y0 + (y1 - y0) * i / n); for (int k = 0; k < w; k++) Set(x + k, y, c); }
    }
    public void Oval(double cx, double cy, double rx, double ry, uint c)
    {
        for (int y = (int)Math.Floor(cy - ry); y <= Math.Ceiling(cy + ry); y++)
            for (int x = (int)Math.Floor(cx - rx); x <= Math.Ceiling(cx + rx); x++)
            { double a = (x - cx) / rx, b = (y - cy) / ry; if (a * a + b * b <= 1) Set(x, y, c); }
    }
    public static int R(double v) => (int)Math.Floor(v + 0.5);

    /// <summary>Copies another picture over this one; its clear pixels leave what is under them.</summary>
    public void Blit(PixelCanvas s, int x, int y, bool flip = false, double dim = 1)
    {
        for (int j = Math.Max(0, -y); j < s.H && y + j < H; j++)
            for (int i = 0; i < s.W; i++)
            {
                uint c = s.Px[j * s.W + (flip ? s.W - 1 - i : i)];
                int X = x + i;
                if (c != 0 && (uint)X < (uint)W) Px[(y + j) * W + X] = dim == 1 ? c : Mul(c, dim);
            }
    }
    /// <summary>A dark line round what is drawn.</summary>
    public void Outline(uint ink)
    {
        var o = new List<int>();
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            if (Px[y * W + x] == 0 && (Get(x - 1, y) != 0 || Get(x + 1, y) != 0 || Get(x, y - 1) != 0 || Get(x, y + 1) != 0)) o.Add(y * W + x);
        foreach (int i in o) Px[i] = ink;
    }
}
