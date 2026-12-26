using System.Diagnostics;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using static Wireinput.Input.Linux.Libc;

namespace Wireinput.Input.Linux;

/// <summary>
/// Opens the files of a mouse or a keyboard.
///
/// Linux keeps them closed, and that's good: a program that can read a keyboard sees every password. So the user is asked,
/// and only the one device that's tested is opened, only for reading. Nothing about the system changes.
///
/// pkexec starts this same program as root. It opens the device, hands the open file over through a socket, and ends at
/// once: <see cref="HandOver"/>.
/// </summary>
internal static partial class DeviceOpener
{
    public const string HandOverCommand = "--hand-over";

    public static async Task<int[]> OpenAsync(string[] paths)
    {
        if (OpenDirectly(paths) is { } files) return files;
        if (!paths.All(File.Exists)) throw new AccessException(AccessProblem.Failed);
        return await AskAsync(paths);
    }

    /// <summary>A command that lets the current user read these files until the device is unplugged.</summary>
    public static string GrantCommand(string[] paths) => $"sudo setfacl -m u:{UserId()}:r {string.Join(' ', paths)}";

    /// <summary>Opens what can be opened without asking. Null when any file can't.</summary>
    private static int[]? OpenDirectly(string[] paths)
    {
        var files = new List<int>();
        foreach (string path in paths)
        {
            int file = Open(path, ReadOnly | NonBlocking | CloseOnExec);
            if (file < 0)
            {
                CloseAll(files);
                return null;
            }
            files.Add(file);
        }
        return [.. files];
    }

    private static async Task<int[]> AskAsync(string[] paths)
    {
        // This folder belongs to the user alone, so nobody else can reach the socket.
        string? folder = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        if (!Directory.Exists(folder) || Environment.ProcessPath is not { } program || !IsInPath("pkexec"))
            throw new AccessException(AccessProblem.NeedsCommand);

        string address = Path.Combine(folder, $"wireinput-{Guid.NewGuid():N}");
        using var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        listener.Bind(new UnixDomainSocketEndPoint(address));
        listener.Listen(1);
        try
        {
            string[] arguments = ["--disable-internal-agent", program, HandOverCommand, address, .. paths.Select(path => Path.GetFileName(path))];
            using Process helper = Process.Start(new ProcessStartInfo("pkexec", arguments) { RedirectStandardError = true })
                                   ?? throw new AccessException(AccessProblem.Failed);
            // It only connects after the password. Until then it's the question that takes the time.
            Task ended = helper.WaitForExitAsync();
            Task<Socket> connected = listener.AcceptAsync();
            if (await Task.WhenAny(connected, ended) == connected)
            {
                using Socket connection = await connected;
                int[] files = await Task.Run(() => Receive((int)connection.Handle, paths.Length));
                await ended;
                if (files.Length == paths.Length) return files;
                CloseAll(files);
            }
            // pkexec: 126 is a closed question, 127 no permission or nobody who could ask.
            throw new AccessException(
                helper.ExitCode switch { 126 => AccessProblem.Cancelled, 127 => AccessProblem.NeedsCommand, _ => AccessProblem.Failed },
                await helper.StandardError.ReadToEndAsync());
        }
        finally
        {
            File.Delete(address);
        }
    }

    private static int[] Receive(int socket, int count)
    {
        var files = new List<int>();
        while (files.Count < count && ReceiveFile(socket) is >= 0 and var file) files.Add(file);
        return [.. files];
    }

    /// <summary>
    /// What runs as root: opens these devices, hands them over and ends. It reads nothing, and it opens nothing but input
    /// devices, and those only for reading: nobody can type or click through them.
    /// </summary>
    public static int HandOver(string[] arguments)
    {
        if (arguments is not [var address, .. var names] || names.Length is 0 or > 16 || !names.All(name => DeviceName().IsMatch(name)))
        {
            Console.Error.WriteLine("Wireinput starts this by itself. It has no use on its own.");
            return 2;
        }
        using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        socket.Connect(new UnixDomainSocketEndPoint(address));
        foreach (string name in names)
        {
            int file = Open("/dev/input/" + name, ReadOnly | NonBlocking | CloseOnExec | NoFollow);
            bool isSent = file >= 0 && SendFile((int)socket.Handle, file);
            if (file >= 0) Close(file);
            if (!isSent) return 1;
        }
        return 0;
    }

    // Exactly "event" and a number. Nothing that could lead out of /dev/input.
    [GeneratedRegex(@"\Aevent[0-9]{1,4}\z")]
    private static partial Regex DeviceName();

    private static bool IsInPath(string program) =>
        (Environment.GetEnvironmentVariable("PATH") ?? "").Split(':').Any(folder => File.Exists(Path.Combine(folder, program)));

    private static void CloseAll(IEnumerable<int> files)
    {
        foreach (int file in files) Close(file);
    }
}
