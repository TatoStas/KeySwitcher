using KeySwitcher.Core.Models;

namespace KeySwitcher.Core.Language;

public sealed record DetectionResult(
    bool ShouldSwitch,
    LanguageCode TargetLanguage,
    string ReplacementText,
    string Reason);

public sealed class LanguageDetector
{
    private readonly IReadOnlyDictionary<LanguageCode, LanguageModel> _models;

    private static readonly char[] TrailingPunctuation = ['.', ',', '!', '?', ';', ':'];

    public LanguageDetector(IReadOnlyDictionary<LanguageCode, LanguageModel> models)
    {
        _models = models;
    }

    public DetectionResult Detect(
        LanguageCode currentLanguage,
        IReadOnlyDictionary<LanguageCode, string> candidates,
        AppSettings settings,
        LanguageCode? preferredCyrillic = null,
        LanguageCode? preferredLatin = null)
    {
        if (!candidates.TryGetValue(currentLanguage, out string? currentRaw) || string.IsNullOrEmpty(currentRaw))
        {
            // Even if currentLanguage is Unknown, we can still evaluate known candidates
            currentRaw = string.Empty;
        }

        if (!string.IsNullOrEmpty(currentRaw) && settings.IgnoredWords.Contains(currentRaw.Trim(TrailingPunctuation)))
        {
            return NoSwitch("Ignored word");
        }

        if (LooksLikeCodeOrNumber(currentRaw))
        {
            return NoSwitch("Code/number token");
        }

        var currentEval = currentLanguage != LanguageCode.Unknown && !string.IsNullOrEmpty(currentRaw)
            ? Evaluate(currentLanguage, currentRaw)
            : CandidateScore.Invalid(currentLanguage);

        // Strong anti-false-positive rule: if the current layout already produced a genuine common word, never auto-switch.
        // Rare/acronym tokens (< 3.6 Zipf, e.g. "dct", "ghb", "dsl", "єто", "еру") or non-prose short prefixes before punctuation
        // (e.g. "ve;" -> "муж", "dc." -> "всю", "le," -> "дуб") can still be overridden by a strong target word.
        bool isGenuinePunctuatedCurrent = !currentEval.HadTrailingPunctuation
            || IsGenuinePunctuatedToken(currentLanguage, currentRaw, currentEval);

        bool canOverrideWeakCurrent = currentEval.IsValidAlphabet
            && currentEval.InDictionary
            && !currentEval.IsFolded
            && (!isGenuinePunctuatedCurrent || currentEval.WordZipf < 3.6f);

        if (currentEval.IsValidAlphabet && currentEval.InDictionary && !currentEval.IsFolded && !canOverrideWeakCurrent)
        {
            return NoSwitch("Valid in current language");
        }

        CandidateScore? best = null;
        CandidateScore? secondBest = null;

        foreach (var (lang, rawText) in candidates)
        {
            if (lang == currentLanguage || lang == LanguageCode.Unknown) continue;
            if (!settings.EnabledLanguages.Contains(lang)) continue;
            if (string.IsNullOrEmpty(rawText)) continue;

            // Policy guards for intra-group switching
            if (currentLanguage == LanguageCode.Pl && lang == LanguageCode.En && !settings.SwitchPlToEnByDictionary)
                continue;
            if (currentLanguage == LanguageCode.En && lang == LanguageCode.Pl && !settings.SwitchEnToPlByDictionary)
                continue;
            if (!settings.AutoSwitchRuUk && currentLanguage.IsCyrillic() && lang.IsCyrillic())
                continue;

            var eval = Evaluate(lang, rawText);
            if (!eval.IsValidAlphabet) continue;
            if (eval.CoreLength < settings.MinWordLengthForAutoSwitch) continue;
            if (eval.HadTrailingPunctuation && string.Equals(rawText, currentRaw, StringComparison.Ordinal))
                continue;

            // Intra-Latin EN -> PL requires a real Polish signal (dictionary/folded word or Polish diacritic)
            if (currentLanguage == LanguageCode.En && lang == LanguageCode.Pl && !eval.InDictionary && !eval.HasUniqueMarkers)
                continue;

            if (best is null || IsBetterThan(eval, best, preferredCyrillic, preferredLatin))
            {
                secondBest = best;
                best = eval;
            }
            else if (secondBest is null || IsBetterThan(eval, secondBest, preferredCyrillic, preferredLatin))
            {
                secondBest = eval;
            }
        }

        if (best is null)
            return NoSwitch("No valid target candidate");

        // Decide if the best candidate beats current decisively
        if (!currentEval.IsValidAlphabet)
        {
            // Current layout produced illegal characters (e.g. ';bnnz' in EN -> 'життя' in UK, or 'руддщ' vs 'hello')
            if (best.InDictionary || best.HasUniqueMarkers || (best.CoreLength >= 3 && best.TrigramScore > -8.2f))
            {
                return new DetectionResult(true, best.Language, best.NormalizedOutput,
                    $"Current invalid, matched {best.Language.ShortCode()} ({best.Score:F1})");
            }
            return NoSwitch("Current invalid, target confidence too low");
        }

        float margin = best.Score - currentEval.Score;

        // If target is a real dictionary word and current is NOT in dictionary
        if (best.InDictionary && !currentEval.InDictionary)
        {
            // Avoid switching EN -> PL for random unknown English words unless PL exact or strong folded match
            if (best.IsFolded && currentEval.TrigramScore > -7.2f && best.Score - currentEval.Score < 8.0f)
                return NoSwitch("Folded PL vs plausible current word");

            if (margin >= 5.0f)
            {
                return new DetectionResult(true, best.Language, best.NormalizedOutput,
                    $"Dict match {best.Language.ShortCode()} (+{margin:F1})");
            }
        }

        // Override weak/acronym current-language token (e.g. "dct" -> "все", "ghb" -> "при", "dsl" -> "від", "єто" -> "это", "еру" -> "the")
        // or non-prose short token followed by layout-ambiguous punctuation (e.g. "ve;" -> "муж", "dc." -> "всю", "le," -> "дуб")
        if (canOverrideWeakCurrent
            && best.InDictionary
            && !best.IsFolded
            && !IsRepeatedCharFiller(best.NormalizedOutput))
        {
            if (!isGenuinePunctuatedCurrent && !best.HadTrailingPunctuation && best.WordZipf >= 3.5f)
            {
                return new DetectionResult(true, best.Language, best.NormalizedOutput,
                    $"Full-word {best.Language.ShortCode()} ({best.WordZipf:F1}) over punctuated {currentLanguage.ShortCode()}");
            }

            if (isGenuinePunctuatedCurrent)
            {
                float zipfGap = best.WordZipf - currentEval.WordZipf;
                bool strongCyrillic3LetterOverride = best.Language.IsCyrillic()
                    && best.CoreLength == 3
                    && best.WordZipf >= 4.2f
                    && currentEval.WordZipf < 3.4f
                    && zipfGap >= 1.7f;
                bool strongGeneralOverride = best.WordZipf >= 4.5f
                    && zipfGap >= 1.8f
                    && (margin >= 5.0f || (best.Language.IsCyrillic() && best.CoreLength == 3));

                if (strongCyrillic3LetterOverride || strongGeneralOverride)
                {
                    return new DetectionResult(true, best.Language, best.NormalizedOutput,
                        $"Strong {best.Language.ShortCode()} ({best.WordZipf:F1}) over weak {currentLanguage.ShortCode()} ({currentEval.WordZipf:F1})");
                }
            }
        }

        if (currentEval.IsValidAlphabet && currentEval.InDictionary && !currentEval.IsFolded)
        {
            return NoSwitch("Valid in current language");
        }

        // Neither in dictionary: switch only for longer words (4+) with decisive trigram/marker superiority
        if (best.CoreLength >= 4 && margin >= 4.5f && currentEval.TrigramScore < -8.2f && best.TrigramScore > -7.8f)
        {
            return new DetectionResult(true, best.Language, best.NormalizedOutput,
                $"Trigram match {best.Language.ShortCode()} (+{margin:F1})");
        }

        // Unique marker letter (e.g. AltGr Polish diacritic or UK і/ї/є/ґ when RU had ъ/ы/э)
        if (best.HasUniqueMarkers && currentEval.TrigramScore < -8.0f && margin >= 3.5f)
        {
            return new DetectionResult(true, best.Language, best.NormalizedOutput,
                $"Unique marker {best.Language.ShortCode()} (+{margin:F1})");
        }

        _ = secondBest;
        return NoSwitch($"Margin insufficient ({margin:F1})");
    }

