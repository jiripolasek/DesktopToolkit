// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;

namespace JPSoftworks.DesktopToolkit.Charts;

public sealed partial class VerticalUsageBar
{
    private readonly List<Microsoft.UI.Xaml.Media.Brush> _defaultBrushes = [];
    private InlineChartSource? _inline;
    private VerticalUsageBarData? _inlineData;
    private ObservableCollection<UsageSegment>? _inlineSegments;
    private ChartColorSet? _inlinePalette;
    private Microsoft.UI.Xaml.ElementTheme _inlineTheme;

    /// <summary>Gets the inline segments used when Data is null. This is the default XAML content.</summary>
    public ObservableCollection<UsageSegment> Segments =>
        this._inlineSegments
            ??= (this._inline ??= new(this, this.Data is null, this.RefreshInline, usesPalette: true)).Create<UsageSegment>();

    internal VerticalUsageBarData? EffectiveData => this.Data ?? this._inlineData;

    private void RefreshInline(InlineChange change)
    {
        var previous = this._inlineData;
        this._inlineData = InlineChartSource.Snapshot(this.CreateSnapshot);
        ApplyData(this, previous, this._inlineData, change);
    }

    private void UpdateSource(VerticalUsageBarData? previous)
    {
        previous ??= this._inlineData;
        this._inline?.SetEnabled(this.Data is null);
        this._inlineData = this._inline is not null && this.Data is null && this.IsLoaded
            ? InlineChartSource.Snapshot(this.CreateSnapshot)
            : null;
        ApplyData(this, previous, this.EffectiveData, InlineChange.Structure);
    }

    private Microsoft.UI.Xaml.Media.Brush DefaultBrush(ChartColorSet palette, int index)
    {
        if (palette != this._inlinePalette || this.ActualTheme != this._inlineTheme)
        {
            this._inlinePalette = palette;
            this._inlineTheme = this.ActualTheme;
            this._defaultBrushes.Clear();
        }

        while (this._defaultBrushes.Count <= index)
        {
            this._defaultBrushes.Add(palette.CreateBrush(this._defaultBrushes.Count, this.ActualTheme));
        }

        return this._defaultBrushes[index];
    }

    private VerticalUsageBarData? CreateSnapshot()
    {
        if (this.Segments.Count == 0)
        {
            return null;
        }

        var palette = ChartPalette.GetEffectiveColors(this);
        var series = this.Segments.Select((item, index) =>
            new VerticalUsageBarSeries(InlineChartSource.Title(item.Title, index), item.Fill ?? this.DefaultBrush(palette, index))
            {
                Key = item.Key, Appearance = item.Appearance,
            }).ToArray();
        return new VerticalUsageBarData(series, this.Segments.Select(item => item.Value).ToArray());
    }
}
