using System.Diagnostics;
using System.Globalization;

namespace KeySwitcher.App.Services;

public sealed record UiStrings(
    string SettingsWindowTitle,
    string CurrentLayoutLabel,
    string InstalledLayoutsPrefix,
    string InstalledLayoutsNone,
    string AuthorLine,
    string TabGeneral,
    string TabExclusions,
    string TabTestAndLog,
    string GroupUiLanguage,
    string UiLanguageLabel,
    string UiLangAuto,
    string GroupActiveLanguages,
    string GroupSwitchRules,
    string CheckAutoSwitch,
    string CheckAutoRuUk,
    string CheckAltGrPl,
    string CheckEnToPlDict,
    string CheckPlToEnDict,
    string CheckAutoTranslit,
    string CheckAutoTypo,
    string CheckUndoBackspace,
    string GroupHotkeysAndUi,
    string ManualHotkeyLabel,
    string CheckDoubleShift,
    string CheckPlaySound,
    string CheckFloatingIndicator,
    string CheckStartup,
    string GroupExcludedProcesses,
    string GroupIgnoredWords,
    string BtnAdd,
    string BtnRemove,
    string BtnClearList,
    string TestHint,
    string GroupRecentSwitches,
    string HintCloseToTray,
    string HintSaved,
    string BtnSave,
    string BtnHideToTray,
    string TrayAutoOn,
    string TrayAutoPaused,
    string TrayStatusAutoOn,
    string TrayStatusPaused,
    string TraySettings,
    string TrayExit,
    string BtnDonate,
    string AlreadyRunningMessage);

public static class UiLocalizer
{
    public const string DonateUrl = "https://www.paypal.com/ncp/payment/VJNDJ26XEQB42";

    public static void OpenDonatePage()
    {
        try
        {
            Process.Start(new ProcessStartInfo(DonateUrl) { UseShellExecute = true });
        }
        catch
        {
            // Ignore shell launch errors
        }
    }
    private static readonly UiStrings Uk = new(
        SettingsWindowTitle: "KeySwitcher — Налаштування",
        CurrentLayoutLabel: "Поточна розкладка: ",
        InstalledLayoutsPrefix: "Встановлені розкладки Windows: ",
        InstalledLayoutsNone: "Встановлені розкладки не виявлено",
        AuthorLine: "Автор: TaToStas · v1.0.1",
        TabGeneral: "Основні",
        TabExclusions: "Винятки",
        TabTestAndLog: "Тест і журнал",
        GroupUiLanguage: "Мова інтерфейсу",
        UiLanguageLabel: "Мова програми:",
        UiLangAuto: "Авто (мова системи)",
        GroupActiveLanguages: "Активні мови",
        GroupSwitchRules: "Правила перемикання",
        CheckAutoSwitch: "Увімкнути автоматичне перемикання розкладки",
        CheckAutoRuUk: "Автоматично розрізняти й перемикати RU ↔ UA",
        CheckAltGrPl: "Миттєво перемикати на PL при вводі через AltGr (ą, ć, ę, ł, ń, ó, ś, ź, ż)",
        CheckEnToPlDict: "Перемикати EN → PL за словником (якщо забули змінити розкладку, напр. czesc)",
        CheckPlToEnDict: "Перемикати PL → EN за словником (не радимо, якщо пишете англійські слова в польському тексті)",
        CheckAutoTranslit: "Автотрансліт латиниці в кирилицю (privet → привет, pryvit → привіт; вручну: Ctrl+Pause)",
        CheckAutoTypo: "Автовиправлення помилок і одруків (teh/helllo → hello, приевт → привет, прівіт → привіт)",
        CheckUndoBackspace: "Скасовувати автоперемикання/виправлення швидким Backspace (і запам'ятовувати слово)",
        GroupHotkeysAndUi: "Гарячі клавіші та інтерфейс",
        ManualHotkeyLabel: "Клавіша ручного виправлення останнього слова:",
        CheckDoubleShift: "Подвійне натискання Shift також конвертує останнє слово",
        CheckPlaySound: "Відтворювати м'який звук при перемиканні або виправленні",
        CheckFloatingIndicator: "Показувати спливаючий індикатор при перемиканні",
        CheckStartup: "Запускати разом із Windows",
        GroupExcludedProcesses: "Виключені процеси (.exe без розширення)",
        GroupIgnoredWords: "Слова-винятки (не перемикаються)",
        BtnAdd: "Додати",
        BtnRemove: "Видалити",
        BtnClearList: "Очистити список",
        TestHint: "Поле для перевірки (наберіть 'ghbdtn ', 'ghbdsn ', 'czesc ', 'pryvit ', 'helllo ' або натисніть Pause / Ctrl+Pause):",
        GroupRecentSwitches: "Останні перемикання",
        HintCloseToTray: "Підказка: закриття вікна згортає програму в трей.",
        HintSaved: "Налаштування збережено.",
        BtnSave: "Зберегти",
        BtnHideToTray: "Сховати в трей",
        TrayAutoOn: "Автоперемикання: УВІМК",
        TrayAutoPaused: "Автоперемикання: ПАУЗА",
        TrayStatusAutoOn: "Авто УВІМК",
        TrayStatusPaused: "Пауза",
        TraySettings: "Налаштування...",
        TrayExit: "Вихід",
        BtnDonate: "☕ Підтримати (PayPal)",
        AlreadyRunningMessage: "KeySwitcher уже запущено в системному треї.");

