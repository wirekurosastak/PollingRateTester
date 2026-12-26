using Avalonia.Interactivity;
using Wireinput.Controls;
using Wireinput.Input;
using Wireinput.Measuring;

namespace Wireinput.Pages;

/// <summary>
/// One test with two views: what the mouse reports, and how often. Both are measured all the time, so nobody has to begin
/// again to see the other one.
/// </summary>
public partial class MousePage : TestPage
{
    private const int GraphPoints = 120, GraphStep = 60_000;

    /// <summary>In counts. A click also moves the mouse a little, and that doesn't show that the sensor works.</summary>
    private const int RealMovement = 200;

    /// <summary>Good parts are only called good after so much use.</summary>
    private const int EnoughClicks = 20, EnoughSteps = 50;

    private readonly RateMeter _rate = new();
    private readonly ClickAnalyzer _clicks = new();
    private readonly WheelAnalyzer _wheel = new();
    private readonly Trail _trail = new();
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

    /// <summary>Whether it shows how often the mouse reports, and not what.</summary>
    public bool ShowsRate
    {
        get => rateView.IsVisible;
        set => inputView.IsVisible = !(rateView.IsVisible = value);
    }

    public override string Title
    {
        get
        {
            if (ShowsRate) return _result.IsReliable ? Texts.RateTitle(_result.NominalHz, _result.OnTime >= 0.97) : IsRunning ? Texts.RateMoving : Texts.RateReady;
            if (IsRunning && Next is { } next) return Texts.Try(next);
            List<string> worn = [.. _clicks.Results.Where(button => button.Bounces > 0).OrderByDescending(button => button.Bounces).Select(button => MouseView.NameOf(button.Code))];
            if (worn.Count > 0) return Texts.WornButtons(worn);
            if (_wheel.WrongWay > 0) return Texts.WornWheel;
            return !Missing.Any() ? Texts.EverythingWorks : HasBegun ? Texts.NotAllTried : Texts.MouseReady;
        }
    }

    public override IEnumerable<(string, string)> Details => ShowsRate
        ? [
            (Texts.Samples, _reports.ToString("N0")),
            (Texts.Jitter, _result.IsReliable ? $"±{_result.JitterUs:0} µs" : "—"),
            (Texts.LongestGap, _result.IsReliable ? $"{_result.LongestGapMs:0.0} ms" : "—"),
        ]
        : _result.IsReliable ? [(Texts.PollingRate, $"{_result.NominalHz} Hz")] : [];

    public override IEnumerable<string> Report
    {
        get
        {
            foreach (ClickResult button in _clicks.Results) yield return $"{MouseView.NameOf(button.Code)}: {button.Presses}, {Texts.Bounced(button.Bounces)}";
            if (_wheel.Up + _wheel.Down > 0) yield return $"{Texts.Wheel}: {Texts.WheelSteps(_wheel.Up, _wheel.Down)}, {Texts.WrongWay(_wheel.WrongWay)}";
            if (_wheel.Left + _wheel.Right > 0) yield return $"{Texts.WheelSideways}: {Texts.WheelStepsSideways(_wheel.Left, _wheel.Right)}";
            if (HasBegun && Missing.Any()) yield return Texts.NothingCameFrom(string.Join(", ", Missing.Select(Texts.NameOf)));
            if (_measuredCpi > 0) yield return $"{_measuredCpi:0} CPI";
            foreach (string line in ReportRate(_result)) yield return line;
        }
    }

    internal IEnumerable<ClickResult> Buttons => _clicks.Results;
    internal Press? LastPress => _clicks.Last;

    private bool HasBegun => _reports > 0 || _clicks.Presses > 0 || _wheel.Up + _wheel.Down > 0;

    /// <summary>What every mouse has, and what hasn't arrived from this one.</summary>
    private IEnumerable<MousePart> Missing
    {
        get
        {
            var used = _clicks.Results.Select(button => button.Code - Keys.FirstMouseButton).ToHashSet();
            if (_trail.Distance < RealMovement) yield return MousePart.Movement;
            if (!used.Contains(0)) yield return MousePart.Left;
            if (!used.Contains(1)) yield return MousePart.Right;
            if (!used.Contains(2)) yield return MousePart.Middle;
            if (!_wheel.WorksUp) yield return MousePart.WheelUp;
            if (!_wheel.WorksDown) yield return MousePart.WheelDown;
        }
    }

    /// <summary>What to try next. Null when there's nothing left.</summary>
    private MousePart? Next
    {
        get
        {
            foreach (MousePart part in Missing) return part;
            return _clicks.Results.Count(button => button.Code is Keys.FirstMouseButton + 3 or Keys.FirstMouseButton + 4) < 2 ? MousePart.Sides : null;
        }
    }

