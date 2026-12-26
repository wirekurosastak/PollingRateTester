using System.Runtime.InteropServices;

namespace Wireinput.Input.Linux;

/// <summary>The few calls to the kernel that .NET doesn't have.</summary>
internal static unsafe partial class Libc
{
    public const int ReadOnly = 0, NonBlocking = 0x800, NoFollow = 0x20000, CloseOnExec = 0x80000;
    public const int EINTR = 4, EAGAIN = 11, EACCES = 13;
    public const short PollIn = 1;

    [StructLayout(LayoutKind.Sequential)]
    public struct PollFile
    {
        public int File;
        public short Events, Happened;
    }

    /// <summary>struct input_event on 64-bit systems.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct RawEvent
    {
        public long Seconds, Microseconds;
        public ushort Type, Code;
        public int Value;
    }

    [LibraryImport("libc", EntryPoint = "open", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int Open(string path, int flags);

    [LibraryImport("libc", EntryPoint = "close")]
    public static partial int Close(int file);

    [LibraryImport("libc", EntryPoint = "read", SetLastError = true)]
    public static partial nint Read(int file, void* buffer, nint size);

    [LibraryImport("libc", EntryPoint = "write", SetLastError = true)]
    public static partial nint Write(int file, void* buffer, nint size);

    [LibraryImport("libc", EntryPoint = "poll", SetLastError = true)]
    public static partial int Poll(PollFile* files, nuint count, int timeout);

    [LibraryImport("libc", EntryPoint = "eventfd")]
    public static partial int EventFile(uint value, int flags);

    [LibraryImport("libc", EntryPoint = "ioctl", SetLastError = true)]
    public static partial int Control(int file, nuint request, void* argument);

    [LibraryImport("libc", EntryPoint = "ioctl", SetLastError = true)]
    public static partial int Control(int file, nuint request, nint argument);

    [LibraryImport("libc", EntryPoint = "getuid")]
    public static partial uint UserId();

    [LibraryImport("libc", EntryPoint = "gettid")]
    public static partial int ThreadId();

    [LibraryImport("libc", EntryPoint = "setpriority")]
    public static partial int SetPriority(int which, int thread, int nice);

    // Passing open files between programs: man 7 unix, SCM_RIGHTS

    [StructLayout(LayoutKind.Sequential)]
    private struct Part
    {
        public void* Start;
        public nuint Length;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public void* Name;
        public uint NameLength;
        public Part* Parts;
        public nuint PartCount;
        public void* Control;
        public nuint ControlLength;
        public int Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ControlHeader
    {
        public nuint Length;
        public int Level, Type;
        public int File;
        private readonly int _padding;
    }

    private const int SocketLevel = 1, Rights = 1, NoSignal = 0x4000, CloseReceivedOnExec = 0x40000000;

    [LibraryImport("libc", EntryPoint = "sendmsg", SetLastError = true)]
    private static partial nint SendMessage(int socket, Message* message, int flags);

    [LibraryImport("libc", EntryPoint = "recvmsg", SetLastError = true)]
    private static partial nint ReceiveMessage(int socket, Message* message, int flags);

    /// <summary>Hands an open file over to the program at the other end.</summary>
    public static bool SendFile(int socket, int file)
    {
        byte nothing = 0;
        var part = new Part { Start = &nothing, Length = 1 };
        // Its length is that of the header and one file, without the padding at the end.
        var control = new ControlHeader { Length = 20, Level = SocketLevel, Type = Rights, File = file };
        var message = new Message { Parts = &part, PartCount = 1, Control = &control, ControlLength = (nuint)sizeof(ControlHeader) };
        return SendMessage(socket, &message, NoSignal) == 1;
    }

    /// <summary>Takes a file over. Returns -1 when the other end has nothing more to give.</summary>
    public static int ReceiveFile(int socket)
    {
        byte nothing;
        var part = new Part { Start = &nothing, Length = 1 };
        var control = new ControlHeader();
        var message = new Message { Parts = &part, PartCount = 1, Control = &control, ControlLength = (nuint)sizeof(ControlHeader) };
        nint received;
        do
            received = ReceiveMessage(socket, &message, CloseReceivedOnExec);
        while (received < 0 && Marshal.GetLastPInvokeError() == EINTR);
        return received == 1 && control is { Level: SocketLevel, Type: Rights, Length: 20 } ? control.File : -1;
    }
}
