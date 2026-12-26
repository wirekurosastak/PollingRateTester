using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Wireinput.Controls;

/// <summary>The rate over the last seconds.</summary>
public sealed class RateGraph : Control
{
    private static readonly double[] GridValues = [125, 250, 500, 1000, 2000, 4000, 8000];
    private static readonly IPen LinePen = new ImmutablePen(Palette.Cyan, 2, lineJoin: PenLineJoin.Round);
    private static readonly IBrush Area = Palette.Fade(Color.FromArgb(80, 0, 229, 255), Color.FromArgb(0, 0, 229, 255));

    private readonly Words _words = new();
    private double[] _values = [];
    private double _top = 125;

    public RateGraph() => ClipToBounds = true;

    /// <summary>One value for each moment, the oldest first. 0 is rest.</summary>
    public void Show(double[] values)
    {
        _values = values;
        // The scale only grows at once. Otherwise it would jump up and down with every pause.
        double highest = values.DefaultIfEmpty(0).Max();
        _top = highest > _top || highest == 0 ? Math.Max(highest, 125) : _top + (Math.Max(highest, 125) - _top) * 0.05;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        double width = Bounds.Width, height = Bounds.Height, range = _top * 1.25;
        double Y(double value) => height - value / range * height;

        double last = double.MaxValue;
        foreach (double value in GridValues.Where(value => value <= range).Reverse())
        {
            // At 8000 Hz, the lines for the low rates would lie on top of each other.
            double y = Y(value);
            if (y - last < 18 && last != double.MaxValue) continue;
            last = y;
            context.DrawLine(Palette.Grid, new Point(0, y), new Point(width, y));
            _words.Make($"{value:0}", 10, Palette.Faint).Draw(context, new Point(2, y - 13));
        }

        if (_values.Length < 2 || _values.All(value => value == 0)) return;
        double step = width / (_values.Length - 1);
        var line = new StreamGeometry();
        var area = new StreamGeometry();
        using (StreamGeometryContext lineTo = line.Open(), areaTo = area.Open())
        {
            lineTo.BeginFigure(new Point(0, Y(_values[0])), false);
            areaTo.BeginFigure(new Point(0, height), true);
            for (int i = 0; i < _values.Length; i++)
            {
                lineTo.LineTo(new Point(i * step, Y(_values[i])));
                areaTo.LineTo(new Point(i * step, Y(_values[i])));
            }
            areaTo.LineTo(new Point(width, height));
            lineTo.EndFigure(false);
            areaTo.EndFigure(true);
        }
        context.DrawGeometry(Area, null, area);
        context.DrawGeometry(null, LinePen, line);
        context.DrawEllipse(Palette.Cyan, null, new Point(width - 4, Y(_values[^1])), 4, 4);
    }
}
