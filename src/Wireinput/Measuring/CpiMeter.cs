namespace Wireinput.Measuring;

/// <summary>Measures the real sensitivity of a mouse: move it along a ruler and compare the counts with the distance.</summary>
public sealed class CpiMeter
{
    private long _x, _y;

    public void Start() => _x = _y = 0;

    public void Add(int dx, int dy)
    {
        _x += dx;
        _y += dy;
    }

    /// <summary>
    /// Counts per inch. The way from the start to the end counts, not the path: a hand trembles, and that would add up.
    /// </summary>
    public double Result(double millimetres) => double.Hypot(_x, _y) / (millimetres / 25.4);
}
