using System.Runtime.InteropServices;
using static Wireinput.Input.Windows.Win32;

namespace Wireinput.Input.Windows;

/// <summary>What Windows knows about mice and keyboards.</summary>
internal static unsafe class RawInputDevices
{
    public static bool Exists(DeviceKind kind)
    {
        uint type = kind == DeviceKind.Mouse ? RIM_TYPEMOUSE : RIM_TYPEKEYBOARD;
        uint count = 0, size = (uint)sizeof(RAWINPUTDEVICELIST);
        GetRawInputDeviceList(null, &count, size);
        var list = new RAWINPUTDEVICELIST[count + 8];
        fixed (RAWINPUTDEVICELIST* first = list)
        {
            count = (uint)list.Length;
            uint found = GetRawInputDeviceList(first, &count, size);
            return found != uint.MaxValue && list.AsSpan(0, (int)found).ToArray().Any(device => device.dwType == type);
        }
    }

    /// <summary>The name the device gives itself, or null when it has none.</summary>
    public static string? NameOf(nint device)
    {
        const int room = 512;
        char* text = stackalloc char[room];
        uint length = room;
        if (GetRawInputDeviceInfo(device, RIDI_DEVICENAME, text, &length) is 0 or uint.MaxValue) return null;
        string path = new(text);

        // Nobody may read a mouse this way. But asking for its name needs no rights at all.
        nint file = CreateFile(path, 0, 3, 0, 3, 0, 0);
        if (file is 0 or -1) return null;
        try
        {
            return HidD_GetProductString(file, text, 254) ? new string(text).Trim() is { Length: > 0 } name ? name : null : null;
        }
        finally
        {
            CloseHandle(file);
        }
    }
}
