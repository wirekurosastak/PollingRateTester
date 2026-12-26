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
    private readonly List<(Ellipse Dot, TextBlock Text)> _lines = [];

    public FindingsView() => Spacing = 8;

    /// <summary>The lines stay, and only their words change. Some have numbers in them that change all the time.</summary>
    public void Show(List<Finding> findings)
    {
        while (_lines.Count < findings.Count) AddLine();
        while (_lines.Count > findings.Count)
        {
            _lines.RemoveAt(_lines.Count - 1);
            Children.RemoveAt(Children.Count - 1);
        }
        for (int i = 0; i < _lines.Count; i++)
        {
            var (dot, text) = _lines[i];
            Finding finding = findings[i];
            dot.Fill = finding.Level switch { FindingLevel.Good => Palette.Green, FindingLevel.Notice => Palette.Orange, _ => Palette.Red };
            text.Text = finding.Text;
        }
    }

    private void AddLine()
    {
        var dot = new Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 5, 9, 0), VerticalAlignment = VerticalAlignment.Top };
        var text = new TextBlock { FontSize = 13, TextWrapping = TextWrapping.Wrap, Foreground = Palette.Ink };
        DockPanel.SetDock(dot, Dock.Left);
        Children.Add(new DockPanel { Children = { dot, text } });
        _lines.Add((dot, text));
    }
}
