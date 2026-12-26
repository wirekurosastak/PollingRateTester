using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.TextFormatting;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Wireinput.Controls;
using Wireinput.Input;
using Wireinput.Measuring;
using Wireinput.Pages;

[assembly: AvaloniaTestApplication(typeof(Wireinput.Tests.TestApp))]
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Wireinput.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseSkia().WithInterFont().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

/// <summary>Devices that don't exist, and that do what a test tells them.</summary>
internal sealed class FakeSystem : IInputSystem
{
    public List<InputDevice> Devices { get; } =
    [
        new("mouse", "Example Gaming Mouse", DeviceKind.Mouse) { PromisedHz = 4000, Paths = ["/dev/input/event4"] },
        new("other", "Another Mouse", DeviceKind.Mouse),
        new("keyboard", "Example Keyboard", DeviceKind.Keyboard),
        new("gamepad", "Example Gamepad", DeviceKind.Gamepad),
    ];

    public AccessProblem? Problem { get; set; }
    public FakeSource? Source { get; private set; }
    public string? Opened { get; private set; }

    public event Action? DevicesChanged;

    public IReadOnlyList<InputDevice> FindDevices() => [.. Devices];
    public void Change() => DevicesChanged?.Invoke();

    public Task<IInputSource> OpenAsync(InputDevice device)
    {
        if (Problem is { } problem) return Task.FromException<IInputSource>(new AccessException(problem));
        Opened = device.Id;
        return Task.FromResult<IInputSource>(Source = new FakeSource());
    }
}

internal sealed class FakeSource : IInputSource
{
    public InputQueue Queue { get; } = new();
    public bool IsGone { get; set; }
    public bool IsClosed { get; private set; }
    public bool IsExclusive { get; private set; }
    public void Dispose() => IsClosed = true;

    public bool SetExclusive(bool exclusive)
    {
        IsExclusive = exclusive;
        return true;
    }

    public void Add(long time, InputEventKind kind, int first, int second = 0) => Queue.Add(new InputEvent(time, kind, first, second));

    /// <summary>Moves a mouse in loops for some seconds until now.</summary>
    public void Move(double hertz, double seconds, double missed = 0)
    {
        var random = new Random(1);
        long now = InputEvent.Now;
        for (int i = (int)(hertz * seconds); i >= 0; i--)
        {
            double angle = i / hertz * 9;
            if (random.NextDouble() >= missed)
                Add(now - (long)(i * 1e6 / hertz) + random.Next(-6, 6), InputEventKind.Move, (int)(16 * Math.Cos(angle) + 5 * Math.Cos(angle * 0.37)) | 1, (int)(12 * Math.Sin(angle)) | 2);
        }
    }

    private long _lastClick;

    public void Click(int code, int times, int bounces = 0)
    {
        long time = Math.Max(InputEvent.Now - 30_000_000, _lastClick);
        for (int i = 0; i < times; i++)
        {
            Add(time, InputEventKind.Button, code, 1);
            if (i < bounces)
            {
                Add(time += 40_000, InputEventKind.Button, code);
                Add(time += 6_200, InputEventKind.Button, code, 1);
            }
            Add(time += 60_000, InputEventKind.Button, code);
            time += 150_000;
        }
        _lastClick = time;
    }
}

/// <summary>
/// Opens the whole window without a screen, in both languages. WIREINPUT_PICTURES=&lt;folder&gt; also takes pictures. The ones in
/// docs/images come from here.
/// </summary>
public class WindowTests
{
    private static readonly string? Pictures = Environment.GetEnvironmentVariable("WIREINPUT_PICTURES");
    private readonly FakeSystem _system = new();

    public WindowTests() => Texts.IsHungarian = false;

    private MainWindow Open(bool hungarian = false, double width = 1000, double height = 760)
    {
        Texts.IsHungarian = hungarian;
        CultureInfo.CurrentCulture = new CultureInfo(hungarian ? "hu-HU" : "en-US");
        var window = new MainWindow([_system]) { Width = width, Height = height };
        window.Show();
        window.Activate();
        Settle(window);
        return window;
    }

