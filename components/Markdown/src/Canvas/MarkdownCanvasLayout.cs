// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using System.Numerics;
using Markdig.Extensions.Alerts;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.Text;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Text;
using FontWeights = Microsoft.UI.Text.FontWeights;

namespace JPSoftworks.DesktopToolkit.Controls;

internal readonly record struct CanvasInk(
    Color Text,
    Color Link,
    Color Stroke,
    Color CodeBackground,
    Color Selection,
    Color SelectedText,
    Color Placeholder,
    IReadOnlyDictionary<string, Color> Alerts)
{
    internal Color TableBorder { get; init; }

    internal Color? LinkHoverForeground { get; init; }

    internal Color SecondaryForeground { get; init; }

    internal bool IsHighContrast { get; init; }

    internal Color TableBackground { get; init; }

    internal Color InlineCodeBackground { get; init; }

    internal Color QuoteBorder { get; init; }

    internal Color QuoteForeground { get; init; }

    internal Color ThematicBreak { get; init; }

    internal Color HeadingRule { get; init; }

    internal Color ContainerOutline { get; init; }

    internal Color MutedHeading { get; init; }

    internal Color TaskBackground { get; init; }

    internal Color TaskChecked { get; init; }

    internal Color TaskBorder { get; init; }

    internal Color TaskMark { get; init; }
}

internal readonly record struct CanvasHeadingStyle(
    float Scale, FontWeight FontWeight, float GapBefore, float GapAfter, float LineHeight, Color? Foreground = null);

internal readonly record struct CanvasBlockMetrics(
    float ParagraphGap,
    float HeadingGap,
    float ListGap,
    float RuleThickness,
    float RulePaddingScale,
    float QuoteInset,
    float QuoteRailWidth,
    float AlertPadding,
    float AlertTitleGap,
    float IconSize,
    float IconSpacing,
    float BodyLineHeight,
    bool IsCompact,
    CanvasHeadingStyle[] Headings,
    float LineSpacingScale = 1,
    double MaxContentWidth = double.PositiveInfinity)
{
    internal const float DefaultCodeRadius = 6;

    internal Microsoft.UI.Xaml.Thickness? ViewerPadding { get; init; }

    internal Microsoft.UI.Xaml.Thickness CodePadding { get; init; } = new(10);

    internal Microsoft.UI.Xaml.Thickness CellPadding { get; init; } = new(8, 7, 8, 7);

    internal string CodeFont { get; init; } = "Consolas";

    internal FontWeight BoldFontWeight { get; init; }

    internal float CodeScale { get; init; } = 1;

    internal bool HasBodyLineHeight { get; init; }

    internal float CodeLineHeight { get; init; }

    internal float CodeRadius { get; init; } = DefaultCodeRadius;

    internal CanvasInlineCodeStyle InlineCode { get; init; }

    internal float TaskSize { get; init; } = 16;

    internal float ListIndent { get; init; } = 16;

    internal float BulletIndent { get; init; }

    internal float? BulletSpacing { get; init; }

    internal Func<int, (string? Symbol, Color? Foreground)>? BulletStyle { get; init; }

    internal float RuleHeight { get; init; } = 2;

    internal float InlineImageSize { get; init; } = (float)MarkdownMedia.InlineImageSize;

    internal float CellImageSize { get; init; } = (float)MarkdownMedia.CellImageSize;
}

internal sealed partial class MarkdownCanvasLayout : IDisposable
{
    internal const int GripSize = 22;
    private const int CodeScrollHeight = 14;
    internal const int BlockGripWidth = 18;
    private const int DocumentPadding = 16;
    private const int HeadingIndicatorWidth = 16;
    internal const int NestingIndent = 16;
    internal const int DisclosureIndent = 24;
    private readonly Dictionary<CanvasParagraph, Box> _index = [];
    private readonly List<Box> _boxes = [];
    private readonly List<(double Top, double Bottom, int First, int End)> _bands = [];
    private readonly Dictionary<CanvasBlock, Rect> _blockBounds = [];
    private readonly Dictionary<CanvasTable, Rect> _tableBounds = [];
    private readonly Dictionary<CanvasHtmlBlockRange, Rect> _containerBounds = [];
    private readonly List<(CanvasBlock Block, Rect Rail, Color Ink)> _quoteRails = [];
    private readonly MarkdownCodeBlockHeaderOptions _codeHeaderOptions;
    private readonly CanvasDevice _device;
    private readonly CanvasInk _ink;
    private readonly CanvasBlockMetrics _metrics;
    private readonly Func<MarkdownImageSource, double, double, MarkdownImagePlacement, (Size Size, Size? HostSize)> _measureImage;
    private readonly float _size;
    private readonly string _font;
    private readonly int _codeTabSize;
    private readonly Func<CanvasParagraph, bool>? _canSetCodeLanguage;
    private readonly MarkdownConfiguration? _configuration;
    private readonly Func<MarkdownCodeStyle, Color?>? _codeColor;
    private readonly Dictionary<MarkdownCodeStyle, Color> _codeColors = [];

    private readonly Dictionary<(string Text, float Width, CanvasParagraphKind Kind, int Heading, CanvasParagraph? LinkPart,
        CanvasImageReferences? ImageReferences), float> _heights = [];

    private readonly Dictionary<ShapeKey, Shape> _requestedShapes = [];
    private readonly Queue<ShapeKey> _requestedOrder = [];
    private Dictionary<ShapeKey, Shape> _shapes = [];
    private Dictionary<int, double> _codeOffsets = [];
    private bool _wrapCodeLines = true;
    private bool _showCodeLineNumbers;

    // Widens both margins to center a limited text column.
    private int _readingMargin;
    private float? _measuredColumn;
    private (float Baseline, float Height, float Advance)? _codeLine;
    private Dictionary<(int Level, string Marker), (string Symbol, float Gutter, Color Foreground)>? _bullets;

    private MarkdownCanvasDocument? _document;
    private Func<bool>? _isArrangementCurrent;
    private bool _hasLinkParts;
    private double _windowTop;
    private double _windowBottom;

    internal CanvasStrokeStyle DashedStroke { get; } = new() { DashStyle = CanvasDashStyle.Dash };

    internal List<AlertTitle> AlertTitles { get; } = [];

    internal List<(CanvasParagraph Part, Rect Bounds)> CodeHeaders { get; } = [];

    internal List<Box> CodeScrollBars { get; } = [];

    internal bool ShowCodeLineNumbers
    {
        get => this._showCodeLineNumbers;
        set
        {
            if (this._showCodeLineNumbers != value)
            {
                this._showCodeLineNumbers = value;
                this._measuredColumn = null;
            }
        }
    }

    internal bool WrapCodeLines
    {
        get => this._wrapCodeLines;
        set
        {
            if (this._wrapCodeLines != value)
            {
                this._wrapCodeLines = value;
                this._heights.Clear();
                this._codeOffsets.Clear();
            }
        }
    }

    internal List<(CanvasBlockPreview Preview, Rect Bounds)> BlockPreviews { get; } = [];

    internal bool ShowCodePreviews { get; set; } = true;

    internal List<(CanvasBlockPreview Preview, Box Caption)> ContainerCaptions { get; } = [];

    internal MarkdownRecoveryLog? Recovery { get; set; }

    internal CanvasParagraph? ActivePart { get; set; }

    internal CanvasBlockMetrics Metrics => this._metrics;

    private float ListGutterLeft => this.ContentLeft - HeadingIndicatorWidth - 2;

    // Block rails share the grip column.
    internal float RailLeft => this.ListGutterLeft - BlockGripWidth;

    private Microsoft.UI.Xaml.Thickness Insets => this._metrics.ViewerPadding
                                                  ?? (this._metrics.IsCompact
                                                      ? new(12, 8, 12, 8)
                                                      : new(DocumentPadding + GripSize, DocumentPadding, DocumentPadding, DocumentPadding));

    private float ContentLeft => (float)this.Insets.Left + this._readingMargin;

    internal double DesiredWidth { get; private set; }

    internal CanvasInk Ink => this._ink;

    internal double Height { get; private set; }

    internal int ArrangementVersion { get; private set; }

    internal bool HasWindowedLinkIcons { get; private set; }

    internal IReadOnlyList<Box> Boxes => this._boxes;

    internal int RealizedShapeCount => this._shapes.Count + this._requestedShapes.Count;

    internal MarkdownCanvasLayout(
        CanvasDevice device,
        CanvasInk ink,
        CanvasBlockMetrics metrics,
        double size,
        string font,
        Func<MarkdownImageSource, double, double, MarkdownImagePlacement, (Size Size, Size? HostSize)> measureImage,
        MarkdownCodeBlockHeaderOptions codeHeaderOptions,
        int codeTabSize,
        MarkdownConfiguration? configuration = null,
        Func<MarkdownCodeStyle, Color?>? codeColor = null,
        Func<CanvasParagraph, bool>? canSetCodeLanguage = null,
        Uri? documentUri = null,
        Guid? resourceOwnerId = null,
        Func<string, Color?>? themeColor = null)
    {
        this._device = device;
        this._ink = ink;
        this._metrics = metrics;
        this._size = (float)size;
        this._font = font;
        this._measureImage = measureImage;
        this._codeHeaderOptions = codeHeaderOptions;
        this._codeTabSize = codeTabSize;
        this._configuration = configuration;
        this._codeColor = codeColor;
        this._canSetCodeLanguage = canSetCodeLanguage;
        this._linkIconRules = configuration?.LinkIcons.OrderByDescending(rule => rule.Key.Length).ToArray() ?? [];
        this._linkIconPatterns = configuration?.LinkIconPatterns ?? [];
        this._themeColor = themeColor;
        this._documentUri = documentUri;
        this._resourceOwnerId = resourceOwnerId;
        this.UpdateLinkStyles();
    }

    public void Dispose()
    {
        foreach (var shape in this._shapes.Values)
        {
            shape.Dispose();
        }

        this._shapes.Clear();
        this._activeEmojiCaches.Clear();
        this.ClearRequested();
        this._heights.Clear();
        this.DashedStroke.Dispose();
        this._dottedLinkUnderline?.Dispose();
        this._cellWidthFormat?.Dispose();
        this._imageLabelFormat?.Dispose();
        this._tokens?.Dispose();
        this._lineNumberFormat?.Dispose();
        foreach (var glyph in this._linkIconLayouts.Values)
        {
            glyph.Layout.Dispose();
        }

        this._linkIconLayouts.Clear();
        this._evaluatedLinkIcons?.Clear();
        this._cellWidths.Clear();
        this._cellHeights.Clear();
        this._boxes.Clear();
        this._index.Clear();
    }

    private int ReadingMargin(double viewport)
    {
        return this._metrics.IsCompact || !double.IsFinite(this._metrics.MaxContentWidth)
            ? 0
            : (int)Math.Max(0, (viewport - this.Insets.Left - this.Insets.Right - this._metrics.MaxContentWidth) / 2);
    }

    private float ColumnWidth(double viewport)
    {
        return (float)Math.Max(
            this._metrics.ViewerPadding.HasValue ? 1 : 16,
            viewport - this.Insets.Left - this.Insets.Right - 2 * this.ReadingMargin(viewport));
    }