    private static bool IsBetterThan(
        CandidateScore a,
        CandidateScore b,
        LanguageCode? preferredCyrillic,
        LanguageCode? preferredLatin)
    {
        float diff = a.Score - b.Score;
        if (Math.Abs(diff) > 0.75f)
            return diff > 0;

        // Tie-breaker when e.g. "мама" matches both RU and UK equally well
        if (a.Language.IsCyrillic() && b.Language.IsCyrillic() && preferredCyrillic is not null)
        {
            if (a.Language == preferredCyrillic) return true;
            if (b.Language == preferredCyrillic) return false;
        }

        if (a.Language.IsLatin() && b.Language.IsLatin() && preferredLatin is not null)
        {
            if (a.Language == preferredLatin) return true;
            if (b.Language == preferredLatin) return false;
        }

        return diff > 0;
    }

    public CandidateScore Evaluate(LanguageCode lang, string rawText)
    {
        if (!_models.TryGetValue(lang, out var model) || string.IsNullOrEmpty(rawText))
            return CandidateScore.Invalid(lang);

        // Strip trailing punctuation if it's not part of a valid alphabet word
        string lowerRaw = rawText.ToLowerInvariant();
        string core = lowerRaw;
        bool hadTrailingPunct = false;
        if (!IsValidAlphabet(lang, lowerRaw))
        {
            string trimmed = lowerRaw.TrimEnd(TrailingPunctuation);
            if (trimmed.Length == 0 || !IsValidAlphabet(lang, trimmed))
                return CandidateScore.Invalid(lang);
            core = trimmed;
            hadTrailingPunct = trimmed.Length < lowerRaw.Length;
        }

        bool inDict = model.TryGetWordZipf(core, out float zipf, out bool isFolded);
        float tri = model.ScoreTrigrams(core);
        bool hasMarkers = HasLanguageUniqueMarkers(lang, core);

        float score = tri;
        if (inDict)
        {
            score += isFolded ? (14.0f + zipf * 0.8f) : (20.0f + zipf);
        }

        if (hasMarkers)
        {
            score += lang == LanguageCode.Pl ? 8.0f : 6.0f;
        }

        return new CandidateScore(
            lang,
            IsValidAlphabet: true,
            InDictionary: inDict,
            IsFolded: isFolded,
            HasUniqueMarkers: hasMarkers,
            CoreLength: core.Length,
            TrigramScore: tri,
            Score: score,
            NormalizedOutput: rawText,
            WordZipf: inDict ? zipf : 0f,
            HadTrailingPunctuation: hadTrailingPunct);
    }

