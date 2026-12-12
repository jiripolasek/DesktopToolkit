// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using HtmlAgilityPack;
using Markdig.Syntax;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasDocument
{
    private void AddDetails(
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
        var group = whole ? parent : new CanvasBlock(this, parent.Syntax, parent);
        group.HtmlTag = tag;
        group.InitiallyOpen = node.Attributes.Contains("open");
        var label = node.ChildNodes.FirstOrDefault(n => n.Name == "summary");
        CanvasParagraph summary;
        if (label is not null)
        {
            var title = CanvasHtmlTag.Read(label, offset, tag.CloseStart, this.Source);
            summary = new(title.From, title.To) { Insertion = title.OpenEnd };
            foreach (var child in label.ChildNodes)
            {
                inline(summary, child, MarkdownStyle.Plain);
            }
        }
        else
        {
            summary = new(tag.OpenEnd, tag.OpenEnd) { Prefix = "<summary>", Suffix = "</summary>" };
        }

        summary.IsHtml = true;
        summary.Depth = depth;
        summary.Disclosure = group;
        group.Summary = summary;
        this.Parts.Add(summary);
        this.Disclosures.Add(group);
        if (group.Expanded)
        {
            var first = this.Parts.Count;
            this.AddDetailsBody(node, label, offset, tag, group, depth + 1, markdown, visit);
            if (this.Editing)
            {
                if (this.Parts.Count == first)
                {
                    this.Parts.Add(new(tag.CloseStart, tag.CloseStart) { Depth = depth + 1 });
                }
                else
                {
                    var last = tag.CloseStart;
                    while (last > tag.OpenEnd && char.IsWhiteSpace(this.Source[last - 1]))
                    {
                        last--;
                    }

                    var slots = this.Parts.Count;
                    this.AddEmptyParagraphs(last, tag.CloseStart, true);
                    for (var i = slots; i < this.Parts.Count; i++)
                    {
                        this.Parts[i].Depth = depth + 1;
                    }
                }
            }

            for (var i = first; i < this.Parts.Count; i++)
            {
                this.Parts[i].Disclosure ??= group;
            }
        }

        if (!whole)
        {
            group.Finish();
        }
    }

    private void AddDetailsBody(
        HtmlNode node,
        HtmlNode? summary,
        int offset,
        CanvasHtmlTag tag,
        CanvasBlock group,
        int depth,
        Block[] markdown,
        Action<HtmlNode, CanvasBlock, int> visit)
    {
        var at = tag.OpenEnd;
        var first = this.Parts.Count;
        foreach (var child in node.ChildNodes)
        {
            var start = Math.Clamp(offset + child.OuterStartIndex, at, tag.CloseStart);
            var end = Math.Clamp(start + child.OriginalOuterLength, start, tag.CloseStart);
            if (child == summary
                || child.NodeType == HtmlNodeType.Comment
                || IsBlock(child.Name)
                || child.Name == "br" && this.Parts.Count == first && this.Source.AsSpan(at, start - at).Trim().IsEmpty)
            {
                AddText(at, start);
                if (child != summary && child.NodeType != HtmlNodeType.Comment && child.Name != "br")
                {
                    visit(child, group, depth);
                }

                at = end;
            }
            else if (child.NodeType == HtmlNodeType.Text)
            {
                foreach (var block in markdown.Where(b => b.Span.Start >= start && b.Span.End < end))
                {
                    AddText(at, block.Span.Start);
                    this.Visit(block, depth: depth, parent: group);
                    at = block.Span.End + 1;
                }
            }
        }

        AddText(at, tag.CloseStart);

        void AddText(int from, int to)
        {
            var span = this.Source.AsSpan(from, to - from);
            if (span.Trim().IsEmpty)
            {
                if (this.Editing && to != tag.CloseStart && (summary is null || to > offset + summary.OuterStartIndex))
                {
                    this.AddEmptyParagraphs(from, to, false);
                }

                return;
            }

            from += span.Length - span.TrimStart().Length;
            while (to > from && this.Source[to - 1] is '\r' or '\n')
            {
                to--;
            }

            var text = this.Source[from..to];
            // GFM can leave prose next to a summary or a <br> inside the raw HTML block.
            var blocks = MarkdownSyntax.Parse(
                text + this.Snapshot.ReferenceDefinitions, this.Snapshot.ReadFeatures, this.Snapshot.EmojiProvider, this.Snapshot.Registry);
            var lastEnd = from;
            if (blocks is not null && blocks.Count > 0)
            {
                foreach (var block in blocks)
                {
                    if (block is LinkReferenceDefinitionGroup or Markdig.Extensions.Footnotes.FootnoteGroup
                        || block.Span.Start >= text.Length)
                    {
                        continue;
                    }

                    var start = from + block.Span.Start;
                    var end = Math.Clamp(from + block.Span.End + 1, start, to);
                    if (this.Editing && lastEnd < start)
                    {
                        this.AddEmptyParagraphs(lastEnd, start, false);
                    }

                    var part = new CanvasParagraph(start, end) { Depth = depth };
                    if (block is LeafBlock { Inline: { } body })
                    {
                        if (block is HeadingBlock heading)
                        {
                            part.Heading = heading.Level;
                            part.Kind = CanvasParagraphKind.Heading;
                        }

                        this.Inlines(part, body, MarkdownStyle.Plain, from);
                        if (this.Editing)
                        {
                            this.AddTrailingSpaces(part, Math.Min(to, this.LineEnd(end)));
                        }
                    }
                    else
                    {
                        this.AddHtmlText(part, start, end, MarkdownStyle.Plain, false);
                    }

                    this.Parts.Add(part);
                    lastEnd = end;
                }
            }
            else
            {
                this.AddRaw(from, to);
            }
        }
    }

    internal MarkdownCanvasDocument RevealDisclosures(int source, int? visibleSummaryFrom = null)
    {
        var doc = this;
        while (doc.ClosedDisclosureAt(source) is { HtmlTag: { } tag } group && group.Summary?.From != visibleSummaryFrom)
        {
            var state = doc.DetailsState.WithExpanded(tag, group.InitiallyOpen, true);
            doc = new(doc.Snapshot, doc.Editing, detailsState: state, showFrontMatter: doc.ShowFrontMatter);
        }

        return doc;
    }

    internal CanvasBlock? ClosedDisclosureAt(int source)
    {
        return this.Disclosures.FirstOrDefault(group =>
            !group.Expanded
            && group.HtmlTag is { } tag
            && source >= tag.OpenEnd
            && source < tag.CloseStart
            && !(group.Summary is { } title && source >= title.From && source < title.To));
    }
}
