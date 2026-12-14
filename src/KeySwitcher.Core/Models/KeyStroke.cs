namespace KeySwitcher.Core.Models;

/// <summary>
/// Represents a single physical key press captured by the keyboard hook,
/// preserving modifier states needed for accurate ToUnicodeEx simulation.
/// </summary>
public readonly record struct KeyStroke(
    uint VirtualKey,
    uint ScanCode,
    bool Shift,
    bool CapsLock,
    bool AltGr,
    string ProducedText);
