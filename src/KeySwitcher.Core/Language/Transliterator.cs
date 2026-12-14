using KeySwitcher.Core.Models;

namespace KeySwitcher.Core.Language;

public sealed record TransliterationResult(
    bool Matched,
    LanguageCode TargetLanguage,
    string CyrillicText,
    float ZipfScore);

/// <summary>
/// Translates Latin-script Russian/Ukrainian transliteration (e.g. "privet" -> "привет",
/// "pryvit" -> "привіт", "dyakuyu" -> "дякую") using digraph rules validated against
/// the embedded frequency dictionaries.
/// </summary>
public sealed class Transliterator
{
    private const int MaxExpansions = 192;

    private readonly IReadOnlyDictionary<LanguageCode, LanguageModel> _models;

    private static readonly (string Lat, string[] Cyr)[] RuRules =
    [
        ("shch", ["щ"]),
        ("sch", ["щ"]),
        ("sh", ["ш"]),
        ("zh", ["ж"]),
        ("ch", ["ч"]),
        ("kh", ["х"]),
        ("ts", ["ц"]),
        ("yu", ["ю"]),
        ("ju", ["ю"]),
        ("iu", ["ю"]),
        ("ya", ["я"]),
        ("ja", ["я"]),
        ("ia", ["я"]),
        ("yo", ["ё", "йо"]),
        ("jo", ["ё", "йо"]),
        ("ye", ["е"]),
        ("je", ["е"]),
        ("iy", ["ий"]),
        ("ij", ["ий"]),
        ("yy", ["ый"]),
        ("yj", ["ый"]),
        ("a", ["а"]),
        ("b", ["б"]),
        ("c", ["ц", "к"]),
        ("d", ["д"]),
        ("e", ["е", "э"]),
        ("f", ["ф"]),
        ("g", ["г"]),
        ("h", ["х", "г"]),
        ("i", ["и", "й"]),
        ("j", ["й", "ж"]),
        ("k", ["к"]),
        ("l", ["л"]),
        ("m", ["м"]),
        ("n", ["н"]),
        ("o", ["о"]),
        ("p", ["п"]),
        ("q", ["к"]),
        ("r", ["р"]),
        ("s", ["с"]),
        ("t", ["т"]),
        ("u", ["у"]),
        ("v", ["в"]),
        ("w", ["в"]),
        ("x", ["кс"]),
        ("y", ["ы", "й", "и"]),
        ("z", ["з"]),
        ("'", ["ь", "ъ"])
    ];

    private static readonly (string Lat, string[] Cyr)[] UkRules =
    [
        ("shch", ["щ"]),
        ("sch", ["щ"]),
        ("sh", ["ш"]),
        ("zh", ["ж"]),
        ("ch", ["ч"]),
        ("kh", ["х"]),
        ("ts", ["ц"]),
        ("yu", ["ю"]),
        ("ju", ["ю"]),
        ("iu", ["ю"]),
        ("ya", ["я"]),
        ("ja", ["я"]),
        ("ia", ["я"]),
        ("ye", ["є", "е"]),
        ("je", ["є", "е"]),
        ("ie", ["є", "е"]),
        ("yi", ["ї"]),
        ("ji", ["ї"]),
        ("yo", ["йо"]),
        ("io", ["йо"]),
        ("iy", ["ій", "ий"]),
        ("ij", ["ій", "ий"]),
        ("yy", ["ий"]),
        ("a", ["а"]),
        ("b", ["б"]),
        ("c", ["ц", "к"]),
        ("d", ["д"]),
        ("e", ["е", "є"]),
        ("f", ["ф"]),
        ("g", ["г", "ґ"]),
        ("h", ["г", "х"]),
        ("i", ["і", "и", "й"]),
        ("j", ["й", "ж"]),
        ("k", ["к"]),
        ("l", ["л"]),
        ("m", ["м"]),
        ("n", ["н"]),
        ("o", ["о"]),
        ("p", ["п"]),
        ("q", ["к"]),
        ("r", ["р"]),
        ("s", ["с"]),
        ("t", ["т"]),
        ("u", ["у"]),
        ("v", ["в"]),
        ("w", ["в"]),
        ("x", ["кс"]),
        ("y", ["и", "й", "і"]),
        ("z", ["з"]),
        ("'", ["'", "ь"])
    ];

    public Transliterator(IReadOnlyDictionary<LanguageCode, LanguageModel> models)
    {
        _models = models;
    }

