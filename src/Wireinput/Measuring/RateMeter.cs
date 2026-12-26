namespace Wireinput.Measuring;

/// <summary>What the intervals between a device's reports say.</summary>
/// <param name="CurrentHz">Reports per second right now. 0 while the device rests.</param>
/// <param name="NominalHz">The rate the device is set to: a usual one, or measured when it's an unusual one. 0 while unknown.</param>
/// <param name="AverageHz">Reports per second while the device moved fast enough to have something to say every time.</param>
/// <param name="OnTime">The share of reports that came when they were due, from 0 to 1.</param>
/// <param name="JitterUs">95 of 100 reports that were on time came within this many microseconds of the exact moment.</param>
/// <param name="LongestGapMs">The longest wait between two reports while the device was moving.</param>
/// <param name="Intervals">How many intervals this is based on.</param>
public readonly record struct RateResult(
    double CurrentHz, int NominalHz, double AverageHz, double OnTime, double JitterUs, double LongestGapMs, int Intervals)
{
    /// <summary>Whether that's enough for a statement.</summary>
    public bool IsReliable => Intervals >= 400 && NominalHz > 0;
}

/// <summary>
/// Measures how often a mouse or a gamepad reports, over the last ten seconds of movement.
///
/// A device only reports when something changed. A slow movement therefore has holes that aren't the device's fault, so
/// only intervals during fast movement count for the statistics.
/// </summary>
public sealed class RateMeter
{
    private readonly record struct Interval(long End, int Length, bool Counts);

    /// <summary>Longer than this is a pause of the hand, whatever the device is.</summary>
    private const int Pause = 60_000;

    /// <summary>With this many counts in a report, the next one can't be empty.</summary>
    private const int FastMovement = 3;

    private const long Window = 10_000_000;

    private static readonly int[] UsualRates = [8000, 4000, 2000, 1000, 500, 250, 133, 125, 100, 66];

    /// <summary>Movement that's certainly fast enough, for devices whose movement has no unit.</summary>
    public const int Enough = 1000;

    public const int HistogramBins = 60;

    /// <summary>The histogram goes from 0 to this many times the nominal interval.</summary>
    public const double HistogramRange = 3;

    // Ten seconds of an 8000 Hz mouse, and some room. A ring: the oldest one is at _first.
    private readonly Interval[] _intervals = new Interval[1 << 17];
    private int _first, _count;

    // How many of the intervals that count have each length in microseconds. All statistics come from here, so they cost
    // the same however many reports there are.
    private readonly int[] _lengths = new int[Pause + 1];
    private int _counting;
    private long _total;

    private long _last = -1;
    private int _lastMovement;

    /// <summary>Adds a report. The times are microseconds, and the movement is how far the device moved in it.</summary>
    public void Add(long time, int movement)
    {
        if (_last >= 0 && time > _last && time - _last <= Pause)
        {
            // Both ends have to be fast: at a turning point the hand stands still for a moment.
            var interval = new Interval(time, (int)(time - _last), _lastMovement >= FastMovement && movement >= FastMovement);
            while (_count > 0 && (_count == _intervals.Length || time - _intervals[_first].End > Window))
                RemoveOldest();
            _intervals[(_first + _count++) % _intervals.Length] = interval;
            Count(interval, 1);
        }
        _last = time;
        _lastMovement = movement;
    }

    /// <summary>Reports were lost between the last one and the next one, so the interval between them means nothing.</summary>
    public void Interrupt() => _last = -1;

    public void Reset()
    {
        _first = _count = _counting = 0;
        _total = 0;
        _last = -1;
        Array.Clear(_lengths);
    }

    public RateResult Result(long now)
    {
        double current = CurrentRate(now), interval = NominalInterval();
        if (interval <= 0)
            return new RateResult(current, 0, 0, 0, 0, 0, _counting);

        int nominal = UsualRate(1e6 / interval);
        double due = 1e6 / nominal;
        int onTime = 0, longest = 0;
        for (int length = 0; length < _lengths.Length; length++)
        {
            if (_lengths[length] == 0) continue;
            longest = length;
            if (length < due * 1.5) onTime += _lengths[length];
        }
        return new RateResult(
            current, nominal, _counting * 1e6 / _total, (double)onTime / _counting, Jitter(due, onTime), longest / 1000.0, _counting);
    }

