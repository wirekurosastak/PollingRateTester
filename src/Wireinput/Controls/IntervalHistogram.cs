using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Wireinput.Measuring;

namespace Wireinput.Controls;

/// <summary>How long the waits between two reports are. A good mouse has a single peak, exactly where its rate says.</summary>
public sealed class IntervalHistogram : Control
{
    private const double Labels = 20;
    private static readonly IBrush Bar = Palette.Fade(Palette.PurpleColor, Color.FromArgb(140, 0, 229, 255));

    private readonly Words _words = new();
    private int[] _bins = [];
    private int _nominalHz;

    public void Show(int[] bins, int nominalHz)
    {
        _bins = bins;
        _nominalHz = nominalHz;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        double width = Bounds.Width, height = Bounds.Height - Labels;
        int highest = _bins.DefaultIfEmpty(0).Max();
        if (_nominalHz == 0 || highest == 0 || height <= 0) return;

        double step = width / _bins.Length;
        // The interval it should be, and twice as long: that's a missed report.
        for (int times = 1; times <= 2; times++)
        {
            double x = (times / RateMeter.HistogramRange * _bins.Length + 0.5) * step;
            context.DrawLine(Palette.Grid, new Point(x, 0), new Point(x, height));
            TextLayout label = _words.Make(Duration(times * 1e6 / _nominalHz), 10, Palette.Faint);
            label.Draw(context, new Point(x - label.Width / 2, height + 6));
        }

        for (int i = 0; i < _bins.Length; i++)
        {
            if (_bins[i] == 0) continue;
            // A single late report among thousands should still be seen.
            double tall = Math.Max(2, height * _bins[i] / highest);
            context.DrawRectangle(Bar, null, new RoundedRect(new Rect(i * step + 0.5, height - tall, Math.Max(1, step - 1), tall), 1.5));
        }
    }

    private static string Duration(double microseconds) => microseconds < 1000 ? $"{microseconds:0} µs" : $"{microseconds / 1000:0.##} ms";
}
