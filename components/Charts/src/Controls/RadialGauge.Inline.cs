// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;

namespace JPSoftworks.DesktopToolkit.Charts;

public sealed partial class RadialGauge
{
    private InlineChartSource? _inline;
    private RadialGaugeBand[]? _inlineData;
    private ObservableCollection<GaugeBand>? _inlineThresholds;

    /// <summary>Gets the inline thresholds used when BandsSource is null. This is the default XAML content.</summary>
    public ObservableCollection<GaugeBand> Thresholds =>
        this._inlineThresholds ??= (this._inline ??= new(this, this.BandsSource is null, this.RefreshInline, usesPalette: true))
            .Create<GaugeBand>();

    private void RefreshInline(InlineChange change)
    {
        this._inlineData = InlineChartSource.Snapshot(this.CreateSnapshot);
        this.ApplyBands(this._inlineData ?? [], change);
    }

    private void UpdateSource()
    {
        this._inline?.SetEnabled(this.BandsSource is null);
        this._inlineData = this._inline is not null && this.BandsSource is null && this.IsLoaded
            ? InlineChartSource.Snapshot(this.CreateSnapshot)
            : null;
        this.ApplyBands(this.BandsSource ?? this._inlineData ?? []);
    }

    private RadialGaugeBand[]? CreateSnapshot()
    {
        var palette = ChartPalette.GetEffectiveColors(this);
        var bands = this.Thresholds.Select((band, index) => new RadialGaugeBand(
                band.Minimum, band.Maximum, band.Color ?? palette.GetColor(ChartPalette.Slot(this, band.Key, index), this.ActualTheme), band.Label,
                new RadialGaugeBandOptions { Key = band.Key, Appearance = InlineChartSource.WithColor(band.Appearance, band.Color) }))
            .OrderBy(band => band.Minimum).ToArray();
        ChartDataPoint.ValidateKeys(bands, static item => item.Key, nameof(this.Thresholds));
        for (var i = 1; i < bands.Length; i++)
        {
            if (bands[i].Minimum < bands[i - 1].Maximum)
            {
                return null;
            }
        }

        return bands;
    }
}
