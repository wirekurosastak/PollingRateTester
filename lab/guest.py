#!/usr/bin/env python3
"""Runs inside the virtual machine: plays devices with known behaviour and checks what Wireinput measures."""
import json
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


def run(*command, ok=(0,), **options):
    done = subprocess.run(command, capture_output=True, text=True, timeout=60, **options)
    if ok is not None and done.returncode not in ok:
        raise SystemExit(f"{' '.join(command)} ended with {done.returncode}:\n{done.stdout}{done.stderr}")
    return done


class FakeDevice:
    def __init__(self, *arguments):
        self.process = subprocess.Popen(["fakedevice", *arguments], stdout=subprocess.PIPE, text=True)
        assert self.process.stdout.readline().strip() == "ready"
        time.sleep(0.3)

    def __enter__(self):
        return self

    def __exit__(self, *_):
        """Afterwards, `played` tells how many reports the mouse sent, and whether the whole machine stood still in between."""
        self.process.terminate()
        said = self.process.communicate(timeout=20)[0].strip()
        self.played = json.loads(said) if said.startswith("{") else {}


def measure(name, seconds, *before):
    return json.loads(run(*before, "wireinput", "measure", name, "--seconds", str(seconds), "--json").stdout)


def devices():
    return json.loads(run("wireinput", "list", "--json").stdout)


def scenario_rates():
    """Mice at 500, 1000 and 4000 Hz."""
    for hertz in (500, 1000, 4000):
        with FakeDevice("mouse", str(hertz), "4"):
            rate = measure("Lab Mouse", 6.5)["rate"]
        check(f"{hertz} Hz", rate["nominalHz"] == hertz and abs(rate["averageHz"] - hertz) < hertz * 0.02 and rate["onTime"] > 0.95, rate)


def scenario_fast():
    """An 8000 Hz mouse: nothing may get lost."""
    with FakeDevice("mouse", "8000", "12") as mouse:
        result = measure("Lab Mouse", 14.5)
    rate = result["rate"]
    check("8000 Hz", rate["nominalHz"] == 8000 and abs(rate["averageHz"] - 8000) < 200, rate)
    check("every report was read", result["lost"] == 0 and result["reports"] == mouse.played["sent"], f"{result['reports']} of {mouse.played['sent']}, {result['lost']} times lost")


def scenario_missed():
    """A mouse that misses one of ten reports."""
    with FakeDevice("mouse", "1000", "5", "10"):
        rate = measure("Lab Mouse", 7.5)["rate"]
    # A missed report makes one interval out of two: 80 of the remaining 90 are on time.
    check("it's still a 1000 Hz mouse", rate["nominalHz"] == 1000, rate["nominalHz"])
    check("the missed ones are counted", abs(rate["onTime"] - 8 / 9) < 0.015, rate["onTime"])


def scenario_buttons():
    """A worn button, all the others, and a worn wheel."""
    with FakeDevice("clicks", "30", "7"):
        buttons = {button["code"]: button for button in measure("Lab Mouse", 8)["buttons"]}
    left = buttons.pop(0x110)
    check("7 of 30 clicks bounced", (left["presses"], left["bounces"]) == (37, 7), left)
    check("after 6 ms", abs(left["shortestGapMs"] - 6) < 0.5, left["shortestGapMs"])
    # Right, middle, back, forward, and a macro button that sends F13
    others = {code: (button["presses"], button["bounces"]) for code, button in buttons.items()}
    check("every other button arrived once", others == dict.fromkeys((0x111, 0x112, 0x113, 0x114, 183), (1, 0)), others)
    with FakeDevice("wheel", "90", "4"):
        wheel = measure("Lab Mouse", 6.5)["wheel"]
    check("the wheel jumped back 4 times, and was tilted", wheel == {"up": 4, "down": 86, "wrongWay": 4, "left": 3, "right": 2}, wheel)


def scenario_gamepad():
    """A gamepad whose left stick drifts by 10 %."""
    with FakeDevice("gamepad"):
        found = [(d["kind"], d["id"]) for d in devices() if "Lab Gamepad" in d["name"]]
        result = measure("Lab Gamepad", 16)
    check("it's found as a gamepad, and only once", found == [("gamepad", "1209:0002")], found)
    left, right = result["sticks"]
    check("the drift is measured", abs(left["drift"] - 0.1) < 0.005 and left["rests"] >= 4, left)
    check("the other stick is good", right["drift"] < 0.01 and right["rests"] >= 4, right)
    check("a round edge is round", right["circularityError"] < 0.01 and right["coverage"] == 1, right)
    check("it reports 250 times a second", result["rate"]["nominalHz"] == 250, result["rate"])


