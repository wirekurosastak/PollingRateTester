using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Wireinput.Controls;

/// <summary>The colours of Theme.axaml, for what's drawn by hand.</summary>
internal static class Palette
{
    public static readonly Color CyanColor = Color.FromRgb(0, 229, 255), PurpleColor = Color.FromRgb(124, 77, 255);

    public static readonly IImmutableSolidColorBrush
        Ink = Solid(232, 232, 255), Faint = Solid(128, 128, 172), Line = Solid(42, 42, 69), Card = Solid(19, 19, 30), Key = Solid(26, 26, 46),
        Dark = Solid(13, 13, 18), Cyan = Solid(0, 229, 255), Green = Solid(0, 230, 118), Orange = Solid(255, 138, 51), Red = Solid(255, 82, 112);

    public static readonly IPen Grid = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromArgb(60, 110, 110, 154)), 1, new ImmutableDashStyle([4, 4], 0));

    public static IImmutableSolidColorBrush Shade(IImmutableSolidColorBrush brush, double opacity) => new ImmutableSolidColorBrush(brush.Color, opacity);

    public static IImmutableBrush Fade(Color from, Color to) => new ImmutableLinearGradientBrush(
        [new ImmutableGradientStop(0, from), new ImmutableGradientStop(1, to)],
        startPoint: new RelativePoint(0, 0, RelativeUnit.Relative), endPoint: new RelativePoint(0, 1, RelativeUnit.Relative));

    public static FormattedText Text(string text, double size, IBrush brush, FontWeight weight = FontWeight.Normal) => new(
        text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("fonts:Inter#Inter, $Default", weight: weight), size, brush);

    private static ImmutableSolidColorBrush Solid(byte red, byte green, byte blue) => new(Color.FromRgb(red, green, blue));
}
