using Avalonia.Interactivity;
using Wireinput.Controls;
using Wireinput.Input;
using Wireinput.Measuring;

namespace Wireinput.Pages;

public partial class MousePage : TestPage
{
    private const int GraphPoints = 120, GraphStep = 60_000;

    private readonly RateMeter _rate = new();
    private readonly ClickAnalyzer _clicks = new();
    private readonly WheelAnalyzer _wheel = new();
    private readonly CpiMeter _cpi = new();
    private RateResult _result;
    private double _max, _min;
    private long _reports;
    private bool _isMeasuringCpi;
    private double _measuredCpi;

    public MousePage()
    {
        InitializeComponent();
        Show(InputEvent.Now);
    }

    public override DeviceKind Kind => DeviceKind.Mouse;

    /// <summary>The rate that the USB connection of the mouse allows, or 0.</summary>
    public int PromisedHz { get; set; }

    public override string Title =>
        _result.IsReliable ? Texts.RateTitle(_result.NominalHz, _result.OnTime >= 0.97) : IsRunning ? Texts.MouseMoving : Texts.MouseReady;

    public override IEnumerable<(string, string)> Details =>
    [
        (Texts.Samples, _reports.ToString("N0")),
        (Texts.Jitter, _result.IsReliable ? $"±{_result.JitterUs:0} µs" : "—"),
        (Texts.LongestGap, _result.IsReliable ? $"{_result.LongestGapMs:0.0} ms" : "—"),
    ];

    public override IEnumerable<string> Report
    {
        get
        {
            foreach (string line in ReportRate(_result)) yield return line;
            foreach (ClickResult button in _clicks.Results) yield return $"{Texts.MouseButton(button.Code)}: {button.Presses}, {Texts.Bounced(button.Bounces)}";
            if (_wheel.Up + _wheel.Down > 0) yield return $"{Texts.Wheel}: {Texts.WheelSteps(_wheel.Up, _wheel.Down)}, {Texts.WrongWay(_wheel.WrongWay)}";
            if (_measuredCpi > 0) yield return $"{_measuredCpi:0} CPI";
        }
    }

    protected override void Handle(in InputEvent item)
    {
        switch (item.Kind)
        {
            case InputEventKind.Move:
                _reports++;
                _rate.Add(item.Time, Math.Abs(item.First) + Math.Abs(item.Second));
                _cpi.Add(item.First, item.Second);
                break;
            case InputEventKind.Wheel:
                _wheel.Add(item.Time, item.First);
                break;
            case InputEventKind.Button:
                _clicks.Add(item.Time, item.First, item.Second == 1);
                break;
        }
    }

    protected override void Interrupt()
    {
        _rate.Interrupt();
        _clicks.Interrupt();
    }

    protected override void Clear()
    {
        _rate.Reset();
        _clicks.Reset();
        _wheel.Reset();
        _max = _min = _measuredCpi = 0;
        _reports = 0;
        _isMeasuringCpi = false;
        buttons.Clear();
    }

    protected override void Show(long now)
    {
        _result = _rate.Result(now);
        // The first moments after a rest say nothing about the highest and the lowest rate.
        if (_result is { IsReliable: true, CurrentHz: > 0 })
        {
            _max = Math.Max(_max, _result.CurrentHz);
            _min = _min == 0 ? _result.CurrentHz : Math.Min(_min, _result.CurrentHz);
        }

        current.Value = _result.CurrentHz > 0 ? $"{_result.CurrentHz:0}" : "";
        current.Sub = _result.NominalHz > 0 ? $"≈ {_result.NominalHz} Hz" : Texts.PollingRate;
        average.Value = _result.AverageHz > 0 ? $"{_result.AverageHz:0}" : "";
        max.Value = _max > 0 ? $"{_max:0}" : "";
        min.Value = _min > 0 ? $"{_min:0}" : "";
        onTime.Value = _result.IsReliable ? $"{Math.Floor(_result.OnTime * 1000) / 10:0.0}" : "";
        onTime.Colour = !_result.IsReliable ? Palette.Ink : _result.OnTime >= 0.97 ? Palette.Green : _result.OnTime >= 0.9 ? Palette.Orange : Palette.Red;

        graph.Show(_rate.Recent(now, GraphPoints, GraphStep));
        histogram.Show(_rate.Histogram(), _result.NominalHz);

        // The five usual buttons are there from the beginning, so that nobody forgets one.
        var used = _clicks.Results.ToDictionary(button => button.Code);
        buttons.Show(Enumerable.Range(Keys.FirstMouseButton, 5).Union(used.Keys).Select(code => used.GetValueOrDefault(code, new ClickResult(code, false, 0, 0, null))), Texts.MouseButton);
        tbWheel.Text = Texts.WheelSteps(_wheel.Up, _wheel.Down);
        tbWrongWay.Text = _wheel.WrongWay > 0 ? Texts.WrongWay(_wheel.WrongWay) : "";

        double cpi = _isMeasuringCpi ? _cpi.Result(Millimetres) : _measuredCpi;
        tbCpi.Text = cpi > 0 ? $"{cpi:0}" : "—";
        tbCpiHelp.Text = _isMeasuringCpi ? Texts.CpiMoving : Texts.CpiHelp;
        btnMeasure.Content = _isMeasuringCpi ? Texts.Done : Texts.Measure;
        btnMeasure.IsEnabled = IsRunning;

        findings.Show(Findings);
    }

    protected override IEnumerable<Finding> Judge()
    {
        foreach (Finding finding in JudgeRate(_result)) yield return finding;
        if (_result.IsReliable && PromisedHz >= _result.NominalHz * 2) yield return new Finding(FindingLevel.Notice, Texts.CouldBeFaster(PromisedHz));

        foreach (ClickResult button in _clicks.Results.Where(button => button.Bounces > 0))
            yield return new Finding(FindingLevel.Bad, Texts.ButtonBounced(Texts.MouseButton(button.Code), button.Bounces, $"{button.ShortestGapMs:0.0}"));
        if (_clicks is { Bounces: 0, Presses: >= 20 }) yield return new Finding(FindingLevel.Good, Texts.NoButtonBounced(_clicks.Presses));

        int steps = _wheel.Up + _wheel.Down;
        if (_wheel.WrongWay > 0) yield return new Finding(_wheel.WrongWay * 50 > steps ? FindingLevel.Bad : FindingLevel.Notice, Texts.WheelJumped(_wheel.WrongWay, steps));
        else if (steps >= 50) yield return new Finding(FindingLevel.Good, Texts.WheelGood(steps));

        if (_measuredCpi > 0) yield return new Finding(FindingLevel.Good, Texts.SensitivityResult((int)Math.Round(_measuredCpi)));
    }

    private double Millimetres => (double)(distance.Value ?? 10) * 10;

    /// <summary>The button starts it, and Enter ends it: going back to the button would move the mouse.</summary>
    public bool EndMeasuringCpi()
    {
        if (!_isMeasuringCpi) return false;
        Refresh();
        _measuredCpi = _cpi.Result(Millimetres);
        _isMeasuringCpi = false;
        return true;
    }

    private void BtnMeasure_Click(object? sender, RoutedEventArgs e)
    {
        if (EndMeasuringCpi()) return;
        Refresh();
        _cpi.Start();
        _isMeasuringCpi = true;
    }
}
