namespace Wireinput.Measuring;

/// <summary>Where the mouse was after a report, in counts.</summary>
public readonly record struct TrailPoint(long Time, long X, long Y);

/// <summary>The way a mouse went: the last two seconds of a movement, with every single report.</summary>
public sealed class Trail
{
    public const long Length = 2_000_000;

    /// <summary>After such a rest, the next movement is a new one. Until then the old one stays, so that there's time to look at it.</summary>
    private const long Rest = 500_000;

    private readonly Queue<TrailPoint> _points = new();
    private TrailPoint _last;

    /// <summary>The oldest one comes first.</summary>
    public IReadOnlyCollection<TrailPoint> Points => _points;

    /// <summary>How far it went in all, in counts.</summary>
    public long Distance { get; private set; }

    public void Add(long time, int dx, int dy)
    {
        if (time - _last.Time > Rest) _points.Clear();
        while (_points.Count > 0 && time - _points.Peek().Time > Length) _points.Dequeue();
        _last = new TrailPoint(time, _last.X + dx, _last.Y + dy);
        _points.Enqueue(_last);
        Distance += Math.Abs(dx) + Math.Abs(dy);
    }

    public void Reset()
    {
        _points.Clear();
        _last = default;
        Distance = 0;
    }
}
