// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed class SunburstDrawing : ChartDrawingLayer
{
    private readonly ChartGeometryCache<SunburstSector> _paths = new();

    private CanvasBitmap? _ring;
    private Vector2 _origin;
    private double _start;

    internal bool HasRing => this._ring is not null;

    internal void ClearRing()
    {
        this._ring?.Dispose();
        this._ring = null;
    }

    protected override void ReleaseResources()
    {
        this.ClearRing();
        this._paths.Dispose();
    }

    internal void Draw(CanvasDrawingSession session, List<(SunburstSector Sector, Color Color, int Branch)> sectors,
        ChartLegendHighlight branches, ChartRenderingPreference preference)
    {
        this._paths.Begin(session.Device, preference);
        if (this._ring is { } ring && (ring.Device != session.Device || ring.Dpi != session.Dpi
                                         || preference == ChartRenderingPreference.PreferMemory))
        {
            this.ClearRing();
        }

        if (this._ring is null && preference != ChartRenderingPreference.PreferMemory)
        {
            this._ring = SunburstRing.Create(session, sectors, branches, out this._origin);
            if (this._ring is not null)
            {
                this._start = sectors[0].Sector.Start;
            }
        }

        if (this._ring is not null && sectors[0].Sector.Start == this._start)
        {
            session.DrawImage(this._ring, this._origin);
            return;
        }

        var transform = session.Transform;
        try
        {
            if (this._ring is not null)
            {
                var first = sectors[0].Sector;
                var rotation = (float)Math.IEEERemainder(first.Start - this._start, Math.Tau);
                var center = new Vector2((float)first.Center.X, (float)first.Center.Y);
                session.Transform = Matrix3x2.CreateRotation(rotation, center) * transform;
                session.DrawImage(this._ring, this._origin);
                return;
            }

            for (var i = 0; i < sectors.Count;)
            {
                var (sector, color, branch) = sectors[i];
                var end = i + 1;
                while (end < sectors.Count && sectors[end].Branch == branch && sectors[end].Color == color)
                {
                    end++;
                }

                color = ChartColorSet.Fade(color, branches.GetOpacity(branch));
                if (end > i + 1)
                {
                    // Batch adjacent siblings in paint order. Their hit areas remain separate.
                    session.Transform = transform;
                    using var builder = new CanvasPathBuilder(session);
                    for (; i < end; i++)
                    {
                        sectors[i].Sector.AppendTo(builder);
                    }

                    using var batch = CanvasGeometry.CreatePath(builder);
                    session.FillGeometry(batch, color);
                    continue;
                }

                // Repeated weights share the same path rotated about the ring center.
                var key = sector with { Start = 0, Sweep = (float)sector.Sweep, SideInset = (float)sector.SideInset };
                using var path = this._paths.Get(key, static (device, shape) =>
                {
                    using var builder = new CanvasPathBuilder(device);
                    shape.AppendTo(builder);
                    return CanvasGeometry.CreatePath(builder);
                });
                var center = new Vector2((float)sector.Center.X, (float)sector.Center.Y);
                session.Transform = Matrix3x2.CreateRotation((float)sector.Start, center) * transform;
                session.FillGeometry(path.Geometry, color);
                i++;
            }
        }
        finally
        {
            session.Transform = transform;
        }
    }
}
