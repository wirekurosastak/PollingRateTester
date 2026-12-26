namespace Wireinput.Input;

public enum DeviceKind { Mouse, Keyboard, Gamepad }

public enum Connection
{
    Usb,
    Bluetooth,

    /// <summary>Made by a program, such as Steam or a remapper.</summary>
    Virtual,
    Other,
}

/// <summary>A device a person would call one: a mouse, a keyboard or a gamepad.</summary>
public sealed record InputDevice(string Id, string Name, DeviceKind Kind)
{
    public Connection Connection { get; init; } = Connection.Other;

    /// <summary>Such as "1b1c:1b9c".</summary>
    public string VendorProduct { get; init; } = "";

    /// <summary>The rate its USB connection allows, or 0 when that isn't known.</summary>
    public int PromisedHz { get; init; }

    /// <summary>What the system calls it. A mouse can send some of its buttons as if it were a keyboard.</summary>
    public string[] Paths { get; init; } = [];

    // The same device is found again and again. It's the same when its id is.
    public bool Equals(InputDevice? other) => other?.Id == Id;
    public override int GetHashCode() => Id.GetHashCode();
}
