// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using System.Text;
using Markdig.Extensions.Alerts;
using Markdig.Extensions.Emoji;
using Markdig.Extensions.Footnotes;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace JPSoftworks.DesktopToolkit.Controls;

internal enum CanvasParagraphKind
{
    Paragraph, Heading, List, Quote, Alert, Code, Rule, Source, DefinitionTerm, DefinitionDescription, Footnote
}

internal interface ICanvasCellContent
{
}

internal sealed record CanvasTableRow(CanvasHtmlTag Tag, int Group, bool HeaderGroup);

internal sealed class CanvasTable(int sourceStart, int sourceEnd, Table? syntax = null) : ICanvasCellContent
{
    internal int SourceStart { get; } = sourceStart;

    internal int SourceEnd { get; } = sourceEnd;

    internal Table? Syntax { get; } = syntax;

    internal bool IsFrontMatter { get; init; }

    internal bool HasHeaderRow { get; init; } = syntax is not null;

    internal CanvasTableCell? ParentCell { get; set; }

    internal CanvasTable Root => this.ParentCell?.Table.Root ?? this;

    internal CanvasParagraph? Caption { get; set; }

    internal List<CanvasTableRow> HtmlRows { get; } = [];

    internal List<CanvasTableCell> Cells { get; } = [];

    internal int PartCount { get; set; }

    internal CanvasParagraph FirstPart => this.Caption ?? this.Cells[0].FirstPart;

    internal CanvasParagraph LastPart => this.Cells.Count == 0 ? this.Caption! : this.Cells[^1].LastPart;

    internal CanvasTableCell? CellAt(int row, int column)
    {
        return this.Cells.FirstOrDefault(cell =>
            cell.Row <= row && row < cell.Row + cell.RowSpan && cell.Column <= column && column < cell.Column + cell.ColumnSpan);
    }
}

internal sealed class CanvasTableCell(CanvasTable table, int from, int to, int row, int column, bool header)
{
    internal CanvasTable Table => table;

    internal int From => from;

    internal int To => to;

    internal int Row => row;

    internal int Column => column;

    internal bool HeaderCell => header;

    internal int RowSpan { get; init; } = 1;

    internal int RequestedRowSpan { get; init; } = 1;

    internal int ColumnSpan { get; init; } = 1;

    internal TableColumnAlign? Alignment { get; init; }

    internal int OpenEnd { get; init; }

    internal int CloseStart { get; init; }

    internal List<ICanvasCellContent> Content { get; } = [];

    internal CanvasParagraph? TabEntry => this.Content.Find(item => item is CanvasParagraph) as CanvasParagraph;

    internal CanvasParagraph FirstPart => this.Content[0] is CanvasParagraph p ? p : ((CanvasTable)this.Content[0]).FirstPart;

    internal CanvasParagraph LastPart => this.Content[^1] is CanvasParagraph p ? p : ((CanvasTable)this.Content[^1]).LastPart;
}

internal sealed record CanvasTextRun(
    int Start,
    string Text,
    int From,
    int To,
    MarkdownStyle Style,
    MarkdownImageSource? Image = null,
    FootnoteLink? FootnoteLink = null,
    int ScriptDepth = 1,
    EmojiInline? Emoji = null,
    MarkdownInlineToken? Token = null,
    MarkdownMathInline? Math = null)
{
    internal MarkdownImageSource? EmojiArtwork => (this.Emoji as MarkdownArtworkInline)?.Artwork;
}

internal readonly record struct CanvasMarkup(
    int Start,
    int End,
    int From,
    int To,
    string? Address = null,
    int OpenEnd = -1,
    int CloseStart = -1,
    string? ReferenceLabel = null,
    bool IsCodeSpan = false,
    MarkdownInlineToken? Token = null,
    string? LinkAddress = null,
    string? Title = null)
{
    internal string? TokenTarget => string.IsNullOrWhiteSpace(this.Token?.Target) ? this.LinkAddress : this.Token.Target;

    internal string? ActivationAddress => this.Address ?? this.TokenTarget;

    internal string? Hint(MarkdownConfiguration? configuration, bool accessible = false)
    {
        if (this.Token is { } token)
        {
            var style = token.Style ?? configuration?.InlineTokenStyle;
            var tip = token.ToolTip ?? style?.ToolTip ?? this.Title;
            return accessible ? token.AutomationDescription ?? style?.AutomationDescription ?? tip : tip;
        }

        if (this.Address is not { } address)
        {
            return null;
        }

        var link = MarkdownCanvasLayout.LinkStyleFor(address, configuration);
        return (accessible ? link.AutomationDescription : null) ?? link.ToolTip ?? this.Title;
    }
}

internal readonly record struct CanvasParagraphRemoval(int From, int To, int WrapFollowingUntil = 0)
{
    internal string Apply(string source)
    {
        var length = this.To - this.From;
        var result = source.Remove(this.From, length);
        return this.WrapFollowingUntil > this.To
            ? result.Insert(this.WrapFollowingUntil - length, "</p>").Insert(this.From, "<p>")
            : result;
    }
}

// Identical paragraph text can resolve to different images, even in two sections of one document.
internal sealed record CanvasImageReferences
{
    private readonly List<(int Start, MarkdownImageSource Image)> _images = new(1);
    private readonly int _hash;

    internal CanvasImageReferences(List<CanvasTextRun> runs)
    {
        var hash = new HashCode();
        foreach (var run in runs)
        {
            if ((run.Image ?? run.EmojiArtwork) is { } image)
            {
                this._images.Add((run.Start, image));
                hash.Add((run.Start, image));
            }
        }

        this._hash = hash.ToHashCode();
    }

    public bool Equals(CanvasImageReferences? other)
    {
        return ReferenceEquals(this, other) || other is not null && this._images.SequenceEqual(other._images);
    }

    public override int GetHashCode() => this._hash;
}

internal sealed class CanvasParagraph(int from, int to) : ICanvasCellContent
{
    private readonly List<CanvasMarkup> _markup = [];
    private StringBuilder? _builder;
    private int _length;
    private string? _codeBody;
    private (CanvasMarkup Link, int MinimumStart)[]? _linkRanges;

    internal int From { get; } = from;

    internal int To { get; } = to;

    internal int Start { get; set; }

    internal int End => this.Start + this.Text.Length;

    internal string Text { get; private set; } = string.Empty;

    internal string AccessibleText => this.Text.Contains('\uFFFC')
        ? string.Concat(this.Runs.Select(r => r.Image?.Label ?? r.Emoji?.Match ?? r.Text))
        : this.Text;

    internal List<CanvasTextRun> Runs { get; } = [];

    internal List<CanvasBlockPreview>? Previews { get; set; }

    internal bool HasPictures { get; private set; }

    internal CanvasImageReferences? ImageReferences { get; private set; }

    internal bool HasSearchObjects { get; private set; }

    internal IReadOnlyList<CanvasMarkup> Markup => this._markup;

    internal bool HasLinks { get; private set; }

    internal bool HasTokens { get; private set; }

    internal bool HasMath { get; private set; }

    internal CanvasParagraphKind Kind { get; set; }

    internal string Marker { get; set; } = string.Empty;

    internal int Depth { get; set; }

    internal int Heading { get; set; }

    internal FencedCodeBlock? Fence { get; set; }

    internal List<MarkdownCodeLine>? CodeLines { get; set; }

    internal string? FenceInfo => this.Fence?.Info ?? this.HtmlCodeLanguage;

    internal (CanvasHtmlTag Pre, CanvasHtmlTag? Code)? HtmlCodeTags { get; set; }

    internal string? HtmlCodeLanguage { get; set; }

