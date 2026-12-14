using KeySwitcher.Core.Engine;
using KeySwitcher.Core.Language;
using KeySwitcher.Core.Models;
using Xunit;

namespace KeySwitcher.Tests;

public sealed class DetectorAndEngineTests
{
    private static readonly IReadOnlyDictionary<LanguageCode, LanguageModel> Models =
        LanguageDataLoader.LoadEmbeddedModels();

    private readonly LanguageDetector _detector = new(Models);
    private readonly Transliterator _transliterator = new(Models);
    private readonly TypoCorrector _typoCorrector = new(Models);

    [Fact]
    public void Detects_Russian_From_English_Layout()
    {
        var settings = new AppSettings();
        var candidates = new Dictionary<LanguageCode, string>
        {
            [LanguageCode.En] = "ghbdtn",
            [LanguageCode.Pl] = "ghbdtn",
            [LanguageCode.Ru] = "привет",
            [LanguageCode.Uk] = "привет"
        };

        var result = _detector.Detect(LanguageCode.En, candidates, settings);
        Assert.True(result.ShouldSwitch);
        Assert.Equal(LanguageCode.Ru, result.TargetLanguage);
    }

    [Fact]
    public void Detects_Ukrainian_From_English_Layout_Including_Punctuation_Keys()
    {
        var settings = new AppSettings();

        // "привіт" on EN QWERTY (with UK 'і' on 's') -> "ghbdsn"
        var c1 = new Dictionary<LanguageCode, string>
        {
            [LanguageCode.En] = "ghbdsn",
            [LanguageCode.Pl] = "ghbdsn",
            [LanguageCode.Ru] = "привыт",
            [LanguageCode.Uk] = "привіт"
        };
        var r1 = _detector.Detect(LanguageCode.En, c1, settings);
        Assert.True(r1.ShouldSwitch);
        Assert.Equal(LanguageCode.Uk, r1.TargetLanguage);

        // "життя" on EN QWERTY -> ";bnnz"
        var c2 = new Dictionary<LanguageCode, string>
        {
            [LanguageCode.En] = ";bnnz",
            [LanguageCode.Pl] = ";bnnz",
            [LanguageCode.Ru] = "життя",
            [LanguageCode.Uk] = "життя"
        };
        var r2 = _detector.Detect(LanguageCode.En, c2, settings);
        Assert.True(r2.ShouldSwitch);
        Assert.Equal(LanguageCode.Uk, r2.TargetLanguage);
    }

    [Fact]
    public void Detects_Russian_Vs_Ukrainian_IntraCyrillic()
    {
        var settings = new AppSettings();

        // User is on UK, types "привет"
        var toRu = _detector.Detect(LanguageCode.Uk, new Dictionary<LanguageCode, string>
        {
            [LanguageCode.Uk] = "привет",
            [LanguageCode.Ru] = "привет",
            [LanguageCode.En] = "ghbdtn",
            [LanguageCode.Pl] = "ghbdtn"
        }, settings);
        Assert.True(toRu.ShouldSwitch);
        Assert.Equal(LanguageCode.Ru, toRu.TargetLanguage);

        // User is on RU, types "ghbdsn" -> "привыт" in RU vs "привіт" in UK
        var toUk = _detector.Detect(LanguageCode.Ru, new Dictionary<LanguageCode, string>
        {
            [LanguageCode.Ru] = "привыт",
            [LanguageCode.Uk] = "привіт",
            [LanguageCode.En] = "ghbdsn",
            [LanguageCode.Pl] = "ghbdsn"
        }, settings);
        Assert.True(toUk.ShouldSwitch);
        Assert.Equal(LanguageCode.Uk, toUk.TargetLanguage);
    }

