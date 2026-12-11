// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>
///     The fixed, non-visual rules of one list column. A <see cref="DefaultWidth" /> of 0 makes the column
///     share the space left over by fixed-width columns in proportion to <see cref="FillWeight" />.
/// </summary>
public sealed record ColumnSpec(
    string Id,
    double DefaultWidth = 0,
    double MinWidth = 48,
    double MaxWidth = 1600,
    double FillWeight = 1,
    bool CanHide = true,
    bool CanResize = true,
    bool CanReorder = true,
    bool DefaultVisible = true)
{
    internal double Minimum => double.IsFinite(this.MinWidth) ? Math.Max(0, this.MinWidth) : 48;

    internal double Maximum => Math.Max(this.Minimum, double.IsFinite(this.MaxWidth) ? this.MaxWidth : 1600);

    internal double Weight => double.IsFinite(this.FillWeight) && this.FillWeight > 0 ? this.FillWeight : 1;

    /// <summary>Clamps a width to the column limits. Zero uses fill sizing.</summary>
    public double ClampWidth(double width)
    {
        if (!double.IsFinite(width) || width < 0)
        {
            width = double.IsFinite(this.DefaultWidth) && this.DefaultWidth > 0 ? this.DefaultWidth : 0;
        }

        return width == 0 ? 0 : Math.Clamp(width, this.Minimum, this.Maximum);
    }
}