    /// <summary>Does what the timer of the window does thirty times a second, and draws.</summary>
    private static void Settle(MainWindow window)
    {
        for (int i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.Refresh();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    private static T Find<T>(Window window, string name) where T : Control => window.GetVisualDescendants().OfType<T>().First(control => control.Name == name);

    private static void Press(MainWindow window, string button)
    {
        Button control = Find<Button>(window, button);
        Assert.True(control.IsEffectivelyEnabled && control.IsEffectivelyVisible, $"{button} can't be pressed");
        Point middle = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseDown(middle, MouseButton.Left);
        window.MouseUp(middle, MouseButton.Left);
        Settle(window);
    }

    private static void Go(MainWindow window, string test)
    {
        Find<RadioButton>(window, test).IsChecked = true;
        Settle(window);
    }

    private static string Title(Window window) => Find<TextBlock>(window, "tbTitle").Text!;
    private static string Status(Window window) => Find<TextBlock>(window, "tbStatus").Text!;

    private static string Findings(Window window) => string.Join(" ", window.GetVisualDescendants().OfType<FindingsView>().Where(view => view.IsEffectivelyVisible)
        .SelectMany(view => view.GetVisualDescendants().OfType<TextBlock>()).Select(text => text.Text));

    private static void Picture(Window window, string name)
    {
        CheckThatTextFits(window, name);
        if (Pictures == null) return;
        Directory.CreateDirectory(Pictures);
        window.CaptureRenderedFrame()!.Save(Path.Combine(Pictures, name + ".png"), new PngBitmapEncoderOptions());
    }

    /// <summary>Text that's cut off or that leaves its card is a mistake in every language.</summary>
    private static void CheckThatTextFits(Window window, string where)
    {
        foreach (TextBlock text in window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible && !string.IsNullOrEmpty(text.Text)))
        {
            // What scrolls may be longer than its place.
            if (text.FindAncestorOfType<ScrollViewer>() != null) continue;
            Assert.False(text.TextLayout.TextLines.Any(line => line.HasCollapsed), $"{where}: \"{text.Text}\" is cut off");
            Rect area = new(text.TranslatePoint(default, window)!.Value, text.Bounds.Size);
            Assert.True(new Rect(window.ClientSize).Inflate(1).Contains(area), $"{where}: \"{text.Text}\" is outside at {area}");
            if (text.FindAncestorOfType<Border>() is { } card && card.Classes.Contains("StatCard"))
            {
                Rect frame = new(card.TranslatePoint(default, window)!.Value, card.Bounds.Size);
                Assert.True(frame.Inflate(1).Contains(area), $"{where}: \"{text.Text}\" leaves its card");
            }
        }
    }

    // ── What everybody does ──

    [AvaloniaFact]
    public void The_mouse_test_asks_for_one_thing_after_the_other()
    {
        MainWindow window = Open();
        Assert.Equal("Start, then try everything", Title(window));
        Press(window, "btnStart");
        FakeSource source = _system.Source!;
        void Expect(string title)
        {
            Settle(window);
            Assert.Equal(title, Title(window));
        }

        // Whoever has just clicked Start is still on that button. Another click there would end the test.
        Expect("Move the mouse onto the picture");
        // A click moves the mouse a little, too. That's not enough.
        source.Add(InputEvent.Now, InputEventKind.Move, 3, -2);
        Expect("Move the mouse onto the picture");
        source.Move(1000, 0.2);
        Expect("Press the left button");
        Picture(window, "mouse-asks-en-1000");
        // The order is only a suggestion.
        source.Click(Keys.FirstMouseButton + 1, 1);
        Expect("Press the left button");
        source.Click(Keys.FirstMouseButton, 1);
        Expect("Click the wheel");
        source.Click(Keys.FirstMouseButton + 2, 1);
        Expect("Turn the wheel up");
        source.Add(1_000_000, InputEventKind.Wheel, 3);
        Expect("Turn the wheel down");
        source.Add(9_000_000, InputEventKind.Wheel, -2);
        Expect("Now the side buttons, if it has any");
        source.Click(Keys.FirstMouseButton + 3, 1);
        source.Click(Keys.FirstMouseButton + 4, 1);
        Expect("Everything works");
        Assert.Contains("the wheel and the movement work", Findings(window));
        window.Close();
    }

    [AvaloniaFact]
    public void A_button_that_never_arrives_is_mentioned()
    {
        MainWindow window = Open();
        Press(window, "btnStart");
        _system.Source!.Click(Keys.FirstMouseButton, 2);
        _system.Source.Click(Keys.FirstMouseButton + 1, 2);
        _system.Source.Move(1000, 0.2);
        // The wheel only turns down. A jump the wrong way doesn't show that it could turn up.
        for (int i = 0; i < 60; i++) _system.Source.Add(i * 40_000, InputEventKind.Wheel, i == 30 ? 1 : -1);
        Settle(window);
        Assert.Equal("Click the wheel", Title(window));
        Assert.Contains("Nothing came from: Middle, Wheel ↑", Find<MousePage>(window, "mousePage").Report);
        window.Close();

        window = Open();
        Press(window, "btnStart");
        _system.Source!.Click(Keys.FirstMouseButton, 2);
        Settle(window);
        Press(window, "btnStart");
        Assert.Equal("Not everything was tried", Title(window));
        window.Close();
    }

    [AvaloniaFact]
    public void The_click_on_pause_ends_with_the_test()
    {
        MainWindow window = Open();
        Press(window, "btnStart");
        long time = InputEvent.Now;
        _system.Source!.Add(time - 70_000, InputEventKind.Button, Keys.FirstMouseButton, 1);
        Settle(window);
        // The button is let go, and that's what pauses the test. Nobody has looked into the queue in between.
        _system.Source.Add(time, InputEventKind.Button, Keys.FirstMouseButton);
        Press(window, "btnStart");
        MousePage page = Find<MousePage>(window, "mousePage");
        Assert.Equal((false, 70.0), (page.Buttons.Single().IsDown, (page.LastPress!.Value.Released - page.LastPress.Value.Pressed) / 1000.0));

        // Whatever is still held when a test ends can't be held forever.
        Press(window, "btnStart");
        _system.Source.Add(InputEvent.Now, InputEventKind.Button, Keys.FirstMouseButton + 1, 1);
        Press(window, "btnStart");
        Assert.DoesNotContain(page.Buttons, button => button.IsDown);
        Assert.Null(page.LastPress);
        window.Close();
    }

    [AvaloniaFact]
    public void Buttons_that_send_keys_have_names()
    {
        MainWindow window = Open();
        Press(window, "btnStart");
        foreach (int code in (int[])[30, Keys.F13, Keys.FirstMouseButton + 5]) _system.Source!.Click(code, 2);
        _system.Source!.Add(InputEvent.Now, InputEventKind.WheelSideways, -4);
        Settle(window);
        Assert.Equal(["A: 2, 0 bounced", "F13: 2, 0 bounced", "Button 6: 2, 0 bounced", "Wheel sideways: ← 4   → 0"], Find<MousePage>(window, "mousePage").Report.Take(4));
        Assert.Equal(["A  2", "F13  2", "Button 6  2"], Find<ButtonChips>(window, "others").GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text));
        window.Close();
    }

