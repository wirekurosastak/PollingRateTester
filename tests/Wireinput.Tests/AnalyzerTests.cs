using Wireinput.Input;
using Wireinput.Measuring;

namespace Wireinput.Tests;

public class AnalyzerTests
{
    private const int Left = Keys.FirstMouseButton, Right = Left + 1;

    private readonly ClickAnalyzer _clicks = new();
    private readonly StickAnalyzer _stick = new();
    private long _time = 1_000_000;

    // ── Buttons ──

    /// <summary>Presses a button for some milliseconds, and then waits.</summary>
    private void Click(double hold, double wait)
    {
        _clicks.Add(_time, Left, true);
        _time += (long)(hold * 1000);
        _clicks.Add(_time, Left, false);
        _time += (long)(wait * 1000);
    }

    [Fact]
    public void Good_switches_do_not_bounce()
    {
        for (int i = 0; i < 50; i++) Click(80, 90);
        Assert.Equal(new ClickResult(Left, false, 50, 0, 90), _clicks.Results.Single());
    }

    [Fact]
    public void A_worn_switch_is_found()
    {
        for (int i = 0; i < 20; i++) Click(80, i % 5 == 0 ? 6.5 : 200);
        Assert.Equal((4, 6.5), (_clicks.Bounces, _clicks.Results.Single().ShortestGapMs));
    }

    [Fact]
    public void Losing_the_grip_while_holding_counts()
    {
        // Dragging a file for two seconds, and the switch opens for 3 ms in between.
        Click(1200, 3);
        Click(800, 500);
        Assert.Equal(1, _clicks.Bounces);
    }

    [Fact]
    public void The_fastest_fingers_are_not_a_fault()
    {
        for (int i = 0; i < 30; i++) Click(35, 45);
        Assert.Equal(0, _clicks.Bounces);
    }

    [Fact]
    public void Buttons_are_kept_apart()
    {
        _clicks.Add(1000, Left, true);
        _clicks.Add(2000, Right, true);
        _clicks.Add(3000, Left, false);
        _clicks.Add(4000, Right, false);
        Assert.Equal((2, 2, 0, 2), (_clicks.Results.Count(), _clicks.Presses, _clicks.Bounces, _clicks.MostAtOnce));
    }

    [Fact]
    public void Repeated_keys_are_one_press()
    {
        for (int i = 0; i < 20; i++) _clicks.Add(1000 + i * 30_000, Left, true);
        _clicks.Add(1_200_000, Left, false);
        Assert.Equal((1, 0), (_clicks.Presses, _clicks.Bounces));
    }

    [Fact]
    public void A_key_that_was_held_when_the_test_began_is_not_a_press()
    {
        // Enter started the test, and is let go now.
        _clicks.Add(1000, Keys.Enter, false);
        Assert.Empty(_clicks.Results);
    }

    [Fact]
    public void Lost_events_do_not_look_like_bouncing()
    {
        _clicks.Add(1000, Left, true);
        _clicks.Add(90_000, Left, false);
        _clicks.Interrupt();
        _clicks.Add(95_000, Left, true);
        _clicks.Add(180_000, Left, false);
        Assert.Equal((0, 1), (_clicks.Bounces, _clicks.MostAtOnce));
    }

    [Fact]
    public void The_newest_press_is_known_while_it_is_held()
    {
        _clicks.Add(1000, Left, true);
        Assert.Equal(new Press(Left, 1000, null), _clicks.Last);
        _clicks.Add(2000, Right, true);
        // Letting go of the older one says nothing about the newer one.
        _clicks.Add(5000, Left, false);
        Assert.Equal(new Press(Right, 2000, null), _clicks.Last);
        _clicks.Add(86_000, Right, false);
        Assert.Equal(new Press(Right, 2000, 86_000), _clicks.Last);
        // When it let go was lost, so nobody knows how long it was held.
        _clicks.Add(90_000, Left, true);
        _clicks.Interrupt();
        Assert.Null(_clicks.Last);
    }

    // ── The wheel ──

    [Fact]
    public void A_jump_the_wrong_way_does_not_show_that_a_direction_works()
    {
        var wheel = new WheelAnalyzer();
        foreach (int step in (int[])[-1, -1, 1, -1, -1]) wheel.Add(_time += 40_000, step);
        Assert.Equal((false, true), (wheel.WorksUp, wheel.WorksDown));
        wheel.Add(_time += 2_000_000, 1);
        Assert.Equal((true, true), (wheel.WorksUp, wheel.WorksDown));
    }

    [Fact]
    public void Steps_to_the_side_are_counted_apart()
    {
        var wheel = new WheelAnalyzer();
        foreach (int step in (int[])[-1, -2, 1]) wheel.AddSideways(step);
        Assert.Equal((3, 1, 0, 0, 0), (wheel.Left, wheel.Right, wheel.Up, wheel.Down, wheel.WrongWay));
    }

    [Fact]
    public void The_wheel_counts_steps_against_the_direction()
    {
        var wheel = new WheelAnalyzer();
        foreach (int step in (int[])[-1, -1, 1, -1, -1, -1]) wheel.Add(_time += 40_000, step);
        Assert.Equal((1, 5, 1), (wheel.Up, wheel.Down, wheel.WrongWay));
    }

    [Fact]
    public void Turning_the_wheel_back_is_fine()
    {
        var wheel = new WheelAnalyzer();
        foreach (int step in (int[])[-1, -1, -1, 1, 1, 1, -1, -1]) wheel.Add(_time += 40_000, step);
        // One step back and forth, but slowly
        foreach (int step in (int[])[1, -1, 1]) wheel.Add(_time += 400_000, step);
        Assert.Equal(0, wheel.WrongWay);
    }