    [Fact]
    public void Detects_Polish_From_Cyrillic_With_And_Without_Diacritics()
    {
        var settings = new AppSettings();

        // With AltGr diacritics simulated: "cześć"
        var withDiacritics = _detector.Detect(LanguageCode.Ru, new Dictionary<LanguageCode, string>
        {
            [LanguageCode.Ru] = "сзуыс",
            [LanguageCode.Uk] = "сзуіс",
            [LanguageCode.En] = "czesc",
            [LanguageCode.Pl] = "cześć"
        }, settings);
        Assert.True(withDiacritics.ShouldSwitch);
        Assert.Equal(LanguageCode.Pl, withDiacritics.TargetLanguage);

        // Without AltGr: "przepraszam" typed on RU
        var folded = _detector.Detect(LanguageCode.Ru, new Dictionary<LanguageCode, string>
        {
            [LanguageCode.Ru] = "зкяузкфырфь",
            [LanguageCode.Uk] = "зкяузкфірфь",
            [LanguageCode.En] = "przepraszam",
            [LanguageCode.Pl] = "przepraszam"
        }, settings);
        Assert.True(folded.ShouldSwitch);
        Assert.Equal(LanguageCode.Pl, folded.TargetLanguage);

        // Short Polish word "tak" typed on RU -> PL (not EN)
        var shortPl = _detector.Detect(LanguageCode.Ru, new Dictionary<LanguageCode, string>
        {
            [LanguageCode.Ru] = "ефл",
            [LanguageCode.Uk] = "ефл",
            [LanguageCode.En] = "tak",
            [LanguageCode.Pl] = "tak"
        }, settings);
        Assert.True(shortPl.ShouldSwitch);
        Assert.Equal(LanguageCode.Pl, shortPl.TargetLanguage);

        // English word "hello" typed on RU -> EN (not PL)
        var helloEn = _detector.Detect(LanguageCode.Ru, new Dictionary<LanguageCode, string>
        {
            [LanguageCode.Ru] = "руддщ",
            [LanguageCode.Uk] = "руддщ",
            [LanguageCode.En] = "hello",
            [LanguageCode.Pl] = "hello"
        }, settings);
        Assert.True(helloEn.ShouldSwitch);
        Assert.Equal(LanguageCode.En, helloEn.TargetLanguage);
    }

    [Fact]
    public void Does_Not_Switch_Valid_Current_Or_Code_Tokens_Or_PlToEn_ByDefault()
    {
        var settings = new AppSettings();

        // Valid EN word "no" (even though "но" is valid RU)
        var validEn = _detector.Detect(LanguageCode.En, new Dictionary<LanguageCode, string>
        {
            [LanguageCode.En] = "no",
            [LanguageCode.Ru] = "но",
            [LanguageCode.Uk] = "но",
            [LanguageCode.Pl] = "no"
        }, settings);
        Assert.False(validEn.ShouldSwitch);

        // PL -> EN disabled by default
        var plKeep = _detector.Detect(LanguageCode.Pl, new Dictionary<LanguageCode, string>
        {
            [LanguageCode.Pl] = "hello",
            [LanguageCode.En] = "hello",
            [LanguageCode.Ru] = "руддщ",
            [LanguageCode.Uk] = "руддщ"
        }, settings);
        Assert.False(plKeep.ShouldSwitch);

        // CamelCase / digit token
        var camel = _detector.Detect(LanguageCode.En, new Dictionary<LanguageCode, string>
        {
            [LanguageCode.En] = "myVar",
            [LanguageCode.Ru] = "ьнМфк"
        }, settings);
        Assert.False(camel.ShouldSwitch);
    }

    [Fact]
    public void Engine_Instant_AltGr_Switches_En_To_Pl()
    {
        var backend = new FakeKeyboardBackend(LanguageCode.En);
        var settings = new AppSettings();
        var engine = new SwitcherEngine(backend, _detector, settings);

        // Type 'l' with AltGr -> should suppress key, switch to PL, emit 'ł'
        bool handled = engine.ProcessKeyDown(
            vkCode: 'L', scanCode: 0x26,
            shift: false, capsLock: false, ctrl: false, alt: false, win: false, altGr: true);

        Assert.True(handled);
        Assert.Equal(LanguageCode.Pl, backend.CurrentLanguage);
        Assert.Equal("ł", backend.TypedText);
    }

