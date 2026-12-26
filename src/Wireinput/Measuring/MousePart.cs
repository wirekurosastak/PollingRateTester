namespace Wireinput.Measuring;

/// <summary>What there is to try on a mouse, in the order it's asked for.</summary>
public enum MousePart
{
    /// <summary>
    /// The first one, because whoever has just clicked Start is still on that button. The next click there would end the test.
    /// </summary>
    Movement,
    Left,
    Right,
    Middle,
    WheelUp,
    WheelDown,

    /// <summary>The last one, because not every mouse has them.</summary>
    Sides,
}