    [AvaloniaFact]
    public void The_polling_rate_belongs_to_the_same_test()
    {
        MainWindow window = Open();
        Press(window, "btnStart");
        FakeSource source = _system.Source!;
        source.Click(Keys.FirstMouseButton, 3);
        source.Move(1000, 3);
        Go(window, "rbRate");
        Assert.False(source.IsClosed);
        Assert.Equal(("1000 Hz, steady", "Capturing", "1000"), (Title(window), Status(window), Find<StatCard>(window, "average").Value));
        Go(window, "rbMouse");
        Assert.False(source.IsClosed);
        Assert.Equal("Press the right button", Title(window));
        Assert.Contains("Left: 3, 0 bounced", Find<MousePage>(window, "mousePage").Report);
        window.Close();
    }

    [AvaloniaFact]
    public void A_good_mouse_is_measured()
    {
        MainWindow window = Open();
        Go(window, "rbRate");
        Assert.Equal("Start, then move your mouse", Title(window));
        Press(window, "btnStart");
        Assert.Equal(("mouse", "Capturing", "Move your mouse in fast circles"), (_system.Opened, Status(window), Title(window)));

        _system.Source!.Move(1000, 3);
        Settle(window);

        Assert.Equal("1000 Hz, steady", Title(window));
        Assert.Contains("1000 times a second", Findings(window));
        Assert.Contains("allows up to 4000", Findings(window));
        Assert.Equal("1000", Find<StatCard>(window, "average").Value);

        FakeSource source = _system.Source;
        Press(window, "btnStart");
        Assert.True(source.IsClosed);
        Assert.Equal(("Paused", "1000 Hz, steady"), (Status(window), Title(window)));

        Press(window, "btnReset");
        Assert.Equal("Start, then move your mouse", Title(window));
        Assert.Equal(Texts.MoveFast, Findings(window));
        window.Close();
    }

