using KeySwitcher.Core.Language;
using KeySwitcher.Core.Models;

namespace KeySwitcher.Core.Engine;

public enum SwitchKind
{
    AutoLayout,
    ManualLayout,
    Transliterate,
    TypoFix,
    CaseFix,
    Undo
}

public sealed record SwitchEventInfo(
    DateTime TimestampUtc,
    string OriginalText,
    LanguageCode OriginalLanguage,
    string NewText,
    LanguageCode NewLanguage,
    SwitchKind Kind,
    string Reason)
{
    public bool WasManual => Kind is SwitchKind.ManualLayout or SwitchKind.Undo;
}

public sealed class SwitcherEngine
{
    private const uint VkBack = 0x08;
    private const uint VkTab = 0x09;
    private const uint VkReturn = 0x0D;
    private const uint VkShift = 0x10;
    private const uint VkLShift = 0xA0;
    private const uint VkRShift = 0xA1;
    private const uint VkControl = 0x11;
    private const uint VkLControl = 0xA2;
    private const uint VkRControl = 0xA3;
    private const uint VkMenu = 0x12;
    private const uint VkLMenu = 0xA4;
    private const uint VkRMenu = 0xA5;
    private const uint VkCapital = 0x14;
    private const uint VkEscape = 0x1B;
    private const uint VkSpace = 0x20;
    private const uint VkPrior = 0x21;
    private const uint VkNext = 0x22;
    private const uint VkEnd = 0x23;
    private const uint VkHome = 0x24;
    private const uint VkLeft = 0x25;
    private const uint VkUp = 0x26;
    private const uint VkRight = 0x27;
    private const uint VkDown = 0x28;
    private const uint VkDelete = 0x2E;
    private const uint VkLWin = 0x5B;
    private const uint VkRWin = 0x5C;

    private readonly IKeyboardBackend _backend;
    private readonly LanguageDetector _detector;
    private readonly Transliterator? _transliterator;
    private readonly TypoCorrector? _typoCorrector;
    private readonly WordBuffer _buffer = new();

    private AppSettings _settings;
    private LanguageCode? _lastUsedCyrillic;
    private LanguageCode? _lastUsedLatin;

    private AutoSwitchRecord? _lastAutoSwitch;
    private ManualCycleState? _manualCycle;

    private DateTime _lastShiftDownUtc = DateTime.MinValue;
    private bool _otherKeySinceShiftDown;

    public event Action<SwitchEventInfo>? Switched;

    public SwitcherEngine(
        IKeyboardBackend backend,
        LanguageDetector detector,
        AppSettings settings,
        Transliterator? transliterator = null,
        TypoCorrector? typoCorrector = null)
    {
        _backend = backend;
        _detector = detector;
        _settings = settings;
        _transliterator = transliterator;
        _typoCorrector = typoCorrector;
    }

    public AppSettings Settings
    {
        get => _settings;
        set => _settings = value;
    }

    public void OnFocusOrMouseChanged()
    {
        _buffer.ClearAll();
        _lastAutoSwitch = null;
        _manualCycle = null;
    }

