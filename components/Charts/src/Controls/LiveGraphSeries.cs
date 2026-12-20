// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>
/// Describes one immutable visual series in a <see cref="LiveAreaGraph"/>.
/// </summary>
public sealed class LiveGraphSeries
{
    /// <summary>Gets marker overrides. Use ChartMarker.None to hide the symbols.</summary>
    public ChartMarker? Marker { get; init; }

    /// <summary>Gets the fill that takes precedence over the existing brush or color.</summary>
    public ChartBrush? Fill { get; init; }

    /// <summary>Gets the optional appearance overrides for this series.</summary>
    public ChartAppearance? Appearance { get; init; }

    /// <summary>Gets upper-edge overrides. A pen makes a hidden edge visible.</summary>
    public ChartPen? Pen { get; init; }

    /// <summary>Gets the stable series identity across snapshots.</summary>
    public string? Key { get; init; }

    internal float HollowWidth { get; init; }

    /// <summary>Gets the unique name displayed in the legend and inspection tooltip.</summary>
    public string Name { get; }

    /// <summary>
    /// Gets the color used for the upper edge of the area.
    /// </summary>
    public Color EdgeLineColor { get; }

    /// <summary>Gets the color, including opacity, used to fill the area.</summary>
    public Color FillColor { get; }

    internal Color? FillEndColor { get; init; }

    /// <summary>
    /// Gets the upper-edge thickness in effective pixels.
    /// </summary>
    public float EdgeLineThickness { get; }

    /// <summary>
    /// Gets whether the upper edge is hidden, solid, or dashed.
    /// </summary>
    public LiveGraphEdgeLineStyle EdgeLineStyle { get; }

    /// <summary>Creates an immutable series descriptor with a unique name within its graph.</summary>
    public LiveGraphSeries(
        string name,
        Color edgeLineColor,
        Color fillColor,
        float edgeLineThickness = 2f,
        LiveGraphEdgeLineStyle edgeLineStyle = LiveGraphEdgeLineStyle.Solid)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!float.IsFinite(edgeLineThickness) || edgeLineThickness <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(edgeLineThickness));
        }

        if (!Enum.IsDefined(edgeLineStyle))
        {
            throw new ArgumentOutOfRangeException(nameof(edgeLineStyle));
        }

        this.Name = name;
        this.EdgeLineColor = edgeLineColor;
        this.FillColor = fillColor;
        this.EdgeLineThickness = edgeLineThickness;
        this.EdgeLineStyle = edgeLineStyle;
    }
}
