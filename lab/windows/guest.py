#!/usr/bin/env python3
"""Uses the Windows version like a person, under Wine, and checks what it measures."""
import os
import pathlib
import re
import subprocess
import sys
import time

OUT = pathlib.Path("/work")
failures = []


def check(what, good, detail=""):
    print(f"  {'ok  ' if good else 'FAIL'} {what}" + (f": {detail}" if detail != "" else ""), flush=True)
    if not good:
        failures.append(what)


def run(*command):
    return subprocess.run(command, capture_output=True, text=True, timeout=60).stdout.strip()


def click(x, y):
    """The places are those of the pictures. Without a window manager, Wine puts the mouse higher by a title bar that isn't there."""
    title_bar = 18
    run("xdotool", "mousemove", str(x), str(y + title_bar), "click", "1")
    time.sleep(0.8)


def look(name):
    run("import", "-window", "root", str(OUT / f"windows-{name}.png"))


def results():
    """What the button "Copy results" copies."""
    click(693, 107)
    return run("timeout", "5", "xclip", "-o", "-selection", "clipboard").replace("\r", "").replace("\n", " | ")


os.environ.update(
    DISPLAY=":1", HOME="/root", WINEPREFIX="/tmp/wine", WINEDEBUG="-all", WINEDLLOVERRIDES="mscoree,mshtml=",
    # Wine's own copy of this library is incomplete. Windows has a whole one.
    DOTNET_SYSTEM_GLOBALIZATION_USENLS="1",
)
subprocess.Popen(["Xvfb", ":1", "-screen", "0", "1010x800x24"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
subprocess.run(["gcc", "-O2", "-Wall", "-o", "/tmp/play", "/source/lab/windows/play.c", "-lXtst", "-lX11"], check=True)
subprocess.run(["wineboot", "-i"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=90)
log = open(OUT / "windows-app.log", "w")
app = subprocess.Popen(["wine", "/work/windows/Wireinput.exe", "--software"], stdout=log, stderr=log)
window = ""
for _ in range(60):
    window = run("xdotool", "search", "--onlyvisible", "--name", "^Wireinput$")
    if window:
        break
    time.sleep(0.5)
check("the window opens", bool(window))
time.sleep(3)
run("xdotool", "windowmove", window.split()[0], "0", "0", "windowfocus", window.split()[0])
time.sleep(0.5)

print("A mouse", flush=True)
click(911, 107)
run("xdotool", "mousemove", "480", "420")
time.sleep(0.5)
run("/tmp/play", "clicks", "25", "3")
run("/tmp/play", "buttons", "3", "2", "8", "9", "6", "6", "6", "7")
run("/tmp/play", "wheel", "40")
run("/tmp/play", "move", "1000", "4")
look("mouse")
# This comes before the other page, because a click there is one more click.
text = results()
click(724, 40)
look("rate")
check("1000 Hz", re.search(r"1000 Hz \((99\d|100\d)", text), text)
check("3 of 25 clicks bounced", "Left: 28, 3 bounced" in text)
check("they bounced after 7 ms", re.search(r"once after only [67]\.\d ms", text))
check("every other button arrives", all(f"{name}: 1, 0 bounced" in text for name in ("Right", "Middle", "Back", "Forward")))
check("the wheel was tilted", "Wheel sideways: ← 3   → 1" in text)
check("the wheel jumped back once in 40 steps", "↑ 1   ↓ 39, 1 the wrong way" in text)

print("A keyboard", flush=True)
click(826, 40)
click(911, 107)
keys = "Escape F5 F12 q w e r t y Shift_L space Return KP_Enter Up Insert Super_L Control_R Alt_L KP_8 Num_Lock less backslash comma".split()
run("/tmp/play", "keys", *keys)
time.sleep(0.5)
look("keyboard")
text = results()
check(f"all {len(keys)} keys arrive", f"keys tested: {len(keys)}," in text, text)
check("no key bounced", "0 bounced" in text)
app.terminate()

problems = [line for line in (OUT / "windows-app.log").read_text().splitlines() if "xception" in line]
check("the program has nothing to complain about", not problems, problems[:3])
print("Failed: " + ", ".join(failures) if failures else "Everything passed.", flush=True)
sys.exit(1 if failures else 0)