    [Fact]
    public void Engine_Manual_Pause_Converts_After_Space_And_Cycles()
    {
        var backend = new FakeKeyboardBackend(LanguageCode.En);
        var settings = new AppSettings { AutoSwitchEnabled = false };
        var engine = new SwitcherEngine(backend, _detector, settings);

        foreach (char c in "ghbdsn")
        {
            uint vk = char.ToUpperInvariant(c);
            Assert.False(engine.ProcessKeyDown(vk, 0, false, false, false, false, false, false));
            backend.AppendDirect(c.ToString());
        }

        // Press Space
        Assert.False(engine.ProcessKeyDown(0x20, 0, false, false, false, false, false, false));
        backend.AppendDirect(" ");
        Assert.Equal("ghbdsn ", backend.TypedText);

        // Press Pause (0x13) -> converts "ghbdsn " to "привіт " (UK wins over RU "привыт")
        Assert.True(engine.ProcessKeyDown(0x13, 0, false, false, false, false, false, false));
        Assert.Equal(LanguageCode.Uk, backend.CurrentLanguage);
        Assert.Equal("привіт ", backend.TypedText);

        // Press Pause again -> cycles to next layout (RU or EN)
        Assert.True(engine.ProcessKeyDown(0x13, 0, false, false, false, false, false, false));
        Assert.NotEqual(LanguageCode.Uk, backend.CurrentLanguage);
    }

    [Fact]
    public void Engine_Undo_On_Immediate_Backspace_Restores_And_Ignores()
    {
        var backend = new FakeKeyboardBackend(LanguageCode.En);
        var settings = new AppSettings { UndoOnImmediateBackspace = true };
        var engine = new SwitcherEngine(backend, _detector, settings);

        foreach (char c in "ghbdtn")
        {
            Assert.False(engine.ProcessKeyDown(char.ToUpperInvariant(c), 0, false, false, false, false, false, false));
            backend.AppendDirect(c.ToString());
        }

        // Space triggers auto-switch EN -> RU ("привет ")
        Assert.True(engine.ProcessKeyDown(0x20, 0, false, false, false, false, false, false));
        Assert.Equal("привет ", backend.TypedText);
        Assert.Equal(LanguageCode.Ru, backend.CurrentLanguage);

        // Immediate Backspace reverts to "ghbdtn " in EN and adds "ghbdtn" to IgnoredWords
        Assert.True(engine.ProcessKeyDown(0x08, 0, false, false, false, false, false, false));
        Assert.Equal("ghbdtn ", backend.TypedText);
        Assert.Equal(LanguageCode.En, backend.CurrentLanguage);
        Assert.Contains("ghbdtn", settings.IgnoredWords);
    }

    [Fact]
    public void Transliterator_Converts_Ru_And_Uk_And_Skips_Valid_En_Pl()
    {
        var settings = new AppSettings();

        var ru = _transliterator.TryTransliterate("Privet", settings, isManualTrigger: false);
        Assert.True(ru.Matched);
        Assert.Equal(LanguageCode.Ru, ru.TargetLanguage);
        Assert.Equal("Привет", ru.CyrillicText);

        var uk1 = _transliterator.TryTransliterate("pryvit", settings, isManualTrigger: false);
        Assert.True(uk1.Matched);
        Assert.Equal(LanguageCode.Uk, uk1.TargetLanguage);
        Assert.Equal("привіт", uk1.CyrillicText);

        var uk2 = _transliterator.TryTransliterate("dyakuyu", settings, isManualTrigger: false);
        Assert.True(uk2.Matched);
        Assert.Equal(LanguageCode.Uk, uk2.TargetLanguage);
        Assert.Equal("дякую", uk2.CyrillicText);

        var uk3 = _transliterator.TryTransliterate("shcho", settings, isManualTrigger: false);
        Assert.True(uk3.Matched);
        Assert.Equal(LanguageCode.Uk, uk3.TargetLanguage);
        Assert.Equal("що", uk3.CyrillicText);

        // Valid English "net" and Polish "praca" must NOT auto-transliterate
        Assert.False(_transliterator.TryTransliterate("net", settings, isManualTrigger: false).Matched);
        Assert.False(_transliterator.TryTransliterate("praca", settings, isManualTrigger: false).Matched);

        // Manual trigger converts even short "net" -> "нет"
        var manualShort = _transliterator.TryTransliterate("net", settings, isManualTrigger: true);
        Assert.True(manualShort.Matched);
        Assert.Equal("нет", manualShort.CyrillicText);
    }

