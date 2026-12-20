// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Formats a source point on the UI thread. Return null to keep the localized default.</summary>
public delegate string? ChartValueFormatter(ChartDataPoint point, string defaultText);

internal static class ChartFormatting
{
    internal static ChartValueFormatter? Inspection(Control owner)
    {
        return owner switch
        {
            ChartBase chart => chart.InspectionFormatter,
            ChartRangeBase range => range.InspectionFormatter,
            _ => null,
        };
    }

    internal static ChartValueFormatter? Automation(Control owner)
    {
        return owner switch
        {
            ChartBase chart => chart.AutomationFormatter,
            ChartRangeBase range => range.AutomationFormatter,
            _ => null,
        };
    }

    internal static string Apply(this ChartValueFormatter formatter, ChartDataPoint point, string text)
    {
        return formatter(point, text) ?? text;
    }

    internal static ChartInspectionItem Format(this ChartInspectionItem item, ChartValueFormatter formatter, ChartDataPoint[] points)
    {
        // Grouped readings keep the common heading and each series swatch.
        if (item.Rows is { } rows && points.Length > 0 && rows.Count >= points.Length)
        {
            var result = rows.ToArray();
            var offset = points[0].Kind is ChartDataPointKind.FunnelStage or ChartDataPointKind.SankeyNode ? 0 : rows.Count - points.Length;
            for (var index = 0; index < points.Length; index++)
            {
                ref var row = ref result[index + offset];
                row = row with { Text = formatter.Apply(points[index], row.Text) };
            }

            return new ChartInspectionItem(item.Anchor, result);
        }

        if (points.Length != 1 || formatter(points[0], item.Text) is not { } text)
        {
            return item;
        }

        return item with { Text = text, Rows = null };
    }
}
