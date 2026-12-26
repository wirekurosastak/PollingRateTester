using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Wireinput.Measuring;

namespace Wireinput.Controls;

/// <summary>The way the mouse went. It fits itself into its place, whatever the sensitivity is.</summary>
public sealed class TrailView : Control
{
    /// <summary>The line fades in so many steps.</summary>
    private const int Pieces = 24;

    /// <summary>Fewer counts than this don't fill the place. Otherwise a trembling hand would look like an earthquake.</summary>
    private const double Smallest = 400;

    private const double Edge = 10;

    private static readonly IPen[] Pens = [.. Enumerable.Range(0, Pieces).Select(piece =>
    {
        double age = (double)piece / Pieces;
        byte Mix(byte from, byte to) => (byte)(from + (to - from) * age);
        Color from = Palette.CyanColor, to = Palette.PurpleColor;
        return new ImmutablePen(new ImmutableSolidColorBrush(Color.FromRgb(Mix(from.R, to.R), Mix(from.G, to.G), Mix(from.B, to.B)), 1 - age), 2, lineJoin: PenLineJoin.Round);
    })];

    private static readonly IBrush Halo = Palette.Shade(Palette.Cyan, 0.2);

    private Trail _trail = new();
    private double _left, _top, _right, _bottom;

    public TrailView() => ClipToBounds = true;

    public void Show(Trail trail)
    {
        _trail = trail;
        InvalidateVisual();
        if (trail.Points.Count == 0)
        {
            // A new test begins where the last one did.
            _left = _top = _right = _bottom = 0;
            return;
        }

        double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
        foreach (TrailPoint point in trail.Points)
        {
            left = Math.Min(left, point.X);
            top = Math.Min(top, point.Y);
            right = Math.Max(right, point.X);
            bottom = Math.Max(bottom, point.Y);
        }
        // The frame grows at once, so that nothing is ever outside. It shrinks slowly, because it would jump around otherwise.
        const double pace = 0.1;
        _left = Math.Min(left, _left + (left - _left) * pace);
        _top = Math.Min(top, _top + (top - _top) * pace);
        _right = Math.Max(right, _right + (right - _right) * pace);
        _bottom = Math.Max(bottom, _bottom + (bottom - _bottom) * pace);
    }

    public override void Render(DrawingContext context)
    {
        if (_trail.Points.Count < 2) return;
        double scale = Math.Min((Bounds.Width - 2 * Edge) / Math.Max(_right - _left, Smallest), (Bounds.Height - 2 * Edge) / Math.Max(_bottom - _top, Smallest));
        if (scale <= 0) return;
        Point At(TrailPoint point) => new(Bounds.Width / 2 + (point.X - (_left + _right) / 2) * scale, Bounds.Height / 2 + (point.Y - (_top + _bottom) / 2) * scale);

        TrailPoint newest = _trail.Points.Last();
        int piece = -1;
        Point last = default;
        StreamGeometry? line = null;
        StreamGeometryContext? draw = null;
        void End()
        {
            draw?.EndFigure(false);
            draw?.Dispose();
            if (line != null) context.DrawGeometry(null, Pens[piece], line);
        }
        foreach (TrailPoint point in _trail.Points)
        {
            Point here = At(point);
            int age = (int)Math.Min((newest.Time - point.Time) * Pieces / Trail.Length, Pieces - 1);
            if (age != piece)
            {
                draw?.LineTo(here);
                End();
                piece = age;
                line = new StreamGeometry();
                draw = line.Open();
                draw.BeginFigure(here, false);
                last = here;
            }
            // At 8000 Hz, hundreds of reports can be on the same pixel.
            else if (Math.Abs(here.X - last.X) + Math.Abs(here.Y - last.Y) >= 1)
            {
                draw!.LineTo(here);
                last = here;
            }
        }
        End();
        context.DrawEllipse(Halo, null, At(newest), 9, 9);
        context.DrawEllipse(Palette.Cyan, null, At(newest), 4, 4);
    }
}
