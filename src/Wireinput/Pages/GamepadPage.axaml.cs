using Wireinput.Controls;
using Wireinput.Input;
using Wireinput.Measuring;

namespace Wireinput.Pages;

public partial class GamepadPage : TestPage
{
    private readonly RateMeter _rate = new();
    private readonly ClickAnalyzer _clicks = new();
    private readonly StickAnalyzer _left = new(), _right = new();
    private readonly double[] _axes = new double[6];
    private double _farthestLeft, _farthestRight;
    private RateResult _result;

    public GamepadPage()
    {
        InitializeComponent();
        Show(InputEvent.Now);
    }

    public override DeviceKind Kind => DeviceKind.Gamepad;

    public override string Title => IsRunning ? Texts.GamepadMoving : Texts.GamepadReady;

    public override IEnumerable<(string, string)> Details => _result.IsReliable
        ? [(Texts.PollingRate, $"{_result.NominalHz} Hz"), (Texts.Jitter, $"±{_result.JitterUs:0} µs"), (Texts.LongestGap, $"{_result.LongestGapMs:0.0} ms")]
        : [];

    public override IEnumerable<string> Report
    {
        get
        {
            foreach (var (stick, name) in Sticks)
            {
                if (stick.RestingPlaces.Count > 0) yield return $"{name}: {Texts.Drift.ToLower()} {Percent(stick.Drift, 1)} ({stick.RestingPlaces.Count}×), {Texts.DeadZone.ToLower()} {Percent(stick.DeadZone)}";
                if (stick.Coverage >= StickCard.WholeTurn) yield return $"{name}: {Texts.OffCircle.ToLower()} {Percent(stick.CircularityError, 1)}";
            }
            foreach (ClickResult button in _clicks.Results) yield return $"{Texts.GamepadButton(button.Code)}: {button.Presses}, {Texts.Bounced(button.Bounces)}";
            foreach (string line in ReportRate(_result)) yield return line;
        }
    }

    private IEnumerable<(StickAnalyzer Stick, string Name)> Sticks => [(_left, Sentence(Texts.LeftStick)), (_right, Sentence(Texts.RightStick))];

    protected override void Handle(in InputEvent item)
    {
        if (item.Kind == InputEventKind.Button) _clicks.Add(item.Time, item.First, item.Second == 1);
        if (item.Kind != InputEventKind.Axis || item.First >= _axes.Length) return;

        // There's one step more to the left than to the right.
        _axes[item.First] = item.Second < 0 ? item.Second / 32768.0 : item.Second / 32767.0;
        switch ((GamepadAxis)item.First)
        {
            case GamepadAxis.LeftX or GamepadAxis.LeftY:
                _left.Add(item.Time, new StickPoint(_axes[0], _axes[1]));
                break;
            case GamepadAxis.RightX or GamepadAxis.RightY:
                _right.Add(item.Time, new StickPoint(_axes[2], _axes[3]));
                break;
            case GamepadAxis.LeftTrigger:
                _farthestLeft = Math.Max(_farthestLeft, _axes[4]);
                break;
            case GamepadAxis.RightTrigger:
                _farthestRight = Math.Max(_farthestRight, _axes[5]);
                break;
        }
        // Both directions of a stick come in one report, with the same time. The meter counts that once.
        _rate.Add(item.Time, RateMeter.Enough);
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
        _left.Reset();
        _right.Reset();
        _farthestLeft = _farthestRight = 0;
        buttons.Clear();
    }

    protected override void Show(long now)
    {
        if (IsRunning)
        {
            _left.Tick(now);
            _right.Tick(now);
        }
        _result = _rate.Result(now);
        left.Show(_left);
        right.Show(_right);
        leftTrigger.Value = _axes[4];
        rightTrigger.Value = _axes[5];
        tbLeftTrigger.Text = Percent(_farthestLeft);
        tbRightTrigger.Text = Percent(_farthestRight);
        buttons.Show(_clicks.Results, Texts.GamepadButton);
        findings.Show(Findings);
    }

    protected override IEnumerable<Finding> Judge()
    {
        foreach (var (stick, name) in Sticks)
        {
            if (stick.RestingPlaces.Count >= 3)
            {
                yield return stick.Drift < 0.05
                    ? new Finding(FindingLevel.Good, Texts.StickCentred(name, Percent(stick.Drift, 1)))
                    : new Finding(stick.Drift < 0.12 ? FindingLevel.Notice : FindingLevel.Bad, Texts.StickDrifts(name, Percent(stick.Drift, 1), Percent(stick.DeadZone)));
            }
            if (stick.Coverage < StickCard.WholeTurn) continue;
            if (stick.ShortestReach < 0.95) yield return new Finding(FindingLevel.Notice, Texts.StickShort(name, Percent(stick.ShortestReach)));
            else if (stick.CircularityError > 0.15) yield return new Finding(FindingLevel.Notice, Texts.StickNotRound(name, Percent(stick.CircularityError, 1)));
            else yield return new Finding(FindingLevel.Good, Texts.StickRound(name, Percent(stick.CircularityError, 1)));
        }
        foreach (ClickResult button in _clicks.Results.Where(button => button.Bounces > 0))
            yield return new Finding(FindingLevel.Bad, Texts.ButtonBounced(Texts.GamepadButton(button.Code), button.Bounces, $"{button.ShortestGapMs:0.0}"));
        foreach (Finding finding in JudgeRate(_result)) yield return finding;
    }

    /// <summary>"LEFT STICK" as it's written in a sentence.</summary>
    private static string Sentence(string title) => title[0] + title[1..].ToLower();
}