    internal string? HtmlCodeContinuation { get; set; }

    internal string CodeBody => this._codeBody ??= this.GetCodeBody();

    internal int TaskOffset { get; set; } = -1;

    internal CanvasTableCell? Cell { get; set; }

    internal CanvasTable? Table => this.Cell?.Table;

    internal MarkdownYamlScalar? MetadataScalar { get; init; }

    internal CanvasTable? CaptionFor { get; set; }

    internal CanvasTable? TableRoot => (this.CaptionFor ?? this.Table)?.Root;

    internal int CellIndent { get; set; }

    internal CanvasHtmlTag? PipeElement { get; init; }

    internal CanvasHtmlTag? HtmlParagraph { get; init; }

    internal MarkdownImagePlacement ImagePlacement => this.Table is not null ? MarkdownImagePlacement.TableCell :
        this.Text.AsSpan().Trim() is ['\uFFFC'] ? MarkdownImagePlacement.Standalone : MarkdownImagePlacement.Inline;

    internal TableColumnAlign? Alignment { get; set; }

    internal int RowSpan => this.Cell?.RowSpan ?? 1;

    internal int ColumnSpan => this.Cell?.ColumnSpan ?? 1;

    internal bool HeaderCell => this.Cell?.HeaderCell == true;

    internal bool IsTableHeaderRow => this.Row == 0 && this.Table?.HasHeaderRow == true;

    internal bool IsHtml { get; set; }

    internal bool UsesHtmlInlines => this.IsHtml && this.Table?.Syntax is null;

    internal bool IsHtmlProse => this.IsHtml && this.Block is { Parent: null, Syntax: ParagraphBlock };

    internal bool IsDiv { get; set; }

    internal ListItemBlock? Item { get; set; }

    internal CanvasBlock? HtmlItem { get; set; }

    internal CanvasDefinitionField? Definition { get; set; }

    internal Footnote? Footnote { get; set; }

    internal IReadOnlyList<CanvasHtmlTag> HtmlItemContainers { get; set; } = [];

    internal CanvasBlock? Block { get; set; }

    internal CanvasBlock? ExtensionScope
    {
        get
        {
            if (this.Block?.Document.Snapshot.Registry is not { Entries.Count: > 0 })
            {
                return null;
            }

            for (var block = this.Block; block is not null; block = block.Parent)
            {
                if (block.Syntax is IExtensionSyntax)
                {
                    return block;
                }
            }

            return null;
        }
    }

    internal CanvasBlock? Quote
    {
        get
        {
            for (var block = this.Block; block is not null; block = block.Parent)
            {
                if (block.Syntax is QuoteBlock)
                {
                    return block;
                }
            }

            return null;
        }
    }

    internal AlertBlock? Alert => this.Quote is { Parent: null, Syntax: AlertBlock alert } ? alert : null;

    internal CanvasBlock? Disclosure { get; set; }

    internal bool IsSummary => this.Disclosure?.Summary == this;

    internal int Row => this.Cell?.Row ?? 0;

    internal int Column => this.Cell?.Column ?? 0;

    internal int Insertion { get; set; } = from;

    internal CanvasParagraphRemoval? BlankParagraphRange { get; init; }

    internal string Prefix { get; set; } = string.Empty;

    internal string Suffix { get; set; } = string.Empty;

    internal int Length => this._length;

    internal IEnumerable<CanvasTextRun> RunsIn(int start, int end)
    {
        var first = 0;
        var hi = this.Runs.Count;
        while (first < hi)
        {
            var middle = first + (hi - first) / 2;
            var run = this.Runs[middle];
            if (run.Start + run.Text.Length <= start)
            {
                first = middle + 1;
            }
            else
            {
                hi = middle;
            }
        }

        for (var index = first; index < this.Runs.Count && this.Runs[index].Start < end; index++)
        {
            yield return this.Runs[index];
        }
    }

    internal void AddMarkup(CanvasMarkup markup)
    {
        this._markup.Add(markup);
        if (markup.Address is not null || markup.Token is not null)
        {
            this.HasLinks |= markup.Address is not null;
            this._linkRanges = null;
        }
    }

    internal IEnumerable<CanvasMarkup> LinksIn(int start, int end, bool includeTokens = false)
    {
        if (start >= end || !this.HasLinks && !(includeTokens && this.HasTokens))
        {
            yield break;
        }

        var ranges = this._linkRanges ??= this.IndexLinks();
        var first = 0;
        var hi = ranges.Length;
        while (first < hi)
        {
            var middle = first + (hi - first) / 2;
            if (ranges[middle].Link.End <= start)
            {
                first = middle + 1;
            }
            else
            {
                hi = middle;
            }
        }

        for (var index = first; index < ranges.Length && ranges[index].MinimumStart < end; index++)
        {
            var link = ranges[index].Link;
            if (link.Start < end && (includeTokens || link.Address is not null))
            {
                yield return link;
            }
        }
    }

    private (CanvasMarkup Link, int MinimumStart)[] IndexLinks()
    {
        // Link marks are added as they close, so their ends are in ascending order.
        var ranges = this._markup.Where(link => (link.Address is not null || link.Token is not null) && link.Start < link.End)
            .Select(link => (Link: link, MinimumStart: link.Start)).ToArray();
        for (var index = ranges.Length - 2; index >= 0; index--)
        {
            ranges[index].MinimumStart = Math.Min(ranges[index].MinimumStart, ranges[index + 1].MinimumStart);
        }

        return ranges;
    }

    internal string LinkLabel(CanvasMarkup link)
    {
        var label = this.Text[link.Start..link.End];
        if (!label.Contains('\uFFFC'))
        {
            return label;
        }

        return string.Concat(
            this.Runs.Where(r => r.Start < link.End && r.Start + r.Text.Length > link.Start).Select(r =>
                r.Image is { } img
                    ? (img.Label.Length > 0 ? img.Label : WinUIResourceStrings.Get("Image"))
                    : r.Text[Math.Max(0, link.Start - r.Start)..Math.Min(r.Text.Length, link.End - r.Start)]));
    }

    private string GetCodeBody()
    {
        if (this.CodeLines is not { Count: > 1 } lines || this.Block is null)
        {
            return this.Text;
        }

        var source = this.Block.Document.Source;
        var text = this.Text;
        var result = new StringBuilder(text.Length);
        for (var i = 0; i + 1 < lines.Count; i++)
        {
            var line = lines[i];
            result.Append(text.AsSpan(line.Start, lines[i + 1].Start - line.Start - 1));
            var rest = source.AsSpan(line.End);
            result.Append(rest[..MarkdownCodeLine.BreakLength(rest)]);
        }

        return result.Append(text.AsSpan(lines[^1].Start)).ToString();
    }

    internal void AddToken(MarkdownInlineToken token, int from, int to, MarkdownStyle style, string? link = null, string? title = null)
    {
        var first = this.Length;
        this.HasTokens = true;
        this.Add(token.Label, from, to, link is null ? style : style | MarkdownStyle.LinkLabel, token: token);
        // An enclosing link owns the interaction of its entire label.
        this.AddMarkup(
            new(
                first, this.Length, from, to, Token: style.HasFlag(MarkdownStyle.LinkLabel) ? null : token, LinkAddress: link,
                Title: title));
    }

