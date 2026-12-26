using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using Wireinput.Input;
using Wireinput.Measuring;

namespace Wireinput.Controls;

/// <summary>A picture of the keyboard. Tested keys light up, and the ones that bounced turn red.</summary>
public sealed class KeyboardView : Control
{
    /// <summary>Where a key is, in widths of a letter key.</summary>
    private readonly record struct Place(int Code, double X, double Y, double Width = 1, double Height = 1);

    private const double Across = 22.5, Down = 6.25;
    private const double FunctionRow = 0, NumberRow = 1.25;

    private static readonly List<Place> European = Places(true), American = Places(false);
    private static readonly HashSet<int> Drawn = [.. European.Select(place => place.Code)];

    private readonly Words _words = new();
    private readonly Dictionary<int, string> _labels = new(Labels);
    private Dictionary<int, ClickResult> _results = [];

    // Only these countries have the long left Shift. A key that's missing there gives the others away.
    private bool _isAmerican = RegionInfo.CurrentRegion.TwoLetterISORegionName is "US" or "CA" or "AU" or "IN" or "PH" or "NL" or "PL";

    /// <summary>The keys that were used but aren't in the picture.</summary>
    public IEnumerable<string> Others => _results.Keys.Where(code => !Drawn.Contains(code)).Select(NameOf);

    public void Show(IEnumerable<ClickResult> results)
    {
        _results = results.ToDictionary(result => result.Code);
        if (_results.ContainsKey(Keys.International)) _isAmerican = false;
        InvalidateVisual();
    }

    /// <summary>The user's own layout has another letter on this key.</summary>
    public void Learn(int code, string label) => _labels[code] = label;

    public string NameOf(int code) => Find(_labels, code);

    /// <summary>The name of a key where nothing is known about the user's own layout.</summary>
    public static string PrintedOn(int code) => Find(Labels, code);

    private static string Find(Dictionary<int, string> labels, int code) => labels.GetValueOrDefault(code) is { Length: > 0 } label ? label : code == Keys.Space ? "Space" : $"#{code}";

    public override void Render(DrawingContext context)
    {
        double unit = Math.Min(Bounds.Width / Across, Bounds.Height / Down);
        using var _ = context.PushTransform(Matrix.CreateTranslation((Bounds.Width - unit * Across) / 2, (Bounds.Height - unit * Down) / 2));
        foreach (Place place in _isAmerican ? American : European)
        {
            bool isUsed = _results.TryGetValue(place.Code, out ClickResult result), isBad = result.Bounces > 0;
            IImmutableSolidColorBrush colour = isBad ? Palette.Red : isUsed ? Palette.Green : Palette.Line;
            IBrush fill = result.IsDown ? Palette.Cyan : isUsed ? Palette.Shade(colour, 0.22) : Palette.Key;
            var area = new Rect(place.X * unit + 1.5, place.Y * unit + 1.5, place.Width * unit - 3, place.Height * unit - 3);
            context.DrawRectangle(fill, new ImmutablePen(colour, isUsed ? 1.5 : 1), area, unit * 0.12, unit * 0.12);

            string label = _labels.GetValueOrDefault(place.Code, "");
            TextLayout text = _words.Make(label, unit * (label.Length > 1 ? 0.27 : 0.36), result.IsDown ? Palette.Dark : Palette.Ink, FontWeight.Medium);
            text.Draw(context, area.Center - new Point(text.Width / 2, text.Height / 2));
            if (isBad)
            {
                TextLayout count = _words.Make($"{result.Bounces}×", unit * 0.24, Palette.Red, FontWeight.Bold);
                count.Draw(context, new Point(area.Right - count.Width - 3, area.Top + 1));
            }
        }
    }

