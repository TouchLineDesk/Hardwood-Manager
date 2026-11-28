using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Hardwood.Core.Presentation;

/// <summary>Words a broadcaster would say for a name or abbreviation on screen (run 239, V1 of
/// <c>claude/studio-voice-plan.md</c>): team abbreviations to club names, initials to full names, and respellings for
/// names the voice gets wrong. Applied first, longest key first, on whole words only, case-sensitive. Run 242 (V3):
/// a name can also be given its exact sound (<see cref="AddSound"/>, misaki's phonemes), which the voice pack reads as
/// misaki's own <c>[word](/phonemes/)</c> markup; the lexicon's patterns are built once and kept.</summary>
public sealed class SpeechLexicon
{
    private readonly Dictionary<string, string> _say = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _sound = new(StringComparer.Ordinal);
    private Regex? _sayPattern, _soundPattern;

    public static readonly SpeechLexicon Empty = new();

    public SpeechLexicon Add(string onScreen, string said)
    {
        if (!string.IsNullOrWhiteSpace(onScreen)) { _say[onScreen.Trim()] = said; _sayPattern = null; }
        return this;
    }

    /// <summary>The exact sound of <paramref name="onScreen"/> in misaki's American phonemes ("Jokić" →
    /// "jˈOkɪʧ"). The same word without its accents gets the same sound, and so does its possessive.</summary>
    public SpeechLexicon AddSound(string onScreen, string phonemes)
    {
        var key = onScreen?.Trim() ?? "";
        if (key == "" || string.IsNullOrWhiteSpace(phonemes) || phonemes.IndexOfAny(new[] { '/', '[', ']', '(', ')' }) >= 0) return this;
        _sound[key] = phonemes.Trim();
        if (SpeechText.Fold(key) is var plain && plain != key) _sound.TryAdd(plain, phonemes.Trim());
        _soundPattern = null;
        return this;
    }

    /// <summary>Every entry of <paramref name="other"/> as well (this lexicon's own entries win).</summary>
    public SpeechLexicon With(SpeechLexicon other)
    {
        foreach (var (k, v) in other._say) if (_say.TryAdd(k, v)) _sayPattern = null;
        foreach (var (k, v) in other._sound) if (_sound.TryAdd(k, v)) _soundPattern = null;
        return this;
    }

    public IReadOnlyDictionary<string, string> Entries => _say;
    public IReadOnlyDictionary<string, string> Sounds => _sound;

    /// <summary>The respellings as one pattern (longest first, whole words only), or null with none.</summary>
    public Regex? SayPattern => _say.Count == 0 ? null : _sayPattern ??= Alternation(_say.Keys, possessive: false);
    /// <summary>The sounds as one pattern; group 2 is a possessive "'s" or a plural possessive's "'".</summary>
    public Regex? SoundPattern => _sound.Count == 0 ? null : _soundPattern ??= Alternation(_sound.Keys, possessive: true);

    private static Regex Alternation(IEnumerable<string> keys, bool possessive)
    {
        var body = string.Join("|", keys.OrderByDescending(k => k.Length).ThenBy(k => k, StringComparer.Ordinal).Select(Regex.Escape));
        return new Regex($@"(?<![\w])({body}){(possessive ? "('s|')?" : "()")}(?![\w])", RegexOptions.CultureInvariant);
    }
}

/// <summary>Turns what a studio-show line shows on screen into what a broadcaster would say, for the voice pack's
/// text-to-speech (run 239, V1). Pure text: no audio, no RNG, nothing saved. "16-14" → "sixteen and fourteen" (a
/// record) or "sixteen to fourteen" (after "leads", "won", …), "$41.25M" → "forty-one point two five million
/// dollars", "3P%" → "three-point percentage", "Q3 4:12" → "third quarter, four-twelve left". Run 242 (V3): every
/// pattern is compiled once; a year-like number before a counting word ("1985 fans") is a number, not a year; names
/// with a sound in the lexicon go to the voice as misaki's <c>[name](/phonemes/)</c>.</summary>
public static class SpeechText
{
    private const RegexOptions Fast = RegexOptions.Compiled | RegexOptions.CultureInvariant;