    internal void Add(
        string value,
        int left,
        int right,
        MarkdownStyle style,
        MarkdownImageSource? image = null,
        FootnoteLink? footnote = null,
        EmojiInline? emoji = null,
        MarkdownInlineToken? token = null,
        MarkdownMathInline? math = null)
    {
        if (value.Length == 0)
        {
            return;
        }

        this.HasPictures |= image is not null || emoji is MarkdownArtworkInline;
        this.HasSearchObjects |= this.HasPictures || footnote is not null;
        this.HasMath |= math is not null;
        this.Runs.Add(new(this.Length, value, left, right, style, image, footnote, Emoji: emoji, Token: token, Math: math));
        if (this.Runs.Count > 1)
        {
            this._builder ??= new StringBuilder(this.Runs[0].Text);
            this._builder.Append(value);
        }

        this._length += value.Length;
    }

    internal void Seal()
    {
        if (this.Text.Length == this._length)
        {
            return;
        }

        this.ImageReferences = this.HasPictures ? new(this.Runs) : null;
        this.Text = this._builder?.ToString() ?? this.Runs[0].Text;
        this._builder = null;
    }

    internal int SourceAt(int offset, bool previous = false)
    {
        if (this.Runs.Count == 0)
        {
            return this.Insertion;
        }

        foreach (var run in this.Runs)
        {
            var end = run.Start + run.Text.Length;
            if (offset < end || previous && offset == end)
            {
                return SourceAt(run, offset - run.Start);
            }
        }

        return this.Runs[^1].To;
    }

    internal int BreakSourceAt(int offset)
    {
        var at = this.SourceAt(offset);
        foreach (var group in this.Markup.Where(g => g.Start == offset))
        {
            at = Math.Min(at, group.From);
        }

        foreach (var group in this.Markup.Where(g => g.End == offset))
        {
            at = Math.Max(at, group.To);
        }

        return at;
    }

    internal static int SourceAt(CanvasTextRun run, int index)
    {
        if (index <= 0)
        {
            return run.From;
        }

        if (index >= run.Text.Length)
        {
            return run.To;
        }

        return run.Token is null && run.To - run.From == run.Text.Length ? run.From + index : run.From;
    }
}

internal sealed partial class MarkdownCanvasDocument
{
    private readonly HashSet<int>? _insideObject;
    private readonly List<int>? _tokenEdges;
    private readonly IReadOnlyList<CanvasParagraph> _sourceOrder;
    private int[]? _graphemes;

    private (CanvasParagraphKind Kind, int Depth, string Marker)? _quoted;

    internal MarkdownDocumentSnapshot Snapshot { get; }

    internal string Source => this.Snapshot.Text;

    internal string Text { get; }

    internal List<CanvasParagraph> Parts { get; } = [];

    internal bool HasBlockPreviews { get; private set; }

    internal bool UseViewport => this.Parts.Count >= 256 || this.HasBlockPreviews;

    internal List<CanvasBlock> Blocks { get; } = [];

    internal List<CanvasHtmlBlockRange> HtmlBlocks { get; } = [];

    internal string Newline { get; }

    internal int[] Graphemes
    {
        get
        {
            if (this._graphemes is null)
            {
                var stops = this.GraphemeStarts();
                this._graphemes = this._insideObject is null ? stops : stops.Where(i => !this._insideObject.Contains(i)).ToArray();
            }

            return this._graphemes;
        }
    }

    internal bool Editing { get; }

    internal bool ShowFrontMatter { get; }

    internal int BodyStart { get; }

    internal MarkdownDetailsState DetailsState { get; }

    internal List<CanvasBlock> Disclosures { get; } = [];

    internal MarkdownCanvasDocument(
        MarkdownDocumentSnapshot snapshot,
        bool editing = false,
        Dictionary<Block, MarkdownHtmlRegion.Region>? joined = null,
        MarkdownDetailsState? detailsState = null,
        bool showFrontMatter = true,
        ProjectionAttempt? recovery = null)
    {
        this.Snapshot = snapshot;
        this.ShowFrontMatter = showFrontMatter;
        this.Editing = editing;
        this.DetailsState = detailsState ?? new();
        this.Newline = MarkdownSyntax.Newline(this.Source);
        if (recovery is { SourceOnly: true })
        {
            this.BodyStart = recovery.BodyStart;
            if (!showFrontMatter
                && this.BodyStart == 0
                && snapshot.SyntaxTree?.FirstOrDefault() is Markdig.Extensions.Yaml.YamlFrontMatterBlock metadata)
            {
                this.BodyStart = this.AfterFrontMatter(metadata);
            }
            else if (!showFrontMatter && snapshot.ReadFeatures.HasFlag(MarkdownFeatures.FrontMatter) && snapshot.SyntaxTree is null)
            {
                this.BodyStart = UnparsedBodyStart(this.Source);
            }

            if (this.Source.Length > this.BodyStart)
            {
                this.AddRaw(this.BodyStart, this.Source.Length);
            }
        }
        else if (snapshot.SyntaxTree is { } blocks)
        {
            var lastEnd = -1;
            var lists = joined ?? MarkdownHtmlRegion.JoinedBlocks(blocks, this.Source);
            var wrappers = this.Source.Contains('<')
                ? this.HtmlWrappers(
                    MarkdownHtmlRegion.VisibleBlocks(blocks.OrderBy(b => b.Span.Start), lists).Where(b => !lists.ContainsKey(b)))
                : [];
            var covered = -1;
            var open = new Stack<(CanvasBlock Group, Block End, CanvasHtmlTag Tag, TableColumnAlign? Alignment)>();
            var notes = blocks.OfType<FootnoteGroup>().FirstOrDefault();
            IEnumerable<Block> body = notes is null ? blocks : blocks.Where(b => b is not (FootnoteGroup or LinkReferenceDefinitionGroup));
            if (editing && notes is not null)
            {
                body = body.Concat(
                    blocks.OfType<LinkReferenceDefinitionGroup>().SelectMany(g => g.OfType<FootnoteLinkReferenceDefinition>())
                        .Select(d => d.Footnote));
            }

            foreach (var block in body.OrderBy(b => b.Span.Start))
            {
                var start = Math.Clamp(block.Span.Start, 0, this.Source.Length);
                if (!showFrontMatter && block is Markdig.Extensions.Yaml.YamlFrontMatterBlock header)
                {
                    this.BodyStart = this.AfterFrontMatter(header);
                    if (recovery is not null)
                    {
                        recovery.BodyStart = this.BodyStart;
                    }

                    continue;
                }

                if (start < covered)
                {
                    continue;
                }

                if (editing)
                {
                    this.AddEmptyParagraphs(lastEnd, this.LineStart(start), false);
                }

                var end = Math.Clamp(block.Span.End + 1, start, this.Source.Length);
                var parent = open.TryPeek(out var enclosing) ? enclosing.Group : null;
                if (recovery is not null && parent is null)
                {
                    if (recovery.Skipped.TryGetValue(start, out var stop))
                    {
                        this.AddRaw(start, stop);
                        covered = lastEnd = stop;
                        continue;
                    }

                    var boundary = lists.TryGetValue(block, out var region) ? region.End :
                        wrappers.TryGetValue(block, out var pair) ? pair.End : block;
                    recovery.Active = (start, Math.Clamp(boundary.Span.End + 1, start, this.Source.Length));
                    recovery.Probe?.Invoke("ProjectBlock", start);
                }

                if (lists.TryGetValue(block, out var list))
                {
                    covered = end = list.End.Span.End + 1;
                    var group = new CanvasBlock(this, block, parent);
                    if (!this.AddHtml(start, end, group, list.Markdown, html: list.Html, splitRoots: parent is null))
                    {
                        group.Finish(list.End);
                    }
                }
                else if (wrappers.TryGetValue(block, out var wrapper))
                {
                    open.Push((new(this, block, parent, wrapper.Tag), wrapper.End, wrapper.Tag, wrapper.Alignment));
                }
                else if (parent is not null && enclosing.End == block)
                {
                    if (this.Parts.Count == parent.First)
                    {
                        var opening = parent.Syntax.Span;
                        this.AddHtml(opening.Start, opening.End + 1, parent);
                    }

                    this.TrackHtmlBlock(enclosing.Tag, parent.First, enclosing.Alignment);
                    open.Pop().Group.Finish(block);
                }
                else
                {
                    this.Visit(block, parent: parent);
                }

                lastEnd = this.BlockLineEnd(block, start, end);
                if (recovery is not null && open.Count == 0)
                {
                    recovery.Active = null;
                }
            }

            if (editing)
            {
                this.AddEmptyParagraphs(lastEnd, this.Source.Length, true);
            }
            else if (notes is not null)
            {
                foreach (var note in notes.OfType<Footnote>().OrderBy(n => n.Order))
                {
                    this.Visit(note);
                }

                this._sourceOrder = this.Parts.OrderBy(p => p.From).ToArray();
            }
        }
        else if (this.Source.Length > 0)
        {
            this.AddRaw(0, this.Source.Length);
        }

        if (this.Parts.Count == 0 || !editing && this.Source.EndsWith(this.Newline + this.Newline, StringComparison.Ordinal))
        {
            var prefix = this.Parts.Count != 0 || string.IsNullOrWhiteSpace(this.Source) ? string.Empty :
                this.Source.EndsWith(this.Newline, StringComparison.Ordinal) ? this.Newline : this.Newline + this.Newline;
            this.Parts.Add(new(this.Source.Length, this.Source.Length) { Prefix = prefix });
        }

        var text = new StringBuilder();
        HashSet<int>? insideObject = null;
        CanvasParagraph? previous = null;
        var sourceOrdered = this.Disclosures.Count == 0;
        foreach (var part in this.Parts)
        {
            if (previous is not null)
            {
                sourceOrdered &= previous.From <= part.From;
                text.Append(
                    part.Table is not null && previous.Table == part.Table && previous.Row == part.Row && previous.Cell != part.Cell
                        ? '\t'
                        : '\n');
            }

            part.Start = text.Length;
            part.Seal();
            foreach (var run in part.Runs)
            {
                if (run.Token is not null)
                {
                    var start = part.Start + run.Start;
                    (this._tokenEdges ??= []).Add(start);
                    this._tokenEdges.Add(start + run.Text.Length);
                    continue;
                }

                var tableMath = run.Math is not null && part.Table?.Syntax is not null;
                if (!tableMath && run.FootnoteLink is null && run.EmojiArtwork is null)
                {
                    continue;
                }

                for (var i = 1; i < run.Text.Length; i++)
                {
                    // In table equations only the pipe and its escape must stay together.
                    if (!tableMath || run.Text[i - 1] == '\\' && run.Text[i] == '|')
                    {
                        (insideObject ??= []).Add(part.Start + run.Start + i);
                    }
                }
            }

            text.Append(part.Text);
            previous = part;
        }

        this.Text = text.ToString();
        this._insideObject = insideObject;
        this._sourceOrder ??= sourceOrdered ? this.Parts : this.Parts.OrderBy(p => p.From).ToArray();
    }

