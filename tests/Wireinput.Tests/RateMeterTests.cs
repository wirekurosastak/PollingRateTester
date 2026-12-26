using Wireinput.Measuring;

namespace Wireinput.Tests;

/// <summary>Plays a mouse: reports at a fixed rate with some jitter, some of them missed.</summary>
internal sealed class FakeMouse(double hertz)
{
    private readonly Random _random = new(42);
    private double _clock = 1_000_000;

    public double Hertz { get; set; } = hertz;
    public double Jitter { get; init; } = 10;
    public double Missed { get; set; }
    public int Movement { get; set; } = 20;
    public long Now => (long)_clock;

    public void Move(RateMeter meter, double seconds)
    {
        for (double end = _clock + seconds * 1e6; _clock < end;)
        {
            _clock += 1e6 / Hertz;
            double noise = Math.Sqrt(-2 * Math.Log(1 - _random.NextDouble())) * Math.Cos(2 * Math.PI * _random.NextDouble());
            if (_random.NextDouble() >= Missed) meter.Add((long)Math.Round(_clock + noise * Jitter), Movement);
        }
    }

    public void Rest(double seconds) => _clock += seconds * 1e6;
}

public class RateMeterTests
{
    private readonly RateMeter _meter = new();

    [Theory]
    [InlineData(125, 20)]
    [InlineData(250, 20)]
    [InlineData(500, 20)]
    [InlineData(1000, 20)]
    [InlineData(2000, 20)]
    [InlineData(4000, 20)]
    [InlineData(8000, 15)]
    public void It_knows_the_usual_rates(int hertz, double jitter)
    {
        var mouse = new FakeMouse(hertz) { Jitter = jitter };
        mouse.Move(_meter, 5);

        RateResult result = _meter.Result(mouse.Now);

        Assert.True(result.IsReliable);
        Assert.Equal(hertz, result.NominalHz);
        Assert.InRange(result.AverageHz, hertz * 0.99, hertz * 1.01);
        Assert.InRange(result.CurrentHz, hertz * 0.95, hertz * 1.05);
        Assert.InRange(result.OnTime, 0.99, 1);
    }

    [Fact]
    public void It_measures_jitter()
    {
        var mouse = new FakeMouse(1000) { Jitter = 50 };
        mouse.Move(_meter, 5);
        // Each interval has the jitter of both its ends: 50 µs times the root of 2, and 95 % are within twice that.
        Assert.InRange(_meter.Result(mouse.Now).JitterUs, 120, 160);
    }

    [Fact]
    public void It_counts_missed_reports()
    {
        var mouse = new FakeMouse(1000) { Missed = 0.1 };
        mouse.Move(_meter, 5);

        RateResult result = _meter.Result(mouse.Now);

        Assert.Equal(1000, result.NominalHz);
        Assert.InRange(result.OnTime, 0.88, 0.92);
        Assert.InRange(result.AverageHz, 885, 915);
        Assert.InRange(result.LongestGapMs, 2, 8);
    }

    [Fact]
    public void A_slow_hand_is_not_the_mouses_fault()
    {
        // At one count per report, every other poll finds nothing new.
        var mouse = new FakeMouse(1000) { Missed = 0.5, Movement = 1 };
        mouse.Move(_meter, 3);
        Assert.Equal(0, _meter.Result(mouse.Now).Intervals);

        mouse.Missed = 0;
        mouse.Movement = 25;
        mouse.Move(_meter, 3);
        Assert.Equal(1000, _meter.Result(mouse.Now).NominalHz);
        Assert.InRange(_meter.Result(mouse.Now).OnTime, 0.99, 1);
    }

    [Fact]
    public void A_pause_is_not_a_gap()
    {
        var mouse = new FakeMouse(1000);
        mouse.Move(_meter, 2);
        mouse.Rest(3);
        mouse.Move(_meter, 2);
        Assert.InRange(_meter.Result(mouse.Now).LongestGapMs, 1, 2);
    }

