using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using KeySwitcher.Core.Engine;
using KeySwitcher.Core.Models;
using static KeySwitcher.App.Native.Win32Interop;

namespace KeySwitcher.App.Native;

public sealed class Win32KeyboardBackend : IKeyboardBackend, IDisposable
{
    private readonly LowLevelProc _keyboardProc;
    private readonly LowLevelProc _mouseProc;
    private readonly WinEventDelegate _winEventProc;

    private nint _keyboardHook;
    private nint _mouseHook;
    private nint _winEventHook;

    private SwitcherEngine? _engine;
    private bool _physicalAltGrDown;
    private bool _isReplacing;

    // Cache HKL lookups briefly to keep hook path sub-millisecond
    private readonly Dictionary<LanguageCode, nint> _hklByLanguage = new();
    private DateTime _lastLayoutRefreshUtc = DateTime.MinValue;
    private LanguageCode _lastObservedLanguage = LanguageCode.Unknown;
    private string? _lastExternalProcessName;

    public event Action<LanguageCode>? LanguageChanged;

    public string? LastExternalProcessName => _lastExternalProcessName;

    public Win32KeyboardBackend()
    {
        _keyboardProc = KeyboardHookCallback;
        _mouseProc = MouseHookCallback;
        _winEventProc = WinEventCallback;
    }