    private static readonly UiStrings Ru = new(
        SettingsWindowTitle: "KeySwitcher — Настройки",
        CurrentLayoutLabel: "Текущая раскладка: ",
        InstalledLayoutsPrefix: "Установленные раскладки Windows: ",
        InstalledLayoutsNone: "Установленные раскладки не обнаружены",
        AuthorLine: "Автор: TaToStas · v1.0.1",
        TabGeneral: "Основные",
        TabExclusions: "Исключения",
        TabTestAndLog: "Тест и журнал",
        GroupUiLanguage: "Язык интерфейса",
        UiLanguageLabel: "Язык программы:",
        UiLangAuto: "Авто (язык системы)",
        GroupActiveLanguages: "Активные языки",
        GroupSwitchRules: "Правила переключения",
        CheckAutoSwitch: "Включить автоматическое переключение раскладки",
        CheckAutoRuUk: "Автоматически различать и переключать RU ↔ UA",
        CheckAltGrPl: "Мгновенно переключать на PL при вводе через AltGr (ą, ć, ę, ł, ń, ó, ś, ź, ż)",
        CheckEnToPlDict: "Переключать EN → PL по словарю (если забыли сменить раскладку, напр. czesc)",
        CheckPlToEnDict: "Переключать PL → EN по словарю (не рекомендуется, если пишете английские слова в польском)",
        CheckAutoTranslit: "Автотранслит латиницы в кириллицу (privet → привет, pryvit → привіт; вручную: Ctrl+Pause)",
        CheckAutoTypo: "Автоисправление опечаток и ошибок (helllo → hello, приевт → привет, прівіт → привіт)",
        CheckUndoBackspace: "Отменять автопереключение/исправление быстрым Backspace (и запоминать слово)",
        GroupHotkeysAndUi: "Горячие клавиши и интерфейс",
        ManualHotkeyLabel: "Клавиша ручного исправления последнего слова:",
        CheckDoubleShift: "Двойное нажатие Shift также конвертирует последнее слово",
        CheckPlaySound: "Воспроизводить мягкий звук при переключении или исправлении",
        CheckFloatingIndicator: "Показывать всплывающий индикатор при переключении",
        CheckStartup: "Запускать вместе с Windows",
        GroupExcludedProcesses: "Исключённые процессы (.exe без расширения)",
        GroupIgnoredWords: "Слова-исключения (не переключаются)",
        BtnAdd: "Добавить",
        BtnRemove: "Удалить",
        BtnClearList: "Очистить список",
        TestHint: "Поле для проверки (наберите 'ghbdtn ', 'ghbdsn ', 'czesc ', 'privet ', 'helllo ' или нажмите Pause / Ctrl+Pause):",
        GroupRecentSwitches: "Последние переключения",
        HintCloseToTray: "Подсказка: закрытие окна сворачивает приложение в трей.",
        HintSaved: "Настройки сохранены.",
        BtnSave: "Сохранить",
        BtnHideToTray: "Скрыть в трей",
        TrayAutoOn: "Автопереключение: ВКЛ",
        TrayAutoPaused: "Автопереключение: ПАУЗА",
        TrayStatusAutoOn: "Авто ВКЛ",
        TrayStatusPaused: "Пауза",
        TraySettings: "Настройки...",
        TrayExit: "Выход",
        BtnDonate: "☕ Поддержать (PayPal)",
        AlreadyRunningMessage: "KeySwitcher уже запущен в системном трее.");

