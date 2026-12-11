// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Computes widths for the visible columns in a list layout.</summary>
public static class ColumnSizing
{
    /// <summary>
    ///     Returns widths in device-independent pixels for visible columns in display order. Fixed columns
    ///     keep their width; fill columns (width 0) split what remains of <paramref name="available" /> by fill weight
    ///     and never shrink below their minimum, so the total can exceed the available width and scroll.
    /// </summary>
    public static double[] Compute(ColumnLayout layout, IReadOnlyList<ColumnSpec> specs, double available)
    {
        var known = specs.ToDictionary(spec => spec.Id, StringComparer.Ordinal);
        var visible = layout.Visible.Where(column => known.ContainsKey(column.Id)).ToArray();
        var widths = new double[visible.Length];
        var remaining = double.IsFinite(available) ? Math.Max(0, available) : 0;
        var fill = new List<(int Index, ColumnSpec Spec)>();
        for (var index = 0; index < visible.Length; index++)
        {
            var spec = known[visible[index].Id];
            if (visible[index].Width > 0)
            {
                widths[index] = spec.ClampWidth(visible[index].Width);
                remaining -= widths[index];
            }
            else
            {
                fill.Add((index, spec));
            }
        }

        while (fill.Count > 0)
        {
            var count = fill.Count;
            var maxWeight = fill.Max(column => column.Spec.Weight);
            var weights = fill.Sum(column => column.Spec.Weight / maxWeight);
            var availableForPass = Math.Max(0, remaining);
            for (var index = count - 1; index >= 0; index--)
            {
                var (slot, spec) = fill[index];
                var share = availableForPass * ((spec.Weight / maxWeight) / weights);
                widths[slot] = Math.Max(spec.Minimum, Math.Floor(share));
                if (share < spec.Minimum)
                {
                    remaining -= spec.Minimum;
                    fill.RemoveAt(index);
                }
            }

            if (fill.Count == count)
            {
                break;
            }
        }

        return widths;
    }
}
