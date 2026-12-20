// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.UI.Xaml;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Text;
using FontWeights = Microsoft.UI.Text.FontWeights;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasLayout
{
    private TokenRenderer? _tokens;
    private int _tokenRevision;

    private TokenRenderer Tokens => this._tokens ??= new(this);

    private readonly record struct TokenAppearance(
        MarkdownInlineTokenStyle Style,
        float Em,
        FontWeight Weight,
        Thickness Padding,
        MarkdownLinkIcon? Icon,
        float IconSize)
    {
        internal float IconWidth => this.IconSize > 0 ? this.IconSize + this.Em * .3f : 0;
    }

    private sealed partial class TokenRenderer(MarkdownCanvasLayout owner) : IDisposable
    {
        private readonly MarkdownInlineTokenStyle _fallback = owner._configuration?.InlineTokenStyle ?? new();
        private readonly Dictionary<(string Label, float Em, ushort Weight), (float Width, CanvasLineMetrics Line)> _metrics = [];

        private readonly CanvasTextFormat _label = new()
        {
            FontFamily = owner._font,
            WordWrapping = CanvasWordWrapping.NoWrap,
            VerticalAlignment = CanvasVerticalAlignment.Center,
            TrimmingGranularity = CanvasTextTrimmingGranularity.Character,
            TrimmingSign = CanvasTrimmingSign.Ellipsis,
            Options = CanvasDrawTextOptions.Clip | CanvasDrawTextOptions.EnableColorFont,
        };

        private readonly CanvasTextFormat _glyph = new()
        {
            WordWrapping = CanvasWordWrapping.NoWrap,
            VerticalAlignment = CanvasVerticalAlignment.Center,
            HorizontalAlignment = CanvasHorizontalAlignment.Center,
            Options = CanvasDrawTextOptions.Clip | CanvasDrawTextOptions.EnableColorFont,
        };

        internal (CanvasDrawingSession Drawing, double Height, int Start, int End, Color Foreground, LinkCharacterRange Hover, Color?
            HoverInk, Func<MarkdownImageSource, double, (CanvasBitmap Bitmap, Size Intrinsic)?>? Bitmap)? Session
        {
            get;
            set;
        }

        public void Dispose()
        {
            this._label.Dispose();
            this._glyph.Dispose();
        }

        internal void ClearMetrics()
        {
            this._metrics.Clear();
        }

        private static float Dimension(double value, float fallback, float limit)
        {
            return double.IsFinite(value) && value >= 0 ? (float)Math.Min(value, limit) : fallback;
        }

        private TokenAppearance Appearance(MarkdownInlineToken token, float em)
        {
            var style = token.Style ?? this._fallback;
            var size = Math.Max(1f, em * (style.FontScale > 0 ? Dimension(style.FontScale, 1, 16) : 1));
            var weight = style.FontWeight is { Weight: > 0 and <= 999 } custom ? custom : FontWeights.Normal;
            var padding = style.Padding is { } p
                ? new Thickness(
                    Dimension(p.Left, 0, 1024), Dimension(p.Top, 0, 1024), Dimension(p.Right, 0, 1024), Dimension(p.Bottom, 0, 1024))
                : new Thickness(size * .4f, size * .12f, size * .4f, size * .12f);
            var icon = !string.IsNullOrWhiteSpace(token.Glyph) ? new MarkdownLinkIcon(token.Glyph) { FontScale = .9 } : style.Icon;
            var iconSize = 0f;
            if (icon is { } art
                && (art.Image is not null || !string.IsNullOrWhiteSpace(art.Glyph) && !string.IsNullOrWhiteSpace(art.FontFamily)))
            {
                iconSize = size
                           * Dimension(
                               art.FontScale > 0 ? art.FontScale : MarkdownLinkIcon.DefaultFontScale,
                               (float)MarkdownLinkIcon.DefaultFontScale, 16);
            }

            return new(style, size, weight, padding, icon, iconSize);
        }

        private (float Width, CanvasLineMetrics Line) MeasureLabel(string text, float size, FontWeight weight)
        {
            var key = (text, size, weight.Weight);
            if (!this._metrics.TryGetValue(key, out var metrics))
            {
                this._label.FontSize = size;
                this._label.FontWeight = weight;
                using var label = new CanvasTextLayout(owner._device, text, this._label, 1000000, 1000000);
                this._metrics[key] = metrics = ((float)Math.Ceiling(label.LayoutBounds.Width), label.GetLineMetrics()[0]);
            }

            return metrics;
        }

        internal float AdditionalWidth(MarkdownInlineToken token, float em)
        {
            var look = this.Appearance(token, em);
            var width = (float)(look.Padding.Left + look.Padding.Right) + look.IconWidth;
            if (look.Em != em || look.Weight.Weight != FontWeights.Normal.Weight)
            {
                width += this.MeasureLabel(token.Label, look.Em, look.Weight).Width
                         - this.MeasureLabel(token.Label, em, FontWeights.Normal).Width;
            }

            return width;
        }

        internal TokenSlot Measure(CanvasTextRun run, float em, float width)
        {
            var token = run.Token!;
            var look = this.Appearance(token, em);
            var (label, line) = this.MeasureLabel(token.Label, look.Em, look.Weight);
            var inset = look.Padding;
            var content = Math.Max(look.IconSize, line.Height);
            var size = new Size(Math.Min(width, label + inset.Left + inset.Right + look.IconWidth), content + inset.Top + inset.Bottom);
            return new(this, run, look, size, line.Baseline + (float)inset.Top + (content - line.Height) / 2);
        }

        // Measure reserves the icon slot. Only visible lines request the bitmap.
        internal void Draw(CanvasTextRun run, TokenAppearance look, Rect bounds, bool rtl)
        {
            if (this.Session is not { } session || bounds.Bottom <= 0 || bounds.Top >= session.Height || bounds.Width <= 1)
            {
                return;
            }

            var token = run.Token!;
            var style = look.Style;
            var ink = owner._ink;
            var drawing = session.Drawing;
            var selected = session.Start <= run.Start && run.Start < session.End;
            var hover = session.Hover.Start <= run.Start && run.Start < session.Hover.End;
            var link = !string.IsNullOrWhiteSpace(token.Target) || run.Style.HasFlag(MarkdownStyle.LinkLabel);
            var foreground = ink.IsHighContrast
                ? null
                : token.Foreground ?? owner.ThemeColor(style.ForegroundResourceKey, style.Foreground);
            var background = ink.IsHighContrast
                ? null
                : token.Background ?? owner.ThemeColor(style.BackgroundResourceKey, style.Background);
            var inherited = hover ? session.HoverInk ?? ink.Link : link ? ink.Link : session.Foreground;
            if (hover && !ink.IsHighContrast)
            {
                foreground = owner.ThemeColor(style.HoverForegroundResourceKey, style.HoverForeground) ?? foreground;
                background = owner.ThemeColor(style.HoverBackgroundResourceKey, style.HoverBackground) ?? background;
            }

            var color = selected ? ink.SelectedText : foreground ?? inherited;
            var limit = (float)Math.Max(0, Math.Min(bounds.Width, bounds.Height - 1) / 2);
            var stroke = ink.IsHighContrast ? 1 : Dimension(style.BorderThickness, 1, limit);
            var radius = Dimension(style.CornerRadius, 4, limit);
            var panel = new Rect(bounds.X + stroke / 2, bounds.Y + .5 + stroke / 2, bounds.Width - stroke, bounds.Height - 1 - stroke);
            if (!selected)
            {
                drawing.FillRoundedRectangle(panel, radius, radius, background ?? ink.InlineCodeBackground);
            }

            if (stroke > 0)
            {
                var outline = selected || hover || ink.IsHighContrast
                    ? color
                    : owner.ThemeColor(style.BorderColorResourceKey, style.BorderColor) ?? ink.Stroke;
                drawing.DrawRoundedRectangle(panel, radius, radius, outline, stroke);
            }

            var padding = look.Padding;
            var left = Math.Min(padding.Left, bounds.Width / 3);
            var right = Math.Min(padding.Right, bounds.Width / 3);
            var text = new Rect(
                bounds.X + left, bounds.Y + padding.Top, bounds.Width - left - right, bounds.Height - padding.Top - padding.Bottom);
            if (look.Icon is { } icon && look.IconSize > 0 && text.Width > look.IconWidth)
            {
                var after = (icon.Placement == MarkdownLinkIconPlacement.AfterLabel) != rtl;
                var area = new Rect(
                    after ? text.Right - look.IconSize : text.Left, text.Top + (text.Height - look.IconSize) / 2, look.IconSize,
                    look.IconSize);
                if (icon.Image is { } image)
                {
                    DrawIconImage(drawing, image, area, session.Bitmap);
                }
                else
                {
                    this._glyph.FontFamily = icon.FontFamily;
                    this._glyph.FontSize = look.IconSize;
                    var glyphColor = selected ? color : owner.ThemeColor(icon.ForegroundResourceKey, icon.Foreground) ?? color;
                    drawing.DrawText(icon.Glyph, new Rect(area.X, text.Y, area.Width, text.Height), glyphColor, this._glyph);
                }

                text.X += after ? 0 : look.IconWidth;
                text.Width -= look.IconWidth;
            }

            this._label.FontSize = look.Em;
            this._label.FontWeight = look.Weight;
            drawing.DrawText(token.Label, text, color, this._label);
        }
    }

    private sealed partial class TokenSlot(TokenRenderer owner, CanvasTextRun run, TokenAppearance look, Size size, float baseline)
        : ICanvasTextInlineObject
    {
        internal MarkdownImageSource? Image => look.Icon?.Image;

        public Size Size => size;

        public float Baseline => baseline;

        public bool SupportsSideways => false;

        public Rect DrawBounds => new(0, 0, size.Width, size.Height);

        public CanvasLineBreakCondition BreakBefore => CanvasLineBreakCondition.Neutral;

        public CanvasLineBreakCondition BreakAfter => CanvasLineBreakCondition.Neutral;

        public void Draw(ICanvasTextRenderer renderer, Vector2 point, bool sideways, bool rtl, object brush)
        {
            owner.Draw(run, look, new Rect(point.X - (rtl ? size.Width : 0), point.Y, size.Width, size.Height), rtl);
        }
    }
}
