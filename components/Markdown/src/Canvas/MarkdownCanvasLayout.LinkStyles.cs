// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using System.Text;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.Text;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Text;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasLayout
{
    private readonly Dictionary<UnderlineFont, (float Offset, float Thickness)> _underlineMetrics = [];
    private bool _hasCustomLinkStyles;
    private int _linkStyleVersion;
    private CanvasStrokeStyle? _dottedLinkUnderline;

    internal bool HasLinkHoverEffects { get; private set; }

    internal void UpdateLinkStyles()
    {
        var fallback = this._configuration?.LinkStyle ?? default;
        var patterns = this._configuration?.LinkStylePatterns;
        var showAtRest = this._configuration?.ShowLinkUnderlinesAtRest != false;
        this._hasCustomLinkStyles = HasCustomStyle(fallback) || patterns?.Any(rule => HasCustomStyle(rule.Style)) == true;
        this._linkStyleVersion++;
        this.HasLinkHoverEffects = this._ink.LinkHoverForeground.HasValue
                                   || HasHover(fallback)
                                   || patterns?.Any(rule => HasHover(rule.Style)) == true;

        bool HasCustomStyle(MarkdownLinkStyle style)
        {
            var (rest, hover) = LinkUnderlines(style, showAtRest);
            return rest != MarkdownLinkUnderline.Solid
                   || hover != MarkdownLinkUnderline.Solid
                   || !this._ink.IsHighContrast
                   && (style.Foreground.HasValue
                       || style.ForegroundResourceKey is not null
                       || style.Background.HasValue
                       || style.BackgroundResourceKey is not null
                       || style.HoverBackground.HasValue
                       || style.HoverBackgroundResourceKey is not null);
        }

        bool HasHover(MarkdownLinkStyle style)
        {
            var (rest, hover) = LinkUnderlines(style, showAtRest);
            return rest != hover
                   || !this._ink.IsHighContrast
                   && (style.HoverForeground.HasValue
                       || style.HoverForegroundResourceKey is not null
                       || style.HoverBackground.HasValue
                       || style.HoverBackgroundResourceKey is not null);
        }
    }

    internal static MarkdownLinkStyle LinkStyleFor(string address, MarkdownConfiguration? configuration)
    {
        if (configuration is null)
        {
            return default;
        }

        foreach (var rule in configuration.LinkStylePatterns)
        {
            if (MarkdownConfiguration.MatchesLinkPattern(rule.Pattern, address))
            {
                return rule.Style;
            }
        }

        return configuration.LinkStyle;
    }

    private LinkStyleWindow? VisibleLinkStyles(Box box, Vector2 origin, double height)
    {
        if (!this._hasCustomLinkStyles || !box.Part.HasLinks)
        {
            return box.LinkStyles = null;
        }

        var top = -origin.Y;
        var bottom = top + height;
        if (box.LinkStyles is { } cached
            && cached.Version == this._linkStyleVersion
            && cached.Window.Top <= top
            && cached.Window.Bottom >= bottom)
        {
            return cached;
        }

        var window = new LinkWindow(top - height, bottom + height);
        var lines = box.TextLines;
        var visible = StyleCharactersIn(box.Layout, lines, window);
        var showAtRest = this._configuration?.ShowLinkUnderlinesAtRest != false;
        var spans = new List<LinkStyleSpan>();
        foreach (var link in box.Part.LinksIn(visible.Start, visible.End))
        {
            var style = LinkStyleFor(link.Address!, this._configuration);
            var (underline, hoverUnderline) = LinkUnderlines(style, showAtRest);
            var foreground = this.ThemeColor(style.ForegroundResourceKey, style.Foreground);
            var background = this.ThemeColor(style.BackgroundResourceKey, style.Background);
            var hoverBackground = this.ThemeColor(style.HoverBackgroundResourceKey, style.HoverBackground);
            if (underline == MarkdownLinkUnderline.Solid
                && hoverUnderline == MarkdownLinkUnderline.Solid
                && foreground is null
                && background is null
                && hoverBackground is null)
            {
                continue;
            }

            var range = new LinkCharacterRange(Math.Max(visible.Start, link.Start), Math.Min(visible.End, link.End));
            var underlines = UnderlineRanges(box.Layout, box.Part.RunsIn(range.Start, range.End), range);
            spans.Add(new(link.Start, underline, hoverUnderline, underlines, foreground, background, hoverBackground));
        }

        return box.LinkStyles = new(this._linkStyleVersion, window, [.. spans], lines);
    }

    private static LinkCharacterRange[] UnderlineRanges(CanvasTextLayout layout, IEnumerable<CanvasTextRun> runs, LinkCharacterRange range)
    {
        var ranges = new List<LinkCharacterRange>();
        foreach (var run in runs)
        {
            if ((run.Style & (MarkdownStyle.LinkLabel | MarkdownStyle.Underline)) != MarkdownStyle.LinkLabel
                || run.Image is not null
                || run.Token is not null
                || run.EmojiArtwork is not null && layout.GetInlineObject(run.Start) is not null)
            {
                continue;
            }

            var start = Math.Max(run.Start, range.Start);
            var end = Math.Min(run.Start + run.Text.Length, range.End);
            if (ranges.Count > 0 && ranges[^1].End == start)
            {
                ranges[^1] = ranges[^1] with { End = end };
            }
            else
            {
                ranges.Add(new(start, end));
            }
        }

        return [.. ranges];
    }

    private static TextLine[] CreateTextLines(CanvasTextLayout layout)
    {
        var end = 0;
        var bottom = layout.LayoutBounds.Top;
        var metrics = layout.GetLineMetrics();
        var lines = new TextLine[metrics.Length];
        for (var index = 0; index < metrics.Length; index++)
        {
            var line = metrics[index];
            bottom += line.Height;
            end += line.CharacterCount;
            lines[index] = new(end, line.Baseline, bottom);
        }

        return lines;
    }

    private static LinkCharacterRange StyleCharactersIn(CanvasTextLayout layout, TextLine[] lines, LinkWindow window)
    {
        var first = LineEndingAfter(lines, window.Top);
        if (first == lines.Length || window.Bottom <= layout.LayoutBounds.Top)
        {
            return default;
        }

        var last = Math.Min(LineEndingAfter(lines, window.Bottom), lines.Length - 1);
        return new(first > 0 ? lines[first - 1].End : 0, lines[last].End);
    }

    private static int LineEndingAfter(TextLine[] lines, double y)
    {
        var first = 0;
        var end = lines.Length;
        while (first < end)
        {
            var middle = first + (end - first) / 2;
            if (lines[middle].Bottom <= y)
            {
                first = middle + 1;
            }
            else
            {
                end = middle;
            }
        }

        return first;
    }

    internal static (MarkdownLinkUnderline AtRest, MarkdownLinkUnderline Hover) LinkUnderlines(MarkdownLinkStyle style, bool showAtRest)
    {
        var underline = NormalizeUnderline(style.Underline);
        return (showAtRest ? underline : MarkdownLinkUnderline.None, NormalizeUnderline(style.HoverUnderline ?? underline));
    }

    private static MarkdownLinkUnderline NormalizeUnderline(MarkdownLinkUnderline underline)
    {
        return underline switch
        {
            MarkdownLinkUnderline.None or MarkdownLinkUnderline.Dashed or MarkdownLinkUnderline.Dotted => underline,
            _ => MarkdownLinkUnderline.Solid,
        };
    }

    private static bool UsesStroke(MarkdownLinkUnderline underline)
    {
        return underline is MarkdownLinkUnderline.Dashed or MarkdownLinkUnderline.Dotted;
    }

    private static LinkCharacterRange HoverCharacters(Box box, float originY, double height, LinkHover link)
    {
        var window = new LinkWindow(-originY, height - originY);
        var layout = box.Layout;
        var bounds = layout.LayoutBounds;
        if (window.Top <= bounds.Top && window.Bottom >= bounds.Bottom)
        {
            return new(link.Start, link.End);
        }

        var visible = StyleCharactersIn(layout, box.TextLines, window);
        return new(Math.Max(visible.Start, link.Start), Math.Min(visible.End, link.End));
    }

    private (int Start, Color Color)? DrawParagraphText(
        CanvasDrawingSession drawing,
        Box box,
        Vector2 origin,
        Color foreground,
        double height,
        int from = 0,
        int to = 0,
        LinkHover? hover = null,
        Func<MarkdownImageSource, double, (CanvasBitmap Bitmap, Size Intrinsic)?>? linkIconBitmap = null)
    {
        var start = from < to ? from - box.Part.Start : 0;
        var end = from < to ? to - box.Part.Start : 0;
        if (box.EmojiLines is { } emoji)
        {
            this._activeEmojiCaches.Add(emoji);
            emoji.Draw(drawing, box, origin, height, foreground, this._ink.SelectedText, start, end);
            return null;
        }

        var layout = box.Layout;
        var styles = this.VisibleLinkStyles(box, origin, height);
        var hoveredLink = hover is { } link && box.Part == link.Part ? hover : null;
        var hoveredStart = hoveredLink?.Start;
        var activeStyle = hoveredLink is { } active ? LinkStyleFor(active.Address, this._configuration) : default;
        var hoverColor = this.ThemeColor(activeStyle.HoverForegroundResourceKey, activeStyle.HoverForeground)
                         ?? this._ink.LinkHoverForeground;
        var tint = hoveredLink is { } hit ? HoverCharacters(box, origin.Y, height, hit) : default;
        if (box.Part.HasTokens && this._tokens is not null)
        {
            this._tokens.Session = (drawing, height, start, end, foreground, tint, hoverColor, linkIconBitmap);
        }

        try
        {
            if (box.Part.HasMath)
            {
                this._mathSession = (drawing, foreground, start, end);
            }

            SetLinkStyles(restore: false);
            if (start < end)
            {
                layout.SetColor(start, end - start, this._ink.SelectedText);
            }

            if (box.Scripts is { } layers)
            {
                foreach (var layer in layers)
                {
                    var position = new Vector2(origin.X, origin.Y + layer.Offset);
                    using var clip = drawing.CreateLayer(1, layer.Clip, Matrix3x2.CreateTranslation(position));
                    DrawLayer(position);
                }
            }
            else
            {
                DrawLayer(origin);
            }
        }
        finally
        {
            if (box.Part.HasTokens && this._tokens is not null)
            {
                this._tokens.Session = null;
            }

            this._mathSession = null;

            if (start < end)
            {
                layout.SetColor(start, end - start, foreground);
                foreach (var span in box.CodeSpans)
                {
                    var first = Math.Max(span.Start, start);
                    var last = Math.Min(span.Start + span.Length, end);
                    if (first < last)
                    {
                        layout.SetColor(first, last - first, this.CodeColor(span.Style));
                    }
                }

                foreach (var run in box.Part.RunsIn(start, end))
                {
                    if (run.Style.HasFlag(MarkdownStyle.LinkLabel))
                    {
                        layout.SetColor(run.Start, run.Text.Length, this._ink.Link);
                    }
                    else if (box.InlineCode is not null && run.Style.HasFlag(MarkdownStyle.Code)
                             && this._metrics.InlineCode.Foreground is { } codeColor)
                    {
                        layout.SetColor(run.Start, run.Text.Length, codeColor);
                    }
                }
            }

            SetLinkStyles(restore: true);
        }

        return hoveredStart is { } startOfLink && hoverColor is { } ink && !tint.IsEmpty ? (startOfLink, ink) : null;

        void SetLinkStyles(bool restore)
        {
            if (hoverColor is { } color && !tint.IsEmpty)
            {
                layout.SetColor(tint.Start, tint.End - tint.Start, restore ? this._ink.Link : color);
            }

            if (styles is null)
            {
                return;
            }

            foreach (var span in styles.Spans)
            {
                var hovered = span.Start == hoveredStart;
                var background = hovered ? span.HoverBackground ?? span.Background : span.Background;
                var hideUnderline = (hovered ? span.HoverUnderline : span.Underline) != MarkdownLinkUnderline.Solid;
                foreach (var range in span.Underlines)
                {
                    if (hideUnderline)
                    {
                        layout.SetUnderline(range.Start, range.End - range.Start, restore);
                    }

                    if (span.Foreground is { } normal && (!hovered || hoverColor is null))
                    {
                        layout.SetColor(range.Start, range.End - range.Start, restore ? this._ink.Link : normal);
                    }

                    if (!restore && background is { } fill)
                    {
                        Fill(range.Start, Math.Clamp(start, range.Start, range.End), fill);
                        Fill(Math.Clamp(end, range.Start, range.End), range.End, fill);
                    }
                }
            }
        }

        void Fill(int first, int last, Color fill)
        {
            if (last <= first)
            {
                return;
            }

            foreach (var region in layout.GetCharacterRegions(first, last - first))
            {
                var bounds = region.LayoutBounds;
                bounds.X += origin.X;
                bounds.Y += origin.Y;
                drawing.FillRoundedRectangle(bounds, 2, 2, fill);
            }
        }

        void DrawLayer(Vector2 position)
        {
            using var clip = box.LinkTextClip is { } geometry
                ? drawing.CreateLayer(1, geometry, Matrix3x2.CreateTranslation(position))
                : null;
            drawing.DrawTextLayout(layout, position, foreground);
            if (styles is null)
            {
                return;
            }

            foreach (var span in styles.Spans)
            {
                var hovered = span.Start == hoveredStart;
                var underline = hovered ? span.HoverUnderline : span.Underline;
                if (!UsesStroke(underline))
                {
                    continue;
                }

                var color = (hovered ? hoverColor : null) ?? span.Foreground ?? this._ink.Link;
                var stroke = underline == MarkdownLinkUnderline.Dashed
                    ? this.DashedStroke
                    : this._dottedLinkUnderline ??= new() { DashStyle = CanvasDashStyle.Dot, DashCap = CanvasCapStyle.Round, };
                foreach (var range in span.Underlines)
                {
                    var first = Math.Clamp(start, range.Start, range.End);
                    var last = Math.Clamp(end, first, range.End);
                    this.DrawUnderline(drawing, box, position, styles, range.Start, first, color, stroke);
                    this.DrawUnderline(drawing, box, position, styles, first, last, this._ink.SelectedText, stroke);
                    this.DrawUnderline(drawing, box, position, styles, last, range.End, color, stroke);
                }
            }
        }
    }

    private void DrawUnderline(
        CanvasDrawingSession drawing,
        Box box,
        Vector2 origin,
        LinkStyleWindow styles,
        int start,
        int end,
        Color color,
        CanvasStrokeStyle stroke)
    {
        if (start >= end)
        {
            return;
        }

        var lines = styles.Lines;
        var line = 0;
        var hi = lines.Length;
        while (line < hi)
        {
            var mid = line + (hi - line) / 2;
            if (lines[mid].End <= start)
            {
                line = mid + 1;
            }
            else
            {
                hi = mid;
            }
        }

        var scale = drawing.Dpi / 96;
        var offsets = styles.UnderlineMetrics ??= [];
        foreach (var region in box.Layout.GetCharacterRegions(start, end - start))
        {
            while (line + 1 < lines.Length && region.CharacterIndex >= lines[line].End)
            {
                line++;
            }

            var rect = region.LayoutBounds;
            if (rect.Width > 0 && line < lines.Length)
            {
                if (!offsets.TryGetValue(region.CharacterIndex, out var metrics))
                {
                    offsets.Add(region.CharacterIndex, metrics = this.LinkUnderlineMetrics(box, region.CharacterIndex));
                }

                var (offset, nativeThickness) = metrics;
                var thickness = Math.Max(1 / scale, nativeThickness);
                var baseline = MathF.Round((origin.Y + (float)rect.Top + lines[line].Baseline) * scale) / scale;
                var y = baseline + offset + thickness / 2;
                drawing.DrawLine(origin.X + (float)rect.Left, y, origin.X + (float)rect.Right, y, color, thickness, stroke);
            }
        }
    }

    private (float Offset, float Thickness) LinkUnderlineMetrics(Box box, int index)
    {
        var layout = box.Layout;
        var family = layout.GetFontFamily(index);
        var run = box.Part.RunsIn(index, index + 1).FirstOrDefault();
        var source = run?.Style.HasFlag(MarkdownStyle.Code) == true ? this._metrics.CodeFont : this._font;
        if (source.AsSpan(source.LastIndexOf('#') + 1).Equals(family, StringComparison.OrdinalIgnoreCase))
        {
            family = source;
        }

        // Use the display rune for fallback fonts and share the probe for ordinary ASCII text.
        var sample = Rune.TryGetRuneAt(box.Part.Text, index, out var glyph) && !glyph.IsAscii && !Rune.IsWhiteSpace(glyph)
            ? glyph
            : new Rune('M');
        var font = new UnderlineFont(
            family, layout.GetFontSize(index), layout.GetFontWeight(index), layout.GetFontStyle(index), layout.GetFontStretch(index),
            layout.GetLocaleName(index), sample);
        if (this._underlineMetrics.TryGetValue(font, out var metrics))
        {
            return metrics;
        }

        using var format = new CanvasTextFormat
        {
            FontFamily = font.Family,
            FontSize = font.Size,
            FontWeight = font.Weight,
            FontStyle = font.Style,
            FontStretch = font.Stretch,
            LocaleName = font.Locale,
            WordWrapping = CanvasWordWrapping.NoWrap,
        };
        metrics = MarkdownCanvasTextMetrics.MeasureUnderline(this._device, format, sample.ToString());
        if (this._underlineMetrics.Count == 128)
        {
            this._underlineMetrics.Clear();
        }

        this._underlineMetrics.Add(font, metrics);
        return metrics;
    }

    private readonly record struct UnderlineFont(
        string Family,
        float Size,
        FontWeight Weight,
        FontStyle Style,
        FontStretch Stretch,
        string Locale,
        Rune Sample);

    internal readonly record struct LinkHover(CanvasParagraph Part, int Start, int End, string Address)
    {
        internal LinkHover(CanvasParagraph part, CanvasMarkup link)
            : this(part, link.Start, link.End, link.ActivationAddress!)
        {
        }
    }

    internal sealed record LinkStyleWindow(int Version, LinkWindow Window, LinkStyleSpan[] Spans, TextLine[] Lines)
    {
        private Dictionary<int, Color>? _glyphColors;

        internal Dictionary<int, (float Offset, float Thickness)>? UnderlineMetrics { get; set; }

        internal Color GlyphColor(int start, Color fallback)
        {
            if (this._glyphColors is null)
            {
                this._glyphColors = [];
                foreach (var span in this.Spans)
                {
                    if (span.Foreground is { } color)
                    {
                        this._glyphColors[span.Start] = color;
                    }
                }
            }

            return this._glyphColors.GetValueOrDefault(start, fallback);
        }
    }

    internal readonly record struct LinkStyleSpan(
        int Start,
        MarkdownLinkUnderline Underline,
        MarkdownLinkUnderline HoverUnderline,
        LinkCharacterRange[] Underlines,
        Color? Foreground,
        Color? Background,
        Color? HoverBackground);

    internal readonly record struct TextLine(int End, float Baseline, double Bottom);
}