    private int[] GraphemeStarts()
    {
        if (this._tokenEdges is null)
        {
            return StringInfo.ParseCombiningCharacters(this.Text);
        }

        // Segment the gaps independently so combining marks cannot join a token to its neighbors.
        var stops = new List<int>();
        var at = 0;
        for (var i = 0; i < this._tokenEdges.Count; i += 2)
        {
            var start = this._tokenEdges[i];
            AppendUntil(start);
            stops.Add(start);
            at = this._tokenEdges[i + 1];
        }

        AppendUntil(this.Text.Length);
        return stops.ToArray();

        void AppendUntil(int end)
        {
            while (at < end)
            {
                stops.Add(at);
                at += StringInfo.GetNextTextElementLength(this.Text.AsSpan(at, end - at));
            }
        }
    }

    internal bool IsTokenEdge(int position)
    {
        return this._tokenEdges?.BinarySearch(position) >= 0;
    }

    internal bool SimpleBoundary(int position)
    {
        return position == 0
               || position == this.Text.Length
               || this._tokenEdges is null
               && char.IsAscii(this.Text[position])
               && char.IsAscii(this.Text[position - 1])
               && (this.Text[position] != '\n' || this.Text[position - 1] != '\r')
               && this._insideObject?.Contains(position) != true;
    }

    internal CanvasTable? TableAt(int start)
    {
        foreach (var part in this.Parts)
        {
            for (var table = part.Table ?? part.CaptionFor; table is not null; table = table.ParentCell?.Table)
            {
                if (table.SourceStart == start)
                {
                    return table;
                }
            }
        }

        return null;
    }

    internal CanvasParagraph? NextCell(CanvasParagraph part, bool reverse)
    {
        var step = reverse ? -1 : 1;
        var table = part.TableRoot;
        for (var i = this.Parts.IndexOf(part) + step; i >= 0 && i < this.Parts.Count; i += step)
        {
            var next = this.Parts[i];
            if (next.TableRoot != table || next.Cell != part.Cell && next.Cell?.TabEntry == next)
            {
                return next;
            }
        }

        return null;
    }

    internal int AfterFrontMatter(Markdig.Extensions.Yaml.YamlFrontMatterBlock header)
    {
        var end = this.BlockLineEnd(header, header.Span.Start, header.Span.End + 1);
        var body = SkipNewline(end);
        var blank = body;
        while (blank < this.Source.Length && this.Source[blank] is ' ' or '\t')
        {
            blank++;
        }

        return blank < this.Source.Length && this.Source[blank] is '\r' or '\n' ? SkipNewline(blank) : body;

        int SkipNewline(int at)
        {
            return at == this.Source.Length ? at : at + (this.Source.AsSpan(at).StartsWith("\r\n") ? 2 : 1);
        }
    }

    private void AddEmptyParagraphs(int lastEnd, int limit, bool final)
    {
        var start = Math.Max(this.BodyStart, lastEnd);
        var slot = lastEnd < 0;
        var previousEnd = -1;
        while (start <= limit)
        {
            var end = start;
            while (end < limit && this.Source[end] is ' ' or '\t')
            {
                end++;
            }

            var next = end;
            var breaks = 0;
            while (breaks < 2 && next < limit && this.Source[next] is '\r' or '\n')
            {
                next += this.Source.AsSpan(next).StartsWith("\r\n") ? 2 : 1;
                breaks++;
                if (breaks == 1)
                {
                    while (next < limit && this.Source[next] is ' ' or '\t')
                    {
                        next++;
                    }
                }
            }

            if (slot && (breaks == 2 || final && next == limit))
            {
                CanvasParagraphRemoval? removable = null;
                if (breaks == 2)
                {
                    removable = new(start, next);
                }
                else if (previousEnd >= 0)
                {
                    var from = previousEnd;
                    // Keep the closing tag on its own line at the end of a details body.
                    if (limit < this.Source.Length && breaks == 0)
                    {
                        from += this.Source.AsSpan(from).StartsWith("\r\n") ? 2 : 1;
                    }

                    removable = new(from, end);
                }

                var part = new CanvasParagraph(start, end) { BlankParagraphRange = removable };
                if (this.BodyStart > 0 && start == this.BodyStart)
                {
                    part.Prefix = this.MissingBlockSeparator(start, before: true);
                }

                part.Add(this.Source[start..end], start, end, MarkdownStyle.Plain);
                this.Parts.Add(part);
            }

            if (breaks != 2)
            {
                break;
            }

            previousEnd = end;
            slot = true;
            start = next;
        }
    }

