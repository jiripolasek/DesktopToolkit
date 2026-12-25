// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.Text;
using Windows.Foundation;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasLayout
{
    private readonly KeyValuePair<string, MarkdownLinkIcon>[] _linkIconRules;
    private readonly IReadOnlyList<MarkdownLinkIconPattern> _linkIconPatterns;
    private readonly Func<string, Color?>? _themeColor;
    private readonly Dictionary<(string Glyph, string FontFamily, float Size), (CanvasTextLayout Layout, Rect Ink)> _linkIconLayouts = [];
    private readonly Uri? _documentUri;
    private readonly Guid? _resourceOwnerId;
    private Dictionary<(CanvasParagraph Part, CanvasMarkup Link), MarkdownLinkIcon?>? _evaluatedLinkIcons;
    private Dictionary<string, Color?>? _themeColors;

    internal int RealizedLinkIconLayoutCount => this._linkIconLayouts.Count;

    internal IEnumerable<MarkdownImageSource> RealizedLinkIconImages =>
        this._shapes.Values.SelectMany(shape => shape.LinkGlyphs).Select(glyph => glyph.Icon.Image).OfType<MarkdownImageSource>().Concat(
            this._shapes.Values.SelectMany(shape => shape.TokenImages ?? Enumerable.Empty<MarkdownImageSource>()));

    private bool HasLinkIconRules => this._linkIconRules.Length > 0 || this._linkIconPatterns.Count > 0;

    // The rendered text alone cannot identify the links in a paragraph.
    private CanvasParagraph? LinkPart(CanvasParagraph part)
    {
        return this.HasLinkIconRules && part.HasLinks ? part : null;
    }

    private static LinkCharacterRange LinkCharactersIn(CanvasTextLayout layout, LinkWindow window, int length)
    {
        var bounds = layout.LayoutBounds;
        if (window.Bottom <= bounds.Top || window.Top >= bounds.Bottom)
        {
            return default;
        }

        if (window.Top <= bounds.Top && window.Bottom >= bounds.Bottom)
        {
            return new(0, length);
        }

        var firstCharacter = 0;
        var endCharacter = 0;
        var top = bounds.Top;
        foreach (var line in layout.GetLineMetrics())
        {
            if (top >= window.Bottom)
            {
                break;
            }

            endCharacter += line.CharacterCount;
            top += line.Height;
            if (top <= window.Top)
            {
                firstCharacter = endCharacter;
            }
        }

        return new(firstCharacter, endCharacter);
    }

    private static LinkWindow LinkCoverage(CanvasTextLayout layout, LinkCharacterRange characters, int length)
    {
        if (characters.IsEmpty)
        {
            return default;
        }

        if (characters.Start == 0 && characters.End == length)
        {
            return LinkWindow.Entire;
        }

        // Coverage uses the final wrapping after spacing is added.
        var top = layout.LayoutBounds.Top;
        var coveredTop = double.PositiveInfinity;
        var coveredBottom = double.NegativeInfinity;
        var start = 0;
        foreach (var line in layout.GetLineMetrics())
        {
            var end = start + line.CharacterCount;
            if (end > characters.End)
            {
                break;
            }

            if (start >= characters.Start)
            {
                coveredTop = Math.Min(coveredTop, top);
                coveredBottom = top + line.Height;
            }

            top += line.Height;
            start = end;
        }

        return new(coveredTop, coveredBottom);
    }

    private List<LinkIconSpacing>? AddLinkIconSpacing(CanvasParagraph part, CanvasTextLayout layout, LinkCharacterRange characters)
    {
        if (characters.IsEmpty)
        {
            return null;
        }

        List<LinkIconSpacing>? spacing = null;
        foreach (var link in part.LinksIn(characters.Start, characters.End))
        {
            var start = link.Start;
            var end = link.End;
            while (start < end && char.IsWhiteSpace(part.Text[start]))
            {
                start++;
            }

            while (end > start && char.IsWhiteSpace(part.Text[end - 1]))
            {
                end--;
            }

            if (start == end
                || this.MatchLinkIcon(part, link, link.Address!) is not { } icon
                || icon.Image is null && (string.IsNullOrWhiteSpace(icon.Glyph) || string.IsNullOrWhiteSpace(icon.FontFamily)))
            {
                continue;
            }

            var after = icon.Placement == MarkdownLinkIconPlacement.AfterLabel;
            var edge = after ? end - 1 : start;
            if (edge < characters.Start || edge >= characters.End)
            {
                continue;
            }

            _ = layout.GetCaretPosition(edge, after, out var region);
            var cluster = region.CharacterIndex;
            var em = layout.GetFontSize(cluster);
            var scale = icon.FontScale > 0 && double.IsFinite(icon.FontScale) ? icon.FontScale : MarkdownLinkIcon.DefaultFontScale;
            var fontSize = em * (float)scale;
            var slotWidth = em * (float)(scale / MarkdownLinkIcon.DefaultFontScale);
            if (cluster >= link.Start
                && region.CharacterCount > 0
                && cluster + region.CharacterCount <= link.End
                && fontSize > 0
                && float.IsFinite(fontSize)
                && region.LayoutBounds.Width + slotWidth <= layout.RequestedSize.Width + .1)
            {
                (spacing ??= []).Add(
                    new(
                        cluster, region.CharacterCount, link.Start, icon, slotWidth, fontSize, region.LayoutBounds.Width,
                        layout.GetLeadingCharacterSpacing(cluster), layout.GetTrailingCharacterSpacing(cluster)));
            }
        }

        if (spacing is null)
        {
            return null;
        }

        var plainLines = part.TableRoot is not null ? layout.GetLineMetrics() : null;
        var plainWidth = plainLines is not null ? layout.LayoutBounds.Width : 0;
        // Reserve room on an edge cluster without inserting a character.
        foreach (var slot in spacing)
        {
            var after = slot.Icon.Placement == MarkdownLinkIconPlacement.AfterLabel;
            layout.SetCharacterSpacing(
                slot.Start, slot.Length, slot.Leading + (after ? 0 : slot.Width), slot.Trailing + (after ? slot.Width : 0), 0);
        }

        if (plainLines is not null
            && (layout.LayoutBounds.Width > Math.Max(plainWidth, layout.RequestedSize.Width) + .1
                || !plainLines.Select(line => line.CharacterCount)
                    .SequenceEqual(layout.GetLineMetrics().Select(line => line.CharacterCount))))
        {
            foreach (var slot in spacing)
            {
                layout.SetCharacterSpacing(slot.Start, slot.Length, slot.Leading, slot.Trailing, 0);
            }

            return null;
        }

        return spacing;
    }

    private MarkdownLinkIcon? MatchLinkIcon(CanvasParagraph part, CanvasMarkup link, string address)
    {
        if (this._evaluatedLinkIcons?.TryGetValue((part, link), out var cached) == true)
        {
            return cached;
        }

        var icon = this.SelectLinkIcon(part, link, address, out var evaluated);
        if (evaluated)
        {
            (this._evaluatedLinkIcons ??= [])[(part, link)] = icon;
        }

        return icon;
    }

    private MarkdownLinkIcon? SelectLinkIcon(CanvasParagraph part, CanvasMarkup link, string address, out bool evaluated)
    {
        evaluated = false;
        MarkdownResourceRequest? request = null;
        string? label = null;
        foreach (var rule in this._linkIconPatterns)
        {
            if (!MarkdownConfiguration.MatchesLinkPattern(rule.Pattern, address))
            {
                continue;
            }

            if (rule.Selector is not { } selectIcon)
            {
                return rule.Icon;
            }

            if (!evaluated)
            {
                this.CheckLinkSelectionCurrent();
                evaluated = true;
                request = MarkdownMedia.LinkRequest(address, this._documentUri, this._configuration, this.Recovery, this._resourceOwnerId);
                this.CheckLinkSelectionCurrent();
            }

            if (request is not { } data)
            {
                continue;
            }

            MarkdownLinkIcon? icon = null;
            try
            {
                icon = selectIcon(data, label ??= part.LinkLabel(link));
            }
            catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
            {
                this.Recovery?.Report(
                    MarkdownFailureStage.Host, "SelectLinkIcon", MarkdownRecovery.Skipped, error, link.From, link.To - link.From);
            }

            this.CheckLinkSelectionCurrent();
            if (icon.HasValue)
            {
                return icon;
            }
        }

        foreach (var (prefix, icon) in this._linkIconRules)
        {
            if (address.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return icon;
            }
        }

        return null;
    }

    private void CheckLinkSelectionCurrent()
    {
        if (this._isArrangementCurrent?.Invoke() == false)
        {
            throw new LinkSelectionInvalidatedException();
        }
    }

    private LinkGlyph[] PlaceLinkGlyphs(CanvasTextLayout layout, List<LinkIconSpacing>? spacing)
    {
        if (spacing is null)
        {
            return [];
        }

        var glyphs = new List<LinkGlyph>(spacing.Count);
        foreach (var slot in spacing)
        {
            var leading = layout.GetCaretPosition(slot.Start, false, out var region);
            if (region.LayoutBounds.Width < slot.OriginalWidth + slot.Width - 0.1)
            {
                continue;
            }

            var trailing = layout.GetCaretPosition(slot.Start, true);
            var after = slot.Icon.Placement == MarkdownLinkIconPlacement.AfterLabel;
            var edge = after ? trailing.X : leading.X;
            var slotOnLeft = edge < (after ? leading.X : trailing.X);
            var line = region.LayoutBounds;
            var slotBounds = new Rect(slotOnLeft ? edge : edge - slot.Width, line.Y, slot.Width, line.Height);
            var available = slot.Width * .8f;
            var centerX = edge + (slotOnLeft ? available / 2 : -available / 2);
            var centerY = line.Y + line.Height / 2;
            if (slot.Icon.Image is not null)
            {
                var size = Math.Min(slot.FontSize, Math.Min(available, line.Height));
                var imageBounds = new Rect(centerX - size / 2, centerY - size / 2, size, size);
                glyphs.Add(new(slot.Start, slot.LinkStart, slot.Icon, slotBounds, imageBounds, null, default, false, default, false));
                continue;
            }

            var (glyphLayout, ink) = this.LinkIconLayout(slot.Icon, slot.FontSize);
            var width = Math.Min(available, ink.Width);
            var height = Math.Min(line.Height, ink.Height);
            var bounds = new Rect(centerX - width / 2, centerY - height / 2, width, height);
            var drawOrigin = new Vector2((float)(centerX - ink.X - ink.Width / 2), (float)(centerY - ink.Y - ink.Height / 2));
            var foreground = this.ThemeColor(slot.Icon.ForegroundResourceKey, slot.Icon.Foreground);
            glyphs.Add(
                new(
                    slot.Start, slot.LinkStart, slot.Icon, slotBounds, bounds, glyphLayout, drawOrigin,
                    ink.Width > width || ink.Height > height, foreground ?? this._ink.Link, !foreground.HasValue));
        }

        return [.. glyphs];
    }

    private (CanvasTextLayout Layout, Rect Ink) LinkIconLayout(MarkdownLinkIcon icon, float size)
    {
        var key = (icon.Glyph, icon.FontFamily, size);
        if (!this._linkIconLayouts.TryGetValue(key, out var glyph))
        {
            using var format = new CanvasTextFormat
            {
                FontFamily = icon.FontFamily, FontSize = size, WordWrapping = CanvasWordWrapping.NoWrap,
            };
            var layout = new CanvasTextLayout(this._device, icon.Glyph, format, size * 4, size * 2);
            this._linkIconLayouts[key] = glyph = (layout, layout.DrawBounds);
        }

        return glyph;
    }

    private Color? ThemeColor(string? key, Color? fallback)
    {
        if (this._ink.IsHighContrast || string.IsNullOrEmpty(key))
        {
            return this._ink.IsHighContrast ? null : fallback;
        }

        var colors = this._themeColors ??= [];
        if (!colors.TryGetValue(key, out var color))
        {
            color = this._themeColor?.Invoke(key) ?? (key == "SecondaryLinkIconForeground" ? this._ink.SecondaryForeground : null);
            colors.Add(key, color);
        }

        return color ?? fallback;
    }

    private void PruneLinkIconLayouts()
    {
        if (this._linkIconLayouts.Count == 0)
        {
            return;
        }

        var live = this._shapes.Values.SelectMany(shape => shape.LinkGlyphs).Select(glyph => glyph.Layout).ToHashSet();
        foreach (var (key, glyph) in this._linkIconLayouts.ToArray())
        {
            if (!live.Contains(glyph.Layout))
            {
                this._linkIconLayouts.Remove(key);
                glyph.Layout.Dispose();
            }
        }
    }

    private static CanvasGeometry? CreateLinkTextClip(CanvasTextLayout layout, LinkGlyph[] glyphs)
    {
        if (glyphs.Length == 0)
        {
            return null;
        }

        // Native underlines can span character spacing. Clip the text draw around the glyph slots.
        using var gaps = new CanvasPathBuilder(layout.Device);
        gaps.SetFilledRegionDetermination(CanvasFilledRegionDetermination.Winding);
        foreach (var glyph in glyphs)
        {
            using var rectangle = CanvasGeometry.CreateRectangle(layout.Device, glyph.SlotBounds);
            gaps.AddGeometry(rectangle);
        }

        var bounds = layout.DrawBounds;
        bounds.Union(layout.LayoutBounds);
        using var text = CanvasGeometry.CreateRectangle(
            layout.Device, new Rect(bounds.X - 1, bounds.Y - 1, bounds.Width + 2, bounds.Height + 2));
        using var slots = CanvasGeometry.CreatePath(gaps);
        return text.CombineWith(slots, Matrix3x2.Identity, CanvasGeometryCombine.Exclude);
    }

    internal delegate (CanvasBitmap Bitmap, Size Intrinsic)? LinkIconLoader(MarkdownImageSource image, Rect bounds);

    private void DrawLinkGlyphs(
        CanvasDrawingSession drawing,
        Box box,
        float scroll,
        double height,
        int selectionStart,
        int selectionEnd,
        LinkIconLoader? linkIconBitmap,
        (int Start, Color Color)? hoverInk = null)
    {
        var origin = new Vector2(box.Origin.X, box.Origin.Y - scroll);
        foreach (var glyph in box.LinkGlyphs)
        {
            var bounds = glyph.Bounds;
            bounds.X += origin.X;
            bounds.Y += origin.Y;
            if (bounds.Bottom <= 0 || bounds.Top >= height)
            {
                continue;
            }

            if (glyph.Layout is { } text)
            {
                using var clip = glyph.IsClipped ? drawing.CreateLayer(1, bounds) : null;
                var position = box.Part.Start + glyph.Start;
                var foreground = !glyph.UsesLinkForeground ? glyph.Foreground :
                    hoverInk is { } ink && ink.Start == glyph.LinkStart ? ink.Color :
                    box.LinkStyles?.GlyphColor(glyph.LinkStart, glyph.Foreground) ?? glyph.Foreground;
                var color = selectionStart <= position && position < selectionEnd ? this._ink.SelectedText : foreground;
                drawing.DrawTextLayout(text, origin + glyph.DrawOrigin, color);
            }
            else if (glyph.Icon.Image is { } image)
            {
                DrawIconImage(drawing, image, bounds, linkIconBitmap);
            }
        }
    }

    private static void DrawIconImage(
        CanvasDrawingSession drawing,
        MarkdownImageSource image,
        Rect bounds,
        LinkIconLoader? bitmap)
    {
        if (bounds.Width > 0 && bounds.Height > 0 && bitmap?.Invoke(image, bounds) is { } artwork)
        {
            var fit = MarkdownMedia.FitImage(artwork.Intrinsic, new(bounds.Width, bounds.Height));
            drawing.DrawImage(
                artwork.Bitmap,
                new Rect(bounds.X + (bounds.Width - fit.Width) / 2, bounds.Y + (bounds.Height - fit.Height) / 2, fit.Width, fit.Height));
        }
    }

    private readonly record struct LinkIconSpacing(
        int Start,
        int Length,
        int LinkStart,
        MarkdownLinkIcon Icon,
        float Width,
        float FontSize,
        double OriginalWidth,
        float Leading,
        float Trailing);

    internal readonly record struct LinkCharacterRange(int Start, int End)
    {
        internal bool IsEmpty => this.Start >= this.End;
    }

    internal readonly record struct LinkWindow(double Top, double Bottom)
    {
        internal static LinkWindow Entire => new(double.NegativeInfinity, double.PositiveInfinity);

        internal bool Covers(LinkWindow other, double height, bool hasGlyphs)
        {
            if (other.Bottom <= 0 || other.Top >= height)
            {
                return !hasGlyphs;
            }

            return Math.Max(0, this.Top) <= Math.Max(0, other.Top) && Math.Min(height, this.Bottom) >= Math.Min(height, other.Bottom);
        }
    }

    internal sealed class LinkSelectionInvalidatedException : OperationCanceledException;

    internal readonly record struct LinkGlyph(
        int Start,
        int LinkStart,
        MarkdownLinkIcon Icon,
        Rect SlotBounds,
        Rect Bounds,
        CanvasTextLayout? Layout,
        Vector2 DrawOrigin,
        bool IsClipped,
        Color Foreground,
        bool UsesLinkForeground);
}
