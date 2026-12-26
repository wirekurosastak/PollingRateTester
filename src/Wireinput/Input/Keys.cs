namespace Wireinput.Input;

/// <summary>
/// The numbers of keys and mouse buttons. They're those of the Linux kernel. The kernel took most of them from the first
/// IBM keyboards, and so did Windows with its scan codes, so for most keys all three are the same.
/// </summary>
public static class Keys
{
    public const int Escape = 1, Backspace = 14, Tab = 15, Enter = 28, LeftCtrl = 29, LeftShift = 42, Backslash = 43, RightShift = 54,
        KeypadMultiply = 55, LeftAlt = 56, Space = 57, CapsLock = 58, F1 = 59, F10 = 68, NumLock = 69, ScrollLock = 70, Keypad7 = 71,
        KeypadMinus = 74, KeypadPlus = 78, KeypadDot = 83, International = 86, F11 = 87, F12 = 88, KeypadEnter = 96, RightCtrl = 97,
        KeypadDivide = 98, PrintScreen = 99, RightAlt = 100, Home = 102, Up = 103, PageUp = 104, Left = 105, Right = 106, End = 107,
        Down = 108, PageDown = 109, Insert = 110, Delete = 111, Mute = 113, VolumeDown = 114, VolumeUp = 115, Pause = 119,
        LeftMeta = 125, RightMeta = 126, Menu = 127, NextTrack = 163, PlayPause = 164, PreviousTrack = 165, StopTrack = 166;

    /// <summary>The left one. Right, middle, back and forward follow.</summary>
    public const int FirstMouseButton = 0x110, LastMouseButton = 0x11f;

    /// <summary>The first of twelve keys that no keyboard has anymore. Macro buttons like to use them.</summary>
    public const int F13 = 183;

    // The keys that came after the first keyboards. Their scan codes begin with E0.
    private static readonly Dictionary<int, int> Extended = new()
    {
        [0x10] = PreviousTrack, [0x19] = NextTrack, [0x1C] = KeypadEnter, [0x1D] = RightCtrl, [0x20] = Mute, [0x22] = PlayPause,
        [0x24] = StopTrack, [0x2E] = VolumeDown, [0x30] = VolumeUp, [0x35] = KeypadDivide, [0x37] = PrintScreen, [0x38] = RightAlt,
        [0x46] = Pause, [0x47] = Home, [0x48] = Up, [0x49] = PageUp, [0x4B] = Left, [0x4D] = Right, [0x4F] = End, [0x50] = Down,
        [0x51] = PageDown, [0x52] = Insert, [0x53] = Delete, [0x5B] = LeftMeta, [0x5C] = RightMeta, [0x5D] = Menu,
    };

    /// <summary>Turns what Windows says about a key into its number here. 0 for what isn't a key.</summary>
    internal static int FromScanCode(int scanCode, int flags, int virtualKey)
    {
        const int e0 = 2, e1 = 4, pause = 0x1D, noKey = 0xFF;
        if ((flags & e1) != 0) return scanCode == pause ? Pause : 0;
        // Old keyboards press Shift by themselves around some keys. Windows marks these, so that nobody takes them seriously.
        if (virtualKey == noKey) return 0;
        if ((flags & e0) != 0) return Extended.GetValueOrDefault(scanCode);
        return scanCode is > 0 and <= F12 ? scanCode : 0;
    }
}