    /// <summary>
    /// Processes a low-level keyboard KeyDown event.
    /// Returns true if the engine suppressed and handled the keystroke.
    /// </summary>
    public bool ProcessKeyDown(
        uint vkCode,
        uint scanCode,
        bool shift,
        bool capsLock,
        bool ctrl,
        bool alt,
        bool win,
        bool altGr)
    {
        if (IsModifierVk(vkCode))
        {
            if (vkCode is VkShift or VkLShift or VkRShift)
            {
                var now = DateTime.UtcNow;
                if (!_otherKeySinceShiftDown && (now - _lastShiftDownUtc).TotalMilliseconds is > 40 and < 350)
                {
                    _lastShiftDownUtc = DateTime.MinValue;
                    if (_settings.DoubleShiftConvertsWord && !_backend.IsPasswordFieldFocused())
                    {
                        ConvertLastWordManually();
                        return true;
                    }
                }
                else
                {
                    _lastShiftDownUtc = now;
                    _otherKeySinceShiftDown = false;
                }
            }
            return false;
        }

        _otherKeySinceShiftDown = true;

        // Manual hotkeys: Pause = layout conversion, Ctrl+Pause = transliterate Latin -> Cyrillic
        if (vkCode == _settings.ManualConvertVirtualKey && !alt && !win)
        {
            if (_backend.IsPasswordFieldFocused())
                return false;

            if (ctrl)
                return TransliterateLastWordManually();

            return ConvertLastWordManually();
        }

        if ((ctrl && !altGr) || (alt && !altGr) || win)
        {
            OnFocusOrMouseChanged();
            return false;
        }

        if (_backend.IsPasswordFieldFocused())
        {
            OnFocusOrMouseChanged();
            return false;
        }

        if (vkCode is VkLeft or VkRight or VkUp or VkDown or VkHome or VkEnd or VkPrior or VkNext or VkDelete or VkEscape)
        {
            OnFocusOrMouseChanged();
            return false;
        }

        if (vkCode == VkBack)
        {
            _manualCycle = null;

            if (_settings.UndoOnImmediateBackspace
                && _lastAutoSwitch is not null
                && (DateTime.UtcNow - _lastAutoSwitch.TimestampUtc).TotalSeconds <= 2.5)
            {
                var rec = _lastAutoSwitch;
                _lastAutoSwitch = null;
                UndoAutoSwitch(rec);
                return true;
            }

            _lastAutoSwitch = null;
            _buffer.HandleBackspace();
            return false;
        }

        bool isExcluded = _backend.IsForegroundExcluded(_settings.ExcludedProcesses);
        bool skipDueToCaps = _settings.SkipAutoSwitchOnCapsLock
            && (capsLock || _buffer.ActiveStrokes.Any(s => s.CapsLock));
        LanguageCode currentLang = _backend.GetCurrentLanguage();
        UpdateRecentLanguagePreferences(currentLang);

        // Word boundary keys: Space, Enter, Tab
        if (vkCode is VkSpace or VkReturn or VkTab)
        {
            _lastAutoSwitch = null;
            _manualCycle = null;

            if (_settings.AutoSwitchEnabled && !isExcluded && _buffer.HasActive)
            {
                if (skipDueToCaps)
                {
                    if (_settings.FixMixedCaseEnabled && TryFixMixedCase(currentLang, trailingVk: vkCode))
                    {
                        _buffer.ClearAll();
                        return true;
                    }
                }
                else
                {
                    var outcome = TryProcessActiveWordAtBoundary(currentLang, trailingVk: vkCode);
                    if (outcome == BoundaryAction.SwitchedAndBufferPreserved)
                    {
                        if (vkCode == VkSpace)
                            _buffer.CommitOnSpace();
                        else
                            _buffer.ClearAll();
                        return true;
                    }

                    if (outcome == BoundaryAction.ReplacedAndBufferCleared)
                    {
                        _buffer.ClearAll();
                        return true;
                    }
                }
            }

            if (vkCode == VkSpace)
                _buffer.CommitOnSpace();
            else
                _buffer.ClearAll();

            return false;
        }

        _lastAutoSwitch = null;
        _manualCycle = null;

        var rawStroke = new KeyStroke(vkCode, scanCode, shift, capsLock, altGr, string.Empty);

        // Instant AltGr -> Polish trigger
        if (_settings.AutoSwitchEnabled
            && _settings.SwitchEnToPlOnAltGr
            && !isExcluded
            && !skipDueToCaps
            && altGr
            && currentLang != LanguageCode.Pl
            && _settings.EnabledLanguages.Contains(LanguageCode.Pl)
            && _backend.GetInstalledLanguages().Contains(LanguageCode.Pl))
        {
            string plChar = _backend.SimulateKey(rawStroke, LanguageCode.Pl);
            if (IsPolishDiacritic(plChar))
            {
                HandleInstantAltGrPolish(rawStroke, plChar, currentLang);
                return true;
            }
        }

        string produced = _backend.SimulateKey(rawStroke, currentLang);
        if (string.IsNullOrEmpty(produced))
            return false;

        if (produced.Length == 1 && IsUniversalPunctuation(produced[0]))
        {
            bool handled = false;
            if (_settings.AutoSwitchEnabled && !isExcluded && !skipDueToCaps && _buffer.HasActive)
            {
                handled = TryProcessActiveWordAtBoundary(currentLang, trailingVk: vkCode) != BoundaryAction.None;
            }
            _buffer.ClearAll();
            return handled;
        }

        if (produced.Length == 1
            && IsLayoutAmbiguousPunctuation(produced[0])
            && _buffer.HasActive
            && currentLang != LanguageCode.Unknown)
        {
            var eval = _detector.Evaluate(currentLang, _buffer.ActiveText);
            if (eval.IsValidAlphabet && eval.InDictionary && !eval.IsFolded && eval.CoreLength >= 5 && eval.WordZipf >= 4.0f)
            {
                _buffer.ClearAll();
                return false;
            }
        }

        _buffer.Append(rawStroke with { ProducedText = produced });
        return false;
    }