    internal bool HasMeasuredWidth(double viewport)
    {
        return this._measuredColumn == this.ColumnWidth(viewport);
    }

    internal bool InRailGutter(double x)
    {
        return x >= this.RailLeft && x < this.RailLeft + BlockGripWidth;
    }

    internal bool Covers(double top, double height)
    {
        return top >= this._windowTop && top + height <= this._windowBottom;
    }

    private ShapeKey Key(CanvasParagraph p, float width, TableColumnAlign? align, bool decorateLinks = false)
    {
        return new(
            this._document!.Source[p.From..p.To], p.Text, width, p.Kind, p.Heading, p.Table is not null, p.HeaderCell, align, p.FenceInfo,
            this.UnwrappedCode(p), decorateLinks ? this.LinkPart(p) : null, p.HasTokens ? this._tokenRevision : 0,
            p.ImageReferences, p.HasMath ? this._document.Snapshot.Registry?.MathRenderer : null, this.EditingOffset(p));
    }

    private bool UnwrappedCode(CanvasParagraph part)
    {
        return !this.WrapCodeLines && part.Kind == CanvasParagraphKind.Code && part.Table is null;
    }

    internal void ClearCodeOffsets()
    {
        this._codeOffsets.Clear();
    }

    private void RemapCodeOffsets(MarkdownCanvasDocument previous, MarkdownCanvasDocument next)
    {
        var prefix = previous.Source.AsSpan().CommonPrefixLength(next.Source);
        var delta = next.Source.Length - previous.Source.Length;
        var offsets = new Dictionary<int, double>();
        foreach (var part in previous.Parts)
        {
            if (!this.UnwrappedCode(part) || !this._codeOffsets.TryGetValue(part.From, out var offset))
            {
                continue;
            }

            // Follow an intact block shifted by an edit, or keep its position during a body edit.
            var shifted = part.From + delta;
            if (part.To > prefix
                && shifted >= 0
                && next.Source.AsSpan(shifted, part.To - part.From).SequenceEqual(previous.Source.AsSpan(part.From, part.To - part.From)))
            {
                offsets[shifted] = offset;
            }
            else if (part.From < prefix)
            {
                offsets[part.From] = offset;
            }
        }

        this._codeOffsets = offsets;
    }

    private Shape Demand(CanvasParagraph part, float width)
    {
        var key = this.Key(part, width, part.Alignment);
        if (this._shapes.TryGetValue(key, out var shape) || this._requestedShapes.TryGetValue(key, out shape))
        {
            return shape;
        }

        if (this._requestedOrder.Count == 8)
        {
            var oldest = this._requestedOrder.Dequeue();
            this._requestedShapes[oldest].Dispose();
            this._requestedShapes.Remove(oldest);
        }

        this._requestedOrder.Enqueue(key);
        return this._requestedShapes[key] = this.Create(part, width, part.Alignment, part.HeaderCell);
    }

    private void ClearRequested()
    {
        foreach (var shape in this._requestedShapes.Values)
        {
            shape.Dispose();
        }

        this._requestedShapes.Clear();
        this._requestedOrder.Clear();
    }

    private float EstimatedHeight(CanvasParagraph part, float width)
    {
        var em = this._size * this._metrics.Headings[part.Heading].Scale;
        var columns = Math.Max(1, (int)(width / (em * .52f)));
        var lines = 0;
        var unwrapped = this.UnwrappedCode(part);
        foreach (var line in part.Text.AsSpan().EnumerateLines())
        {
            lines += unwrapped ? 1 : Math.Max(1, (line.Length + columns - 1) / columns);
        }

        return Math.Max(1, lines) * em * 1.35f;
    }

    internal void Arrange(
        MarkdownCanvasDocument doc,
        double viewport,
        double top = 0,
        double height = double.PositiveInfinity,
        CanvasParagraph? caret = null,
        bool viewer = false,
        bool forceViewport = false,
        double? measureWidth = null,
        Func<bool>? isCurrent = null)
    {
        var used = new Dictionary<ShapeKey, Shape>();
        this._isArrangementCurrent = isCurrent;
        try
        {
            this.ArrangeCore(doc, viewport, top, height, caret, viewer, forceViewport, measureWidth, used);
        }
        catch
        {
            foreach (var (key, shape) in used)
            {
                if (!ReferenceEquals(shape, this._shapes.GetValueOrDefault(key)))
                {
                    shape.Dispose();
                }
            }

            throw;
        }
        finally
        {
            this._isArrangementCurrent = null;
        }
    }