    [Fact]
    public void TypoCorrector_Fixes_Common_Typos_Across_Languages()
    {
        var settings = new AppSettings();

        var en = _typoCorrector.TryCorrect(LanguageCode.En, "Helllo", settings);
        Assert.True(en.ShouldCorrect);
        Assert.Equal("Hello", en.CorrectedText);

        var ru = _typoCorrector.TryCorrect(LanguageCode.Ru, "приевт", settings);
        Assert.True(ru.ShouldCorrect);
        Assert.Equal("привет", ru.CorrectedText);

        var uk = _typoCorrector.TryCorrect(LanguageCode.Uk, "приівт", settings);
        Assert.True(uk.ShouldCorrect);
        Assert.Equal("привіт", uk.CorrectedText);

        var ukSub = _typoCorrector.TryCorrect(LanguageCode.Uk, "прівіт", settings);
        Assert.True(ukSub.ShouldCorrect);
        Assert.Equal("привіт", ukSub.CorrectedText);

        var pl = _typoCorrector.TryCorrect(LanguageCode.Pl, "przerpaszam", settings);
        Assert.True(pl.ShouldCorrect);
        Assert.Equal("przepraszam", pl.CorrectedText);

        // Valid words and code tokens are untouched
        Assert.False(_typoCorrector.TryCorrect(LanguageCode.En, "hello", settings).ShouldCorrect);
        Assert.False(_typoCorrector.TryCorrect(LanguageCode.En, "myVar", settings).ShouldCorrect);
    }

    [Fact]
    public void Engine_AutoTranslit_And_TypoFix_And_CtrlPause_Work_EndToEnd()
    {
        var backend = new FakeKeyboardBackend(LanguageCode.En);
        var settings = new AppSettings();
        var engine = new SwitcherEngine(backend, _detector, settings, _transliterator, _typoCorrector);

        // 1. Auto-transliterate "privet " -> "привет " (RU)
        foreach (char c in "privet")
        {
            Assert.False(engine.ProcessKeyDown(char.ToUpperInvariant(c), 0, false, false, false, false, false, false));
            backend.AppendDirect(c.ToString());
        }
        Assert.True(engine.ProcessKeyDown(0x20, 0, false, false, false, false, false, false));
        Assert.Equal("привет ", backend.TypedText);
        Assert.Equal(LanguageCode.Ru, backend.CurrentLanguage);

        // 2. Typo fix in EN: "helllo " -> "hello "
        backend.SwitchLayout(LanguageCode.En);
        foreach (char c in "helllo")
        {
            Assert.False(engine.ProcessKeyDown(char.ToUpperInvariant(c), 0, false, false, false, false, false, false));
            backend.AppendDirect(c.ToString());
        }
        Assert.True(engine.ProcessKeyDown(0x20, 0, false, false, false, false, false, false));
        Assert.Equal("привет hello ", backend.TypedText);

        // 3. Manual translit via Ctrl+Pause on short word "net" -> "нет"
        foreach (char c in "net")
        {
            Assert.False(engine.ProcessKeyDown(char.ToUpperInvariant(c), 0, false, false, false, false, false, false));
            backend.AppendDirect(c.ToString());
        }
        Assert.True(engine.ProcessKeyDown(0x13, 0, shift: false, capsLock: false, ctrl: true, alt: false, win: false, altGr: false));
        Assert.Equal("привет hello нет", backend.TypedText);
        Assert.Equal(LanguageCode.Ru, backend.CurrentLanguage);
    }

