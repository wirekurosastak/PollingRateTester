// Plays a device whose behaviour is known exactly, so that the lab can compare it with what Wireinput measures.
//
//   fakedevice mouse <hertz> <seconds> [missed]    moves fast; `missed` of 100 reports don't come
//   fakedevice clicks <presses> <bounces>          clicks, and some clicks bounce after 6 ms. Then every other button once
//   fakedevice wheel <steps> <jumps>               scrolls down, with single steps up. Then 3 steps left and 2 right
//   fakedevice gamepad                             a drifting left stick, a good right one, both turned around
//   fakedevice hid <file> <seconds>                writes reports to a USB gadget as fast as the computer takes them

#include <fcntl.h>
#include <linux/uinput.h>
#include <poll.h>
#include <sched.h>
#include <sys/ioctl.h>
#include <unistd.h>

#include <algorithm>
#include <cmath>
#include <csignal>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <ctime>
#include <numbers>
#include <string>
#include <vector>

namespace
{

/// Somebody has seen enough.
volatile std::sig_atomic_t isEnding = 0;

class Clock
{
public:
    Clock()
    {
        clock_gettime(CLOCK_MONOTONIC, &m_next);
    }

    /// Waits until exactly this long after the last time, however long the work in between took.
    void wait(double microseconds)
    {
        m_next.tv_nsec += std::lround(microseconds * 1000);
        while (m_next.tv_nsec >= 1'000'000'000) {
            m_next.tv_nsec -= 1'000'000'000;
            ++m_next.tv_sec;
        }
        timespec now{};
        clock_gettime(CLOCK_MONOTONIC, &now);
        const double late = static_cast<double>(now.tv_sec - m_next.tv_sec) * 1000 + static_cast<double>(now.tv_nsec - m_next.tv_nsec) / 1e6;
        if (late > 2) {
            // Someone else needed the processor, and the whole virtual machine stood still. A real mouse would go on from
            // here, and not send everything at once that it couldn't send in between.
            m_next = now;
            ++m_stops;
            m_longestStop = std::max(m_longestStop, late);
            return;
        }
        clock_nanosleep(CLOCK_MONOTONIC, TIMER_ABSTIME, &m_next, nullptr);
    }

    [[nodiscard]] int stops() const
    {
        return m_stops;
    }

    [[nodiscard]] double longestStop() const
    {
        return m_longestStop;
    }

private:
    timespec m_next{};
    int m_stops = 0;
    double m_longestStop = 0;
};

class Device
{
public:
    Device(const char *name, const std::vector<std::pair<int, int>> &codes)
        : m_file(open("/dev/uinput", O_WRONLY | O_CLOEXEC))
    {
        if (m_file < 0) {
            std::perror("/dev/uinput");
            std::exit(1);
        }
        for (const auto &[type, code] : codes) {
            ioctl(m_file, UI_SET_EVBIT, type);
            const unsigned long request = type == EV_KEY ? UI_SET_KEYBIT : type == EV_REL ? UI_SET_RELBIT : UI_SET_ABSBIT;
            ioctl(m_file, request, code);
            if (type == EV_ABS) {
                uinput_abs_setup axis{};
                axis.code = static_cast<__u16>(code);
                axis.absinfo.maximum = 255;
                axis.absinfo.value = code == ABS_Z || code == ABS_RZ ? 0 : 128;
                ioctl(m_file, UI_ABS_SETUP, &axis);
            }
        }
        uinput_setup setup{};
        setup.id = {BUS_VIRTUAL, 0x1209, 0x0002, 1};
        std::strncpy(setup.name, name, sizeof setup.name - 1);
        ioctl(m_file, UI_DEV_SETUP, &setup);
        ioctl(m_file, UI_DEV_CREATE);
        std::puts("ready");
        std::fflush(stdout);
        // Wireinput needs a moment to find and open it.
        sleep(3);
    }

    ~Device()
    {
        if (!isEnding) {
            sleep(2);
        }
        ioctl(m_file, UI_DEV_DESTROY);
        close(m_file);
    }

    Device(const Device &) = delete;
    Device &operator=(const Device &) = delete;

    void report(const std::vector<input_event> &events) const
    {
        std::vector<input_event> all = events;
        all.push_back(event(EV_SYN, SYN_REPORT, 0));
        [[maybe_unused]] const auto written = write(m_file, all.data(), all.size() * sizeof(input_event));
    }

