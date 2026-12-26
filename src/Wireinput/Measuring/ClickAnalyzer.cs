namespace Wireinput.Measuring;

/// <summary>What one button or key did.</summary>
/// <param name="Bounces">How often it let go and pressed again faster than a finger can. That's a worn switch.</param>
/// <param name="ShortestGapMs">The shortest time between letting go and pressing again. Null while there's none.</param>
public readonly record struct ClickResult(int Code, bool IsDown, int Presses, int Bounces, double? ShortestGapMs);

/// <summary>One press of a button or key.</summary>
/// <param name="Released">Null while it's still held.</param>
public readonly record struct Press(int Code, long Pressed, long? Released);

/// <summary>Watches buttons and keys for switches that bounce: one press that arrives as two.</summary>
public sealed class ClickAnalyzer
{
    /// <summary>
    /// A finger that clicks as fast as it can still needs about 50 ms from letting go to pressing again. Bouncing
    /// switches mostly take 2 to 20 ms.
    /// </summary>
    private const int BounceLimit = 30_000;

    private sealed class Button
    {
        public bool IsDown;
        public long Changed = -1;
        public long? ShortestGap;
        public int Presses, Bounces;
    }

    private readonly SortedDictionary<int, Button> _buttons = [];
    private int _down;

    /// <summary>The most keys held down at the same time.</summary>
    public int MostAtOnce { get; private set; }

    /// <summary>The newest press.</summary>
    public Press? Last { get; private set; }

    public int Presses => _buttons.Values.Sum(button => button.Presses);
    public int Bounces => _buttons.Values.Sum(button => button.Bounces);

    /// <summary>Every button that was used, by its code.</summary>
    public IEnumerable<ClickResult> Results =>
        _buttons.Select(b => new ClickResult(b.Key, b.Value.IsDown, b.Value.Presses, b.Value.Bounces, b.Value.ShortestGap / 1000.0));

    public void Add(long time, int code, bool isDown)
    {
        if (!_buttons.TryGetValue(code, out Button? button))
        {
            // The first thing that's seen of a button can be its release, when it was held while the test began.
            if (!isDown) return;
            _buttons[code] = button = new Button();
        }
        if (button.IsDown == isDown) return;

        if (isDown)
        {
            if (button.Changed >= 0)
            {
                long gap = time - button.Changed;
                button.ShortestGap = Math.Min(button.ShortestGap ?? gap, gap);
                if (gap < BounceLimit) button.Bounces++;
            }
            button.Presses++;
            MostAtOnce = Math.Max(MostAtOnce, ++_down);
            Last = new Press(code, time, null);
        }
        else
        {
            _down--;
            if (Last is { } last && last.Code == code) Last = last with { Released = time };
        }
        button.IsDown = isDown;
        button.Changed = time;
    }

    /// <summary>Events were lost. Nothing is known about what's held down.</summary>
    public void Interrupt()
    {
        foreach (Button button in _buttons.Values)
        {
            button.IsDown = false;
            button.Changed = -1;
        }
        if (Last is { Released: null }) Last = null;
        _down = 0;
    }

    public void Reset()
    {
        _buttons.Clear();
        _down = MostAtOnce = 0;
        Last = null;
    }
}
