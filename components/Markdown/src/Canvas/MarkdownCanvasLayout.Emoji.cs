// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using System.Numerics;
using System.Text;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Text;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasLayout
{
    // Direct2D expands color glyphs even when they are far outside the viewport.
    internal sealed partial class EmojiLineCache(bool styled, string codeFont) : IDisposable
    {
        private const MarkdownStyle SupportedStyles = MarkdownStyle.Bold | MarkdownStyle.Italic | MarkdownStyle.Strike
                                                       | MarkdownStyle.Underline | MarkdownStyle.Code;

        private readonly record struct Line(string? Text, int Start, int SelectionStart, int SelectionLength, float BaselineOffset);

        private readonly Dictionary<Line, CanvasCommandList> _commands = [];
        private readonly HashSet<Line> _visible = [];
        private float _scale;
        private float _offsetX;

        internal int Count => this._commands.Count;

        internal static EmojiLineCache? Create(CanvasParagraph part, CanvasTextLayout layout, string codeFont)
        {
            // Contextual ordering and custom drawing require the original paragraph.
            if (part.Length < 1024 || !part.Text.AsSpan().ContainsAnyInRange('\u2000', '\uffff')
                || part.Kind is CanvasParagraphKind.Code or CanvasParagraphKind.Source
                || part.HasLinks || part.HasPictures || part.HasTokens || part.Runs.Any(run => (run.Style & ~SupportedStyles) != 0))
            {
                return null;
            }

            foreach (var rune in part.Text.EnumerateRunes())
            {
                if (rune.Value == 0xfe0f || Rune.GetUnicodeCategory(rune) == UnicodeCategory.OtherSymbol)
                {
                    return layout.MaximumBidiReorderingDepth == 1 && layout.LineCount > 1
                        ? new(part.Runs.Any(run => run.Style != MarkdownStyle.Plain), codeFont) : null;
                }
            }

            return null;
        }

        internal void Draw(
            CanvasDrawingSession drawing, Box box, Vector2 origin, double height, Color foreground, Color selected, int from, int to)
        {
            var lines = box.TextLines;
            // Keep a neighboring line on each side for overhanging ink.
            var first = Math.Max(0, LineEndingAfter(lines, -origin.Y) - 1);
            var end = Math.Min(lines.Length, LineEndingAfter(lines, height - origin.Y) + 2);
            var scale = drawing.Dpi / 96;
            var x = MathF.Round(origin.X * scale);
            var offsetX = (origin.X * scale - x) / scale;
            if (this._scale != scale || this._offsetX != offsetX)
            {
                this.Trim();
                this._scale = scale;
                this._offsetX = offsetX;
            }

            var transform = drawing.Transform;
            try
            {
                // Command lists record at 96 DPI. Rasterize color glyphs at the target resolution.
                drawing.Transform = Matrix3x2.CreateScale(1 / scale) * transform;
                for (var index = first; index < end; index++)
                {
                    var start = index == 0 ? 0 : lines[index - 1].End;
                    var top = index == 0 ? 0 : lines[index - 1].Bottom;
                    var line = lines[index];
                    var a = Math.Max(start, from);
                    var b = Math.Min(line.End, to);
                    var baseline = (origin.Y + (float)top + line.Baseline) * scale;
                    var snapped = MathF.Round(baseline);
                    // Plain lines can share commands. Styled lines need their own runs and fractional strike position.
                    var key = new Line(styled ? null : box.Part.Text[start..line.End], styled ? start : 0,
                        a < b ? a - start : 0, Math.Max(0, b - a), styled ? (baseline - snapped) / scale : 0);
                    this._visible.Add(key);
                    if (!this._commands.TryGetValue(key, out var commands))
                    {
                        commands = new CanvasCommandList(drawing);
                        this._commands.Add(key, commands);
                        using var session = commands.CreateDrawingSession();
                        session.Transform = Matrix3x2.CreateScale(scale);
                        this.DrawLine(session, box, key, line.End, foreground, selected);
                    }

                    drawing.DrawImage(commands, x, snapped);
                }
            }
            catch
            {
                this._visible.Clear();
                throw;
            }
            finally
            {
                drawing.Transform = transform;
                this.Trim();
            }
        }

        private void DrawLine(CanvasDrawingSession drawing, Box box, Line line, int end, Color foreground, Color selected)
        {
            var original = box.Layout;
            var text = line.Text ?? box.Part.Text[line.Start..end];
            using var format = new CanvasTextFormat
            {
                FontFamily = original.DefaultFontFamily,
                FontSize = original.DefaultFontSize,
                FontWeight = original.DefaultFontWeight,
                HorizontalAlignment = original.HorizontalAlignment,
                WordWrapping = CanvasWordWrapping.NoWrap,
            };
            using var layout = new CanvasTextLayout(drawing, text, format, (float)original.RequestedSize.Width, 0)
            {
                Options = CanvasDrawTextOptions.EnableColorFont,
            };
            LimitShapingRuns(layout, text);
            if (styled)
            {
                foreach (var run in box.Part.RunsIn(line.Start, end))
                {
                    var first = Math.Max(line.Start, run.Start);
                    var last = Math.Min(end, run.Start + run.Text.Length);
                    ApplyInlineStyle(layout, first - line.Start, last - first, run.Style, codeFont);
                }
            }

            if (line.SelectionLength > 0)
            {
                layout.SetColor(line.SelectionStart, line.SelectionLength, selected);
            }

            drawing.DrawTextLayout(layout, this._offsetX, line.BaselineOffset - layout.GetLineMetrics()[0].Baseline, foreground);
        }

        private void Trim()
        {
            foreach (var (key, commands) in this._commands)
            {
                if (!this._visible.Contains(key))
                {
                    this._commands.Remove(key);
                    commands.Dispose();
                }
            }

            this._visible.Clear();
        }

        public void Dispose()
        {
            this._visible.Clear();
            this.Trim();
        }
    }
}