    /// <summary>Stat and screen abbreviations, matched as whole tokens (case-sensitive).</summary>
    private static readonly (string Token, string Said)[] Abbreviations =
    {
        ("3P%", "three-point percentage"), ("FG%", "field-goal percentage"), ("FT%", "free-throw percentage"),
        ("TS%", "true shooting percentage"), ("eFG%", "effective field-goal percentage"),
        ("3PT", "three-point"), ("3PA", "three-point attempts"), ("3PM", "threes made"), ("3P", "three-point"),
        ("PPG", "points a game"), ("RPG", "rebounds a game"), ("APG", "assists a game"), ("SPG", "steals a game"),
        ("BPG", "blocks a game"), ("MPG", "minutes a game"),
        ("PTS", "points"), ("REB", "rebounds"), ("AST", "assists"), ("STL", "steals"), ("BLK", "blocks"),
        ("OVR", "overall"), ("POT", "potential"),
        ("vs.", "versus"), ("vs", "versus"), ("Jr.", "Junior"), ("Sr.", "Senior"),
        ("St.", "Saint"), ("Mt.", "Mount"), ("approx.", "about"),
    };

    private static readonly Dictionary<string, string> AbbreviationSaid = Abbreviations.ToDictionary(a => a.Token, a => a.Said, StringComparer.Ordinal);

    /// <summary>All the abbreviations as one pattern. Alternation tries them in the list's order at each place, as the
    /// one-by-one pass did ("3P%" before "3P", "vs." before "vs").</summary>
    private static readonly Regex AbbreviationPattern =
        new($@"(?<![\w%])({string.Join("|", Abbreviations.Select(a => Regex.Escape(a.Token)))})(?![\w%])", Fast);

