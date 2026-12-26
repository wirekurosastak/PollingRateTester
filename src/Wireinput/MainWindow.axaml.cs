using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Wireinput.Controls;
using Wireinput.Input;
using Wireinput.Input.Linux;
using Wireinput.Pages;

namespace Wireinput;

public partial class MainWindow : Window
{
    private readonly IInputSystem[] _systems;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly Dictionary<DeviceKind, InputDevice> _chosen = [];
    private IReadOnlyList<InputDevice> _devices = [];
    private TestPage _page;
    private bool _isListing;

    // A message that stays in the status bar until something else happens
    private string? _message;

    // ──────────────────────────────────────────────────────────────
    //  Init
    // ──────────────────────────────────────────────────────────────
    public MainWindow() : this(InputSystems.All)
    {
    }

    internal MainWindow(IInputSystem[] systems)
    {
        _systems = systems;
        InitializeComponent();
        _page = mousePage;

        foreach (IInputSystem system in systems)
            system.DevicesChanged += () => Dispatcher.UIThread.Post(FindDevices);
        _timer.Tick += (_, _) => Refresh();

        // While a keyboard is tested, its keys shouldn't press the buttons of this window.
        AddHandler(KeyDownEvent, Window_KeyDown, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, (_, e) => e.Handled |= keyboardPage.IsRunning, RoutingStrategies.Tunnel);
        AddHandler(TextInputEvent, (_, e) => e.Handled |= keyboardPage.IsRunning, RoutingStrategies.Tunnel);

        Opened += (_, _) =>
        {
            FindDevices();
            _timer.Start();
        };
        Closed += (_, _) =>
        {
            _timer.Stop();
            _page.End();
        };
        Refresh();
    }

    // ──────────────────────────────────────────────────────────────
    //  Devices
    // ──────────────────────────────────────────────────────────────
    private void FindDevices()
    {
        _devices = [.. _systems.SelectMany(system => system.FindDevices())];
        ShowDevices();
    }

    private InputDevice? Device => _devices.FirstOrDefault(device => device == _chosen.GetValueOrDefault(_page.Kind)) ?? _devices.FirstOrDefault(device => device.Kind == _page.Kind);

    private void ShowDevices()
    {
        _isListing = true;
        var fitting = _devices.Where(device => device.Kind == _page.Kind).ToList();
        var names = fitting.Select(device => device.PromisedHz > 0 ? $"{device.Name}  ·  {Texts.UpTo(device.PromisedHz)}" : device.Name).ToList();
        cbDevice.ItemsSource = names;
        cbDevice.SelectedIndex = Device == null ? -1 : fitting.IndexOf(Device);
        cbDevice.IsVisible = fitting.Count > 1;
        tbDevice.IsVisible = fitting.Count == 1;
        tbDevice.Text = names.FirstOrDefault();
        _isListing = false;
        Refresh();
    }

    private void CbDevice_Changed(object? sender, SelectionChangedEventArgs e)
    {
        if (_isListing || cbDevice.SelectedIndex < 0) return;
        InputDevice device = _devices.Where(device => device.Kind == _page.Kind).ElementAt(cbDevice.SelectedIndex);
        if (device == Device) return;
        _chosen[_page.Kind] = device;
        _page.End();
        _page.Reset();
        Refresh();
    }

    // ──────────────────────────────────────────────────────────────
    //  UI refresh
    // ──────────────────────────────────────────────────────────────
    internal void Refresh()
    {
        keyboardPage.IsListening = IsActive;
        if (!_page.Refresh())
        {
            _page.End();
            _message = Texts.Gone;
        }

        bool isRunning = _page.IsRunning;
        tbTitle.Text = Device != null ? _page.Title : _page.Kind switch
        {
            DeviceKind.Mouse => Texts.NoMouse,
            DeviceKind.Keyboard => Texts.NoKeyboard,
            _ => Texts.NoGamepad,
        };
        if (_page.DeviceName is { } name) tbDevice.Text = name;
        btnStart.Content = isRunning ? Texts.Pause : Texts.Start;
        btnStart.IsEnabled = isRunning || Device != null;

        // Windows sends nothing to a window in the background, and a keyboard is nobody's business there.
        bool isAway = isRunning && !IsActive && (OperatingSystem.IsWindows() || _page == keyboardPage) && _page != gamepadPage;
        SetStatus(isRunning && !isAway, isAway ? Texts.NotInFront : isRunning ? Texts.Capturing : _message ?? Texts.Waiting);
        tbDetails.Text = string.Join("     ", _page.Details.Select(detail => $"{detail.Label}: {detail.Value}"));
    }

