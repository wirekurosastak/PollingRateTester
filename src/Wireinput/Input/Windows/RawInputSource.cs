using System.Runtime;
using System.Runtime.InteropServices;
using static Wireinput.Input.Windows.Win32;

namespace Wireinput.Input.Windows;

/// <summary>
/// Reads mice or keyboards with Raw Input, the way games do.
///
/// It has a thread and an invisible window of its own. In the window that draws, a report would have to wait until the
/// drawing is done, and the measurement would show that instead of the mouse.
///
/// Windows sends reports only while Wireinput is the window in front. In the background it would hold them back and hand
/// them over in bundles, so nothing could be measured there anyway.
/// </summary>
internal sealed unsafe class RawInputSource : IInputSource
{
    private const ushort Absolute = 0x0001;
    private const ushort ButtonWheel = 0x0400, ButtonSideways = 0x0800;
    private const int WheelStep = 120;

    /// <summary>
    /// When .NET tidies up its memory, every thread has to wait for some milliseconds, also this one, and the next report would
    /// seem to be late. So it's done before the test, and then not again until so much memory is used. That's enough for about
    /// a minute. On Linux it doesn't matter, because there the kernel takes the times.
    /// </summary>
    private const long RoomWithoutTidying = 128 << 20;

    private readonly DeviceKind _kind;
    private readonly Thread _thread;
    private readonly TaskCompletionSource<uint> _started = new();

    // With several mice, the first one that moves is the one that's tested.
    private nint _mouse;
    private int _wheel, _sideways, _lastX, _lastY;

    public RawInputSource(DeviceKind kind)
    {
        _kind = kind;
        if (GCSettings.LatencyMode != GCLatencyMode.NoGCRegion) GC.TryStartNoGCRegion(RoomWithoutTidying);
        _thread = new Thread(Read) { IsBackground = true, Name = "raw input", Priority = ThreadPriority.Highest };
        _thread.Start();
        _started.Task.GetAwaiter().GetResult();
    }

    public InputQueue Queue { get; } = new();
    public bool IsGone => false;

    public string? DeviceName { get; private set; }

    public void Dispose()
    {
        PostThreadMessage(_started.Task.Result, WM_QUIT, 0, 0);
        _thread.Join();
        try
        {
            if (GCSettings.LatencyMode == GCLatencyMode.NoGCRegion) GC.EndNoGCRegion();
        }
        catch (InvalidOperationException)
        {
            // The room was used up, so it has already ended by itself.
        }
    }

    private void Read()
    {
        nint window = CreateWindowEx(0, "Message", null, 0, 0, 0, 0, 0, HWND_MESSAGE, 0, 0, 0);
        // 1 is "generic desktop": 2 are mice there, and 6 are keyboards.
        var device = new RAWINPUTDEVICE { usUsagePage = 1, usUsage = (ushort)(_kind == DeviceKind.Mouse ? 2 : 6), hwndTarget = window };
        if (window == 0 || !RegisterRawInputDevices(&device, 1, (uint)sizeof(RAWINPUTDEVICE)))
        {
            _started.SetException(new AccessException(AccessProblem.Failed, $"Raw Input: error {Marshal.GetLastPInvokeError()}"));
            return;
        }
        _started.SetResult(GetCurrentThreadId());

        MSG message;
        while (GetMessage(&message, 0, 0, 0) > 0)
        {
            if (message.message == WM_INPUT) Handle(message.lParam, InputEvent.Now);
            // Windows cleans up after itself in here.
            DispatchMessage(&message);
        }

        device = device with { dwFlags = RIDEV_REMOVE, hwndTarget = 0 };
        RegisterRawInputDevices(&device, 1, (uint)sizeof(RAWINPUTDEVICE));
        DestroyWindow(window);
    }

    private void Handle(nint input, long time)
    {
        byte* data = stackalloc byte[128];
        uint size = 128;
        if (GetRawInputData(input, RID_INPUT, data, &size, (uint)sizeof(RAWINPUTHEADER)) is 0 or uint.MaxValue) return;
        var header = (RAWINPUTHEADER*)data;
        if (header->dwType == RIM_TYPEMOUSE) HandleMouse(*(RAWMOUSE*)(header + 1), header->hDevice, time);
        else if (header->dwType == RIM_TYPEKEYBOARD) HandleKey(*(RAWKEYBOARD*)(header + 1), time);
    }

    private void HandleMouse(in RAWMOUSE mouse, nint device, long time)
    {
        int x = mouse.lLastX, y = mouse.lLastY;
        if ((mouse.usFlags & Absolute) != 0)
        {
            // Remote desktops and virtual machines tell the place instead of the way.
            (x, _lastX) = (x - _lastX, x);
            (y, _lastY) = (y - _lastY, y);
        }
        if (_mouse == 0)
        {
            _mouse = device;
            DeviceName = RawInputDevices.NameOf(device);
        }
        else if (device != _mouse)
        {
            return;
        }

        if (x != 0 || y != 0) Queue.Add(new InputEvent(time, InputEventKind.Move, x, y));
        // Two bits for each of the five buttons: pressed, and let go
        for (int button = 0; button < 5; button++)
        {
            if ((mouse.usButtonFlags >> button * 2 & 1) != 0) Queue.Add(new InputEvent(time, InputEventKind.Button, Keys.FirstMouseButton + button, 1));
            if ((mouse.usButtonFlags >> button * 2 & 2) != 0) Queue.Add(new InputEvent(time, InputEventKind.Button, Keys.FirstMouseButton + button, 0));
        }
        if ((mouse.usButtonFlags & ButtonWheel) != 0) Turn(InputEventKind.Wheel, ref _wheel, mouse.usButtonData, time);
        if ((mouse.usButtonFlags & ButtonSideways) != 0) Turn(InputEventKind.WheelSideways, ref _sideways, mouse.usButtonData, time);
    }

    /// <summary>Smooth wheels turn by parts of a step. What's left of a step waits for the rest.</summary>
    private void Turn(InputEventKind kind, ref int rest, int way, long time)
    {
        rest += way;
        int steps = rest / WheelStep;
        rest -= steps * WheelStep;
        if (steps != 0) Queue.Add(new InputEvent(time, kind, steps));
    }

    private void HandleKey(in RAWKEYBOARD key, long time)
    {
        int code = Keys.FromScanCode(key.MakeCode, key.Flags, key.VKey);
        if (code != 0) Queue.Add(new InputEvent(time, InputEventKind.Button, code, (key.Flags & 1) == 0 ? 1 : 0));
    }
}
