using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Wireinput.Measuring;

namespace Wireinput.Controls;

/// <summary>Buttons as small signs: how often each was pressed, whether it's down now, and whether it bounced.</summary>
public sealed class ButtonChips : WrapPanel
{
    private readonly Dictionary<int, (Border Sign, TextBlock Text)> _signs = [];

    public void Show(IEnumerable<ClickResult> buttons, Func<int, string> nameOf)
    {
        foreach (ClickResult button in buttons)
        {
            if (!_signs.TryGetValue(button.Code, out var sign))
            {
                var text = new TextBlock { FontSize = 12, FontWeight = FontWeight.Medium, VerticalAlignment = VerticalAlignment.Center };
                sign = (new Border { Child = text, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 0), Height = 28, Margin = new Thickness(0, 0, 6, 6) }, text);
                _signs[button.Code] = sign;
                Children.Add(sign.Sign);
            }
            var colour = button.Bounces > 0 ? Palette.Red : button.Presses > 0 ? Palette.Green : Palette.Line;
            string count = button.Presses == 0 ? "" : button.Bounces == 0 ? $"  {button.Presses}" : $"  {button.Presses}, {Texts.Bounced(button.Bounces)}";
            sign.Text.Text = nameOf(button.Code) + count;
            sign.Text.Foreground = button.IsDown ? Palette.Dark : button.Presses > 0 ? Palette.Ink : Palette.Faint;
            sign.Sign.BorderBrush = colour;
            sign.Sign.Background = button.IsDown ? Palette.Cyan : button.Presses > 0 ? Palette.Shade(colour, 0.15) : Palette.Key;
        }
    }

    public void Clear()
    {
        Children.Clear();
        _signs.Clear();
    }
}
