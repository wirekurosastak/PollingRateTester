using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using Wireinput.Input;
using Wireinput.Measuring;

namespace Wireinput.Controls;

/// <summary>
/// The mouse from above. What's pressed lights up, what works stays green, and what bounced turns red. What should be tried
/// next is purple.
/// </summary>
public sealed class MouseView : Control
{
    // The picture is 100 wide and 170 high. It's drawn as large as there's room, with words on both sides.
    private const double Across = 100, Down = 170, RoomForWords = 150;

    /// <summary>How long an arrow stays bright after a step of the wheel, in microseconds.</summary>
    private const long Flash = 150_000;

    private static readonly Geometry
        Body = Geometry.Parse("M50,0 C74,0 90,8 93,34 C95,52 90,70 90,88 C90,104 96,118 94,134 C91,158 72,170 50,170 C28,170 9,158 6,134 C4,118 10,104 10,88 C10,70 5,52 7,34 C10,8 26,0 50,0 Z"),
        LeftButton = InBody("M0,0 H49 V11 C44,11 41,14 41,19 V58 C41,63 44,66 49,66 V77 C34,77 16,75 0,67 Z"),
        RightButton = InBody("M100,0 H51 V11 C56,11 59,14 59,19 V58 C59,63 56,66 51,66 V77 C66,77 84,75 100,67 Z"),
        ArrowUp = Geometry.Parse("M46.5,18.5 L50,15 L53.5,18.5"),
        ArrowDown = Geometry.Parse("M46.5,58.5 L50,62 L53.5,58.5");

    private static readonly RoundedRect
        Wheel = new(new Rect(44.5, 22, 11, 33), 5),
        Forward = new(new Rect(4, 80, 9.5, 18), 3.5),
        Back = new(new Rect(4, 100, 9.5, 18), 3.5);

    private static readonly IBrush Shell = Palette.Fade(Color.FromRgb(30, 30, 52), Color.FromRgb(20, 20, 33));

    private readonly Words _words = new();
    private Dictionary<int, ClickResult> _buttons = [];
    private WheelAnalyzer _wheel = new();
    private Press? _last;
    private MousePart? _next;
    private long _now;

    /// <summary>How a part looks, after what has arrived from it.</summary>
    private readonly record struct Look(IImmutableSolidColorBrush Colour, bool IsDown)
    {
        public Look(bool isDown, bool isBad, bool works, bool isNext)
            : this(isBad ? Palette.Red : works ? Palette.Green : isNext ? Palette.Purple : Palette.Line, isDown)
        {
        }

        private bool IsUntouched => Colour == Palette.Line;

        public IBrush Fill => IsDown ? Palette.Cyan : IsUntouched ? Palette.Key : Palette.Shade(Colour, 0.22);
        public IPen Edge(double size) => new ImmutablePen(Colour, (IsUntouched ? 1 : 1.5) / size, lineJoin: PenLineJoin.Round);

        /// <summary>For thin lines. The colour of an untouched edge would be hard to see there.</summary>
        public IImmutableSolidColorBrush Line => IsDown ? Palette.Cyan : IsUntouched ? Palette.Shade(Palette.Faint, 0.5) : Colour;
    }

    /// <summary>A mouse can also send keys. Its macro buttons work like that.</summary>
    public static string NameOf(int code) => code is >= Keys.FirstMouseButton and <= Keys.LastMouseButton ? Texts.MouseButton(code) : KeyboardView.PrintedOn(code);