    private static List<Place> Places(bool isEuropean)
    {
        var places = new List<Place>();
        void Row(double x, double y, params int[] codes)
        {
            foreach (int code in codes) places.Add(new Place(code, x++, y));
        }

        Row(0, FunctionRow, Keys.Escape);
        Row(2, FunctionRow, [.. Enumerable.Range(Keys.F1, 4)]);
        Row(6.5, FunctionRow, [.. Enumerable.Range(Keys.F1 + 4, 4)]);
        Row(11, FunctionRow, Keys.F1 + 8, Keys.F10, Keys.F11, Keys.F12);
        Row(15.25, FunctionRow, Keys.PrintScreen, Keys.ScrollLock, Keys.Pause);

        // The kernel numbered the main keys from left to right.
        Row(0, NumberRow, 41, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13);
        places.Add(new Place(Keys.Backspace, 13, NumberRow, 2));
        places.Add(new Place(Keys.Tab, 0, 2.25, 1.5));
        Row(1.5, 2.25, [.. Enumerable.Range(16, 12)]);
        places.Add(new Place(Keys.CapsLock, 0, 3.25, 1.75));
        Row(1.75, 3.25, [.. Enumerable.Range(30, 11)]);
        if (isEuropean)
        {
            places.Add(new Place(Keys.Backslash, 12.75, 3.25));
            places.Add(new Place(Keys.Enter, 13.75, 2.25, 1.25, 2));
            places.Add(new Place(Keys.LeftShift, 0, 4.25, 1.25));
            places.Add(new Place(Keys.International, 1.25, 4.25));
        }
        else
        {
            places.Add(new Place(Keys.Backslash, 13.5, 2.25, 1.5));
            places.Add(new Place(Keys.Enter, 12.75, 3.25, 2.25));
            places.Add(new Place(Keys.LeftShift, 0, 4.25, 2.25));
        }
        Row(2.25, 4.25, [.. Enumerable.Range(44, 10)]);
        places.Add(new Place(Keys.RightShift, 12.25, 4.25, 2.75));
        double x = 0;
        foreach (int code in (int[])[Keys.LeftCtrl, Keys.LeftMeta, Keys.LeftAlt, Keys.Space, Keys.RightAlt, Keys.RightMeta, Keys.Menu, Keys.RightCtrl])
        {
            double width = code == Keys.Space ? 6.25 : 1.25;
            places.Add(new Place(code, x, 5.25, width));
            x += width;
        }

        Row(15.25, NumberRow, Keys.Insert, Keys.Home, Keys.PageUp);
        Row(15.25, 2.25, Keys.Delete, Keys.End, Keys.PageDown);
        Row(16.25, 4.25, Keys.Up);
        Row(15.25, 5.25, Keys.Left, Keys.Down, Keys.Right);

        Row(18.5, NumberRow, Keys.NumLock, Keys.KeypadDivide, Keys.KeypadMultiply, Keys.KeypadMinus);
        Row(18.5, 2.25, Keys.Keypad7, 72, 73);
        Row(18.5, 3.25, 75, 76, 77);
        Row(18.5, 4.25, 79, 80, 81);
        places.Add(new Place(Keys.KeypadPlus, 21.5, 2.25, 1, 2));
        places.Add(new Place(Keys.KeypadEnter, 21.5, 4.25, 1, 2));
        places.Add(new Place(82, 18.5, 5.25, 2));
        places.Add(new Place(Keys.KeypadDot, 20.5, 5.25));
        return places;
    }

    /// <summary>What's printed on an American keyboard. The letters change when the user's own layout has others.</summary>
    private static readonly Dictionary<int, string> Labels = MakeLabels();

    private static Dictionary<int, string> MakeLabels()
    {
        var labels = new Dictionary<int, string>
        {
            [Keys.Escape] = "Esc", [Keys.Backspace] = "⌫", [Keys.Tab] = "Tab", [Keys.Enter] = "Enter", [Keys.LeftCtrl] = "Ctrl", [Keys.LeftShift] = "Shift",
            [Keys.Backslash] = "\\", [Keys.RightShift] = "Shift", [Keys.LeftAlt] = "Alt", [Keys.CapsLock] = "Caps", [Keys.F10] = "F10", [Keys.F11] = "F11",
            [Keys.F12] = "F12", [Keys.NumLock] = "Num", [Keys.ScrollLock] = "Scr", [Keys.International] = "<", [Keys.RightCtrl] = "Ctrl",
            [Keys.PrintScreen] = "Print", [Keys.RightAlt] = "Alt", [Keys.Home] = "Home", [Keys.Up] = "↑", [Keys.PageUp] = "PgUp", [Keys.Left] = "←",
            [Keys.Right] = "→", [Keys.End] = "End", [Keys.Down] = "↓", [Keys.PageDown] = "PgDn", [Keys.Insert] = "Ins", [Keys.Delete] = "Del",
            [Keys.Pause] = "Pause", [Keys.LeftMeta] = OperatingSystem.IsWindows() ? "Win" : "Super", [Keys.RightMeta] = OperatingSystem.IsWindows() ? "Win" : "Super",
            [Keys.Menu] = "Menu", [Keys.Mute] = "Mute", [Keys.VolumeDown] = "Volume −", [Keys.VolumeUp] = "Volume +", [Keys.NextTrack] = "Next track",
            [Keys.PreviousTrack] = "Previous track", [Keys.PlayPause] = "Play/Pause", [Keys.StopTrack] = "Stop",
            [Keys.KeypadDivide] = "/", [Keys.KeypadMultiply] = "*", [Keys.KeypadMinus] = "−", [Keys.KeypadPlus] = "+", [Keys.KeypadEnter] = "⏎", [Keys.KeypadDot] = ".",
        };
        void Row(int first, string characters)
        {
            foreach (char character in characters) labels[first++] = character.ToString();
        }
        Row(2, "1234567890-=");
        Row(16, "QWERTYUIOP[]");
        Row(30, "ASDFGHJKL;'`");
        Row(44, "ZXCVBNM,./");
        Row(Keys.Keypad7, "789");
        Row(75, "456");
        Row(79, "1230");
        for (int i = 0; i < 9; i++) labels[Keys.F1 + i] = $"F{i + 1}";
        for (int i = 0; i < 12; i++) labels[Keys.F13 + i] = $"F{i + 13}";
        return labels;
    }
}
