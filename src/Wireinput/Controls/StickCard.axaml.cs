using Avalonia.Controls;
using Wireinput.Measuring;

namespace Wireinput.Controls;

/// <summary>A stick with its picture and its numbers.</summary>
public partial class StickCard : UserControl
{
    /// <summary>So much of the edge has to be visited before its shape means anything.</summary>
    public const double WholeTurn = 0.9;

    public StickCard() => InitializeComponent();

    public string? Label { get => tbLabel.Text; set => tbLabel.Text = value; }

    public void Show(StickAnalyzer stick)
    {
        view.Show(stick);
        bool hasRested = stick.RestingPlaces.Count > 0;
        tbDrift.Text = hasRested ? $"{stick.Drift * 100:0.0} %" : "—";
        tbDrift.Foreground = !hasRested ? Palette.Ink : stick.Drift < 0.05 ? Palette.Green : stick.Drift < 0.12 ? Palette.Orange : Palette.Red;
        tbZone.Text = hasRested ? $"{stick.DeadZone * 100:0} %" : "—";
        tbCircle.Text = stick.Coverage >= WholeTurn ? $"{stick.CircularityError * 100:0.0} %" : "—";
    }
}