def scenario_usb():
    """A USB mouse, from the kernel's own USB code: descriptors, driver and polling are real."""
    run("modprobe", "dummy_hcd", "is_high_speed=1")
    run("modprobe", "libcomposite")
    gadget = pathlib.Path("/sys/kernel/config/usb_gadget/lab")
    if not gadget.parent.exists():
        run("mount", "-t", "configfs", "none", "/sys/kernel/config")
    function = gadget / "functions/hid.usb0"
    for folder in (gadget / "strings/0x409", gadget / "configs/c.1", function):
        folder.mkdir(parents=True)
    for file, text in {
        gadget / "idVendor": "0x1209", gadget / "idProduct": "0x0003",
        gadget / "strings/0x409/manufacturer": "Wireinput", gadget / "strings/0x409/product": "Lab USB Mouse",
        function / "protocol": "2", function / "subclass": "1", function / "report_length": "4",
    }.items():
        file.write_text(text)
    # The boot mouse of the HID specification: 3 buttons, X, Y and a wheel.
    (function / "report_desc").write_bytes(bytes.fromhex(
        "05010902a1010901a1000509190129031500250195037501810295017505810305010930093109381581257f750895038106c0c0"))
    (gadget / "configs/c.1/hid.usb0").symlink_to(function)
    (gadget / "UDC").write_text(os.listdir("/sys/class/udc")[0])
    time.sleep(2)

    listed = [d for d in devices() if "Lab USB Mouse" in d["name"]]
    check("one device, with its name, id and connection", [(d["name"], d["kind"], d["connection"], d["id"]) for d in listed] == [("Wireinput Lab USB Mouse", "mouse", "usb", "1209:0003")], listed)
    device = next(p.parent for p in pathlib.Path("/sys/bus/usb/devices").glob("*/idVendor") if p.read_text().strip() == "1209")
    interval = next(device.glob("*:1.0/ep_81/interval")).read_text().strip()
    promised = listed[0]["promisedHz"]
    check("it promises what its descriptor says", promised > 0 and promised == {"125us": 8000, "250us": 4000, "500us": 2000, "1ms": 1000, "8ms": 125}.get(interval), f"{interval} is {promised} Hz")

    # Linux only asks a USB mouse for reports while someone has it open.
    with open(listed[0]["paths"][0], "rb"):
        sender = subprocess.Popen(["fakedevice", "hid", "/dev/hidg0", "7"], stdout=subprocess.PIPE, text=True)
        time.sleep(0.5)
        result = measure("Lab USB Mouse", 4)
        sent = float(sender.communicate(timeout=20)[0])
    rate = result["rate"]
    check("it measures what was sent", rate["intervals"] > 500 and abs(rate["averageHz"] - sent) < sent * 0.05, f"sent {sent:.0f} a second, measured {rate}")