    public static bool IsValidAlphabet(LanguageCode lang, string lower)
    {
        if (string.IsNullOrEmpty(lower)) return false;

        for (int i = 0; i < lower.Length; i++)
        {
            char c = lower[i];
            bool ok = lang switch
            {
                LanguageCode.En => c is >= 'a' and <= 'z',
                LanguageCode.Pl => (c is >= 'a' and <= 'z') || c is 'ą' or 'ć' or 'ę' or 'ł' or 'ń' or 'ó' or 'ś' or 'ź' or 'ż',
                LanguageCode.Ru => (c is >= 'а' and <= 'я') || c == 'ё',
                LanguageCode.Uk => (c is >= 'а' and <= 'я' && c is not 'ы' and not 'э' and not 'ъ')
                                   || c is 'є' or 'і' or 'ї' or 'ґ'
                                   || (c == '\'' && i > 0 && i < lower.Length - 1),
                _ => false
            };

            if (!ok) return false;
        }

        return true;
    }

    private static bool HasLanguageUniqueMarkers(LanguageCode lang, string lower)
    {
        foreach (char c in lower)
        {
            switch (lang)
            {
                case LanguageCode.Pl when c is 'ą' or 'ć' or 'ę' or 'ł' or 'ń' or 'ó' or 'ś' or 'ź' or 'ż':
                    return true;
                case LanguageCode.Uk when c is 'є' or 'і' or 'ї' or 'ґ':
                    return true;
                case LanguageCode.Ru when c is 'ы' or 'э' or 'ъ' or 'ё':
                    return true;
            }
        }
        return false;
    }

    private static bool LooksLikeCodeOrNumber(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;

        int upperAfterFirst = 0;
        bool hasLower = false;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (char.IsDigit(c)) return true;
            if (c is '@' or '/' or '\\' or '_' or '=' or '+' or '<' or '>' or '*' or '#') return true;
            if (char.IsLower(c)) hasLower = true;
            if (i > 0 && char.IsUpper(c)) upperAfterFirst++;
        }

        // CamelCase / PascalCase like GetKey, myVar (not ALL CAPS like ПРИВЕТ)
        return hasLower && upperAfterFirst > 0;
    }

    private static bool IsGenuinePunctuatedToken(LanguageCode lang, string rawText, CandidateScore eval)
    {
        if (eval.CoreLength >= 3)
            return eval.WordZipf >= 3.8f;

        if (rawText.EndsWith(';'))
            return false;

        if (lang == LanguageCode.En)
        {
            string lowerCore = eval.NormalizedOutput.TrimEnd(TrailingPunctuation).ToLowerInvariant();
            return lowerCore is "i" or "a" or "it" or "he" or "we" or "me" or "be" or "do" or "go"
                or "no" or "so" or "us" or "am" or "oh" or "hi" or "ok" or "my" or "by" or "up"
                or "in" or "on" or "at" or "to" or "of" or "is" or "as" or "or" or "if" or "an";
        }

        return eval.WordZipf >= 5.0f;
    }

    private static bool IsRepeatedCharFiller(string text)
    {
        if (text.Length < 2) return false;
        char first = char.ToLowerInvariant(text[0]);
        for (int i = 1; i < text.Length; i++)
        {
            if (char.ToLowerInvariant(text[i]) != first)
                return false;
        }
        return true;
    }

    private static DetectionResult NoSwitch(string reason) =>
        new(false, LanguageCode.Unknown, string.Empty, reason);

    public sealed record CandidateScore(
        LanguageCode Language,
        bool IsValidAlphabet,
        bool InDictionary,
        bool IsFolded,
        bool HasUniqueMarkers,
        int CoreLength,
        float TrigramScore,
        float Score,
        string NormalizedOutput,
        float WordZipf = 0f,
        bool HadTrailingPunctuation = false)
    {
        public static CandidateScore Invalid(LanguageCode lang) =>
            new(lang, false, false, false, false, 0, -100f, -1000f, string.Empty, 0f, false);
    }
}
