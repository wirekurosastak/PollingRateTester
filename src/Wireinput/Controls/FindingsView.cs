using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace Wireinput.Controls;

public enum FindingLevel { Good, Notice, Bad }

/// <summary>One thing the test found out, in words.</summary>
public readonly record struct Finding(FindingLevel Level, string Text);

/// <summary>What the numbers mean.</summary>
public sealed class FindingsView : StackPanel
{
    private List<Finding> _shown = [];

    public FindingsView() => Spacing = 8;

    public void Show(List<Finding> findings)
    {
        if (findings.SequenceEqual(_shown)) return;
        _shown = findings;
        Children.Clear();
        foreach (Finding finding in findings)
        {
            var dot = new Ellipse
            {
                Width = 8, Height = 8, Margin = new Thickness(0, 5, 9, 0), VerticalAlignment = VerticalAlignment.Top,
                Fill = finding.Level switch { FindingLevel.Good => Palette.Green, FindingLevel.Notice => Palette.Orange, _ => Palette.Red },
            };
            var text = new TextBlock { Text = finding.Text, FontSize = 13, TextWrapping = TextWrapping.Wrap, Foreground = Palette.Ink };
            DockPanel.SetDock(dot, Dock.Left);
            Children.Add(new DockPanel { Children = { dot, text } });
        }
    }
}
