# 🖱️ Wireinput

**See what your mouse, keyboard and gamepad really do.** On Windows and on Linux. No browser, no JavaScript scheduler jitter.

![.NET 10](https://img.shields.io/badge/.NET-10-blueviolet) ![Avalonia](https://img.shields.io/badge/UI-Avalonia%2012-blueviolet) ![Platform](https://img.shields.io/badge/platform-Windows%20%7C%20Linux-blue) ![License](https://img.shields.io/badge/license-MIT-green)

![A mouse with a worn left button. The right one is held down, and the wheel is what to try next](docs/images/mouse.png)

*This was the Polling Rate Tester. It still is one, and now it also tests everything else you hold in your hands.*

## Why not just use a browser tester?

Browser-based testers are fundamentally limited:
- JavaScript timers have **~4ms minimum resolution**
- Browser event scheduling introduces **unpredictable latency**
- `mousemove` events are **coalesced** by the browser before you ever see them

Wireinput reads every single report. On Windows through **Raw Input**, the same API games use. On Linux through **evdev**,
where the kernel itself stamps each report with its time. A thread of its own does nothing but read, so that drawing can't
delay it.

## Features

**Mouse**
- **Every button and the wheel** on a picture. It asks for one after the other, and what works turns green
- Side buttons, tilting wheels, and macro buttons that send keys
- Buttons that **bounce**: one click arrives as two, or a dragged file falls down. That's a worn switch
- A **wheel that jumps back** while you scroll
- The **way the mouse went**: a bad sensor draws spikes and corners
- The **real sensitivity** (CPI), with a ruler

**Polling rate**
- **Current / Average / Max / Min** up to 8000 Hz, and how many reports come **on time**
- **Live graph** and the **time between reports**: a good mouse has a single peak

**Keyboard**
- Every key on a picture, with the letters of your own layout
- Keys that bounce, and how many keys arrive at once

**Gamepad**
- **Stick drift**: where each stick really comes to rest, and the dead zone it needs
- How round the edge is, triggers, buttons and polling rate

It also says in plain words what the numbers mean. **Copy results** takes them to a forum or a warranty claim. In English and
Hungarian.

| | | |
|---|---|---|
| ![A mouse at 1000 Hz](docs/images/rate.png) | ![A keyboard with bouncing keys](docs/images/keyboard.png) | ![A gamepad with a drifting left stick](docs/images/gamepad.png) |

## Install

Download it from the [latest release](https://github.com/wirekurosastak/Wireinput/releases/latest):

| | |
|---|---|
| Windows 10 or later | The `.exe`. Just run it, nothing gets installed |
| Fedora | `sudo dnf install ./wireinput-*.rpm` |
| Debian, Ubuntu | `sudo apt install ./wireinput_*.deb` |
| Other Linux | Unpack the `.tar.gz` and run `Wireinput` |

## Usage

1. Choose **Mouse**, **Polling rate**, **Keyboard** or **Gamepad**
2. Click **Start Capture**
3. Do what it says on top. When you've tried something and it doesn't turn green, it's broken

> **Tip:** For the polling rate, move fast. A mouse only reports when something changed, so a slow hand leaves gaps that
> aren't its fault. Wireinput leaves slow movement out of the statistics.

## Why Linux asks for your password

Linux doesn't let programs read mice and keyboards, and that's good: whoever can read a keyboard sees every password. Other
testers want you to join the `input` group, which opens all devices to every program for good.

Wireinput asks instead. After your password, it opens the one device you chose, only for reading, and hands it over to the
window. Nothing keeps running as root, nothing about your system changes, and closing the test closes the device. Gamepads
need no password.

## How it works

```
USB HID hardware report
       ↓
Windows: Raw Input (WM_INPUT)          Linux: evdev, with the kernel's own time
       ↓                                      ↓
A thread that only reads
       ↓
Inter-event intervals → rate, jitter, late reports
```

## How far you can trust it

`lab/` plays devices with known behaviour and checks what Wireinput says about them:

| | Played | Measured |
|---|---|---|
| 8000 Hz mouse, Linux | 96,000 reports in 12 s | all 96,000, 8000 Hz |
| Mouse that misses one of ten reports | 88.9 % on time | 88.9 % |
| Worn button | 7 bounces after 6 ms | 7, after 6.0 ms |
| Five more buttons, one of them sends a key | each once | each once |
| Wheel | 4 jumps back in 90 steps, then 3 to the left and 2 to the right | the same |
| Drifting stick | 10 % | 9.8 % |
| Windows version, under Wine | 1000 Hz, 3 bounces after 7 ms | 1000 Hz, 3, after 7.0 ms |

**Not tried yet:** real devices, and a real Windows. If you do, please tell in an
[issue](https://github.com/wirekurosastak/Wireinput/issues) how it went.

## Without a window

```console
$ wireinput list
Example Gaming Mouse (mouse, up to 4000 Hz)
$ wireinput measure "Gaming Mouse" --seconds 10
1000 Hz (999.8 on average), 99.9 % on time, ±12 µs, longest gap 2.0 ms
```

## Build & Run

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```bash
git clone https://github.com/wirekurosastak/Wireinput.git
cd Wireinput
dotnet run --project src/Wireinput -c Release
```

More in [CONTRIBUTING.md](CONTRIBUTING.md): tests, the lab, and packages for both systems.

## License

MIT License. See the [LICENSE](LICENSE) file for more information, and [THIRD-PARTY.md](THIRD-PARTY.md) for what it's made of.