    private void ArrangeCore(
        MarkdownCanvasDocument doc,
        double viewport,
        double top,
        double height,
        CanvasParagraph? caret,
        bool viewer,
        bool forceViewport,
        double? measureWidth,
        Dictionary<ShapeKey, Shape> used)
    {
        this.ClearRequested();
        if (doc.HasBlockPreviews && this._document is { HasBlockPreviews: true } previous && previous != doc)
        {
            doc.EstimatePreviewHeights(previous);
        }

        var measureColumn = this.ColumnWidth(measureWidth ?? viewport);
        var measureIntrinsic = viewer && (this._document != doc || this._measuredColumn != measureColumn);
        if (this._document?.Snapshot != doc.Snapshot && doc.Snapshot.Registry is { LinkTokenPatterns.Count: > 0 })
        {
            // A selector can change a badge while preserving both source and label.
            this._tokenRevision++;
            this._tokens?.ClearMetrics();
            this._heights.Clear();
        }

        if (this.HasLinkIconRules && this._document != doc)
        {
            this._heights.Clear();
            this._evaluatedLinkIcons?.Clear();
            this._hasLinkParts = doc.Parts.Any(part => part.HasLinks
                                                       || part.Previews?.Any(preview => preview.FallbackCaption?.HasLinks == true) == true);
        }

        if (this._codeOffsets.Count > 0 && this._document is { } prior && prior != doc)
        {
            this.RemapCodeOffsets(prior, doc);
        }

        if (this._document != doc)
        {
            this._imageParagraphs = null;
        }

        this._document = doc;
        this._readingMargin = this.ReadingMargin(viewport);
        var finiteViewport = height > 0 && double.IsFinite(height);
        var windowed = (doc.UseViewport || forceViewport) && finiteViewport;
        this.HasWindowedLinkIcons = this._hasLinkParts && finiteViewport;
        var growIntrinsic = viewer
                            && this.HasWindowedLinkIcons
                            && this.DesiredWidth < Math.Ceiling(this.Insets.Left + measureColumn + this.Insets.Right);
        var hasWindow = windowed || this.HasWindowedLinkIcons;
        this._windowTop = hasWindow ? Math.Max(0, top - height) : 0;
        this._windowBottom = hasWindow ? top + 2 * height : double.PositiveInfinity;
        var measureTop = windowed ? this._windowTop - height : double.NegativeInfinity;
        var measureBottom = windowed ? this._windowBottom + height : double.PositiveInfinity;
        if (this._heights.Count > Math.Max(4096, 2 * doc.Parts.Count))
        {
            this._heights.Clear();
        }

        if (this._cellHeights.Count > Math.Max(4096, 2 * doc.Parts.Count))
        {
            this._cellHeights.Clear();
        }

        var previousWidths = this._cellWidths;
        this._cellWidths = [];
        this._boxes.Clear();
        this._index.Clear();
        this._bands.Clear();
        this.HasPictures = false;
        this._blockBounds.Clear();
        this._tableBounds.Clear();
        this._cellBounds.Clear();
        this._containerBounds.Clear();
        this._quoteRails.Clear();
        this.AlertTitles.Clear();
        this.CodeHeaders.Clear();
        this.CodeScrollBars.Clear();
        this.BlockPreviews.Clear();
        this.ContainerCaptions.Clear();
        var quotes = new Stack<(CanvasBlock Block, float X, float Top, float Padding, Color Color)>();
        var available = this.ColumnWidth(viewport);
        var fillsColumn = doc.UseViewport;
        double widest = 0;
        var quotedInset = this._metrics.QuoteRailWidth + this._metrics.QuoteInset;
        var y = (float)this.Insets.Top;
        for (var i = 0; i < doc.Parts.Count;)
        {
            var part = doc.Parts[i];
            this.ActivePart = part;
            this.Recovery?.Probe?.Invoke("LayoutBlock", part.From);
            var quote = part.Kind is CanvasParagraphKind.Quote or CanvasParagraphKind.Alert;
            if (i > 0)
            {
                y += this.GapBefore(doc.Parts[i - 1], part);
            }

            var bandStart = y;
            OpenQuotes(part.Block, i);
            var quoteDepth = Math.Max(quotes.Count, quote ? 1 : 0);
            var levels = Math.Max(0, part.Depth - quoteDepth - (part.Kind == CanvasParagraphKind.List ? 1 : 0));
            var leadingIndent = this.ListIndent(part, levels) + (quoteDepth - (quote ? 1 : 0)) * quotedInset;
            var trailingIndent = quoteDepth * this._metrics.QuoteInset;
            var indent = Math.Min(available / 3, leadingIndent);
            var left = this.ContentLeft + indent;
            var width = Math.Max(1, available - indent - Math.Min(available / 3, trailingIndent));
            CanvasBlockPreview? codePreview = null;
            Rect? unmeasuredFence = null;
            if (part.Previews is { } previews)
            {
                var first = i;
                foreach (var preview in previews)
                {
                    if (!viewer && preview.Block.IsFencedCode)
                    {
                        if (!this.ShowCodePreviews)
                        {
                            continue;
                        }

                        if (preview.IsCodePreview)
                        {
                            codePreview = preview;
                            continue;
                        }
                    }

                    var previewHeight = preview.Height;
                    if (preview.FallbackCaption is { } caption)
                    {
                        var captionKey = (caption.Text, width, caption.Kind, caption.Heading, this.LinkPart(caption), caption.ImageReferences);
                        if (!this._heights.TryGetValue(captionKey, out previewHeight))
                        {
                            previewHeight = this.EstimatedHeight(caption, width);
                        }

                        if (y + previewHeight >= measureTop && y <= measureBottom)
                        {
                            var shape = Get(caption, width, null, y);
                            this._heights[captionKey] = previewHeight = shape.Height;
                            this.ContainerCaptions.Add(
                                (preview, new(this, caption, shape, width, new(left, y), new(left, y, width, previewHeight))));
                        }
                    }

                    var replace = viewer && preview.ReplacesContent && !preview.Fallback;
                    if (replace && preview.IsCodePreview)
                    {
                        var header = this.CodeHeaderHeight(part);
                        if (header > 0)
                        {
                            if (y + header >= measureTop && y <= measureBottom)
                            {
                                this.CodeHeaders.Add((part, new(left, y, width, header)));
                            }

                            y += header;
                        }
                    }

                    var bounds = new Rect(left, y, width, previewHeight);
                    if (bounds.Bottom >= measureTop && bounds.Top <= measureBottom)
                    {
                        this.BlockPreviews.Add((preview, bounds));
                    }
                    else if (!viewer && preview.Block.IsFencedCode && bounds.Bottom < measureTop)
                    {
                        // The factory can return a live preview even if only the end of the fence is visible.
                        codePreview = preview;
                        unmeasuredFence = bounds;
                    }

                    if (previewHeight > 0)
                    {
                        IncludeBounds(preview.Owner, bounds);
                    }

                    if (replace)
                    {
                        // Keep a source anchor for search and navigation without shaping the hidden text.
                        for (; i <= preview.Owner.Last; i++)
                        {
                            AddBox(doc.Parts[i], null, width, new(left, y), bounds, replacement: true);
                        }

                        y += preview.Height;
                        CloseQuotes(i);
                        this._bands.Add((bandStart, y, first, i));
                        break;
                    }

                    if (previewHeight > 0)
                    {
                        y += previewHeight + this._metrics.ListGap;
                    }
                }

                if (i != first)
                {
                    continue;
                }
            }

            if (part.TableRoot is { } table)
            {
                fillsColumn = true;
                var start = i;
                var grid = this.MeasureTable(table, width, MeasureCellHeight, previousWidths);
                this.PlaceTable(grid, left, y, AddCell);
                y += grid.Height;
                i += table.PartCount;
                CloseQuotes(i);
                this._bands.Add((bandStart - GripSize / 2f, y, start, i));
                continue;
            }

            var inset = part.Kind is CanvasParagraphKind.Code or CanvasParagraphKind.Source ? this._metrics.CodePadding : default;
            var leading = quote ? quotedInset : this.ListMarker(part).Text;
            var shapeWidth = Math.Max(1, width - leading - (float)(inset.Left + inset.Right));
            var gutter = this.CodeGutterWidth(part, shapeWidth);
            shapeWidth -= gutter;
            var captionHeight = this.CodeHeaderHeight(part);
            var textTop = y + (float)inset.Top + captionHeight;
            Shape? paragraph = null;
            var key = (part.HasPictures || part.HasTokens ? doc.Source[part.From..part.To] : part.Text, shapeWidth, part.Kind, part.Heading,
                this.LinkPart(part), part.ImageReferences);
            float bodyHeight = 0;
            if (windowed && part != caret && (y > measureBottom || y < measureTop))
            {
                if (!this._heights.TryGetValue(key, out bodyHeight))
                {
                    bodyHeight = this.EstimatedHeight(part, shapeWidth);
                }
            }

            double codeMaximum = 0;
            if (!windowed || part == caret || y <= measureBottom && y + bodyHeight >= measureTop)
            {
                paragraph = Get(part, shapeWidth, part.Alignment, textTop);
                bodyHeight = paragraph.Height;
                if (this.UnwrappedCode(part))
                {
                    // Allow room for the caret after the last character, including trailing spaces.
                    codeMaximum = Math.Max(
                        0, Math.Ceiling(paragraph.Layout.LayoutBoundsIncludingTrailingWhitespace.Width) + 2 - shapeWidth);
                    if (codeMaximum > 0)
                    {
                        bodyHeight += CodeScrollHeight;
                    }
                    else
                    {
                        this._codeOffsets.Remove(part.From);
                    }
                }

                if (windowed)
                {
                    this._heights[key] = bodyHeight;
                }
            }

            if (!fillsColumn && (measureIntrinsic || growIntrinsic && paragraph is { LinkCharacters.IsEmpty: false }))
            {
                if (paragraph is null
                    || part.Kind == CanvasParagraphKind.Rule
                    || captionHeight > 0
                    || paragraph.Pictures.Any(picture => picture.Image.WidthPercentage.HasValue))
                {
                    fillsColumn = true;
                }
                else
                {
                    var reserved = Math.Min(measureColumn / 3, leadingIndent)
                                   + Math.Min(measureColumn / 3, trailingIndent)
                                   + leading
                                   + (float)(inset.Left + inset.Right);
                    var fitGutter = this.CodeGutterWidth(part, measureColumn - reserved);
                    reserved += fitGutter;
                    var fitWidth = Math.Max(1, measureColumn - reserved);
                    var contentWidth = paragraph.Layout.LayoutBounds.Width;
                    if (fitWidth != shapeWidth)
                    {
                        if (paragraph.LinkCharacters.IsEmpty)
                        {
                            var keyAtFitWidth = this.Key(part, fitWidth, part.Alignment);
                            contentWidth = GetKey(part, keyAtFitWidth, LinkWindow.Entire).Layout.LayoutBounds.Width;
                        }
                        else
                        {
                            using var measured = this.Create(
                                part, fitWidth, part.Alignment, part.HeaderCell, measureLinks: paragraph.LinkCharacters);
                            contentWidth = measured.Layout.LayoutBounds.Width;
                        }
                    }

                    if (fitGutter > 0)
                    {
                        contentWidth = Math.Max(contentWidth, this.MinimumNumberedCodeWidth);
                    }

                    widest = Math.Max(widest, reserved + contentWidth);
                }
            }

            var h = bodyHeight + (float)(inset.Top + inset.Bottom) + captionHeight;
            h = Math.Max(h, this._size * 1.35f);
            if (part.Heading is 1 or 2 && this._metrics.RuleThickness > 0)
            {
                h += this._size * this._metrics.Headings[part.Heading].Scale * this._metrics.RulePaddingScale + this._metrics.RuleThickness;
            }

            AddBox(
                part, paragraph, shapeWidth, new(left + leading + (float)inset.Left, textTop), new(left, y, width, h),
                codeMaximum: codeMaximum, gutter: gutter);
            y += h;
            if (codePreview is not null)
            {
                var gap = codePreview.Height > 0 ? this._metrics.ListGap : 0;
                var bounds = new Rect(left, y + gap, width, codePreview.Height);
                if (bounds.Bottom >= measureTop && bounds.Top <= measureBottom)
                {
                    this.BlockPreviews.Add((codePreview, unmeasuredFence ?? bounds));
                }

                if (codePreview.IsCodePreview && codePreview.Height > 0)
                {
                    IncludeBounds(codePreview.Owner, bounds);
                    y += gap + codePreview.Height;
                }
            }

            i++;
            CloseQuotes(i);
            this._bands.Add((bandStart, y, i - 1, i));
        }

        this.Height = y + this.Insets.Bottom;
        if (measureIntrinsic || growIntrinsic && widest > 0)
        {
            this._measuredColumn = measureColumn;
            var measuredWidth = Math.Ceiling(this.Insets.Left + (fillsColumn ? measureColumn : widest) + this.Insets.Right);
            this.DesiredWidth = measureIntrinsic ? measuredWidth : Math.Max(this.DesiredWidth, measuredWidth);
        }

        foreach (var (key, shape) in this._shapes)
        {
            if (!ReferenceEquals(shape, used.GetValueOrDefault(key)))
            {
                shape.Dispose();
            }
        }

        this._shapes = used;
        this.ArrangementVersion++;
        this.PruneLinkIconLayouts();

        void OpenQuotes(CanvasBlock? block, int index)
        {
            if (block is null || block.First != index)
            {
                return;
            }

            OpenQuotes(block.Parent, index);
            if (block.Syntax is not QuoteBlock)
            {
                return;
            }

            var levels = 0;
            for (var parent = block.Parent; parent is not null; parent = parent.Parent)
            {
                if (parent.IsItem)
                {
                    levels++;
                }
            }

            var x = this.ContentLeft + Math.Min(available / 3, levels * this._metrics.ListIndent + quotes.Count * quotedInset);
            var alert = block.Syntax as AlertBlock;
            var kind = alert?.Parent is MarkdownDocument ? MarkdownBlockFormat.AlertKind(alert.Kind.ToString())?.ToString() : null;
            var vertical = kind is null ? 0 : this._metrics.AlertPadding;
            quotes.Push((block, x, y, vertical, kind is null ? this._ink.QuoteBorder : this._ink.Alerts[kind]));
            if (alert is null)
            {
                return;
            }

            fillsColumn = true;
            var titleHeight = Math.Max(this._size, kind is null ? 0 : this._metrics.IconSize);
            var titleLeft = x + quotedInset;
            var title = kind is null ? "[!" + alert.Kind + "]" : WinUIResourceStrings.Get(kind);
            if (y + vertical + titleHeight >= measureTop && y <= measureBottom)
            {
                this.AlertTitles.Add(
                    new(
                        title, kind,
                        new(
                            titleLeft, y + vertical, Math.Max(1, this.ContentLeft + available - this._metrics.QuoteInset - titleLeft),
                            titleHeight), block));
            }

            y += vertical + titleHeight + this._metrics.AlertTitleGap;
        }

        void CloseQuotes(int nextIndex)
        {
            while (quotes.TryPeek(out var quote) && quote.Block.Last < nextIndex)
            {
                quotes.Pop();
                y += quote.Padding;
                var rail = new Rect(quote.X, quote.Top, this._metrics.QuoteRailWidth, y - quote.Top);
                this._quoteRails.Add((quote.Block, rail, quote.Color));
                for (var group = quote.Block; group is not null; group = group.Parent)
                {
                    var bounds = this._blockBounds[group];
                    bounds.Union(rail);
                    this._blockBounds[group] = bounds;
                }
            }
        }

        Shape Get(CanvasParagraph p, float w, TableColumnAlign? align, double textTop)
        {
            var window = this.HasWindowedLinkIcons
                ? new LinkWindow(this._windowTop - height - textTop, this._windowBottom + height - textTop)
                : LinkWindow.Entire;
            return GetKey(p, this.Key(p, w, align, decorateLinks: true), window);
        }

        Shape GetKey(CanvasParagraph p, ShapeKey key, LinkWindow window)
        {
            if (used.TryGetValue(key, out var existing))
            {
                return existing;
            }

            var shape = this._shapes.GetValueOrDefault(key);
            if (shape is null || key.LinkPart is not null && !shape.LinkCoverage.Covers(window, shape.Height, shape.LinkGlyphs.Length > 0))
            {
                shape = this.Create(p, key.Width, key.Align, key.Header, key.LinkPart is not null ? window : null, shape?.Layout);
            }

            used.Add(key, shape);
            return shape;
        }

        float MeasureCellHeight(CanvasParagraph p, float w)
        {
            // Table geometry uses plain cell layouts, including for rows outside the viewport.
            var key = this.Key(p, w, p.Alignment);
            if (!windowed)
            {
                return GetKey(p, key, LinkWindow.Entire).Height;
            }

            if (!p.HasPictures && this._cellHeights.TryGetValue(key, out var cached))
            {
                return cached;
            }

            if (this._shapes.TryGetValue(key, out var existing))
            {
                return existing.Height;
            }

            using var measured = this.Create(p, w, p.Alignment, p.HeaderCell);
            if (!p.HasPictures)
            {
                this._cellHeights[key] = measured.Height;
            }

            return measured.Height;
        }

        void AddCell(CanvasParagraph p, float w, Vector2 origin, Rect bounds)
        {
            var visible = !windowed || p == caret || bounds.Bottom >= measureTop && bounds.Top <= measureBottom;
            AddBox(p, visible ? Get(p, w, p.Alignment, origin.Y) : null, w, origin, bounds);
        }

        void AddBox(
            CanvasParagraph p,
            Shape? shape,
            float shapeWidth,
            Vector2 origin,
            Rect bounds,
            bool replacement = false,
            double codeMaximum = 0,
            float gutter = 0)
        {
            var box = new Box(this, p, shape, shapeWidth, new(origin.X + gutter, origin.Y), bounds)
            {
                IsReplacement = replacement, CodeMaximum = codeMaximum, CodeGutterWidth = gutter,
            };
            if (codeMaximum > 0 && bounds.Bottom >= measureTop && bounds.Top <= measureBottom)
            {
                this.CodeScrollBars.Add(box);
            }

            this._boxes.Add(box);
            this.HasPictures |= !replacement && p.HasPictures;
            this._index.Add(p, box);
            var headerHeight = replacement ? 0 : this.CodeHeaderHeight(p);
            if (headerHeight > 0 && bounds.Bottom >= measureTop && bounds.Top <= measureBottom)
            {
                var inset = p.Cell is null ? this._metrics.CodePadding : this._metrics.CellPadding;
                this.CodeHeaders.Add(
                    (p,
                        new(
                            origin.X, origin.Y - headerHeight - inset.Top / 2, Math.Max(0, bounds.Right - inset.Right - origin.X),
                            headerHeight)));
            }

            IncludeBounds(p.Block, bounds);
        }

        void IncludeBounds(CanvasBlock? owner, Rect bounds)
        {
            for (var block = owner; block is not null; block = block.Parent)
            {
                if (this._blockBounds.TryGetValue(block, out var prior))
                {
                    prior.Union(bounds);
                    this._blockBounds[block] = prior;
                }
                else
                {
                    this._blockBounds.Add(block, bounds);
                }
            }
        }
    }