    public bool ConvertLastWordManually()
    {
        if (!_buffer.TryGetConversionTarget(out var strokes, out int charsToBackspace, out int trailingSpaces))
            return false;

        var installed = _backend.GetInstalledLanguages()
            .Where(l => l != LanguageCode.Unknown && _settings.EnabledLanguages.Contains(l))
            .Distinct()
            .ToList();

        if (installed.Count < 2)
            return false;

        LanguageCode currentLang = _backend.GetCurrentLanguage();
        bool wasActive = _buffer.HasActive;

        if (_manualCycle is null || !ReferenceEquals(_manualCycle.StrokesReference, strokes))
        {
            var order = BuildManualCycleOrder(strokes, currentLang, installed);
            if (order.Count == 0) return false;
            _manualCycle = new ManualCycleState(strokes, order, 0);
        }
        else
        {
            _manualCycle = _manualCycle with { Index = (_manualCycle.Index + 1) % _manualCycle.Order.Count };
        }

        LanguageCode targetLang = _manualCycle.Order[_manualCycle.Index];

        var perKey = new List<string>(strokes.Count);
        foreach (var s in strokes)
            perKey.Add(_backend.SimulateKey(s, targetLang));

        string newWord = string.Concat(perKey);
        if (string.IsNullOrEmpty(newWord))
            return false;

        string oldText = string.Concat(strokes.Select(k => k.ProducedText));
        string replacementWithSpaces = trailingSpaces > 0 ? newWord + new string(' ', trailingSpaces) : newWord;

        _backend.ReplaceText(charsToBackspace, replacementWithSpaces, targetLang);
        _buffer.UpdateProducedTexts(perKey, wasActive);
        UpdateRecentLanguagePreferences(targetLang);
        _lastAutoSwitch = null;

        Switched?.Invoke(new SwitchEventInfo(
            DateTime.UtcNow,
            oldText,
            currentLang,
            newWord,
            targetLang,
            SwitchKind.ManualLayout,
            "Manual hotkey"));

        return true;
    }

    public bool TransliterateLastWordManually()
    {
        if (_transliterator is null)
            return false;

        if (!_buffer.TryGetConversionTarget(out var strokes, out int charsToBackspace, out int trailingSpaces))
            return false;

        string oldText = string.Concat(strokes.Select(k => k.ProducedText));
        var res = _transliterator.TryTransliterate(oldText, _settings, isManualTrigger: true, _lastUsedCyrillic);
        if (!res.Matched)
            return false;

        LanguageCode currentLang = _backend.GetCurrentLanguage();
        string replacement = trailingSpaces > 0
            ? res.CyrillicText + new string(' ', trailingSpaces)
            : res.CyrillicText;

        _backend.ReplaceText(charsToBackspace, replacement, res.TargetLanguage);
        _buffer.ClearAll();
        _manualCycle = null;
        _lastAutoSwitch = null;
        UpdateRecentLanguagePreferences(res.TargetLanguage);

        Switched?.Invoke(new SwitchEventInfo(
            DateTime.UtcNow,
            oldText,
            currentLang,
            res.CyrillicText,
            res.TargetLanguage,
            SwitchKind.Transliterate,
            "Manual translit (Ctrl+Pause)"));

        return true;
    }

    private List<LanguageCode> BuildManualCycleOrder(
        IReadOnlyList<KeyStroke> strokes,
        LanguageCode currentLang,
        List<LanguageCode> installed)
    {
        var scores = new List<(LanguageCode Lang, float Score)>();
        foreach (var lang in installed)
        {
            if (lang == currentLang) continue;
            string sim = _backend.SimulateText(strokes, lang);
            var eval = _detector.Evaluate(lang, sim);
            scores.Add((lang, eval.Score));
        }

        var order = scores
            .OrderByDescending(x => x.Score)
            .Select(x => x.Lang)
            .ToList();

        if (currentLang != LanguageCode.Unknown && installed.Contains(currentLang))
            order.Add(currentLang);

        return order;
    }