    public void Show(Dictionary<int, ClickResult> buttons, WheelAnalyzer wheel, Press? last, MousePart? next, long now)
    {
        (_buttons, _wheel, _last, _next, _now) = (buttons, wheel, last, next, now);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        double size = Math.Min(Bounds.Height / Down, (Bounds.Width - 2 * RoomForWords) / Across);
        if (size <= 0) return;
        Matrix place = Matrix.CreateScale(size, size) * Matrix.CreateTranslation((Bounds.Width - Across * size) / 2, (Bounds.Height - Down * size) / 2);
        Point At(double x, double y) => place.Transform(new Point(x, y));

        DrawMouse(context, place, size);
        // The words stay the same size, however large the mouse is.
        const double apart = 22;
        double before = At(0, 0).X - apart, after = At(Across, 0).X + apart;
        Label(context, before, At(26, 22), 0, Button(0), MousePart.Left);
        Label(context, before, At(8.75, 89), -12, Button(4), MousePart.Sides);
        Label(context, before, At(8.75, 109), 12, Button(3), MousePart.Sides);
        Label(context, after, At(74, 22), 0, Button(1), MousePart.Right);
        LabelWheel(context, after, At(50, 70), At(50, 87).Y);
        if (_last is { } last) WriteOnPalm(context, last, At(50, 128), Across * size * 0.8);
    }

    private ClickResult Button(int number) => _buttons.GetValueOrDefault(Keys.FirstMouseButton + number, new ClickResult(Keys.FirstMouseButton + number, false, 0, 0, null));

    private Look LookOf(ClickResult button, MousePart part) => new(button.IsDown, button.Bounces > 0, button.Presses > 0, _next == part);

    private void DrawMouse(DrawingContext context, Matrix place, double size)
    {
        using var _ = context.PushTransform(place);
        context.DrawGeometry(Shell, new ImmutablePen(Palette.Shade(Palette.Faint, 0.55), 1.5 / size), Body);
        foreach (var (shape, button, part) in ((Geometry, int, MousePart)[])[(LeftButton, 0, MousePart.Left), (RightButton, 1, MousePart.Right)])
        {
            Look look = LookOf(Button(button), part);
            context.DrawGeometry(look.Fill, look.Edge(size), shape);
        }
        foreach (var (shape, button, part) in ((RoundedRect, int, MousePart)[])[(Wheel, 2, MousePart.Middle), (Back, 3, MousePart.Sides), (Forward, 4, MousePart.Sides)])
        {
            Look look = LookOf(Button(button), part);
            context.DrawRectangle(look.Fill, look.Edge(size), shape);
        }

        // The ridges of the wheel move along with it, by a third of their distance for each step.
        const double apart = 4.5;
        double moved = ((_wheel.Down - _wheel.Up) % 3 + 3) % 3 * apart / 3;
        var ridge = new ImmutablePen(Button(2).IsDown ? Palette.Dark : Palette.Shade(Palette.Faint, 0.5), 1 / size);
        using (context.PushClip(Wheel))
        {
            for (double y = Wheel.Rect.Top + moved; y < Wheel.Rect.Bottom; y += apart)
                context.DrawLine(ridge, new Point(Wheel.Rect.Left, y), new Point(Wheel.Rect.Right, y));
        }

        int turning = _now - _wheel.LastStep.Time < Flash ? _wheel.LastStep.Direction : 0;
        foreach (var (arrow, direction, works, part) in ((Geometry, int, bool, MousePart)[])[(ArrowUp, 1, _wheel.WorksUp, MousePart.WheelUp), (ArrowDown, -1, _wheel.WorksDown, MousePart.WheelDown)])
            context.DrawGeometry(null, new ImmutablePen(new Look(turning == direction, false, works, _next == part).Line, 2 / size, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), arrow);
    }

    /// <summary>The name of a button and how often it was pressed, with a line to it. The words are to the left or to the right of the mouse.</summary>
    private void Label(DrawingContext context, double x, Point part, double lower, ClickResult button, MousePart kind)
    {
        double y = part.Y + lower, side = x < part.X ? 1 : -1;
        DrawLine(context, LookOf(button, kind), part, new Point(x + side * 18, y), new Point(x + side * 8, y));
        TextLayout name = Quiet(NameOf(button.Code)), count = Count(button.Presses);
        Write(context, side > 0 ? x - WidthOf(name, count) : x, y, name, count);
        if (button.Bounces == 0) return;
        TextLayout fault = Fault(Texts.Bounced(button.Bounces));
        Write(context, side > 0 ? x - fault.Width : x, y + NextFault, fault);
    }

