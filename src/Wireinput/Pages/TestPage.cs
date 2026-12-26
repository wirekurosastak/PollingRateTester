using System.Globalization;
using Avalonia.Controls;
using Wireinput.Controls;
using Wireinput.Input;
using Wireinput.Measuring;

namespace Wireinput.Pages;

/// <summary>What the three tests have in common: a device, what it reports, and what that means.</summary>
public abstract class TestPage : UserControl
{
    private IInputSource? _source;
    private bool _hasLost;

    public abstract DeviceKind Kind { get; }

    protected IInputSource? Source => _source;

    /// <summary>The name of the device, when it only turned out during the test.</summary>
    public string? DeviceName { get; private set; }

    public bool IsRunning => _source != null;

    /// <summary>The large line on top: what to do, or what came out.</summary>
    public abstract string Title { get; }

    /// <summary>For the status bar.</summary>
    public abstract IEnumerable<(string Label, string Value)> Details { get; }

    /// <summary>All results as lines of text, to paste them into a forum or a warranty claim.</summary>
    public abstract IEnumerable<string> Report { get; }

    /// <summary>What the numbers mean. The worst comes first.</summary>
    public List<Finding> Findings
    {
        get
        {
            var findings = Judge().ToList();
            if (_hasLost) findings.Add(new Finding(FindingLevel.Notice, Texts.ReportsLost));
            return [.. findings.OrderByDescending(finding => finding.Level)];
        }
    }

    /// <summary>Measures with this device from now on, and closes it in the end.</summary>
    public virtual void Begin(IInputSource source)
    {
        End();
        _source = source;
    }

    /// <summary>Closes the device. The results stay.</summary>
    public virtual void End()
    {
        _source?.Dispose();
        _source = null;
    }

    /// <summary>Takes in what was reported since the last time, and shows it. Returns false when the device is gone.</summary>
    public bool Refresh()
    {
        if (_source != null)
        {
            foreach (InputEvent item in _source.Queue.Take())
            {
                if (item.Kind == InputEventKind.Lost)
                {
                    _hasLost = true;
                    Interrupt();
                }
                else
                {
                    Handle(item);
                }
            }
        }
        DeviceName = _source?.DeviceName ?? DeviceName;
        Show(InputEvent.Now);
        return _source is not { IsGone: true };
    }

    /// <summary>Throws the results away and measures from the beginning.</summary>
    public void Reset()
    {
        _hasLost = false;
        DeviceName = null;
        Clear();
        Refresh();
    }

    protected abstract void Handle(in InputEvent item);

    /// <summary>Reports were lost, so nothing is known about what happened in between.</summary>
    protected abstract void Interrupt();

    protected abstract void Clear();
    protected abstract void Show(long now);
    protected abstract IEnumerable<Finding> Judge();

    // What's the same for a mouse and a gamepad

    protected static IEnumerable<Finding> JudgeRate(RateResult rate)
    {
        if (!rate.IsReliable) yield break;
        bool isGood = rate.OnTime >= 0.97;
        yield return new Finding(
            isGood ? FindingLevel.Good : rate.OnTime >= 0.9 ? FindingLevel.Notice : FindingLevel.Bad,
            isGood ? Texts.RateGood(rate.NominalHz, OnTime(rate)) : Texts.RateBad(rate.NominalHz, OnTime(rate)));
    }

    protected static IEnumerable<string> ReportRate(RateResult rate)
    {
        if (!rate.IsReliable) yield break;
        yield return $"{Texts.PollingRate}: {rate.NominalHz} Hz ({rate.AverageHz:0.0} Hz {Texts.Average.ToLower()})";
        yield return $"{Texts.OnTime.ToLower()}: {OnTime(rate)}, {Texts.Jitter.ToLower()} ±{rate.JitterUs:0} µs, {Texts.LongestGap.ToLower()} {rate.LongestGapMs:0.0} ms";
    }

    /// <summary>Rounding 99.96 up to "100 % on time" would be a lie.</summary>
    protected static string OnTime(RateResult rate) => Percent(Math.Floor(rate.OnTime * 1000) / 1000, 1);

    protected static string Percent(double share, int digits = 0) => (share * 100).ToString("F" + digits, CultureInfo.CurrentCulture) + " %";
}
