using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace Wireinput.Controls;

/// <summary>
/// The words in a picture that's drawn thirty times a second. They're only made once and then kept, because making them takes a
/// lot of memory. When .NET tidies up its memory, every thread has to wait, also the one that reads the mouse. On Windows that
/// looks as if the mouse had been late.
/// </summary>
internal sealed class Words
{
    private readonly Dictionary<(string, double, IBrush, FontWeight), TextLayout> _made = [];

    public TextLayout Make(string text, double size, IBrush brush, FontWeight weight = FontWeight.Normal)
    {
        var key = (text, size, brush, weight);
        if (_made.TryGetValue(key, out TextLayout? words)) return words;
        // Every number is a word of its own, so there would be more and more of them.
        if (_made.Count == 500) _made.Clear();
        return _made[key] = new TextLayout(text, new Typeface("fonts:Inter#Inter, $Default", weight: weight), size, brush);
    }
}