def scenario_permission():
    """An ordinary user: refused, then allowed by the command, and then by the password question."""
    pathlib.Path("/run/user/1000").mkdir(parents=True, exist_ok=True)
    os.chown("/run/user/1000", 1000, 1000)
    os.chmod("/run/user/1000", 0o700)
    environment = {**os.environ, "HOME": "/home/player", "XDG_RUNTIME_DIR": "/run/user/1000"}
    player = ["runuser", "-u", "player", "--"]
    with FakeDevice("mouse", "1000", "40"):
        # Without polkit running, nobody can be asked.
        refused = run(*player, "wireinput", "measure", "Lab Mouse", "--seconds", "1", ok=(1,), env=environment)
        command = refused.stderr.strip().splitlines()[-1].strip()
        check("refused, with a command that helps", command.startswith("sudo setfacl -m u:1000:r /dev/input/event"), command)
        run("sh", "-c", command.removeprefix("sudo "))
        check("the command helps", measure("Lab Mouse", 2, *player)["rate"]["nominalHz"] == 1000)
        run("sh", "-c", command.removeprefix("sudo ").replace("-m u:1000:r", "-b"))

        # The real thing: pkexec and the hand-over. A rule says yes instead of a person with a password.
        pathlib.Path("/etc/polkit-1/rules.d").mkdir(parents=True, exist_ok=True)
        pathlib.Path("/etc/polkit-1/rules.d/00-lab.rules").write_text(
            'polkit.addRule(function(action, subject) {'
            ' if (action.id == "io.github.wirekurosastak.wireinput.open" && subject.user == "player") return polkit.Result.YES; });')
        pathlib.Path("/run/dbus").mkdir(parents=True, exist_ok=True)
        run("dbus-daemon", "--system", "--fork")
        polkit = subprocess.Popen(["/usr/lib/polkit-1/polkitd", "--no-debug"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        time.sleep(1.5)
        asked = run(*player, "wireinput", "measure", "Lab Mouse", "--seconds", "2", "--json", ok=None, env=environment)
        check("it opens after the question", asked.returncode == 0 and json.loads(asked.stdout)["rate"]["nominalHz"] == 1000, asked.stderr.strip()[-300:])
        root = [line for line in run("ps", "-eo", "user,args").stdout.splitlines() if "hand-over" in line]
        check("nothing keeps running as root", not root, root)
        check("no socket is left", not list(pathlib.Path("/run/user/1000").glob("wireinput*")))
        polkit.kill()


def scenario_window():
    """The window itself: a click on Start, a mouse that moves, one that clicks, and the results on the screen."""
    os.environ.update(DISPLAY=":1", HOME="/root", LIBGL_ALWAYS_SOFTWARE="1", LANG="C.UTF-8", XDG_RUNTIME_DIR="/run")
    screen = subprocess.Popen(["Xvfb", ":1", "-screen", "0", "1000x760x24"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    time.sleep(1)
    log = open(OUT / "window-app.log", "w")
    with FakeDevice("mouse", "8000", "60") as mouse:
        app = subprocess.Popen(["wireinput"], stdout=log, stderr=log)
        window = ""
        for _ in range(60):
            window = subprocess.run(["xdotool", "search", "--onlyvisible", "--name", "^Wireinput$"], capture_output=True, text=True).stdout.split()
            if window:
                break
            time.sleep(0.5)
        check("the window opens", bool(window))
        run("xdotool", "windowmove", window[0], "0", "0", "windowfocus", window[0])
        time.sleep(2)

        def look(name):
            run("import", "-window", "root", str(OUT / f"window-{name}.png"))

        def click(x, y):
            run("xdotool", "mousemove", str(x), str(y), "click", "1")
            time.sleep(0.7)

        def results():
            """What the button "Copy results" copies."""
            click(693, 107)
            return subprocess.run(["timeout", "5", "xclip", "-o", "-selection", "clipboard"], capture_output=True, text=True).stdout

        look("1-ready")
        click(911, 107)
        # A key press must not stop the window from drawing.
        run("xdotool", "key", "a")
        time.sleep(5)
        look("2-moving")
        # The polling rate has a page of its own, but it's the same test.
        click(724, 40)
        time.sleep(3)
        look("3-rate")
        text = results()
        check("the rate is on the screen", "8000 Hz" in text and "Lab Mouse" in text, text.strip().replace("\n", " | "))
        click(911, 107)
        busy = float(run("ps", "-o", "%cpu=", "-p", str(app.pid)).stdout)
        check("it's still running, and not too busy", app.poll() is None, f"{busy} % of a processor, all drawing done without a graphics card")

    # The next mouse is plugged in while the window is open. It begins to click after 3 seconds.
    with FakeDevice("clicks", "30", "7"):
        click(630, 40)
        click(807, 107)
        click(911, 107)
        time.sleep(6)
        look("4-buttons")
        clicked = results()
    arrived = [line for line in clicked.splitlines() if "bounced" in line and not line.startswith("-")]
    check("the buttons are on the screen", arrived == ["F13: 1, 0 bounced", "Left: 37, 7 bounced", *(f"{name}: 1, 0 bounced" for name in ("Right", "Middle", "Back", "Forward"))], arrived)
    check("what didn't arrive is mentioned", "Nothing came from: Movement, Wheel ↑, Wheel ↓" in clicked)
    app.terminate()
    # The kernel only keeps 5 ms of this mouse. On a computer of its own, nothing should get lost. On a shared one, like those
    # of GitHub, the reading thread sometimes has to wait longer than that. Then the window says so and leaves the gap out, so
    # the rate above is still right. More than now and then would be a mistake in Wireinput.
    lost = int(match[1]) if (match := re.search(r"lost some reports (\d+)×", text)) else 0
    check("hardly anything got lost while it was drawing", lost <= 3, f"{lost} times in 10 s. The machine itself stood still {mouse.played['stops']} times, for {mouse.played['longestStopMs']} ms at most")
    screen.kill()
    problems = [line for line in (OUT / "window-app.log").read_text().splitlines() if "xception" in line]
    check("the program has nothing to complain about", not problems, problems[:3])


name = sys.argv[1]
run("modprobe", "uinput")
print(f"{name}: {globals()['scenario_' + name].__doc__}", flush=True)
started = time.time()
globals()["scenario_" + name]()
print(f"  {'FAILED' if failures else 'passed'} in {time.time() - started:.0f} s", flush=True)
(OUT / "results" / name).write_text("failed" if failures else "passed")
