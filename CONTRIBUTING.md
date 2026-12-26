# Working on Wireinput

```bash
dotnet run --project src/Wireinput          # the window
dotnet test tests/Wireinput.Tests           # the measuring, and the whole window without a screen
lab/run.sh                                  # Linux: devices with known behaviour in virtual machines, 1 minute
lab/windows/run.sh                          # the Windows version under Wine, 1 minute
tools/package.sh                            # .exe, .rpm, .deb and .tar.gz into dist/
```

The labs need `podman` or `docker`, and the first one also `/dev/kvm`. Nothing of them touches your own mouse.

## Where things are

```
src/Wireinput
  Measuring      what the reports mean: rate, bounces, wheel, CPI, sticks. The same on every system
  Input          devices. InputSystem.cs is what each system has to offer
    Windows      Raw Input
    Linux        evdev, and how a device is opened after the password question
    Gamepads.cs  SDL, the same on both
  Pages          the tests. Mouse and polling rate are two views of the same one
  Controls       mouse, trail, graph, histogram, keyboard, stick
  Texts.cs       everything it says, in English and Hungarian
```

## Good to know

- The reading thread only puts events into a queue. The kernel keeps 5 ms of an 8000 Hz mouse, so it must never wait.
- What's drawn thirty times a second shouldn't make new objects each time (`Words` keeps them). When .NET tidies
  up its memory, the reading thread has to wait, too. On Windows that looks as if the mouse had been late.
- After changing how something looks, look at it: `WIREINPUT_PICTURES=<folder> dotnet test tests/Wireinput.Tests` takes
  pictures of every page. The ones in `docs/images` come from there. Text that's cut off fails the test.
- A new language is a new column in `Texts.cs`.
- macOS: gamepads would work already. Mice and keyboards need an `IInputSystem` with IOKit, and somebody with a Mac.
