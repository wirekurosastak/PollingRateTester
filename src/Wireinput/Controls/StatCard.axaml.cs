using Avalonia.Controls;
using Avalonia.Media;

namespace Wireinput.Controls;

/// <summary>One number with its name.</summary>
public partial class StatCard : UserControl
{
    public StatCard() => InitializeComponent();

    public string? Label { get => tbLabel.Text; set => tbLabel.Text = value; }
    public string? Unit { get => tbUnit.Text; set => tbUnit.Text = value; }
    public string? Sub { get => tbSub.Text; set => tbSub.Text = value; }
    public IBrush? Colour { get => tbValue.Foreground; set => tbValue.Foreground = value; }
    public IBrush? Edge { get => card.BorderBrush; set => card.BorderBrush = value; }

    /// <summary>A dash while there's nothing to say.</summary>
    public string? Value
    {
        get => tbValue.Text;
        set
        {
            bool isEmpty = string.IsNullOrEmpty(value);
            tbValue.Text = isEmpty ? "–" : value;
            tbValue.Opacity = isEmpty ? 0.4 : 1;
        }
    }
}
