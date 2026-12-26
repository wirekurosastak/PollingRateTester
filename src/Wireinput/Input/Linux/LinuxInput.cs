namespace Wireinput.Input.Linux;

internal sealed class LinuxInput : IInputSystem
{
    private readonly FileSystemWatcher? _watcher;

    public LinuxInput()
    {
        if (!Directory.Exists("/dev/input")) return;
        _watcher = new FileSystemWatcher("/dev/input", "event*") { NotifyFilter = NotifyFilters.FileName };
        _watcher.Created += (_, _) => DevicesChanged?.Invoke();
        _watcher.Deleted += (_, _) => DevicesChanged?.Invoke();
        _watcher.EnableRaisingEvents = true;
    }

    public event Action? DevicesChanged;

    public IReadOnlyList<InputDevice> FindDevices() => LinuxDevices.Find();

    public async Task<IInputSource> OpenAsync(InputDevice device) => new EvdevSource(await DeviceOpener.OpenAsync(device.Paths));
}
