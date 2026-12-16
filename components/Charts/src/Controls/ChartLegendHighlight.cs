// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed class ChartLegendHighlight
{
    internal Microsoft.UI.Xaml.Controls.Control? Owner { get; set; }

    private double Opacity(int series, int selected) =>
        this.Owner is { } chart ? ChartSelection.Opacity(chart, series, selected) : OpacityFor(series, selected);

    private readonly List<(UIElement Visual, int Series, double Opacity)> _marks = [];
    private int _selected = -1;

    public void ClearMarks()
    {
        this._marks.Clear();
    }

    public void Add(UIElement visual, int series)
    {
        var opacity = visual.Opacity;
        this._marks.Add((visual, series, opacity));
        visual.Opacity = opacity * this.Opacity(series, this._selected);
    }

    public void Select(int series)
    {
        this._selected = series;
        foreach (var (visual, index, opacity) in this._marks)
        {
            visual.Opacity = opacity * this.Opacity(index, series);
        }
    }

    public double GetOpacity(int series) => this.Opacity(series, this._selected);

    public static double OpacityFor(int series, int selected)
    {
        return selected < 0 || selected == series ? 1 : 0.35;
    }
}