    // Quoted blank lines between blocks; as at the top level, every second line of a run holds a blank paragraph.
    private void AddQuotedEmptyParagraphs(int lastEnd, int limit, (CanvasParagraphKind Kind, int Depth, string Marker) quoted)
    {
        var lines = new List<(int Start, int End)>();
        for (var at = this.LineEnd(lastEnd); at < limit;)
        {
            at += this.Source.AsSpan(at).StartsWith("\r\n") ? 2 : 1;
            if (at >= limit)
            {
                break;
            }

            var end = this.LineEnd(at);
            if (!this.Source.AsSpan(at, end - at).Trim(" >\t").IsEmpty)
            {
                return;
            }

            lines.Add((at, end));
            at = end;
        }

        for (var i = 1; i + 1 < lines.Count; i += 2)
        {
            var (start, end) = lines[i];
            var next = lines[i + 1].End;
            next += next == this.Source.Length ? 0 : this.Source.AsSpan(next).StartsWith("\r\n") ? 2 : 1;
            this.Parts.Add(
                new(start, end)
                {
                    Kind = quoted.Kind,
                    Depth = quoted.Depth,
                    Marker = quoted.Marker,
                    Insertion = end,
                    Prefix = this.Source[end - 1] == '>' ? " " : "",
                    BlankParagraphRange = new(start, next),
                });
        }
    }

    private int BlockLineEnd(Block block, int start, int end)
    {
        // A list may end with blank separator lines or editable, indented code lines.
        var content = this.Source.AsSpan(start, end - start).TrimEnd(block is ListBlock or ListItemBlock ? " \t\r\n" : "\r\n");
        var length = content.Length;
        // Inside a quote, a list's trailing blank lines keep their markers.
        while (this._quoted is not null && block is ListBlock or ListItemBlock && length > 0)
        {
            var line = this.LineStart(start + length);
            if (line <= start || !this.Source.AsSpan(line, start + length - line).Trim(" >\t").IsEmpty)
            {
                break;
            }

            length = this.Source.AsSpan(start, line - start).TrimEnd(" \t\r\n").Length;
        }

        var lineEnd = this.LineEnd(start + length);
        if (this.Parts.LastOrDefault() is { CodeLines: { Count: > 0 } lines } last && last.From >= start && last.From <= end)
        {
            lineEnd = Math.Max(lineEnd, lines[^1].End);
        }

        return lineEnd;
    }

    internal int LineStart(int at)
    {
        while (at > 0 && this.Source[at - 1] is not ('\r' or '\n'))
        {
            at--;
        }

        return at;
    }

    internal int PreviousLineEnd(int lineStart)
    {
        return lineStart - (this.Source.AsSpan(0, lineStart).EndsWith("\r\n") ? 2 : 1);
    }

    internal string MissingBlockSeparator(int offset, bool before)
    {
        var text = before ? this.Source.AsSpan(0, offset) : this.Source.AsSpan(offset);
        if (text.IsEmpty)
        {
            return "";
        }

        for (var breaks = 0; breaks < 2; breaks++)
        {
            text = before ? text.TrimEnd(" \t") : text.TrimStart(" \t");
            if (text.IsEmpty || (before ? text[^1] : text[0]) is not ('\r' or '\n'))
            {
                return breaks == 0 ? this.Newline + this.Newline : this.Newline;
            }

            text = before ? text[..^(text.EndsWith("\r\n") ? 2 : 1)] : text[(text.StartsWith("\r\n") ? 2 : 1)..];
        }

        return "";
    }

    internal int Snap(int position)
    {
        position = Math.Clamp(position, 0, this.Text.Length);
        if (this.SimpleBoundary(position))
        {
            return position;
        }

        var index = Array.BinarySearch(this.Graphemes, position);
        return index >= 0 ? position : this.Graphemes[~index - 1];
    }

    internal CanvasParagraph? TaskFor(CanvasParagraph part)
    {
        return part.TaskOffset >= 0 ? part :
            part.Item is { } item ? this.Parts.FirstOrDefault(p => p.Item == item && p.TaskOffset >= 0) : null;
    }

    internal CanvasParagraph PartAt(int position)
    {
        return this.Parts[this.PartIndexAt(position)];
    }

    internal int PartIndexAt(int position)
    {
        var lo = 0;
        var hi = this.Parts.Count - 1;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            if (this.Parts[mid].Start <= position)
            {
                lo = mid;
            }
            else
            {
                hi = mid - 1;
            }
        }

