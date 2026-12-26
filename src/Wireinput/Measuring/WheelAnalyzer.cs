namespace Wireinput.Measuring;

/// <summary>Counts the steps of a wheel, and those that go against all others: a worn or dirty wheel jumps back.</summary>
public sealed class WheelAnalyzer
{
    /// <summary>Whoever turns the wheel back on purpose needs longer than this, and turns more than one step.</summary>
    private const long Together = 200_000;

    private (long Time, int Direction) _last, _beforeLast;

    public int Up { get; private set; }
    public int Down { get; private set; }

    /// <summary>Single steps against the direction of the steps before and after them.</summary>
    public int WrongWay { get; private set; }

    /// <summary>Whether a direction works. A step that jumped the wrong way doesn't show that.</summary>
    public bool WorksUp => Up > WrongWay;

    public bool WorksDown => Down > WrongWay;

    /// <summary>Steps to the side. Some wheels can be tilted, and some mice have a second wheel.</summary>
    public int Left { get; private set; }

    public int Right { get; private set; }

    /// <summary>When it last turned up or down, and where to: 1 is up.</summary>
    public (long Time, int Direction) LastStep => _last;

    /// <summary>Adds a turn: positive is up. More than one step can arrive at once.</summary>
    public void Add(long time, int steps)
    {
        if (steps == 0) return;
        int direction = Math.Sign(steps);
        if (direction > 0) Up += steps;
        else Down -= steps;

        if (_last.Direction == -direction && _beforeLast.Direction == direction
            && time - _last.Time < Together && _last.Time - _beforeLast.Time < Together)
            WrongWay++;
        (_beforeLast, _last) = (_last, (time, direction));
    }

    /// <summary>Adds a turn to the side: positive is right.</summary>
    public void AddSideways(int steps)
    {
        if (steps > 0) Right += steps;
        else Left -= steps;
    }

    public void Reset()
    {
        Up = Down = WrongWay = Left = Right = 0;
        _last = _beforeLast = default;
    }
}
