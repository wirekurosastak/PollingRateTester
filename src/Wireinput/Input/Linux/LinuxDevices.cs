using System.Globalization;

namespace Wireinput.Input.Linux;

/// <summary>One /dev/input/event* file, as the kernel describes it in /sys.</summary>
internal sealed record DeviceNode(string Path, string Name)
{
    public bool IsMouse { get; init; }
    public bool IsKeyboard { get; init; }
    public Connection Connection { get; init; } = Connection.Other;
    public string VendorProduct { get; init; } = "";

    /// <summary>The hardware it belongs to. All nodes of one USB or Bluetooth device have the same.</summary>
    public string Hardware { get; init; } = "";

    /// <summary>The number of the USB interface. The first one is what the device mainly is.</summary>
    public int Interface { get; init; }

    public int PromisedHz { get; init; }
}

/// <summary>Finds mice and keyboards. Gamepads are found by <see cref="Gamepads"/>.</summary>
internal static class LinuxDevices
{
    private const int LeftButton = 0x110, FirstJoystickButton = 0x120, LastJoystickButton = 0x13f;

    public static List<InputDevice> Find(string system = "/sys/class/input")
    {
        var nodes = new List<DeviceNode>();
        if (!Directory.Exists(system)) return [];
        foreach (string folder in Directory.GetDirectories(system, "event*"))
        {
            // A device can disappear while it's looked at.
            try
            {
                if (ReadNode(folder) is { } node) nodes.Add(node);
            }
            catch (IOException)
            {
            }
        }
        return Group(nodes);
    }

    /// <summary>
    /// Puts the nodes of each device together.
    ///
    /// Gaming hardware shows up several times: a mouse also as a keyboard, for its macro buttons, and a keyboard also as a
    /// mouse. Receivers are the opposite, one USB device for a real mouse and a real keyboard. The names tell them apart.
    /// </summary>
    public static List<InputDevice> Group(IEnumerable<DeviceNode> nodes)
    {
        var devices = new List<InputDevice>();
        foreach (var parts in nodes.GroupBy(node => node.Hardware))
        {
            int start = devices.Count;
            foreach (DeviceNode part in parts.OrderBy(node => node.Interface).ThenBy(node => node.Path, StringComparer.Ordinal))
            {
                // "X Keyboard" and "X Consumer Control" are parts of X. Another name is another device on the same receiver.
                int owner = devices.FindIndex(start, device => part.Name.StartsWith(device.Name) || device.Name.StartsWith(part.Name));
                DeviceKind kind = part.IsMouse ? DeviceKind.Mouse : DeviceKind.Keyboard;
                bool isWhole = part.IsMouse || part.IsKeyboard;
                if (owner >= 0)
                {
                    InputDevice device = devices[owner];
                    devices[owner] = device with
                    {
                        Paths = [.. device.Paths, part.Path],
                        PromisedHz = isWhole && kind == device.Kind ? Math.Max(device.PromisedHz, part.PromisedHz) : device.PromisedHz,
                    };
                }
                else if (isWhole)
                {
                    devices.Add(new InputDevice($"{part.Hardware}#{part.Name}", part.Name, kind)
                    {
                        Connection = part.Connection,
                        VendorProduct = part.VendorProduct,
                        PromisedHz = part.PromisedHz,
                        Paths = [part.Path],
                    });
                }
            }
        }
        return [.. devices.Select(device => device with { Name = TidyName(device.Name) }).OrderBy(d => d.Kind).ThenBy(d => d.Name, StringComparer.CurrentCulture)];
    }

    /// <summary>Turns what the kernel writes, "1ms" or "125us", into polls per second. 0 for anything else.</summary>
    public static int RateFromInterval(string text)
    {
        int digits = text.TakeWhile(char.IsAsciiDigit).Count();
        if (!int.TryParse(text.AsSpan(0, digits), out int number) || number <= 0) return 0;
        return text[digits..] switch { "us" => 1_000_000 / number, "ms" => 1000 / number, _ => 0 };
    }

