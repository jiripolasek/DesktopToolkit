// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using HtmlAgilityPack;
using Markdig.Extensions.DefinitionLists;
using Markdig.Syntax;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed record CanvasDefinitionField(CanvasBlock Entry, bool Term, int From, int To, CanvasHtmlTag? Tag = null)
{
    internal const string EmptyInline = "<span></span>";
    internal const string EmptyLink = "[]()";

    internal CanvasParagraphKind Kind => this.Term ? CanvasParagraphKind.DefinitionTerm : CanvasParagraphKind.DefinitionDescription;

    internal bool Html => this.Entry.Parent?.HtmlTag?.Name == "dl";

    internal static int EmptyLength(ReadOnlySpan<char> source)
    {
        return source.StartsWith(EmptyInline) ? EmptyInline.Length : source.StartsWith(EmptyLink) ? EmptyLink.Length : 0;
    }
}

internal sealed partial class MarkdownCanvasDocument
{
    private void AddMarkdownDefinitions(DefinitionList list, CanvasBlock parent, int depth)
    {
        CanvasBlock? entry = null;
        foreach (var item in list.OfType<DefinitionItem>())
        {
            if (entry is null || item.FirstOrDefault() is DefinitionTerm)
            {
                Finish();
                entry = new(this, item, parent) { DefinitionFields = [] };
            }

            foreach (var term in item.OfType<DefinitionTerm>())
            {
                var start = term.Inline?.FirstChild?.Span.Start ?? term.Span.Start;
                var field = new CanvasDefinitionField(entry, true, start, this.LineEnd(start));
                entry.DefinitionFields!.Add(field);
                this.AddDefinitionParagraph(term, field, start, field.To, depth);
            }

            // The first item's span includes its terms. Its Line points to the actual definition marker.
            var lineStart = this.Snapshot.SyntaxTree!.LineStartIndexes![item.Line];
            var markerOffset = this.Source.AsSpan(lineStart, this.LineEnd(lineStart) - lineStart).IndexOfAny(':', '~');
            var marker = markerOffset >= 0 ? lineStart + markerOffset : item.Span.Start;
            var end = this.LineEnd(Math.Clamp(item.Span.End + 1, marker, this.Source.Length));
            var description = new CanvasDefinitionField(entry, false, marker, end);
            entry.DefinitionFields!.Add(description);
            var first = this.Parts.Count;
            foreach (var block in item)
            {
                if (block is DefinitionTerm or BlankLineBlock)
                {
                    continue;
                }

                if (block is ParagraphBlock paragraph)
                {
                    var start = paragraph.Inline?.FirstChild?.Span.Start ?? paragraph.Span.Start;
                    this.AddDefinitionParagraph(paragraph, description, start, this.LineEnd(paragraph.Span.End + 1), depth + 1);
                }
                else
                {
                    var before = this.Parts.Count;
                    this.Visit(block, depth: depth + 1, parent: entry);
                    for (var i = before; i < this.Parts.Count; i++)
                    {
                        var part = this.Parts[i];
                        part.Definition ??= description;
                        if (block is HtmlBlock && part.Kind == CanvasParagraphKind.Paragraph && part.Table is null)
                        {
                            part.Kind = description.Kind;
                        }
                    }
                }
            }

            if (this.Parts.Count == first)
            {
                var insertion = this.LineEnd(marker);
                this.Parts.Add(new(insertion, insertion) { Kind = description.Kind, Definition = description, Depth = depth + 1 });
            }
        }

        Finish();

        void Finish()
        {
            if (entry?.DefinitionFields is { Count: > 0 } fields)
            {
                entry.Finish(range: (fields[0].From, fields[^1].To));
            }
        }
    }

    private void AddDefinitionParagraph(LeafBlock leaf, CanvasDefinitionField field, int start, int end, int depth)
    {
        var part = new CanvasParagraph(start, end) { Kind = field.Kind, Definition = field, Depth = depth };
        if (leaf.Inline is { } inlines)
        {
            this.Inlines(part, inlines, MarkdownStyle.Plain);
        }

        if (this.Editing && part.Length > 0)
        {
            this.AddTrailingSpaces(part, end);
        }

        this.Parts.Add(part);
    }

    private void AddHtmlDefinitions(
        HtmlNode node,
        int offset,
        int limit,
        CanvasBlock parent,
        int depth,
        bool whole,
        Block[] markdown,
        Action<CanvasParagraph, HtmlNode, MarkdownStyle> inline,
        Action<HtmlNode, CanvasBlock, int> visit)
    {
        var tag = CanvasHtmlTag.Read(node, offset, limit, this.Source);
        var list = whole ? parent : new CanvasBlock(this, parent.Syntax, parent);
        list.HtmlTag = tag;
        Entries(node, tag, null);
        if (list.First == this.Parts.Count && tag.CloseStart < tag.To)
        {
            var entry = NewEntry(null);
            var empty = new CanvasDefinitionField(entry, true, tag.OpenEnd, tag.OpenEnd);
            entry.DefinitionFields!.Add(empty);
            this.Parts.Add(
                new(tag.OpenEnd, tag.OpenEnd)
                {
                    Kind = empty.Kind,
                    Definition = empty,
                    IsHtml = true,
                    Depth = depth,
                    Prefix = "<dt>",
                    Suffix = "</dt><dd></dd>"
                });
            entry.Finish(range: (tag.OpenEnd, tag.OpenEnd));
        }

        if (!whole)
        {
            list.Finish();
        }

        CanvasBlock NewEntry(CanvasHtmlTag? wrapper)
        {
            return new(this, list.Syntax, list) { HtmlTag = wrapper, DefinitionFields = [] };
        }

        void Entries(HtmlNode container, CanvasHtmlTag bounds, CanvasHtmlTag? wrapper)
        {
            CanvasBlock? entry = null;
            foreach (var child in container.ChildNodes)
            {
                if (child.NodeType == HtmlNodeType.Comment
                    || child.NodeType == HtmlNodeType.Text && string.IsNullOrWhiteSpace(child.InnerText))
                {
                    continue;
                }

                if (child.Name is not ("dt" or "dd"))
                {
                    Finish();
                    if (child.Name == "div")
                    {
                        var div = CanvasHtmlTag.Read(child, offset, bounds.CloseStart, this.Source);
                        Entries(child, div, div);
                    }
                    else
                    {
                        visit(child, list, depth);
                    }

                    continue;
                }

                var term = child.Name == "dt";
                if (term && wrapper is null && entry?.DefinitionFields?.LastOrDefault()?.Term == false)
                {
                    Finish();
                }

                entry ??= NewEntry(wrapper);
                var element = CanvasHtmlTag.Read(child, offset, bounds.CloseStart, this.Source);
                var field = new CanvasDefinitionField(entry, term, element.From, element.To, element);
                entry.DefinitionFields!.Add(field);
                this.AddHtmlField(child, element, offset, entry, depth + (term ? 0 : 1), "", field, markdown, inline, visit);
            }

            Finish();

            void Finish()
            {
                if (entry?.DefinitionFields is { Count: > 0 } fields)
                {
                    entry.Finish(range: (wrapper?.From ?? fields[0].From, wrapper?.To ?? fields[^1].To));
                }

                entry = null;
            }
        }
    }
}
