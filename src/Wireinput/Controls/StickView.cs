using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Wireinput.Measuring;

namespace Wireinput.Controls;

/// <summary>A stick from above: where it is, how far it reached in each direction, and where it came to rest.</summary>
public sealed class StickView : Control
{
    private static readonly IPen Circle = new ImmutablePen(Palette.Line, 1.5), EdgePen = new ImmutablePen(Palette.Cyan, 1.5),
        Zone = new ImmutablePen(Palette.Shade(Palette.Orange, 0.8), 1, new ImmutableDashStyle([3, 3], 0));

    private static readonly IBrush Reached = Palette.Shade(Palette.Cyan, 0.12);

    private StickAnalyzer? _stick;

    public void Show(StickAnalyzer stick)
    {
        _stick = stick;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        // Some sticks reach a little farther than the circle.
        double radius = Math.Min(Bounds.Width, Bounds.Height) / 2 / 1.15;
        var centre = new Point(Bounds.Width / 2, Bounds.Height / 2);
        context.DrawEllipse(Palette.Dark, Circle, centre, radius, radius);
        context.DrawLine(Palette.Grid, centre - new Point(radius, 0), centre + new Point(radius, 0));
        context.DrawLine(Palette.Grid, centre - new Point(0, radius), centre + new Point(0, radius));
        if (_stick == null) return;

        for (int i = 0; i < StickAnalyzer.Sectors; i++)
        {
            double reach = _stick.Edge[i] * radius;
            if (reach == 0) continue;
            const double half = Math.PI / StickAnalyzer.Sectors;
            double angle = i * 2 * half;
            Point from = centre + new Point(Math.Cos(angle - half), Math.Sin(angle - half)) * reach, to = centre + new Point(Math.Cos(angle + half), Math.Sin(angle + half)) * reach;
            var slice = new StreamGeometry();
            using (StreamGeometryContext draw = slice.Open())
            {
                draw.BeginFigure(centre, true);
                draw.LineTo(from);
                draw.LineTo(to);
                draw.EndFigure(true);
            }
            context.DrawGeometry(Reached, null, slice);
            context.DrawLine(EdgePen, from, to);
        }

        if (_stick.RestingPlaces.Count > 0) context.DrawEllipse(null, Zone, centre, _stick.DeadZone * radius, _stick.DeadZone * radius);
        foreach (StickPoint place in _stick.RestingPlaces)
            context.DrawEllipse(Palette.Orange, null, centre + new Point(place.X, place.Y) * radius, 2.5, 2.5);
        context.DrawEllipse(Palette.Ink, null, centre + new Point(_stick.Position.X, _stick.Position.Y) * radius, 6, 6);
    }
}