    private static DeviceNode? ReadNode(string folder)
    {
        string device = Path.Combine(folder, "device");
        var keys = new Bits(Read(device, "capabilities/key"));
        var relative = new Bits(Read(device, "capabilities/rel"));
        bool isMouse = relative[0] && relative[1] && keys[LeftButton];
        // The same rule as udev has: a whole keyboard has everything from Esc to D.
        bool isKeyboard = Enumerable.Range(1, 31).All(key => keys[key]);
        bool isGamepad = Enumerable.Range(FirstJoystickButton, LastJoystickButton - FirstJoystickButton + 1).Any(key => keys[key]);

        // Follows the link: /sys/devices/pci0000:00/…/1-4/1-4:1.0/0003:1B1C:1B9C.0005/input/input7/event3
        string place = new DirectoryInfo(folder).ResolveLinkTarget(true)?.FullName ?? folder;
        string? usbInterface = Parent(place, "bInterfaceNumber"), usbDevice = Parent(place, "idVendor");
        bool hasKeys = Enumerable.Range(1, 255).Any(key => keys[key]);
        // Media keys of a keyboard and extra buttons of a mouse are only interesting as parts of a real device.
        if (isGamepad || !isMouse && !isKeyboard && !(hasKeys && usbDevice != null)) return null;

        string bus = Read(device, "id/bustype");
        return new DeviceNode("/dev/input/" + Path.GetFileName(folder), Read(device, "name"))
        {
            IsMouse = isMouse,
            IsKeyboard = isKeyboard,
            Connection = usbDevice != null ? Connection.Usb
                : bus == "0005" ? Connection.Bluetooth
                : place.Contains("/devices/virtual/") ? Connection.Virtual : Connection.Other,
            VendorProduct = $"{Read(device, "id/vendor")}:{Read(device, "id/product")}",
            Hardware = usbDevice ?? Parent(place, "modalias", "/input") ?? place,
            Interface = usbInterface == null ? 0 : int.Parse(Read(usbInterface, "bInterfaceNumber"), NumberStyles.HexNumber),
            PromisedHz = usbInterface == null ? 0 : PromisedRate(usbInterface),
        };
    }

    /// <summary>The rate a USB device asked to be polled at, from its descriptors.</summary>
    private static int PromisedRate(string usbInterface) =>
        Directory.GetDirectories(usbInterface, "ep_*")
            .Where(end => Read(end, "direction") == "in" && Read(end, "type") == "Interrupt")
            .Select(end => RateFromInterval(Read(end, "interval")))
            .DefaultIfEmpty(0).Max();

    /// <summary>The closest folder above that has this file, but isn't below <paramref name="without"/>.</summary>
    private static string? Parent(string place, string file, string? without = null)
    {
        for (string? folder = place; folder is { Length: > 4 }; folder = Path.GetDirectoryName(folder))
        {
            if (File.Exists(Path.Combine(folder, file)) && (without == null || !folder.Contains(without)))
                return folder;
        }
        return null;
    }

    private static string Read(string folder, string file)
    {
        string path = Path.Combine(folder, file);
        return File.Exists(path) ? File.ReadAllText(path).Trim() : "";
    }

    /// <summary>"Corsair CORSAIR M75 Gaming Mouse": the maker wrote its name into both USB strings, and the kernel joined them.</summary>
    private static string TidyName(string name)
    {
        string[] words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        bool isDoubled = words.Length > 2 && words[0].Equals(words[1], StringComparison.OrdinalIgnoreCase);
        return string.Join(' ', isDoubled ? [words[0], .. words[2..]] : words);
    }

    /// <summary>What the kernel writes as "1f0000 0 0 7ffffffffffffffe": 64 bits each, and the lowest ones last.</summary>
    private readonly struct Bits(string text)
    {
        private readonly ulong[] _words = [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Reverse().Select(word => ulong.Parse(word, NumberStyles.HexNumber))];

        public bool this[int bit] => bit / 64 < _words.Length && (_words[bit / 64] >> bit % 64 & 1) != 0;
    }
}
