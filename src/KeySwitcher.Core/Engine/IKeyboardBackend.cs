using KeySwitcher.Core.Models;

namespace KeySwitcher.Core.Engine;

public interface IKeyboardBackend
{
    LanguageCode GetCurrentLanguage();
    IReadOnlyList<LanguageCode> GetInstalledLanguages();
    string SimulateText(IReadOnlyList<KeyStroke> keyStrokes, LanguageCode targetLanguage);
    string SimulateKey(KeyStroke stroke, LanguageCode targetLanguage);
    bool IsPasswordFieldFocused();
    bool IsForegroundExcluded(IReadOnlyCollection<string> excludedProcesses);
    void ReplaceText(int backspaceCount, string replacementText, LanguageCode targetLanguage, uint? trailingVirtualKey = null);
    void SwitchLayout(LanguageCode targetLanguage);
}
