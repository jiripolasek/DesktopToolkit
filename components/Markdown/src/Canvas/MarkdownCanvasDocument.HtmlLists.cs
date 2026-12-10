// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using HtmlAgilityPack;
using Markdig.Syntax;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasDocument
{
    private void AddHtmlList(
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
        var ordered = node.Name == "ol";
        var reversed = node.Attributes.Contains("reversed");
        long number = int.TryParse(Attr(node, "start"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var start) ? start :
            reversed ? node.ChildNodes.Count(n => n.Name == "li") : 1;
        foreach (var child in node.ChildNodes)
        {
            if (child.Name != "li")
            {
                visit(child, list, depth);
                continue;
            }

            var itemTag = CanvasHtmlTag.Read(child, offset, tag.CloseStart, this.Source);
            var item = new CanvasBlock(this, list.Syntax, list) { HtmlTag = itemTag };
            if (int.TryParse(Attr(child, "value"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            {
                number = value;
            }

            if (ordered)
            {
                item.HtmlOrdinal = number;
            }

            var marker = ordered ? MarkdownHtmlList.Marker(number, child.GetAttributeValue("type", Attr(node, "type"))) :
                depth == 1 ? "\u2022" :
                depth == 2 ? "\u25E6" : "\u25AA";
            number += reversed ? -1 : 1;
            this.AddHtmlField(child, itemTag, offset, item, depth, marker, null, markdown, inline, visit);
            item.Finish();
        }

        if (this.Parts.Count == list.First && tag.CloseStart < tag.To)
        {
            this.Parts.Add(
                new(tag.OpenEnd, tag.CloseStart)
                {
                    Kind = CanvasParagraphKind.List,
                    Marker = !this.Editing ? "" : ordered ? MarkdownHtmlList.Marker(number, Attr(node, "type")) : "\u2022",
                    Depth = depth,
                    IsHtml = true,
                    Prefix = "<li>",
                    Suffix = "</li>",
                });
        }

        if (!whole)
        {
            list.Finish();
        }
    }

    private void AddHtmlField(
        HtmlNode child,
        CanvasHtmlTag itemTag,
        int offset,
        CanvasBlock item,
        int depth,
        string marker,
        CanvasDefinitionField? definition,
        Block[] markdown,
        Action<CanvasParagraph, HtmlNode, MarkdownStyle> inline,
        Action<HtmlNode, CanvasBlock, int> visit)
    {
        var first = this.Parts.Count;
        var kind = definition?.Kind ?? CanvasParagraphKind.List;
        AddFlow(child, itemTag, []);
        if (definition is not null)
        {
            for (var i = first; i < this.Parts.Count; i++)
            {
                this.Parts[i].Definition ??= definition;
            }
        }

        void AddFlow(HtmlNode container, CanvasHtmlTag bounds, CanvasHtmlTag[] wrappers)
        {
            CanvasParagraph? part = null;
            var initialCount = this.Parts.Count;
            foreach (var field in container.ChildNodes)
            {
                if (field.NodeType == HtmlNodeType.Comment)
                {
                    continue;
                }

                if (field.Name is "ul" or "ol")
                {
                    Flush();
                    if (definition is null && this.Parts.Count == first)
                    {
                        Empty(itemTag.OpenEnd);
                    }

                    this.AddHtmlList(field, offset, bounds.CloseStart, item, depth + 1, false, markdown, inline, visit);
                }
                else if (field.Name is "p" or "div" or "section" or "article")
                {
                    Flush();
                    var nested = CanvasHtmlTag.Read(field, offset, bounds.CloseStart, this.Source);
                    AddFlow(field, nested, [.. wrappers, nested]);
                }
                else if (IsBlock(field.Name))
                {
                    Flush();
                    if (definition is null && this.Parts.Count == first)
                    {
                        Empty(itemTag.OpenEnd);
                    }

                    visit(field, item, depth);
                }
                else
                {
                    if (part is null && field.NodeType == HtmlNodeType.Text && string.IsNullOrWhiteSpace(field.InnerText))
                    {
                        continue;
                    }

                    var from = Math.Clamp(offset + field.OuterStartIndex, bounds.OpenEnd, bounds.CloseStart);
                    if (field.NodeType == HtmlNodeType.Text && markdown.Length > 0)
                    {
                        var end = Math.Clamp(from + field.OriginalOuterLength, from, bounds.CloseStart);
                        var at = from;
                        foreach (var embedded in markdown.Where(b => b.Span.Start >= from && b.Span.End < end))
                        {
                            Literal(at, embedded.Span.Start);
                            Flush();
                            if (embedded is not ParagraphBlock && definition is null && this.Parts.Count == first)
                            {
                                Empty(itemTag.OpenEnd);
                            }

                            this.Visit(embedded, kind, depth, this.Parts.Count == first ? marker : "", item);
                            if (embedded is ParagraphBlock && this.Parts.Count > item.First)
                            {
                                this.Parts[^1].HtmlItem = definition is null ? item : null;
                                this.Parts[^1].HtmlItemContainers = wrappers;
                            }

                            at = embedded.Span.End + 1;
                        }

                        if (at > from)
                        {
                            Literal(at, end);
                            continue;
                        }
                    }

                    part ??= New(from, bounds.CloseStart);
                    inline(part, field, MarkdownStyle.Plain);
                }
            }

            Flush();
            if (this.Parts.Count == initialCount)
            {
                Empty(bounds.OpenEnd);
            }

            this.TrackHtmlBlock(bounds, initialCount, this.Alignment(Attr(container, "align")));

            CanvasParagraph New(int from, int to)
            {
                return new(from, to)
                {
                    Insertion = from,
                    IsHtml = true,
                    Kind = kind,
                    Depth = depth,
                    HtmlItem = definition is null ? item : null,
                    Definition = definition,
                    HtmlItemContainers = wrappers,
                    Marker = this.Parts.Count == first ? marker : "",
                };
            }

            void Empty(int at)
            {
                this.Parts.Add(New(at, at));
            }

            void Literal(int from, int to)
            {
                if (this.Source.AsSpan(from, to - from).Trim().IsEmpty)
                {
                    return;
                }

                part ??= New(from, bounds.CloseStart);
                this.AddHtmlText(part, from, to, MarkdownStyle.Plain, false);
            }

            void Flush()
            {
                if (part is { Length: > 0 })
                {
                    this.Parts.Add(part);
                }

                part = null;
            }
        }
    }
}
