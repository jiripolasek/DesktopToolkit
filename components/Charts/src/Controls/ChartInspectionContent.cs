// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>A formatted row and its optional swatch in the data inspector.</summary>
/// <param name="Text">The formatted label or value.</param>
/// <param name="Fill">The fill brush for the swatch, when available.</param>
/// <param name="Stroke">The outline brush for the swatch, when available.</param>
public readonly record struct ChartInspectionRow(string Text, Brush? Fill = null, Brush? Stroke = null);

/// <summary>Provides formatted and structured values to a chart inspector template.</summary>
[WinRT.GeneratedBindableCustomProperty]
public sealed partial class ChartInspectionContent : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs AllPropertiesChanged = new(null);

    /// <summary>Gets the full formatted readout.</summary>
    public string Text { get; private set; } = string.Empty;

    /// <summary>Gets the formatted rows and optional swatches.</summary>
    public IReadOnlyList<ChartInspectionRow> Rows { get; private set; } = Array.Empty<ChartInspectionRow>();

    /// <summary>Gets the original values and associated data items, when supplied by the chart.</summary>
    public IReadOnlyList<ChartContextValue> Values { get; private set; } = Array.Empty<ChartContextValue>();

    /// <summary>Gets the typed source points in the same order as <see cref="Values"/>.</summary>
    public IReadOnlyList<ChartDataPoint> Points { get; private set; } = Array.Empty<ChartDataPoint>();

    internal ChartInspectionContent()
    {
    }

    /// <summary>Occurs when the inspector content changes.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    internal void Update(string text, IReadOnlyList<ChartInspectionRow>? rows, ChartDataPoint[]? points)
    {
        points ??= [];
        var samePoints = points.Length == this.Points.Count;
        for (var i = 0; samePoints && i < points.Length; i++)
        {
            var previous = this.Points[i];
            samePoints = points[i].Context == previous.Context
                         && points[i].GetIdentity() == previous.GetIdentity()
                         && points[i].SeriesKey == previous.SeriesKey;
        }

        var sameRows = rows is null ? this.Rows.Count == 1 && this.Rows[0] == new ChartInspectionRow(text) : rows.SequenceEqual(this.Rows);
        if (this.Text == text && sameRows && samePoints)
        {
            return;
        }

        this.Text = text;
        if (!sameRows)
        {
            this.Rows = Array.AsReadOnly(rows?.ToArray() ?? [new ChartInspectionRow(text)]);
        }

        if (!samePoints)
        {
            this.Points = Array.AsReadOnly(points);
            this.Values = Array.AsReadOnly(Array.ConvertAll(points, static point => point.Context));
        }

        this.PropertyChanged?.Invoke(this, AllPropertiesChanged);
    }
}
