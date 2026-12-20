// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class LineStylesExample : Page
{
    public static readonly DependencyProperty PenThicknessProperty = DependencyProperty.Register(
        nameof(PenThickness), typeof(double), typeof(LineStylesExample), new PropertyMetadata(2.5d));

    public double PenThickness
    {
        get => (double)this.GetValue(PenThicknessProperty);
        set => this.SetValue(PenThicknessProperty, value);
    }

    public LineStylesExample()
    {
        this.InitializeComponent();
    }

    private ChartPen CustomPen { get; } = new() { DashStyle = ChartDashStyle.Custom(6, 2, 1, 2) };
}
