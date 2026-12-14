using KeySwitcher.Core.Models;

namespace KeySwitcher.Core.Language;

public sealed record TypoCorrectionResult(
    bool ShouldCorrect,
    string CorrectedText,
    float Score);

/// <summary>
/// Fast Damerau-Levenshtein distance-1 typo corrector using the language's
/// embedded frequency dictionary, with strict anti-false-positive thresholds.
/// </summary>
public sealed class TypoCorrector
{
    private readonly IReadOnlyDictionary<LanguageCode, LanguageModel> _models;

    private static readonly IReadOnlyDictionary<LanguageCode, string> Alphabets =
        new Dictionary<LanguageCode, string>
        {
            [LanguageCode.En] = "abcdefghijklmnopqrstuvwxyz",
            [LanguageCode.Pl] = "aąbcćdeęfghijklłmnńoópqrsśtuvwxyzźż",
            [LanguageCode.Ru] = "абвгдеёжзийклмнопрстуфхцчшщъыьэюя",
            [LanguageCode.Uk] = "абвгґдеєжзиіїйклмнопрстуфхцчшщьюя'"
        };

    public TypoCorrector(IReadOnlyDictionary<LanguageCode, LanguageModel> models)
    {
        _models = models;
    }

    public TypoCorrectionResult TryCorrect(
        LanguageCode lang,
        string originalWord,
        AppSettings settings)
    {
        if (lang == LanguageCode.Unknown || string.IsNullOrEmpty(originalWord))
            return NoFix;

        if (!_models.TryGetValue(lang, out var model) || !Alphabets.TryGetValue(lang, out string? alphabet))
            return NoFix;

        if (originalWord.Length < 4 || originalWord.Length > 28)
            return NoFix;

        if (settings.IgnoredWords.Contains(originalWord))
            return NoFix;

        if (LooksLikeCodeOrName(originalWord))
            return NoFix;

        string lower = originalWord.ToLowerInvariant();
        if (!LanguageDetector.IsValidAlphabet(lang, lower))
            return NoFix;

        // Word already exists in dictionary (or PL ASCII-folded dictionary) -> never touch it
        if (model.TryGetWordZipf(lower, out _, out _))
            return NoFix;

        var candidates = new Dictionary<string, float>(StringComparer.Ordinal);

        // 1. Adjacent transpositions (highest confidence, e.g. "teh" -> "the", "приевт" -> "привет")
        for (int i = 0; i < lower.Length - 1; i++)
        {
            if (lower[i] == lower[i + 1]) continue;
            Span<char> buf = lower.ToCharArray();
            (buf[i], buf[i + 1]) = (buf[i + 1], buf[i]);
            ConsiderCandidate(new string(buf), bonus: 0.65f, model, candidates);
        }

        // 2. Single character deletions (extra letter typed, e.g. "helllo" -> "hello")
        for (int i = 0; i < lower.Length; i++)
        {
            string del = lower.Remove(i, 1);
            bool isDuplicateRemoval = (i > 0 && lower[i] == lower[i - 1])
                                      || (i + 1 < lower.Length && lower[i] == lower[i + 1]);
            ConsiderCandidate(del, bonus: isDuplicateRemoval ? 0.45f : 0.15f, model, candidates);
        }

        // 3. Single character substitutions
        Span<char> subBuf = lower.ToCharArray();
        for (int i = 0; i < lower.Length; i++)
        {
            char orig = lower[i];
            foreach (char ch in alphabet)
            {
                if (ch == orig) continue;
                subBuf[i] = ch;
                ConsiderCandidate(new string(subBuf), bonus: 0.0f, model, candidates);
            }
            subBuf[i] = orig;
        }

        // 4. Single character insertions (missed letter, e.g. "helo" -> "hello", "прювет" / "привт" -> "привет")
        Span<char> insBuf = new char[lower.Length + 1];
        for (int i = 0; i <= lower.Length; i++)
        {
            lower.AsSpan(0, i).CopyTo(insBuf);
            lower.AsSpan(i).CopyTo(insBuf[(i + 1)..]);
            foreach (char ch in alphabet)
            {
                insBuf[i] = ch;
                bool isDoubled = (i > 0 && insBuf[i - 1] == ch) || (i + 1 < insBuf.Length && insBuf[i + 1] == ch);
                ConsiderCandidate(new string(insBuf), bonus: isDoubled ? 0.35f : 0.0f, model, candidates);
            }
        }

        if (candidates.Count == 0)
            return NoFix;

        var ordered = candidates.OrderByDescending(kv => kv.Value).ToList();
        var best = ordered[0];

        // Require the corrected word to be genuinely common
        if (best.Value < 4.15f)
            return NoFix;

        // Avoid ambiguous edits unless the top candidate is clearly dominant
        if (ordered.Count > 1 && (best.Value - ordered[1].Value) < 0.65f)
            return NoFix;

        string fixedText = ApplyCasing(originalWord, best.Key);
        return new TypoCorrectionResult(true, fixedText, best.Value);
    }

    private static void ConsiderCandidate(
        string candidate,
        float bonus,
        LanguageModel model,
        Dictionary<string, float> candidates)
    {
        if (!model.TryGetWordZipf(candidate, out float zipf, out bool isFolded) || isFolded)
            return;

        if (zipf < 3.8f)
            return;

        float score = zipf + bonus;
        if (!candidates.TryGetValue(candidate, out float existing) || score > existing)
            candidates[candidate] = score;
    }

    public static string ApplyCasing(string template, string lowerReplacement)
    {
        if (string.IsNullOrEmpty(template) || string.IsNullOrEmpty(lowerReplacement))
            return lowerReplacement;

        bool allUpper = true;
        bool hasLetter = false;
        foreach (char c in template)
        {
            if (char.IsLetter(c))
            {
                hasLetter = true;
                if (!char.IsUpper(c))
                {
                    allUpper = false;
                    break;
                }
            }
        }

        if (hasLetter && allUpper && template.Length > 1)
            return lowerReplacement.ToUpperInvariant();

        if (char.IsUpper(template[0]))
            return char.ToUpperInvariant(lowerReplacement[0]) + lowerReplacement[1..];

        return lowerReplacement;
    }

    private static bool LooksLikeCodeOrName(string word)
    {
        bool hasLower = false;
        int upperAfterFirst = 0;
        for (int i = 0; i < word.Length; i++)
        {
            char c = word[i];
            if (char.IsDigit(c)) return true;
            if (char.IsLower(c)) hasLower = true;
            if (i > 0 && char.IsUpper(c)) upperAfterFirst++;
        }
        return hasLower && upperAfterFirst > 0;
    }

    private static TypoCorrectionResult NoFix => new(false, string.Empty, 0f);
}
