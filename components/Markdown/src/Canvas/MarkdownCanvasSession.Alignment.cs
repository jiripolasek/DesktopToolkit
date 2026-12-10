// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Syntax;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasSession
{
    internal bool CanAlignBlock()
    {
        if (!this.CanAuthor(MarkdownFeatures.BlockAlignment))
        {
            return false;
        }

        var doc = this.Document;
        var part = doc.PartAt(this.Selection.Active);
        if (part.Table is not null)
        {
            return false;
        }

        if (doc.HtmlBlockAt(this.Selection) is { } container)
        {
            return part.Kind is CanvasParagraphKind.Heading or CanvasParagraphKind.Paragraph
                   || part.HtmlItemContainers.Contains(container.Tag);
        }

        return part.Kind is (CanvasParagraphKind.Heading or CanvasParagraphKind.Paragraph)
               && part.Block is { Parent: null, Syntax: ParagraphBlock or HeadingBlock }
               && this.Selection.Start >= part.Start
               && this.Selection.End <= part.End;
    }

    internal bool AlignBlock(string? alignment)
    {
        return this.Execute(draft => draft.AlignBlockCore(alignment));
    }

    private bool AlignBlockCore(string? alignment)
    {
        if (!this.CanAlignBlock())
        {
            return false;
        }

        var doc = this.Document;
        var source = doc.Source;
        string updated;
        if (doc.HtmlBlockAt(this.Selection) is { Tag: var tag })
        {
            var opening = source[tag.From..tag.OpenEnd];
            var replacement = MarkdownHtmlAttributes.Update(opening, true, ("align", "", alignment ?? "", false));
            updated = string.Concat(source.AsSpan(0, tag.From), replacement, source.AsSpan(tag.OpenEnd));
        }
        else
        {
            if (alignment is null)
            {
                return false;
            }

            var block = doc.PartAt(this.Selection.Active).Block!;
            var gap = doc.Newline + doc.Newline;
            var before = source[..block.From];
            var after = source[block.To..];
            var prefix = before.Length > 0 && !before.EndsWith(gap, StringComparison.Ordinal) ? doc.Newline : "";
            var suffix = !string.IsNullOrWhiteSpace(after) && !after.StartsWith(gap, StringComparison.Ordinal) ? doc.Newline : "";
            updated = before
                      + prefix
                      + "<div align=\""
                      + alignment
                      + "\">"
                      + gap
                      + source[block.From..block.To]
                      + gap
                      + "</div>"
                      + suffix
                      + after;
        }

        if (updated == source)
        {
            return false;
        }

        var next = this.Project(updated);
        if (next.Text != doc.Text)
        {
            return false;
        }

        this.Record(source, updated, this.Selection, this.Selection, false);
        this.Document = next;
        this.Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }
}
