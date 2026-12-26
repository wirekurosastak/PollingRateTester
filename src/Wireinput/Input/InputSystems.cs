using Wireinput.Input.Linux;
using Wireinput.Input.Windows;

namespace Wireinput.Input;

public static class InputSystems
{
    /// <summary>What this computer has: one system for mice and keyboards, and SDL for gamepads.</summary>
    public static IInputSystem[] All { get; } = [OperatingSystem.IsWindows() ? new WindowsInput() : new LinuxInput(), new Gamepads()];
}