    [Fact]
    public void The_result_stays_while_somebody_reads_it()
    {
        var mouse = new FakeMouse(1000);
        mouse.Move(_meter, 5);
        mouse.Rest(60);
        RateResult result = _meter.Result(mouse.Now);
        Assert.Equal((1000, 0), (result.NominalHz, result.CurrentHz));
        Assert.True(result.IsReliable);
    }

    [Fact]
    public void Lost_reports_are_not_blamed_on_the_mouse()
    {
        var mouse = new FakeMouse(8000) { Jitter = 5 };
        for (int i = 0; i < 20; i++)
        {
            mouse.Move(_meter, 0.1);
            mouse.Rest(0.02);
            _meter.Interrupt();
        }
        Assert.Equal(8000, _meter.Result(mouse.Now).NominalHz);
        Assert.InRange(_meter.Result(mouse.Now).OnTime, 0.99, 1);
    }

    [Theory]
    [InlineData(500, 1000)]
    [InlineData(1000, 125)]
    [InlineData(8000, 500)]
    public void It_follows_a_changed_setting(int before, int after)
    {
        var mouse = new FakeMouse(before) { Jitter = 5 };
        mouse.Move(_meter, 8);
        mouse.Hertz = after;
        mouse.Move(_meter, 0.5);
        Assert.InRange(_meter.Result(mouse.Now).CurrentHz, after * 0.9, after * 1.1);
        mouse.Move(_meter, 10.1);
        Assert.Equal(after, _meter.Result(mouse.Now).NominalHz);
    }

    [Fact]
    public void It_says_nothing_without_movement()
    {
        RateResult result = _meter.Result(1000);
        Assert.Equal((0, 0), (result.NominalHz, result.CurrentHz));
        Assert.False(result.IsReliable);
        Assert.All(_meter.Histogram(), bin => Assert.Equal(0, bin));
    }

    [Fact]
    public void It_forgets_everything_at_a_reset()
    {
        var mouse = new FakeMouse(1000);
        mouse.Move(_meter, 5);
        _meter.Reset();
        Assert.Equal(new RateResult(), _meter.Result(mouse.Now));
        mouse.Hertz = 500;
        mouse.Move(_meter, 5);
        Assert.Equal(500, _meter.Result(mouse.Now).NominalHz);
        Assert.InRange(_meter.Result(mouse.Now).OnTime, 0.99, 1);
    }

    [Fact]
    public void The_histogram_peaks_at_the_right_place()
    {
        var mouse = new FakeMouse(1000) { Missed = 0.2 };
        mouse.Move(_meter, 5);

        int[] bins = _meter.Histogram();
        Assert.Equal(20, Array.IndexOf(bins, bins.Max()));
        Assert.True(bins[40] > 500);
        Assert.Equal(_meter.Result(mouse.Now).Intervals, bins.Sum());
    }

    [Fact]
    public void The_curve_shows_movement_and_rest()
    {
        var mouse = new FakeMouse(1000);
        mouse.Move(_meter, 1);
        double[] curve = _meter.Recent(mouse.Now + 500_000, 40, 50_000);
        Assert.Equal((0, 0), (curve[0], curve[^1]));
        Assert.InRange(curve[20], 950, 1050);
    }

    [Theory]
    [InlineData(996, 1000)]
    [InlineData(7890, 8000)]
    [InlineData(131, 133)]
    [InlineData(88, 88)]
    [InlineData(3000, 3000)]
    public void It_names_rates(double measured, int name) => Assert.Equal(name, RateMeter.UsualRate(measured));

    [Fact]
    public void A_full_memory_of_a_very_fast_mouse_is_no_problem()
    {
        var mouse = new FakeMouse(16000) { Jitter = 2 };
        mouse.Move(_meter, 12);
        RateResult result = _meter.Result(mouse.Now);
        Assert.InRange(result.NominalHz, 15500, 16500);
        Assert.InRange(result.Intervals, 100_000, 160_000);
    }
}
