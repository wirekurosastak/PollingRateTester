using System.Diagnostics;

namespace Wireinput.Input;

public enum InputEventKind : byte
{
    /// <summary>First: how far across. Second: how far down.</summary>
    Move,

    /// <summary>First: the steps of the wheel, positive is up.</summary>
    Wheel,

    /// <summary>First: the steps of the wheel to the side, positive is right.</summary>
    WheelSideways,

    /// <summary>First: the button or key. Second: 1 when it's pressed, 0 when it's let go.</summary>
    Button,

    /// <summary>First: a <see cref="GamepadAxis"/>. Second: its place from -32768 to 32767.</summary>
    Axis,

    /// <summary>The system had to drop reports, so the time between the last and the next one means nothing.</summary>
    Lost,
}

/// <summary>One thing a device reported, with the time in microseconds on the system's steady clock.</summary>
public readonly record struct InputEvent(long Time, InputEventKind Kind, int First = 0, int Second = 0)
{
    /// <summary>The clock of all events. On Linux the kernel stamps them with this same one.</summary>
    public static long Now => FromTicks(Stopwatch.GetTimestamp());

    internal static long FromTicks(long ticks) => ticks / (Stopwatch.Frequency / 1_000_000);
}

/// <summary>
/// Hands events from the thread that reads to the one that shows them.
///
/// The kernel keeps only 5 ms of an 8000 Hz mouse, so the reading thread must never wait for calculations. It only puts
/// events into a list, and the other side takes the whole list at once.
/// </summary>
public sealed class InputQueue
{
    private readonly Lock _lock = new();
    private List<InputEvent> _incoming = new(2048), _taken = new(2048);

    public void Add(in InputEvent item)
    {
        lock (_lock)
            _incoming.Add(item);
    }

    /// <summary>Everything since the last call. It's only valid until the next one.</summary>
    public IReadOnlyList<InputEvent> Take()
    {
        _taken.Clear();
        lock (_lock)
            (_incoming, _taken) = (_taken, _incoming);
        return _taken;
    }
}
