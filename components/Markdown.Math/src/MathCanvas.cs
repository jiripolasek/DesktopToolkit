// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Drawing;
using System.Numerics;
using CSharpMath.Rendering.FrontEnd;
using Microsoft.Graphics.Canvas.Geometry;

namespace JPSoftworks.DesktopToolkit.Controls;

// Collect glyph contours and rules in one monochrome outline so selection can recolor it.
internal sealed partial class MathCanvas(CanvasPathBuilder path, float baseline, float width, float height) : ICanvas
{
    private readonly Stack<Matrix3x2> _stack = [];
    private Matrix3x2 _matrix = Matrix3x2.CreateScale(1, -1) * Matrix3x2.CreateTranslation(1, baseline);

    public float Width => width;

    public float Height => height;

    public Color DefaultColor { get; set; }

    public Color? CurrentColor { get; set; }

    public PaintStyle CurrentStyle { get; set; }

    public void Save()
    {
        this._stack.Push(this._matrix);
    }

    public void Restore()
    {
        this._matrix = this._stack.Pop();
    }

    public void Translate(float dx, float dy)
    {
        this._matrix = Matrix3x2.CreateTranslation(dx, dy) * this._matrix;
    }

    public void Scale(float sx, float sy)
    {
        this._matrix = Matrix3x2.CreateScale(sx, sy) * this._matrix;
    }

    public CSharpMath.Rendering.FrontEnd.Path StartNewPath()
    {
        return new Contour(path, this._matrix);
    }

    public void DrawLine(float x1, float y1, float x2, float y2, float lineThickness)
    {
        if (x1 != x2 || y1 != y2)
        {
            this.StrokeLineOutline(x1, y1, x2, y2, lineThickness);
        }
    }

    public void FillRect(float left, float top, float w, float h)
    {
        using var rectangle = this.StartNewPath();
        rectangle.MoveTo(left, top);
        rectangle.LineTo(left + w, top);
        rectangle.LineTo(left + w, top + h);
        rectangle.LineTo(left, top + h);
        rectangle.CloseContour();
    }

    public void StrokeRect(float left, float top, float w, float h)
    {
        this.DrawLine(left, top, left + w, top, 1);
        this.DrawLine(left + w, top, left + w, top + h, 1);
        this.DrawLine(left + w, top + h, left, top + h, 1);
        this.DrawLine(left, top + h, left, top, 1);
    }

    private sealed partial class Contour(CanvasPathBuilder builder, Matrix3x2 transform) : CSharpMath.Rendering.FrontEnd.Path
    {
        private bool _open;

        public override Color? Foreground { get; set; }

        private Vector2 Point(float x, float y)
        {
            return Vector2.Transform(new(x, y), transform);
        }

        public override void MoveTo(float x0, float y0)
        {
            this.CloseContour();
            builder.BeginFigure(this.Point(x0, y0));
            this._open = true;
        }

        public override void LineTo(float x1, float y1)
        {
            builder.AddLine(this.Point(x1, y1));
        }

        public override void Curve3(float x1, float y1, float x2, float y2)
        {
            builder.AddQuadraticBezier(this.Point(x1, y1), this.Point(x2, y2));
        }

        public override void Curve4(float x1, float y1, float x2, float y2, float x3, float y3)
        {
            builder.AddCubicBezier(this.Point(x1, y1), this.Point(x2, y2), this.Point(x3, y3));
        }

        public override void CloseContour()
        {
            if (this._open)
            {
                builder.EndFigure(CanvasFigureLoop.Closed);
                this._open = false;
            }
        }

        public override void Dispose()
        {
            this.CloseContour();
        }
    }
}
