using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KeySwitcher.App.Native;
using KeySwitcher.App.Services;
using KeySwitcher.Core.Engine;
using KeySwitcher.Core.Models;
using KeySwitcher.Core.Settings;
using Microsoft.Win32;

namespace KeySwitcher.App.Views;

public partial class SettingsWindow : Window
{
    private readonly Func<AppSettings> _getSettings;
    private readonly Action<AppSettings> _applySettings;
    private readonly Func<IReadOnlyList<LanguageCode>> _getInstalledLanguages;
    private bool _allowRealClose;
    private bool _isLoading;

    public SettingsWindow(
        Func<AppSettings> getSettings,
        Action<AppSettings> applySettings,
        Func<IReadOnlyList<LanguageCode>> getInstalledLanguages)
    {
        InitializeComponent();
        GlassWindowHelper.EnableLiquidGlass(this);
        StateChanged += SettingsWindow_StateChanged;
        _getSettings = getSettings;
        _applySettings = applySettings;
        _getInstalledLanguages = getInstalledLanguages;
        LoadFromSettings();
    }

    public void AllowClose() => _allowRealClose = true;

    public void LoadFromSettings()
    {
        _isLoading = true;
        try
        {
            var s = _getSettings();

            foreach (ComboBoxItem item in UiLangCombo.Items)
            {
                if (item.Tag is string tag && string.Equals(tag, s.UiLanguage, StringComparison.OrdinalIgnoreCase))
                {
                    UiLangCombo.SelectedItem = item;
                    break;
                }
            }
            if (UiLangCombo.SelectedItem is null && UiLangCombo.Items.Count > 0)
                UiLangCombo.SelectedIndex = 0;

            LangEnCheck.IsChecked = s.EnabledLanguages.Contains(LanguageCode.En);
            LangRuCheck.IsChecked = s.EnabledLanguages.Contains(LanguageCode.Ru);
            LangUkCheck.IsChecked = s.EnabledLanguages.Contains(LanguageCode.Uk);
            LangPlCheck.IsChecked = s.EnabledLanguages.Contains(LanguageCode.Pl);

            AutoSwitchCheck.IsChecked = s.AutoSwitchEnabled;
            AutoRuUkCheck.IsChecked = s.AutoSwitchRuUk;
            AltGrPlCheck.IsChecked = s.SwitchEnToPlOnAltGr;
            EnToPlDictCheck.IsChecked = s.SwitchEnToPlByDictionary;
            PlToEnDictCheck.IsChecked = s.SwitchPlToEnByDictionary;
            AutoTranslitCheck.IsChecked = s.AutoTransliterateEnabled;
            AutoTypoCheck.IsChecked = s.AutoCorrectTyposEnabled;
            FixMixedCaseCheck.IsChecked = s.FixMixedCaseEnabled;
            UndoBackspaceCheck.IsChecked = s.UndoOnImmediateBackspace;

            DoubleShiftCheck.IsChecked = s.DoubleShiftConvertsWord;
            PlaySoundCheck.IsChecked = s.PlaySoundOnSwitch;
            FloatingIndicatorCheck.IsChecked = s.ShowFloatingIndicator;
            HideSystemLangBarCheck.IsChecked = s.HideSystemLanguageBar;
            StartupCheck.IsChecked = s.RunAtStartup;

            foreach (ComboBoxItem item in ManualKeyCombo.Items)
            {
                if (item.Tag is string tagStr && uint.TryParse(tagStr, out uint vk) && vk == s.ManualConvertVirtualKey)
                {
                    ManualKeyCombo.SelectedItem = item;
                    break;
                }
            }
            if (ManualKeyCombo.SelectedItem is null && ManualKeyCombo.Items.Count > 0)
                ManualKeyCombo.SelectedIndex = 0;

            ExcludedProcessList.ItemsSource = null;
            ExcludedProcessList.ItemsSource = s.ExcludedProcesses.OrderBy(x => x).ToList();

            IgnoredWordsList.ItemsSource = null;
            IgnoredWordsList.ItemsSource = s.IgnoredWords.OrderBy(x => x).ToList();

            ApplyLocalization(s.UiLanguage);
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void ApplyLocalization(string? uiLanguageSetting)
    {
        var str = UiLocalizer.Get(uiLanguageSetting);
        Title = str.SettingsWindowTitle;
        CurrentLayoutLabelText.Text = str.CurrentLayoutLabel;
        AuthorLineText.Text = str.AuthorLine;
        DonateButton.Content = str.BtnDonate;
        CheckUpdatesButton.Content = str.BtnCheckUpdates;

        var installed = _getInstalledLanguages();
        InstalledLayoutsText.Text = installed.Count > 0
            ? $"{str.InstalledLayoutsPrefix}{string.Join(", ", installed.Select(l => l.ShortCode()))}"
            : str.InstalledLayoutsNone;

        TabGeneralItem.Header = str.TabGeneral;
        TabExclusionsItem.Header = str.TabExclusions;
        TabTestLogItem.Header = str.TabTestAndLog;

        GroupUiLangBox.Header = str.GroupUiLanguage;
        UiLangLabelText.Text = str.UiLanguageLabel;
        UiLangAutoItem.Content = str.UiLangAuto;
        GroupActiveLangsBox.Header = str.GroupActiveLanguages;
        GroupSwitchRulesBox.Header = str.GroupSwitchRules;
        GroupHotkeysUiBox.Header = str.GroupHotkeysAndUi;

        AutoSwitchCheck.Content = str.CheckAutoSwitch;
        AutoRuUkCheck.Content = str.CheckAutoRuUk;
        AltGrPlCheck.Content = str.CheckAltGrPl;
        EnToPlDictCheck.Content = str.CheckEnToPlDict;
        PlToEnDictCheck.Content = str.CheckPlToEnDict;
        AutoTranslitCheck.Content = str.CheckAutoTranslit;
        AutoTypoCheck.Content = str.CheckAutoTypo;
        FixMixedCaseCheck.Content = str.CheckFixMixedCase;
        UndoBackspaceCheck.Content = str.CheckUndoBackspace;

        ManualHotkeyLabelText.Text = str.ManualHotkeyLabel;
        DoubleShiftCheck.Content = str.CheckDoubleShift;
        PlaySoundCheck.Content = str.CheckPlaySound;
        FloatingIndicatorCheck.Content = str.CheckFloatingIndicator;
        HideSystemLangBarCheck.Content = str.CheckHideSystemLangBar;
        OpenLangBarSettingsButton.Content = str.BtnOpenLangBarSettings;
        StartupCheck.Content = str.CheckStartup;

        GroupExcludedProcBox.Header = str.GroupExcludedProcesses;
        GroupIgnoredWordsBox.Header = str.GroupIgnoredWords;
        AddProcessButton.Content = str.BtnAdd;
        RemoveProcessButton.Content = str.BtnRemove;
        ClearIgnoredButton.Content = str.BtnClearList;
        ExportSettingsButton.Content = str.BtnExportSettings;
        ImportSettingsButton.Content = str.BtnImportSettings;

        TestHintText.Text = str.TestHint;
        GroupRecentSwitchesBox.Header = str.GroupRecentSwitches;
        StatusHintText.Text = str.HintCloseToTray;
        SaveButton.Content = str.BtnSave;
        HideButton.Content = str.BtnHideToTray;
    }

    public void UpdateActiveLanguage(LanguageCode lang)
    {
        CurrentLangText.Text = lang.ShortCode();
        CurrentLangPill.Background = lang switch
        {
            LanguageCode.En => new SolidColorBrush(System.Windows.Media.Color.FromArgb(220, 37, 99, 235)),
            LanguageCode.Ru => new SolidColorBrush(System.Windows.Media.Color.FromArgb(220, 185, 28, 28)),
            LanguageCode.Uk => new SolidColorBrush(System.Windows.Media.Color.FromArgb(220, 2, 132, 199)),
            LanguageCode.Pl => new SolidColorBrush(System.Windows.Media.Color.FromArgb(220, 220, 38, 38)),
            _ => new SolidColorBrush(System.Windows.Media.Color.FromArgb(200, 71, 85, 105))
        };
    }

    public void AppendLog(SwitchEventInfo info)
    {
        string mode = info.Kind switch
        {
            SwitchKind.AutoLayout => "AUTO",
            SwitchKind.ManualLayout => "MANUAL",
            SwitchKind.Transliterate => "TRANSLIT",
            SwitchKind.TypoFix => "TYPO",
            SwitchKind.CaseFix => "CASE",
            SwitchKind.Undo => "UNDO",
            _ => "SWITCH"
        };
        string entry = $"[{info.TimestampUtc.ToLocalTime():HH:mm:ss}] [{mode}] {info.OriginalLanguage.ShortCode()}→{info.NewLanguage.ShortCode()} | \"{info.OriginalText}\" → \"{info.NewText}\" ({info.Reason})";
        LogList.Items.Insert(0, entry);
        while (LogList.Items.Count > 100)
            LogList.Items.RemoveAt(LogList.Items.Count - 1);
    }

    private void UiLangCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading) return;
        if (UiLangCombo.SelectedItem is ComboBoxItem sel && sel.Tag is string langCode)
            ApplyLocalization(langCode);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var current = _getSettings();
        var enabled = new HashSet<LanguageCode>();
        if (LangEnCheck.IsChecked == true) enabled.Add(LanguageCode.En);
        if (LangRuCheck.IsChecked == true) enabled.Add(LanguageCode.Ru);
        if (LangUkCheck.IsChecked == true) enabled.Add(LanguageCode.Uk);
        if (LangPlCheck.IsChecked == true) enabled.Add(LanguageCode.Pl);

        uint manualVk = 0x13;
        if (ManualKeyCombo.SelectedItem is ComboBoxItem sel && sel.Tag is string tagStr && uint.TryParse(tagStr, out uint parsed))
            manualVk = parsed;

        string uiLang = "auto";
        if (UiLangCombo.SelectedItem is ComboBoxItem uiSel && uiSel.Tag is string uiTag)
            uiLang = uiTag;

        var updated = new AppSettings
        {
            EnabledLanguages = enabled,
            AutoSwitchEnabled = AutoSwitchCheck.IsChecked == true,
            AutoSwitchRuUk = AutoRuUkCheck.IsChecked == true,
            SwitchEnToPlOnAltGr = AltGrPlCheck.IsChecked == true,
            SwitchEnToPlByDictionary = EnToPlDictCheck.IsChecked == true,
            SwitchPlToEnByDictionary = PlToEnDictCheck.IsChecked == true,
            AutoTransliterateEnabled = AutoTranslitCheck.IsChecked == true,
            AutoCorrectTyposEnabled = AutoTypoCheck.IsChecked == true,
            FixMixedCaseEnabled = FixMixedCaseCheck.IsChecked == true,
            UndoOnImmediateBackspace = UndoBackspaceCheck.IsChecked == true,
            SkipAutoSwitchOnCapsLock = current.SkipAutoSwitchOnCapsLock,
            ManualConvertVirtualKey = manualVk,
            DoubleShiftConvertsWord = DoubleShiftCheck.IsChecked == true,
            PlaySoundOnSwitch = PlaySoundCheck.IsChecked == true,
            ShowFloatingIndicator = FloatingIndicatorCheck.IsChecked == true,
            HideSystemLanguageBar = HideSystemLangBarCheck.IsChecked == true,
            RunAtStartup = StartupCheck.IsChecked == true,
            UiLanguage = uiLang,
            MinWordLengthForAutoSwitch = current.MinWordLengthForAutoSwitch,
            ExcludedProcesses = (ExcludedProcessList.ItemsSource as IEnumerable<string>)?.ToList() ?? current.ExcludedProcesses,
            IgnoredWords = new HashSet<string>(
                (IgnoredWordsList.ItemsSource as IEnumerable<string>) ?? current.IgnoredWords,
                StringComparer.OrdinalIgnoreCase)
        };

        _applySettings(updated);
        ApplyLocalization(uiLang);
        StatusHintText.Text = UiLocalizer.Get(uiLang).HintSaved;
    }

