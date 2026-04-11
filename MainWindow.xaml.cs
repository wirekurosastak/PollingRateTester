using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace PollingRateTester
{
    public partial class MainWindow : Window
    {
        // ──────────────────────────────────────────────────────────────
        //  Win32 Raw Input
        // ──────────────────────────────────────────────────────────────
        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTDEVICE
        {
            public ushort usUsagePage;
            public ushort usUsage;
            public uint   dwFlags;
            public IntPtr hwndTarget;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTHEADER
        {
            public uint   dwType;
            public uint   dwSize;
            public IntPtr hDevice;
            public IntPtr wParam;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWMOUSE
        {
            public ushort usFlags;
            public uint   ulButtons;          // overlaps usButtonFlags + usButtonData
            public ushort usButtonFlags;
            public ushort usButtonData;
            public uint   ulRawButtons;
            public int    lLastX;
            public int    lLastY;
            public uint   ulExtraInformation;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUT
        {
            public RAWINPUTHEADER header;
            public RAWMOUSE       mouse;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterRawInputDevices(
            [MarshalAs(UnmanagedType.LPArray)] RAWINPUTDEVICE[] pRawInputDevices,
            uint uiNumDevices, uint cbSize);

        [DllImport("user32.dll")]
        private static extern uint GetRawInputData(
            IntPtr hRawInput, uint uiCommand,
            out RAWINPUT pData, ref uint pcbSize, uint cbSizeHeader);

        private const uint RIM_TYPEMOUSE    = 0;
        private const uint WM_INPUT         = 0x00FF;
        private const uint RIDEV_INPUTSINK  = 0x00000100;
        private const uint RID_INPUT        = 0x10000003;

        // ──────────────────────────────────────────────────────────────
        //  State
        // ──────────────────────────────────────────────────────────────
        private readonly Stopwatch _sw = Stopwatch.StartNew();

        // All inter-event intervals (µs) within a rolling 3-second window
        private readonly Queue<(long ticks, double intervalMs)> _intervals
            = new Queue<(long, double)>();

        // Graph history: one sample per UI refresh (~60 ms)
        private readonly Queue<double> _graphHistory = new Queue<double>();
        private const int GraphMaxSamples = 120;   // 120 × ~60 ms = ~7 s visible

        private long   _lastTick = -1;
        private double _maxHz    = 0;
        private double _minHz    = double.MaxValue;
        private long   _totalSamples = 0;
        private bool   _capturing = false;

        // Rolling 1-second bucket counters
        private readonly Queue<long> _recentTicks = new Queue<long>();     // tick of each event

        private readonly DispatcherTimer _uiTimer = new DispatcherTimer();

        // ──────────────────────────────────────────────────────────────
        //  Init
        // ──────────────────────────────────────────────────────────────
        public MainWindow()
        {
            InitializeComponent();
            Loaded += OnLoaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            // Hook into the Win32 message pump
            var src = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            src.AddHook(WndProc);

            RegisterMouse();

            _uiTimer.Interval = TimeSpan.FromMilliseconds(60);
            _uiTimer.Tick += UiTimer_Tick;
            _uiTimer.Start();

            SetStatus(false, "Waiting for mouse movement…");
        }

        private void RegisterMouse()
        {
            var rid = new RAWINPUTDEVICE[]
            {
                new RAWINPUTDEVICE
                {
                    usUsagePage = 0x01,          // Generic Desktop Controls
                    usUsage     = 0x02,          // Mouse
                    dwFlags     = RIDEV_INPUTSINK,
                    hwndTarget  = new WindowInteropHelper(this).Handle
                }
            };
            RegisterRawInputDevices(rid, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE)));
        }

        // ──────────────────────────────────────────────────────────────
        //  Raw Input processing
        // ──────────────────────────────────────────────────────────────
        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_INPUT)
            {
                uint size = (uint)Marshal.SizeOf(typeof(RAWINPUT));
                GetRawInputData(lParam, RID_INPUT, out var raw, ref size,
                                (uint)Marshal.SizeOf(typeof(RAWINPUTHEADER)));

                if (raw.header.dwType == RIM_TYPEMOUSE)
                    ProcessMouseEvent();
            }
            return IntPtr.Zero;
        }

        private void ProcessMouseEvent()
        {
            if (!_capturing) return;

            long now = _sw.ElapsedTicks;
            _totalSamples++;

            // Track recent events for 1-second Hz calculation
            _recentTicks.Enqueue(now);
            long cutoff = now - Stopwatch.Frequency;   // 1 second ago
            while (_recentTicks.Count > 0 && _recentTicks.Peek() < cutoff)
                _recentTicks.Dequeue();

            // Inter-event interval
            if (_lastTick >= 0)
            {
                double intervalMs = (now - _lastTick) * 1000.0 / Stopwatch.Frequency;
                if (intervalMs > 0)
                {
                    long windowTicks = now - (long)(3.0 * Stopwatch.Frequency);
                    while (_intervals.Count > 0 && _intervals.Peek().ticks < windowTicks)
                        _intervals.Dequeue();
                    _intervals.Enqueue((now, intervalMs));
                }
            }
            _lastTick = now;
        }

        // ──────────────────────────────────────────────────────────────
        //  UI refresh
        // ──────────────────────────────────────────────────────────────
        private void UiTimer_Tick(object? sender, EventArgs e)
        {
            if (!_capturing) return;

            // Events in the last 1 second
            long now  = _sw.ElapsedTicks;
            long cut1 = now - Stopwatch.Frequency;
            int  eventsInLastSec = _recentTicks.Count(t => t >= cut1);

            double currentHz  = eventsInLastSec;
            double averageHz  = currentHz;  // same source, per-second count

            // Derived from interval list for more granular average
            var snapIntervals = _intervals.ToArray();
            double avgIntervalMs = snapIntervals.Length > 0
                ? snapIntervals.Average(x => x.intervalMs)
                : 0;
            double intervalHz = avgIntervalMs > 0 ? 1000.0 / avgIntervalMs : 0;

            // Use interval-based for average (more accurate), count-based for display
            double displayHz  = eventsInLastSec;
            double displayAvg = intervalHz > 0 ? intervalHz : eventsInLastSec;

            if (displayHz > 0)
            {
                _maxHz = Math.Max(_maxHz, displayHz);
                if (_minHz == double.MaxValue)
                    _minHz = displayHz;
                else
                    _minHz = Math.Min(_minHz, displayHz);
            }

            // Update stat cards
            tbCurrent.Text = displayHz   > 0 ? $"{displayHz:0}"   : "—";
            tbAverage.Text = displayAvg  > 0 ? $"{displayAvg:0}"  : "—";
            tbMax.Text     = _maxHz      > 0 ? $"{_maxHz:0}"      : "—";
            tbMin.Text     = (_minHz < double.MaxValue) ? $"{_minHz:0}" : "—";

            // Status
            string bracket = GuessBracket(displayAvg);
            tbCurrentSub.Text = bracket.Length > 0 ? bracket : "polling rate";

            runSamples.Text = _totalSamples.ToString("N0");

            // Jitter = std-dev of intervals
            if (snapIntervals.Length > 2)
            {
                double mean = avgIntervalMs;
                double variance = snapIntervals.Average(x => Math.Pow(x.intervalMs - mean, 2));
                double stddev = Math.Sqrt(variance);
                runJitter.Text = stddev.ToString("F2");
            }

            // Graph
            _graphHistory.Enqueue(displayHz);
            while (_graphHistory.Count > GraphMaxSamples)
                _graphHistory.Dequeue();

            DrawGraph();
            DrawHistogram(snapIntervals);
        }

        private static string GuessBracket(double hz)
        {
            if (hz <= 0)   return "";
            if (hz < 150)  return "≈ 125 Hz";
            if (hz < 350)  return "≈ 250 Hz";
            if (hz < 750)  return "≈ 500 Hz";
            if (hz < 1500) return "≈ 1000 Hz";
            if (hz < 3000) return "≈ 2000 Hz";
            if (hz < 6000) return "≈ 4000 Hz";
            return "≈ 8000 Hz";
        }

        // ──────────────────────────────────────────────────────────────
        //  Graph drawing
        // ──────────────────────────────────────────────────────────────
        private void DrawGraph()
        {
            graphCanvas.Children.Clear();

            double w = graphCanvas.ActualWidth;
            double h = graphCanvas.ActualHeight;
            if (w <= 0 || h <= 0) return;

            var data = _graphHistory.ToArray();
            if (data.Length < 2) return;

            double maxVal = Math.Max(data.Max(), 100);
            double rangeTop = maxVal * 1.25;

            // Grid lines
            double[] gridVals = { 125, 250, 500, 1000, 2000, 4000, 8000 };
            foreach (double gv in gridVals)
            {
                if (gv > rangeTop) break;
                double gy = h - (gv / rangeTop) * h;
                var line = new Line
                {
                    X1 = 0, X2 = w,
                    Y1 = gy, Y2 = gy,
                    Stroke = new SolidColorBrush(Color.FromArgb(35, 110, 110, 154)),
                    StrokeThickness = 1,
                    StrokeDashArray = new DoubleCollection { 4, 4 }
                };
                graphCanvas.Children.Add(line);

                var lbl = new TextBlock
                {
                    Text = $"{gv:0}",
                    Foreground = new SolidColorBrush(Color.FromArgb(100, 110, 110, 154)),
                    FontSize = 10
                };
                Canvas.SetLeft(lbl, 2);
                Canvas.SetTop(lbl, gy - 12);
                graphCanvas.Children.Add(lbl);
            }

            // Build path points
            double stepX = w / (GraphMaxSamples - 1);
            int startIdx = GraphMaxSamples - data.Length;

            var pts = new Point[data.Length];
            for (int i = 0; i < data.Length; i++)
            {
                double x = (startIdx + i) * stepX;
                double y = h - (data[i] / rangeTop) * h;
                pts[i] = new Point(x, y);
            }

            // Filled area (gradient)
            var areaPoly = new Polygon
            {
                Fill = new LinearGradientBrush(
                    Color.FromArgb(80, 0, 229, 255),
                    Color.FromArgb(0,  0, 229, 255),
                    new Point(0, 0), new Point(0, 1)),
                StrokeThickness = 0
            };
            var areaPts = new PointCollection();
            areaPts.Add(new Point(pts[0].X, h));
            foreach (var p in pts) areaPts.Add(p);
            areaPts.Add(new Point(pts[pts.Length - 1].X, h));
            areaPoly.Points = areaPts;
            graphCanvas.Children.Add(areaPoly);

            // Line
            var pg = new PathGeometry();
            var figure = new PathFigure { StartPoint = pts[0] };
            for (int i = 1; i < pts.Length; i++)
                figure.Segments.Add(new LineSegment(pts[i], true));
            pg.Figures.Add(figure);

            var linePath = new System.Windows.Shapes.Path
            {
                Data   = pg,
                Stroke = new SolidColorBrush(Color.FromRgb(0, 229, 255)),
                StrokeThickness = 2,
                StrokeLineJoin  = PenLineJoin.Round
            };
            graphCanvas.Children.Add(linePath);

            // Dot at latest point
            var dot = new Ellipse
            {
                Width = 8, Height = 8,
                Fill  = new SolidColorBrush(Color.FromRgb(0, 229, 255))
            };
            Canvas.SetLeft(dot, pts[pts.Length - 1].X - 4);
            Canvas.SetTop( dot, pts[pts.Length - 1].Y - 4);
            graphCanvas.Children.Add(dot);
        }

        // ──────────────────────────────────────────────────────────────
        //  Histogram drawing
        // ──────────────────────────────────────────────────────────────
        private void DrawHistogram((long ticks, double intervalMs)[] intervals)
        {
            histCanvas.Children.Clear();

            double w = histCanvas.ActualWidth;
            double h = histCanvas.ActualHeight;
            if (w <= 0 || h <= 0 || intervals.Length < 5) return;

            // Bucket by Hz equivalents
            var hzCounts = new Dictionary<int, int>();
            foreach (var iv in intervals)
            {
                if (iv.intervalMs <= 0) continue;
                int hz = (int)Math.Round(1000.0 / iv.intervalMs);
                // group to nearest 50
                int bucket = ((hz + 25) / 50) * 50;
                if (!hzCounts.ContainsKey(bucket)) hzCounts[bucket] = 0;
                hzCounts[bucket]++;
            }

            if (hzCounts.Count == 0) return;

            var sorted = hzCounts.OrderBy(kv => kv.Key).ToList();
            int maxCount = sorted.Max(kv => kv.Value);
            int bins = sorted.Count;
            double barW = Math.Max(2, (w - (bins + 1) * 3) / bins);
            double totalW = bins * (barW + 3) + 3;
            double offsetX = (w - totalW) / 2;

            for (int i = 0; i < sorted.Count; i++)
            {
                var (hz, count) = sorted[i];
                double fraction = (double)count / maxCount;
                double bh = fraction * (h - 24);
                double bx = offsetX + 3 + i * (barW + 3);
                double by = h - 20 - bh;

                // Bar
                byte alpha = (byte)(180 + (int)(75 * fraction));
                var bar = new Rectangle
                {
                    Width  = barW,
                    Height = Math.Max(2, bh),
                    Fill   = new LinearGradientBrush(
                                 Color.FromArgb(alpha, 124, 77, 255),
                                 Color.FromArgb((byte)(alpha / 2), 0, 229, 255),
                                 90),
                    RadiusX = 2, RadiusY = 2
                };
                Canvas.SetLeft(bar, bx);
                Canvas.SetTop( bar, by);
                histCanvas.Children.Add(bar);

                // Label (only if bar is wide enough)
                if (barW >= 24)
                {
                    var lbl = new TextBlock
                    {
                        Text       = hz >= 1000 ? $"{hz/1000}k" : hz.ToString(),
                        FontSize   = 9,
                        Foreground = new SolidColorBrush(Color.FromArgb(160, 232, 232, 255))
                    };
                    Canvas.SetLeft(lbl, bx + barW / 2 - 8);
                    Canvas.SetTop( lbl, h - 18);
                    histCanvas.Children.Add(lbl);
                }
            }
        }

        // ──────────────────────────────────────────────────────────────
        //  Controls
        // ──────────────────────────────────────────────────────────────
        private void BtnStart_Click(object sender, RoutedEventArgs e)
        {
            if (_capturing)
            {
                _capturing = false;
                btnStart.Content = "Start Capture";
                SetStatus(false, "Paused");
            }
            else
            {
                _capturing = true;
                btnStart.Content = "Pause";
                SetStatus(true, "Capturing raw mouse input…");
            }
        }

        private void BtnReset_Click(object sender, RoutedEventArgs e)
        {
            _intervals.Clear();
            _graphHistory.Clear();
            _recentTicks.Clear();
            _lastTick = -1;
            _maxHz    = 0;
            _minHz    = double.MaxValue;
            _totalSamples = 0;

            tbCurrent.Text = "—";
            tbAverage.Text = "—";
            tbMax.Text     = "—";
            tbMin.Text     = "—";
            tbCurrentSub.Text = "polling rate";
            runSamples.Text   = "0";
            runJitter.Text    = "0.0";

            graphCanvas.Children.Clear();
            histCanvas.Children.Clear();

            if (!_capturing)
                SetStatus(false, "Reset — move your mouse to start");
        }

        private void SetStatus(bool active, string message)
        {
            tbStatus.Text   = message;
            tbStatus.Foreground = active
                ? new SolidColorBrush(Color.FromRgb(0, 230, 118))
                : new SolidColorBrush(Color.FromRgb(110, 110, 154));
            statusDot.Fill = active
                ? new SolidColorBrush(Color.FromRgb(0, 230, 118))
                : new SolidColorBrush(Color.FromRgb(110, 110, 154));
        }
    }
}