    private void SetStatus(bool active, string message)
    {
        tbStatus.Text = message;
        tbStatus.Foreground = statusDot.Fill = active ? Palette.Green : Palette.Faint;
    }

    // ──────────────────────────────────────────────────────────────
    //  Controls
    // ──────────────────────────────────────────────────────────────
    private void Test_Changed(object? sender, RoutedEventArgs e)
    {
        // The first change comes while the window is still being made. Later there are always two: one test goes, the other comes.
        if (gamepadPage == null || sender is not RadioButton { IsChecked: true } chosen) return;
        TestPage page = chosen == rbKeyboard ? keyboardPage : chosen == rbGamepad ? gamepadPage : mousePage;
        mousePage.ShowsRate = chosen == rbRate;
        if (page != _page)
        {
            _page.End();
            _page.IsVisible = false;
            _page = page;
            _page.IsVisible = true;
            _message = null;
        }
        ShowDevices();
    }

    private async void BtnStart_Click(object? sender, RoutedEventArgs e)
    {
        if (_page.IsRunning)
        {
            _page.End();
            _message = Texts.Paused;
            return;
        }
        if (Device is not { } device) return;

        TestPage page = _page;
        _message = Texts.AskingPermission;
        btnStart.IsEnabled = false;
        try
        {
            IInputSource source = await _systems.First(system => system.FindDevices().Contains(device)).OpenAsync(device);
            _message = null;
            // Somebody may have gone to another test while the password question was open.
            if (page != _page) source.Dispose();
            else page.Begin(source);
            mousePage.PromisedHz = device.PromisedHz;
        }
        catch (AccessException error)
        {
            _message = error.Problem == AccessProblem.Cancelled ? Texts.NotAllowed : Texts.CannotOpen(error.Message);
            if (error.Problem == AccessProblem.NeedsCommand)
            {
                tbCommand.Text = DeviceOpener.GrantCommand(device.Paths);
                permission.IsVisible = true;
                _message = Texts.Waiting;
            }
        }
        Refresh();
    }

    private void BtnReset_Click(object? sender, RoutedEventArgs e)
    {
        _message = null;
        _page.Reset();
        Refresh();
    }

    private async void BtnCopy_Click(object? sender, RoutedEventArgs e)
    {
        string name = _page.DeviceName ?? Device?.Name ?? "Wireinput";
        await CopyAsync(string.Join(Environment.NewLine, [name, .. _page.Report, "", .. _page.Findings.Where(finding => finding.Level > FindingLevel.Tip).Select(finding => "- " + finding.Text)]));
    }

    private async void BtnCopyCommand_Click(object? sender, RoutedEventArgs e)
    {
        await CopyAsync(tbCommand.Text ?? "");
        permission.IsVisible = false;
    }

    private void BtnClosePermission_Click(object? sender, RoutedEventArgs e) => permission.IsVisible = false;

    private async Task CopyAsync(string text)
    {
        if (Clipboard is not { } clipboard) return;
        await clipboard.SetTextAsync(text);
        _message = Texts.Copied;
    }

    private void Window_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && mousePage.EndMeasuringCpi()) e.Handled = true;
        if (!keyboardPage.IsRunning) return;
        e.Handled = true;
        // The window knows what a key writes in the user's own layout, so the picture learns it from here.
        if (e.KeyModifiers == KeyModifiers.None && PhysicalKeys.CodeOf(e.PhysicalKey) is var code and > 0 && e.KeySymbol is { Length: 1 } symbol && !char.IsControl(symbol[0]) && symbol != " ")
            keyboardPage.Learn(code, symbol.ToUpper());
    }
}