    private static readonly UiStrings Pl = new(
        SettingsWindowTitle: "KeySwitcher — Ustawienia",
        CurrentLayoutLabel: "Bieżący układ: ",
        InstalledLayoutsPrefix: "Zainstalowane układy Windows: ",
        InstalledLayoutsNone: "Nie wykryto zainstalowanych układów",
        AuthorLine: "Autor: TaToStas · v1.0.1",
        TabGeneral: "Ogólne",
        TabExclusions: "Wyjątki",
        TabTestAndLog: "Test i dziennik",
        GroupUiLanguage: "Język interfejsu",
        UiLanguageLabel: "Język programu:",
        UiLangAuto: "Auto (język systemu)",
        GroupActiveLanguages: "Aktywne języki",
        GroupSwitchRules: "Zasady przełączania",
        CheckAutoSwitch: "Włącz automatyczne przełączanie układu klawiatury",
        CheckAutoRuUk: "Automatycznie rozróżniaj i przełączaj RU ↔ UA",
        CheckAltGrPl: "Natychmiast przełączaj na PL przy użyciu AltGr (ą, ć, ę, ł, ń, ó, ś, ź, ż)",
        CheckEnToPlDict: "Przełączaj EN → PL ze słownika (gdy zapomnisz zmienić układ, np. czesc)",
        CheckPlToEnDict: "Przełączaj PL → EN ze słownika (niezalecane, jeśli wpisujesz angielskie słowa w polskim tekście)",
        CheckAutoTranslit: "Autotransliteracja łaciny na cyrylicę (privet → привет, pryvit → привіт; ręcznie: Ctrl+Pause)",
        CheckAutoTypo: "Autokorekta literówek (helllo → hello, przerpaszam → przepraszam, приевт → привет)",
        CheckUndoBackspace: "Cofaj autoprzełączenie/korektę szybkim Backspace (i dodawaj słowo do wyjątków)",
        GroupHotkeysAndUi: "Skróty klawiszowe i interfejs",
        ManualHotkeyLabel: "Klawisz ręcznej konwersji ostatniego słowa:",
        CheckDoubleShift: "Podwójne naciśnięcie Shift również konwertuje ostatnie słowo",
        CheckPlaySound: "Odtwarzaj cichy dźwięk przy przełączeniu lub korekcie",
        CheckFloatingIndicator: "Pokazuj pływający wskaźnik po przełączeniu",
        CheckStartup: "Uruchamiaj razem z systemem Windows",
        GroupExcludedProcesses: "Wykluczone procesy (.exe bez rozszerzenia)",
        GroupIgnoredWords: "Ignorowane słowa (nie będą przełączane)",
        BtnAdd: "Dodaj",
        BtnRemove: "Usuń",
        BtnClearList: "Wyczyść listę",
        TestHint: "Pole testowe (wpisz 'ghbdtn ', 'ghbdsn ', 'czesc ', 'privet ', 'przerpaszam ' lub naciśnij Pause / Ctrl+Pause):",
        GroupRecentSwitches: "Ostatnie przełączenia",
        HintCloseToTray: "Wskazówka: zamknięcie okna minimalizuje aplikację do zasobnika.",
        HintSaved: "Ustawienia zapisane.",
        BtnSave: "Zapisz",
        BtnHideToTray: "Ukryj w zasobniku",
        TrayAutoOn: "Autoprzełączanie: WŁ.",
        TrayAutoPaused: "Autoprzełączanie: PAUZA",
        TrayStatusAutoOn: "Auto WŁ.",
        TrayStatusPaused: "Pauza",
        TraySettings: "Ustawienia...",
        TrayExit: "Zakończ",
        BtnDonate: "☕ Wesprzyj (PayPal)",
        AlreadyRunningMessage: "KeySwitcher jest już uruchomiony w zasobniku systemowym.");