    private sealed class FakeKeyboardBackend : IKeyboardBackend
    {
        private static readonly Dictionary<char, char> EnToRu = new()
        {
            ['a'] = 'ф', ['b'] = 'и', ['c'] = 'с', ['d'] = 'в', ['e'] = 'у', ['f'] = 'а',
            ['g'] = 'п', ['h'] = 'р', ['i'] = 'ш', ['j'] = 'о', ['k'] = 'л', ['l'] = 'д',
            ['m'] = 'ь', ['n'] = 'т', ['o'] = 'щ', ['p'] = 'з', ['q'] = 'й', ['r'] = 'к',
            ['s'] = 'ы', ['t'] = 'е', ['u'] = 'г', ['v'] = 'м', ['w'] = 'ц', ['x'] = 'ч',
            ['y'] = 'н', ['z'] = 'я', [';'] = 'ж', ['\''] = 'э', [','] = 'б', ['.'] = 'ю',
            ['['] = 'х', [']'] = 'ъ'
        };

        private static readonly Dictionary<char, char> EnToUk = new(EnToRu)
        {
            ['s'] = 'і',
            ['\''] = 'є',
            [']'] = 'ї'
        };

        private static readonly Dictionary<char, char> PlAltGr = new()
        {
            ['a'] = 'ą', ['c'] = 'ć', ['e'] = 'ę', ['l'] = 'ł',
            ['n'] = 'ń', ['o'] = 'ó', ['s'] = 'ś', ['x'] = 'ź', ['z'] = 'ż'
        };

        public LanguageCode CurrentLanguage { get; private set; }
        public string TypedText { get; private set; } = string.Empty;

        public FakeKeyboardBackend(LanguageCode initial) => CurrentLanguage = initial;

        public void AppendDirect(string s) => TypedText += s;

        public LanguageCode GetCurrentLanguage() => CurrentLanguage;

        public IReadOnlyList<LanguageCode> GetInstalledLanguages() =>
            [LanguageCode.En, LanguageCode.Pl, LanguageCode.Ru, LanguageCode.Uk];

        public string SimulateText(IReadOnlyList<KeyStroke> keyStrokes, LanguageCode targetLanguage) =>
            string.Concat(keyStrokes.Select(s => SimulateKey(s, targetLanguage)));

        public string SimulateKey(KeyStroke stroke, LanguageCode targetLanguage)
        {
            char baseChar = char.ToLowerInvariant((char)stroke.VirtualKey);
            if (targetLanguage == LanguageCode.Pl && stroke.AltGr && PlAltGr.TryGetValue(baseChar, out char diac))
                return diac.ToString();

            return targetLanguage switch
            {
                LanguageCode.En or LanguageCode.Pl => baseChar.ToString(),
                LanguageCode.Ru => EnToRu.TryGetValue(baseChar, out char rc) ? rc.ToString() : baseChar.ToString(),
                LanguageCode.Uk => EnToUk.TryGetValue(baseChar, out char uc) ? uc.ToString() : baseChar.ToString(),
                _ => baseChar.ToString()
            };
        }

        public bool IsPasswordFieldFocused() => false;
        public bool IsForegroundExcluded(IReadOnlyCollection<string> excludedProcesses) => false;

        public void ReplaceText(int backspaceCount, string replacementText, LanguageCode targetLanguage, uint? trailingVirtualKey = null)
        {
            if (backspaceCount > 0 && backspaceCount <= TypedText.Length)
                TypedText = TypedText[..^backspaceCount];
            TypedText += replacementText;
            if (trailingVirtualKey == 0x20)
                TypedText += " ";
            CurrentLanguage = targetLanguage;
        }

        public void SwitchLayout(LanguageCode targetLanguage) => CurrentLanguage = targetLanguage;
    }
}
