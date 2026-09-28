# 🖱️ Polling Rate Tester

A native Windows desktop app for accurately measuring your mouse's polling rate. No browser, no JavaScript scheduler jitter — just raw Win32 input.

![WPF · .NET 10 · Windows](https://img.shields.io/badge/WPF-.NET%2010-blueviolet) ![Platform](https://img.shields.io/badge/platform-Windows-blue) ![License](https://img.shields.io/badge/license-MIT-green)

## Why not just use a browser tester?

Browser-based testers are fundamentally limited:
- JavaScript timers have **~4ms minimum resolution**
- Browser event scheduling introduces **unpredictable latency**
- `mousemove` events are **coalesced** by the browser before you ever see them

This app uses **Win32 Raw Input** (`WM_INPUT`) — the same API games use — hooked at the `HwndSource` level. Every report from the USB HID stack is captured directly, timestamped with a high-resolution `Stopwatch` (~100ns precision).

## Features

- **Current / Average / Max / Min** polling rate display
- **Live rolling graph** — 7-second history waveform
- **Interval distribution histogram** — see exactly where your mouse clusters
- **Jitter measurement** — standard deviation of inter-event intervals in ms
- Auto-detects common polling rate brackets (125 / 250 / 500 / 1000 / 2000 / 4000 / 8000 Hz)
- Captures input even when the window is not focused (`RIDEV_INPUTSINK`)

## Requirements

- Windows 10 or later
- [.NET 10 Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (Desktop)

## Build & Run

```bash
git clone https://github.com/yourname/pollingratetester.git
cd pollingratetester/PollingRateTester
dotnet run -c Release
```

Or build a standalone exe:

```bash
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

Output will be in `bin/Release/net10.0-windows/win-x64/publish/`.

## Usage

1. Launch the app
2. Click **Start Capture**
3. Move your mouse continuously for a few seconds
4. Read off the **Average** value — that's your polling rate

> **Tip:** The *Average* (interval-based) is more reliable than *Current* (count-based). Use it as the ground truth.

## How it works

```
USB HID hardware report
       ↓
Windows HID stack (kernel)
       ↓
Win32 Raw Input (WM_INPUT)   ← hooked here
       ↓
Stopwatch timestamp
       ↓
Inter-event interval → Hz
```

Each `WM_INPUT` message is timestamped, the interval from the previous event is recorded, and a rolling 3-second window of intervals is used to compute statistics.

## License

MIT License. See the [LICENSE](LICENSE) file for more information.
