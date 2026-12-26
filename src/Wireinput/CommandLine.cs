using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Wireinput.Input;
using Wireinput.Input.Linux;
using Wireinput.Measuring;

namespace Wireinput;

/// <summary>The same tests without a window: for scripts, and for the lab that checks the measurements.</summary>
internal static class CommandLine
{
    private const string Help = """
        wireinput                                     opens the window
        wireinput --software                          the same, without using the graphics card
        wireinput list                                shows the mice, keyboards and gamepads
        wireinput measure <name> [--seconds <n>]      measures the device whose name contains this

        Both can write JSON: --json
        """;

    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };

    public static int Run(string[] args)
    {
        bool isJson = args.Contains("--json");
        switch (args)
        {
            case ["--version", ..]:
                Console.WriteLine($"wireinput {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)}");
                return 0;
            case ["list", ..]:
                List(isJson);
                return 0;
            case ["measure", var name, ..] when !name.StartsWith('-'):
                int at = Array.IndexOf(args, "--seconds");
                double seconds = at > 0 && at + 1 < args.Length && double.TryParse(args[at + 1], out double number) ? number : 10;
                return Measure(name, seconds, isJson);
            default:
                Console.WriteLine(Help);
                return args[0] == "--help" ? 0 : 2;
        }
    }

    private static IEnumerable<(IInputSystem System, InputDevice Device)> Devices => InputSystems.All.SelectMany(system => system.FindDevices().Select(device => (system, device)));

    private static JsonObject Describe(InputDevice device) => new()
    {
        ["name"] = device.Name,
        ["kind"] = device.Kind.ToString().ToLowerInvariant(),
        ["connection"] = device.Connection.ToString().ToLowerInvariant(),
        ["id"] = device.VendorProduct,
        ["promisedHz"] = device.PromisedHz,
        ["paths"] = new JsonArray([.. device.Paths.Select(path => (JsonNode)path)]),
    };

    private static void List(bool isJson)
    {
        if (isJson)
        {
            Console.WriteLine(new JsonArray([.. Devices.Select(item => Describe(item.Device))]).ToJsonString(Pretty));
            return;
        }
        foreach (var (_, device) in Devices)
            Console.WriteLine($"{device.Name} ({device.Kind.ToString().ToLowerInvariant()}{(device.PromisedHz > 0 ? $", up to {device.PromisedHz} Hz" : "")})");
    }

    private static int Measure(string name, double seconds, bool isJson)
    {
        var (system, device) = Devices.FirstOrDefault(item => item.Device.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
        if (device == null)
        {
            Console.Error.WriteLine($"There's no device called \"{name}\". \"wireinput list\" shows all of them.");
            return 1;
        }

        IInputSource source;
        try
        {
            source = system.OpenAsync(device).GetAwaiter().GetResult();
        }
        catch (AccessException error)
        {
            Console.Error.WriteLine(error.Problem == AccessProblem.NeedsCommand
                ? $"Linux keeps this device closed. This opens it for you until it's unplugged:\n  {DeviceOpener.GrantCommand(device.Paths)}"
                : $"The device can't be opened: {error.Problem}. {error.Message}");
            return 1;
        }

        RateMeter rate = new();
        ClickAnalyzer clicks = new();
        WheelAnalyzer wheel = new();
        StickAnalyzer[] sticks = [new(), new()];
        double[] axes = new double[6];
        int reports = 0, lost = 0;
        long end = InputEvent.Now + (long)(seconds * 1e6);
        while (InputEvent.Now < end && !source.IsGone)
        {
            Thread.Sleep(20);
            foreach (InputEvent item in source.Queue.Take())
            {
                switch (item.Kind)
                {
                    case InputEventKind.Move:
                        reports++;
                        rate.Add(item.Time, Math.Abs(item.First) + Math.Abs(item.Second));
                        break;
                    case InputEventKind.Wheel:
                        wheel.Add(item.Time, item.First);
                        break;
                    case InputEventKind.WheelSideways:
                        wheel.AddSideways(item.First);
                        break;
                    case InputEventKind.Button:
                        clicks.Add(item.Time, item.First, item.Second == 1);
                        break;
                    case InputEventKind.Axis when item.First < axes.Length:
                        axes[item.First] = item.Second < 0 ? item.Second / 32768.0 : item.Second / 32767.0;
                        if (item.First < 4) sticks[item.First / 2].Add(item.Time, new StickPoint(axes[item.First & 2], axes[item.First | 1]));
                        rate.Add(item.Time, RateMeter.Enough);
                        break;
                    case InputEventKind.Lost:
                        lost++;
                        rate.Interrupt();
                        clicks.Interrupt();
                        break;
                }
            }
            foreach (StickAnalyzer stick in sticks) stick.Tick(InputEvent.Now);
        }
        source.Dispose();

        RateResult result = rate.Result(InputEvent.Now);
        if (!isJson)
        {
            Console.WriteLine(result.IsReliable
                ? $"{result.NominalHz} Hz ({result.AverageHz:0.0} on average), {result.OnTime * 100:0.0} % on time, ±{result.JitterUs:0} µs, longest gap {result.LongestGapMs:0.0} ms"
                : "Not enough movement to tell the rate.");
            foreach (ClickResult button in clicks.Results) Console.WriteLine($"{button.Code}: {button.Presses} presses, {button.Bounces} bounced");
            if (wheel.Up + wheel.Down > 0) Console.WriteLine($"wheel: {wheel.Up} up, {wheel.Down} down, {wheel.WrongWay} the wrong way");
            if (wheel.Left + wheel.Right > 0) Console.WriteLine($"wheel sideways: {wheel.Left} left, {wheel.Right} right");
            return 0;
        }

        static JsonObject Describe(StickAnalyzer stick) => new()
        {
            ["drift"] = Math.Round(stick.Drift, 4), ["rests"] = stick.RestingPlaces.Count, ["deadZone"] = stick.DeadZone,
            ["circularityError"] = Math.Round(stick.CircularityError, 4), ["shortestReach"] = Math.Round(stick.ShortestReach, 4), ["coverage"] = stick.Coverage,
        };
        Console.WriteLine(new JsonObject
        {
            ["device"] = CommandLine.Describe(device),
            ["reports"] = reports,
            ["lost"] = lost,
            ["rate"] = new JsonObject
            {
                ["nominalHz"] = result.NominalHz, ["averageHz"] = Math.Round(result.AverageHz, 1), ["onTime"] = Math.Round(result.OnTime, 4),
                ["jitterUs"] = Math.Round(result.JitterUs, 1), ["longestGapMs"] = result.LongestGapMs, ["intervals"] = result.Intervals,
            },
            ["buttons"] = new JsonArray([.. clicks.Results.Select(button => (JsonNode)new JsonObject
            {
                ["code"] = button.Code, ["presses"] = button.Presses, ["bounces"] = button.Bounces, ["shortestGapMs"] = button.ShortestGapMs,
            })]),
            ["wheel"] = new JsonObject { ["up"] = wheel.Up, ["down"] = wheel.Down, ["wrongWay"] = wheel.WrongWay, ["left"] = wheel.Left, ["right"] = wheel.Right },
            ["sticks"] = new JsonArray(Describe(sticks[0]), Describe(sticks[1])),
        }.ToJsonString(Pretty));
        return 0;
    }
}
