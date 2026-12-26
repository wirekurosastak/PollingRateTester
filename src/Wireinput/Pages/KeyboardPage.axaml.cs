using Avalonia.Interactivity;
using Wireinput.Controls;
using Wireinput.Input;
using Wireinput.Measuring;

namespace Wireinput.Pages;

public partial class KeyboardPage : TestPage
{
    private const long HoldToRelease = 2_000_000;

    private readonly ClickAnalyzer _clicks = new();
    private long? _escapeSince;

    public KeyboardPage()
    {
        InitializeComponent();
        Show(InputEvent.Now);
    }

    public override DeviceKind Kind => DeviceKind.Keyboard;

    /// <summary>
    /// Whether this window has the keys. What's typed into other windows is none of our business, even while a test runs.
    /// </summary>
    public bool IsListening { get; set; } = true;

    public override string Title => IsRunning ? Texts.KeyboardMoving : Texts.KeyboardReady;

    public override IEnumerable<(string, string)> Details => [];

    public override IEnumerable<string> Report
    {
        get
        {
            yield return $"{Texts.KeysTested.ToLower()}: {_clicks.Results.Count()}, {Texts.MostHeld}: {_clicks.MostAtOnce}, {Texts.Bounced(_clicks.Bounces)}";
            if (_clicks.Bounces > 0) yield return BouncingKeys;
        }
    }

    /// <summary>The window got the same key, and knows what it writes in the user's own layout.</summary>
    public void Learn(int code, string label) => view.Learn(code, label);

    public override void Begin(IInputSource source)
    {
        base.Begin(source);
        cbExclusive.IsVisible = OperatingSystem.IsLinux();
    }

    public override void End()
    {
        // Closing the device gives the keys back.
        base.End();
        cbExclusive.IsChecked = false;
        cbExclusive.IsVisible = false;
    }

    protected override void Handle(in InputEvent item)
    {
        if (item.Kind != InputEventKind.Button || !IsListening) return;
        _clicks.Add(item.Time, item.First, item.Second == 1);
        if (item.First == Keys.Escape) _escapeSince = item.Second == 1 ? item.Time : null;
    }

    protected override void Interrupt() => _clicks.Interrupt();

    protected override void Clear() => _clicks.Reset();

    protected override void Show(long now)
    {
        if (cbExclusive.IsChecked == true && (!IsListening || now - _escapeSince > HoldToRelease)) cbExclusive.IsChecked = false;

        view.Show(_clicks.Results);
        keys.Value = $"{_clicks.Results.Count()}";
        presses.Value = $"{_clicks.Presses}";
        atOnce.Value = $"{_clicks.MostAtOnce}";
        bounced.Value = $"{_clicks.Bounces}";
        bounced.Colour = _clicks.Bounces > 0 ? Palette.Red : Palette.Ink;
        string others = string.Join(", ", view.Others);
        tbOthers.IsVisible = others.Length > 0;
        tbOthers.Text = Texts.OtherKeys(others);
        findings.Show(Findings);
    }

    protected override IEnumerable<Finding> Judge()
    {
        if (_clicks.Bounces > 0) yield return new Finding(FindingLevel.Bad, Texts.KeysBounced(BouncingKeys));
        else if (_clicks.Presses >= 60) yield return new Finding(FindingLevel.Good, Texts.NoKeyBounced(_clicks.Presses));
        if (_clicks.MostAtOnce >= 7) yield return new Finding(FindingLevel.Good, Texts.ManyAtOnce(_clicks.MostAtOnce));
    }

    private string BouncingKeys => string.Join(", ",
        _clicks.Results.Where(key => key.Bounces > 0).OrderByDescending(key => key.Bounces).Select(key => $"{view.NameOf(key.Code)} ({key.Bounces}×)"));

    private void CbExclusive_Changed(object? sender, RoutedEventArgs e)
    {
        if (Source?.SetExclusive(cbExclusive.IsChecked == true) == false) cbExclusive.IsChecked = false;
    }
}