    [AvaloniaFact]
    public void A_worn_mouse_is_found_out()
    {
        MainWindow window = Open();
        Press(window, "btnStart");
        _system.Source!.Move(1000, 3, missed: 0.15);
        _system.Source.Click(Keys.FirstMouseButton, 25, bounces: 3);
        for (int i = 0; i < 60; i++) _system.Source.Add(i * 40_000, InputEventKind.Wheel, i is 20 or 40 ? 1 : -1);
        Settle(window);

        // Everything that's wrong with the mouse is on its first page, and so is a bad rate.
        Assert.Matches(@"Left: bounced 3×, once after only 6[.,]2 ms.*The wheel jumped back 2× in 60 steps.*It's set to 1000 reports a second, but only", Findings(window));
        Go(window, "rbRate");
        Assert.Equal("1000 Hz, but not steady", Title(window));
        Go(window, "rbMouse");
        Press(window, "btnStart");
        Assert.Equal("Worn button: Left", Title(window));
        window.Close();
    }

    [AvaloniaFact]
    public void The_sensitivity_is_measured_with_a_ruler()
    {
        MainWindow window = Open();
        Assert.False(Find<Button>(window, "btnMeasure").IsEnabled);
        Press(window, "btnStart");
        _system.Source!.Add(InputEvent.Now, InputEventKind.Move, 500, 20);
        Press(window, "btnMeasure");
        for (int i = 0; i < 630; i++) _system.Source.Add(InputEvent.Now, InputEventKind.Move, 5);
        Settle(window);
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
        _system.Source.Add(InputEvent.Now, InputEventKind.Move, -900);
        Settle(window);

        // 3150 counts over 10 cm
        Assert.Equal("800", Find<TextBlock>(window, "tbCpi").Text);
        Assert.Contains("800 CPI", Findings(window));
        window.Close();
    }

    [AvaloniaFact]
    public void Keys_light_up_with_the_letters_of_the_own_layout()
    {
        MainWindow window = Open();
        Go(window, "rbKeyboard");
        Press(window, "btnStart");
        Assert.Equal("keyboard", _system.Opened);

        // The Z of a Hungarian keyboard is where Americans have their Y.
        window.KeyPress(Key.Z, RawInputModifiers.None, PhysicalKey.Y, "z");
        _system.Source!.Click(21, 8, bounces: 2);
        _system.Source.Click(30, 60);
        Settle(window);

        Assert.Contains("Z (2×)", Findings(window));
        Assert.Equal(("2", "70", "2"), (Find<StatCard>(window, "keys").Value, Find<StatCard>(window, "presses").Value, Find<StatCard>(window, "bounced").Value));
        window.Close();
    }

    [AvaloniaFact]
    public void The_space_bar_does_not_press_buttons_while_it_is_tested()
    {
        MainWindow window = Open();
        Go(window, "rbKeyboard");
        Press(window, "btnStart");
        Find<Button>(window, "btnStart").Focus();
        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        Settle(window);
        Assert.Equal("Capturing", Status(window));
        window.Close();
    }