        return lo;
    }

    internal int NavigationPosition(int source)
    {
        foreach (var part in this._sourceOrder)
        {
            if (part.To <= source || part.Length == 0)
            {
                continue;
            }

            return part.From >= source ? part.Start : this.PositionAtSource(source);
        }

        return this.PositionAtSource(source);
    }

    internal int PositionAtSource(int source)
    {
        if (this.Disclosures.Count != 0 && this.ClosedDisclosureAt(source)?.Summary is { } title)
        {
            return title.End;
        }

        var prior = 0;
        foreach (var part in this._sourceOrder)
        {
            if (part.Runs.Count == 0
                && (source == part.Insertion || part.Footnote is not null && source >= part.From && source <= part.Insertion))
            {
                return part.Start;
            }

            foreach (var run in part.Runs)
            {
                if (source < run.From)
                {
                    return source >= part.From ? part.Start + run.Start : prior;
                }

                if (source <= run.To)
                {
                    var offset = source == run.To ? run.Text.Length :
                        run.FootnoteLink is not null || run.Token is not null ? 0 : Math.Min(source - run.From, run.Text.Length);
                    return part.Start + run.Start + offset;
                }

                prior = part.Start + run.Start + run.Text.Length;
            }
        }

        return this._sourceOrder.Count == 0 ? 0 : this._sourceOrder[^1].End;
    }

    private void Visit(
        Block block,
        CanvasParagraphKind kind = CanvasParagraphKind.Paragraph,
        int depth = 0,
        string marker = "",
        CanvasBlock? parent = null)
    {
        if (this.Editing && block is HeadingBlock { Parent: ListItemBlock or QuoteBlock } && parent is not null)
        {
            var first = this.Parts.Count;
            this.AddEmptyParagraphsBeforeHeading(block, parent, kind, depth, marker);
            if (kind == CanvasParagraphKind.List && this.Parts.Count > first)
            {
                marker = "";
            }
        }

        var group = new CanvasBlock(this, block, parent);
        var from = Math.Clamp(block.Span.Start, 0, this.Source.Length);
        var to = Math.Clamp(block.Span.End + 1, from, this.Source.Length);
        switch (block)
        {
            case ExtensionContainer container:
                this.AddExtensionContainer(container, group, kind, depth, marker);
                break;
            case ExtensionLeaf leafBlock:
                this.AddExtensionLeaf(leafBlock, from, to, depth);
                break;
            case Footnote note:
                this.AddFootnote(note, group, depth);
                break;
            case Markdig.Extensions.DefinitionLists.DefinitionList definitions:
                this.AddMarkdownDefinitions(definitions, group, depth);
                break;
            case HtmlBlock:
                if (this.AddHtml(from, to, group, baseDepth: depth, splitRoots: parent is null))
                {
                    return;
                }

                break;
            case Table table:
                if (!MarkdownContentLimits.FitsTable(table))
                {
                    this.AddRaw(from, to);
                    break;
                }

                var grid = new CanvasTable(from, to, table);
                var firstCellPart = this.Parts.Count;
                for (var row = 0; row < table.Count; row++)
                {
                    var cells = (TableRow)table[row];
                    var fields = this.TableFields(cells);
                    var tail = this.LineEnd(Math.Clamp(cells.Span.Start, from, to));
                    while (tail > from && this.Source[tail - 1] is ' ' or '\t')
                    {
                        tail--;
                    }

                    var closed = tail > from && this.Source[tail - 1] == '|';
                    for (var col = 0; col < cells.Count; col++)
                    {
                        var cell = (TableCell)cells[col];
                        var field = col < fields.Count ? fields[col] : (tail, tail);
                        var owner = new CanvasTableCell(grid, field.Item1, Math.Max(field.Item1, field.Item2), row, col, cells.IsHeader)
                        {
                            Alignment = col < table.ColumnDefinitions.Count ? table.ColumnDefinitions[col].Alignment : null
                        };
                        grid.Cells.Add(owner);
                        if (this.Snapshot.PipeCells.TryGetValue(cell, out var blocks))
                        {
                            var first = this.Parts.Count;
                            var syntax = new HtmlBlock(null) { Span = new(blocks.Start, blocks.End - 1) };
                            var fragment = new CanvasBlock(this, syntax, group, pipeCell: true);
                            this.AddHtml(blocks.Start, blocks.End, fragment, baseDepth: depth, pipe: blocks, pipeOwner: owner);
                            fragment.Finish(range: (blocks.Start, blocks.End));
                            if (this.Parts.Count > first)
                            {
                                this.AttachCellContent(owner, first, depth);
                                continue;
                            }
                        }

                        var part = new CanvasParagraph(owner.From, owner.To)
                        {
                            Cell = owner,
                            Depth = depth,
                            Prefix = col < fields.Count
                                ? ""
                                : (closed ? " " : " | ") + string.Concat(Enumerable.Repeat(" | ", col - fields.Count)),
                            Suffix = col >= fields.Count && closed ? " |" : "",
                            Alignment = owner.Alignment,
                        };
                        if (cell.FirstOrDefault() is LeafBlock { Inline: { } inlines })
                        {
                            this.Inlines(part, inlines, MarkdownStyle.Plain);
                        }

                        if (this.Editing)
                        {
                            this.AddTrailingSpaces(part, part.To);
                        }

                        owner.Content.Add(part);
                        this.Parts.Add(part);
                    }
                }

                grid.PartCount = this.Parts.Count - firstCellPart;
                break;
            case ListBlock list:
                var number = int.TryParse(list.OrderedStart, out var start) ? start : 1;
                var previousItemEnd = -1;
                foreach (var item in list.OfType<ListItemBlock>())
                {
                    if (this.Editing && previousItemEnd >= 0)
                    {
                        if (this._quoted is { } quoted)
                        {
                            this.AddQuotedEmptyParagraphs(previousItemEnd, this.LineStart(item.Span.Start), quoted);
                        }
                        else
                        {
                            this.AddEmptyParagraphs(previousItemEnd, this.LineStart(item.Span.Start), false);
                        }
                    }

                    var initial = this.Parts.Count;
                    var entry = new CanvasBlock(this, item, group);
                    var first = true;
                    var bullet = list.IsOrdered ? (number++) + "." : "\u2022";
                    if (item.Count != 0 && item[0] is ListBlock nested && nested.Span.Start > this.LineEnd(item.Span.Start))
                    {
                        // A child list still needs a visible, editable parent marker.
                        var end = this.LineEnd(item.Span.Start);
                        this.Parts.Add(
                            new(item.Span.Start, end)
                            {
                                Kind = CanvasParagraphKind.List, Depth = depth + 1, Marker = bullet, Insertion = end
                            });
                        first = false;
                    }

                    foreach (var child in item)
                    {
                        this.Visit(child, CanvasParagraphKind.List, depth + 1, first ? bullet : "", entry);
                        first = false;
                    }

                    if (this.Parts.Count == initial)
                    {
                        var end = this.LineEnd(item.Span.Start);
                        this.Parts.Add(
                            new(item.Span.Start, end)
                            {
                                Kind = CanvasParagraphKind.List, Depth = depth + 1, Marker = bullet, Insertion = end
                            });
                    }

                    for (var i = initial; i < this.Parts.Count; i++)
                    {
                        this.Parts[i].Item ??= item;
                    }

                    entry.Finish();
                    var itemEnd = Math.Clamp(item.Span.End + 1, item.Span.Start, this.Source.Length);
                    previousItemEnd = this.BlockLineEnd(item, item.Span.Start, itemEnd);
                }

                break;
            case QuoteBlock quote:
                var alert = quote as AlertBlock;
                var firstQuotePart = this.Parts.Count;
                var outerQuote = this._quoted;
                this._quoted = (alert is null ? CanvasParagraphKind.Quote : CanvasParagraphKind.Alert, depth + 1,
                    alert?.Kind.ToString() ?? "");
                var previousChildEnd = -1;
                foreach (var child in quote)
                {
                    var childStart = Math.Clamp(child.Span.Start, from, to);
                    // Blank paragraphs before a heading come from AddEmptyParagraphsBeforeHeading.
                    if (this.Editing && previousChildEnd >= 0 && child is not HeadingBlock)
                    {
                        this.AddQuotedEmptyParagraphs(previousChildEnd, this.LineStart(childStart), this._quoted.Value);
                    }

                    previousChildEnd = this.BlockLineEnd(child, childStart, Math.Clamp(child.Span.End + 1, childStart, to));
                    if (alert is not null && child is ParagraphBlock { Inline.FirstChild: null })
                    {
                        continue;
                    }

                    this.Visit(child, this._quoted.Value.Kind, depth + 1, alert?.Kind.ToString() ?? "", group);
                }

                this._quoted = outerQuote;
                if (this.Editing)
                {
                    var end = this.BlockLineEnd(quote, from, to);
                    var line = this.LineStart(end);
                    var lastLine = this.Source.AsSpan(line, end - line).TrimEnd();
                    var empty = this.Parts.Count == firstQuotePart;
                    if (empty || this.Parts[^1].To <= line && !lastLine.IsEmpty && lastLine[^1] == '>' && lastLine.Trim(" >\t").IsEmpty)
                    {
                        var prefix = alert is not null && lastLine.Contains(']')
                            ?
                            this.Newline + this.ContinuationPrefix(quote, from + 1) + " "
                            : end > 0 && this.Source[end - 1] == '>'
                                ? " "
                                : "";
                        this.Parts.Add(
                            new(empty ? from : line, to)
                            {
                                Kind = alert is null ? CanvasParagraphKind.Quote : CanvasParagraphKind.Alert,
                                Depth = depth + 1,
                                Marker = alert?.Kind.ToString() ?? "",
                                Insertion = end,
                                Prefix = prefix
                            });
                    }
                }

                break;
            case Markdig.Extensions.Yaml.YamlFrontMatterBlock metadata:
                if (MarkdownFrontMatter.Mapping(metadata) is { Fields.Count: > 0 } mapping)
                {
                    AddMetadataTable(mapping, this.Parts, this.Source, from, to);
                }
                else
                {
                    this.AddRaw(from, to);
                }

                break;
            case CodeBlock code:
                this.AddCodeBlock(code, from, to, depth);
                break;
            case LeafBlock { Inline: { } inline }:
                var heading = block as HeadingBlock;
                var leaf = new CanvasParagraph(from, to)
                {
                    Kind = heading is null ? kind : CanvasParagraphKind.Heading,
                    Heading = heading?.Level ?? 0,
                    Depth = depth,
                    Marker = marker,
                };
                if (heading is { IsSetext: false })
                {
                    var markerEnd = from;
                    while (markerEnd < this.Source.Length && this.Source[markerEnd] == '#')
                    {
                        markerEnd++;
                    }

                    leaf.Insertion = markerEnd < this.Source.Length && this.Source[markerEnd] is ' ' or '\t' ? markerEnd + 1 : markerEnd;
                }

                if (this.Editing && block is ParagraphBlock && block.Parent is MarkdownDocument)
                {
                    var lineStart = this.LineStart(from);
                    leaf.Add(this.Source[lineStart..from], lineStart, from, MarkdownStyle.Plain);
                }

                this.Inlines(leaf, inline, MarkdownStyle.Plain);
                if (this.Editing && (leaf.Runs.Count > 0 || heading is not null))
                {
                    this.AddTrailingSpaces(leaf, this.LineEnd(leaf.Runs.Count > 0 ? leaf.Runs[^1].To : leaf.Insertion));
                }

                this.Parts.Add(leaf);
                break;
            case ThematicBreakBlock:
                var rule = new CanvasParagraph(from, to) { Kind = CanvasParagraphKind.Rule };
                rule.Add("\uFFFC", from, to, MarkdownStyle.Layout);
                this.Parts.Add(rule);
                break;
            case LinkReferenceDefinitionGroup:
            case LinkReferenceDefinition:
                break;
            default:
                this.AddRaw(from, to);
                break;
        }

        group.Finish();
        if (this.Snapshot.Registry?.CanMatch(block) == true
            && group.First <= group.Last
            && this.Snapshot.Describe(block) is { Extension: not null } node)
        {
            this.HasBlockPreviews = true;
            group.Preview = new(node, group);
            (this.Parts[group.First].Previews ??= []).Insert(0, group.Preview);
        }
    }

    private void AddEmptyParagraphsBeforeHeading(Block heading, CanvasBlock parent, CanvasParagraphKind kind, int depth, string marker)
    {
        var until = heading.Span.Start;
        var line = this.LineStart(until);
        var floor = this.LineStart(parent.Syntax.Span.Start);
        var first = this.Parts.Count;
        while (PreviousBlank(ref line, out _) && PreviousBlank(ref line, out var insertion))
        {
            // Between siblings, one blank line separates the new paragraph from the preceding block.
            var before = line;
            if (parent.First < first && !PreviousBlank(ref before, out _))
            {
                break;
            }

            this.Parts.Add(
                new(insertion, insertion)
                {
                    Kind = kind,
                    Depth = depth,
                    Marker = kind == CanvasParagraphKind.List ? "" : marker,
                    BlankParagraphRange = new(insertion, until),
                });
            until = insertion;
        }

        if (this.Parts.Count > first)
        {
            this.Parts.Reverse(first, this.Parts.Count - first);
            if (kind == CanvasParagraphKind.List)
            {
                this.Parts[first].Marker = marker;
            }
        }

        bool PreviousBlank(ref int cursor, out int end)
        {
            end = cursor;
            if (cursor <= floor)
            {
                return false;
            }

            end = this.PreviousLineEnd(cursor);
            cursor = this.LineStart(end);
            return this.Source.AsSpan(cursor, end - cursor).Trim(" \t>").IsEmpty
                   || cursor == floor && this.ContinuationPrefix(heading, end).AsSpan().Trim(" \t>").IsEmpty;
        }
    }

    private void AddTrailingSpaces(CanvasParagraph part, int limit)
    {
        var from = part.Runs.Count == 0 ? part.Insertion : part.Runs[^1].To;
        foreach (var group in part.Markup)
        {
            from = Math.Max(from, group.To);
        }

        if (from < limit && this.Source.AsSpan(from, limit - from).IndexOfAnyExcept(' ', '\t') < 0)
        {
            part.Add(this.Source[from..limit], from, limit, MarkdownStyle.Plain);
        }
    }

    private void AddRaw(int from, int to)
    {
        var part = new CanvasParagraph(from, to) { Kind = CanvasParagraphKind.Source };
        part.Add(this.Source[from..to], from, to, MarkdownStyle.LiteralSource);
        this.Parts.Add(part);
    }

    internal int LineEnd(int start)
    {
        var next = this.Source.AsSpan(start).IndexOfAny('\r', '\n');
        return next < 0 ? this.Source.Length : start + next;
    }

    internal string ContinuationPrefix(Block syntax, int until)
    {
        return MarkdownBlockFormat.ContinuationPrefix(this.Source, syntax, this.LineStart(until), until);
    }

    private List<(int, int)> TableFields(TableRow row)
    {
        var start = Math.Clamp(row.Span.Start, 0, this.Source.Length);
        var end = start;
        while (end < this.Source.Length && this.Source[end] is not ('\r' or '\n'))
        {
            end++;
        }

        var result = new List<(int, int)>();
        var left = start;
        var slashes = 0;
        for (var at = start; at <= end; at++)
        {
            if (at == end || this.Source[at] == '|' && slashes % 2 == 0)
            {
                if (!(at < end && left == start && this.Source.AsSpan(left, at - left).Trim().IsEmpty)
                    && !(at == end && left > start && this.Source.AsSpan(left, at - left).Trim().IsEmpty && this.Source[left - 1] == '|'))
                {
                    var a = left;
                    var b = at;
                    while (a < b && this.Source[a] is ' ' or '\t')
                    {
                        a++;
                    }

                    if (this.Editing)
                    {
                        if (b > left && this.Source[b - 1] is ' ' or '\t')
                        {
                            b--;
                        }

                        if (a > b || a == at)
                        {
                            a = Math.Min(b, left + 1);
                        }
                    }
                    else
                    {
                        while (b > a && this.Source[b - 1] is ' ' or '\t')
                        {
                            b--;
                        }
                    }

                    result.Add((a, b));
                }

                left = at + 1;
            }

            slashes = at < end && this.Source[at] == '\\' ? slashes + 1 : 0;
        }

        return result;
    }

    private void Inlines(CanvasParagraph part, IEnumerable<Inline> container, MarkdownStyle style, int sourceOffset = 0)
    {
        var inherited = style;
        var tags = new List<(string Name, int Start, int Source, int OpenEnd, MarkdownStyle Style, string? Address)>();
        foreach (var node in container)
        {
            var from = Math.Clamp(sourceOffset + node.Span.Start, 0, this.Source.Length);
            var to = Math.Clamp(sourceOffset + node.Span.End + 1, from, this.Source.Length);
            if (part.Table is not null)
            {
                from = Math.Clamp(from, part.From, part.To);
                to = Math.Clamp(to, from, part.To);
            }

            var first = part.Length;
            var firstRun = part.Runs.Count;
            if (node is HtmlInline { Tag: { } tag } html && tag.Length >= 3)
            {
                if (tag.StartsWith("<!--", StringComparison.Ordinal))
                {
                    continue;
                }

                var closing = tag.StartsWith("</", StringComparison.Ordinal);
                var name = MarkdownInlineHtml.Name(tag);
                if (IsInline(name))
                {
                    if (name == "br")
                    {
                        part.Add("\n", from, to, style);
                    }
                    else if (name == "img" && !closing)
                    {
                        part.Add("\uFFFC", from, to, style, MarkdownImageSource.FromInline(html));
                    }
                    else if (closing)
                    {
                        var index = tags.FindLastIndex(t => t.Name == name);
                        if (index >= 0)
                        {
                            var open = tags[index];
                            part.AddMarkup(new(open.Start, part.Length, open.Source, to, open.Address, open.OpenEnd, from));
                            tags.RemoveRange(index, tags.Count - index);
                            style = tags.Aggregate(inherited, (flags, t) => MarkdownInlineHtml.Combine(flags, t.Style));
                        }
                    }
                    else if (!tag.EndsWith("/>", StringComparison.Ordinal) && name != "source")
                    {
                        var address = name == "a" ? Attr(HtmlAgilityPack.HtmlNode.CreateNode(tag), "href") : null;
                        var added = MarkdownInlineHtml.Style(name);
                        tags.Add((name, first, from, to, added, address));
                        style = MarkdownInlineHtml.Combine(style, added);
                    }

                    continue;
                }
            }

            var destination = node switch
            {
                LinkInline { IsImage: false } link => link.Url,
                AutolinkInline auto => auto.IsEmail ? "mailto:" + auto.Url : auto.Url,
                _ => null,
            };
            if (destination is { Length: > 0 }
                && this.Snapshot.Registry is { LinkTokenPatterns.Count: > 0 }
                && !style.HasFlag(MarkdownStyle.LinkLabel)
                && this.Snapshot.MatchLinkToken(node, destination) is { } badge)
            {
                part.AddToken(badge, from, to, style, destination, (node as LinkInline)?.Title);
                continue;
            }

            switch (node)
            {
                case FootnoteLink { IsBackLink: false } reference:
                    part.Add(
                        reference.Footnote.Order.ToString(CultureInfo.InvariantCulture), from, to,
                        MarkdownInlineHtml.Combine(style, MarkdownStyle.Superscript) | MarkdownStyle.LinkLabel, footnote: reference);
                    part.AddMarkup(new(first, part.Length, from, to));
                    break;
                case FootnoteLink:
                    break;
                case LinkInline { IsImage: true } image:
                    part.Add("\uFFFC", from, to, style, MarkdownImageSource.FromMarkdown(image));
                    break;
                case LinkInline { IsAutoLink: true } autoLink:
                    part.Add(this.Source[from..to], from, to, style | MarkdownStyle.LinkLabel);
                    break;
                case LinkInline link:
                    this.Inlines(part, link, style | MarkdownStyle.LinkLabel, sourceOffset);
                    break;
                case EmphasisInline emphasis:
                    var before = part.Runs.Count;
                    this.Inlines(part, emphasis, style | MarkdownSyntax.EmphasisStyle(emphasis), sourceOffset);
                    if (emphasis.DelimiterChar == '^' && style.HasFlag(MarkdownStyle.Superscript))
                    {
                        for (var i = before; i < part.Runs.Count; i++)
                        {
                            part.Runs[i] = part.Runs[i] with { ScriptDepth = part.Runs[i].ScriptDepth + 1 };
                        }
                    }

                    break;
                case DelimiterInline delimiter:
                    var punctuation = delimiter.ToLiteral();
                    part.Add(punctuation, from, Math.Min(to, from + punctuation.Length), style);
                    this.Inlines(part, delimiter, style, sourceOffset);
                    break;
                case EmojiInline emoji:
                    part.Add(emoji.Content.ToString(), from, to, style, emoji: emoji);
                    break;
                case MarkdownMathInline math:
                    part.Add(this.Source[from..to], from, to, style | MarkdownStyle.LiteralSource, math: math);
                    break;
                case MarkdownTokenInline token:
                    part.AddToken(token.Token, from, to, style);
                    break;
                case LiteralInline literal:
                    var value = literal.Content.ToString();
                    if (node.PreviousSibling is TaskList)
                    {
                        var trimmed = value.TrimStart(' ', '\t');
                        from += value.Length - trimmed.Length;
                        value = trimmed;
                    }

                    from = Math.Min(from, to);
                    var actual = this.Source.AsSpan(from, to - from);
                    if (actual.Length != value.Length && actual.Trim().SequenceEqual(value.AsSpan()))
                    {
                        var offset = actual.IndexOf(value.AsSpan(), StringComparison.Ordinal);
                        from += Math.Max(0, offset);
                        to = from + value.Length;
                    }

                    if (value.Length > 0
                        && to - from == value.Length + 1
                        && this.Source[from] == '\\'
                        && this.Source.AsSpan(from + 1, value.Length).SequenceEqual(value))
                    {
                        part.Add(value[..1], from, from + 2, style);
                        if (value[0] == ':' || value[0] == '{' && this.Snapshot.Registry?.Tokens.Count > 0
                            || value[0] == '$' && this.Snapshot.Registry?.MathRenderer is not null)
                        {
                            part.AddMarkup(new(first, first + 1, from, from + 2));
                        }

                        part.Add(value[1..], from + 2, to, style);
                    }
                    else
                    {
                        part.Add(value, from, to, style);
                    }

                    break;
                case CodeInline code:
                    this.AddCodeText(part, code.Content, from + code.DelimiterCount, to - code.DelimiterCount, style | MarkdownStyle.Code);
                    break;
                case AutolinkInline auto:
                    part.Add(auto.Url, from + 1, Math.Max(from + 1, to - 1), style | MarkdownStyle.LinkLabel);
                    break;
                case HtmlEntityInline entity:
                    part.Add(entity.Transcoded.ToString().ReplaceLineEndings(" "), from, to, style);
                    break;
                case LineBreakInline line:
                    part.Add(line.IsHard ? "\n" : " ", from, to, style);
                    break;
                case TaskList task:
                    part.TaskOffset = from + 1;
                    part.Insertion = MarkdownTaskListParser.LabelStart(this.Source, to);
                    part.Marker = task.Checked ? "\u2611" : "\u2610";
                    break;
                default:
                    part.Add(this.Source[from..to], from, to, style | MarkdownStyle.LiteralSource);
                    break;
            }

            if ((node is ContainerInline or CodeInline or AutolinkInline or EmojiInline) && part.Length > first)
            {
                var (openEnd, closeStart) = node switch
                {
                    EmphasisInline { DelimiterChar: '^', FirstChild: { } firstScript, LastChild: { } lastScript } => (
                        sourceOffset + firstScript.Span.Start, sourceOffset + lastScript.Span.End + 1),
                    EmphasisInline e => (from + e.DelimiterCount, to - e.DelimiterCount),
                    LinkInline { IsAutoLink: false, FirstChild: { } a, LastChild: { } b } => (sourceOffset + a.Span.Start,
                        sourceOffset + b.Span.End + 1),
                    CodeInline => (part.Runs[firstRun].From, part.Runs[^1].To),
                    _ => (-1, -1),
                };
                part.AddMarkup(
                    new(
                        first, part.Length, from, to, destination, openEnd, closeStart,
                        node is LinkInline { Reference: { } reference } ? reference.Label : null, node is CodeInline,
                        Title: (node as LinkInline)?.Title));
            }
        }
    }

    private void AddCodeText(CanvasParagraph part, string text, int from, int to, MarkdownStyle style)
    {
        var source = this.Source;
        if (from < to
            && source[from] is (' ' or '\r' or '\n')
            && source[to - 1] is (' ' or '\r' or '\n')
            && text.AsSpan().IndexOfAnyExcept(' ') >= 0)
        {
            from += source.AsSpan(from, to - from).StartsWith("\r\n") ? 2 : 1;
            to -= source.AsSpan(from, to - from).EndsWith("\r\n") ? 2 : 1;
        }

        var start = from;
        var chunk = 0;
        for (var i = 0; i < text.Length && from < to; i++, from++)
        {
            // GFM table escapes and CRLF each occupy two source characters for one glyph.
            if (from + 1 >= to
                || !(part.Table is not null && text[i] == '|' && source[from] == '\\' && source[from + 1] == '|'
                     || source[from] == '\r' && source[from + 1] == '\n'))
            {
                continue;
            }

            part.Add(text[chunk..i], start, from, style);
            part.Add(text.Substring(i, 1), from, from + 2, style);
            from++;
            start = from + 1;
            chunk = i + 1;
        }

        part.Add(text[chunk..], start, to, style);
    }
}
