// Moves the mouse, clicks and types with exact timing, so that the lab can compare it with what Wireinput measures.
//
//   play move <hertz> <seconds>
//   play clicks <presses> <bounces>     some clicks bounce after 7 ms
//   play buttons <number> ...           each one once, by the numbers of X11: 2 middle, 3 right, 6 and 7 tilt, 8 back, 9 forward
//   play wheel <steps>                  down, with a single step up in the middle
//   play keys <keysym> ...              one after the other, by the names of X11

#include <X11/Xlib.h>
#include <X11/extensions/XTest.h>

#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>

static struct timespec next;
static Display *display;

// Waits until exactly this long after the last time, however long the work in between took.
static void wait_for(double microseconds)
{
    XFlush(display);
    next.tv_nsec += (long)(microseconds * 1000);
    while (next.tv_nsec >= 1000000000) {
        next.tv_nsec -= 1000000000;
        next.tv_sec++;
    }
    clock_nanosleep(CLOCK_MONOTONIC, TIMER_ABSTIME, &next, NULL);
}

static void press(int button, double hold, double wait)
{
    XTestFakeButtonEvent(display, button, True, 0);
    wait_for(hold);
    XTestFakeButtonEvent(display, button, False, 0);
    wait_for(wait);
}

int main(int count, char **arguments)
{
    display = XOpenDisplay(NULL);
    if (!display || count < 3) {
        fputs("See the top of play.c.\n", stderr);
        return 2;
    }
    clock_gettime(CLOCK_MONOTONIC, &next);
    const char *what = arguments[1];
    if (!strcmp(what, "move")) {
        const double hertz = atof(arguments[2]);
        for (int i = 0; i < hertz * atof(arguments[3]); i++) {
            wait_for(1e6 / hertz);
            const int way = i / 40 % 2 ? 7 : -7;
            XTestFakeRelativeMotionEvent(display, way, way, 0);
        }
    } else if (!strcmp(what, "clicks")) {
        for (int i = 0; i < atoi(arguments[2]); i++) {
            if (i < atoi(arguments[3])) {
                press(1, 40000, 7000);
            }
            press(1, 40000, 90000);
        }
    } else if (!strcmp(what, "buttons")) {
        for (int i = 2; i < count; i++) {
            press(atoi(arguments[i]), 40000, 60000);
        }
    } else if (!strcmp(what, "wheel")) {
        for (int i = 0; i < atoi(arguments[2]); i++) {
            press(i == atoi(arguments[2]) / 2 ? 4 : 5, 2000, 28000);
        }
    } else if (!strcmp(what, "keys")) {
        for (int i = 2; i < count; i++) {
            const KeyCode key = XKeysymToKeycode(display, XStringToKeysym(arguments[i]));
            XTestFakeKeyEvent(display, key, True, 0);
            wait_for(40000);
            XTestFakeKeyEvent(display, key, False, 0);
            wait_for(50000);
        }
    }
    XSync(display, False);
    return 0;
}