    public TransliterationResult TryTransliterate(
        string originalWord,
        AppSettings settings,
        bool isManualTrigger,
        LanguageCode? preferredCyrillic = null)
    {
        if (string.IsNullOrWhiteSpace(originalWord))
            return NoMatch;

        string lower = originalWord.ToLowerInvariant();
        if (!IsAsciiTranslitInput(lower))
            return NoMatch;

        if (!isManualTrigger)
        {
            if (lower.Length < 4)
                return NoMatch;

            // Never auto-transliterate valid English or Polish words
            if (_models.TryGetValue(LanguageCode.En, out var enModel) && enModel.TryGetWordZipf(lower, out _, out _))
                return NoMatch;
            if (settings.EnabledLanguages.Contains(LanguageCode.Pl)
                && _models.TryGetValue(LanguageCode.Pl, out var plModel)
                && plModel.TryGetWordZipf(lower, out _, out _))
                return NoMatch;
        }

        var targets = new List<(LanguageCode Lang, string Word, float Zipf)>();

        if (settings.EnabledLanguages.Contains(LanguageCode.Ru) && _models.TryGetValue(LanguageCode.Ru, out var ruModel))
        {
            if (TryFindBestMatch(lower, RuRules, ruModel, out string ruWord, out float ruZipf))
                targets.Add((LanguageCode.Ru, ruWord, ruZipf));
        }

        if (settings.EnabledLanguages.Contains(LanguageCode.Uk) && _models.TryGetValue(LanguageCode.Uk, out var ukModel))
        {
            if (TryFindBestMatch(lower, UkRules, ukModel, out string ukWord, out float ukZipf))
                targets.Add((LanguageCode.Uk, ukWord, ukZipf));
        }

        if (targets.Count == 0)
            return NoMatch;

        // Pick best score, using preferredCyrillic on near-ties (e.g. "mama")
        var best = targets[0];
        if (targets.Count == 2)
        {
            float diff = targets[0].Zipf - targets[1].Zipf;
            if (Math.Abs(diff) <= 0.35f && preferredCyrillic is not null)
            {
                best = targets.FirstOrDefault(t => t.Lang == preferredCyrillic, best);
            }
            else if (diff < 0)
            {
                best = targets[1];
            }
        }

        float minZipf = isManualTrigger ? 1.5f : 3.6f;
        if (best.Zipf < minZipf)
            return NoMatch;

        string cased = TypoCorrector.ApplyCasing(originalWord, best.Word);
        return new TransliterationResult(true, best.Lang, cased, best.Zipf);
    }

    private static bool TryFindBestMatch(
        string lowerLatin,
        (string Lat, string[] Cyr)[] rules,
        LanguageModel model,
        out string bestWord,
        out float bestZipf)
    {
        bestWord = string.Empty;
        bestZipf = -1f;

        var candidates = new HashSet<string>(StringComparer.Ordinal);
        var buffer = new List<string>(lowerLatin.Length);
        Expand(lowerLatin, 0, rules, buffer, candidates);

        foreach (string cand in candidates)
        {
            if (model.TryGetWordZipf(cand, out float zipf, out bool folded) && !folded)
            {
                if (zipf > bestZipf)
                {
                    bestZipf = zipf;
                    bestWord = cand;
                }
            }
        }

        return bestZipf > 0f;
    }

    private static void Expand(
        string input,
        int index,
        (string Lat, string[] Cyr)[] rules,
        List<string> acc,
        HashSet<string> results)
    {
        if (results.Count >= MaxExpansions)
            return;

        if (index == input.Length)
        {
            results.Add(string.Concat(acc));
            return;
        }

        foreach (var (lat, cyrOptions) in rules)
        {
            if (index + lat.Length > input.Length) continue;
            if (!input.AsSpan(index, lat.Length).SequenceEqual(lat)) continue;

            foreach (string cyr in cyrOptions)
            {
                acc.Add(cyr);
                Expand(input, index + lat.Length, rules, acc, results);
                acc.RemoveAt(acc.Count - 1);
                if (results.Count >= MaxExpansions)
                    return;
            }
        }
    }

    private static bool IsAsciiTranslitInput(string lower)
    {
        if (lower.Length == 0) return false;
        bool hasLetter = false;
        foreach (char c in lower)
        {
            if (c is >= 'a' and <= 'z')
            {
                hasLetter = true;
                continue;
            }
            if (c == '\'') continue;
            return false;
        }
        return hasLetter;
    }

    private static TransliterationResult NoMatch => new(false, LanguageCode.Unknown, string.Empty, 0f);
}