    [AvaloniaFact]
    public void Holding_escape_gives_the_keys_back()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux can keep keys.");
        MainWindow window = Open();
        Go(window, "rbKeyboard");
        Press(window, "btnStart");
        CheckBox box = Find<CheckBox>(window, "cbExclusive");
        box.IsChecked = true;
        Assert.True(_system.Source!.IsExclusive);
        _system.Source.Add(InputEvent.Now - 2_100_000, InputEventKind.Button, Keys.Escape, 1);
        Settle(window);
        Assert.False(_system.Source.IsExclusive || box.IsChecked == true);
        window.Close();
    }

    [AvaloniaFact]
    public void A_drifting_stick_is_found()
    {
        MainWindow window = Open();
        Go(window, "rbGamepad");
        Press(window, "btnStart");
        PlayGamepad(_system.Source!);
        Settle(window);
        Assert.Matches(@"Left stick: it comes to rest up to 9[.,]\d % off the middle.*Right stick: it comes back to the middle well", Findings(window));
        window.Close();
    }

    // ── What can go wrong ──

    [AvaloniaFact]
    public void A_closed_password_question_is_no_disaster()
    {
        MainWindow window = Open();
        _system.Problem = AccessProblem.Cancelled;
        Press(window, "btnStart");
        Assert.StartsWith("Not allowed", Status(window));
        _system.Problem = null;
        Press(window, "btnStart");
        Assert.Equal("Capturing", Status(window));
        window.Close();
    }

    [AvaloniaFact]
    public void Without_a_password_question_there_is_a_command()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux asks.");
        MainWindow window = Open();
        _system.Problem = AccessProblem.NeedsCommand;
        Press(window, "btnStart");
        Assert.True(Find<Border>(window, "permission").IsVisible);
        Assert.EndsWith("/dev/input/event4", Find<SelectableTextBlock>(window, "tbCommand").Text);
        Picture(window, "permission-en");
        window.Close();
    }

    [AvaloniaFact]
    public void Unplugging_ends_the_test_and_keeps_the_results()
    {
        MainWindow window = Open();
        Go(window, "rbRate");
        Press(window, "btnStart");
        _system.Source!.Move(1000, 3);
        Settle(window);
        _system.Devices.Clear();
        _system.Source.IsGone = true;
        _system.Change();
        Settle(window);
        Assert.Equal(("The device was unplugged", "Plug in a mouse"), (Status(window), Title(window)));
        Assert.Contains("Reports: 3,001", Find<TextBlock>(window, "tbDetails").Text);
        Assert.False(Find<Button>(window, "btnStart").IsEnabled);
        window.Close();
    }

    [AvaloniaFact]
    public void Another_mouse_can_be_chosen()
    {
        MainWindow window = Open();
        Press(window, "btnStart");
        FakeSource first = _system.Source!;
        Find<ComboBox>(window, "cbDevice").SelectedIndex = 1;
        Settle(window);
        Assert.True(first.IsClosed);
        Press(window, "btnStart");
        Assert.Equal("other", _system.Opened);
        window.Close();
    }

    [AvaloniaFact]
    public void Going_to_another_test_closes_the_device()
    {
        MainWindow window = Open();
        Press(window, "btnStart");
        FakeSource source = _system.Source!;
        Go(window, "rbKeyboard");
        Assert.True(source.IsClosed);
        window.Close();
    }

    [AvaloniaFact]
    public void Lost_reports_are_mentioned()
    {
        MainWindow window = Open();
        Go(window, "rbRate");
        Press(window, "btnStart");
        _system.Source!.Move(1000, 2);
        _system.Source.Add(InputEvent.Now, InputEventKind.Lost, 0);
        Settle(window);
        Assert.Contains("lost some reports 1×", Findings(window));
        Assert.Equal("1000 Hz, steady", Title(window));
        window.Close();
    }

    // ── How it looks ──

    [AvaloniaTheory]
    [InlineData(false, 1000, 760)]
    [InlineData(true, 1000, 760)]
    [InlineData(true, 880, 680)]
    [InlineData(false, 1600, 1000)]
    public void Everything_fits(bool hungarian, double width, double height)
    {
        string where = $"{(hungarian ? "hu" : "en")}-{width}";
        MainWindow window = Open(hungarian, width, height);
        Picture(window, $"mouse-ready-{where}");
        Press(window, "btnStart");
        _system.Source!.Move(1000, 7, missed: 0.004);
        _system.Source.Click(Keys.FirstMouseButton, 25, bounces: 3);
        _system.Source.Click(Keys.FirstMouseButton + 1, 6);
        _system.Source.Click(Keys.FirstMouseButton + 3, 2);
        for (int i = 0; i < 60; i++) _system.Source.Add(i * 40_000, InputEventKind.Wheel, i is 20 or 40 ? 1 : -1);
        _system.Source.Add(InputEvent.Now - 240_000, InputEventKind.Button, Keys.FirstMouseButton + 1, 1);
        Settle(window);
        Picture(window, $"mouse-{where}");
        Go(window, "rbRate");
        // One more moment, so that the picture shows it moving
        _system.Source.Move(1000, 0.35);
        Settle(window);
        Picture(window, $"rate-{where}");

        // The most that can be on the picture: everything bounced, and there are more buttons than usual.
        Go(window, "rbMouse");
        foreach (int code in (int[])[.. Enumerable.Range(Keys.FirstMouseButton, 6), Keys.F13, 30]) _system.Source.Click(code, 150, bounces: 12);
        for (int i = 0; i < 1200; i++) _system.Source.Add(i * 40_000, InputEventKind.Wheel, i % 30 == 20 ? 1 : i < 600 ? -1 : 2);
        _system.Source.Add(InputEvent.Now, InputEventKind.WheelSideways, -14);
        _system.Source.Add(InputEvent.Now, InputEventKind.WheelSideways, 12);
        Settle(window);
        Picture(window, $"mouse-full-{where}");
        Press(window, "btnStart");
        Picture(window, $"mouse-over-{where}");

        Go(window, "rbKeyboard");
        Press(window, "btnStart");
        foreach (int key in (int[])[.. Enumerable.Range(16, 10), .. Enumerable.Range(30, 9), .. Enumerable.Range(44, 7), Keys.LeftShift, Keys.VolumeUp, Keys.PlayPause])
            _system.Source!.Click(key, 2, bounces: key is 18 or 57 ? 1 : 0);
        _system.Source!.Click(32, 12, bounces: 2);
        _system.Source.Add(InputEvent.Now, InputEventKind.Button, 33, 1);
        Settle(window);
        Picture(window, $"keyboard-{where}");

        Go(window, "rbGamepad");
        Press(window, "btnStart");
        PlayGamepad(_system.Source!);
        Settle(window);
        Picture(window, $"gamepad-{where}");
        window.Close();
    }

    /// <summary>
    /// The pictures keep their words from one frame to the next. Avalonia lends memory to its texts, so an update of it could
    /// give the same memory to others.
    /// </summary>
    [AvaloniaFact]
    public void Kept_words_stay_as_they_are()
    {
        MainWindow window = Open();
        byte[] Pixels()
        {
            Settle(window);
            using ILockedFramebuffer picture = window.CaptureRenderedFrame()!.Lock();
            byte[] pixels = new byte[picture.RowBytes * picture.Size.Height];
            Marshal.Copy(picture.Address, pixels, 0, pixels.Length);
            return pixels;
        }
        foreach (string test in (string[])["rbMouse", "rbKeyboard"])
        {
            Go(window, test);
            byte[] before = Pixels();
            for (int i = 0; i < 3000; i++) new TextLayout($"{i} other words", Typeface.Default, 13, Brushes.White).Dispose();
            GC.Collect();
            Assert.Equal(before, Pixels());
        }
        window.Close();
    }

    /// <summary>A title that needs a second line pushes everything below it down, in the middle of a test.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Titles_fit_on_one_line_in_the_smallest_window(bool hungarian)
    {
        MainWindow window = Open(hungarian, 880, 680);
        TextBlock title = Find<TextBlock>(window, "tbTitle");
        string longest = Texts.MouseButton(Keys.FirstMouseButton + 2);
        string[] titles =
        [
            Texts.MouseReady, Texts.RateReady, Texts.RateMoving, Texts.KeyboardReady, Texts.KeyboardMoving, Texts.GamepadReady, Texts.GamepadMoving,
            Texts.NoMouse, Texts.NoKeyboard, Texts.NoGamepad, .. Enum.GetValues<MousePart>().Select(Texts.Try), Texts.EverythingWorks, Texts.NotAllTried,
            Texts.WornWheel, Texts.WornButtons([longest, longest]), Texts.WornButtons([longest, longest, longest, longest]), Texts.RateTitle(8000, false),
        ];
        foreach (string text in titles)
        {
            title.Text = text;
            Dispatcher.UIThread.RunJobs();
            Assert.True(title.TextLayout.TextLines.Count == 1, $"\"{text}\" needs a second line");
        }
        window.Close();
    }

    /// <summary>A left stick that rests 10 % off the middle, a good right one, a pulled trigger and some buttons.</summary>
    private static void PlayGamepad(FakeSource source)
    {
        long time = InputEvent.Now - 20_000_000;
        for (int stick = 0; stick < 2; stick++)
        {
            void Move(double x, double y)
            {
                time += 4000;
                source.Add(time, InputEventKind.Axis, stick * 2, (int)(x * 32767));
                source.Add(time, InputEventKind.Axis, stick * 2 + 1, (int)(y * 32767));
            }
            for (int i = 0; i < 4; i++)
            {
                for (double r = 0.1; r <= 1; r += 0.1) Move(r * Math.Cos(i), r * Math.Sin(i));
                for (double r = 0.8; r > 0; r -= 0.2) Move(r * Math.Cos(i), r * Math.Sin(i));
                Move(stick == 0 ? 0.08 : 0.008, stick == 0 ? 0.05 + i * 0.003 : 0);
                time += 450_000;
            }
            for (int i = 0; i <= 720; i++) Move(Math.Cos(i * Math.PI / 360) * (1 + 0.03 * Math.Sin(i / 40.0)), Math.Sin(i * Math.PI / 360));
            Move(0.01, 0.01);
        }
        source.Add(time, InputEventKind.Axis, (int)GamepadAxis.LeftTrigger, 32767);
        source.Add(time, InputEventKind.Axis, (int)GamepadAxis.LeftTrigger, 14000);
        foreach (int button in (int[])[0, 1, 2, 9, 11]) source.Click(button, 3);
    }
}
