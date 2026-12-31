// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.Graphics.Canvas;
using Windows.Foundation;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed partial class HeatmapChartPresenter
{
    private CanvasRenderTarget? _grid;
    private (float Width, float Height) _gridSize;
    private object? _snapshot;
    private GridStyle _gridStyle;

    private readonly record struct GridStyle(
        HeatmapLayout Layout, int Rows, int Columns, HeatmapColorScale? Scale, Color Low, Color High,
        double Minimum, double Maximum, float Radius);

    private void ReleaseGrid()
    {
        this._grid?.Dispose();
        this._grid = null;
        this._gridSize = default;
        this._snapshot = null;
        this._gridStyle = default;
    }

    private bool TryDrawGrid(CanvasDrawingSession session, HeatmapChartData data, HeatmapColorScale? scale, Color low, Color high,
        float radius)
    {
        var preference = ChartRendering.GetPreference(this._owner);
        var pixels = session.Dpi / 96d;
        var width = (float)this._plot.ActualWidth;
        var height = (float)this._plot.ActualHeight;
        if (preference == ChartRenderingPreference.PreferMemory || this._layout.Gap * pixels < 1
            || preference == ChartRenderingPreference.Auto && (data.Count < 4096 || data.Change is null)
            || width * pixels > 4096 || height * pixels > 4096 || width * height * pixels * pixels > 4_194_304)
        {
            return false;
        }

        // Compare the requested DIPs before Win2D rounds them to whole pixels.
        if (this._grid is null || this._grid.Device != session.Device || this._grid.Dpi != session.Dpi
            || this._gridSize != (width, height))
        {
            this.ReleaseGrid();
            this._grid = new CanvasRenderTarget(session.Device, width, height, session.Dpi);
            this._gridSize = (width, height);
        }

        var style = new GridStyle(this._layout, data.RowCount, data.ColumnCount, scale, low, high,
            scale is null ? data.Minimum : 0, scale is null ? data.Maximum : 0, radius);
        if (this._snapshot != data.Snapshot || this._gridStyle != style)
        {
            using var buffer = this._grid.CreateDrawingSession();
            if (data.Change is { } change && change.Parent == this._snapshot && style == this._gridStyle)
            {
                // A whole-pixel clear removes antialiasing and stays within the inter-cell gap.
                var cell = this._layout.Cell(change.Row, change.Column);
                var x = Math.Floor(cell.Left * pixels);
                var y = Math.Floor(cell.Top * pixels);
                var dirty = new Rect(x / pixels, y / pixels,
                    (Math.Ceiling(cell.Right * pixels) - x) / pixels, (Math.Ceiling(cell.Bottom * pixels) - y) / pixels);
                buffer.Antialiasing = CanvasAntialiasing.Aliased;
                buffer.Blend = CanvasBlend.Copy;
                buffer.FillRectangle(dirty, Microsoft.UI.Colors.Transparent);
                buffer.Blend = CanvasBlend.SourceOver;
                buffer.Antialiasing = CanvasAntialiasing.Antialiased;
                DrawCell(change.Row, change.Column);
            }
            else
            {
                buffer.Clear(Microsoft.UI.Colors.Transparent);
                for (var row = 0; row < data.RowCount; row++)
                {
                    for (var column = 0; column < data.ColumnCount; column++)
                    {
                        DrawCell(row, column);
                    }
                }
            }

            this._gridStyle = style;
            this._snapshot = data.Snapshot;

            void DrawCell(int row, int column)
            {
                if (data[row, column] is { } value)
                {
                    buffer.FillRoundedRectangle(this._layout.Cell(row, column), radius, radius, ScaleColor(data, value, scale, low, high));
                }
            }
        }

        session.DrawImage(this._grid);
        return true;
    }
}
