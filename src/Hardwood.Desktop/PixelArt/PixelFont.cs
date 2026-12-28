using System.Globalization;
using System.Text;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V1: two hand-made pixel alphabets: 3 x 5 for shirt numbers and small signs, 5 x 7 for the floor and the boards.</summary>
public static class PixelFont
{
    private static readonly Dictionary<char, string> Small = Read(@"
0 111 101 101 101 111|1 010 110 010 010 111|2 111 001 111 100 111|3 111 001 111 001 111|4 101 101 111 001 001|5 111 100 111 001 111|6 111 100 111 101 111|7 111 001 010 010 010|8 111 101 111 101 111|9 111 101 111 001 111
A 010 101 111 101 101|B 110 101 110 101 110|C 011 100 100 100 011|D 110 101 101 101 110|E 111 100 110 100 111|F 111 100 110 100 100|G 011 100 101 101 011|H 101 101 111 101 101|I 111 010 010 010 111|J 001 001 001 101 010|K 101 101 110 101 101|L 100 100 100 100 111|M 10001 11011 10101 10001 10001|N 1001 1101 1011 1001 1001|O 010 101 101 101 010|P 110 101 110 100 100|Q 010 101 101 111 011|R 110 101 110 101 101|S 011 100 010 001 110|T 111 010 010 010 010|U 101 101 101 101 111|V 101 101 101 101 010|W 10001 10001 10101 10101 01010|X 101 101 010 101 101|Y 101 101 010 010 010|Z 111 001 010 100 111
- 000 000 111 000 000|. 0 0 0 0 1|' 1 1 0 0 0|: 0 1 0 1 0|! 1 1 1 0 1|· 0 0 1 0 0|& 010 101 010 101 011|/ 001 001 010 100 100|? 111 001 010 000 010|, 00 00 00 01 10", 5);
    private static readonly Dictionary<char, string> Big = Read(@"
A 01110 11011 10001 10001 11111 10001 10001|B 11110 10011 10001 11110 10001 10011 11110|C 01111 11000 10000 10000 10000 11000 01111|D 11110 10011 10001 10001 10001 10011 11110|E 11111 10000 10000 11110 10000 10000 11111|F 11111 10000 10000 11110 10000 10000 10000|G 01111 11000 10000 10011 10001 11001 01111|H 10001 10001 10001 11111 10001 10001 10001|I 111 010 010 010 010 010 111|J 00011 00001 00001 00001 10001 11011 01110|K 10001 10011 10110 11100 10110 10011 10001|L 10000 10000 10000 10000 10000 10000 11111|M 10001 11011 11111 10101 10001 10001 10001|N 10001 11001 11101 10111 10011 10001 10001|O 01110 11011 10001 10001 10001 11011 01110|P 11110 10011 10001 11110 10000 10000 10000|Q 01110 11011 10001 10001 10101 11010 01101|R 11110 10011 10001 11110 10110 10011 10001|S 01111 11000 11000 01110 00011 00011 11110|T 11111 00100 00100 00100 00100 00100 00100|U 10001 10001 10001 10001 10001 11011 01110|V 10001 10001 10001 11011 01010 01110 00100|W 10001 10001 10001 10101 11111 11011 10001|X 10001 11011 01110 00100 01110 11011 10001|Y 10001 11011 01110 00100 00100 00100 00100|Z 11111 00011 00110 01100 11000 10000 11111
0 01110 11011 10001 10101 10001 11011 01110|1 00100 01100 00100 00100 00100 00100 01110|2 11110 00011 00011 01110 11000 10000 11111|3 11110 00011 00011 01110 00011 00011 11110|4 10010 10010 10010 11111 00010 00010 00010|5 11111 10000 11110 00011 00001 00011 11110|6 01110 11000 10000 11110 10001 11011 01110|7 11111 00001 00011 00110 00100 01100 01000|8 01110 11011 11011 01110 11011 11011 01110|9 01110 11011 10001 01111 00001 00011 01110
+ 00000 00100 00100 11111 00100 00100 00000|- 000 000 000 111 000 000 000|. 0 0 0 0 0 0 1|' 1 1 1 0 0 0 0|& 01100 10010 10100 01000 10101 10010 01101|· 0 0 0 1 0 0 0|/ 00001 00011 00010 00110 00100 01100 01000|! 1 1 1 1 1 0 1|? 01110 10011 00011 00110 00100 00000 00100|, 00 00 00 00 01 01 10|: 0 0 1 0 1 0 0", 7);

    private static Dictionary<char, string> Read(string all, int rows)
    {
        var d = new Dictionary<char, string>();
        foreach (var g in all.Split(new[] { '|', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = g.Trim().Split(' ');
            if (parts.Length == rows + 1) d[parts[0][0]] = string.Join(' ', parts[1..]);
        }
        return d;
    }

    /// <summary>Upper case, with accents taken off (the alphabets are plain).</summary>
    public static string Plain(string s)
    {
        var sb = new StringBuilder();
        foreach (char c in s.ToUpperInvariant().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(c switch { 'Ł' => "L", 'Đ' or 'Ð' => "D", 'Ø' => "O", 'Æ' => "AE", 'ß' => "SS", 'İ' or 'ı' => "I", '’' or '`' => "'", '–' or '—' => "-", '•' => "·", _ => c.ToString() });
        }
        return sb.ToString();
    }

    private static IEnumerable<string[]?> Glyphs(string s, bool big) { foreach (char c in s) yield return (big ? Big : Small).TryGetValue(c, out var g) ? g.Split(' ') : null; }
    public static int Width(string s, bool big = false, int k = 1)
    {
        int w = 0; foreach (var g in Glyphs(s, big)) w += (g?[0].Length ?? 2) + 1;
        return Math.Max(0, w - 1) * k;
    }
    public static int Height(bool big = false, int k = 1) => (big ? 7 : 5) * k;

    /// <param name="turn">0: along; 1: read from top to bottom (its head to the right); −1: from bottom to top.</param>
    public static void Draw(PixelCanvas to, string s, int x, int y, uint c, bool big = false, int k = 1, int turn = 0, Func<uint, uint>? on = null)
    {
        int at = 0, h = big ? 7 : 5;
        foreach (var g in Glyphs(s, big))
        {
            if (g != null)
                for (int j = 0; j < h; j++) for (int i = 0; i < g[j].Length; i++)
                    if (g[j][i] == '1')
                        for (int v = 0; v < k; v++) for (int u = 0; u < k; u++)
                        {
                            int along = (at + i) * k + u, down = j * k + v;
                            var (X, Y) = turn == 0 ? (x + along, y + down) : turn > 0 ? (x + h * k - 1 - down, y + along) : (x + down, y - along);
                            to.Set(X, Y, on == null ? c : on(to.Get(X, Y)));
                        }
            at += (g?[0].Length ?? 2) + 1;
        }
    }
}
