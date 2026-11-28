namespace Hardwood.Core.Presentation;

/// <summary>The studio voices' pronunciation list (run 242, V3 of <c>claude/studio-voice-plan.md</c>). Built from a sweep
/// of every name in the seed-31 world and the real NBA pack through the voice pack's own text-to-phoneme engine
/// (MisakiSharp 2.2.0; <c>tools/Voice/NameSweep</c>): these are the names it says wrong ("Jokić" as "JAH-kik",
/// "Celtics" with a hard K, "Giannis" as "JY-uh-neez"), each given its sound in misaki's American phonemes (ɹ, ɡ, A = ay,
/// I = eye, O = oh, W = ow, Y = oy, ˈ before the stressed vowel). Common English and American names come out right and
/// aren't listed. A name with accents also matches without them. Nothing here is saved, and nothing reads the RNG.</summary>
public static class SpeechNames
{
    /// <summary>(on screen, sound).</summary>
    public static readonly IReadOnlyList<(string Word, string Sound)> Sounds = new (string, string)[]
    {
        // Clubs and places.
        ("Celtics", "sˈɛltɪks"), ("Angeles", "ˈænʤələs"), ("Utah", "jˈutɑ"),
        // The panel and the guest chair.
        ("Kincaid", "kɪnkˈAd"), ("Vandermolen", "vˌændəɹmˈOlən"),
        // Real players and coaches.
        ("Achiuwa", "ɑʧˈuwə"), ("Adelman", "ˈædᵊlmən"), ("Alperen", "ˈɑlpəɹɛn"), ("Şengün", "ʃɛŋɡˈun"),
        ("Giannis", "jˈɑnɪs"), ("Antetokounmpo", "ˌɑntətˌOkˈumpO"), ("Anunoby", "ənˈunəbi"), ("Avdija", "ɑvdˈijə"),
        ("Ayton", "ˈAtən"), ("Batum", "bɑtˈum"), ("Biberovic", "bˌibɛɹˈOvɪʧ"), ("Bickerstaff", "bˈɪkəɹstˌæf"),
        ("Bitadze", "bɪtˈɑdzA"), ("Bogdanović", "bɔɡdˈænəvɪʧ"), ("Bogoljub", "bˈɔɡɔljub"), ("Capela", "kəpˈɛlə"),
        ("Coulibaly", "kˌulibˈɑli"), ("Daigneault", "dˈAnO"), ("Dieng", "ʤˈɛŋ"), ("Dončić", "dˈɔnʧɪʧ"),
        ("Dëmin", "djˈOmɪn"), ("Egor", "jɛɡˈɔɹ"), ("Edey", "ˈidi"), ("Edgecombe", "ˈɛʤkəm"), ("Embiid", "ɛmbˈid"),
        ("Essengue", "ɛsˈɛŋɡ"), ("Fontecchio", "fɔntˈɛkjO"), ("García", "ɡɑɹsˈiə"), ("Gobert", "ɡObˈɛɹ"),
        ("Gui", "ɡˈi"), ("Hachimura", "hˌɑʧimˈuɹə"), ("Hezonja", "hɛzˈOnjə"), ("Iisalo", "ˈisəlO"),
        ("Jakučionis", "jˌɑkuʧˈOnɪs"), ("Kasparas", "kˈɑspəɹəs"), ("Jokić", "jˈOkɪʧ"), ("Jović", "jˈOvɪʧ"),
        ("Jusuf", "jˈusuf"), ("Nurkić", "nˈʊɹkɪʧ"), ("Krejčí", "kɹˈAʧi"), ("Vít", "vˈit"), ("Porziņģis", "pɔɹzˈɪŋɡɪs"),
        ("Kuminga", "kumˈɪŋɡə"), ("Kyrie", "kˈIɹi"), ("Lauri", "lˈWɹi"), ("Markkanen", "mˈɑɹkənɛn"),
        ("Luguentz", "luɡˈɛnts"), ("Maluach", "mˈɑluɑʧ"), ("Markovic", "mˈɑɹkəvɪʧ"), ("Matković", "mˈɑtkəvɪʧ"),
        ("Mazzulla", "məzˈulə"), ("Mouhamed", "muhˈɑmɛd"), ("Moussa", "mˈusə"), ("Ousmane", "ˈusmɑn"),
        ("Mykhailiuk", "mɪkˈIljuk"), ("Svi", "svˈi"), ("Nickeil", "nɪkˈil"), ("Niederhäuser", "nˈidəɹhˌYzəɹ"),
        ("Okogie", "OkˈOɡi"), ("Pacôme", "pɑkˈOm"), ("Poeltl", "pˈɜɹtᵊl"), ("Rajaković", "ɹɑjˈɑkəvɪʧ"),
        ("Raynaud", "ɹAnˈO"), ("Risacher", "ɹisɑʃˈA"), ("Zaccharie", "zˌɑkɑɹˈi"), ("Shaedon", "ʃˈAdɑn"),
        ("Siakam", "sˈiəkˌɑm"), ("Tidjane", "tiʤˈɑn"), ("Topić", "tˈOpɪʧ"), ("Toumani", "tumˈɑni"),
        ("Vučević", "vˈuʧəvɪʧ"), ("Vukcevic", "vˈukʧəvɪʧ"), ("Wembanyama", "wˌɛmbənjˈɑmə"), ("Zubac", "zˈubɑts"),
        ("Ivica", "ˈivitsə"), ("Shai", "ʃˈA"), ("Tshiebwe", "ʧiˈɛbwA"), ("Diabaté", "ʤˌɑbɑtˈA"),
    };

    /// <summary>Plain respellings for screen forms the voice reads letter by letter or digit by digit.</summary>
    public static readonly IReadOnlyList<(string Word, string Said)> Respellings = new (string, string)[]
    {
        ("76ers", "Seventy-Sixers"),
    };

    private static readonly Lazy<SpeechLexicon> _lexicon = new(() =>
    {
        var lex = new SpeechLexicon();
        foreach (var (word, said) in Respellings) lex.Add(word, said);
        foreach (var (word, sound) in Sounds) lex.AddSound(word, sound);
        return lex;
    });

    /// <summary>A new lexicon holding the whole list (callers add tonight's clubs to it).</summary>
    public static SpeechLexicon Lexicon() => new SpeechLexicon().With(_lexicon.Value);
}