    // ── The way of the mouse ──

    [Fact]
    public void The_trail_keeps_every_report_of_the_last_two_seconds()
    {
        var trail = new Trail();
        for (int i = 0; i < 24_000; i++) trail.Add(_time += 125, 2, -1);
        Assert.Equal(Trail.Length / 125 + 1, trail.Points.Count);
        Assert.Equal((48_000, -24_000), (trail.Points.Last().X, trail.Points.Last().Y));
        Assert.Equal(72_000, trail.Distance);
    }

    [Fact]
    public void A_trail_stays_until_the_next_movement_begins()
    {
        var trail = new Trail();
        for (int i = 0; i < 100; i++) trail.Add(_time += 1000, 3, 0);
        // A slow hand has gaps, too.
        trail.Add(_time += 400_000, 3, 0);
        Assert.Equal(101, trail.Points.Count);
        trail.Add(_time += 5_000_000, 3, 0);
        Assert.Equal(102 * 3, trail.Points.Single().X);
    }

    // ── Sensitivity ──

    [Fact]
    public void Sensitivity_comes_from_the_way_not_from_the_path()
    {
        var meter = new CpiMeter();
        // 10 cm at 1600 CPI are 6299 counts. The hand trembles by 2 counts up and down.
        for (int i = 0; i < 6299; i++) meter.Add(1, i % 2 == 0 ? 2 : -2);
        Assert.Equal(1600, meter.Result(100), 0.1);
    }

    [Fact]
    public void Sensitivity_also_works_sideways()
    {
        var meter = new CpiMeter();
        meter.Add(9, 9);
        meter.Start();
        meter.Add(-300, 400);
        Assert.Equal(500, meter.Result(25.4), 0.001);
    }

    // ── Sticks ──

    private void Hold(StickPoint point, int milliseconds)
    {
        _stick.Add(_time, point);
        _time += milliseconds * 1000;
        _stick.Tick(_time);
    }

    /// <summary>Pushes the stick away and lets it snap back to a place.</summary>
    private void Flick(StickPoint rest)
    {
        Hold(new StickPoint(0.9, 0.1), 100);
        Hold(new StickPoint(0.4, 0.05), 4);
        Hold(rest, 500);
    }

    /// <summary>Turns the stick once around. The function gives the reach for each angle.</summary>
    private void Turn(Func<double, double> reach, double turns = 1)
    {
        for (int i = 0; i <= 720 * turns; i++)
        {
            double angle = i * Math.PI / 360, radius = reach(angle);
            Hold(new StickPoint(radius * Math.Cos(angle), radius * Math.Sin(angle)), 4);
        }
    }

    [Fact]
    public void A_good_stick_has_no_drift()
    {
        for (int i = 0; i < 5; i++) Flick(new StickPoint(0.004, -0.003));
        Assert.Equal(5, _stick.RestingPlaces.Count);
        Assert.Equal((0.005, 0.02), (_stick.Drift, _stick.DeadZone));
    }

    [Fact]
    public void The_worst_resting_place_counts()
    {
        Flick(new StickPoint(0.01, 0));
        Flick(new StickPoint(-0.06, 0.08));
        Flick(new StickPoint(0.02, 0));
        Assert.Equal(0.1, _stick.Drift, 1e-9);
        Assert.Equal(0.12, _stick.DeadZone);
    }

    [Fact]
    public void A_thumb_that_holds_still_is_not_drift()
    {
        Hold(new StickPoint(0.9, 0), 100);
        Hold(new StickPoint(0.5, 0), 1000);
        Assert.Empty(_stick.RestingPlaces);
    }

    [Fact]
    public void Noise_does_not_keep_a_stick_awake()
    {
        Hold(new StickPoint(0.9, 0), 100);
        for (int i = 0; i < 100; i++) Hold(new StickPoint(0.03 + i % 2 * 0.008, 0), 8);
        Assert.Single(_stick.RestingPlaces);
    }

    [Fact]
    public void A_round_edge_has_no_error()
    {
        Turn(_ => 1);
        Assert.Equal((1, 0, 1), (_stick.Coverage, Math.Round(_stick.CircularityError, 9), Math.Round(_stick.ShortestReach, 9)));
    }

    [Fact]
    public void A_square_edge_is_measured()
    {
        Turn(angle => 1 / Math.Max(Math.Abs(Math.Cos(angle)), Math.Abs(Math.Sin(angle))));
        // The mean of 1/cos over an eighth of a turn, minus 1. The farthest point of each direction counts, which makes
        // slopes look up to a percent longer.
        Assert.Equal(4 / Math.PI * Math.Log(1 + Math.Sqrt(2)) - 1, _stick.CircularityError, 0.013);
    }

    [Fact]
    public void A_short_reach_is_found_in_its_direction()
    {
        Turn(angle => Math.Abs(angle - Math.PI / 2) < 0.2 ? 0.8 : 1);
        Assert.Equal(0.8, _stick.ShortestReach, 1e-9);
        Assert.Equal(0.8, _stick.Edge[StickAnalyzer.Sectors / 4], 1e-9);
    }

    [Fact]
    public void Half_a_turn_is_half_the_coverage()
    {
        Turn(_ => 1, 0.5);
        Assert.Equal(0.5, _stick.Coverage, 0.03);
    }
}
