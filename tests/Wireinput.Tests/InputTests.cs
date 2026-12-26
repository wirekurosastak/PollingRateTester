using System.Net.Sockets;
using Wireinput.Input;
using Wireinput.Input.Linux;

namespace Wireinput.Tests;

public sealed class InputTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("wireinput-").FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    // ── Which files are one device ──

    private static DeviceNode Usb(int number, string name, string hardware, int part) =>
        new($"/dev/input/event{number}", name) { Hardware = hardware, Interface = part, Connection = Connection.Usb };

    [Fact]
    public void A_gaming_mouse_is_one_device()
    {
        // A Corsair M75, as Linux shows it
        InputDevice device = Assert.Single(LinuxDevices.Group(
        [
            Usb(3, "Corsair CORSAIR M75 Gaming Mouse Keyboard", "usb5/5-2", 3) with { IsKeyboard = true, PromisedHz = 1000 },
            Usb(2, "Corsair CORSAIR M75 Gaming Mouse", "usb5/5-2", 0) with { IsMouse = true, PromisedHz = 4000 },
        ]));
        Assert.Equal((DeviceKind.Mouse, "Corsair M75 Gaming Mouse", 4000), (device.Kind, device.Name, device.PromisedHz));
        Assert.Equal(["/dev/input/event2", "/dev/input/event3"], device.Paths);
    }

    [Fact]
    public void A_keyboard_that_plays_mouse_is_a_keyboard()
    {
        InputDevice device = Assert.Single(LinuxDevices.Group(
        [
            Usb(6, "Corsair CORSAIR K70", "usb1/1-11", 3) with { IsMouse = true },
            Usb(5, "Corsair CORSAIR K70", "usb1/1-11", 0) with { IsKeyboard = true },
        ]));
        Assert.Equal(DeviceKind.Keyboard, device.Kind);
    }

    [Fact]
    public void A_receiver_with_two_devices_shows_both()
    {
        List<InputDevice> devices = LinuxDevices.Group(
        [
            Usb(8, "Logitech MX Master 3", "usb1/1-2", 2) with { IsMouse = true },
            Usb(9, "Logitech K800", "usb1/1-2", 2) with { IsKeyboard = true },
        ]);
        Assert.Equal(["Logitech MX Master 3", "Logitech K800"], devices.Select(device => device.Name));
    }

    [Fact]
    public void Media_keys_alone_are_no_device() => Assert.Empty(LinuxDevices.Group([Usb(7, "USB DAC Volume Knob", "usb1/1-3", 3)]));

    [Theory]
    [InlineData("125us", 8000)]
    [InlineData("250us", 4000)]
    [InlineData("1ms", 1000)]
    [InlineData("8ms", 125)]
    [InlineData("", 0)]
    [InlineData("ms", 0)]
    [InlineData("0ms", 0)]
    [InlineData("-1ms", 0)]
    [InlineData("5", 0)]
    [InlineData("5s", 0)]
    [InlineData("99999999999ms", 0)]
    public void Intervals_become_rates(string text, int hertz) => Assert.Equal(hertz, LinuxDevices.RateFromInterval(text));

    [Fact]
    public void Devices_are_read_from_the_folders_of_the_kernel()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has no such folders, and names can't have colons there.");
        void Write(string file, string text)
        {
            string path = Path.Combine(_folder, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text + "\n");
        }
        void Event(int number, string place, string name, string bus, string keys, string relative)
        {
            string device = $"devices/{place}/input/input{number}";
            Write($"{device}/name", name);
            Write($"{device}/id/bustype", bus);
            Write($"{device}/id/vendor", "1b1c");
            Write($"{device}/id/product", "1b9c");
            Write($"{device}/capabilities/key", keys);
            Write($"{device}/capabilities/rel", relative);
            Write($"{device}/event{number}/dev", $"13:{64 + number}");
            Directory.CreateSymbolicLink($"{_folder}/devices/{place}/input/input{number}/event{number}/device", $"{_folder}/{device}");
            Directory.CreateDirectory($"{_folder}/class");
            Directory.CreateSymbolicLink($"{_folder}/class/event{number}", $"{_folder}/{device}/event{number}");
        }
        Write("devices/usb1/1-4/idVendor", "1b1c");
        Write("devices/usb1/1-4/1-4:1.0/bInterfaceNumber", "00");
        foreach (var (end, direction, type, interval) in (ReadOnlySpan<(string, string, string, string)>)[("ep_82", "in", "Interrupt", "250us"), ("ep_01", "out", "Interrupt", "125us"), ("ep_83", "in", "Bulk", "125us")])
        {
            Write($"devices/usb1/1-4/1-4:1.0/{end}/direction", direction);
            Write($"devices/usb1/1-4/1-4:1.0/{end}/type", type);
            Write($"devices/usb1/1-4/1-4:1.0/{end}/interval", interval);
        }
        const string mouseKeys = "1f0000 0 0 0 0", allKeys = "1000000000007 ff9f207ac14057ff febeffdfffefffff fffffffffffffffe", gamepadKeys = "7fdb000000000000 0 0 0 0";
        Event(4, "usb1/1-4/1-4:1.0/0003:1B1C:1B9C.0005", "Corsair CORSAIR M75", "0003", mouseKeys, "1943");
        Event(5, "virtual/misc/uhid/0005:046D:B023.0009", "MX Keys", "0005", allKeys, "0");
        Write("devices/virtual/misc/uhid/0005:046D:B023.0009/modalias", "hid:b0005");
        Event(6, "virtual", "Some Gamepad", "0003", gamepadKeys, "0");
        Event(7, "platform", "Power Button", "0019", "10000000000000 0", "0");

        List<InputDevice> devices = LinuxDevices.Find(Path.Combine(_folder, "class"));

        Assert.Equal([("Corsair M75", DeviceKind.Mouse, Connection.Usb, 4000), ("MX Keys", DeviceKind.Keyboard, Connection.Bluetooth, 0)],
            devices.Select(device => (device.Name, device.Kind, device.Connection, device.PromisedHz)));
        Assert.Equal(("1b1c:1b9c", "/dev/input/event4"), (devices[0].VendorProduct, devices[0].Paths.Single()));
    }

    // ── Handing files over ──

    [Fact]
    public void An_open_file_can_be_handed_over()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux needs this.");
        string address = Path.Combine(_folder, "socket"), text = Path.Combine(_folder, "text");
        File.WriteAllText(text, "hello");
        using var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        listener.Bind(new UnixDomainSocketEndPoint(address));
        listener.Listen();
        using var there = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        there.Connect(new UnixDomainSocketEndPoint(address));
        using Socket here = listener.Accept();

        using (FileStream original = File.OpenRead(text))
            Assert.True(Libc.SendFile((int)there.Handle, (int)original.SafeFileHandle.DangerousGetHandle()));
        there.Shutdown(SocketShutdown.Both);

        int file = Libc.ReceiveFile((int)here.Handle);
        Assert.True(file > 2);
        using (var copy = new FileStream(new Microsoft.Win32.SafeHandles.SafeFileHandle(file, true), FileAccess.Read))
            Assert.Equal("hello", new StreamReader(copy).ReadToEnd());
        Assert.Equal(-1, Libc.ReceiveFile((int)here.Handle));
    }

    [Theory]
    [InlineData()]
    [InlineData("/tmp/socket")]
    [InlineData("/tmp/socket", "../mem")]
    [InlineData("/tmp/socket", "event1/../../mem")]
    [InlineData("/tmp/socket", "event")]
    [InlineData("/tmp/socket", "event5\n")]
    [InlineData("/tmp/socket", "event5", "mouse0")]
    public void Root_opens_nothing_but_input_devices(params string[] arguments) => Assert.Equal(2, DeviceOpener.HandOver(arguments));

    [Fact]
    public void The_command_names_the_files()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "It asks Linux who the user is.");
        Assert.Matches(@"^sudo setfacl -m u:\d+:r /dev/input/event2 /dev/input/event3$", DeviceOpener.GrantCommand(["/dev/input/event2", "/dev/input/event3"]));
    }

    // ── What Windows says about keys ──

    [Theory]
    [InlineData(0x1E, 0, 0x41, 30)] // A
    [InlineData(0x1E, 1, 0x41, 30)] // A, let go
    [InlineData(0x56, 0, 0xE2, Keys.International)]
    [InlineData(0x58, 0, 0x7B, Keys.F12)]
    [InlineData(0x1C, 0, 0x0D, Keys.Enter)]
    [InlineData(0x1C, 2, 0x0D, Keys.KeypadEnter)]
    [InlineData(0x1D, 2, 0x11, Keys.RightCtrl)]
    [InlineData(0x48, 0, 0x26, 72)] // 8 on the keypad
    [InlineData(0x48, 2, 0x26, Keys.Up)]
    [InlineData(0x5B, 2, 0x5B, Keys.LeftMeta)]
    [InlineData(0x37, 2, 0x2C, Keys.PrintScreen)]
    [InlineData(0x1D, 4, 0x13, Keys.Pause)]
    [InlineData(0x45, 0, 0xFF, 0)] // the second half of Pause
    [InlineData(0x2A, 2, 0xFF, 0)] // the Shift that old keyboards press around Print
    [InlineData(0x45, 0, 0x90, Keys.NumLock)]
    [InlineData(0xFF, 0, 0x00, 0)] // too many keys at once
    public void Scan_codes_become_keys(int scanCode, int flags, int virtualKey, int key) => Assert.Equal(key, Keys.FromScanCode(scanCode, flags, virtualKey));

    [Fact]
    public void The_queue_hands_over_everything_once()
    {
        var queue = new InputQueue();
        var writer = new Thread(() =>
        {
            for (int i = 0; i < 100_000; i++) queue.Add(new InputEvent(i, InputEventKind.Move, i));
        });
        writer.Start();
        int next = 0;
        while (next < 100_000)
        {
            foreach (InputEvent item in queue.Take()) Assert.Equal(next++, item.First);
        }
        writer.Join();
        Assert.Empty(queue.Take());
    }

    [Fact]
    public void Looking_for_devices_works_anywhere() => Assert.All(InputSystems.All.SelectMany(system => system.FindDevices()), device => Assert.NotEmpty(device.Name));
}