    static input_event event(int type, int code, int value)
    {
        input_event event{};
        event.type = static_cast<__u16>(type);
        event.code = static_cast<__u16>(code);
        event.value = value;
        return event;
    }

private:
    int m_file;
};

void mouse(double hertz, double seconds, int missed)
{
    const Device device("Lab Mouse", {{EV_KEY, BTN_LEFT}, {EV_KEY, BTN_RIGHT}, {EV_REL, REL_X}, {EV_REL, REL_Y}});
    Clock clock;
    const int reports = static_cast<int>(hertz * seconds);
    int sent = 0;
    for (int i = 0; i < reports && !isEnding; ++i) {
        clock.wait(1e6 / hertz);
        if (missed > 0 && i % (100 / missed) == 0) {
            continue;
        }
        const double angle = i / hertz * 12;
        device.report({Device::event(EV_REL, REL_X, static_cast<int>(20 * std::cos(angle)) | 1), Device::event(EV_REL, REL_Y, static_cast<int>(20 * std::sin(angle)) | 1)});
        ++sent;
    }
    std::printf("{\"sent\": %d, \"stops\": %d, \"longestStopMs\": %.1f}\n", sent, clock.stops(), clock.longestStop());
    std::fflush(stdout);
}

void clicks(int presses, int bounces)
{
    // The last one is a macro button. They send keys.
    const std::vector<int> others = {BTN_RIGHT, BTN_MIDDLE, BTN_SIDE, BTN_EXTRA, KEY_F13};
    std::vector<std::pair<int, int>> codes = {{EV_KEY, BTN_LEFT}, {EV_REL, REL_X}, {EV_REL, REL_Y}};
    for (const int button : others) {
        codes.emplace_back(EV_KEY, button);
    }
    const Device device("Lab Mouse", codes);
    Clock clock;
    for (int i = 0; i < presses; ++i) {
        clock.wait(80'000);
        device.report({Device::event(EV_KEY, BTN_LEFT, 1)});
        clock.wait(30'000);
        if (i < bounces) {
            device.report({Device::event(EV_KEY, BTN_LEFT, 0)});
            clock.wait(6'000);
            device.report({Device::event(EV_KEY, BTN_LEFT, 1)});
            clock.wait(30'000);
        }
        device.report({Device::event(EV_KEY, BTN_LEFT, 0)});
    }
    for (const int button : others) {
        for (const int isDown : {1, 0}) {
            clock.wait(50'000);
            device.report({Device::event(EV_KEY, button, isDown)});
        }
    }
}

void wheel(int steps, int jumps)
{
    const Device device("Lab Mouse", {{EV_KEY, BTN_LEFT}, {EV_KEY, BTN_RIGHT}, {EV_REL, REL_X}, {EV_REL, REL_Y}, {EV_REL, REL_WHEEL}, {EV_REL, REL_HWHEEL}});
    Clock clock;
    for (int i = 0; i < steps; ++i) {
        clock.wait(30'000);
        device.report({Device::event(EV_REL, REL_WHEEL, i % 20 == 10 && i / 20 < jumps ? 1 : -1)});
    }
    for (const int step : {-1, -1, -1, 1, 1}) {
        clock.wait(30'000);
        device.report({Device::event(EV_REL, REL_HWHEEL, step)});
    }
}

void gamepad()
{
    const Device device("Lab Gamepad",
                        {{EV_KEY, BTN_SOUTH}, {EV_KEY, BTN_EAST}, {EV_ABS, ABS_X}, {EV_ABS, ABS_Y}, {EV_ABS, ABS_Z}, {EV_ABS, ABS_RX}, {EV_ABS, ABS_RY}, {EV_ABS, ABS_RZ}});
    Clock clock;
    const auto axis = [](double value) {
        return static_cast<int>(std::clamp(std::lround((value + 1) * 127.5), 0L, 255L));
    };
    for (const auto &[x, y, drift] : {std::tuple(ABS_X, ABS_Y, 0.1), std::tuple(ABS_RX, ABS_RY, 0.0)}) {
        const auto move = [&](double across, double down) {
            clock.wait(4000);
            device.report({Device::event(EV_ABS, x, axis(across)), Device::event(EV_ABS, y, axis(down))});
        };
        for (int i = 0; i < 4; ++i) {
            for (double r = 0.1; r <= 1; r += 0.1) {
                move(r * std::cos(i * 1.6), r * std::sin(i * 1.6));
            }
            move(-drift, 0);
            clock.wait(450'000);
        }
        for (int i = 0; i < 700; ++i) {
            const double angle = i * std::numbers::pi / 300;
            move(std::cos(angle), std::sin(angle));
        }
        move(0, 0);
    }
}

void hid(const char *path, double seconds)
{
    const int file = open(path, O_RDWR | O_NONBLOCK | O_CLOEXEC);
    if (file < 0) {
        std::perror(path);
        std::exit(1);
    }
    timespec start{}, now{};
    clock_gettime(CLOCK_MONOTONIC, &start);
    long reports = 0;
    do {
        // There's room for the next report as soon as the computer has taken the last one.
        pollfd ready{file, POLLOUT, 0};
        poll(&ready, 1, 100);
        // Buttons, the way across and down, and the wheel
        const signed char report[4] = {0, static_cast<signed char>(reports / 500 % 2 == 0 ? 12 : -12), 5, 0};
        if (write(file, report, sizeof report) == sizeof report) {
            ++reports;
        }
        clock_gettime(CLOCK_MONOTONIC, &now);
    } while (static_cast<double>(now.tv_sec - start.tv_sec) + static_cast<double>(now.tv_nsec - start.tv_nsec) / 1e9 < seconds);
    std::printf("%.0f\n", static_cast<double>(reports) / seconds);
    close(file);
}

}

int main(int count, char **arguments)
{
    // The clock of this program has to be better than what it's used to measure.
    sched_param priority{};
    priority.sched_priority = 50;
    sched_setscheduler(0, SCHED_FIFO, &priority);
    std::signal(SIGTERM, [](int) {
        isEnding = 1;
    });

    const std::string what = count > 1 ? arguments[1] : "";
    const auto number = [&](int index, double fallback) {
        return count > index ? std::atof(arguments[index]) : fallback;
    };
    if (what == "mouse") {
        mouse(number(2, 1000), number(3, 5), static_cast<int>(number(4, 0)));
    } else if (what == "clicks") {
        clicks(static_cast<int>(number(2, 20)), static_cast<int>(number(3, 0)));
    } else if (what == "wheel") {
        wheel(static_cast<int>(number(2, 60)), static_cast<int>(number(3, 0)));
    } else if (what == "gamepad") {
        gamepad();
    } else if (what == "hid" && count > 2) {
        hid(arguments[2], number(3, 5));
    } else {
        std::fputs("See the top of fakedevice.cpp.\n", stderr);
        return 2;
    }
    return 0;
}