    /// <summary>The wheel is also a button, and it turns. The line to it goes down between the two buttons, and then along below the right one.</summary>
    private void LabelWheel(DrawingContext context, double x, Point part, double y)
    {
        const double next = 21;
        ClickResult middle = Button(2);
        var lines = new List<(double Lower, TextLayout[] Words)> { (0, [Quiet(NameOf(middle.Code)), Count(middle.Presses)]) };
        if (middle.Bounces > 0) lines.Add((NextFault, [Fault(Texts.Bounced(middle.Bounces))]));
        lines.Add((next, [Quiet(Texts.Wheel), Quiet("↑"), Count(_wheel.Up), Quiet("↓"), Count(_wheel.Down)]));
        if (_wheel.Left + _wheel.Right > 0) lines.Add((next, [Quiet(Texts.Sideways), Quiet("←"), Count(_wheel.Left), Quiet("→"), Count(_wheel.Right)]));
        if (_wheel.WrongWay > 0) lines.Add((NextFault, [Fault(Texts.WrongWay(_wheel.WrongWay))]));

        // In a small window, a wheel with many problems needs more room than there is below.
        y = Math.Min(y, Bounds.Height - lines.Sum(line => line.Lower) - next / 2);
        bool isAsked = _next is MousePart.Middle or MousePart.WheelUp or MousePart.WheelDown;
        bool works = !isAsked && (middle.Presses > 0 || _wheel.WorksUp || _wheel.WorksDown);
        DrawLine(context, new Look(false, middle.Bounces > 0 || _wheel.WrongWay > 0, works, isAsked), part, part.WithY(y), new Point(x - 8, y));
        foreach (var (lower, words) in lines) Write(context, x, y += lower, words);
    }

    /// <summary>The newest press, and how long it was held. It isn't written where there's no room for it.</summary>
    private void WriteOnPalm(DrawingContext context, Press press, Point palm, double room)
    {
        double held = ((press.Released ?? _now) - press.Pressed) / 1000.0;
        TextLayout name = _words.Make(NameOf(press.Code), 15, press.Released == null ? Palette.Cyan : Palette.Ink, FontWeight.SemiBold);
        TextLayout time = _words.Make(Texts.Held(held < 1000 ? $"{held:0} ms" : $"{held / 1000:0.0} s"), 12, Palette.Faint);
        if (Math.Max(name.Width, time.Width) > room) return;
        name.Draw(context, palm - new Point(name.Width / 2, name.Height));
        time.Draw(context, palm + new Point(-time.Width / 2, 3));
    }

    private static void DrawLine(DrawingContext context, Look look, Point part, Point corner, Point end)
    {
        var pen = new ImmutablePen(look.Line, 1);
        context.DrawLine(pen, part, corner);
        context.DrawLine(pen, corner, end);
        context.DrawEllipse(look.Line, null, part, 2.5, 2.5);
    }

    private TextLayout Quiet(string text) => _words.Make(text, 13, Palette.Faint);
    private TextLayout Count(int count) => _words.Make(count > 0 ? $"{count}" : "–", 15, count > 0 ? Palette.Ink : Palette.Faint, FontWeight.SemiBold);
    private TextLayout Fault(string text) => _words.Make(text, 12, Palette.Red, FontWeight.Medium);

    /// <summary>Between two words, and from a line down to what's wrong.</summary>
    private const double Gap = 7, NextFault = 16;

    private static double WidthOf(params TextLayout[] words) => words.Sum(word => word.Width) + Gap * (words.Length - 1);

    /// <summary>Writes words of different sizes on one line.</summary>
    private static void Write(DrawingContext context, double x, double y, params TextLayout[] words)
    {
        double line = y + words.Max(word => word.Baseline) - words.Max(word => word.Height) / 2;
        foreach (TextLayout word in words)
        {
            word.Draw(context, new Point(x, line - word.Baseline));
            x += word.Width + Gap;
        }
    }

    private static Geometry InBody(string shape) => new CombinedGeometry(GeometryCombineMode.Intersect, Body, Geometry.Parse(shape));
}
