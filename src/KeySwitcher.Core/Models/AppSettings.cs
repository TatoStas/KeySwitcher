namespace KeySwitcher.Core.Models;

public sealed class AppSettings
{
    public bool AutoSwitchEnabled { get; set; } = true;
    public bool AutoSwitchRuUk { get; set; } = true;
    public bool SwitchEnToPlOnAltGr { get; set; } = true;
    public bool SwitchEnToPlByDictionary { get; set; } = true;
    public bool SwitchPlToEnByDictionary { get; set; } = false;
    public bool UndoOnImmediateBackspace { get; set; } = true;
    public bool SkipAutoSwitchOnCapsLock { get; set; } = true;
    public bool FixMixedCaseEnabled { get; set; } = true;
    public bool AutoCorrectTyposEnabled { get; set; } = true;
    public bool AutoTransliterateEnabled { get; set; } = true;
    public bool PlaySoundOnSwitch { get; set; } = true;
    public bool ShowFloatingIndicator { get; set; } = true;
    public bool HideSystemLanguageBar { get; set; } = false;
    public bool RunAtStartup { get; set; } = true;
    public string UiLanguage { get; set; } = "auto";
    public int MinWordLengthForAutoSwitch { get; set; } = 2;

    /// <summary>
    /// Virtual key code for manual last-word conversion (default: 0x13 = VK_PAUSE).
    /// </summary>
    public uint ManualConvertVirtualKey { get; set; } = 0x13;

    /// <summary>
    /// Enables double-tap Shift as an additional manual last-word conversion trigger.
    /// </summary>
    public bool DoubleShiftConvertsWord { get; set; } = false;

    public HashSet<LanguageCode> EnabledLanguages { get; set; } =
    [
        LanguageCode.En,
        LanguageCode.Ru,
        LanguageCode.Uk,
        LanguageCode.Pl
    ];

    public List<string> ExcludedProcesses { get; set; } =
    [
        "cmd",
        "powershell",
        "pwsh",
        "windowsterminal",
        "wt",
        "conhost",
        "mintty",
        "putty",
        "keepass",
        "keepassxc",
        "1password",
        "bitwarden"
    ];

    public HashSet<string> IgnoredWords { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
