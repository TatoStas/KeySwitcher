using System.Windows;
using System.Windows.Threading;
using KeySwitcher.App.Native;
using KeySwitcher.App.Services;
using KeySwitcher.App.Views;
using KeySwitcher.Core.Engine;
using KeySwitcher.Core.Language;
using KeySwitcher.Core.Models;
using KeySwitcher.Core.Settings;

namespace KeySwitcher.App;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstanceMutex;
    private Win32KeyboardBackend? _backend;
    private SwitcherEngine? _engine;
    private TrayIconService? _tray;
    private SoundService? _soundService;
    private SettingsWindow? _settingsWindow;
    private FloatingIndicatorWindow? _indicatorWindow;
    private AppSettings _settings = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(initiallyOwned: true, "Global\\KeySwitcherSingleInstance", out bool createdNew);
        if (!createdNew)
        {
            var msgStrings = UiLocalizer.Get(SettingsStore.Load().UiLanguage);
            System.Windows.MessageBox.Show(msgStrings.AlreadyRunningMessage, "KeySwitcher",
                MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        _settings = SettingsStore.Load();
        StartupService.SetRunAtStartup(_settings.RunAtStartup);
        if (_settings.HideSystemLanguageBar)
            SystemLangBarService.SetHidden(true);
        var uiStrings = UiLocalizer.Get(_settings.UiLanguage);
        var models = LanguageDataLoader.LoadEmbeddedModels();
        var detector = new LanguageDetector(models);
        var transliterator = new Transliterator(models);
        var typoCorrector = new TypoCorrector(models);

        _backend = new Win32KeyboardBackend();
        _engine = new SwitcherEngine(_backend, detector, _settings, transliterator, typoCorrector);
        _engine.Switched += OnEngineSwitched;

        _soundService = new SoundService();
        _tray = new TrayIconService(_settings.AutoSwitchEnabled, uiStrings);
        _tray.OpenSettingsRequested += OpenSettings;
        _tray.ToggleAutoSwitchRequested += ToggleAutoSwitch;
        _tray.ExcludeActiveWindowRequested += ExcludeActiveWindow;
        _tray.SwitchLayoutRequested += lang =>
        {
            _backend.SwitchLayout(lang);
            _tray.UpdateState(lang, _settings.AutoSwitchEnabled);
            if (_settingsWindow is { IsVisible: true })
                _settingsWindow.UpdateActiveLanguage(lang);
        };
        _tray.ExitRequested += ExitApplication;

        _indicatorWindow = new FloatingIndicatorWindow();

        _backend.LanguageChanged += lang =>
        {
            Dispatcher.BeginInvoke(() =>
            {
                _tray?.UpdateState(lang, _settings.AutoSwitchEnabled);
                if (_settingsWindow is { IsVisible: true })
                    _settingsWindow.UpdateActiveLanguage(lang);
            });
        };

        _backend.AttachEngine(_engine);

        var initialLang = _backend.GetCurrentLanguage();
        _tray.UpdateState(initialLang, _settings.AutoSwitchEnabled, force: true);

        // Open settings on first run if user passed --settings, otherwise start silently in tray
        if (e.Args.Contains("--settings", StringComparer.OrdinalIgnoreCase))
            OpenSettings();
    }

    private void OnEngineSwitched(SwitchEventInfo info)
    {
        if (_settings.PlaySoundOnSwitch)
            _soundService?.Play(info.Kind);

        Dispatcher.BeginInvoke(() =>
        {
            _tray?.UpdateState(info.NewLanguage, _settings.AutoSwitchEnabled);
            _settingsWindow?.AppendLog(info);
            if (_settings.ShowFloatingIndicator)
                _indicatorWindow?.ShowSwitch(info.NewLanguage, info.OriginalText, info.NewText);
        });
    }

    private void OpenSettings()
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(
                () => _settings,
                ApplySettings,
                () => _backend?.GetInstalledLanguages() ?? []);
        }

        _settingsWindow.LoadFromSettings();
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    private void ApplySettings(AppSettings updated)
    {
        _settings = updated;
        if (_engine is not null)
            _engine.Settings = updated;

        SettingsStore.Save(updated);
        StartupService.SetRunAtStartup(updated.RunAtStartup);
        SystemLangBarService.SetHidden(updated.HideSystemLanguageBar);
        _tray?.SetStrings(UiLocalizer.Get(updated.UiLanguage));

        if (_backend is not null && _tray is not null)
            _tray.UpdateState(_backend.GetCurrentLanguage(), _settings.AutoSwitchEnabled, force: true);
    }

    private void ExcludeActiveWindow()
    {
        var procName = _backend?.LastExternalProcessName;
        var str = UiLocalizer.Get(_settings.UiLanguage);
        if (string.IsNullOrWhiteSpace(procName))
        {
            _tray?.ShowNotification("KeySwitcher", str.TrayExcludeNone, System.Windows.Forms.ToolTipIcon.Warning);
            return;
        }

        if (_settings.ExcludedProcesses.Any(p => string.Equals(p, procName, StringComparison.OrdinalIgnoreCase)))
        {
            _tray?.ShowNotification("KeySwitcher", string.Format(str.TrayExcludeAlready, procName));
            return;
        }

        _settings.ExcludedProcesses.Add(procName.ToLowerInvariant());
        ApplySettings(_settings);
        if (_settingsWindow is { IsVisible: true })
            _settingsWindow.LoadFromSettings();
        _tray?.ShowNotification("KeySwitcher", string.Format(str.TrayExcludeAdded, procName));
    }

    private void ToggleAutoSwitch()
    {
        _settings.AutoSwitchEnabled = !_settings.AutoSwitchEnabled;
        SettingsStore.Save(_settings);
        if (_backend is not null && _tray is not null)
            _tray.UpdateState(_backend.GetCurrentLanguage(), _settings.AutoSwitchEnabled, force: true);
    }

    private void ExitApplication()
    {
        _settingsWindow?.AllowClose();
        _settingsWindow?.Close();
        _indicatorWindow?.Close();
        _tray?.Dispose();
        _soundService?.Dispose();
        _backend?.Dispose();
        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _soundService?.Dispose();
        _backend?.Dispose();
        base.OnExit(e);
    }
}
