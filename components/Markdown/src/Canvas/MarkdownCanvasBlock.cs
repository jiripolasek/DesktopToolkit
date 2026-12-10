// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Extensions.Alerts;
using Markdig.Extensions.Tables;
using Markdig.Syntax;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed class CanvasBlock(
    MarkdownCanvasDocument document,
    Block syntax,
    CanvasBlock? parent,
    CanvasHtmlTag? wrapper = null,
    bool pipeCell = false)
{
    private CanvasBlock[]? _scopes;

    internal MarkdownCanvasDocument Document => document;

    internal Block Syntax => syntax;

    internal CanvasHtmlTag? HtmlTag { get; set; }

    internal CanvasHtmlTag? BodyTag => wrapper ?? this.HtmlTag;

    internal CanvasParagraph? Summary { get; set; }

    internal CanvasBlockPreview? Preview { get; set; }

    internal bool InitiallyOpen { get; set; }

    internal bool Expanded => this.HtmlTag is { } tag && document.DetailsState.IsExpanded(tag, this.InitiallyOpen);

    internal string SummaryLabel
    {
        get
        {
            var label = this.Summary is { Text.Length: > 0 } title ? title.AccessibleText : "";
            return string.IsNullOrWhiteSpace(label) ? WinUIResourceStrings.Get("Details") : label;
        }
    }

    internal long? HtmlOrdinal { get; set; }

    internal List<CanvasDefinitionField>? DefinitionFields { get; init; }

    internal string? Wrapper => this.BodyTag?.Name ?? (this.DefinitionFields is null ? null : "definition-entry");

    internal CanvasBlock? Parent => parent;

    internal bool IsPipeCellContent { get; } = pipeCell || parent?.IsPipeCellContent == true;

    internal List<CanvasBlock> Children { get; } = [];

    internal List<CanvasBlock> Siblings => parent?.Children ?? document.Blocks;

    internal int Index { get; private set; }

    internal int First { get; } = document.Parts.Count;

    internal int Last { get; private set; }

    internal CanvasSelection Selection => new(document.Parts[this.First].Start, document.Parts[this.Last].End);

    internal int From { get; private set; }

    internal int To { get; private set; }

    internal bool IsList => syntax is ListBlock || this.Wrapper is "ul" or "ol";

    internal bool IsItem => syntax is ListItemBlock || this.Wrapper == "li";

    internal bool AcceptsMarkdown => !this.IsPipeCellContent
                                     && this.DefinitionFields is null
                                     && (syntax is ExtensionContainer or QuoteBlock or ListItemBlock
                                             or Markdig.Extensions.Footnotes.Footnote
                                         || this.Wrapper is "div" or "section" or "article" or "blockquote" or "li"
                                         || this.Summary is not null && this.Expanded);

    internal bool IsTable => syntax is Table
                             || this.HtmlTag?.Name == "table"
                             || syntax is HtmlBlock
                             && document.Parts[this.First].TableRoot is { } table
                             && table == document.Parts[this.Last].TableRoot
                             && table.SourceStart >= this.From
                             && table.SourceEnd <= this.To
                             && document.Source.AsSpan(this.From, table.SourceStart - this.From).Trim().IsEmpty
                             && document.Source.AsSpan(table.SourceEnd, this.To - table.SourceEnd).Trim().IsEmpty;

    internal CanvasTable? Table => this.IsTable ? document.TableAt(this.HtmlTag?.From ?? syntax.Span.Start) : null;

    internal string Name => this.Preview?.Block is { Kind: MarkdownBlockKind.Custom } custom
        ?
        custom is { IsContainer: true, ExtensionContent: { Length: > 0 and <= 80 } title } ? title : custom.ExtensionId!
        : syntax is HeadingBlock heading
            ? WinUIResourceStrings.FormatDefault("HeadingFormat", heading.Level)
            : WinUIResourceStrings.Get(
                syntax switch
                {
                    _ when this.Summary is not null => "Details",
                    _ when this.DefinitionFields is not null => "DefinitionEntry",
                    _ when this.HtmlTag?.Name == "dl" || syntax is Markdig.Extensions.DefinitionLists.DefinitionList => "DefinitionList",
                    ListItemBlock => "ListItem",
                    ListBlock list => list.IsOrdered ? "Numbered" : "Bullets",
                    HtmlBlock when this.HtmlTag?.Name == "li" => "ListItem",
                    HtmlBlock when this.HtmlTag?.Name == "ul" => "Bullets",
                    HtmlBlock when this.HtmlTag?.Name == "ol" => "Numbered",
                    AlertBlock => "AlertBlock",
                    QuoteBlock => "Quote",
                    CodeBlock => "CodeBlock",
                    ThematicBreakBlock => "HorizontalRule",
                    Markdig.Extensions.Footnotes.Footnote => "Footnote",
                    _ when this.IsTable => "Table",
                    HtmlBlock when wrapper?.Name == "div" => "HtmlDiv",
                    HtmlBlock => "HtmlBlock",
                    _ => "Paragraph",
                });

    internal IReadOnlyList<CanvasBlock> Scopes
    {
        get
        {
            if (this._scopes is null)
            {
                var scopes = new List<CanvasBlock>();
                for (var group = this; group is not null; group = group.Parent)
                {
                    if (group.IsPipeCellContent || group.Parent?.DefinitionFields is not null)
                    {
                        continue;
                    }

                    if (group.Preview is not null)
                    {
                        scopes.Add(group);
                        continue;
                    }

                    if (group.Index == 0
                        && group.Syntax is ParagraphBlock
                        && (group.Parent?.Syntax is ListItemBlock || group.Parent?.HtmlTag?.Name == "li"))
                    {
                        continue;
                    }

                    if (group.Parent is null
                        || group.Parent.AcceptsMarkdown
                        || group.Siblings.Count > 1
                        || group.IsTable
                        || group.Syntax is ListItemBlock
                        || group.HtmlTag?.Name == "li")
                    {
                        scopes.Add(group);
                    }
                }

                scopes.Reverse();
                this._scopes = scopes.ToArray();
            }

            return this._scopes;
        }
    }

    internal void Finish(Block? closing = null, (int From, int To)? range = null)
    {
        this.Last = document.Parts.Count - 1;
        if (this.Last < this.First)
        {
            return;
        }

        var start = Math.Clamp(syntax.Span.Start, 0, document.Source.Length);
        this.From = parent is null || parent.Wrapper is not null ? document.LineStart(start) : start;
        if (parent?.Syntax is AlertBlock alert
            && syntax is ParagraphBlock { Inline: { } body }
            && start < body.Span.Start
            && document.LineStart(start) == document.LineStart(alert.Span.Start)
            && body.Span.Start > document.LineEnd(start))
        {
            this.From = body.Span.Start;
        }

        // The ordered marker belongs to its slot, including a non-default starting number.
        if (syntax is ListItemBlock { Parent: ListBlock { IsOrdered: true } })
        {
            while (this.From < document.Source.Length && char.IsAsciiDigit(document.Source[this.From]))
            {
                this.From++;
            }
        }

        var end = Math.Clamp((closing ?? syntax).Span.End + 1, start, document.Source.Length);
        while (end > start && document.Source[end - 1] is '\r' or '\n')
        {
            end--;
        }

        this.To = document.LineEnd(end);
        if (this.HtmlTag is { } element)
        {
            this.From = element.From;
            this.To = element.To;
        }

        if (range is { } bounds)
        {
            this.From = bounds.From;
            this.To = bounds.To;
        }

        this.Index = this.Siblings.Count;
        this.Siblings.Add(this);
        for (var i = this.First; i <= this.Last; i++)
        {
            document.Parts[i].Block ??= this;
        }
    }
}
