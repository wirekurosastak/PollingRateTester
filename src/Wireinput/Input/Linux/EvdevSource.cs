using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using static Wireinput.Input.Linux.Libc;

namespace Wireinput.Input.Linux;

/// <summary>Reads the reports of a mouse or a keyboard on a thread of its own, with the times the kernel took.</summary>
internal sealed unsafe class EvdevSource : IInputSource
{
    // From linux/input-event-codes.h and linux/input.h
    private const int TypeSync = 0, TypeKey = 1, TypeRelative = 2;
    private const int SyncReport = 0, SyncDropped = 3;
    private const int RelativeX = 0, RelativeY = 1, RelativeSideways = 6, RelativeWheel = 8;
    private const nuint Grab = 0x40044590, SetClock = 0x400445a0;
    private const int SteadyClock = 1;

    /// <summary>
    /// What arrives in the first moment is thrown away. The code runs for the first time then, and that takes longer than
    /// the 5 ms of an 8000 Hz mouse that the kernel keeps.
    /// </summary>
    private const long WarmUp = 250_000;

    private readonly long _start = InputEvent.Now + WarmUp;
    private readonly int[] _files;
    private readonly int _wake = EventFile(0, CloseOnExec | NonBlocking);
    private readonly Thread _thread;
    private volatile bool _isGone;

    /// <summary>Takes over the open files of one device.</summary>
    public EvdevSource(int[] files)
    {
        _files = files;
        foreach (int file in files)
        {
            // The wall clock may jump. This one never does.
            int clock = SteadyClock;
            Control(file, SetClock, &clock);
        }
        _thread = new Thread(Read) { IsBackground = true, Name = "evdev", Priority = ThreadPriority.Highest };
        _thread.Start();
    }

    public InputQueue Queue { get; } = new();
    public bool IsGone => _isGone;

    public bool SetExclusive(bool exclusive)
    {
        bool done = true;
        foreach (int file in _files)
            done &= Control(file, Grab, exclusive ? 1 : 0) == 0;
        return done;
    }

    public void Dispose()
    {
        ulong one = 1;
        Write(_wake, &one, sizeof(ulong));
        _thread.Join();
        foreach (int file in _files) Close(file);
        Close(_wake);
    }

    /// <summary>
    /// Lets this thread go before all others: drawing can wait for a moment, but the kernel can't. Only root may do that
    /// alone. For everyone else there's the service that also does it for sound.
    /// </summary>
    private static void GoFirst()
    {
        const int nice = -11;
        int thread = ThreadId();
        if (SetPriority(0, thread, nice) == 0) return;
        try
        {
            const string service = "org.freedesktop.RealtimeKit1", place = "/org/freedesktop/RealtimeKit1";
            string[] call = ["--system", "--timeout=2", "--", "call", service, place, service, "MakeThreadHighPriorityWithPID", "tti",
                Environment.ProcessId.ToString(), thread.ToString(), nice.ToString()];
            using Process? process = Process.Start(new ProcessStartInfo("busctl", call) { RedirectStandardOutput = true, RedirectStandardError = true });
        }
        catch (Win32Exception)
        {
            // It's only missing on small systems. It works without, too, unless the computer is very busy.
        }
    }

    private void Read()
    {
        GoFirst();
        int count = _files.Length;
        PollFile* waiting = stackalloc PollFile[count + 1];
        for (int i = 0; i < count; i++) waiting[i] = new PollFile { File = _files[i], Events = PollIn };
        waiting[count] = new PollFile { File = _wake, Events = PollIn };

        const int room = 256;
        RawEvent* events = stackalloc RawEvent[room];
        Frame* frames = stackalloc Frame[count];
        while (true)
        {
            if (Poll(waiting, (nuint)count + 1, -1) < 0)
            {
                if (Marshal.GetLastPInvokeError() == EINTR) continue;
                return;
            }
            if (waiting[count].Happened != 0) return;

            for (int i = 0; i < count; i++)
            {
                if (waiting[i].Happened == 0) continue;
                nint bytes = Libc.Read(waiting[i].File, events, room * sizeof(RawEvent));
                if (bytes < 0 && Marshal.GetLastPInvokeError() is EAGAIN or EINTR) continue;
                if (bytes <= 0)
                {
                    _isGone = true;
                    return;
                }
                for (int k = 0; k < bytes / sizeof(RawEvent); k++) Handle(events[k], ref frames[i]);
            }
        }
    }

    /// <summary>What a report has said so far. It's complete with the SyncReport.</summary>
    private struct Frame
    {
        public int X, Y, Wheel, Sideways;
        public bool WasDropped;
    }

    private void Handle(in RawEvent item, ref Frame frame)
    {
        long time = item.Seconds * 1_000_000 + item.Microseconds;
        switch (item.Type)
        {
            case TypeRelative when item.Code == RelativeX:
                frame.X += item.Value;
                break;
            case TypeRelative when item.Code == RelativeY:
                frame.Y += item.Value;
                break;
            case TypeRelative when item.Code == RelativeWheel:
                frame.Wheel += item.Value;
                break;
            case TypeRelative when item.Code == RelativeSideways:
                frame.Sideways += item.Value;
                break;
            // 2 would be a repeat: the key is only held down.
            case TypeKey when item.Value is 0 or 1 && !frame.WasDropped && time >= _start:
                Queue.Add(new InputEvent(time, InputEventKind.Button, item.Code, item.Value));
                break;
            case TypeSync when item.Code == SyncDropped:
                frame.WasDropped = true;
                break;
            case TypeSync when item.Code == SyncReport:
                if (time < _start)
                {
                }
                // After a loss, what's in this report is only the rest of it.
                else if (frame.WasDropped)
                {
                    Queue.Add(new InputEvent(time, InputEventKind.Lost));
                }
                else
                {
                    if (frame.X != 0 || frame.Y != 0) Queue.Add(new InputEvent(time, InputEventKind.Move, frame.X, frame.Y));
                    if (frame.Wheel != 0) Queue.Add(new InputEvent(time, InputEventKind.Wheel, frame.Wheel));
                    if (frame.Sideways != 0) Queue.Add(new InputEvent(time, InputEventKind.WheelSideways, frame.Sideways));
                }
                frame = default;
                break;
        }
    }
}