    /// <summary>Words after which "X-Y" is a score ("leads 16-14" → "sixteen to fourteen"), not a record.</summary>
    private static readonly HashSet<string> ScoreWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "lead", "leads", "led", "leading", "up", "down", "trail", "trails", "trailed", "trailing", "won", "win", "wins",
        "beat", "beats", "lost", "lose", "loses", "final", "score", "scored", "by", "edged",
        "ahead", "behind", "halftime", "tied", "series",
    };

    /// <summary>Counting words: a year-like number before one of these is a count ("1985 fans" → "one thousand nine
    /// hundred eighty-five fans"), never a year (V3, the review's Low from run 239).</summary>
    private const string CountWords = "fans|people|spectators|seats|tickets|students|points|rebounds|assists|steals|blocks|"
        + "minutes|games|wins|losses|players|miles|dollars|votes|yards|feet|pounds|times|shots|threes|attempts|members|homes";

    private static readonly Regex ClockWithPeriod = new(@"\b(Q[1-4]|H[12]|[2-9]?OT)\s+([0-9]{1,2}):([0-9]{2})(?:\.[0-9])?\b", Fast);
    private static readonly Regex PeriodAlone = new(@"\b(Q[1-4]|H[12]|[2-9]?OT)\b", Fast);
    private static readonly Regex ClockAlone = new(@"(?<![0-9:])([0-9]{1,2}):([0-9]{2})(?![0-9:])", Fast);
    private static readonly Regex MoneyShort = new(@"\$([0-9]+(?:\.[0-9]+)?)\s?([KMB])\b", Fast);
    private static readonly Regex MoneyLong = new(@"\$([0-9]{1,3}(?:,[0-9]{3})+|[0-9]+)(?:\.([0-9]{2}))?(?![0-9])", Fast);
    private static readonly Regex NumberSign = new(@"\bNo\.\s?(?=[0-9])", Fast);
    private static readonly Regex Hash = new(@"#([0-9]+)", Fast);
    private static readonly Regex SeasonSpan = new(@"\b((?:19|20)[0-9]{2})-([0-9]{2})\b", Fast);
    private static readonly Regex Height = new(@"\b([4-7])'([0-9]{1,2})""", Fast);
    private static readonly Regex Record = new(@"(?<![\w.\-])([0-9]{1,3})-([0-9]{1,3})(?![\w\-]|\.[0-9])", Fast);
    private static readonly Regex LastWord = new(@"([\w']+)\W*$", Fast);
    private static readonly Regex OrdinalNumber = new(@"\b([0-9]+)(?:st|nd|rd|th)\b", Fast);
    private static readonly Regex Percent = new(@"([0-9]+(?:\.[0-9]+)?)\s?%", Fast);
    private static readonly Regex ShootingAverage = new(@"(?<![\w.])\.([0-9]{3})\b", Fast);
    private static readonly Regex Plus = new(@"(?<![\w])\+([0-9]+(?:\.[0-9]+)?)", Fast);
    private static readonly Regex Minus = new(@"(?<=^|[\s(])-([0-9]+(?:\.[0-9]+)?)", Fast);
    private static readonly Regex YearNumber = new(@"(?<![0-9,.$])\b((?:19[5-9]|20[0-9])[0-9])\b(?![,.][0-9])(?!\s+(?:" + CountWords + @")\b)", Fast | RegexOptions.IgnoreCase);
    private static readonly Regex Grouped = new(@"\b[0-9]{1,3}(?:,[0-9]{3})+\b", Fast);
    private static readonly Regex DecimalNumber = new(@"\b[0-9]+\.[0-9]+\b", Fast);
    private static readonly Regex WholeNumber = new(@"\b[0-9]+\b", Fast);
    private static readonly Regex Spaces = new(@"\s+", Fast);
    private static readonly Regex SpaceBeforePunctuation = new(@"\s+([,.!?;:])", Fast);
    private static readonly Regex Sentence = new(@"[^.!?;]+[.!?;]*\s*", Fast);
    private static readonly Regex Held = new("([a-z]+)", Fast);

    private static readonly string[] Ones =
    {
        "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve",
        "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen",
    };

    private static readonly string[] Tens = { "", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety" };

    /// <summary>What a broadcaster says for <paramref name="onScreen"/>.</summary>
    public static string Say(string onScreen, SpeechLexicon? lexicon = null)
    {
        if (string.IsNullOrWhiteSpace(onScreen)) return "";
        var s = onScreen.Replace('’', '\'').Replace('−', '-').Replace('–', '-');

        // 1. The lexicon (club abbreviations, initials, respellings), longest first, whole words only.
        if (lexicon?.SayPattern is { } sayPattern)
            s = sayPattern.Replace(s, m =>
            {
                // One step of chaining (review, run 242): "PHI" → "76ers" → "Seventy-Sixers".
                var said = lexicon.Entries[m.Groups[1].Value];
                return said != m.Groups[1].Value && lexicon.Entries.TryGetValue(said, out var again) ? again : said;
            });

        // 1b. Names with an exact sound (V3) are held aside until the end, so nothing below touches the phonemes.
        var held = new List<string>();
        if (lexicon?.SoundPattern is { } soundPattern)
            s = soundPattern.Replace(s, m =>
            {
                var word = m.Groups[1].Value;
                // "'s" adds the possessive's sound; a plural possessive's lone "'" (the Celtics' bench) adds none.
                var sound = lexicon.Sounds[word] + (m.Groups[2].Value == "'s" ? PossessiveSound(lexicon.Sounds[word]) : "");
                held.Add($"[{word}{m.Groups[2].Value}](/{sound}/)");
                return "" + Letters(held.Count - 1) + "";
            });

        // 2. The game clock with its period: "Q3 4:12" → "third quarter, four-twelve left".
        s = ClockWithPeriod.Replace(s, m => $"{Period(m.Groups[1].Value)}, {Clock(int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value))} left");
        s = PeriodAlone.Replace(s, m => Period(m.Groups[1].Value));
        s = ClockAlone.Replace(s, m => Clock(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)));

        // 3. Money: "$41.25M" → "forty-one point two five million dollars"; "$1,234" → "one thousand … dollars".
        s = MoneyShort.Replace(s, m =>
            $"{Decimal(m.Groups[1].Value)} {m.Groups[2].Value switch { "K" => "thousand", "M" => "million", _ => "billion" }} dollars");
        s = MoneyLong.Replace(s, m =>
        {
            var dollars = Number(m.Groups[1].Value);
            var cents = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0;
            return cents > 0 ? $"{dollars} dollars and {Cardinal(cents)} cents" : $"{dollars} dollars";
        });

        // 4. Abbreviations, whole tokens only.
        s = AbbreviationPattern.Replace(s, m => AbbreviationSaid[m.Groups[1].Value]);
        s = NumberSign.Replace(s, "number ");
        s = Hash.Replace(s, m => $"number {Number(m.Groups[1].Value)}");
        s = s.Replace(" @ ", " at ").Replace(" & ", " and ");

        // 5. Seasons and heights before the records: "2026-27" → "twenty twenty-six, twenty-seven"; 6'8" → "six-eight".
        s = SeasonSpan.Replace(s, m => Season(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)));
        s = Height.Replace(s, m => $"{Ones[int.Parse(m.Groups[1].Value)]}-{Cardinal(int.Parse(m.Groups[2].Value))}");

        // 6. Records and scores: "17-15" → "seventeen and fifteen"; after a score word, "seventeen to fifteen".
        var text = s;
        s = Record.Replace(s, m =>
        {
            var lastWord = LastWord.Match(text[..m.Index].TrimEnd()).Groups[1].Value;
            var joiner = ScoreWords.Contains(lastWord) ? "to" : "and";
            return $"{Cardinal(int.Parse(m.Groups[1].Value))} {joiner} {Cardinal(int.Parse(m.Groups[2].Value))}";
        });

        // 7. Ordinals, percentages, shooting averages, signs.
        s = OrdinalNumber.Replace(s, m => m.Groups[1].Value.Length > 15 ? Number(m.Groups[1].Value) : Ordinal(long.Parse(m.Groups[1].Value)));
        s = Percent.Replace(s, m => $"{Decimal(m.Groups[1].Value)} percent");
        s = ShootingAverage.Replace(s, m => Average(m.Groups[1].Value));
        s = Plus.Replace(s, m => $"plus {Decimal(m.Groups[1].Value)}");
        s = Minus.Replace(s, m => $"minus {Decimal(m.Groups[1].Value)}");

        // 8. Years (not before a counting word), then every other number.
        s = YearNumber.Replace(s, m => Year(int.Parse(m.Groups[1].Value)));
        s = Grouped.Replace(s, m => Number(m.Value));
        s = DecimalNumber.Replace(s, m => Decimal(m.Value));
        s = WholeNumber.Replace(s, m => Number(m.Value));

        // 9. Screen punctuation to pauses.
        s = s.Replace(" · ", ", ").Replace("·", ", ").Replace(" | ", ", ").Replace(" / ", " or ");
        s = Spaces.Replace(s, " ").Trim();
        s = SpaceBeforePunctuation.Replace(s, "$1");

        // 10. The held names go back, as misaki's markup.
        if (held.Count > 0) s = Held.Replace(s, m => held[Index(m.Groups[1].Value)]);
        return s;
    }

    /// <summary>A word without its accents ("Jokić" → "Jokic", "Şengün" → "Sengun").</summary>
    public static string Fold(string word)
    {
        var d = word.Normalize(NormalizationForm.FormD);
        var b = new StringBuilder(d.Length);
        foreach (var c in d) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) b.Append(c);
        return b.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>The possessive's sound after <paramref name="sound"/>: "ɪz" after a hiss, "s" after a voiceless stop,
    /// else "z".</summary>
    private static string PossessiveSound(string sound)
    {
        var last = sound.TrimEnd('ˈ', 'ˌ', 'ᵊ').LastOrDefault();
        if (sound.EndsWith("ts") || "szʃʒʧʤ".Contains(last)) return "ɪz";
        return "ptkfθ".Contains(last) ? "s" : "z";
    }

    // A held name's place as letters only, so no step above (numbers, abbreviations) can touch it.
    private static string Letters(int i) { var s = ""; do { s = (char)('a' + i % 26) + s; i /= 26; } while (i > 0); return s; }
    private static int Index(string letters) => letters.Aggregate(0, (n, c) => n * 26 + (c - 'a'));

    /// <summary>A whole number in words: 41 → "forty-one", 1234 → "one thousand two hundred thirty-four".</summary>
    public static string Cardinal(long n)
    {
        if (n < 0) return "minus " + Cardinal(-n);
        if (n < 20) return Ones[n];
        if (n < 100) return Tens[n / 10] + (n % 10 == 0 ? "" : "-" + Ones[n % 10]);
        if (n < 1000) return Ones[n / 100] + " hundred" + (n % 100 == 0 ? "" : " " + Cardinal(n % 100));
        foreach (var (size, word) in new[] { (1_000_000_000_000L, "trillion"), (1_000_000_000L, "billion"), (1_000_000L, "million"), (1_000L, "thousand") })
            if (n >= size) return Cardinal(n / size) + " " + word + (n % size == 0 ? "" : " " + Cardinal(n % size));
        return n.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>1 → "first", 22 → "twenty-second", 100 → "one hundredth".</summary>
    public static string Ordinal(long n)
    {
        var words = Cardinal(n);
        var cut = Math.Max(words.LastIndexOf(' '), words.LastIndexOf('-')) + 1;
        var (head, last) = (words[..cut], words[cut..]);
        var said = last switch
        {
            "one" => "first", "two" => "second", "three" => "third", "five" => "fifth", "eight" => "eighth",
            "nine" => "ninth", "twelve" => "twelfth",
            _ when last.EndsWith('y') => last[..^1] + "ieth",
            _ => last + "th",
        };
        return head + said;
    }

    /// <summary>"41.25" → "forty-one point two five"; "7" → "seven"; "0.5" → "zero point five".</summary>
    public static string Decimal(string number)
    {
        var parts = number.Split('.');
        var whole = Number(parts[0]);
        if (parts.Length < 2 || parts[1].TrimEnd('0').Length == 0) return whole;
        return whole + " point " + string.Join(" ", parts[1].Select(c => Ones[c - '0']));
    }

    /// <summary>A year as it's said: 2027 → "twenty twenty-seven", 2005 → "two thousand five", 1985 → "nineteen eighty-five".</summary>
    public static string Year(int y)
    {
        if (y >= 2000 && y < 2010) return Cardinal(y);
        var (hi, lo) = (y / 100, y % 100);
        return lo == 0 ? Cardinal(hi) + " hundred" : $"{Cardinal(hi)} {TwoDigits(lo)}";
    }

    /// <summary>Digits in words, safely: up to 15 digits as a number (commas allowed), longer runs digit by digit.</summary>
    private static string Number(string digits)
    {
        var plain = digits.Replace(",", "");
        return plain.Length is > 0 and <= 15 && long.TryParse(plain, NumberStyles.None, CultureInfo.InvariantCulture, out var n)
            ? Cardinal(n)
            : string.Join(" ", plain.Where(char.IsAsciiDigit).Select(c => Ones[c - '0']));
    }

    /// <summary>"2026-27" → "twenty twenty-six, twenty-seven"; "1999-00" → "nineteen ninety-nine, two thousand".</summary>
    private static string Season(int first, int yy)
    {
        var second = first / 100 * 100 + yy;
        if (second <= first) second += 100;
        return $"{Year(first)}, {(yy == 0 ? Year(second) : TwoDigits(yy))}";
    }

    private static string TwoDigits(int n) => n < 10 ? "oh-" + Ones[n] : Cardinal(n);

    /// <summary>A shooting average: ".379" → "three seventy-nine", ".500" → "five hundred", ".405" → "four oh-five".</summary>
    private static string Average(string three)
    {
        var (hi, lo) = (three[0] - '0', int.Parse(three[1..]));
        if (hi == 0) return "point " + string.Join(" ", three.Select(c => Ones[c - '0']));
        return lo == 0 ? $"{Ones[hi]} hundred" : $"{Ones[hi]} {TwoDigits(lo)}";
    }

    /// <summary>"Q3" → "third quarter", "H1" → "first half", "OT" → "overtime", "2OT" → "double overtime".</summary>
    private static string Period(string p) => p switch
    {
        ['Q', var q] => Ordinal(q - '0') + " quarter",
        ['H', var h] => Ordinal(h - '0') + " half",
        "OT" => "overtime",
        "2OT" => "double overtime",
        "3OT" => "triple overtime",
        _ => Ordinal(p[0] - '0') + " overtime",
    };

    /// <summary>"4:12" → "four-twelve", "4:05" → "four-oh-five", "4:00" → "four minutes", "0:42" → "forty-two seconds".</summary>
    private static string Clock(int minutes, int seconds)
    {
        if (minutes == 0) return seconds == 1 ? "one second" : Cardinal(seconds) + " seconds";
        if (seconds == 0) return minutes == 1 ? "one minute" : Cardinal(minutes) + " minutes";
        return $"{Cardinal(minutes)}-{(seconds < 10 ? "oh-" + Ones[seconds] : Cardinal(seconds))}";
    }

    /// <summary>The longest stretch of text the voice is given at once: lines are split at sentence ends so each piece
    /// stays well under the model's 510-token limit.</summary>
    public static IReadOnlyList<string> Pieces(string said, int maxChars = 220)
    {
        var pieces = new List<string>();
        var current = new StringBuilder();
        foreach (Match m in Sentence.Matches(said))
        {
            var sentence = m.Value;
            if (current.Length > 0 && current.Length + sentence.Length > maxChars) { pieces.Add(current.ToString().Trim()); current.Clear(); }
            while (sentence.Length > maxChars)
            {
                var cut = sentence.LastIndexOf(',', maxChars - 1);
                if (cut < maxChars / 3) cut = sentence.LastIndexOf(' ', maxChars - 1);
                if (cut <= 0) cut = maxChars - 1;
                pieces.Add(sentence[..(cut + 1)].Trim());
                sentence = sentence[(cut + 1)..];
            }
            current.Append(sentence);
        }
        if (current.ToString().Trim() is { Length: > 0 } rest) pieces.Add(rest);
        return pieces;
    }
}