    private float CodeHeaderHeight(CanvasParagraph part)
    {
        return part.Kind == CanvasParagraphKind.Code
            ? MarkdownCodeBlockHeader.RowHeight(
                this._codeHeaderOptions, part.FenceInfo, this._size, this._canSetCodeLanguage?.Invoke(part) == true)
            : 0;
    }

    private float GapBefore(CanvasParagraph previous, CanvasParagraph next)
    {
        if (next.Heading > 0)
        {
            return this._metrics.Headings[next.Heading].GapBefore;
        }

        if (next.Kind == CanvasParagraphKind.Rule)
        {
            return this._metrics.HeadingGap;
        }

        if (previous.Kind == CanvasParagraphKind.List && next.Kind == CanvasParagraphKind.List
            && ListContext(previous).Root == ListContext(next).Root
            || previous.Kind == CanvasParagraphKind.DefinitionTerm && next.Kind == CanvasParagraphKind.DefinitionDescription)
        {
            return this._metrics.ListGap;
        }

        return previous is { Heading: > 0, Cell: null } ? this._metrics.Headings[previous.Heading].GapAfter : this._metrics.ParagraphGap;
    }

    private float ListIndent(CanvasParagraph part, int levels)
    {
        var indent = levels * this._metrics.ListIndent;
        if (levels == 0 || part.Kind != CanvasParagraphKind.List)
        {
            return indent;
        }

        // Keep both the marker and its text indented when a child uses a narrower marker.
        (float Left, float Text)? child = null;
        for (var block = part.HtmlItem ?? part.Block; block is not null && levels > 0; block = block.Parent)
        {
            if (!block.IsItem)
            {
                continue;
            }

            var marker = this.ListMarker(block.Document.Parts[block.First]);
            if (child is { } nested)
            {
                indent += Math.Max(0, Math.Max(marker.Left - nested.Left, marker.Text - nested.Text));
                levels--;
            }

            child = marker;
        }

        return indent;
    }

    private (float Left, float Text) ListMarker(CanvasParagraph part)
    {
        if (part.IsSummary)
        {
            return (0, DisclosureIndent);
        }

        if (part.Kind is not (CanvasParagraphKind.List or CanvasParagraphKind.Footnote))
        {
            return default;
        }

        if (part.Marker.Length == 0 && (part.HtmlItem ?? part.Block?.Parent) is { IsItem: true } item)
        {
            // Continuation paragraphs use the first line's marker width.
            part = item.Document.Parts[item.First];
        }

        if (this.Bullet(part) is { } bullet)
        {
            return (this._metrics.BulletIndent, this._metrics.BulletIndent + bullet.Gutter);
        }

        var width = part.Marker.Length * this._size * .57f;
        return (0, part.Cell is null
            ? Math.Max(part.TaskOffset >= 0 ? this._metrics.TaskSize + 6 : 18, width + 5)
            : Math.Max(this._metrics.ListIndent + 2, width + 4));
    }

    private (string Symbol, float Gutter, Color Foreground)? Bullet(CanvasParagraph part)
    {
        if (part.Kind != CanvasParagraphKind.List || part.TaskOffset >= 0)
        {
            return null;
        }

        var marker = part.Marker;
        if (marker is not ("\u2022" or "\u25E6" or "\u25AA"))
        {
            return null;
        }

        // The marker and gap take the second half of GitHub's 2em indent.
        var gutter = this._metrics.IsCompact ? Math.Max(18, this._size * .57f + 5) : this._size;
        if (this._metrics.BulletStyle is null && this._metrics.BulletSpacing is null)
        {
            return (marker, gutter, this._ink.Text);
        }

        var level = ListContext(part).Level;
        this._bullets ??= [];
        if (this._bullets.TryGetValue((level, marker), out var bullet))
        {
            return bullet;
        }

        var style = this._metrics.BulletStyle?.Invoke(level);
        var symbol = style?.Symbol ?? marker;
        if (symbol != marker || this._metrics.BulletSpacing is not null)
        {
            using var format = new CanvasTextFormat
            {
                FontSize = this._size, FontFamily = this._font, WordWrapping = CanvasWordWrapping.NoWrap
            };
            using var glyph = new CanvasTextLayout(this._device, symbol, format, 0, 0);
            var width = (float)glyph.LayoutBounds.Width;
            gutter = this._metrics.BulletSpacing is { } spacing ? width + spacing : Math.Max(gutter, width + this._size / 4);
        }

        return this._bullets[(level, marker)] = (symbol, gutter, style?.Foreground ?? this._ink.Text);
    }

    private static (CanvasBlock? Root, int Level) ListContext(CanvasParagraph part)
    {
        CanvasBlock? list = null;
        var level = 0;
        for (var block = part.HtmlItem ?? part.Block; block is not null; block = block.Parent)
        {
            if (block.IsList)
            {
                list = block;
                level++;
            }
        }

        return (list, Math.Max(1, level));
    }

    internal CanvasBlockPreview? PreviewAt(Point point, bool includeGutter = false)
    {
        foreach (var (preview, bounds) in this.BlockPreviews)
        {
            if (bounds.Height > 0
                && point.Y >= bounds.Top
                && point.Y < bounds.Bottom
                && point.X <= bounds.Right
                && (includeGutter || point.X >= bounds.Left))
            {
                return preview;
            }
        }

        return null;
    }

    internal CanvasBlock? QuoteAt(CanvasBlock? block, Point point, bool railOnly = false)
    {
        CanvasBlock? nearest = null;
        CanvasBlock? adjacent = null;
        for (; block is not null; block = block.Parent)
        {
            if (block.Syntax is not QuoteBlock)
            {
                continue;
            }

            adjacent ??= block;
            var bounds = this.BlockBounds(block);
            if (point.Y < bounds.Top || point.Y > bounds.Bottom)
            {
                continue;
            }

            if (point.X >= bounds.Left && point.X < bounds.Left + this._metrics.QuoteRailWidth)
            {
                return block;
            }

            nearest ??= block;
        }

        return railOnly ? null : nearest ?? adjacent;
    }

    // The alert whose title row, including the padding above it, is under the point.
    internal CanvasBlock? AlertTitleAt(Point point)
    {
        foreach (var title in this.AlertTitles)
        {
            if (point.Y >= this.BlockBounds(title.Block).Top && point.Y < title.Bounds.Bottom)
            {
                return title.Block;
            }
        }

        return null;
    }

    internal CanvasBlock? BlockGestureAt(Point point)
    {
        if (this._quoteRails.Count > 0
            && point.X >= this.ContentLeft
            && this.QuoteAt(this.HoverAt(point, includeBlockGaps: true)?.Block, point, railOnly: true) is { } quote)
        {
            return quote;
        }

        return this.PreviewAt(point)?.Owner;
    }

    internal Point BlockGripPosition(CanvasParagraph part, CanvasBlock block)
    {
        var rail = this.RailLeft;
        if (block.Syntax is QuoteBlock)
        {
            foreach (var title in this.AlertTitles)
            {
                if (title.Block == block)
                {
                    return new(rail, title.Bounds.Top + (title.Bounds.Height - GripSize) / 2);
                }
            }

            return new(rail, this.BlockBounds(block).Top);
        }

        if (block.Preview is { Height: > 0, IsCodePreview: false } preview && (!preview.Block.IsFencedCode || this.ShowCodePreviews))
        {
            return new(rail, this.BlockBounds(block).Top + Math.Clamp((preview.Height - GripSize) / 2, 0, GripSize));
        }

        if (part.TableRoot is { } table && block.IsTable)
        {
            if (block.HtmlTag is { Name: "table" } tag)
            {
                table = block.Document.TableAt(tag.From) ?? table;
            }

            var grid = this.TableBounds(table);
            return new(grid.Left - BlockGripWidth / 2d, grid.Top - GripSize / 2d);
        }

        var primary = part.Block!.Scopes[^1];
        var first = primary.Document.Parts[primary.First];
        return new(rail, this.BlockBounds(primary).Top + this._index[first].HeadingGripOffset);
    }

    internal Rect BlockHighlightBounds(CanvasBlock block)
    {
        var bounds = this.BlockBounds(block);
        if (block.Parent is { Syntax: QuoteBlock } quote)
        {
            var left = this.BlockBounds(quote).Left + this._metrics.QuoteRailWidth + this._metrics.QuoteInset;
            if (left > bounds.Left && left < bounds.Right)
            {
                bounds = new(left, bounds.Top, bounds.Right - left, bounds.Height);
            }
        }

        if (block.IsList || block.IsItem)
        {
            return new(bounds.Left - 3, bounds.Top - 1, bounds.Width + 6, bounds.Height + 2);
        }

        return bounds;
    }

    internal Rect BlockBounds(CanvasBlock block)
    {
        return this._blockBounds[block];
    }

    internal Rect TableBounds(CanvasTable table)
    {
        return this._tableBounds[table];
    }

    internal Rect Bounds(CanvasParagraph part)
    {
        return this._index[part].Bounds;
    }

    internal Box BoxFor(CanvasParagraph part)
    {
        return this._index[part];
    }

    internal Box? ScrolledCode(CanvasParagraph part)
    {
        return !this.WrapCodeLines && this._index.TryGetValue(part, out var box) && box.CodeMaximum > 0 ? box : null;
    }

    internal Rect ContainerBounds(MarkdownCanvasDocument doc, CanvasHtmlBlockRange container)
    {
        if (this._containerBounds.TryGetValue(container, out var bounds))
        {
            return bounds;
        }

        bounds = this.Bounds(doc.Parts[container.First]);
        for (var i = container.First + 1; i <= container.Last; i++)
        {
            bounds.Union(this.Bounds(doc.Parts[i]));
        }

        foreach (var (block, rail, _) in this._quoteRails)
        {
            if (block.First >= container.First && block.Last <= container.Last)
            {
                bounds.Union(rail);
            }
        }

        var outline = new Rect(bounds.X - 4, bounds.Y - 3, bounds.Width + 8, bounds.Height + 6);
        this._containerBounds.Add(container, outline);
        return outline;
    }