    private BoundaryAction TryProcessActiveWordAtBoundary(LanguageCode currentLang, uint trailingVk)
    {
        string oldText = _buffer.ActiveText;
        if (string.IsNullOrEmpty(oldText) || _settings.IgnoredWords.Contains(oldText))
            return BoundaryAction.None;

        // 0. Protect URLs, emails, paths, CLI commands, and code identifiers
        if (IsProtectedToken(oldText))
            return BoundaryAction.None;

        // 0b. Fix inverted CapsLock mixed case (e.g. "пРИВІТ" -> "Привіт", "hELLO" -> "Hello")
        if (_settings.FixMixedCaseEnabled && TryFixMixedCase(currentLang, trailingVk))
            return BoundaryAction.ReplacedAndBufferCleared;

        // 1. Layout mismatch check
        if (TryAutoLayoutSwitch(currentLang, trailingVk))
            return BoundaryAction.SwitchedAndBufferPreserved;

        // 2. Auto-transliteration (Latin -> RU/UK, e.g. "privet" -> "привет", "pryvit" -> "привіт")
        if (_settings.AutoTransliterateEnabled
            && _transliterator is not null
            && (currentLang == LanguageCode.Unknown || currentLang.IsLatin()))
        {
            var translit = _transliterator.TryTransliterate(
                oldText,
                _settings,
                isManualTrigger: false,
                _lastUsedCyrillic);

            if (translit.Matched && _backend.GetInstalledLanguages().Contains(translit.TargetLanguage))
            {
                int bsCount = _buffer.ActiveProducedCharCount;
                _lastAutoSwitch = new AutoSwitchRecord(
                    DateTime.UtcNow,
                    oldText,
                    currentLang,
                    translit.CyrillicText,
                    translit.TargetLanguage,
                    trailingVk == VkSpace ? 1 : 0);

                _backend.ReplaceText(bsCount, translit.CyrillicText, translit.TargetLanguage, trailingVk);
                UpdateRecentLanguagePreferences(translit.TargetLanguage);

                Switched?.Invoke(new SwitchEventInfo(
                    DateTime.UtcNow,
                    oldText,
                    currentLang,
                    translit.CyrillicText,
                    translit.TargetLanguage,
                    SwitchKind.Transliterate,
                    $"Translit → {translit.TargetLanguage.ShortCode()} ({translit.ZipfScore:F1})"));

                return BoundaryAction.ReplacedAndBufferCleared;
            }
        }

        // 3. Distance-1 typo autocorrection in current language
        if (_settings.AutoCorrectTyposEnabled
            && _typoCorrector is not null
            && currentLang != LanguageCode.Unknown)
        {
            var typo = _typoCorrector.TryCorrect(currentLang, oldText, _settings);
            if (typo.ShouldCorrect && !string.Equals(typo.CorrectedText, oldText, StringComparison.Ordinal))
            {
                int bsCount = _buffer.ActiveProducedCharCount;
                _lastAutoSwitch = new AutoSwitchRecord(
                    DateTime.UtcNow,
                    oldText,
                    currentLang,
                    typo.CorrectedText,
                    currentLang,
                    trailingVk == VkSpace ? 1 : 0);

                _backend.ReplaceText(bsCount, typo.CorrectedText, currentLang, trailingVk);

                Switched?.Invoke(new SwitchEventInfo(
                    DateTime.UtcNow,
                    oldText,
                    currentLang,
                    typo.CorrectedText,
                    currentLang,
                    SwitchKind.TypoFix,
                    $"Typo fix ({typo.Score:F1})"));

                return BoundaryAction.ReplacedAndBufferCleared;
            }
        }

        return BoundaryAction.None;
    }

    public static bool IsProtectedToken(string text)
    {
        if (string.IsNullOrEmpty(text))
            return false;

        // URLs / schemes / www prefixes
        if (text.Contains("://", StringComparison.Ordinal)
            || text.StartsWith("www.", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("http:", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("https:", StringComparison.OrdinalIgnoreCase))
            return true;

        // CLI flags like --verbose or -rf
        if (text.Length >= 2 && text[0] == '-' && (text[1] == '-' || char.IsLetter(text[1])))
            return true;

        // Windows drive paths like C:\foo or Unix paths like /usr/bin
        if (text.Length >= 3 && char.IsAsciiLetter(text[0]) && text[1] == ':' && (text[2] == '\\' || text[2] == '/'))
            return true;
        if (text.Length >= 2 && text[0] == '/' && char.IsLetterOrDigit(text[1]))
            return true;

        // Emails, snake_case, paths, domains/file extensions, kebab-case
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c is '@' or '_' or '\\' or '/')
                return true;

            if (c == '-' && i > 0 && i < text.Length - 1
                && char.IsLetterOrDigit(text[i - 1])
                && char.IsLetterOrDigit(text[i + 1]))
                return true;

            if (c == '.' && i > 0 && i < text.Length - 1
                && char.IsLetterOrDigit(text[i - 1])
                && char.IsLetterOrDigit(text[i + 1]))
                return true;
        }

        // camelCase / PascalCase / identifiers with digits (e.g. myVar, getUserById, v2)
        bool hasDigit = false;
        bool hasLower = false;
        bool hasInternalUpper = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (char.IsDigit(c)) hasDigit = true;
            else if (char.IsLower(c)) hasLower = true;
            else if (char.IsUpper(c) && i > 0) hasInternalUpper = true;
        }

