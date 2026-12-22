using System.Diagnostics;
using Microsoft.Win32;

namespace KeySwitcher.App.Services;

public static class SystemLangBarService
{
    private const string LangBarKeyPath = @"Software\Microsoft\CTF\LangBar";
    private const string ShowStatusValue = "ShowStatus";
    private const string PreviousStatusValue = "KeySwitcherPreviousShowStatus";

    public static void SetHidden(bool hide)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(LangBarKeyPath, writable: true);
            if (key is null) return;

            if (hide)
            {
                if (key.GetValue(PreviousStatusValue) is null)
                {
                    object? current = key.GetValue(ShowStatusValue);
                    if (current is int currInt && currInt != 3)
                        key.SetValue(PreviousStatusValue, currInt, RegistryValueKind.DWord);
                }
                // 3 = hidden
                key.SetValue(ShowStatusValue, 3, RegistryValueKind.DWord);
            }
            else
            {
                int restore = 4; // 4 = docked in taskbar
                if (key.GetValue(PreviousStatusValue) is int prevInt)
                {
                    restore = prevInt;
                    key.DeleteValue(PreviousStatusValue, throwOnMissingValue: false);
                }
                if (key.GetValue(ShowStatusValue) is int curr && curr == 3)
                    key.SetValue(ShowStatusValue, restore, RegistryValueKind.DWord);
            }
        }
        catch
        {
            // Ignore registry permission errors
        }
    }

    public static void OpenLanguageBarSettings()
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:typing-advanced") { UseShellExecute = true });
        }
        catch
        {
            try
            {
                Process.Start(new ProcessStartInfo("rundll32.exe", "shell32.dll,Control_RunDLL input.dll") { UseShellExecute = true });
            }
            catch
            {
                // Ignore shell launch errors
            }
        }
    }
}