    protected override void Handle(in InputEvent item)
    {
        switch (item.Kind)
        {
            case InputEventKind.Move:
                _reports++;
                _rate.Add(item.Time, Math.Abs(item.First) + Math.Abs(item.Second));
                _trail.Add(item.Time, item.First, item.Second);
                _cpi.Add(item.First, item.Second);
                break;
            case InputEventKind.Wheel:
                _wheel.Add(item.Time, item.First);
                break;
            case InputEventKind.WheelSideways:
                _wheel.AddSideways(item.First);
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
        _trail.Reset();
        _max = _min = _measuredCpi = 0;
        _reports = 0;
        _isMeasuringCpi = false;
        others.Clear();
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
        if (ShowsRate) ShowRate(now);
        else ShowInput(now);
    }

    private void ShowInput(long now)
    {
        var used = _clicks.Results.ToDictionary(button => button.Code);
        view.Show(used, _wheel, _clicks.Last, IsRunning ? Next : null, now);
        others.Show(used.Values.Where(button => button.Code is < Keys.FirstMouseButton or >= Keys.FirstMouseButton + 5), MouseView.NameOf);
        trail.Show(_trail);

        double cpi = _isMeasuringCpi ? _cpi.Result(Millimetres) : _measuredCpi;
        tbCpi.Text = cpi > 0 ? $"{cpi:0}" : "–";
        tbCpi.Opacity = cpi > 0 ? 1 : 0.4;
        tbCpiHelp.Text = _isMeasuringCpi ? Texts.CpiMoving : Texts.CpiHelp;
        btnMeasure.Content = _isMeasuringCpi ? Texts.Done : Texts.Measure;
        btnMeasure.IsEnabled = IsRunning;

        // How often it reports has its own view. It's only worth mentioning here when something is wrong with it.
        inputFindings.Show(Sort([.. JudgeInput(), .. JudgeRate(_result).Where(finding => finding.Level > FindingLevel.Good)]));
    }

    private void ShowRate(long now)
    {
        current.Value = _result.CurrentHz > 0 ? $"{_result.CurrentHz:0}" : "";
        current.Sub = _result.NominalHz > 0 ? $"≈ {_result.NominalHz} Hz" : Texts.PollingRate.ToLower();
        average.Value = _result.AverageHz > 0 ? $"{_result.AverageHz:0}" : "";
        max.Value = _max > 0 ? $"{_max:0}" : "";
        min.Value = _min > 0 ? $"{_min:0}" : "";
        onTime.Value = _result.IsReliable ? $"{Math.Floor(_result.OnTime * 1000) / 10:0.0}" : "";
        onTime.Colour = !_result.IsReliable ? Palette.Ink : _result.OnTime >= 0.97 ? Palette.Green : _result.OnTime >= 0.9 ? Palette.Orange : Palette.Red;

        graph.Show(_rate.Recent(now, GraphPoints, GraphStep));
        histogram.Show(_rate.Histogram(), _result.NominalHz);
        rateFindings.Show(Sort(JudgeSpeed()));
    }

    protected override IEnumerable<Finding> Judge() => [.. JudgeInput(), .. JudgeSpeed()];

    private IEnumerable<Finding> JudgeInput()
    {
        foreach (ClickResult button in _clicks.Results.Where(button => button.Bounces > 0))
            yield return new Finding(FindingLevel.Bad, Texts.ButtonBounced(MouseView.NameOf(button.Code), button.Bounces, $"{button.ShortestGapMs:0.0}"));

        int steps = _wheel.Up + _wheel.Down;
        if (_wheel.WrongWay > 0) yield return new Finding(_wheel.WrongWay * 50 > steps ? FindingLevel.Bad : FindingLevel.Notice, Texts.WheelJumped(_wheel.WrongWay, steps));

        bool isComplete = !Missing.Any();
        if (isComplete) yield return new Finding(FindingLevel.Good, Texts.AllArrives);
        if (_clicks is { Bounces: 0, Presses: >= EnoughClicks }) yield return new Finding(FindingLevel.Good, Texts.NoButtonBounced(_clicks.Presses));
        if (_wheel.WrongWay == 0 && steps >= EnoughSteps) yield return new Finding(FindingLevel.Good, Texts.WheelGood(steps));
        if (_measuredCpi > 0) yield return new Finding(FindingLevel.Good, Texts.SensitivityResult((int)Math.Round(_measuredCpi)));

        if (!isComplete) yield return new Finding(FindingLevel.Tip, Texts.HowToRead);
        else if (_clicks.Presses < EnoughClicks || steps < EnoughSteps) yield return new Finding(FindingLevel.Tip, Texts.TestLonger);
    }

    private IEnumerable<Finding> JudgeSpeed()
    {
        foreach (Finding finding in JudgeRate(_result)) yield return finding;
        if (_result.IsReliable && PromisedHz >= _result.NominalHz * 2) yield return new Finding(FindingLevel.Notice, Texts.CouldBeFaster(PromisedHz));
        if (!_result.IsReliable) yield return new Finding(FindingLevel.Tip, Texts.MoveFast);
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
