using System.Collections.Concurrent;
using SDL;
using static SDL.SDL3;

namespace Wireinput.Input;

/// <summary>In the order of SDL. The sticks go from -32768 to 32767, the triggers from 0.</summary>
public enum GamepadAxis { LeftX, LeftY, RightX, RightY, LeftTrigger, RightTrigger }

/// <summary>
/// Gamepads on every system. SDL knows hundreds of them and which button is where, and most games use it too.
///
/// SDL wants to be used from a single thread, so it has its own here.
/// </summary>
internal sealed unsafe class Gamepads : IInputSystem
{
    private readonly ConcurrentQueue<Action> _work = new();
    private readonly Dictionary<SDL_JoystickID, Source> _open = [];
    private volatile IReadOnlyList<InputDevice> _devices = [];

    // From SDL's clock to ours, in microseconds
    private long _clockOffset;

    public Gamepads()
    {
        var ready = new ManualResetEventSlim();
        new Thread(() => Run(ready)) { IsBackground = true, Name = "gamepads", Priority = ThreadPriority.AboveNormal }.Start();
        ready.Wait(TimeSpan.FromSeconds(5));
    }

    public event Action? DevicesChanged;

    public IReadOnlyList<InputDevice> FindDevices() => _devices;

    public Task<IInputSource> OpenAsync(InputDevice device)
    {
        var opened = new TaskCompletionSource<IInputSource>(TaskCreationOptions.RunContinuationsAsynchronously);
        _work.Enqueue(() =>
        {
            var id = (SDL_JoystickID)uint.Parse(device.Paths[0]);
            SDL_Gamepad* gamepad = SDL_OpenGamepad(id);
            if (gamepad == null)
            {
                opened.SetException(new AccessException(AccessProblem.Failed, SDL_GetError() ?? ""));
                return;
            }
            var source = new Source(this, id);
            _open[id] = source;
            // A stick that never moved doesn't report. Its place is known all the same.
            foreach (GamepadAxis axis in Enum.GetValues<GamepadAxis>())
            {
                if (SDL_GamepadHasAxis(gamepad, (SDL_GamepadAxis)axis))
                    source.Queue.Add(new InputEvent(InputEvent.Now, InputEventKind.Axis, (int)axis, SDL_GetGamepadAxis(gamepad, (SDL_GamepadAxis)axis)));
            }
            opened.SetResult(source);
        });
        return opened.Task;
    }

    private sealed class Source(Gamepads owner, SDL_JoystickID id) : IInputSource
    {
        public InputQueue Queue { get; } = new();
        public bool IsGone { get; set; }

        public void Dispose() => owner._work.Enqueue(() =>
        {
            if (!owner._open.Remove(id)) return;
            SDL_Gamepad* gamepad = SDL_GetGamepadFromID(id);
            if (gamepad != null) SDL_CloseGamepad(gamepad);
        });
    }

    private void Run(ManualResetEventSlim ready)
    {
        // Without a window of its own, SDL would think it's in the background and stay silent.
        SDL_SetHint(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS, "1"u8);
        SDL_SetHint("SDL_JOYSTICK_THREAD"u8, "1"u8);
        // On Linux the kernel's own drivers stamp every report with its time. SDL's drivers don't.
        if (OperatingSystem.IsLinux()) SDL_SetHint(SDL_HINT_JOYSTICK_HIDAPI, "0"u8);
        bool works = SDL_Init(SDL_InitFlags.SDL_INIT_GAMEPAD);
        _clockOffset = InputEvent.Now - (long)(SDL_GetTicksNS() / 1000);
        if (works) FindAll();
        ready.Set();
        if (!works)
        {
            Console.Error.WriteLine($"Gamepads don't work: {SDL_GetError()}");
            return;
        }

        SDL_Event item;
        while (true)
        {
            while (_work.TryDequeue(out Action? work)) work();
            while (SDL_PollEvent(&item)) Handle(item);
            // Windows only tells the state of a gamepad when it's asked, so it has to be asked much more often than the
            // gamepad reports. When nothing is tested, ten times a second is enough to notice a new one.
            if (_open.Count == 0) SDL_Delay(100);
            else SDL_DelayPrecise(OperatingSystem.IsWindows() ? 200_000u : 1_000_000u);
        }
    }

    private void Handle(in SDL_Event item)
    {
        switch (item.Type)
        {
            case SDL_EventType.SDL_EVENT_GAMEPAD_AXIS_MOTION when _open.TryGetValue(item.gaxis.which, out Source? source):
                source.Queue.Add(new InputEvent(TimeOf(item.gaxis.timestamp), InputEventKind.Axis, item.gaxis.axis, item.gaxis.value));
                break;
            case SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN or SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_UP when _open.TryGetValue(item.gbutton.which, out Source? source):
                source.Queue.Add(new InputEvent(TimeOf(item.gbutton.timestamp), InputEventKind.Button, item.gbutton.button, item.gbutton.down ? 1 : 0));
                break;
            case SDL_EventType.SDL_EVENT_GAMEPAD_REMOVED:
                if (_open.Remove(item.gdevice.which, out Source? gone)) gone.IsGone = true;
                FindAll();
                break;
            case SDL_EventType.SDL_EVENT_GAMEPAD_ADDED:
                FindAll();
                break;
        }
    }

    private long TimeOf(ulong nanoseconds) => (long)(nanoseconds / 1000) + _clockOffset;

    private void FindAll()
    {
        var found = new List<InputDevice>();
        int count;
        SDL_JoystickID* ids = SDL_GetGamepads(&count);
        for (int i = 0; i < count && ids != null; i++)
        {
            SDL_JoystickID id = ids[i];
            string name = SDL_GetGamepadNameForID(id) ?? "Gamepad";
            string vendorProduct = $"{SDL_GetGamepadVendorForID(id):x4}:{SDL_GetGamepadProductForID(id):x4}";
            found.Add(new InputDevice($"gamepad {(uint)id}", name, DeviceKind.Gamepad) { VendorProduct = vendorProduct, Paths = [((uint)id).ToString()] });
        }
        SDL_free(ids);
        _devices = found;
        DevicesChanged?.Invoke();
    }
}