    internal IEnumerable<Box> VisibleBoxes(double top, double bottom)
    {
        if (this._bands.Count == 0)
        {
            yield break;
        }

        var first = this._bands[Math.Max(0, this.UpperBand(top) - 1)].First;
        var end = this._bands[Math.Max(0, this.UpperBand(bottom) - 1)].End;
        for (var i = first; i < end; i++)
        {
            var box = this._boxes[i];
            if (box.Bounds.Bottom >= top && box.Bounds.Top <= bottom)
            {
                yield return box;
            }
        }
    }

    private int UpperBand(double y)
    {
        var lo = 0;
        var hi = this._bands.Count;
        while (lo < hi)
        {
            var mid = (lo + hi) / 2;
            if (this._bands[mid].Top <= y)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid;
            }
        }

        return lo;
    }

    internal CanvasParagraph? HoverAt(Point point, bool includeBlockGaps = false)
    {
        var lo = this.UpperBand(point.Y);
        if (lo == 0)
        {
            return null;
        }

        var band = this._bands[lo - 1];
        if (point.Y > band.Bottom)
        {
            if (includeBlockGaps && lo < this._bands.Count)
            {
                var next = this._bands[lo];
                if (point.Y - band.Bottom > next.Top - point.Y)
                {
                    band = next;
                }
            }
            else if (point.Y > band.Bottom + 2)
            {
                return null;
            }
        }

        var first = this._boxes[band.First];
        if (first.IsReplacement || first.Part.TableRoot is not { } table)
        {
            return first.Part;
        }

        var bounds = this._tableBounds[table];
        if (table.Caption is { } title && (point.Y < bounds.Top || bounds.Height == 0))
        {
            return title;
        }

        var inside = new Point(
            Math.Clamp(point.X, bounds.Left + .1, bounds.Right - .1), Math.Clamp(point.Y, bounds.Top + .1, bounds.Bottom - .1));
        for (var i = band.First; i < band.End; i++)
        {
            if (this._boxes[i].Bounds.Contains(inside))
            {
                return this._boxes[i].Part;
            }
        }

        return null;
    }

    private Shape Create(
        CanvasParagraph p,
        float width,
        TableColumnAlign? align,
        bool header,
        LinkWindow? linkWindow = null,
        CanvasTextLayout? previousLayout = null,
        LinkCharacterRange? measureLinks = null)
    {
        var code = p.Kind is CanvasParagraphKind.Code or CanvasParagraphKind.Source;
        var unwrapped = this.UnwrappedCode(p);
        var heading = this._metrics.Headings[p.Heading];
        using var format = new CanvasTextFormat
        {
            FontFamily = code ? this._metrics.CodeFont : this._font,
            FontSize = this._size * (code ? this._metrics.CodeScale : heading.Scale),
            FontWeight = p.Kind == CanvasParagraphKind.DefinitionTerm ? FontWeights.Bold :
                header && p.Heading == 0 ? FontWeights.SemiBold : heading.FontWeight,
            WordWrapping = unwrapped ? CanvasWordWrapping.NoWrap : CanvasWordWrapping.Wrap,
            HorizontalAlignment = unwrapped
                ? CanvasHorizontalAlignment.Left
                : align switch
                {
                    TableColumnAlign.Center => CanvasHorizontalAlignment.Center,
                    TableColumnAlign.Right => CanvasHorizontalAlignment.Right,
                    _ => CanvasHorizontalAlignment.Left,
                },
        };
        if (code && p.Text.Contains('\t'))
        {
            format.IncrementalTabStop = this.CodeMetrics().Advance * format.FontSize * this._codeTabSize;
        }

        var layout = new CanvasTextLayout(this._device, p.Text, format, width, 1000000) { Options = CanvasDrawTextOptions.EnableColorFont };
        LimitShapingRuns(layout, p.Text);
        var pictures = new List<Picture>();
        List<MathSlot>? formulas = null;
        List<MarkdownImageSource>? tokenImages = null;
        var hasScripts = false;
        var hasInlineCode = false;
        foreach (var run in p.Runs)
        {
            var start = run.Start;
            var length = run.Text.Length;
            if (run.Token is not null)
            {
                var slot = this.Tokens.Measure(run, format.FontSize, width);
                layout.SetInlineObject(start, length, slot);
                if (slot.Image is { } art)
                {
                    (tokenImages ??= []).Add(art);
                }

                continue;
            }

            if ((run.Image ?? run.EmojiArtwork) is { } image)
            {
                var thumbnail = run.EmojiArtwork is not null ? format.FontSize :
                    p.Table is null ? this._metrics.InlineImageSize : this._metrics.CellImageSize;
                var (size, hostSize) = this._measureImage(image, width, thumbnail, p.ImagePlacement);
                if (run.EmojiArtwork is null || size.Width > 0)
                {
                    var picture = new Picture(start, image, size) { HostSize = hostSize };
                    layout.SetInlineObject(start, length, picture);
                    pictures.Add(picture);
                    continue;
                }
            }

            this.ApplyInlineStyle(layout, start, length, run.Style, code);
            hasInlineCode |= !code && run.Style.HasFlag(MarkdownStyle.Code);

            var script = run.Style & MarkdownInlineHtml.Scripts;
            if (script != 0)
            {
                hasScripts = true;
                layout.SetFontSize(start, length, layout.GetFontSize(start) * MarkdownInlineHtml.ScaleAt(run.ScriptDepth));
            }

            if (run.Style.HasFlag(MarkdownStyle.LinkLabel))
            {
                layout.SetColor(start, length, this._ink.Link);
                layout.SetUnderline(start, length, true);
            }

            if (run.Math is not null && !ReferenceEquals(run, this.EditingMath) && this.MeasureMath(run, format.FontSize, width) is { } formula)
            {
                (formulas ??= []).Add(formula);
            }
        }

        var inset = hasInlineCode ? this._metrics.InlineCode.Insets : default;

        // Quotes use the body line height. Inline code may need extra room above or below the baseline.
        var quoted = p.Kind is CanvasParagraphKind.Quote or CanvasParagraphKind.Alert;
        var scale = this._metrics.LineSpacingScale;
        var lineHeight = code ? this._metrics.CodeLineHeight :
            p.Heading > 0 ? heading.LineHeight :
            quoted || this._metrics.HasBodyLineHeight ? this._metrics.BodyLineHeight : 0;
        var padded = inset.Top + inset.Bottom > 0;
        if (pictures.Count == 0 && (padded || lineHeight > 0 || !code && scale != 1)
            && layout.GetLineMetrics() is { Length: > 0 } lines)
        {
            var ascent = lines.Max(line => line.Baseline);
            var descent = lines.Max(line => line.Height - line.Baseline);
            if (padded)
            {
                var metrics = this.CodeMetrics();
                var size = this._metrics.InlineCode.FontSize ?? format.FontSize;
                ascent = Math.Max(ascent, size * metrics.Baseline + (float)inset.Top);
                descent = Math.Max(descent, size * (metrics.Height - metrics.Baseline) + (float)inset.Bottom);
            }

            var natural = ascent + descent;
            var height = Math.Max(natural, format.FontSize * lineHeight) * (code ? 1 : scale);
            if (padded)
            {
                height = Math.Max(natural, height);
            }

            var baseline = ascent + (height - natural) / 2;
            if (formulas is null || formulas.All(f => f.Baseline <= baseline && f.Size.Height - f.Baseline <= height - baseline))
            {
                layout.LineSpacingMode = CanvasLineSpacingMode.Uniform;
                layout.LineSpacing = height;
                layout.LineSpacingBaseline = baseline;
            }
            else if (height >= natural && ascent > 0)
            {
                // Expand only lines that need the extra space for tall equations.
                layout.LineSpacingMode = CanvasLineSpacingMode.Proportional;
                layout.LineSpacing = height / natural;
                layout.LineSpacingBaseline = baseline / ascent;
            }
        }

        if (formulas is not null)
        {
            foreach (var formula in formulas)
            {
                layout.SetInlineObject(formula.Run.Start, formula.Run.Text.Length, formula);
            }
        }

        var spans = p.Kind == CanvasParagraphKind.Code
            ? this._configuration?.HighlightCode(p.FenceInfo, p.Text, this.Recovery, p.From)
            : null;
        if (spans is not null)
        {
            foreach (var span in spans)
            {
                layout.SetColor(span.Start, span.Length, this.CodeColor(span.Style));
                if (span.Style.Bold)
                {
                    layout.SetFontWeight(span.Start, span.Length, FontWeights.Bold);
                }

                if (span.Style.Italic)
                {
                    layout.SetFontStyle(span.Start, span.Length, FontStyle.Italic);
                }

                if (span.Style.Underline)
                {
                    layout.SetUnderline(span.Start, span.Length, true);
                }
            }
        }

        try
        {
            // A table cell only accepts an icon if it preserves the measured line breaks.
            var padCode = inset.Left + inset.Right > 0;
            if (padCode && p.TableRoot is not null)
            {
                this.ReserveInlineCodeSpace(p, layout);
            }

            var linkCharacters = measureLinks
                                 ?? (linkWindow is { } window ? LinkCharactersIn(previousLayout ?? layout, window, p.Length) : default);
            var iconSpacing = this.AddLinkIconSpacing(p, layout, linkCharacters);
            if (padCode && p.TableRoot is null)
            {
                this.ReserveInlineCodeSpace(p, layout);
            }

            var glyphs = measureLinks is null ? this.PlaceLinkGlyphs(layout, iconSpacing) : [];
            if (pictures.Count > 0)
            {
                PositionPictures(layout, pictures);
            }

            return new(
                layout, pictures, hasScripts ? CreateScriptLayers(p, layout, format.FontSize) : null,
                hasInlineCode ? this.MeasureInlineCode(p, layout, format.FontSize) : null)
            {
                CodeSpans = spans ?? [],
                LinkGlyphs = glyphs,
                TokenImages = tokenImages,
                Formulas = formulas,
                LinkTextClip = CreateLinkTextClip(layout, glyphs),
                EmojiLines = EmojiLineCache.Create(p, layout, this),
                LinkCharacters = linkCharacters,
                LinkCoverage = linkWindow is null ? LinkWindow.Entire : LinkCoverage(layout, linkCharacters, p.Length),
            };
        }
        catch
        {
            layout.Dispose();
            formulas?.ForEach(slot => slot.Dispose());
            throw;
        }
    }

    private void ApplyInlineStyle(CanvasTextLayout layout, int start, int length, MarkdownStyle style, bool codeBlock = false)
    {
        if (style.HasFlag(MarkdownStyle.Bold))
        {
            layout.SetFontWeight(start, length, this._metrics.BoldFontWeight);
        }

        if (style.HasFlag(MarkdownStyle.Italic))
        {
            layout.SetFontStyle(start, length, FontStyle.Italic);
        }

        if (style.HasFlag(MarkdownStyle.Strike))
        {
            layout.SetStrikethrough(start, length, true);
        }

        if (style.HasFlag(MarkdownStyle.Underline))
        {
            layout.SetUnderline(start, length, true);
        }

        if (style.HasFlag(MarkdownStyle.Code))
        {
            layout.SetFontFamily(start, length, this._metrics.CodeFont);
            if (codeBlock)
            {
                return;
            }

            var inline = this._metrics.InlineCode;
            if (inline.FontSize is { } size)
            {
                layout.SetFontSize(start, length, size);
            }

            if (inline.FontWeight is { } weight)
            {
                layout.SetFontWeight(start, length, weight);
            }

            if (inline.Foreground is { } color && !style.HasFlag(MarkdownStyle.LinkLabel))
            {
                layout.SetColor(start, length, color);
            }
        }
    }

    private static void LimitShapingRuns(CanvasTextLayout layout, string text)
    {
        // DirectWrite can fail when selection changes the color past 32,000 characters in one run.
        const int limit = 32_000;
        var start = 0;
        for (var at = 0; at < text.Length && text.Length - start > limit;)
        {
            var length = StringInfo.GetNextTextElementLength(text.AsSpan(at));
            if (at > start && at - start + length > limit)
            {
                // Distinct empty typography objects separate runs without changing font features.
                layout.SetTypography(start, at - start, new CanvasTypography());
                start = at;
            }

            at += length;
        }
    }

    private Color CodeColor(MarkdownCodeStyle style)
    {
        if (!this._codeColors.TryGetValue(style, out var color))
        {
            this._codeColors[style] = color = this._codeColor?.Invoke(style) ?? this._ink.Text;
        }

        return color;
    }

    private (float Baseline, float Height, float Advance) CodeMetrics()
    {
        if (this._codeLine is null)
        {
            using var format = new CanvasTextFormat { FontFamily = this._metrics.CodeFont, FontSize = this._size };
            using var sample = new CanvasTextLayout(this._device, "M", format, 1000, 1000);
            var natural = sample.GetLineMetrics()[0];
            this._codeLine = (natural.Baseline / this._size, natural.Height / this._size, (float)sample.LayoutBounds.Width / this._size);
        }

        return this._codeLine.Value;
    }

    private InlineCodeDecoration MeasureInlineCode(CanvasParagraph part, CanvasTextLayout layout, float em)
    {
        var (baseline, height, _) = this.CodeMetrics();
        var inset = this._metrics.InlineCode.Insets;
        var lines = layout.GetLineMetrics();
        var line = 0;
        var lineEnd = lines[0].CharacterCount;
        var spans = new List<Rect>();
        foreach (var run in part.Runs.Where(r => r.Image is null && r.Style.HasFlag(MarkdownStyle.Code)))
        {
            var script = run.Style & MarkdownInlineHtml.Scripts;
            var shift = script == 0 ? 0 : em * MarkdownInlineHtml.BaselineShift(script, run.ScriptDepth);
            var size = layout.GetFontSize(run.Start);
            foreach (var region in layout.GetCharacterRegions(run.Start, run.Text.Length))
            {
                while (region.CharacterIndex >= lineEnd && line + 1 < lines.Length)
                {
                    lineEnd += lines[++line].CharacterCount;
                }

                var bounds = region.LayoutBounds;
                bounds.Y += lines[line].Baseline - size * baseline + shift - inset.Top;
                bounds.Height = size * height + inset.Top + inset.Bottom;
                if (spans.Count > 0
                    && spans[^1] is var previous
                    && previous.Y == bounds.Y
                    && previous.Height == bounds.Height
                    && Math.Abs(previous.Right - bounds.Left) < .01)
                {
                    spans[^1] = new Rect(previous.X, previous.Y, bounds.Right - previous.X, previous.Height);
                }
                else
                {
                    spans.Add(bounds);
                }
            }
        }

        return new(spans);
    }

    private static List<ScriptLayer> CreateScriptLayers(CanvasParagraph part, CanvasTextLayout layout, float em)
    {
        // Color glyphs keep their own ink, so clip each baseline to the runs it owns.
        var layers = new List<ScriptLayer>();
        foreach (var group in part.Runs.GroupBy(run =>
                 {
                     var script = run.Style & MarkdownInlineHtml.Scripts;
                     return script == 0 || run.Image is not null ? 0 : em * MarkdownInlineHtml.BaselineShift(script, run.ScriptDepth);
                 }))
        {
            using var path = new CanvasPathBuilder(layout.Device);
            path.SetFilledRegionDetermination(CanvasFilledRegionDetermination.Winding);
            foreach (var run in group)
            {
                foreach (var region in layout.GetCharacterRegions(run.Start, run.Text.Length))
                {
                    using var rectangle = CanvasGeometry.CreateRectangle(layout.Device, region.LayoutBounds);
                    path.AddGeometry(rectangle);
                }
            }

            layers.Add(new(group.Key, CanvasGeometry.CreatePath(path)));
        }

        return layers;
    }

    internal Rect? ImageBounds(CanvasParagraph part, int start)
    {
        if (!this._index.TryGetValue(part, out var box)
            || box.IsReplacement
            || box.Pictures.Find(pic => pic.Start == start) is not { } picture)
        {
            return null;
        }

        return ImageBounds(box, picture);
    }

    private static Rect ImageBounds(Box box, Picture picture)
    {
        var start = picture.Start;
        var region = box.Layout.GetCharacterRegions(start, 1)[0].LayoutBounds;
        // The text region includes the icon's reserved space.
        var left = box.LinkGlyphs.Any(glyph => glyph.Start == start && glyph.SlotBounds.Left <= region.Left + .1)
            ? region.Right - picture.Size.Width
            : region.Left;
        return new Rect(box.Origin.X + left, box.Origin.Y + picture.Top, picture.Size.Width, picture.Size.Height);
    }

    internal Rect Caret(MarkdownCanvasDocument doc, int at, bool previous = false)
    {
        var part = doc.PartAt(at);
        if (!this._index.TryGetValue(part, out var box))
        {
            return default;
        }

        if (box.IsReplacement)
        {
            return new(box.Bounds.Left, box.Bounds.Top, 1.5, Math.Min(box.Bounds.Height, this._size * 1.35));
        }

        var index = Math.Clamp(at - part.Start, 0, part.Text.Length);
        var trailing = (previous || index == part.Text.Length) && index > 0 && part.Text[index - 1] != '\n';
        var pos = box.Layout.GetCaretPosition(trailing ? index - 1 : index, trailing, out var region);
        if (box.Scripts is not null)
        {
            var atRun = trailing ? index - 1 : index;
            var run = part.Runs.FirstOrDefault(r => r.Start <= atRun && atRun < r.Start + r.Text.Length);
            var script = (run?.Style ?? MarkdownStyle.Plain) & MarkdownInlineHtml.Scripts;
            if (script != 0)
            {
                var scale = MarkdownInlineHtml.ScaleAt(run!.ScriptDepth);
                var em = box.Layout.GetFontSize(atRun) / scale;
                var height = region.LayoutBounds.Height * scale;
                var y = region.LayoutBounds.Y
                        + .8 * (region.LayoutBounds.Height - height)
                        + em * MarkdownInlineHtml.BaselineShift(script, run.ScriptDepth);
                return new(box.Origin.X + pos.X, box.Origin.Y + y, 1.5, height);
            }
        }

        return new(box.Origin.X + pos.X, box.Origin.Y + region.LayoutBounds.Y, 1.5, Math.Max(this._size, region.LayoutBounds.Height));
    }

    internal Rect VisibleCaret(MarkdownCanvasDocument doc, int at, bool previous = false)
    {
        var rect = this.Caret(doc, at, previous);
        if (!this.WrapCodeLines && this.ScrolledCode(doc.PartAt(at)) is { } box)
        {
            rect.Intersect(box.CodeViewport);
        }

        return rect.IsEmpty ? default : rect;
    }

    internal (int Position, bool Picture)? CharacterAt(Box box, Point point)
    {
        var local = new Point(point.X - box.Origin.X, point.Y - box.Origin.Y);
        if (box.IsReplacement
            || !box.Bounds.Contains(point)
            || box.CodeGutterWidth > 0 && box.CodeGutter.Contains(point)
            || box.CodeMaximum > 0 && !box.CodeViewport.Contains(point)
            || !box.Layout.HitTest((float)local.X, (float)local.Y, out var region))
        {
            return null;
        }

        var at = box.Part.Start + region.CharacterIndex;
        foreach (var picture in box.Pictures)
        {
            if (picture.Start != region.CharacterIndex)
            {
                continue;
            }

            if (this.ImageBounds(box.Part, picture.Start) is { } bounds && bounds.Contains(point))
            {
                return (at, true);
            }

            return box.LinkGlyphs.Any(glyph => glyph.Start == picture.Start && glyph.SlotBounds.Contains(local)) ? (at, false) : null;
        }

        return (at, false);
    }

    internal (int Position, bool Trailing, CanvasParagraph Part) Hit(Point point)
    {
        if (this.HoverAt(point) is { } part
            && (part.TableRoot is null || this.Bounds(part).Contains(point) || point.Y < this.Bounds(part).Top))
        {
            return Hit(this._index[part], point);
        }

        Box? nearest = null;
        var distance = double.PositiveInfinity;
        foreach (var box in this._boxes)
        {
            var r = box.Bounds;
            var dy = Math.Max(0, Math.Max(r.Top - point.Y, point.Y - r.Bottom));
            var dx = Math.Max(0, Math.Max(r.Left - point.X, point.X - r.Right));
            var d = dy * dy + dx * dx;
            if (d < distance)
            {
                nearest = box;
                distance = d;
            }

            if (d == 0)
            {
                break;
            }
        }

        return Hit(nearest!, point);
    }

    private static (int Position, bool Trailing, CanvasParagraph Part) Hit(Box hit, Point point)
    {
        if (hit.IsReplacement)
        {
            return (hit.Part.Start, false, hit.Part);
        }

        hit.Layout.HitTest((float)point.X - hit.Origin.X, (float)point.Y - hit.Origin.Y, out var region, out var trailing);
        if (hit.CodeGutterWidth > 0 && hit.CodeGutter.Contains(point))
        {
            var start = hit.Part.Text.AsSpan(0, Math.Min(region.CharacterIndex, hit.Part.Length)).LastIndexOf('\n') + 1;
            return (hit.Part.Start + start, false, hit.Part);
        }

        var local = Math.Clamp(region.CharacterIndex + (trailing ? region.CharacterCount : 0), 0, hit.Part.Text.Length);
        return (hit.Part.Start + local, trailing, hit.Part);
    }

    internal (int Position, bool Trailing, CanvasParagraph Part)? Vertical(
        MarkdownCanvasDocument doc,
        int at,
        bool trailing,
        double x,
        bool down)
    {
        var part = doc.PartAt(at);
        var box = this._index[part];
        var caret = this.Caret(doc, at, trailing);
        var middle = caret.Y + caret.Height / 2;
        var lines = box.IsReplacement ? [] : box.Layout.GetLineMetrics();
        double top = box.Origin.Y;
        for (var i = 0; i < lines.Length; i++)
        {
            var bottom = top + lines[i].Height;
            if (middle < bottom || i == lines.Length - 1)
            {
                if (down && i + 1 < lines.Length)
                {
                    return Hit(box, new(x, bottom + lines[i + 1].Height / 2));
                }

                if (!down && i > 0)
                {
                    return Hit(box, new(x, top - lines[i - 1].Height / 2));
                }

                break;
            }

            top = bottom;
        }

        var edge = down ? box.Bounds.Bottom : box.Bounds.Top;
        Box? target = null;
        if (part.Cell is { } cell)
        {
            var sibling = cell.Content.IndexOf(part) + (down ? 1 : -1);
            CanvasParagraph? to = null;
            if (sibling >= 0 && sibling < cell.Content.Count)
            {
                to = cell.Content[sibling] switch
                {
                    CanvasParagraph p => p,
                    CanvasTable table => down ? table.FirstPart : table.LastPart,
                    _ => null
                };
            }
            else if (cell.Table.CellAt(down ? cell.Row + cell.RowSpan : cell.Row - 1, cell.Column) is { } adjacent)
            {
                to = down ? adjacent.FirstPart : adjacent.LastPart;
            }

            if (to is not null)
            {
                this._index.TryGetValue(to, out target);
            }
        }

        target ??= this._boxes.Where(b => down ? b.Bounds.Top >= edge - .01 : b.Bounds.Bottom <= edge + .01)
            .OrderBy(b => down ? b.Bounds.Top - edge : edge - b.Bounds.Bottom)
            .ThenBy(b => Math.Max(0, Math.Max(b.Bounds.Left - x, x - b.Bounds.Right))).FirstOrDefault();
        if (target is null)
        {
            return null;
        }

        if (target.IsReplacement)
        {
            return (target.Part.Start, false, target.Part);
        }

        var metrics = target.Layout.GetLineMetrics();
        var y = down
            ? target.Origin.Y + metrics[0].Height / 2
            : target.Origin.Y + metrics.Sum(line => line.Height) - metrics[^1].Height / 2;
        return Hit(target, new(x, y));
    }

    internal IEnumerable<Rect> Rectangles(int from, int to, double? top = null, double bottom = 0)
    {
        foreach (var box in top.HasValue ? this.VisibleBoxes(top.Value, bottom) : (IEnumerable<Box>)this._boxes)
        {
            var start = Math.Max(box.Part.Start, from);
            var end = Math.Min(box.Part.End, to);
            if (start >= end)
            {
                continue;
            }

            if (box.IsReplacement)
            {
                yield return box.Bounds;
                continue;
            }

            foreach (var region in box.Layout.GetCharacterRegions(start - box.Part.Start, end - start))
            {
                var r = region.LayoutBounds;
                var rect = new Rect(box.Origin.X + r.X, box.Origin.Y + r.Y, Math.Max(r.Width, 1), r.Height);
                if (box.CodeMaximum > 0)
                {
                    rect.Intersect(box.CodeViewport);
                }

                if (!rect.IsEmpty)
                {
                    yield return rect;
                }
            }
        }
    }

    internal void Draw(
        CanvasDrawingSession drawing,
        MarkdownCanvasDocument doc,
        CanvasSelection selection,
        double scroll,
        double height,
        bool caret,
        bool trailing,
        bool editing,
        Func<MarkdownImageSource, CanvasBitmap?> bitmap,
        LinkIconLoader? linkIconBitmap = null,
        LinkHover? hover = null)
    {
        using var emojiFrame = new EmojiFrame(this._activeEmojiCaches);
        var dy = (float)scroll;
        var current = editing && !this._metrics.IsCompact ? doc.PartAt(selection.Active) : null;
        using var indicator = new CanvasTextFormat
        {
            FontSize = Math.Clamp(this._size * .58f, 9, 11),
            FontFamily = this._font,
            HorizontalAlignment = CanvasHorizontalAlignment.Center,
            VerticalAlignment = CanvasVerticalAlignment.Center
        };
        using var markerFormat = new CanvasTextFormat
        {
            FontSize = this._size, FontFamily = this._font, Options = CanvasDrawTextOptions.EnableColorFont
        };
        foreach (var (_, rail, ink) in this._quoteRails)
        {
            if (rail.Bottom >= dy && rail.Top <= dy + height)
            {
                drawing.FillRectangle(new Rect(rail.X, rail.Y - dy, rail.Width, rail.Height), ink);
            }
        }

        if (current is not null && doc.HtmlBlockAt(selection, divOnly: true) is { } div)
        {
            var bounds = this.ContainerBounds(doc, div);
            bounds.Y -= dy;
            drawing.DrawRoundedRectangle(bounds, 3, 3, this._ink.ContainerOutline, 1, this.DashedStroke);
        }

        // Across cells the selection covers whole cells, like a spreadsheet range: a light tint, one accent edge, and the active cell left clear.
        foreach (var (_, caption) in this.ContainerCaptions)
        {
            if (caption.Bounds.Bottom >= scroll && caption.Bounds.Top <= scroll + height)
            {
                this.DrawParagraphText(
                    drawing, caption, new Vector2(caption.Origin.X, caption.Origin.Y - dy), this._ink.Text, height,
                    linkIconBitmap: linkIconBitmap);
                this.DrawLinkGlyphs(drawing, caption, dy, height, 0, 0, linkIconBitmap);
            }
        }

        var range = MarkdownTableClipboard.CellRange(doc, selection);
        var activeCell = current?.Table?.Root.IsFrontMatter == false ? current.Cell : null;
        if (range is { } owned)
        {
            activeCell = MarkdownTableClipboard.Owner(activeCell, owned.Table);
        }

        var tint = this._ink.Link;
        tint.A = (byte)(tint.A * .16);
        double rangeLeft = double.MaxValue, rangeTop = double.MaxValue, rangeRight = double.MinValue, rangeBottom = double.MinValue;
        foreach (var (cell, bounds) in this._cellBounds)
        {
            var covered = range is { } cells && cell.Table == cells.Table && cells.Contains(cell);
            if (covered)
            {
                rangeLeft = Math.Min(rangeLeft, bounds.Left);
                rangeTop = Math.Min(rangeTop, bounds.Top);
                rangeRight = Math.Max(rangeRight, bounds.Right);
                rangeBottom = Math.Max(rangeBottom, bounds.Bottom);
            }

            if (bounds.Bottom < dy || bounds.Top > dy + height)
            {
                continue;
            }

            var area = new Rect(bounds.X, bounds.Y - dy, bounds.Width, bounds.Height);
            if (cell.HeaderCell || cell.Row > 0 && cell.Row % 2 == 0)
            {
                drawing.FillRectangle(area, this._ink.TableBackground);
            }

            if (covered && cell != activeCell)
            {
                drawing.FillRectangle(area, tint);
            }

            drawing.DrawRectangle(area, this._ink.TableBorder, 1);
        }

        var outline = rangeLeft <= rangeRight ? new Rect(rangeLeft, rangeTop, rangeRight - rangeLeft, rangeBottom - rangeTop) :
            activeCell is not null && this._cellBounds.TryGetValue(activeCell, out var single) ? single : Rect.Empty;
        if (!outline.IsEmpty)
        {
            drawing.DrawRectangle(new Rect(outline.X + 1, outline.Y + 1 - dy, outline.Width - 2, outline.Height - 2), this._ink.Link, 2);
        }

        foreach (var box in this.VisibleBoxes(scroll, scroll + height))
        {
            if (box.IsReplacement)
            {
                continue;
            }

            var p = box.Part;
            this.ActivePart = p;
            this.Recovery?.Probe?.Invoke("DrawBlock", p.From);
            var rect = box.Bounds;
            rect.Y -= dy;
            if (p.Kind is CanvasParagraphKind.Code or CanvasParagraphKind.Source)
            {
                drawing.FillRoundedRectangle(rect, this._metrics.CodeRadius, this._metrics.CodeRadius, this._ink.CodeBackground);
                if (box.CodeGutterWidth > 0)
                {
                    this.DrawCodeLineNumbers(drawing, box, dy, height);
                }
            }
            else if (p.Kind == CanvasParagraphKind.Quote && p.Quote is null)
            {
                drawing.FillRectangle(new Rect(rect.X, rect.Y, this._metrics.QuoteRailWidth, rect.Height), this._ink.QuoteBorder);
            }

            if (p.TableRoot is null && p.Heading is 1 or 2 && this._metrics.RuleThickness > 0)
            {
                drawing.FillRectangle(
                    new Rect(rect.Left, rect.Bottom - this._metrics.RuleThickness, rect.Width, this._metrics.RuleThickness),
                    this._ink.HeadingRule);
            }

            if (p.TableRoot is null && p.Heading > 0 && current == p)
            {
                var edge = ListContext(p).Root is null ? this.ContentLeft : rect.Left;
                var label = new Rect(edge - HeadingIndicatorWidth, rect.Top + box.HeadingGripOffset, HeadingIndicatorWidth, GripSize);
                drawing.DrawText("H" + p.Heading, label, this._ink.Link, indicator);
            }

            if (editing && p.Length == 0 && p.Kind is CanvasParagraphKind.DefinitionTerm or CanvasParagraphKind.DefinitionDescription)
            {
                var hint = WinUIResourceStrings.Get(
                    p.Kind == CanvasParagraphKind.DefinitionTerm ? "DefinitionTerm" : "DefinitionDescription");
                drawing.DrawText(hint, box.Origin.X + 2, box.Origin.Y - dy, this._ink.Placeholder, markerFormat);
            }

            if (p.IsSummary && p.Length == 0)
            {
                drawing.DrawText(WinUIResourceStrings.Get("Details"), box.Origin.X, box.Origin.Y - dy, this._ink.Placeholder, markerFormat);
            }

            if (p.Kind == CanvasParagraphKind.Rule)
            {
                drawing.DrawLine(
                    (float)rect.X, (float)(rect.Y + rect.Height / 2), (float)rect.Right, (float)(rect.Y + rect.Height / 2),
                    this._ink.ThematicBreak, this._metrics.RuleHeight);
            }

            if (p.TaskOffset >= 0)
            {
                _ = box.Layout.GetCaretPosition(0, false, out var region);
                var side = this._metrics.TaskSize;
                var x = (float)rect.X + 1;
                var y = box.Origin.Y - dy + (float)region.LayoutBounds.Y + ((float)region.LayoutBounds.Height - side) / 2;
                var tick = doc.Source[p.TaskOffset] != ' ';
                if (tick)
                {
                    drawing.FillRoundedRectangle(x, y, side, side, 3, 3, this._ink.TaskChecked);
                    var tickInk = this._ink.TaskMark;
                    drawing.DrawLine(x + side * .2f, y + side * .5f, x + side * .43f, y + side * .72f, tickInk, 1.7f);
                    drawing.DrawLine(x + side * .43f, y + side * .72f, x + side * .82f, y + side * .27f, tickInk, 1.7f);
                }
                else
                {
                    drawing.FillRoundedRectangle(x, y, side, side, 3, 3, this._ink.TaskBackground);
                    drawing.DrawRoundedRectangle(x, y, side, side, 3, 3, this._ink.TaskBorder, 1.4f);
                }
            }
            else if (p.Kind is (CanvasParagraphKind.List or CanvasParagraphKind.Footnote) && p.Marker.Length > 0)
            {
                var marker = box.Marker;
                drawing.DrawText(
                    marker.Symbol, marker.Left, p.Cell is null ? (float)rect.Y : box.Origin.Y - dy,
                    marker.Foreground, markerFormat);
            }

            var clip = box.CodeMaximum > 0 ? box.CodeViewport : default;
            clip.Y -= dy;
            using var codeClip = box.CodeMaximum > 0 ? drawing.CreateLayer(1, clip) : null;
            box.CodeDecoration?.Draw(drawing, new(box.Origin.X, box.Origin.Y - dy), this._metrics.InlineCode, this._ink);

            var a = Math.Max(selection.Start, p.Start);
            var b = Math.Min(selection.End, p.End);
            // In a cell range, the tint and edge mark the selection, so table text keeps its own color.
            if (range is { } cellRange && MarkdownTableClipboard.Owner(p.Cell, cellRange.Table) is not null)
            {
                (a, b) = (0, 0);
            }

            if (b == a + 1 && a == selection.Start && b == selection.End && this.ImageBounds(p, a - p.Start) is { } onlyImage)
            {
                onlyImage.Y -= dy;
                drawing.FillRectangle(onlyImage, this._ink.Selection);
                (a, b) = (0, 0);
            }
            else if (a < b)
            {
                foreach (var region in box.Layout.GetCharacterRegions(a - p.Start, b - a))
                {
                    var r = region.LayoutBounds;
                    drawing.FillRectangle(
                        new Rect(box.Origin.X + r.X, box.Origin.Y - dy + r.Y, Math.Max(1, r.Width), r.Height), this._ink.Selection);
                }
            }

            if (p.Kind != CanvasParagraphKind.Rule)
            {
                var foreground = p.Kind == CanvasParagraphKind.Quote ? this._ink.QuoteForeground :
                    this._metrics.Headings[p.Heading].Foreground ?? (p.Heading == 6 ? this._ink.MutedHeading : this._ink.Text);
                foreach (var pic in box.Pictures)
                {
                    pic.Session = drawing;
                    pic.Bitmap = bitmap(pic.Image);
                    if (pic.Bitmap is null && pic.Image.EmojiShortcode is null
                        && this.ShowImagePlaceholder?.Invoke(pic.Image, pic.Size) == true)
                    {
                        pic.Placeholder = this;
                    }
                }

                try
                {
                    var origin = new Vector2(box.Origin.X, box.Origin.Y - dy);
                    var hoverInk = this.DrawParagraphText(drawing, box, origin, foreground, height, a, b, hover, linkIconBitmap);
                    this.DrawLinkGlyphs(drawing, box, dy, height, a, b, linkIconBitmap, hoverInk);
                }
                finally
                {
                    foreach (var pic in box.Pictures)
                    {
                        pic.Session = null;
                        pic.Bitmap = null;
                        pic.Placeholder = null;
                    }
                }
            }
        }

        if (caret && selection.Empty)
        {
            var r = this.VisibleCaret(doc, selection.Active, trailing);
            if (r.Width > 0)
            {
                r.Y -= dy;
                drawing.FillRectangle(r, this._ink.Text);
            }
        }
    }

    internal void InvalidatePictures(HashSet<MarkdownImageSource> images)
    {
        this._measuredColumn = null;
        foreach (var (key, shape) in this._shapes.Where(entry => entry.Value.Pictures.Any(pic => images.Contains(pic.Image))).ToArray())
        {
            shape.Dispose();
            this._shapes.Remove(key);
        }
    }

    internal readonly record struct ScriptLayer(float Offset, CanvasGeometry Clip);

    internal sealed class Box(MarkdownCanvasLayout owner, CanvasParagraph part, Shape? measured, float width, Vector2 origin, Rect bounds)
    {
        private Shape Native => measured ?? owner.Demand(part, width);

        internal CanvasParagraph Part => part;

        internal bool IsReplacement { get; init; }

        internal CanvasTextLayout Layout => this.Native.Layout;

        internal float LayoutWidth => width;

        internal Vector2 Origin => new(origin.X - (float)this.CodeOffset, origin.Y);

        internal (string Symbol, float Left, Color Foreground) Marker
        {
            get
            {
                var bullet = part.Marker.Length == 0 ? null : owner.Bullet(part);
                var gutter = bullet?.Gutter ?? (part.Cell is null ? 0 : part.Marker.Length * owner._size * .57f + 4);
                var left = gutter > 0 ? Math.Max((float)bounds.X, origin.X - gutter) : (float)bounds.X;
                var foreground = part.Kind == CanvasParagraphKind.Footnote ? owner._ink.Link : bullet?.Foreground ?? owner._ink.Text;
                return (bullet?.Symbol ?? part.Marker, left, foreground);
            }
        }

        internal double CodeMaximum { get; init; }

        internal double CodeOffset
        {
            get => this.CodeMaximum > 0 ? Math.Min(this.CodeMaximum, owner._codeOffsets.GetValueOrDefault(part.From)) : 0;
            set
            {
                if (value > 0 && this.CodeMaximum > 0)
                {
                    owner._codeOffsets[part.From] = Math.Min(value, this.CodeMaximum);
                }
                else
                {
                    owner._codeOffsets.Remove(part.From);
                }
            }
        }

        internal Rect CodeViewport => new(origin.X, origin.Y, width, this.Native.Height);

        internal float CodeGutterWidth { get; init; }

        internal Rect CodeGutter => this.CodeGutterWidth > 0
            ? new(origin.X - this.CodeGutterWidth, origin.Y, this.CodeGutterWidth, this.Native.Height)
            : default;

        internal List<float> CodeLineNumbers => this.Native.CodeLineNumbers ??= MeasureCodeLineNumbers(this.Layout);

        internal Rect CodeScrollBounds => new(origin.X, this.CodeViewport.Bottom, width, CodeScrollHeight);

        internal Rect Bounds => bounds;

        internal List<Picture> Pictures => this.IsReplacement ? [] : this.Native.Pictures;

        internal List<Picture>? RealizedPictures => this.IsReplacement ? null : measured?.Pictures;

        internal List<ScriptLayer>? Scripts => this.Native.Scripts;

        internal InlineCodeDecoration? CodeDecoration => this.Native.InlineCode;

        internal List<Rect>? InlineCode => this.CodeDecoration?.Bounds;

        internal MarkdownCodeSpan[] CodeSpans => this.Native.CodeSpans;

        internal LinkGlyph[] LinkGlyphs => this.Native.LinkGlyphs;

        internal EmojiLineCache? EmojiLines => this.Native.EmojiLines;

        internal LinkStyleWindow? LinkStyles { get; set; }

        internal TextLine[] TextLines
        {
            get
            {
                var shape = this.Native;
                return shape.TextLines ??= CreateTextLines(shape.Layout);
            }
        }


        internal bool HasPartialLinkCoverage => measured is { } shape && shape.LinkCoverage != LinkWindow.Entire;

        internal CanvasGeometry? LinkTextClip => this.Native.LinkTextClip;

        internal float HeadingGripOffset => !this.IsReplacement && part.Heading > 0 ? this.Native.HeadingGripOffset : 0;
    }

    private readonly record struct ShapeKey(
        string Source,
        string Text,
        float Width,
        CanvasParagraphKind Kind,
        int Heading,
        bool InTable,
        bool Header,
        TableColumnAlign? Align,
        string? Language,
        bool Unwrapped,
        CanvasParagraph? LinkPart,
        int TokenRevision,
        CanvasImageReferences? ImageReferences,
        IMarkdownMathRenderer? MathRenderer,
        int EditingOffset);

    internal sealed partial record Shape(
        CanvasTextLayout Layout,
        List<Picture> Pictures,
        List<ScriptLayer>? Scripts,
        InlineCodeDecoration? InlineCode) : IDisposable
    {
        private float? _firstLineHeight;

        internal MarkdownCodeSpan[] CodeSpans { get; init; } = [];

        internal List<float>? CodeLineNumbers { get; set; }

        internal LinkGlyph[] LinkGlyphs { get; init; } = [];

        internal EmojiLineCache? EmojiLines { get; init; }
        internal List<MathSlot>? Formulas { get; init; }

        internal List<MarkdownImageSource>? TokenImages { get; init; }

        internal TextLine[]? TextLines { get; set; }

        internal CanvasGeometry? LinkTextClip { get; init; }

        internal LinkCharacterRange LinkCharacters { get; init; }

        internal LinkWindow LinkCoverage { get; init; }

        internal float Height { get; } = (float)Layout.LayoutBounds.Height;

        internal float HeadingGripOffset =>
            Math.Max(0, ((this._firstLineHeight ??= this.Layout.GetLineMetrics()[0].Height) - GripSize) / 2);

        public void Dispose()
        {
            this.Layout.Dispose();
            this.InlineCode?.Dispose();
            this.EmojiLines?.Dispose();
            this.Formulas?.ForEach(slot => slot.Dispose());
            this.LinkTextClip?.Dispose();
            if (this.Scripts is { } layers)
            {
                foreach (var layer in layers)
                {
                    layer.Clip.Dispose();
                }
            }
        }
    }

    internal readonly record struct AlertTitle(string Label, string? Kind, Rect Bounds, CanvasBlock Block);

    internal sealed partial class Picture(int start, MarkdownImageSource image, Size size) : ICanvasTextInlineObject
    {
        internal int Start => start;

        internal MarkdownImageSource Image => image;

        internal Size? HostSize { get; init; }

        internal CanvasDrawingSession? Session { get; set; }

        internal CanvasBitmap? Bitmap { get; set; }

        internal MarkdownCanvasLayout? Placeholder { get; set; }

        internal float Top { get; set; }

        public Size Size => size;

        public float Baseline => (float)size.Height * .82f;

        public bool SupportsSideways => false;

        public Rect DrawBounds => new(0, 0, size.Width, size.Height);

        public CanvasLineBreakCondition BreakBefore => CanvasLineBreakCondition.Neutral;

        public CanvasLineBreakCondition BreakAfter => CanvasLineBreakCondition.Neutral;

        public void Draw(ICanvasTextRenderer renderer, Vector2 point, bool sideways, bool rtl, object brush)
        {
            if (this.Session is not { } drawing || size.Width <= 0 || size.Height <= 0)
            {
                return;
            }

            var x = point.X - (rtl ? (float)size.Width : 0);
            if (this.Bitmap is { } bitmap)
            {
                var bounds = new Rect(x, point.Y, size.Width, size.Height);
                if (image.EmojiShortcode is not null && bitmap.Size is { Width: > 0, Height: > 0 } natural)
                {
                    var scale = Math.Min(size.Width / natural.Width, size.Height / natural.Height);
                    var width = natural.Width * scale;
                    var height = natural.Height * scale;
                    bounds = new(x + (size.Width - width) / 2, point.Y + (size.Height - height) / 2, width, height);
                }

                drawing.DrawImage(bitmap, bounds);
            }
            else
            {
                this.Placeholder?.DrawImagePlaceholder(drawing, new(x, point.Y, size.Width, size.Height), image.Label);
            }
        }
    }
}
