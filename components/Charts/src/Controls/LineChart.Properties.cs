// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Charts;

public sealed partial class LineChart
{
    /// <summary>Identifies the <see cref="CrosshairPen"/> dependency property.</summary>
    public static readonly DependencyProperty CrosshairPenProperty = DependencyProperty.Register(
        nameof(CrosshairPen), typeof(ChartPen), typeof(LineChart),
        ChartProperty.Metadata(null, static _ => ChartInspection.CrosshairPenProperty));

    /// <summary>Gets or sets the pen used for inspection guides.</summary>
    public ChartPen? CrosshairPen
    {
        get => (ChartPen?)this.GetValue(CrosshairPenProperty);
        set => this.SetValue(CrosshairPenProperty, value);
    }
}
