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

    [Fact]
    public void Engine_Does_Not_AutoSwitch_When_CapsLock_Is_On()
    {
        // 1. CapsLock on during word + space -> no auto layout switch
        var backend1 = new FakeKeyboardBackend(LanguageCode.En);
        var engine1 = new SwitcherEngine(backend1, _detector, new AppSettings(), _transliterator, _typoCorrector);

        foreach (char c in "ghbdtn")
        {
            Assert.False(engine1.ProcessKeyDown(char.ToUpperInvariant(c), 0, shift: false, capsLock: true, ctrl: false, alt: false, win: false, altGr: false));
            backend1.AppendDirect(char.ToUpperInvariant(c).ToString());
        }
        Assert.False(engine1.ProcessKeyDown(0x20, 0, shift: false, capsLock: true, ctrl: false, alt: false, win: false, altGr: false));
        backend1.AppendDirect(" ");
        Assert.Equal("GHBDTN ", backend1.TypedText);
        Assert.Equal(LanguageCode.En, backend1.CurrentLanguage);

        // Manual Pause still works even with CapsLock on
        Assert.True(engine1.ProcessKeyDown(0x13, 0, shift: false, capsLock: true, ctrl: false, alt: false, win: false, altGr: false));
        Assert.Equal(LanguageCode.Ru, backend1.CurrentLanguage);
        Assert.Equal("ПРИВЕТ ", backend1.TypedText);

        // 2. CapsLock turned off right before Space still skips auto-switch for Caps-typed word
        var backend2 = new FakeKeyboardBackend(LanguageCode.En);
        var engine2 = new SwitcherEngine(backend2, _detector, new AppSettings(), _transliterator, _typoCorrector);
        foreach (char c in "privet")
        {
            Assert.False(engine2.ProcessKeyDown(char.ToUpperInvariant(c), 0, shift: false, capsLock: true, ctrl: false, alt: false, win: false, altGr: false));
            backend2.AppendDirect(char.ToUpperInvariant(c).ToString());
        }
        Assert.False(engine2.ProcessKeyDown(0x20, 0, shift: false, capsLock: false, ctrl: false, alt: false, win: false, altGr: false));
        backend2.AppendDirect(" ");
        Assert.Equal("PRIVET ", backend2.TypedText);
        Assert.Equal(LanguageCode.En, backend2.CurrentLanguage);

        // 3. CapsLock blocks AltGr -> Polish instant switch and typo autocorrection
        Assert.False(engine2.ProcessKeyDown('L', 0x26, shift: false, capsLock: true, ctrl: false, alt: false, win: false, altGr: true));
        Assert.Equal(LanguageCode.En, backend2.CurrentLanguage);

        foreach (char c in "helllo")
        {
            Assert.False(engine2.ProcessKeyDown(char.ToUpperInvariant(c), 0, shift: false, capsLock: true, ctrl: false, alt: false, win: false, altGr: false));
            backend2.AppendDirect(char.ToUpperInvariant(c).ToString());
        }
        Assert.False(engine2.ProcessKeyDown(0x20, 0, shift: false, capsLock: true, ctrl: false, alt: false, win: false, altGr: false));
        backend2.AppendDirect(" ");
        Assert.Equal("PRIVET HELLLO ", backend2.TypedText);
    }

    [Fact]
    public void Detects_Common_3Letter_Cyrillic_Words_Including_Weak_En_Collisions()
    {
        var settings = new AppSettings();

        // Previously blocked by weak EN tokens (dct, ghb, ult, ntv, nen, tot, dsl, dcs, hsr, ect)
        var ruCases = new (string En, string Ru)[]
        {
            ("dct", "все"),
            ("ghb", "при"),
            ("ult", "где"),
            ("ntv", "тем"),
            ("nen", "тут"),
            ("tot", "еще"),
            ("ghj", "про"),
            ("rfh", "кар"),
            ("rti", "кеш"),
            ("kjk", "лол"),
            (",fu", "баг"),
            ("cgc", "спс"),
            ("ve;", "муж")
        };

        // Ensure RU works even if UK is disabled (specifically tests added RU words like "про", "кеш", "лол", "баг", "спс")
        var ruOnlySettings = new AppSettings
        {
            EnabledLanguages = [LanguageCode.En, LanguageCode.Ru, LanguageCode.Pl]
        };

        foreach (var (en, ru) in ruCases)
        {
            var res = _detector.Detect(LanguageCode.En, new Dictionary<LanguageCode, string>
            {
                [LanguageCode.En] = en,
                [LanguageCode.Pl] = en,
                [LanguageCode.Ru] = ru
            }, ruOnlySettings);
            Assert.True(res.ShouldSwitch, $"Expected '{en}' -> '{ru}' to switch");
            Assert.Equal(LanguageCode.Ru, res.TargetLanguage);
        }

        var ukCases = new (string En, string Uk)[]
        {
            ("dsl", "від"),
            ("dcs", "всі"),
            ("hsr", "рік"),
            ("ect", "усе"),
            ("lds", "дві"),
            ("lys", "дні"),
            ("uhf", "гра"),
            ("csv", "сім"),
            ("vs;", "між")
        };

        foreach (var (en, uk) in ukCases)
        {
            var res = _detector.Detect(LanguageCode.En, new Dictionary<LanguageCode, string>
            {
                [LanguageCode.En] = en,
                [LanguageCode.Pl] = en,
                [LanguageCode.Ru] = uk,
                [LanguageCode.Uk] = uk
            }, settings, preferredCyrillic: LanguageCode.Uk);
            Assert.True(res.ShouldSwitch, $"Expected '{en}' -> '{uk}' to switch");
            Assert.Equal(LanguageCode.Uk, res.TargetLanguage);
        }

        // Intra-Cyrillic weak-noise overrides: "это" on UK ("єто"), "был" on UK ("біл"), "ній" on RU ("ный")
        var toRu = _detector.Detect(LanguageCode.Uk, new Dictionary<LanguageCode, string>
        {
            [LanguageCode.Uk] = "єто",
            [LanguageCode.Ru] = "это"
        }, settings);
        Assert.True(toRu.ShouldSwitch);
        Assert.Equal(LanguageCode.Ru, toRu.TargetLanguage);

        var bylToRu = _detector.Detect(LanguageCode.Uk, new Dictionary<LanguageCode, string>
        {
            [LanguageCode.Uk] = "біл",
            [LanguageCode.Ru] = "был"
        }, settings);
        Assert.True(bylToRu.ShouldSwitch);
        Assert.Equal(LanguageCode.Ru, bylToRu.TargetLanguage);

        var nijToUk = _detector.Detect(LanguageCode.Ru, new Dictionary<LanguageCode, string>
        {
            [LanguageCode.Ru] = "ный",
            [LanguageCode.Uk] = "ній"
        }, settings);
        Assert.True(nijToUk.ShouldSwitch);
        Assert.Equal(LanguageCode.Uk, nijToUk.TargetLanguage);

        // Real EN/PL/UK/RU words must NOT falsely switch
        Assert.False(_detector.Detect(LanguageCode.En, new Dictionary<LanguageCode, string>
        {
            [LanguageCode.En] = "her", [LanguageCode.Ru] = "рук", [LanguageCode.Uk] = "рук"
        }, settings).ShouldSwitch);
        Assert.False(_detector.Detect(LanguageCode.En, new Dictionary<LanguageCode, string>
        {
            [LanguageCode.En] = "eat", [LanguageCode.Ru] = "уфе"
        }, settings).ShouldSwitch);
        Assert.False(_detector.Detect(LanguageCode.En, new Dictionary<LanguageCode, string>
        {
            [LanguageCode.En] = "sss", [LanguageCode.Uk] = "ііі"
        }, settings).ShouldSwitch);
        Assert.False(_detector.Detect(LanguageCode.Pl, new Dictionary<LanguageCode, string>
        {
            [LanguageCode.Pl] = "cel", [LanguageCode.Ru] = "суд"
        }, settings).ShouldSwitch);
        Assert.False(_detector.Detect(LanguageCode.Uk, new Dictionary<LanguageCode, string>
        {
            [LanguageCode.Uk] = "дім", [LanguageCode.Ru] = "дым"
        }, settings).ShouldSwitch);
    }

    [Fact]
    public void Engine_Switches_3Letter_Cyrillic_Words_With_Punctuation_Keys()
    {
        var cases = new (LanguageCode Target, uint[] Keys, string Expected)[]
        {
            (LanguageCode.Ru, [(uint)'L', (uint)'E', 0xBC], "дуб "),       // le, -> дуб
            (LanguageCode.Ru, [(uint)'V', (uint)'E', 0xBA], "муж "),       // ve; -> муж
            (LanguageCode.Ru, [(uint)'Y', (uint)'B', 0xDB], "них "),       // yb[ -> них
            (LanguageCode.Ru, [(uint)'D', (uint)'C', 0xC0], "всё "),       // dc` -> всё
            (LanguageCode.Ru, [(uint)'D', (uint)'C', 0xBE], "всю "),       // dc. -> всю
            (LanguageCode.Uk, [(uint)'O', (uint)'J', 0xBC], "щоб "),       // oj, -> щоб
            (LanguageCode.Uk, [(uint)'V', (uint)'F', 0xDE], "має "),       // vf' -> має
            (LanguageCode.Uk, [(uint)'V', (uint)'J', 0xDD], "мої ")        // vj] -> мої
        };

        foreach (var (target, keys, expected) in cases)
        {
            var backend = new FakeKeyboardBackend(LanguageCode.En);
            var settings = new AppSettings();
            if (target == LanguageCode.Ru)
                settings.EnabledLanguages.Remove(LanguageCode.Uk);

            var engine = new SwitcherEngine(backend, _detector, settings);

            foreach (uint vk in keys)
            {
                Assert.False(engine.ProcessKeyDown(vk, 0, false, false, false, false, false, false));
                backend.AppendDirect(backend.SimulateKey(new KeyStroke(vk, 0, false, false, false, ""), LanguageCode.En));
            }

            bool switched = engine.ProcessKeyDown(0x20, 0, false, false, false, false, false, false);
            Assert.True(switched, $"Expected switch to '{expected}' (typed='{backend.TypedText}', lang={backend.CurrentLanguage})");
            Assert.Equal(expected, backend.TypedText);
            Assert.Equal(target, backend.CurrentLanguage);
        }

        // Real English punctuated short prose ("he, " / "it. ") must NOT switch
        var enProse = _detector.Detect(LanguageCode.En, new Dictionary<LanguageCode, string>
        {
            [LanguageCode.En] = "he,", [LanguageCode.Ru] = "руб"
        }, new AppSettings());
        Assert.False(enProse.ShouldSwitch);
    }

    [Theory]
    [InlineData("https://example.com")]
    [InlineData("http://localhost:8080")]
    [InlineData("www.google.com")]
    [InlineData("user@domain.com")]
    [InlineData(@"C:\Users\name\file.txt")]
    [InlineData("/usr/local/bin")]
    [InlineData("snake_case_name")]
    [InlineData("kebab-case-name")]
    [InlineData("camelCaseVar")]
    [InlineData("PascalCaseType")]
    [InlineData("--verbose")]
    [InlineData("file.json")]
    public void ProtectedTokens_AreNotAutoSwitched(string token)
    {
        Assert.True(SwitcherEngine.IsProtectedToken(token), $"Expected '{token}' to be protected");
    }

    [Theory]
    [InlineData("hello")]
    [InlineData("ghbdtn")]
    [InlineData("привіт")]
    [InlineData("hELLO")]
    [InlineData("пРИВІТ")]
    public void NormalAndInvertedCapsWords_AreNotProtected(string word)
    {
        Assert.False(SwitcherEngine.IsProtectedToken(word), $"Did not expect '{word}' to be protected");
    }

    [Theory]
    [InlineData("пРИВІТ", "Привіт")]
    [InlineData("hELLO", "Hello")]
    [InlineData("пРИВЕТ", "Привет")]
    [InlineData("dOBRY", "Dobry")]
    public void InvertedCaps_ConvertsToTitleCase(string input, string expected)
    {
        Assert.True(SwitcherEngine.TryConvertInvertedCaps(input, out string actual));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("Hello")]
    [InlineData("HELLO")]
    [InlineData("hello")]
    [InlineData("iPhone")]
    [InlineData("a")]
    public void NonInvertedCaps_DoesNotConvert(string input)
    {
        Assert.False(SwitcherEngine.TryConvertInvertedCaps(input, out _));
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
            ['['] = 'х', [']'] = 'ъ', ['`'] = 'ё'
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
            char baseChar = stroke.VirtualKey switch
            {
                0xBA => ';',
                0xBC => ',',
                0xBE => '.',
                0xC0 => '`',
                0xDB => '[',
                0xDD => ']',
                0xDE => '\'',
                _ => char.ToLowerInvariant((char)stroke.VirtualKey)
            };

            bool upper = stroke.CapsLock ^ stroke.Shift;
            if (targetLanguage == LanguageCode.Pl && stroke.AltGr && PlAltGr.TryGetValue(baseChar, out char diac))
                return (upper ? char.ToUpperInvariant(diac) : diac).ToString();

            char mapped = targetLanguage switch
            {
                LanguageCode.En or LanguageCode.Pl => baseChar,
                LanguageCode.Ru => EnToRu.TryGetValue(baseChar, out char rc) ? rc : baseChar,
                LanguageCode.Uk => EnToUk.TryGetValue(baseChar, out char uc) ? uc : baseChar,
                _ => baseChar
            };

            if (upper && char.IsLetter(mapped))
                mapped = char.ToUpperInvariant(mapped);

            return mapped.ToString();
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
