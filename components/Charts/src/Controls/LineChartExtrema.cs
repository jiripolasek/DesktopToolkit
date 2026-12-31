// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Threading;
using System.Threading.Tasks;

namespace JPSoftworks.DesktopToolkit.Charts;

// A block can be reused at any zoom when both ends land in one pixel column.
internal sealed class LineChartExtrema
{
    internal const int BlockSize = 32;
    private (int Low, int High)[]? _blocks;
    private volatile bool _canceled;

    internal LineChartExtrema(LineChartSeries series)
    {
        _ = Task.Run(() => this.Build(series));
    }

    internal (int Low, int High)[]? Blocks => Volatile.Read(ref this._blocks);

    internal void Cancel() => this._canceled = true;

    private void Build(LineChartSeries series)
    {
        if (this._canceled)
        {
            return;
        }

        var points = series.PointSpan;
        var blocks = new (int, int)[points.Length / BlockSize];
        for (var block = 0; block < blocks.Length; block++)
        {
            if (this._canceled)
            {
                return;
            }

            var start = block * BlockSize;
            var low = start;
            var high = start;
            for (var i = start + 1; i < start + BlockSize; i++)
            {
                var y = points[i].Y.GetValueOrDefault();
                if (y < points[low].Y.GetValueOrDefault())
                {
                    low = i;
                }

                if (y > points[high].Y.GetValueOrDefault())
                {
                    high = i;
                }
            }

            blocks[block] = (low, high);
        }

        Volatile.Write(ref this._blocks, blocks);
    }
}