    public void AttachEngine(SwitcherEngine engine)
    {
        _engine = engine;
        RefreshInstalledLayouts();

        nint hMod = GetModuleHandle(Process.GetCurrentProcess().MainModule?.ModuleName);
        _keyboardHook = SetWindowsHookEx(WH_KEYBOARD_LL, _keyboardProc, hMod, 0);
        _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, hMod, 0);
        _winEventHook = SetWinEventHook(
            EVENT_SYSTEM_FOREGROUND,
            EVENT_SYSTEM_FOREGROUND,
            nint.Zero,
            _winEventProc,
            0,
            0,
            WINEVENT_OUTOFCONTEXT);
    }

    public LanguageCode GetCurrentLanguage()
    {
        nint fg = GetForegroundWindow();
        if (fg == nint.Zero) return LanguageCode.Unknown;

        uint threadId = GetWindowThreadProcessId(fg, out _);
        if (threadId == 0) return LanguageCode.Unknown;

        // Check GUI thread focus first for UWP/Chromium child thread accuracy
        var gui = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
        if (GetGUIThreadInfo(threadId, ref gui) && gui.hwndFocus != nint.Zero)
        {
            uint focusThread = GetWindowThreadProcessId(gui.hwndFocus, out _);
            if (focusThread != 0)
            {
                nint focusHkl = GetKeyboardLayout(focusThread);
                var focusLang = LanguageCodeExtensions.FromHkl(focusHkl);
                if (focusLang != LanguageCode.Unknown)
                    return focusLang;
            }
        }

        nint hkl = GetKeyboardLayout(threadId);
        return LanguageCodeExtensions.FromHkl(hkl);
    }

    public IReadOnlyList<LanguageCode> GetInstalledLanguages()
    {
        if ((DateTime.UtcNow - _lastLayoutRefreshUtc).TotalSeconds > 5)
            RefreshInstalledLayouts();

        return _hklByLanguage.Keys.ToList();
    }

    public void RefreshInstalledLayouts()
    {
        _hklByLanguage.Clear();
        int count = GetKeyboardLayoutList(0, null);
        if (count > 0)
        {
            var list = new nint[count];
            int actual = GetKeyboardLayoutList(count, list);
            for (int i = 0; i < actual; i++)
            {
                var lang = LanguageCodeExtensions.FromHkl(list[i]);
                if (lang == LanguageCode.Unknown) continue;

                // Prefer standard US 0x0409 if multiple EN layouts exist
                if (!_hklByLanguage.ContainsKey(lang) || (lang == LanguageCode.En && (list[i] & 0xFFFF) == 0x0409))
                {
                    _hklByLanguage[lang] = list[i];
                }
            }
        }

        _lastLayoutRefreshUtc = DateTime.UtcNow;
    }

    public string SimulateText(IReadOnlyList<KeyStroke> keyStrokes, LanguageCode targetLanguage)
    {
        if (!_hklByLanguage.TryGetValue(targetLanguage, out nint hkl))
            return string.Empty;

        var sb = new StringBuilder(keyStrokes.Count);
        foreach (var stroke in keyStrokes)
            sb.Append(SimulateKeyInternal(stroke, hkl));

        return sb.ToString();
    }

    public string SimulateKey(KeyStroke stroke, LanguageCode targetLanguage)
    {
        if (!_hklByLanguage.TryGetValue(targetLanguage, out nint hkl))
            return string.Empty;

        return SimulateKeyInternal(stroke, hkl);
    }

    private static string SimulateKeyInternal(KeyStroke stroke, nint hkl)
    {
        var keyState = new byte[256];
        if (stroke.Shift)
            keyState[VK_SHIFT] = 0x80;
        if (stroke.CapsLock)
            keyState[VK_CAPITAL] = 0x01;
        if (stroke.AltGr)
        {
            // Windows represents AltGr as Ctrl + Alt (plus RMENU)
            keyState[VK_CONTROL] = 0x80;
            keyState[VK_LCONTROL] = 0x80;
            keyState[VK_MENU] = 0x80;
            keyState[VK_RMENU] = 0x80;
        }

        var sb = new StringBuilder(4);
        // wFlags = 4 (Win10 1607+): do not alter OS dead-key state
        int rc = ToUnicodeEx(stroke.VirtualKey, stroke.ScanCode, keyState, sb, sb.Capacity, 4, hkl);
        if (rc > 0)
            return sb.ToString(0, rc);

        return string.Empty;
    }

    public bool IsPasswordFieldFocused()
    {
        nint fg = GetForegroundWindow();
        if (fg == nint.Zero) return false;

        uint threadId = GetWindowThreadProcessId(fg, out _);
        var gui = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
        if (!GetGUIThreadInfo(threadId, ref gui) || gui.hwndFocus == nint.Zero)
            return false;

        int style = GetWindowLong(gui.hwndFocus, GWL_STYLE);
        if ((style & ES_PASSWORD) != 0)
            return true;

        nint pwdChar = SendMessage(gui.hwndFocus, EM_GETPASSWORDCHAR, nint.Zero, nint.Zero);
        return pwdChar != nint.Zero;
    }

    public bool IsForegroundExcluded(IReadOnlyCollection<string> excludedProcesses)
    {
        if (excludedProcesses.Count == 0) return false;

        nint fg = GetForegroundWindow();
        if (fg == nint.Zero) return false;

        _ = GetWindowThreadProcessId(fg, out uint pid);
        if (pid == 0) return false;

        try
        {
            using var proc = Process.GetProcessById((int)pid);
            string name = proc.ProcessName;
            foreach (string ex in excludedProcesses)
            {
                if (string.Equals(name, ex, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        catch
        {
            // Protected/exited process
        }

        return false;
    }

    public void SwitchLayout(LanguageCode targetLanguage)
    {
        if (!_hklByLanguage.TryGetValue(targetLanguage, out nint targetHkl))
            return;

        nint fg = GetForegroundWindow();
        if (fg == nint.Zero) return;

        uint threadId = GetWindowThreadProcessId(fg, out _);
        var gui = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
        nint targetHwnd = fg;
        if (GetGUIThreadInfo(threadId, ref gui) && gui.hwndFocus != nint.Zero)
            targetHwnd = gui.hwndFocus;

        PostMessage(targetHwnd, WM_INPUTLANGCHANGEREQUEST, nint.Zero, targetHkl);
        if (targetHwnd != fg)
            PostMessage(fg, WM_INPUTLANGCHANGEREQUEST, nint.Zero, targetHkl);
    }

    public void ReplaceText(int backspaceCount, string replacementText, LanguageCode targetLanguage, uint? trailingVirtualKey = null)
    {
        _isReplacing = true;
        try
        {
            var inputs = new List<INPUT>(backspaceCount * 2 + replacementText.Length * 2 + 8);

            // Release physically held AltGr/Ctrl/Alt so synthetic Backspace/Unicode aren't treated as shortcuts
            bool releaseAltGr = _physicalAltGrDown || (GetAsyncKeyState(VK_RMENU) & 0x8000) != 0;
            if (releaseAltGr)
            {
                inputs.Add(MakeVkInput(VK_RMENU, keyUp: true, extended: true));
                inputs.Add(MakeVkInput(VK_LCONTROL, keyUp: true, extended: false));
                _physicalAltGrDown = false;
            }

            if ((GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0)
            {
                inputs.Add(MakeVkInput(VK_LSHIFT, keyUp: true, extended: false));
                inputs.Add(MakeVkInput(VK_RSHIFT, keyUp: true, extended: false));
            }

            for (int i = 0; i < backspaceCount; i++)
            {
                inputs.Add(MakeVkInput(VK_BACK, keyUp: false, extended: false));
                inputs.Add(MakeVkInput(VK_BACK, keyUp: true, extended: false));
            }

            foreach (char ch in replacementText)
            {
                inputs.Add(MakeUnicodeInput(ch, keyUp: false));
                inputs.Add(MakeUnicodeInput(ch, keyUp: true));
            }

            if (trailingVirtualKey is uint tvk)
            {
                inputs.Add(MakeVkInput((ushort)tvk, keyUp: false, extended: false));
                inputs.Add(MakeVkInput((ushort)tvk, keyUp: true, extended: false));
            }

            SwitchLayout(targetLanguage);

            if (inputs.Count > 0)
            {
                SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<INPUT>());
            }
        }
        finally
        {
            _isReplacing = false;
        }
    }

    private nint KeyboardHookCallback(int nCode, nint wParam, nint lParam)
    {
        if (nCode >= 0 && _engine is not null && !_isReplacing)
        {
            var kb = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);

            // Ignore synthetic events injected by SendInput
            if ((kb.flags & LLKHF_INJECTED) == 0)
            {
                int msg = (int)wParam;
                bool isKeyDown = msg is WM_KEYDOWN or WM_SYSKEYDOWN;
                bool isKeyUp = msg is WM_KEYUP or WM_SYSKEYUP;

                if (kb.vkCode == VK_RMENU)
                {
                    if (isKeyDown) _physicalAltGrDown = true;
                    else if (isKeyUp) _physicalAltGrDown = false;
                }

                if (isKeyDown)
                {
                    bool shift = (GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0;
                    bool caps = (GetKeyState(VK_CAPITAL) & 0x0001) != 0;
                    bool lCtrl = (GetAsyncKeyState(VK_LCONTROL) & 0x8000) != 0;
                    bool rCtrl = (GetAsyncKeyState(VK_RCONTROL) & 0x8000) != 0;
                    bool lAlt = (GetAsyncKeyState(VK_LMENU) & 0x8000) != 0;
                    bool rAlt = _physicalAltGrDown || (GetAsyncKeyState(VK_RMENU) & 0x8000) != 0;
                    bool win = (GetAsyncKeyState(VK_LWIN) & 0x8000) != 0 || (GetAsyncKeyState(VK_RWIN) & 0x8000) != 0;

                    // On Polish/Ukrainian/European layouts, Right Alt sets both LCtrl and RAlt in GetKeyState
                    bool altGr = rAlt;
                    bool realCtrl = lCtrl && !altGr || rCtrl;
                    bool realAlt = lAlt;

                    bool handled = _engine.ProcessKeyDown(
                        kb.vkCode,
                        kb.scanCode,
                        shift,
                        caps,
                        realCtrl,
                        realAlt,
                        win,
                        altGr);

                    if (handled)
                    {
                        NotifyIfLanguageChanged();
                        return 1;
                    }
                    NotifyIfLanguageChanged();
                }
            }
        }

        return CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
    }

    private nint MouseHookCallback(int nCode, nint wParam, nint lParam)
    {
        if (nCode >= 0 && _engine is not null)
        {
            int msg = (int)wParam;
            if (msg is WM_LBUTTONDOWN or WM_RBUTTONDOWN or WM_MBUTTONDOWN)
                _engine.OnFocusOrMouseChanged();
        }
        return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    private void WinEventCallback(
        nint hWinEventHook,
        uint eventType,
        nint hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime)
    {
        _engine?.OnFocusOrMouseChanged();
        TrackExternalProcess(hwnd);
        NotifyIfLanguageChanged();
    }

    private void TrackExternalProcess(nint hwnd)
    {
        if (hwnd == nint.Zero) return;
        try
        {
            GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0 || pid == (uint)Environment.ProcessId) return;

            using var proc = Process.GetProcessById((int)pid);
            if (!string.IsNullOrWhiteSpace(proc.ProcessName))
                _lastExternalProcessName = proc.ProcessName;
        }
        catch
        {
            // Ignore protected/exited processes
        }
    }

    private void NotifyIfLanguageChanged()
    {
        var lang = GetCurrentLanguage();
        if (lang == LanguageCode.Unknown)
            return;
        if (lang != _lastObservedLanguage)
        {
            _lastObservedLanguage = lang;
            LanguageChanged?.Invoke(lang);
        }
    }

    private static INPUT MakeVkInput(ushort vk, bool keyUp, bool extended)
    {
        uint flags = (keyUp ? KEYEVENTF_KEYUP : 0) | (extended ? KEYEVENTF_EXTENDEDKEY : 0);
        return new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion
            {
                ki = new KEYBDINPUT { wVk = vk, wScan = 0, dwFlags = flags }
            }
        };
    }

    private static INPUT MakeUnicodeInput(char ch, bool keyUp) => new()
    {
        type = INPUT_KEYBOARD,
        U = new InputUnion
        {
            ki = new KEYBDINPUT
            {
                wVk = 0,
                wScan = ch,
                dwFlags = KEYEVENTF_UNICODE | (keyUp ? KEYEVENTF_KEYUP : 0)
            }
        }
    };

    public void Dispose()
    {
        if (_keyboardHook != nint.Zero)
        {
            UnhookWindowsHookEx(_keyboardHook);
            _keyboardHook = nint.Zero;
        }
        if (_mouseHook != nint.Zero)
        {
            UnhookWindowsHookEx(_mouseHook);
            _mouseHook = nint.Zero;
        }
        if (_winEventHook != nint.Zero)
        {
            UnhookWinEvent(_winEventHook);
            _winEventHook = nint.Zero;
        }
    }
}