        // Avoid treating inverted-CapsLock ("hELLO") as camelCase: only protect when there are multiple case transitions
        // or a lowercase letter follows an internal uppercase letter (e.g. myVar, fooBar, XMLHttp).
        if (hasDigit && (hasLower || hasInternalUpper))
            return true;

        if (hasLower && hasInternalUpper)
        {
            for (int i = 1; i < text.Length - 1; i++)
            {
                if (char.IsUpper(text[i]) && char.IsLower(text[i + 1]))
                    return true;
                if (char.IsLower(text[i - 1]) && char.IsUpper(text[i]) && char.IsLower(text[i + 1]))
                    return true;
            }
        }

        return false;
    }

    public static bool TryConvertInvertedCaps(string text, out string converted)
    {
        converted = string.Empty;
        if (string.IsNullOrEmpty(text) || text.Length < 2)
            return false;

        // First character must be lowercase letter; all remaining letters must be uppercase (at least 1).
        if (!char.IsLetter(text[0]) || !char.IsLower(text[0]))
            return false;

        int upperCount = 0;
        for (int i = 1; i < text.Length; i++)
        {
            char c = text[i];
            if (!char.IsLetter(c))
                return false;
            if (!char.IsUpper(c))
                return false;
            upperCount++;
        }

        if (upperCount == 0)
            return false;

        converted = char.ToUpper(text[0]) + text[1..].ToLower();
        return !string.Equals(converted, text, StringComparison.Ordinal);
    }

    private bool TryFixMixedCase(LanguageCode currentLang, uint trailingVk)
    {
        string oldText = _buffer.ActiveText;
        if (!TryConvertInvertedCaps(oldText, out string fixedText))
            return false;

        int bsCount = _buffer.ActiveProducedCharCount;
        _lastAutoSwitch = new AutoSwitchRecord(
            DateTime.UtcNow,
            oldText,
            currentLang,
            fixedText,
            currentLang,
            trailingVk == VkSpace ? 1 : 0);

        _backend.ReplaceText(bsCount, fixedText, currentLang, trailingVk);

        Switched?.Invoke(new SwitchEventInfo(
            DateTime.UtcNow,
            oldText,
            currentLang,
            fixedText,
            currentLang,
            SwitchKind.CaseFix,
            "Inverted CapsLock fix"));

        return true;
    }

    private bool TryAutoLayoutSwitch(LanguageCode currentLang, uint trailingVk)
    {
        var installed = _backend.GetInstalledLanguages();
        var candidates = new Dictionary<LanguageCode, string>();

        if (currentLang != LanguageCode.Unknown)
            candidates[currentLang] = _buffer.ActiveText;

        foreach (var lang in installed)
        {
            if (lang == LanguageCode.Unknown || lang == currentLang) continue;
            if (!_settings.EnabledLanguages.Contains(lang)) continue;

            candidates[lang] = _backend.SimulateText(_buffer.ActiveStrokes, lang);
        }

        var result = _detector.Detect(
            currentLang,
            candidates,
            _settings,
            _lastUsedCyrillic,
            _lastUsedLatin);

        if (!result.ShouldSwitch)
            return false;

        var perKey = new List<string>(_buffer.ActiveStrokes.Count);
        foreach (var s in _buffer.ActiveStrokes)
            perKey.Add(_backend.SimulateKey(s, result.TargetLanguage));

        string newWord = string.Concat(perKey);
        if (string.IsNullOrEmpty(newWord))
            return false;

        string oldText = _buffer.ActiveText;
        int bsCount = _buffer.ActiveProducedCharCount;

        _lastAutoSwitch = new AutoSwitchRecord(
            DateTime.UtcNow,
            oldText,
            currentLang,
            newWord,
            result.TargetLanguage,
            trailingVk == VkSpace ? 1 : 0);

        _backend.ReplaceText(bsCount, newWord, result.TargetLanguage, trailingVk);
        _buffer.UpdateProducedTexts(perKey, wasActive: true);
        UpdateRecentLanguagePreferences(result.TargetLanguage);

        Switched?.Invoke(new SwitchEventInfo(
            DateTime.UtcNow,
            oldText,
            currentLang,
            newWord,
            result.TargetLanguage,
            SwitchKind.AutoLayout,
            result.Reason));

        return true;
    }

    private void HandleInstantAltGrPolish(KeyStroke stroke, string plChar, LanguageCode currentLang)
    {
        if (_buffer.HasActive && currentLang.IsCyrillic())
        {
            int bsCount = _buffer.ActiveProducedCharCount;
            var perKey = new List<string>(_buffer.ActiveStrokes.Count);
            foreach (var s in _buffer.ActiveStrokes)
                perKey.Add(_backend.SimulateKey(s, LanguageCode.Pl));

            string oldText = _buffer.ActiveText;
            string prefix = string.Concat(perKey);
            _backend.ReplaceText(bsCount, prefix + plChar, LanguageCode.Pl);
            _buffer.UpdateProducedTexts(perKey, wasActive: true);
            _buffer.Append(stroke with { ProducedText = plChar });
            UpdateRecentLanguagePreferences(LanguageCode.Pl);

            Switched?.Invoke(new SwitchEventInfo(
                DateTime.UtcNow, oldText, currentLang, prefix + plChar, LanguageCode.Pl,
                SwitchKind.AutoLayout, "AltGr Polish trigger (from Cyrillic)"));
        }
        else
        {
            _backend.ReplaceText(0, plChar, LanguageCode.Pl);
            _buffer.Append(stroke with { ProducedText = plChar });
            UpdateRecentLanguagePreferences(LanguageCode.Pl);

            Switched?.Invoke(new SwitchEventInfo(
                DateTime.UtcNow, string.Empty, currentLang, plChar, LanguageCode.Pl,
                SwitchKind.AutoLayout, "AltGr Polish trigger"));
        }
    }

    private void UndoAutoSwitch(AutoSwitchRecord rec)
    {
        int charsToErase = rec.NewText.Length + rec.TrailingSpaces;
        string restore = rec.TrailingSpaces > 0
            ? rec.OriginalText + new string(' ', rec.TrailingSpaces)
            : rec.OriginalText;

        _backend.ReplaceText(charsToErase, restore, rec.OriginalLanguage);
        _settings.IgnoredWords.Add(rec.OriginalText);
        _buffer.ClearAll();

        Switched?.Invoke(new SwitchEventInfo(
            DateTime.UtcNow,
            rec.NewText,
            rec.NewLanguage,
            rec.OriginalText,
            rec.OriginalLanguage,
            SwitchKind.Undo,
            "Undo & ignore word"));
    }

    private void UpdateRecentLanguagePreferences(LanguageCode lang)
    {
        if (lang.IsCyrillic()) _lastUsedCyrillic = lang;
        else if (lang.IsLatin()) _lastUsedLatin = lang;
    }

    private static bool IsModifierVk(uint vk) => vk is
        VkShift or VkLShift or VkRShift or
        VkControl or VkLControl or VkRControl or
        VkMenu or VkLMenu or VkRMenu or
        VkLWin or VkRWin or VkCapital;

    private static bool IsPolishDiacritic(string text) =>
        text.Length == 1 && text[0] is
            'ą' or 'ć' or 'ę' or 'ł' or 'ń' or 'ó' or 'ś' or 'ź' or 'ż' or
            'Ą' or 'Ć' or 'Ę' or 'Ł' or 'Ń' or 'Ó' or 'Ś' or 'Ź' or 'Ż';

    private static bool IsUniversalPunctuation(char c) =>
        c is '!' or '?' or ':' or '(' or ')' or '"' or '—' or '–';

    private static bool IsLayoutAmbiguousPunctuation(char c) =>
        c is ',' or '.' or ';';

    private enum BoundaryAction
    {
        None,
        SwitchedAndBufferPreserved,
        ReplacedAndBufferCleared
    }

    private sealed record AutoSwitchRecord(
        DateTime TimestampUtc,
        string OriginalText,
        LanguageCode OriginalLanguage,
        string NewText,
        LanguageCode NewLanguage,
        int TrailingSpaces);

    private sealed record ManualCycleState(
        IReadOnlyList<KeyStroke> StrokesReference,
        List<LanguageCode> Order,
        int Index);
}
