using System.Globalization;
using System.Text;

namespace Hardwood.Core.Names;

/// <summary>
/// H275 (run B14): made-up people abroad have their names written as their country writes them ("Kozłowski", "Balčiūnas", "García").
/// The name lists stay in plain letters, and every draw, clash check and re-draw is made on those, so no random number and no
/// choice of name moves; the written form is put on the finished man. It always differs from the plain one by its marks alone
/// (<see cref="RealWorld.RealNames.Key"/> is the same for both): "Djordjević", not "Đorđević".
/// <para>Left plain: Turkish names with a dotless ı ("Yilmaz", "Kilic"): the game's capitals would read "YıLMAZ". A career already
/// begun keeps the names it has (its news and records quote them); its newcomers get theirs as written.</para>
/// </summary>
public static class Written
{
    private static Dictionary<string, string> D(string list)
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var w in list.Split(new[] { ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)) d[Plain(w)] = w;
        return d;
    }

    /// <summary>One language's names: the first names, the surnames, and whether every "-ic" is an "-ić".</summary>
    private sealed record Language(Dictionary<string, string> First, Dictionary<string, string> Last, bool Ic = false);

    private static readonly Language Polish = new(D("Michał Paweł Łukasz Przemysław"),
        D("Wiśniewski Wójcik Kamiński Zieliński Woźniak Kozłowski Pawłowski Zając Jabłoński Stępień Górski"));
    private static readonly Language Czech = new(D("Ondřej Lukáš Tomáš Vojtěch Matěj Jiří Vít Jaromír Kryštof"),
        D("Novák Dvořák Černý Procházka Novotný Veselý Horák Němec Pokorný Pospíšil Hájek Jelínek Král Růžička Beneš Sedláček Doležal Kolář Navrátil Čermák Vaněk Kříž Kopecký"));
    private static readonly Language Lithuanian = new(D("Artūras Kęstutis"),
        D("Stankevičius Žukauskas Žukas Rimkevičius Vaičiulis Šimkus Lukoševičius Tamošiūnas Mažeika Sinkevičius Žemaitis Balčiūnas"));
    private static readonly Language Latvian = new(D("Dāvis Jānis Mārtiņš Kārlis Artūrs Klāvs Emīls Uģis"),
        D("Bērziņš Kalniņš Ozoliņš Liepiņš Krūmiņš Šmits Vītols Grīnbergs Kļaviņš Lācis Zariņš Puriņš Eglītis Rozītis Upītis Āboliņš Rudzītis Kalējs Pētersons Saulītis"));
    private static readonly Language Estonian = new(D("Märten"), D("Mägi Pärn Kõiv Lõhmus Põld"));
    private static readonly Language Balkan = new(D("Uroš Dušan Miloš Krešimir Jakša Džanan"),
        D("Kovačić Kovač Šimunović Knežević Blažević Bošnjak Barišić Milošević Kovačević Hodžić Hadžić Bašić Musić"), Ic: true);
    private static readonly Language Slovene = new(D("Žiga Blaž Anže Gašper Uroš Dušan Miloš"), D("Zupančič Potočnik Kovačič Korošec Pečnik Kavčič"));
    private static readonly Language Turkish = new(D("Sertaç Ömer Buğra Doğuş"), D("Şahin Çelik Öztürk Doğan Çetin Koç Özdemir Şimşek Güneş"));
    private static readonly Language Romanian = new(D("Ștefan Ionuț Cătălin Răzvan Dragoș"), D("Lazăr"));
    private static readonly Language Spanish = new(
        D("Raúl Nicolás Tomás Joaquín Agustín Matías Martín Andrés Sebastián Máximo Darío Álvaro Adrián Iván Rubén Víctor Óscar José Ángel Ramón Félix Héctor César Álex"),
        D(@"García Jiménez Fernández Rodríguez López Martínez Sánchez Pérez Gómez Hernández Díaz Muñoz Álvarez Gutiérrez Vázquez Suárez Marín Cortés Méndez León Benítez
            González Ramírez Ríos Martín Mejía Peña Guzmán Núñez Tavárez Encarnación Colón Vélez Juárez Domínguez"));
    private static readonly Language Portuguese = new(D("João Vítor Sebastião António Hélder"), D("Araújo Gonçalves António Sebastião Ambrósio"));
    private static readonly Language French = new(
        D("Théo Timothé Sékou Loïc Gaëtan Hervé Cédric Trésor Exaucé Stéphane Dieudonné"),
        D(@"Traoré Lefèvre Guérin François Clément Koné Cissé Guèye Dembélé Sangaré Touré Konaté Maïga Sidibé Kanté Samaké Diakité Haïdara Niaré Berthé Diabaté Diomandé Kouamé"));
    private static readonly Language German = new(D(""), D("Schröder Krüger Köhler König Möller Günther Müller"));
    private static readonly Language Nordic = new(D("Håvard Asbjørn"), D("Lindström Bergström Sjöberg Engström Nyström Mäkinen Järvinen Heikkilä Sørensen Jørgensen Møller"));
    private static readonly Language Italian = new(D("Nicolò"), D(""));

    private static Language? Of(string nation) => nation switch
    {
        "Poland" => Polish, "Czechia" => Czech, "Lithuania" => Lithuanian, "Latvia" => Latvian, "Estonia" => Estonian,
        "Serbia" or "Montenegro" or "Croatia" or "Bosnia and Herzegovina" => Balkan, "Slovenia" => Slovene,
        "Turkey" => Turkish, "Romania" => Romanian,
        "Spain" or "Argentina" or "Uruguay" or "Mexico" or "Dominican Republic" or "Puerto Rico" => Spanish,
        "Brazil" or "Angola" => Portuguese,
        "France" or "Senegal" or "Mali" or "Cameroon" or "Congo DR" or "Ivory Coast" or "Rwanda" or "Belgium" => French,
        "Germany" or "Austria" => German, "Finland" or "Sweden" or "Norway" or "Denmark" => Nordic, "Italy" => Italian,
        _ => null,
    };

    /// <summary>A first name from the lists as <paramref name="nation"/> writes it; any other as it is.</summary>
    public static string First(string nation, string first) => Of(nation) is { } l && l.First.TryGetValue(first, out var w) ? w : first;

    /// <summary>A surname from the lists as <paramref name="nation"/> writes it; any other as it is.</summary>
    public static string Last(string nation, string last) =>
        Of(nation) is not { } l ? last : l.Last.TryGetValue(last, out var w) ? w : l.Ic && last.EndsWith("ic", StringComparison.Ordinal) ? last[..^1] + "ć" : last;

    /// <summary>A whole name, first name and surname.</summary>
    public static string Full(string nation, string first, string last) => $"{First(nation, first)} {Last(nation, last)}";

    /// <summary>A name in plain letters ("Kozłowski" → "Kozlowski").</summary>
    public static string Plain(string name) => Fold(name, '\u007f');

    /// <summary>Only the letters outside Latin-1 made plain ("Žalgiris" → "Zalgiris", but "Fenerbahçe").</summary>
    internal static string Latin1(string name) => Fold(name, '\u00ff');

    /// <summary>Whether a typed word is in a name, marks and capitals aside: "wroclaw" finds Wrocław.</summary>
    public static bool Holds(string name, string typed) => Plain(name).Contains(Plain(typed), StringComparison.OrdinalIgnoreCase);

    /// <summary>Names as one when they differ by their marks alone: a set of names in use holds "Kozłowski" against "Kozlowski".</summary>
    public static IEqualityComparer<string> Same { get; } = new PlainComparer();
    private sealed class PlainComparer : IEqualityComparer<string>
    {
        public bool Equals(string? a, string? b) => ReferenceEquals(a, b) || a != null && b != null && string.Equals(Plain(a), Plain(b), StringComparison.Ordinal);
        public int GetHashCode(string name) => Plain(name).GetHashCode(StringComparison.Ordinal);
    }

    private static string Fold(string name, char keep)
    {
        int i = 0;
        while (i < name.Length && name[i] <= keep) i++;
        if (i == name.Length) return name;
        var sb = new StringBuilder(name.Length);
        foreach (char c in name)
        {
            if (c <= keep || char.IsSurrogate(c)) { sb.Append(c); continue; }   // half an emoji can't be taken apart
            switch (c)
            {
                case 'ł': sb.Append('l'); continue;
                case 'Ł': sb.Append('L'); continue;
                case 'đ': sb.Append('d'); continue;
                case 'Đ': sb.Append('D'); continue;
                case 'ø': sb.Append('o'); continue;
                case 'Ø': sb.Append('O'); continue;
                case 'ı': sb.Append('i'); continue;
            }
            foreach (char d in c.ToString().Normalize(NormalizationForm.FormD))
                if (CharUnicodeInfo.GetUnicodeCategory(d) != UnicodeCategory.NonSpacingMark) sb.Append(d);
        }
        return sb.ToString();
    }
}
