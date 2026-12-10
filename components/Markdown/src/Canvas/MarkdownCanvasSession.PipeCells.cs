// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasSession
{
    internal bool CanStylePipeCell(CanvasParagraph part, string? prefix = null)
    {
        if (part.Cell?.Table.Syntax is null
            || !this.CanAuthor(MarkdownPipeCellBlocks.Features)
            || this.Document.PartAt(this.Selection.Start) != part
            || this.Document.PartAt(this.Selection.End) != part
            || prefix is not null && CellStyleTag(prefix) is null)
        {
            return false;
        }

        if (part.HtmlItem is { } item)
        {
            // Moving one item out of a nested list or unwrapping its children would change other blocks.
            return item.First == item.Last && item.Parent?.Parent?.HtmlTag?.Name != "li" && part.HtmlItemContainers.Count == 0;
        }

        return part.Kind is CanvasParagraphKind.Paragraph or CanvasParagraphKind.Heading or CanvasParagraphKind.Quote;
    }

    private static string? CellStyleTag(string prefix)
    {
        return prefix switch
        {
            "" => "p",
            "- " => "ul",
            "1. " => "ol",
            "> " => "blockquote",
            "# " or "## " or "### " or "#### " or "##### " or "###### " => "h" + (prefix.Length - 1),
            _ => null,
        };
    }

    private void SetPipeCellStyle(CanvasParagraph part, string prefix)
    {
        if (!this.CanStylePipeCell(part, prefix))
        {
            return;
        }

        var doc = this.Document;
        var source = doc.Source;
        var target = CellStyleTag(prefix)!;
        var listStyle = target is "ul" or "ol";
        var (from, to) = InlineBounds(part);
        string replacement;
        if (part.HtmlItem is { HtmlTag: { } entry, Parent: { HtmlTag: { } list } owner } item)
        {
            if (target == list.Name)
            {
                return;
            }

            from = list.From;
            to = list.To;
            var open = source[list.From..list.OpenEnd];
            var close = source[list.CloseStart..list.To];
            var before = source[list.OpenEnd..entry.From];
            var after = source[entry.To..list.CloseStart];
            var first = item.Index == 0;
            var last = item.Index == owner.Children.Count - 1;
            var left = first ? before : open + before + close;
            var right = last
                ? after
                : MarkdownHtmlList.ContinuationOpening(open, list.Name, owner.Children[item.Index + 1].HtmlOrdinal, split: !first)
                  + after
                  + close;
            replacement = listStyle
                ? (first && last ? Rename(open, list.Name, target) : "<" + target + ">")
                  + source[entry.From..entry.To]
                  + "</"
                  + target
                  + ">"
                : Rename(source[entry.From..entry.OpenEnd], entry.Name, target)
                  + source[entry.OpenEnd..entry.CloseStart]
                  + "</"
                  + target
                  + ">";
            replacement = left + replacement + right;
        }
        else
        {
            var tag = part.PipeElement;
            if (target == (tag?.Name ?? "p"))
            {
                return;
            }

            var body = source[from..to];
            var open = "<" + target + ">";
            if (tag is not null)
            {
                from = tag.From;
                to = tag.To;
                open = Rename(source[from..tag.OpenEnd], tag.Name, listStyle ? "li" : target);
                body = source[tag.OpenEnd..tag.CloseStart];
            }

            replacement = listStyle
                ? "<" + target + ">" + (tag is null ? "<li>" : open) + body + "</li></" + target + ">"
                : open + body + "</" + target + ">";
            replacement = part.Prefix + replacement + part.Suffix;
        }

        var next = this.Project(source.Remove(from, to - from).Insert(from, replacement));
        if (next.Text == doc.Text
            && next.PartAt(this.Selection.Active).Cell is { } cell
            && cell.Row == part.Row
            && cell.Column == part.Column)
        {
            this.CommitEdit(next, this.Selection);
        }

        static string Rename(string opening, string name, string targetName)
        {
            return "<" + targetName + opening[(name.Length + 1)..];
        }
    }
}
