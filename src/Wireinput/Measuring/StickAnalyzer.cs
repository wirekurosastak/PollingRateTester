namespace Wireinput.Measuring;

/// <summary>A place of a stick: 0 is the middle, 1 the edge.</summary>
public readonly record struct StickPoint(double X, double Y)
{
    public double Radius => double.Hypot(X, Y);
}

/// <summary>Finds out how well a gamepad's stick returns to the middle and how round its edge is.</summary>
public sealed class StickAnalyzer
{
    public const int Sectors = 128;

    // A stick that no one touches moves less than this: electrical noise.
    private const double Noise = 0.015;

    // A thumb holds a stick still for a moment too, but hardly ever this close to the middle.
    private const double RestingRadius = 0.35;
    private const long RestingTime = 350_000;

    // Only a stick that was pushed away can come back.
    private const double AwayRadius = 0.5;

    private readonly double[] _edge = new double[Sectors];
    private readonly List<StickPoint> _rests = [];
    private long _moved = -1;
    private bool _wasAway;

    public StickPoint Position { get; private set; }

    /// <summary>The farthest point in each direction, clockwise from the right. 0 where the stick hasn't been.</summary>
    public IReadOnlyList<double> Edge => _edge;

    /// <summary>Where the stick came to rest.</summary>
    public IReadOnlyList<StickPoint> RestingPlaces => _rests;

    /// <summary>How far from the middle it came to rest, at worst. A new stick stays below 0.05.</summary>
    public double Drift => _rests.Count == 0 ? 0 : _rests.Max(place => place.Radius);

    /// <summary>The smallest dead zone that hides the drift, in whole percent from 0 to 1. The noise comes on top.</summary>
    public double DeadZone => _rests.Count == 0 ? 0 : Math.Ceiling((Drift + Noise) * 100) / 100;

    /// <summary>How much of the edge was visited, from 0 to 1.</summary>
    public double Coverage => (double)_edge.Count(radius => radius > 0) / Sectors;

    /// <summary>How far the edge is off a perfect circle on average, from 0 to 1.</summary>
    public double CircularityError => Visited(edge => edge.Average(radius => Math.Abs(radius - 1)));

    /// <summary>The shortest reach in any direction. Below 1, some games never see a full run that way.</summary>
    public double ShortestReach => Visited(edge => edge.Min());

    public void Add(long time, StickPoint position)
    {
        Tick(time);
        if (_moved < 0 || new StickPoint(position.X - Position.X, position.Y - Position.Y).Radius > Noise)
            _moved = time;
        Position = position;

        if (position.Radius <= AwayRadius) return;
        _wasAway = true;
        double turn = Math.Atan2(position.Y, position.X) / (2 * Math.PI);
        int sector = (int)Math.Round((turn < 0 ? turn + 1 : turn) * Sectors) % Sectors;
        _edge[sector] = Math.Max(_edge[sector], position.Radius);
    }

    /// <summary>Tells the time while nothing is reported: a stick that rests is silent.</summary>
    public void Tick(long now)
    {
        if (!_wasAway || _moved < 0 || now - _moved < RestingTime || Position.Radius >= RestingRadius) return;
        _rests.Add(Position);
        _wasAway = false;
    }

    public void Reset()
    {
        Array.Clear(_edge);
        _rests.Clear();
        _moved = -1;
        _wasAway = false;
    }

    private double Visited(Func<IEnumerable<double>, double> of)
    {
        var visited = _edge.Where(radius => radius > 0).ToList();
        return visited.Count == 0 ? 0 : of(visited);
    }
}
