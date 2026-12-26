namespace Wireinput.Input;

/// <summary>An open device.</summary>
public interface IInputSource : IDisposable
{
    InputQueue Queue { get; }

    /// <summary>The device was unplugged.</summary>
    bool IsGone { get; }

    /// <summary>Its name, where that's only known once it reports.</summary>
    string? DeviceName => null;

    /// <summary>
    /// Keeps the reports from everyone else, so that testing the Windows key doesn't open a menu. Returns false where that
    /// isn't possible. It ends by itself with the program, however that ends.
    /// </summary>
    bool SetExclusive(bool exclusive) => false;
}

/// <summary>Finds and opens the devices of one operating system.</summary>
public interface IInputSystem
{
    IReadOnlyList<InputDevice> FindDevices();

    /// <summary>Something was plugged in or out. It's called on any thread.</summary>
    event Action? DevicesChanged;

    /// <summary>Opens a device. On Linux the user may be asked for a password first.</summary>
    /// <exception cref="AccessException">It can't be opened.</exception>
    Task<IInputSource> OpenAsync(InputDevice device);
}

public enum AccessProblem
{
    /// <summary>The user closed the password question.</summary>
    Cancelled,

    /// <summary>There's nobody who could ask for a password. The user can run a command instead.</summary>
    NeedsCommand,

    /// <summary>The device isn't there anymore, or something unexpected happened.</summary>
    Failed,
}

public sealed class AccessException(AccessProblem problem, string details = "") : Exception(details)
{
    public AccessProblem Problem => problem;
}
