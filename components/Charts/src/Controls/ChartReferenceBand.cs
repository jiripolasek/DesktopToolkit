// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>A shaded interval on a numeric or time axis, optionally bounded on the other numeric axis.</summary>
public sealed class ChartReferenceBand
{
    private readonly (double Minimum, double Maximum)? _crossRange;

    /// <summary>Gets the start coordinate.</summary>
    public ChartReferenceLine Start { get; }

    /// <summary>Gets the end coordinate.</summary>
    public ChartReferenceLine End { get; }

    /// <summary>Gets the optional region label.</summary>
    public string? Label { get; }

    /// <summary>Gets the fill, drawn at 14% of its opacity. High contrast uses a system outline instead.</summary>
    public Brush? FillBrush { get; init; }

    /// <summary>Gets the chart brush that takes precedence over FillBrush.</summary>
    public ChartBrush? Fill { get; init; }

    /// <summary>Gets optional lower and upper limits on the perpendicular numeric axis.</summary>
    public (double Minimum, double Maximum)? CrossRange
    {
        get => this._crossRange;
        init => this._crossRange
            = value is not { } pair || double.IsFinite(pair.Minimum) && double.IsFinite(pair.Maximum) && pair.Minimum < pair.Maximum
                ? value
                : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Creates a numeric interval.</summary>
    public ChartReferenceBand(double start, double end)
        : this(start, end, null)
    {
    }

    /// <summary>Creates a labeled interval.</summary>
    public ChartReferenceBand(double start, double end, string? label)
    {
        if (start >= end)
        {
            throw new ArgumentOutOfRangeException(nameof(end));
        }

        this.Start = new ChartReferenceLine(start);
        this.End = new ChartReferenceLine(end);
        this.Label = label;
    }

    /// <summary>Creates a UTC interval for a time axis.</summary>
    public ChartReferenceBand(DateTimeOffset start, DateTimeOffset end)
        : this(start, end, null)
    {
    }

    /// <summary>Creates a labeled interval.</summary>
    public ChartReferenceBand(DateTimeOffset start, DateTimeOffset end, string? label)
    {
        if (start >= end)
        {
            throw new ArgumentOutOfRangeException(nameof(end));
        }

        this.Start = new ChartReferenceLine(start);
        this.End = new ChartReferenceLine(end);
        this.Label = label;
    }

    internal static void Draw(
        Canvas plot,
        Control owner,
        Rect bounds,
        ChartScale axis,
        ChartAxisOptions? options,
        bool horizontal,
        bool highContrast,
        ChartScale? cross = null,
        long? origin = null)
    {
        if (options is null)
        {
            return;
        }

        foreach (var band in options.ReferenceBands)
        {
            if (band.Start.ProjectValue(origin) is not double start || band.End.ProjectValue(origin) is not double end)
            {
                continue;
            }

            var a = axis.Normalize(start);
            var b = axis.Normalize(end);
            var c = 0d;
            var d = 1d;
            if (band.CrossRange is { } range)
            {
                if (cross is null)
                {
                    continue;
                }

                c = cross.Normalize(range.Minimum);
                d = cross.Normalize(range.Maximum);
            }

            if (a >= b || c >= d)
            {
                continue;
            }

            var x = bounds.Left + bounds.Width * (horizontal ? a : c);
            var y = bounds.Bottom - bounds.Height * (horizontal ? d : b);
            var width = bounds.Width * (horizontal ? b - a : d - c);
            var height = bounds.Height * (horizontal ? d - c : b - a);
            var region = new Rectangle
            {
                Width = width,
                Height = height,
                IsHitTestVisible = false,
                Fill = highContrast
                    ? null
                    : band.Fill?.CreateBrush(ChartPalette.GetEffectiveColors(owner), owner.ActualTheme)
                      ?? band.FillBrush ?? owner.Foreground,
                Stroke = highContrast ? owner.Foreground : null,
                Opacity = highContrast ? 1 : 0.14,
            };
            Canvas.SetLeft(region, x);
            Canvas.SetTop(region, y);
            plot.Children.Add(region);
            if (!string.IsNullOrEmpty(band.Label) && width >= 24 && height >= owner.FontSize * 2)
            {
                var label = new TextBlock
                {
                    Text = band.Label,
                    Foreground = owner.Foreground,
                    FontFamily = owner.FontFamily,
                    FontSize = owner.FontSize,
                    MaxWidth = width - 8,
                    MaxHeight = height - 4,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    IsHitTestVisible = false,
                };
                Canvas.SetLeft(label, x + 4);
                Canvas.SetTop(label, y + 2);
                plot.Children.Add(label);
            }
        }
    }
}