    /// <summary>
    /// How many intervals fell into each bin. Bin 20 is around the exact interval, and the last one has all longer ones.
    /// </summary>
    public int[] Histogram()
    {
        var bins = new int[HistogramBins];
        double interval = NominalInterval();
        if (interval <= 0) return bins;

        double due = 1e6 / UsualRate(1e6 / interval);
        for (int length = 0; length < _lengths.Length; length++)
            bins[Math.Min((int)Math.Round(length / due / HistogramRange * HistogramBins), HistogramBins - 1)] += _lengths[length];
        return bins;
    }

    /// <summary>The latest rates for a curve over time, the oldest first, with <paramref name="step"/> microseconds each. 0 is rest.</summary>
    public double[] Recent(long now, int points, int step)
    {
        double[] times = new double[points], rates = new double[points];
        for (int i = _count - 1; i >= 0; i--)
        {
            ref readonly Interval interval = ref At(i);
            long age = Math.Max(0, now - interval.End);
            if (age >= (long)step * points) break;
            int slot = points - 1 - (int)(age / step);
            times[slot] += interval.Length;
            rates[slot]++;
        }
        for (int i = 0; i < points; i++)
            rates[i] = rates[i] >= 2 ? rates[i] * 1e6 / times[i] : 0;
        return rates;
    }

    /// <summary>The usual rate closest to a measured one, or the measured one itself when none is within 8 %.</summary>
    public static int UsualRate(double hertz)
    {
        int best = 0;
        foreach (int rate in UsualRates)
        {
            if (Math.Abs(hertz - rate) <= rate * 0.08 && (best == 0 || Math.Abs(hertz - rate) < Math.Abs(hertz - best)))
                best = rate;
        }
        return best > 0 ? best : (int)Math.Round(hertz);
    }

    private ref readonly Interval At(int index) => ref _intervals[(_first + index) % _intervals.Length];

    private void RemoveOldest()
    {
        Count(_intervals[_first], -1);
        _first = (_first + 1) % _intervals.Length;
        _count--;
    }

    private void Count(in Interval interval, int by)
    {
        if (!interval.Counts) return;
        _lengths[interval.Length] += by;
        _counting += by;
        _total += by * interval.Length;
    }

    private double CurrentRate(long now)
    {
        if (_count == 0 || now - At(_count - 1).End > 100_000) return 0;
        long time = 0;
        int reports = 0;
        for (int i = _count - 1; i >= 0 && now - At(i).End < 250_000; i--)
        {
            time += At(i).Length;
            reports++;
        }
        return reports >= 5 ? reports * 1e6 / time : 0;
    }

    /// <summary>
    /// Missed reports only make intervals longer, two or three times as long. So the true interval is where the shortest
    /// big group is. The fifth percentile is inside it unless nearly everything is missed.
    /// </summary>
    private double NominalInterval()
    {
        if (_counting < 20) return 0;

        int low = 0;
        for (int seen = _lengths[0]; seen <= _counting / 20;)
            seen += _lengths[++low];

        // Late and early reports balance each other out, so the mean is more exact than the median here. The timestamps
        // have whole microseconds, and 125 of them are not many.
        long sum = 0;
        int count = 0;
        for (int length = (int)Math.Ceiling(low * 0.75); length <= Math.Min(low * 1.6, Pause); length++)
        {
            sum += (long)length * _lengths[length];
            count += _lengths[length];
        }
        return count < 10 ? low : (double)sum / count;
    }

    /// <summary>Goes from the exact moment in both directions until 95 % of the reports that were on time are inside.</summary>
    private double Jitter(double due, int onTime)
    {
        if (onTime == 0) return 0;
        int early = (int)Math.Floor(due), late = early + 1, seen = 0, wanted = (int)((onTime - 1) * 0.95) + 1;
        while (true)
        {
            bool takeEarly = early >= 0 && (late > Pause || due - early <= late - due);
            seen += _lengths[takeEarly ? early : late];
            if (seen >= wanted) return takeEarly ? due - early : late - due;
            if (takeEarly) early--;
            else late++;
        }
    }
}
