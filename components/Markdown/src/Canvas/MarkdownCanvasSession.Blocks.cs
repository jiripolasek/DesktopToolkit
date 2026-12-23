// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using System.Text;
using Markdig.Syntax;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasSession
{
    internal bool CanInsertFrontMatter => this.Document.ShowFrontMatter
                                          && this.CanAuthor(MarkdownFeatures.FrontMatter)
                                          && this.Document.Snapshot.SyntaxTree?.FirstOrDefault() is not Markdig.Extensions.Yaml
                                              .YamlFrontMatterBlock;

    internal bool InsertFrontMatter(string yaml)
    {
        return this.Execute(draft => draft.InsertFrontMatterCore(yaml));
    }

    private bool InsertFrontMatterCore(string yaml)
    {
        if (!this.CanInsertFrontMatter)
        {
            return false;
        }

        var newline = this.Document.Newline;
        var body = yaml.ReplaceLineEndings(newline).TrimEnd('\r', '\n');
        var header = "---" + newline + body + newline + "---";
        if (MarkdownDocumentSnapshot.Parse(header, MarkdownFeatures.FrontMatter).SyntaxTree?.FirstOrDefault() is not
                Markdig.Extensions.Yaml.YamlFrontMatterBlock block
            || block.Span.Length != header.Length)
        {
            return false;
        }

        var map = MarkdownFrontMatter.Mapping(block);
        if (map is null && !MarkdownFrontMatter.IsValidMapping(body))
        {
            return false;
        }

        var caret = map is { Fields.Count: > 0 }
            ? map.Fields[0].Value switch { MarkdownYamlScalar scalar => scalar.To, var value => value.From }
            : 3 + newline.Length;
        this.Splice(0, 0, header + newline + newline, caretSource: caret);
        return true;
    }

    internal void ReplaceSource(string source)
    {
        this.Execute(draft => draft.ReplaceSourceCore(source));
    }

    private void ReplaceSourceCore(string source)
    {
        var doc = this.Document;
        if (source == doc.Source)
        {
            return;
        }

        var next = this.Project(source);
        var caret = next.Snap(this.Selection.Active);
        var after = new CanvasSelection(caret, caret);
        this.Record(doc.Source, source, this.Selection, after, false);
        this.Document = next;
        this.Selection = after;
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    private int ReplaceSelectedBlock(
        CanvasBlock block,
        string value,
        bool markdown,
        bool typing,
        bool record,
        int trackedSource,
        bool literalPaste)
    {
        var doc = this.Document;
        var from = block.From;
        var to = block.To;
        if (value.Length == 0 && block.Parent is null)
        {
            // Keep one existing separator between the surviving neighbors.
            if (block.Index + 1 < block.Siblings.Count
                && block.Siblings[block.Index + 1].From is var after
                && after >= to
                && doc.Source.AsSpan(to, after - to).Trim().IsEmpty)
            {
                to = after;
            }
            else if (block.Index > 0
                     && block.Siblings[block.Index - 1].To is var before
                     && before <= from
                     && doc.Source.AsSpan(before, from - before).Trim().IsEmpty)
            {
                from = before;
            }
        }

        var text = markdown ? value : this.EscapeProse(value, literalPaste);
        if (literalPaste)
        {
            text = MarkdownLiteral.EscapeBlockStarts(text, true);
        }

        var prefix = doc.ContinuationPrefix(block.Syntax, block.Syntax.Span.Start);
        text = text.ReplaceLineEndings(doc.Newline + prefix);
        var next = this.Project(doc.Source.Remove(from, to - from).Insert(from, text));
        var caret = next.PositionAtSource(from + text.Length);
        this.CommitEdit(next, new(caret, caret), record, typing);
        return trackedSource <= from ? trackedSource : Math.Max(from, trackedSource - (to - from)) + text.Length;
    }

    internal bool TryInsertBlock(string id)
    {
        return this.Execute(draft => draft.TryInsertBlockCore(id));
    }

    private bool TryInsertBlockCore(string id)
    {
        var doc = this.Document;
        var extension = doc.Snapshot.Registry?.Entries.FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));
        if (extension?.InsertionTemplate is not { } template
            || string.IsNullOrWhiteSpace(template)
            || extension.Syntax.Type == MarkdownBlockSyntax.Form.Element && !this.CanAuthor(MarkdownFeatures.Html))
        {
            return false;
        }

        var (at, prefix, suffix, continuation) = this.BlockInsertion();
        var block = template.TrimEnd('\r', '\n');
        if (this.FilterFormatting(block) != block)
        {
            return false;
        }

        block = block.ReplaceLineEndings(doc.Newline + continuation);
        var next = this.Project(doc.Source.Insert(at, prefix + block + suffix));
        var start = at + prefix.Length;
        var part = next.Parts.FirstOrDefault(p => p.Previews?.Any(preview =>
                                                      preview.Block.Extension == extension
                                                      && preview.Block.SourceStart == start
                                                      && preview.Block.SourceLength == block.Length)
                                                  == true);
        if (part is null || this.Document != doc)
        {
            return false;
        }

        this.CommitEdit(next, new(part.End, part.End));
        return true;
    }

    internal bool InsertTable(int columns = 2, int rows = 2)
    {
        return this.ExecuteEdit(draft => draft.InsertTableCore(columns, rows));
    }

    private void InsertTableCore(int columns, int rows)
    {
        if (!this.CanAuthor(MarkdownFeatures.PipeTables))
        {
            return;
        }

        var doc = this.Document;
        var (at, prefix, suffix, continuation) = this.BlockInsertion();
        var table = MarkdownTable.CreateSource(doc.Newline + continuation, columns, rows);
        var source = doc.Source.Insert(at, prefix + table + suffix);
        var next = this.Project(source);
        var cell = next.Parts.FirstOrDefault(p => p.Table?.SourceStart == at + prefix.Length);
        if (cell is null)
        {
            return;
        }

        var selection = new CanvasSelection(cell.Start, cell.End);
        this.Record(doc.Source, source, this.Selection, selection, false);
        this.Document = next;
        this.Selection = selection;
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    private (int Offset, string Prefix, string Suffix, string Continuation) BlockInsertion()
    {
        var doc = this.Document;
        var part = doc.PartAt(this.Selection.Active);
        var block = part.Block;
        if (part.Disclosure is { Expanded: true, HtmlTag: { } tag } && !part.IsSummary)
        {
            var inside = Math.Clamp(part.To, tag.OpenEnd, tag.CloseStart);
            return (inside, doc.Newline + doc.Newline, doc.Newline + doc.Newline, "");
        }

        if (part.Table is null
            && part.Fence is null
            && !part.IsHtml
            && block is not null
            && (part.Quote is not null || part.Item is not null))
        {
            var lead = this.ProseContinuation(part);
            var end = doc.LineEnd(part.To);
            return (end, doc.Newline + lead.TrimEnd() + doc.Newline + lead, end < doc.Source.Length ? doc.Newline + lead.TrimEnd() : "",
                lead);
        }

        while (block?.Parent is { } parent)
        {
            block = parent;
        }

        var at = doc.LineEnd(block?.To ?? part.To);
        if (block?.Syntax is FencedCodeBlock { ClosingFencedCharCount: 0 })
        {
            at = block.From;
        }

        var prefix = doc.MissingBlockSeparator(at, before: true);
        var suffix = doc.MissingBlockSeparator(at, before: false);
        return (at, prefix, suffix, "");
    }

    internal bool InsertDisclosure()
    {
        return this.ExecuteEdit(draft => draft.InsertDisclosureCore());
    }

    private void InsertDisclosureCore()
    {
        var doc = this.Document;
        var (at, prefix, suffix, continuation) = this.BlockInsertion();
        var title = System.Net.WebUtility.HtmlEncode(WinUIResourceStrings.Get("Details"));
        var html = continuation.Length > 0
            ? "<details><summary>" + title + "</summary></details>"
            : "<details>" + doc.Newline + "<summary>" + title + "</summary>" + doc.Newline + doc.Newline + "</details>";
        var source = doc.Source.Insert(at, prefix + html + suffix);
        var next = this.Project(source);
        var inserted = next.Disclosures.FirstOrDefault(g => g.HtmlTag!.From == at + prefix.Length);
        if (inserted?.HtmlTag is not { } tag)
        {
            return;
        }

        next = new(
            next.Snapshot, doc.Editing, detailsState: next.DetailsState.WithExpanded(tag, false, true),
            showFrontMatter: doc.ShowFrontMatter);
        var heading = next.Disclosures.Single(g => g.HtmlTag!.From == tag.From).Summary!;
        var selection = new CanvasSelection(heading.Start, heading.End);
        this.Record(doc.Source, source, this.Selection, selection, false, afterDetails: next.DetailsState);
        this.Document = next;
        this.Selection = selection;
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    internal void ApplyElement(MarkdownElementEdit target, string source)
    {
        this.Execute(draft => draft.ApplyElementCore(target, source));
    }

    private void ApplyElementCore(MarkdownElementEdit target, string source)
    {
        if (target.IsImage && MarkdownImageSource.IsTag(source) && !target.IsHtmlImage && !this.CanAuthor(MarkdownFeatures.Html))
        {
            return;
        }

        var p = this.Document.PartAt(this.Selection.Start);
        if (target.Existing)
        {
            if (target.ImageSourceText is { } original
                && (target.End > this.Document.Source.Length
                    || !this.Document.Source.AsSpan(target.Start, target.End - target.Start).SequenceEqual(original)
                    || source == original))
            {
                return;
            }

            var tag = target.IsImage && MarkdownImageSource.IsTag(source);
            this.Splice(target.Start, target.End, tag ? source : this.Encode(source, true, p, this.Document.Newline), target.IsImage);
        }
        else
        {
            this.Replace(source, markdown: true);
        }
    }

    internal bool ChangeTable(CanvasParagraph part, TablePart axis, TableChange change, int target, CanvasTableCell? scope = null)
    {
        return this.Execute(draft => draft.ChangeTableCore(part, axis, change, target, scope));
    }

    private bool ChangeTableCore(CanvasParagraph part, TablePart axis, TableChange change, int target, CanvasTableCell? scope)
    {
        var doc = this.Document;
        if ((scope ?? part.Cell) is not { } cell || !doc.Parts.Contains(part) || !doc.Parts.Contains(cell.FirstPart))
        {
            return false;
        }

        var table = cell.Table;
        var index = axis == TablePart.Row ? cell.Row : cell.Column;
        var editor = new MarkdownCanvasTableEdit(doc, table);
        var source = editor.Change(axis, change, index, target);
        if (source is null || source == doc.Source)
        {
            return false;
        }

        var next = this.Project(source);
        var row = axis == TablePart.Row ? change == TableChange.Delete ? Math.Min(index, editor.Rows - 2) : target : cell.Row;
        var column = axis == TablePart.Column ? change == TableChange.Delete ? Math.Min(index, editor.Columns - 2) : target : cell.Column;
        if (next.TableAt(table.SourceStart)?.CellAt(row, column) is not { } owner)
        {
            return false;
        }

        var caret = owner.FirstPart.Start;
        if (change == TableChange.Move)
        {
            var offset = Math.Clamp(this.Selection.Active - part.Start, 0, part.Length);
            caret = table.Syntax is null || part.Block?.IsPipeCellContent == true
                ? next.PositionAtSource(owner.From + Math.Clamp(part.SourceAt(offset) - cell.From, 0, owner.To - owner.From))
                : caret + Math.Min(offset, owner.FirstPart.Length);
        }

        var after = new CanvasSelection(caret, caret);
        this.Record(doc.Source, source, this.Selection, after, false);
        this.Document = next;
        this.Selection = after;
        this.Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    internal void SplitAfter(CanvasParagraph part, bool wholeBlock = false)
    {
        this.Execute(draft => draft.SplitAfterCore(part, wholeBlock));
    }

    private void SplitAfterCore(CanvasParagraph part, bool wholeBlock)
    {
        var doc = this.Document;
        if (wholeBlock && part.TableRoot is null)
        {
            CanvasBlock? list = null;
            for (var group = part.Block; group is not null; group = group.Parent)
            {
                if (group.HtmlTag?.Name is "ul" or "ol" or "dl")
                {
                    list = group;
                }
            }

            if (list is not null)
            {
                if (list.Parent is null)
                {
                    this.SpliceBlankParagraph(list.To, list.To, "", "");
                    return;
                }

                this.Splice(list.To, list.To, "<p></p>", caretSource: list.To + 3);
                return;
            }
        }

        if (!wholeBlock && part.Block is { Parent.Syntax: ExtensionContainer parentBlock, Syntax: ParagraphBlock or HeadingBlock })
        {
            var lineEnd = doc.LineEnd(part.To);
            var prefix = doc.ContinuationPrefix(parentBlock, parentBlock.Span.Start);
            var gap = doc.Newline + prefix.TrimEnd() + doc.Newline + prefix;
            this.Splice(lineEnd, lineEnd, gap);
            return;
        }

        var end = part.TableRoot?.SourceEnd ?? part.To;
        if (wholeBlock && part.Disclosure?.HtmlTag is { } disclosure)
        {
            end = disclosure.To;
        }
        else if (wholeBlock
                 && doc.Snapshot.SyntaxTree?.FirstOrDefault(b => b.Span.Start <= part.From && part.From <= b.Span.End) is { } block)
        {
            end = Math.Clamp(block.Span.End + 1, part.From, doc.Source.Length);
        }

        while (end > part.From && doc.Source[end - 1] is '\r' or '\n')
        {
            end--;
        }

        var at = doc.LineEnd(end);
        if (!wholeBlock && part.Disclosure?.HtmlTag is { } enclosing)
        {
            at = Math.Min(at, enclosing.CloseStart);
        }

        var separator = (part.Block is null ? part.Prefix : "") + doc.Newline + doc.Newline;
        var tail = doc.Source.AsSpan(at);
        if (wholeBlock && part.Fence is { ClosingFencedCharCount: 0 } fence && at == doc.LineEnd(part.To))
        {
            separator = doc.Newline
                        + doc.ContinuationPrefix(fence, part.From)
                        + new string(fence.FencedChar, fence.OpeningFencedCharCount)
                        + separator;
        }

        var extra = tail.Length > doc.Newline.Length && tail.StartsWith(doc.Newline) && !tail.StartsWith(separator) ? doc.Newline : "";
        this.Splice(at, at, separator + extra, caretSource: at + separator.Length);
    }

    internal bool CanAddCellParagraph(CanvasTableCell cell)
    {
        return !cell.Table.IsFrontMatter
               && this.CanAuthor(cell.Table.Syntax is null ? MarkdownFeatures.Html : MarkdownPipeCellBlocks.Features);
    }

    internal bool AddCellParagraph(CanvasTableCell cell)
    {
        return this.Execute(draft => draft.AddCellParagraphCore(cell));
    }

    private bool AddCellParagraphCore(CanvasTableCell cell)
    {
        if (!this.CanAddCellParagraph(cell) || !this.Document.Parts.Contains(cell.FirstPart))
        {
            return false;
        }

        var pipe = cell.Table.Syntax is not null;
        var at = pipe ? cell.To : cell.CloseStart;
        var prefix = pipe && !cell.FirstPart.IsHtml ? cell.FirstPart.Prefix : "";
        var suffix = pipe && !cell.FirstPart.IsHtml ? cell.FirstPart.Suffix : "";
        this.Splice(at, at, prefix + "<p></p>" + suffix, caretSource: at + prefix.Length + 3);
        return true;
    }

    internal void BreakText(bool hard)
    {
        this.Execute(draft => draft.BreakTextCore(hard));
    }

    private void BreakTextCore(bool hard)
    {
        var start = this.Document.PartAt(this.Selection.Start);
        if (this.InCodeBlock(start))
        {
            this.BreakCodeBlock(start);
            return;
        }

        if (start.TableRoot?.IsFrontMatter == true)
        {
            this.Replace("\n");
            return;
        }

        if (!start.UsesHtmlInlines
            && (start.Table is not null || hard && start.Definition?.Term == true)
            && !this.CanAuthor(MarkdownFeatures.Html))
        {
            return;
        }

        if (!this.Selection.Empty)
        {
            var staged = this.Stage(this.Document, this.Selection, this._wholeDocument);
            staged.Replace("", record: false);
            staged.BreakText(hard);
            this.Record(this.Document.Source, staged.Document.Source, this.Selection, staged.Selection, false, keepSelectAll: false);
            this.Document = staged.Document;
            this.Selection = staged.Selection;
            this._wholeDocument = false;
            this.Changed?.Invoke(this, EventArgs.Empty);
            return;
        }

        var doc = this.Document;
        var part = doc.PartAt(this.Selection.Active);
        if (part.Kind is CanvasParagraphKind.DefinitionTerm or CanvasParagraphKind.DefinitionDescription)
        {
            this.BreakDefinition(part, hard);
            return;
        }

        if (!hard && part.Heading > 0 && part.Length > 0 && part.Table is null && this.Selection.Active == part.Start)
        {
            this.InsertParagraphBeforeHeading(part);
            return;
        }

        if (!hard && part.HtmlItem is not null && this.ContinueList(part))
        {
            return;
        }

        if (part.Kind is CanvasParagraphKind.Code or CanvasParagraphKind.Source)
        {
            this.Replace("\n");
            return;
        }

        var local = this.Selection.Active - part.Start;
        if (part.Block is { Parent.Syntax: ExtensionContainer container, Syntax: ParagraphBlock })
        {
            var prefix = doc.ContinuationPrefix(container, container.Span.Start);
            if (!hard && local == part.Length)
            {
                this.SplitAfter(part);
            }
            else
            {
                this.SplitInline(part, (hard ? "  " : doc.Newline + prefix.TrimEnd()) + doc.Newline + prefix, !hard);
            }

            return;
        }

        if (part.Quote?.Syntax is QuoteBlock quote && part.Kind is CanvasParagraphKind.Quote or CanvasParagraphKind.Alert)
        {
            if (!hard && this.ExitEmptyBlock(part))
            {
                return;
            }

            var prefix = doc.ContinuationPrefix(quote, quote.Span.Start + 1) + " ";
            var separator = hard ? "  " + doc.Newline + prefix : doc.Newline + prefix.TrimEnd() + doc.Newline + prefix;
            this.SplitInline(part, separator, !hard);
            return;
        }

        if (hard && part.Heading > 0 && !part.IsHtml)
        {
            if (this.CanAuthor(MarkdownFeatures.Html))
            {
                this.SplitInline(part, "<br />", false);
            }

            return;
        }

        if (!hard && part.Kind == CanvasParagraphKind.Footnote)
        {
            this.SplitInline(part, doc.Newline + doc.Newline + "    ", true, emptyRight: local == part.Length ? this.EmptyDefinition : "");
            return;
        }

        if (!hard && part.IsHtmlProse)
        {
            this.SplitInline(part, doc.Newline + doc.Newline, true);
            return;
        }

        if (!hard && !part.IsHtml && part.Table is null)
        {
            if (local == part.Length)
            {
                this.SplitAfter(part);
            }
            else
            {
                this.SplitInline(part, doc.Newline + doc.Newline + (part.Kind == CanvasParagraphKind.Footnote ? "    " : ""), true);
            }

            return;
        }

        var br = part.IsHtml || this.CanAuthor(MarkdownFeatures.Html) && (part.Table is not null || local == 0 || local == part.Length)
            ? "<br />"
            : "  " + doc.Newline;
        this.SplitInline(part, br, false);
    }

    private void InsertParagraphBeforeHeading(CanvasParagraph part)
    {
        var doc = this.Document;
        var line = doc.LineStart(part.From);
        if (part.Block?.Syntax is HeadingBlock { Parent: QuoteBlock or ListItemBlock } heading)
        {
            var prefix = doc.ContinuationPrefix(heading, part.From);
            var lead = "";
            if (part.Block.Parent is { } parent && part.Block.First > parent.First && line > 0)
            {
                var end = doc.PreviousLineEnd(line);
                var previous = doc.LineStart(end);
                if (!doc.Source.AsSpan(previous, end - previous).Trim(" \t>").IsEmpty)
                {
                    lead = doc.Newline + prefix;
                }
            }

            this.Splice(
                part.From, part.From, lead + doc.Newline + prefix.TrimEnd() + doc.Newline + prefix, caretSource: part.From + lead.Length);
            return;
        }

        if (part.IsHtml && (part.Block?.Syntax.Span.Start != part.From || part.Block.Parent is not null))
        {
            if (this.CanAuthor(MarkdownFeatures.Html))
            {
                this.Splice(part.From, part.From, "<p></p>", caretSource: part.From + 3);
            }

            return;
        }

        this.SpliceBlankParagraph(line, line, "", "");
    }

    private void SplitInline(
        CanvasParagraph part,
        string separator,
        bool closeFormatting,
        (int From, int To)? wrapParagraph = null,
        string emptyRight = "",
        (int End, int Difference, int Quotes)? continuation = null)
    {
        var source = this.Document.Source;
        var local = this.Selection.Active - part.Start;
        var at = part.BreakSourceAt(local);
        var (left, right, closing, opening) = SplitFormattingAt(
            source, at, closeFormatting ? part.Markup.Where(g => g.Start < local && local < g.End) : []);
        if (wrapParagraph is { } bounds && (left < bounds.From || right > bounds.To)
            || part.IsHtmlProse && closeFormatting && (left < part.From || right > part.To))
        {
            return;
        }

        var before = (part.Block is null ? part.Prefix : "") + closing + source[left..at] + separator;
        var after = emptyRight + source[at..right] + opening;
        if (continuation is { } tail)
        {
            var doc = this.Document;
            var line = doc.LineEnd(right);
            if (line < tail.End)
            {
                line += source.AsSpan(line).StartsWith("\r\n") ? 2 : 1;
                var expanded = new StringBuilder(after).Append(source, right, line - right);
                AppendIndentedLines(expanded, doc, line, tail.End, tail.Difference, tail.Quotes);
                after = expanded.ToString();
                right = tail.End;
            }
        }

        if (wrapParagraph is { } wrap)
        {
            before = "<p>" + source[wrap.From..left] + before;
            after += source[right..wrap.To] + "</p>";
            left = wrap.From;
            right = wrap.To;
        }
        else if (part.IsHtmlProse && closeFormatting)
        {
            var doc = this.Document;
            before = doc.MissingBlockSeparator(part.From, before: true) + source[part.From..left] + before;
            after += source[right..part.To] + doc.MissingBlockSeparator(part.To, before: false);
            left = part.From;
            right = part.To;
        }

        this.Splice(left, right, before + after, caretSource: left + before.Length);
    }

    private static (int Left, int Right, string Closing, string Opening) SplitFormattingAt(
        string source,
        int at,
        IEnumerable<CanvasMarkup> groups)
    {
        var left = at;
        var right = at;
        var closing = new StringBuilder();
        var opening = new StringBuilder();
        foreach (var group in groups.Where(g => g.From < g.OpenEnd && g.OpenEnd <= at && at <= g.CloseStart && g.CloseStart < g.To)
                     .OrderBy(g => g.From).ThenByDescending(g => g.To))
        {
            var end = source[group.CloseStart..group.To];
            if (group.ReferenceLabel is { } label && end is "]" or "][]")
            {
                end = "][" + label + "]";
            }

            closing.Insert(0, end);
            opening.Append(source.AsSpan(group.From, group.OpenEnd - group.From));
            while (left > group.OpenEnd && source[left - 1] is ' ' or '\t')
            {
                left--;
            }

            while (right < group.CloseStart && source[right] is ' ' or '\t')
            {
                right++;
            }
        }

        return (left, right, closing.ToString(), opening.ToString());
    }

    internal void SetParagraphStyle(CanvasParagraph part, string prefix)
    {
        this.Execute(draft => draft.SetParagraphStyleCore(part, prefix));
    }

    // Styles several blocks, identified by their display start, in one undo step.
    internal bool SetParagraphStyles(IReadOnlyList<int> starts, string prefix)
    {
        return this.ExecuteEdit(draft => draft.SetParagraphStylesCore(starts, prefix));
    }

    private void SetParagraphStylesCore(IReadOnlyList<int> starts, string prefix)
    {
        if (starts.Count == 1)
        {
            this.SetParagraphStyleCore(this.Document.PartAt(starts[0]), prefix);
            return;
        }

        var doc = this.Document;
        var staged = this.Stage(doc, this.Selection);
        // Later blocks first, so the display starts of earlier blocks stay valid.
        foreach (var start in starts.OrderDescending())
        {
            staged.SetParagraphStyle(staged.Document.PartAt(start), prefix);
        }

        if (staged.Document.Source == doc.Source)
        {
            return;
        }

        this.Record(doc.Source, staged.Document.Source, this.Selection, staged.Selection, false);
        this.Document = staged.Document;
        this.Selection = staged.Selection;
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    private void SetParagraphStyleCore(CanvasParagraph part, string prefix)
    {
        if (!this.FormattingPolicy.AllowsPrefix(prefix))
        {
            return;
        }

        if (part.Table?.Syntax is not null)
        {
            this.SetPipeCellStyle(part, prefix);
            return;
        }

        if (prefix == "- [ ] " && !this.CanAuthor(MarkdownFeatures.TaskLists))
        {
            return;
        }

        var doc = this.Document;
        if (part.Kind == CanvasParagraphKind.Alert)
        {
            if (prefix == "> ")
            {
                this.SetAlertKind(part, null);
                return;
            }

            if (part.Quote is not { } quote || quote.First != quote.Last)
            {
                return;
            }

            var staged = this.Stage(doc, this.Selection);
            if (!staged.SetAlertKind(part, null))
            {
                return;
            }

            staged.SetParagraphStyle(staged.Document.PartAt(staged.Selection.Active), prefix);
            this.Record(doc.Source, staged.Document.Source, this.Selection, staged.Selection, false);
            this.Document = staged.Document;
            this.Selection = staged.Selection;
            this.Changed?.Invoke(this, EventArgs.Empty);
            return;
        }

        var source = doc.Source;
        var start = part.Item is { } owner && (owner.Count == 0 || owner[0] == part.Block?.Syntax) ? owner.Span.Start : part.From;
        var first = part.Runs.FirstOrDefault()?.From ?? part.Insertion;
        var last = part.Runs.LastOrDefault()?.To ?? first;
        foreach (var group in part.Markup)
        {
            first = Math.Min(first, group.From);
            last = Math.Max(last, group.To);
        }

        if (first > last || last > source.Length)
        {
            return;
        }

        start = Math.Min(start, first);
        if (part.Kind == CanvasParagraphKind.Quote)
        {
            var line = doc.LineStart(start);
            var markers = source.AsSpan(line, start - line).TrimEnd();
            if (markers.EndsWith(">"))
            {
                start = line + markers.Length - 1;
            }
        }

        if (part.Heading > 0 && prefix.TrimEnd().Length == part.Heading && prefix.StartsWith('#'))
        {
            return;
        }

        if (prefix == "- [ ] " && part.TaskOffset >= 0
            || prefix == "> " && part.Kind == CanvasParagraphKind.Quote
            || prefix == "1. " && part.Item?.Parent is ListBlock { IsOrdered: true } && part.TaskOffset < 0
            || prefix == "- " && part.Item?.Parent is ListBlock { IsOrdered: false } && part.TaskOffset < 0)
        {
            return;
        }

        var end = Math.Max(part.To, last);
        if (part.Kind == CanvasParagraphKind.Paragraph && part.Prefix.Length == 0 && prefix.Length == 0)
        {
            return;
        }

        var body = part.Kind == CanvasParagraphKind.Quote ? UnquoteBody(doc, part, first, last) : source[first..last];
        if (prefix == "- [ ] ")
        {
            body = MarkdownTaskListParser.WriteLabel(body, 0);
        }

        if (prefix.StartsWith('#') && body.AsSpan().IndexOfAny('\r', '\n') >= 0)
        {
            body = body.ReplaceLineEndings(" ");
        }

        var lead = part.Prefix;
        if (part.Item is not null && prefix.Length == 0 && start > 0 && !source.AsSpan(0, start).EndsWith(doc.Newline + doc.Newline))
        {
            lead += doc.Newline;
        }

        var tail = part.Item is not null
                   && prefix.Length == 0
                   && end < source.Length
                   && !source.AsSpan(end).StartsWith(doc.Newline + doc.Newline)
            ? doc.Newline
            : "";
        if (part.IsHtmlProse)
        {
            lead = doc.MissingBlockSeparator(start, before: true);
            tail = doc.MissingBlockSeparator(end, before: false);
        }

        var replacement = lead + prefix + body + tail;
        var changed = source.Remove(start, end - start).Insert(start, replacement);
        if (part.Item is { } item && start == item.Span.Start && prefix is ("- " or "1. " or "- [ ] "))
        {
            var difference = (prefix == "1. " ? 3 : 2) - MarkdownBlockFormat.ContentWidth(item, source);
            // The replacement already contains the entire body, even when it starts on a later line.
            var lineEnd = doc.LineEnd(end);
            var itemEnd = Math.Clamp(item.Span.End + 1, start, source.Length);
            while (itemEnd > start && source[itemEnd - 1] is '\r' or '\n')
            {
                itemEnd--;
            }

            itemEnd = doc.LineEnd(itemEnd);
            if (difference != 0 && lineEnd < itemEnd)
            {
                var nextLine = lineEnd + (source.AsSpan(lineEnd).StartsWith("\r\n") ? 2 : 1);
                var shifted = new StringBuilder(changed.Length).Append(changed, 0, nextLine + changed.Length - source.Length);
                AppendIndentedLines(shifted, doc, nextLine, itemEnd, difference, QuoteDepth(item));
                changed = shifted.Append(source, itemEnd, source.Length - itemEnd).ToString();
            }
        }

        if (changed == source)
        {
            return;
        }

        var next = this.Project(changed);
        var bodyStart = next.PositionAtSource(start + lead.Length + prefix.Length);
        var target = next.PartAt(bodyStart);

        int Map(int position)
        {
            var original = doc.PartAt(position);
            if (original == part)
            {
                return target.Start + Math.Clamp(position - part.Start, 0, target.Length);
            }

            var offset = original.SourceAt(position - original.Start);
            return next.PositionAtSource(offset < start ? offset : offset + replacement.Length - (end - start));
        }

        var after = doc.Text == next.Text ? this.Selection : new CanvasSelection(Map(this.Selection.Anchor), Map(this.Selection.Active));
        this.Record(source, changed, this.Selection, after, false);
        this.Document = next;
        this.Selection = after;
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    private static string UnquoteBody(MarkdownCanvasDocument doc, CanvasParagraph part, int first, int last)
    {
        var source = doc.Source;
        var end = doc.LineEnd(first);
        if (end >= last)
        {
            return source[first..last];
        }

        var depth = QuoteDepth(part.Block?.Syntax);
        var body = new StringBuilder(last - first);
        while (end < last)
        {
            var line = end + (source.AsSpan(end).StartsWith("\r\n") ? 2 : 1);
            if (line >= last)
            {
                break;
            }

            end = Math.Min(last, doc.LineEnd(line));
            var outer = AfterQuotePrefix(source, line, end, depth - 1);
            body.Append(source, first, outer - first);
            first = AfterQuotePrefix(source, outer, end, 1);
        }

        return body.Append(source, first, last - first).ToString();
    }

    private static bool CanJoinParagraphText(CanvasParagraph left, CanvasParagraph right)
    {
        return left is { TableRoot: null, Kind: CanvasParagraphKind.Paragraph or CanvasParagraphKind.Heading }
               && right is { TableRoot: null, Kind: CanvasParagraphKind.Paragraph or CanvasParagraphKind.Heading }
               && left.IsHtml == right.IsHtml
               && left.Disclosure == right.Disclosure
               && left.ExtensionScope == right.ExtensionScope
               && !left.IsSummary
               && !right.IsSummary;
    }

    internal bool CanChangeQuoteDepth(CanvasParagraph part, bool decrease)
    {
        return (decrease || this.FormattingPolicy.Allows(MarkdownBlockFormatOptions.Blockquotes))
               && !part.IsHtml
               && part.Table is null
               && part.Definition is null
               && part.Alert is null
               && part.Kind is CanvasParagraphKind.Paragraph or CanvasParagraphKind.Quote or CanvasParagraphKind.List
                   or CanvasParagraphKind.Heading
               && (!decrease || part.Quote is not null);
    }

    internal bool CanWrapDiv(CanvasParagraph part)
    {
        return this.CanAuthor(MarkdownFeatures.Html)
               && part.Block is { } block
               && !part.IsHtml
               && part.Table is null
               && (block.Parent is null || block.Parent.Wrapper == "div");
    }

    internal bool ChangeDiv(bool remove)
    {
        return this.Execute(draft => draft.ChangeDivCore(remove));
    }

    private bool ChangeDivCore(bool remove)
    {
        if (!this.CanAuthor(MarkdownFeatures.Html))
        {
            return false;
        }

        var doc = this.Document;
        var selection = this.Selection;
        string source;
        if (remove)
        {
            if (doc.HtmlBlockAt(selection, divOnly: true)?.Tag is not { } tag)
            {
                return false;
            }

            var body = doc.Source[tag.OpenEnd..tag.CloseStart].Trim('\r', '\n');
            source = doc.Source[..tag.From] + body + doc.Source[tag.To..];
        }
        else
        {
            var first = doc.PartAt(selection.Start);
            var last = doc.PartAt(selection.Empty ? selection.End : selection.End - 1);
            if (!this.CanWrapDiv(first) || !this.CanWrapDiv(last) || first.Block!.Parent != last.Block!.Parent)
            {
                return false;
            }

            var from = doc.LineStart(first.Block.From);
            var to = doc.LineEnd(last.Block.To);
            var gap = doc.Newline + doc.Newline;
            source = doc.Source[..from] + "<div>" + gap + doc.Source[from..to] + gap + "</div>" + doc.Source[to..];
        }

        return this.ChangeContainerSource(source);
    }

    internal bool ChangeQuoteDepth(bool decrease)
    {
        return this.Execute(draft => draft.ChangeQuoteDepthCore(decrease));
    }

    private bool ChangeQuoteDepthCore(bool decrease)
    {
        var doc = this.Document;
        var selection = this.Selection;
        var first = doc.PartAt(selection.Start);
        var last = doc.PartAt(selection.Empty ? selection.End : selection.End - 1);
        var parts = doc.Parts.Skip(doc.Parts.IndexOf(first)).TakeWhile(p => p.Start <= last.Start);
        if (parts.Any(p => !this.CanChangeQuoteDepth(p, decrease) || p.Item != first.Item || p.Quote != first.Quote))
        {
            return false;
        }

        var from = doc.LineStart(first.From);
        var end = doc.LineEnd(last.To);
        var depth = QuoteDepth(first.Block?.Syntax);
        var before = decrease && first.Quote!.First < doc.Parts.IndexOf(first);
        var after = decrease && last.Quote!.Last > doc.Parts.IndexOf(last);
        if (before && from > 0)
        {
            var previous = doc.LineStart(from - (doc.Source.AsSpan(0, from).EndsWith("\r\n") ? 2 : 1));
            if (IsQuotedSeparator(previous))
            {
                from = previous;
                before = false;
            }
        }

        if (after && end < doc.Source.Length)
        {
            var next = end + (doc.Source.AsSpan(end).StartsWith("\r\n") ? 2 : 1);
            if (IsQuotedSeparator(next))
            {
                end = doc.LineEnd(next);
                after = false;
            }
        }

        var outer = before || after ? doc.ContinuationPrefix(first.Quote!.Syntax, first.Quote.Syntax.Span.Start).TrimEnd() : "";
        var source = new StringBuilder(doc.Source.Length).Append(doc.Source, 0, from);
        if (before)
        {
            source.Append(outer).Append(doc.Newline);
        }

        for (var line = from; line <= end;)
        {
            var lineEnd = doc.LineEnd(line);
            var anchor = line;
            var padMarker = false;
            if (first.Item is { } item && doc.LineStart(item.Span.Start) == line)
            {
                var content = item.Span.Start + MarkdownBlockFormat.ContentWidth(item, doc.Source);
                anchor = Math.Clamp(content, line, lineEnd);
                padMarker = content > lineEnd && lineEnd > line && !char.IsWhiteSpace(doc.Source[lineEnd - 1]);
            }

            var marker = AfterQuotePrefix(doc.Source, anchor, lineEnd, decrease ? depth - 1 : depth);
            while (marker < lineEnd && doc.Source[marker] is ' ' or '\t')
            {
                marker++;
            }

            source.Append(doc.Source, line, marker - line);
            if (decrease)
            {
                if (marker < lineEnd && doc.Source[marker] == '>')
                {
                    marker++;
                    if (marker < lineEnd && doc.Source[marker] is ' ' or '\t')
                    {
                        marker++;
                    }
                }
            }
            else
            {
                source.Append(padMarker ? " > " : "> ");
            }

            var next = lineEnd == end ? end : lineEnd + (doc.Source.AsSpan(lineEnd).StartsWith("\r\n") ? 2 : 1);
            source.Append(doc.Source, marker, next - marker);
            if (next == end && lineEnd == end)
            {
                break;
            }

            line = next;
        }

        if (after)
        {
            source.Append(doc.Newline).Append(outer);
        }

        return this.ChangeContainerSource(source.Append(doc.Source, end, doc.Source.Length - end).ToString());

        bool IsQuotedSeparator(int line)
        {
            var content = doc.Source.AsSpan(line, doc.LineEnd(line) - line);
            return content.Count('>') == depth && content.Trim(" >\t").IsEmpty;
        }
    }

    private bool ChangeContainerSource(string source)
    {
        if (source == this.Document.Source)
        {
            return false;
        }

        var next = this.Project(source);
        if (next.Text != this.Document.Text)
        {
            return false;
        }

        this.Record(this.Document.Source, source, this.Selection, this.Selection, false, keepSelectAll: false);
        this.Document = next;
        this._wholeDocument = false;
        this.Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private void SpliceBlankParagraph(int from, int to, string left, string right)
    {
        var doc = this.Document;
        var gap = doc.Newline + doc.Newline;
        var lead = left.Length == 0 ? doc.MissingBlockSeparator(from, before: true) : gap;
        var tail = right.Length == 0 ? doc.MissingBlockSeparator(to, before: false) : gap;
        this.Splice(from, to, left + lead + tail + right, caretSource: from + left.Length + lead.Length);
    }

    private bool DeleteBlankParagraph(bool forward)
    {
        var doc = this.Document;
        var before = this.Selection;
        var start = before.Empty && !forward ? before.Start - 1 : before.Start;
        var end = before.Empty && forward ? before.End + 1 : before.End;
        if (start < 0 || end > doc.Text.Length)
        {
            if (doc.PartAt(before.Active) is not { IsHtml: true, BlankParagraphRange: { } edge })
            {
                return false;
            }

            return Remove(edge, Math.Max(0, before.Active - 1));
        }

        if (doc.Text[start] != '\n' || doc.Text[end - 1] != '\n')
        {
            return false;
        }

        var left = doc.PartAt(start);
        var right = doc.PartAt(end);
        if (start != left.End || end != right.Start)
        {
            return false;
        }

        CanvasParagraphRemoval range;
        var caret = left.End;
        if (end == start + 1)
        {
            var active = before.Empty && !forward ? right : left;
            if (before.Empty && active.Length == 0 && active.BlankParagraphRange is null)
            {
                return false;
            }

            var neighbor = active == left ? right : left;
            var blank = active.BlankParagraphRange is not null ? active : neighbor;
            if (blank.BlankParagraphRange is not { } gap)
            {
                return false;
            }

            range = gap;
            if (blank == left)
            {
                caret = left.Start;
            }
        }
        else
        {
            // Selecting across ordinary paragraphs can merge their text.
            if (CanJoinParagraphText(left, right))
            {
                return false;
            }

            var blank = doc.PartAt(start + 1);
            if (blank.BlankParagraphRange is not { } first)
            {
                return false;
            }

            range = first;
            for (var next = blank.End + 1; next < end; next = blank.End + 1)
            {
                blank = doc.PartAt(next);
                if (blank.BlankParagraphRange is not { } gap || range.To != gap.From)
                {
                    return false;
                }

                range = range with { To = gap.To, WrapFollowingUntil = gap.WrapFollowingUntil };
            }
        }

        return Remove(range, caret);

        bool Remove(CanvasParagraphRemoval span, int position)
        {
            var source = span.Apply(doc.Source);
            var after = new CanvasSelection(position, position);
            this.Record(doc.Source, source, before, after, false, keepSelectAll: false);
            this.Set(source, after);
            return true;
        }
    }

    internal bool ExitEmptyBlock(CanvasParagraph part)
    {
        return this.Execute(draft => draft.ExitEmptyBlockCore(part));
    }

    private bool ExitEmptyBlockCore(CanvasParagraph part)
    {
        if (part.Table?.Syntax is not null && !this.CanAuthor(MarkdownPipeCellBlocks.Features))
        {
            return false;
        }

        if (part.Block?.Syntax is IExtensionSyntax)
        {
            if (!this.Selection.Empty || part.Length != 0 || part.BlankParagraphRange is not null || part.Block.First != part.Block.Last)
            {
                return false;
            }

            var span = part.Block.Syntax.Span;
            this.Splice(span.Start, span.End + 1, "");
            return true;
        }

        if (this.Selection.Empty && part.Length == 0 && part.Kind == CanvasParagraphKind.DefinitionTerm)
        {
            return this.LeaveEmptyDefinition(part);
        }

        if (part.HtmlItem is not null || part.Prefix == "<li>")
        {
            return this.Selection.Empty && this.ExitEmptyHtmlItem(part);
        }

        if (!this.Selection.Empty
            || part.Length != 0
            || part.Table is not null
            || !(part.Item is not null
                 || part.IsDiv
                 || part.Kind is CanvasParagraphKind.Quote or CanvasParagraphKind.Alert or CanvasParagraphKind.Heading
                     or CanvasParagraphKind.Code or CanvasParagraphKind.Footnote))
        {
            return false;
        }

        var doc = this.Document;
        if (part.Quote is not null
            && part.BlankParagraphRange is not null
            && part.Kind is CanvasParagraphKind.Quote or CanvasParagraphKind.Alert)
        {
            // A blank paragraph inside a quote keeps the quote whole, so Enter adds another one after it.
            var blankEnd = doc.LineEnd(part.Insertion);
            var quoted = doc.Source[doc.LineStart(part.Insertion)..blankEnd].TrimEnd();
            var more = doc.Newline + quoted + doc.Newline + quoted + " ";
            this.Splice(blankEnd, blankEnd, more, caretSource: blankEnd + more.Length);
            return true;
        }

        if (part.Quote is { } quote && part.Kind is CanvasParagraphKind.Quote or CanvasParagraphKind.Alert && quote.Last > quote.First)
        {
            var line = doc.LineStart(part.Insertion);
            var previous = line > 0 ? doc.LineStart(line - (doc.Source.AsSpan(0, line).EndsWith("\r\n") ? 2 : 1)) : line;
            var first = previous < line && doc.Source.AsSpan(previous, doc.LineEnd(previous) - previous).Trim(" >\t").IsEmpty
                ? previous
                : line;
            var outer = doc.ContinuationPrefix(quote.Syntax, quote.Syntax.Span.Start);
            var replacement = (first != line ? outer.TrimEnd() + doc.Newline : "") + outer;
            this.Splice(first, doc.LineEnd(line), replacement, caretSource: first + replacement.Length);
            return true;
        }

        var item = part.Kind == CanvasParagraphKind.List ? part.Item : null;
        var start = item?.Span.Start ?? part.From;
        var lineStart = doc.LineStart(start);
        if (item is not null && doc.ContinuationPrefix(item, start) is var itemPrefix && itemPrefix.LastIndexOf('>') is var mark and >= 0)
        {
            // In a quote the item leaves its lists but stays in the innermost quote, as a blank paragraph between blank quote lines.
            var quoted = itemPrefix[..(mark + 1)];
            var itemEnd = doc.LineEnd(start);
            var previousLine = lineStart > 0
                ? doc.LineStart(lineStart - (doc.Source.AsSpan(0, lineStart).EndsWith("\r\n") ? 2 : 1))
                : lineStart;
            var nextLine = itemEnd < doc.Source.Length ? itemEnd + (doc.Source.AsSpan(itemEnd).StartsWith("\r\n") ? 2 : 1) : itemEnd;

            static bool Blank(ReadOnlySpan<char> line)
            {
                return line.Trim(" >\t").IsEmpty;
            }

            var lead = previousLine < lineStart && !Blank(doc.Source.AsSpan(previousLine, doc.LineEnd(previousLine) - previousLine))
                ? quoted + doc.Newline
                : "";
            var trail = nextLine < doc.Source.Length && !Blank(doc.Source.AsSpan(nextLine, doc.LineEnd(nextLine) - nextLine))
                ? doc.Newline + quoted
                : "";
            var blank = lead + quoted + " ";
            this.Splice(lineStart, itemEnd, blank + trail, caretSource: lineStart + blank.Length);
            return true;
        }

        if (doc.Source.AsSpan(lineStart, start - lineStart).Trim().IsEmpty)
        {
            start = lineStart;
        }

        var end = item is not null ? doc.LineEnd(item.Span.Start) : part.To;
        while (end > start && doc.Source[end - 1] is '\r' or '\n')
        {
            end--;
        }

        var lineEnd = doc.LineEnd(end);
        if (doc.Source.AsSpan(end, lineEnd - end).Trim().IsEmpty)
        {
            end = lineEnd;
        }

        var separator = doc.Newline + doc.Newline;
        var before = start == 0 || doc.Source.AsSpan(0, start).EndsWith(separator) ? "" : doc.Newline;
        var after = end == doc.Source.Length || doc.Source.AsSpan(end).StartsWith(separator) ? "" : doc.Newline;
        this.Splice(start, end, before + after, caretSource: start + before.Length);
        return true;
    }

    internal bool ContinueList(CanvasParagraph part)
    {
        return this.Execute(draft => draft.ContinueListCore(part));
    }

    private bool ContinueListCore(CanvasParagraph part)
    {
        if (part.Table?.Syntax is not null && !this.CanAuthor(MarkdownPipeCellBlocks.Features))
        {
            return false;
        }

        if (part.Block?.Parent?.Syntax is ExtensionContainer || part.Block?.Syntax is IExtensionSyntax)
        {
            return false;
        }

        if (part.Prefix == "<li>")
        {
            return this.Selection.Empty && this.ExitEmptyHtmlItem(part);
        }

        if (part.HtmlItem is not null)
        {
            return this.Selection.Empty && this.ContinueHtmlItem(part);
        }

        if (!this.Selection.Empty
            || part.Table is not null
            || part.Item is not { Parent: ListBlock list } item
            || part.Kind != CanvasParagraphKind.List)
        {
            return false;
        }

        var doc = this.Document;
        var start = item.Span.Start;
        var lineStart = start;
        while (lineStart > 0 && doc.Source[lineStart - 1] is not ('\r' or '\n'))
        {
            lineStart--;
        }

        var label = part.SourceAt(0);
        if (this.ExitEmptyBlock(part))
        {
            return true;
        }

        var prefix = doc.Source[lineStart..start];
        var marker = list.IsOrdered ? NextOrdinal() : doc.Source[start].ToString();
        if (part.TaskOffset >= 0 && this.CanAuthor(MarkdownFeatures.TaskLists))
        {
            marker += " [ ]";
        }

        var difference = list.IsOrdered
            ? marker.IndexOf(list.OrderedDelimiter) - (doc.Source.IndexOf(list.OrderedDelimiter, start) - start)
            : 0;
        var until = doc.LineEnd(Math.Clamp(item.Span.End, start, doc.Source.Length));
        this.SplitInline(
            part, doc.Newline + prefix + marker + " ", true, continuation: difference == 0 ? null : (until, difference, QuoteDepth(item)));
        return true;

        string NextOrdinal()
        {
            var length = 0;
            while (start + length < label && char.IsAsciiDigit(doc.Source[start + length]))
            {
                length++;
            }

            return int.TryParse(doc.Source.AsSpan(start, length), CultureInfo.InvariantCulture, out var ordinal)
                ? ((ordinal + 1) % 1000000000).ToString(CultureInfo.InvariantCulture) + doc.Source[start + length]
                : "1.";
        }
    }

    internal bool IndentList(CanvasParagraph part, bool outdent)
    {
        return this.Execute(draft => draft.IndentListCore(part, outdent));
    }

    private bool IndentListCore(CanvasParagraph part, bool outdent)
    {
        if (part.Table?.Syntax is not null && !this.CanAuthor(MarkdownPipeCellBlocks.Features))
        {
            return false;
        }

        if (part.HtmlItem is not null)
        {
            return this.IndentHtmlItems(part, outdent);
        }

        if (part.Item is not { Parent: ListBlock list })
        {
            return false;
        }

        var doc = this.Document;
        var selected = this.Selection.Empty
            ? [part.Item]
            : doc.Parts.Where(p => p.End >= this.Selection.Start && p.Start < this.Selection.End && p.Item?.Parent == list)
                .Select(p => p.Item!).Distinct().ToArray();
        if (selected.Length == 0)
        {
            return false;
        }

        var first = selected[0];
        var firstPart = doc.Parts.First(p => p.Item == first);
        var bounds = (firstPart.Start, doc.Parts.Last(p => p.Item == selected[^1]).End);
        if (outdent && this._undo.LastOrDefault() is { IndentedItems: { } prior } indent && prior == bounds)
        {
            var original = doc.Source.Remove(indent.At, indent.Added.Length).Insert(indent.At, indent.Removed);
            this.Record(doc.Source, original, this.Selection, this.Selection, false, keepSelectAll: false);
            this.Set(original, this.Selection);
            return true;
        }

        var index = list.IndexOf(first);
        var parent = outdent ? list.Parent as ListItemBlock : index > 0 ? list[index - 1] as ListItemBlock : null;
        if (parent is null)
        {
            return true;
        }

        var difference = parent.Column - first.Column + (outdent ? 0 : MarkdownBlockFormat.ContentWidth(parent, doc.Source));
        if (difference == 0)
        {
            return true;
        }

        var start = doc.LineStart(first.Span.Start);
        var last = selected[^1];
        var end = Math.Clamp(last.Span.End + 1, last.Span.Start, doc.Source.Length);
        while (end > last.Span.Start && doc.Source[end - 1] is '\r' or '\n')
        {
            end--;
        }

        end = doc.LineEnd(end);
        var quotes = QuoteDepth(list.Parent);
        var markerPrefix = AfterQuotePrefix(doc.Source, start, first.Span.Start, quotes);
        if (doc.Source.AsSpan(markerPrefix, first.Span.Start - markerPrefix).IndexOfAnyExcept(' ', '\t') >= 0)
        {
            return true;
        }

        var source = new StringBuilder(doc.Source.Length).Append(doc.Source, 0, start);
        AppendIndentedLines(source, doc, start, end, difference, quotes);
        var changed = source.Append(doc.Source, end, doc.Source.Length - end).ToString();
        var ordinal = "";
        if (!outdent && list.IsOrdered && !parent.OfType<ListBlock>().Any(l => l.IsOrdered && l.OrderedDelimiter == list.OrderedDelimiter))
        {
            ordinal = "1";
        }

        if (outdent && list.IsOrdered && parent.Parent is ListBlock { IsOrdered: true } outer)
        {
            var at = parent.Span.Start;
            var stop = doc.Source.IndexOf(outer.OrderedDelimiter, at);
            if (stop > at && int.TryParse(doc.Source.AsSpan(at, stop - at), out var number))
            {
                ordinal = ((number + 1) % 1000000000).ToString(CultureInfo.InvariantCulture);
            }
        }

        if (ordinal.Length > 0)
        {
            var number = first.Span.Start + difference;
            var delimiter = changed.IndexOf(list.OrderedDelimiter, number);
            if (delimiter > number && changed.AsSpan(number, delimiter - number).IndexOfAnyExceptInRange('0', '9') < 0)
            {
                changed = changed.Remove(number, delimiter - number).Insert(number, ordinal);
            }
        }

        if (outdent && this._undo.LastOrDefault()?.ListSeparator is { } generated && generated.Start + generated.Length == start)
        {
            changed = changed.Remove(generated.Start, generated.Length);
        }

        var expectedDepth = ListDepth(first) + (outdent ? -1 : 1);
        var next = this.Project(changed);
        (int, int)? separator = null;
        if (!AtExpectedDepth(next))
        {
            // Empty items and ordered markers other than 1 cannot interrupt a paragraph.
            if (outdent || !list.IsOrdered && firstPart.Length != 0)
            {
                return true;
            }

            var blank = doc.Source[start..markerPrefix].TrimEnd() + doc.Newline;
            changed = changed.Insert(start, blank);
            next = this.Project(changed);
            if (!AtExpectedDepth(next))
            {
                return true;
            }

            separator = (start, blank.Length);
        }

        this.Record(
            doc.Source, changed, this.Selection, this.Selection, false, separator, indentedItems: outdent ? null : bounds,
            keepSelectAll: false);
        this.Document = next;
        this._wholeDocument = false;
        this.Changed?.Invoke(this, EventArgs.Empty);
        return true;

        bool AtExpectedDepth(MarkdownCanvasDocument candidate)
        {
            return candidate.Text == doc.Text && candidate.PartAt(firstPart.Start).Item is { } moved && ListDepth(moved) == expectedDepth;
        }

        static int ListDepth(ListItemBlock item)
        {
            var depth = 0;
            for (Block? at = item; at is not null; at = at.Parent)
            {
                if (at is ListItemBlock)
                {
                    depth++;
                }
            }

            return depth;
        }
    }

    private static void AppendIndentedLines(
        StringBuilder source,
        MarkdownCanvasDocument doc,
        int start,
        int end,
        int difference,
        int quotes)
    {
        for (var line = start; line < end;)
        {
            var lineEnd = doc.LineEnd(line);
            var indent = AfterQuotePrefix(doc.Source, line, lineEnd, quotes);
            var body = indent;
            while (body < lineEnd && doc.Source[body] is ' ' or '\t')
            {
                body++;
            }

            if (body == lineEnd)
            {
                source.Append(doc.Source, line, body - line);
            }
            else if (difference > 0)
            {
                source.Append(doc.Source, line, body - line).Append(' ', difference);
            }
            else
            {
                var column = 0;
                for (var i = line; i < indent; i++)
                {
                    column = Advance(column, doc.Source[i]);
                }

                var width = column;
                for (var i = indent; i < body; i++)
                {
                    width = Advance(width, doc.Source[i]);
                }

                var target = Math.Max(column, width + difference);
                var keep = indent;
                while (keep < body && Advance(column, doc.Source[keep]) <= target)
                {
                    column = Advance(column, doc.Source[keep++]);
                }

                source.Append(doc.Source, line, keep - line).Append(' ', target - column);
            }

            line = lineEnd;
            if (line < end)
            {
                line += doc.Source.AsSpan(line).StartsWith("\r\n") ? 2 : 1;
            }

            source.Append(doc.Source, body, line - body);
        }

        static int Advance(int column, char value)
        {
            return value == '\t' ? column + 4 - column % 4 : column + 1;
        }
    }

    private static int AfterQuotePrefix(string source, int line, int limit, int depth)
    {
        var at = line;
        for (var i = 0; i < depth; i++)
        {
            var marker = at;
            while (marker < limit && source[marker] is ' ' or '\t')
            {
                marker++;
            }

            if (marker == limit || source[marker] != '>')
            {
                break;
            }

            at = marker + 1;
            if (at < limit && source[at] is ' ' or '\t')
            {
                at++;
            }
        }

        return at;
    }

    private static int QuoteDepth(Block? block)
    {
        var depth = 0;
        for (; block is not null; block = block.Parent)
        {
            if (block is QuoteBlock)
            {
                depth++;
            }
        }

        return depth;
    }

    private MarkdownCanvasDocument ProtectTypedBlock(CanvasParagraph before, MarkdownCanvasDocument next, ref int caret, ref int tracked)
    {
        var after = next.PartAt(next.PositionAtSource(caret));
        var source = next.Source;
        var marker = -1;
        var escape = "\\";
        if (after.Item is { Parent: ListBlock list } item
            && before.Item?.Span.Start != item.Span.Start
            && !this.FormattingPolicy.Allows(
                list.IsOrdered ? MarkdownBlockFormatOptions.OrderedLists : MarkdownBlockFormatOptions.BulletedLists))
        {
            marker = item.Span.Start;
            while (marker < source.Length && char.IsAsciiDigit(source[marker]))
            {
                marker++;
            }
        }
        else if (after.Heading > 0
                 && before.Heading == 0
                 && !this.FormattingPolicy.Allows(MarkdownBlockFormatOptions.Headings)
                 && after.Block?.Syntax is HeadingBlock heading)
        {
            marker = heading.Span.Start;
            if (heading.IsSetext)
            {
                marker = heading.Span.End;
                while (marker > 0 && source[marker - 1] == source[heading.Span.End])
                {
                    marker--;
                }
            }
        }
        else if (after.Kind == CanvasParagraphKind.Rule
                 && before.Kind != after.Kind
                 && !this.FormattingPolicy.Allows(MarkdownBlockFormatOptions.ThematicBreaks))
        {
            marker = after.Block?.Syntax.Span.Start ?? after.From;
        }
        else if (after.Kind == CanvasParagraphKind.Code
                 && before.Kind != after.Kind
                 && !this.FormattingPolicy.Allows(MarkdownBlockFormatOptions.CodeBlocks))
        {
            marker = after.Block?.Syntax.Span.Start ?? after.From;
            if (marker < source.Length && source[marker] is ' ' or '\t')
            {
                escape = source[marker] == ' ' ? "&#32;" : "&#9;";
            }
        }

        if (marker < 0 || marker >= source.Length)
        {
            return next;
        }

        var count = escape.Length == 1 ? 0 : 1;
        if (caret > marker)
        {
            caret += escape.Length - count;
        }

        if (tracked > marker)
        {
            tracked += escape.Length - count;
        }

        return this.Project(source.Remove(marker, count).Insert(marker, escape));
    }

    private static bool IsBulletMarker(char value)
    {
        return value is '-' or '+' or '*';
    }

    private bool NeedsListMarkerSpace(CanvasParagraph part, int at, string value, bool typed)
    {
        if (part is not { Kind: CanvasParagraphKind.List, Length: 0, IsHtml: false, Item: { } item }
            || value.Length == 0
            || char.IsWhiteSpace(value[0]))
        {
            return false;
        }

        var doc = this.Document;
        var start = item.Span.Start;
        if (at <= start || at != doc.LineEnd(start) || char.IsWhiteSpace(doc.Source[at - 1]))
        {
            return false;
        }

        if (at == start + 1 && IsBulletMarker(doc.Source[start]))
        {
            // Consecutive markers can still form punctuation or a thematic break.
            return !typed || value[0] != doc.Source[start];
        }

        return !this._typing;
    }

    private MarkdownCanvasDocument? TryTypedListMarker(string source, int inputStart, ref int caret)
    {
        // Formatting cleanup can remove delimiters before the original insertion point.
        if (inputStart > caret)
        {
            return null;
        }

        // The asterisk and its space may arrive in separate native text commits.
        var start = this._typing ? Math.Max(0, inputStart - 2) : inputStart;
        var index = source.AsSpan(start, caret - start).IndexOf("\\* ", StringComparison.Ordinal);
        MarkdownCanvasDocument? list = null;
        if (index >= 0 && this.FormattingPolicy.Allows(MarkdownBlockFormatOptions.BulletedLists))
        {
            var escape = start + index;
            var bullet = this.Project(source.Remove(escape, 1));
            if (bullet.Parts.Any(p => p.Item?.Span.Start == escape))
            {
                list = bullet;
                source = bullet.Source;
                if (escape < inputStart)
                {
                    inputStart--;
                }

                caret--;
            }
        }

        // Only the space completing a typed checkbox can turn literal brackets into a task.
        if (!this.CanAuthor(MarkdownFeatures.TaskLists) || !this.FormattingPolicy.Allows(MarkdownBlockFormatOptions.BulletedLists))
        {
            return list;
        }

        var scan = Math.Max(0, inputStart - 5);
        var prefix = source.AsSpan(scan, caret - scan);
        var close = prefix.IndexOf(@"\] ", StringComparison.Ordinal);
        if (close < 3)
        {
            return list;
        }

        var marker = scan + close - 3;
        if (source[marker] != '\\'
            || source[marker + 1] != '['
            || source[marker + 2] is not (' ' or 'x' or 'X')
            || marker + 5 < inputStart
            || marker + 4 < inputStart && !this._typing)
        {
            return list;
        }

        var label = MarkdownTaskListParser.LabelStart(source, marker + 5);
        var written = MarkdownTaskListParser.WriteLabel(source, label, inputStart <= label + 2 && caret > label + 2);
        var task = this.Project(written.Remove(marker + 3, 1).Remove(marker, 1));
        if (task.Parts.Any(p => p.TaskOffset == marker + 1))
        {
            caret += (caret > label ? written.Length - source.Length : 0) - 2;
            return task;
        }

        return list;
    }

    private MarkdownCanvasDocument KeepEmptyListNesting(
        CanvasParagraph part,
        MarkdownCanvasDocument updated,
        ref int caret,
        out (int Start, int Length)? separator)
    {
        separator = null;
        var item = part.Item!;
        var marker = item.Span.Start;
        var doc = this.Document;
        var start = doc.LineStart(marker);

        bool HasItem(MarkdownCanvasDocument candidate, int at)
        {
            return candidate.Parts.Any(p => p.Item?.Span.Start == at && p.Depth == part.Depth);
        }

        if (part.Length == 0)
        {
            if (this._undo.LastOrDefault()?.ListSeparator is not { } gap || gap.Start + gap.Length != start)
            {
                return updated;
            }

            var compact = this.Project(updated.Source.Remove(gap.Start, gap.Length));
            if (compact.Text != updated.Text || !HasItem(compact, marker - gap.Length))
            {
                return updated;
            }

            caret -= gap.Length;
            return compact;
        }

        if (HasItem(updated, marker))
        {
            return updated;
        }

        var blank = doc.Source[start..marker].TrimEnd(' ', '\t') + doc.Newline;
        var expanded = this.Project(updated.Source.Insert(start, blank));
        if (!HasItem(expanded, marker + blank.Length))
        {
            return updated;
        }

        caret += blank.Length;
        separator = (start, blank.Length);
        return expanded;
    }

    internal bool MoveImage(int position, bool trailing)
    {
        return this.Execute(draft => draft.MoveImageCore(position, trailing));
    }

    private bool MoveImageCore(int position, bool trailing)
    {
        var doc = this.Document;
        var before = this.Selection;
        if (before.End - before.Start != 1 || position >= before.Start && position <= before.End)
        {
            return false;
        }

        var from = doc.PartAt(before.Start);
        var run = from.Runs.FirstOrDefault(r => r.Image is not null && r.Start == before.Start - from.Start);
        if (run is null)
        {
            return false;
        }

        var to = doc.PartAt(position);
        if (to.Table?.IsFrontMatter == true
            || to.Kind is CanvasParagraphKind.Code or CanvasParagraphKind.Source or CanvasParagraphKind.Rule)
        {
            return false;
        }

        var wrapper = from.Markup.FirstOrDefault(g => g.Address is not null && g.Start == run.Start && g.End == run.Start + 1);
        var left = wrapper.To > wrapper.From ? wrapper.From : run.From;
        var right = wrapper.To > wrapper.From ? wrapper.To : run.To;
        var at = to.SourceAt(position - to.Start, trailing);
        if (at >= left && at <= right)
        {
            return false;
        }

        var raw = doc.Source[left..right];
        var markup = to.IsHtml && raw.TrimStart().StartsWith('<') ? raw : this.Encode(raw, true, to, doc.Newline);
        var offset = at < left ? at : at - (right - left);
        var source = doc.Source.Remove(left, right - left).Insert(offset, markup);
        var next = this.Project(source);
        var moved = next.Parts.SelectMany(p => p.Runs.Where(r => r.Image is not null && r.From >= offset && r.To <= offset + markup.Length)
            .Select(r => p.Start + r.Start)).DefaultIfEmpty(-1).First();
        if (moved < 0)
        {
            return false;
        }

        var after = new CanvasSelection(moved, moved + 1);
        this.Record(doc.Source, source, before, after, false);
        this.Document = next;
        this.Selection = after;
        this.Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private void Splice(int from, int to, string text, bool selectImage = false, int? caretSource = null)
    {
        var old = this.Document;
        var next = this.Project(old.Source.Remove(from, to - from).Insert(from, text));
        var target = caretSource ?? from + text.Length;
        var at = next.PositionAtSource(target);
        var line = next.PartAt(at);
        if (line.TaskOffset >= from && line.Start == at)
        {
            var written = MarkdownTaskListParser.WriteLabel(next.Source, line.TaskOffset + 2);
            if (written != next.Source)
            {
                next = this.Project(written);
            }
        }

        var selection = new CanvasSelection(at, at);
        if (selectImage)
        {
            var start = next.PositionAtSource(from);
            var part = next.PartAt(start);
            if (part.Runs.Any(r => r.From == from && r.Image is not null && part.Start + r.Start == start))
            {
                selection = new(start, start + 1);
            }
        }

        this.CommitEdit(next, selection);
    }
}