    private static readonly UiStrings En = new(
        SettingsWindowTitle: "KeySwitcher — Settings",
        CurrentLayoutLabel: "Current layout: ",
        InstalledLayoutsPrefix: "Installed Windows layouts: ",
        InstalledLayoutsNone: "No supported layouts detected",
        AuthorLine: "Author: TaToStas · v1.0.1",
        TabGeneral: "General",
        TabExclusions: "Exclusions",
        TabTestAndLog: "Test & Log",
        GroupUiLanguage: "Interface Language",
        UiLanguageLabel: "UI language:",
        UiLangAuto: "Auto (System language)",
        GroupActiveLanguages: "Active Languages",
        GroupSwitchRules: "Switching Rules",
        CheckAutoSwitch: "Enable automatic keyboard layout switching",
        CheckAutoRuUk: "Automatically distinguish and switch RU ↔ UA",
        CheckAltGrPl: "Instantly switch to PL when typing Polish diacritics with AltGr (ą, ć, ę, ł, ń, ó, ś, ź, ż)",
        CheckEnToPlDict: "Switch EN → PL by dictionary (e.g. czesc without AltGr)",
        CheckPlToEnDict: "Switch PL → EN by dictionary (not recommended when typing English words inside Polish)",
        CheckAutoTranslit: "Auto-transliterate Latin to Cyrillic (privet → привет, pryvit → привіт; manual: Ctrl+Pause)",
        CheckAutoTypo: "Auto-correct single-edit typos (helllo → hello, приевт → привет, прівіт → привіт)",
        CheckUndoBackspace: "Undo auto-switch/fix on immediate Backspace (and add word to ignore list)",
        GroupHotkeysAndUi: "Hotkeys & Interface",
        ManualHotkeyLabel: "Manual last-word conversion key:",
        CheckDoubleShift: "Double-tap Shift also converts the last word",
        CheckPlaySound: "Play subtle sound on switch or correction",
        CheckFloatingIndicator: "Show floating indicator pill on switch",
        CheckStartup: "Run with Windows startup",
        GroupExcludedProcesses: "Excluded processes (.exe without extension)",
        GroupIgnoredWords: "Ignored words (never auto-switched)",
        BtnAdd: "Add",
        BtnRemove: "Remove",
        BtnClearList: "Clear list",
        TestHint: "Test box (try typing 'ghbdtn ', 'ghbdsn ', 'czesc ', 'privet ', 'helllo ' or press Pause / Ctrl+Pause):",
        GroupRecentSwitches: "Recent Switches",
        HintCloseToTray: "Tip: closing this window minimizes the app to the system tray.",
        HintSaved: "Settings saved.",
        BtnSave: "Save",
        BtnHideToTray: "Hide to Tray",
        TrayAutoOn: "Auto-Switch: ON",
        TrayAutoPaused: "Auto-Switch: PAUSED",
        TrayStatusAutoOn: "Auto ON",
        TrayStatusPaused: "Paused",
        TraySettings: "Settings...",
        TrayExit: "Exit",
        BtnDonate: "☕ Donate (PayPal)",
        AlreadyRunningMessage: "KeySwitcher is already running in the system tray.");

    public static string ResolveLanguageCode(string? uiLanguageSetting)
    {
        if (!string.IsNullOrWhiteSpace(uiLanguageSetting)
            && !string.Equals(uiLanguageSetting, "auto", StringComparison.OrdinalIgnoreCase))
        {
            return uiLanguageSetting.ToLowerInvariant() switch
            {
                "uk" or "ru" or "pl" or "en" => uiLanguageSetting.ToLowerInvariant(),
                _ => "en"
            };
        }

        string iso = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
        return iso switch
        {
            "uk" => "uk",
            "ru" => "ru",
            "pl" => "pl",
            _ => "en"
        };
    }

    public static UiStrings Get(string? uiLanguageSetting) => ResolveLanguageCode(uiLanguageSetting) switch
    {
        "uk" => Uk,
        "ru" => Ru,
        "pl" => Pl,
        _ => En
    };
}
