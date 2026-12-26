namespace Wireinput.Input.Windows;

/// <summary>
/// On Windows nobody has to choose a device: every report says where it comes from, so the mouse that moves is the one.
/// </summary>
internal sealed class WindowsInput : IInputSystem
{
    // Nothing to tell: a mouse that's plugged in later is found when it moves.
    public event Action? DevicesChanged
    {
        add { }
        remove { }
    }

    public IReadOnlyList<InputDevice> FindDevices() =>
    [
        .. new InputDevice[]
        {
            new("any mouse", Texts.AnyMouse, DeviceKind.Mouse),
            new("any keyboard", Texts.AnyKeyboard, DeviceKind.Keyboard),
        }.Where(device => RawInputDevices.Exists(device.Kind)),
    ];

    public Task<IInputSource> OpenAsync(InputDevice device) => Task.FromResult<IInputSource>(new RawInputSource(device.Kind));
}