    private void Hide_Click(object sender, RoutedEventArgs e) => Hide();

    private void OpenLangBarSettings_Click(object sender, RoutedEventArgs e)
        => SystemLangBarService.OpenLanguageBarSettings();

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        var str = UiLocalizer.Get((UiLangCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? _getSettings().UiLanguage);
        CheckUpdatesButton.IsEnabled = false;
        try
        {
            var res = await UpdateCheckerService.CheckForUpdatesAsync();
            if (!res.Success)
            {
                System.Windows.MessageBox.Show(str.UpdateError, "KeySwitcher", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            else if (res.IsUpdateAvailable)
            {
                var answer = System.Windows.MessageBox.Show(
                    string.Format(str.UpdateAvailable, $"v{res.LatestVersion}"),
                    "KeySwitcher",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Information);
                if (answer == MessageBoxResult.Yes)
                {
                    try { Process.Start(new ProcessStartInfo(res.ReleaseUrl) { UseShellExecute = true }); } catch { }
                }
            }
            else
            {
                System.Windows.MessageBox.Show(
                    string.Format(str.UpdateUpToDate, $"v{res.CurrentVersion}"),
                    "KeySwitcher",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }
        finally
        {
            CheckUpdatesButton.IsEnabled = true;
        }
    }

    private void ExportSettings_Click(object sender, RoutedEventArgs e)
    {
        var str = UiLocalizer.Get((UiLangCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? _getSettings().UiLanguage);
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = str.BtnExportSettings,
            Filter = "JSON files (*.json)|*.json",
            FileName = "keyswitcher-settings.json"
        };
        if (dlg.ShowDialog(this) != true) return;

        SettingsStore.Save(_getSettings(), dlg.FileName);
        StatusHintText.Text = str.ExportSuccess;
    }

    private void ImportSettings_Click(object sender, RoutedEventArgs e)
    {
        var str = UiLocalizer.Get((UiLangCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? _getSettings().UiLanguage);
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = str.BtnImportSettings,
            Filter = "JSON files (*.json)|*.json"
        };
        if (dlg.ShowDialog(this) != true) return;

        try
        {
            string json = System.IO.File.ReadAllText(dlg.FileName);
            var loaded = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(json, new System.Text.Json.JsonSerializerOptions
            {
                Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
            });
            if (loaded is null)
            {
                System.Windows.MessageBox.Show(str.ImportError, "KeySwitcher", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _applySettings(loaded);
            LoadFromSettings();
            StatusHintText.Text = str.ImportSuccess;
        }
        catch
        {
            System.Windows.MessageBox.Show(str.ImportError, "KeySwitcher", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void MinimizeWindow_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void MaximizeRestore_Click(object sender, RoutedEventArgs e)
        => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void CloseToTray_Click(object sender, RoutedEventArgs e) => Close();

    private void SettingsWindow_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Maximized)
        {
            MaximizeGlyph.Data = Geometry.Parse("M 0,2.5 L 6.5,2.5 L 6.5,9 L 0,9 Z M 2.5,2.5 L 2.5,0 L 9,0 L 9,6.5 L 6.5,6.5");
        }
        else
        {
            MaximizeGlyph.Data = Geometry.Parse("M 0,0 L 9,0 L 9,9 L 0,9 Z");
        }
    }

    private void NewProcessBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            AddProcess_Click(sender, e);
            e.Handled = true;
        }
    }

    private void Donate_Click(object sender, RoutedEventArgs e) => UiLocalizer.OpenDonatePage();

    private void AddProcess_Click(object sender, RoutedEventArgs e)
    {
        string name = NewProcessBox.Text.Trim().ToLowerInvariant();
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            name = name[..^4];
        if (string.IsNullOrWhiteSpace(name)) return;

        var items = ((ExcludedProcessList.ItemsSource as IEnumerable<string>) ?? []).ToList();
        if (!items.Contains(name, StringComparer.OrdinalIgnoreCase))
            items.Add(name);

        ExcludedProcessList.ItemsSource = items.OrderBy(x => x).ToList();
        NewProcessBox.Clear();
    }

    private void RemoveProcess_Click(object sender, RoutedEventArgs e)
    {
        if (ExcludedProcessList.SelectedItem is not string selected) return;
        var items = ((ExcludedProcessList.ItemsSource as IEnumerable<string>) ?? [])
            .Where(x => !string.Equals(x, selected, StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x)
            .ToList();
        ExcludedProcessList.ItemsSource = items;
    }

    private void ClearIgnoredWords_Click(object sender, RoutedEventArgs e)
    {
        IgnoredWordsList.ItemsSource = Array.Empty<string>();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowRealClose)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnClosing(e);
    }
}
