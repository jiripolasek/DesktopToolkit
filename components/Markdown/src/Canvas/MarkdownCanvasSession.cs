// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.Immutable;
using System.Text;
using Markdig.Syntax;

namespace JPSoftworks.DesktopToolkit.Controls;

internal readonly record struct CanvasSelection(int Anchor, int Active)
{
    internal int Start => Math.Min(this.Anchor, this.Active);

    internal int End => Math.Max(this.Anchor, this.Active);

    internal bool Empty => this.Anchor == this.Active;

    internal bool Covers(MarkdownCanvasDocument document)
    {
        return this.Start == 0 && this.End == document.Text.Length;
    }
}

internal readonly record struct CanvasSelectionState(
    MarkdownCanvasDocument Document,
    CanvasSelection Range,
    bool EntireDocument,
    MarkdownBlock? Block = null)
{
    internal MarkdownSelection Capture()
    {
        return new(this.Document, this.Range, this.EntireDocument, this.Block);
    }
}

internal sealed partial class MarkdownCanvasSession
{
    internal event EventHandler? Changed;

    internal event EventHandler? SelectionChanged;

    private ImmutableList<Edit> _undo = ImmutableList<Edit>.Empty;
    private ImmutableStack<Edit> _redo = ImmutableStack<Edit>.Empty;
    private MarkdownCanvasDocument? _compositionBase;
    private CanvasSelection _compositionSelection;
    private bool _compositionWholeDocument;
    private CanvasBlock? _compositionBlock;
    private bool _typing;
    private bool _wholeDocument;
    private CanvasSelection _selection;
    private MarkdownFeatures _writeFeatures = MarkdownConfiguration.DefaultWriteFeatures;

    private bool WholeDocumentSelected => this._wholeDocument && this.Selection.Covers(this.Document);

    internal MarkdownCanvasDocument Document { get; private set; } = new(MarkdownDocumentSnapshot.Empty, editing: true);

    internal MarkdownCodeFenceStyle CodeFenceStyle { get; set; } = MarkdownConfiguration.DefaultCodeFenceStyle;

    internal MarkdownFormattingPolicy FormattingPolicy { get; private set; } = MarkdownFormattingPolicy.Default;

    internal MarkdownFeatures AuthoringFeatures => MarkdownConfiguration.AuthorableFeatures(
        this.Document.Snapshot.ReadFeatures, this._writeFeatures, this.FormattingPolicy);

    internal CanvasBlock? SelectedBlock { get; private set; }

    internal CanvasSelection Selection
    {
        get => this._selection;
        private set
        {
            this._selection = value;
            this.SelectedBlock = null;
            this._wholeDocument &= value.Covers(this.Document);
        }
    }

    internal CanvasSelectionState CommittedSelection => this._compositionBase is { } original
        ? new(original, this._compositionSelection, this._compositionWholeDocument, this._compositionBlock?.Preview?.Block)
        : new(this.Document, this.Selection, this.WholeDocumentSelected, this.SelectedBlock?.Preview?.Block);

    internal bool IsComposing => this._compositionBase is not null;

    internal bool CanUndo => this._undo.Count > 0;

    internal bool CanRedo => !this._redo.IsEmpty;

    internal bool CanAuthor(MarkdownFeatures feature)
    {
        return (this.AuthoringFeatures & feature) == feature;
    }

    private MarkdownCanvasSession Stage(MarkdownCanvasDocument document, CanvasSelection selection = default, bool wholeDocument = false)
    {
        return new()
        {
            Document = document,
            Selection = selection,
            _wholeDocument = wholeDocument,
            _draft = true,
            _writeFeatures = this._writeFeatures,
            FormattingPolicy = this.FormattingPolicy,
            CodeFenceStyle = this.CodeFenceStyle,
        };
    }

    private MarkdownCanvasDocument Project(string source, MarkdownDetailsState? state = null, int mathEnd = -1)
    {
        return MarkdownCanvasDocument.Build(
            this.Document.Snapshot.WithText(source, edit: true, mathEnd: mathEnd), this.Document.Editing, this.Recovery,
            detailsState: state ?? this.Document.DetailsState.ForEdit(this.Document.Source, source),
            showFrontMatter: this.Document.ShowFrontMatter);
    }

    internal void SetDisclosure(CanvasBlock group, bool expanded)
    {
        this.Execute(draft => draft.SetDisclosureCore(group, expanded));
    }

    private void SetDisclosureCore(CanvasBlock group, bool expanded)
    {
        var doc = this.Document;
        if (group.Document != doc || group.HtmlTag is not { } tag || group.Expanded == expanded)
        {
            return;
        }

        var state = doc.DetailsState.WithExpanded(tag, group.InitiallyOpen, expanded);
        this.Reproject(
            MarkdownCanvasDocument.Build(
                doc.Snapshot, doc.Editing, log: this.Recovery, detailsState: state, showFrontMatter: doc.ShowFrontMatter));
    }

    internal CanvasBlock? DisclosureAround(int source)
    {
        return this.Document.Disclosures.Where(group => group.HtmlTag is { } tag && tag.From <= source && source < tag.To)
            .MaxBy(group => group.HtmlTag!.From);
    }

    internal bool SetDisclosureDefault(CanvasBlock group, bool open)
    {
        return this.Execute(draft => draft.SetDisclosureDefaultCore(group, open));
    }

    // Adds or removes the bare open attribute on the details tag.
    private bool SetDisclosureDefaultCore(CanvasBlock group, bool open)
    {
        var doc = this.Document;
        if (group.Document != doc || group.HtmlTag is not { } tag || group.InitiallyOpen == open || !this.CanAuthor(MarkdownFeatures.Html))
        {
            return false;
        }

        var source = doc.Source;
        var opening = source[tag.From..tag.OpenEnd];
        string replacement;
        if (open)
        {
            var tail = opening.LastIndexOf('>');
            if (tail < 0)
            {
                return false;
            }

            while (tail > 0 && char.IsWhiteSpace(opening[tail - 1]))
            {
                tail--;
            }

            replacement = opening.Insert(tail, " open");
        }
        else
        {
            replacement = MarkdownHtmlAttributes.Update(opening, true, ("open", "", "", false));
        }

        if (replacement == opening)
        {
            return false;
        }

        var updated = string.Concat(source.AsSpan(0, tag.From), replacement, source.AsSpan(tag.OpenEnd));
        var next = this.Project(updated);
        var caret = next.Snap(this.Selection.Active);
        var after = new CanvasSelection(caret, caret);
        this.Record(source, updated, this.Selection, after, false);
        this.Document = next;
        this.Selection = after;
        this.Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    internal void RevealDisclosures(int source)
    {
        this.Execute(draft => draft.RevealDisclosuresCore(source));
    }

    private void RevealDisclosuresCore(int source)
    {
        var next = this.Document.RevealDisclosures(source);
        if (next != this.Document)
        {
            this.Reproject(next);
        }
    }

    internal bool TrySetSelection(MarkdownSelection selection)
    {
        return this.Execute(draft => draft.TrySetSelectionCore(selection));
    }

    private bool TrySetSelectionCore(MarkdownSelection selection)
    {
        var doc = this.Document;
        if (this.IsComposing
            || doc.Snapshot != selection.Document
            || selection.AnchorSourceOffset < doc.BodyStart
            || selection.ActiveSourceOffset < doc.BodyStart)
        {
            return false;
        }

        var next = selection.RevealEndpoints(doc);
        var block = selection.Block is { } node ? next.PreviewOwnerAt(node.SourceStart) : null;
        if (selection.Block != block?.Preview?.Block)
        {
            return false;
        }

        var range = block?.Selection ?? selection.Resolve(next);
        if (next != doc)
        {
            this.Reproject(next, range, selection.IsEntireDocument, block);
        }
        else if (range != this.Selection || selection.IsEntireDocument != this.WholeDocumentSelected || block != this.SelectedBlock)
        {
            this.Select(range.Anchor, range.Active, selection.IsEntireDocument, block);
        }

        return true;
    }

    internal void SetFeatures(
        MarkdownFeatures read,
        MarkdownFeatures write,
        IMarkdownEmojiProvider? emojiProvider = null,
        bool showFrontMatter = true,
        MarkdownFormattingPolicy? formattingPolicy = null,
        MarkdownExtensionRegistry? registry = null)
    {
        this.Execute(draft => draft.SetFeaturesCore(read, write, emojiProvider, showFrontMatter, formattingPolicy, registry));
    }

    private void SetFeaturesCore(
        MarkdownFeatures read,
        MarkdownFeatures write,
        IMarkdownEmojiProvider? emojiProvider,
        bool showFrontMatter,
        MarkdownFormattingPolicy? formattingPolicy,
        MarkdownExtensionRegistry? registry)
    {
        var doc = this.Document;
        formattingPolicy ??= MarkdownFormattingPolicy.Default;
        if (read != doc.Snapshot.ReadFeatures || write != this._writeFeatures || formattingPolicy != this.FormattingPolicy)
        {
            this._typingFormat = this._compositionFormat = null;
        }

        this.FormattingPolicy = formattingPolicy;
        this._writeFeatures = write;
        var reparse = doc.Snapshot.ReadFeatures != read
                      || !ReferenceEquals(doc.Snapshot.EmojiProvider, emojiProvider)
                      || doc.Snapshot.Registry != registry;
        if (!reparse && doc.ShowFrontMatter == showFrontMatter)
        {
            return;
        }

        this.CancelComposition();
        doc = this.Document;
        var snapshot = reparse ? MarkdownDocumentSnapshot.Parse(doc.Source, read, emojiProvider, registry) : doc.Snapshot;
        this.Reproject(
            MarkdownCanvasDocument.Build(
                snapshot, doc.Editing, log: this.Recovery, detailsState: doc.DetailsState, showFrontMatter: showFrontMatter));
    }

    internal void Present(MarkdownDocumentSnapshot snapshot, bool showFrontMatter)
    {
        this.Execute(draft => draft.PresentCore(snapshot, showFrontMatter));
    }

    private void PresentCore(MarkdownDocumentSnapshot snapshot, bool showFrontMatter)
    {
        var doc = this.Document;
        if (doc.Snapshot == snapshot && doc.ShowFrontMatter == showFrontMatter)
        {
            return;
        }

        this.Reproject(
            MarkdownCanvasDocument.Build(
                snapshot, editing: false, log: this.Recovery, detailsState: doc.DetailsState.ForEdit(doc.Source, snapshot.Text),
                showFrontMatter: showFrontMatter));
    }

    internal void SetEditable(bool editing)
    {
        this.Execute(draft => draft.SetEditableCore(editing));
    }

    private void SetEditableCore(bool editing)
    {
        var doc = this.Document;
        if (doc.Editing == editing)
        {
            return;
        }

        this.Reproject(
            MarkdownCanvasDocument.Build(
                doc.Snapshot, editing, log: this.Recovery, detailsState: doc.DetailsState, showFrontMatter: doc.ShowFrontMatter));
    }

    private void Reproject(
        MarkdownCanvasDocument next,
        CanvasSelection? selection = null,
        bool? entireDocument = null,
        CanvasBlock? block = null)
    {
        this._typingFormat = null;
        var selectAll = entireDocument ?? this.WholeDocumentSelected;
        this.Selection = selection ?? Remap(this.Document, next, this.Selection);
        this.SelectedBlock = block;
        this._wholeDocument = selectAll && this.Selection.Covers(next);
        this._typing = false;
        this.Document = next;
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    private static CanvasSelection Remap(MarkdownCanvasDocument from, MarkdownCanvasDocument to, CanvasSelection selection)
    {
        if (from.Snapshot == to.Snapshot)
        {
            return new MarkdownSelection(from, selection, false).Resolve(to);
        }

        int Map(int at)
        {
            var part = from.PartAt(at);
            return to.PositionAtSource(part.SourceAt(at - part.Start));
        }

        return new(Map(selection.Anchor), Map(selection.Active));
    }

    private void CommitEdit(MarkdownCanvasDocument next, CanvasSelection selection, bool record = true, bool typing = false)
    {
        if (record)
        {
            this.Record(
                this.Document.Source, next.Source, this.Selection, selection, typing, afterDetails: next.DetailsState,
                keepSelectAll: false);
        }

        this.Document = next;
        this.Selection = selection;
        this._wholeDocument = false;
        this._typingFormat = null;
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    internal void Load(string source)
    {
        this.Load(this.Document.Snapshot.WithText(source));
    }

    internal void Load(MarkdownDocumentSnapshot snapshot)
    {
        this.Execute(draft => draft.LoadCore(snapshot));
    }

    private void LoadCore(MarkdownDocumentSnapshot snapshot)
    {
        this._typingFormat = this._compositionFormat = null;
        this._compositionBase = null;
        this._compositionBlock = null;
        this._typing = false;
        this._undo = this._undo.Clear();
        this._redo = this._redo.Clear();
        this._wholeDocument = false;
        this.Document = MarkdownCanvasDocument.Build(
            snapshot, this.Document.Editing, this.Recovery, showFrontMatter: this.Document.ShowFrontMatter);
        this.Selection = default;
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    internal bool Select(int anchor, int active, bool entireDocument = false, CanvasBlock? block = null)
    {
        this._typing = false;
        var next = new CanvasSelection(this.Document.Snap(anchor), this.Document.Snap(active));
        var unchanged = next == this.Selection && entireDocument == this.WholeDocumentSelected && this.SelectedBlock == block;
        this._wholeDocument = entireDocument;
        if (!this._draft && !unchanged)
        {
            this._version++;
        }

        if (unchanged)
        {
            return false;
        }

        if (next != this.Selection)
        {
            this._typingFormat = null;
        }

        this.Selection = next;
        this.SelectedBlock = block;
        this.Notify(this.SelectionChanged, nameof(this.SelectionChanged));
        return true;
    }

    internal int Step(int position, bool forward, bool word = false)
    {
        var text = this.Document.Text;
        var adjacent = Math.Clamp(position + (forward ? 1 : -1), 0, text.Length);
        if (!word && this.Document.SimpleBoundary(position) && this.Document.SimpleBoundary(adjacent))
        {
            return adjacent;
        }

        var stops = this.Document.Graphemes;
        var index = Array.BinarySearch(stops, position);
        if (index < 0)
        {
            index = ~index;
        }

        if (forward)
        {
            if (index >= stops.Length)
            {
                return text.Length;
            }

            if (word)
            {
                var letter = char.IsLetterOrDigit(text[stops[index]]);
                while (++index < stops.Length
                       && !this.Document.IsTokenEdge(stops[index])
                       && !char.IsWhiteSpace(text[stops[index]])
                       && char.IsLetterOrDigit(text[stops[index]]) == letter)
                {
                }

                while (index < stops.Length && char.IsWhiteSpace(text[stops[index]]))
                {
                    index++;
                }
            }
            else
            {
                index++;
            }

            return index == stops.Length ? text.Length : stops[index];
        }

        if (index == 0)
        {
            return 0;
        }

        index--;
        if (word)
        {
            while (index > 0 && char.IsWhiteSpace(text[stops[index]]))
            {
                index--;
            }

            var letter = char.IsLetterOrDigit(text[stops[index]]);
            while (index > 0
                   && !this.Document.IsTokenEdge(stops[index])
                   && !char.IsWhiteSpace(text[stops[index - 1]])
                   && char.IsLetterOrDigit(text[stops[index - 1]]) == letter)
            {
                index--;
            }
        }

        return stops[index];
    }

    internal void BeginComposition()
    {
        if (this.IsComposing)
        {
            return;
        }

        this._typing = false;
        this._compositionBase = this.Document;
        this._compositionSelection = this.Selection;
        this._compositionWholeDocument = this.WholeDocumentSelected;
        this._compositionBlock = this.SelectedBlock;
        this._compositionFormat = this.CurrentTypingFormat;
    }

    internal void Compose(string text, bool commit)
    {
        this.Execute(draft => draft.ComposeCore(text, commit), commit ? text : null);
    }

    private void ComposeCore(string text, bool commit)
    {
        if (this._compositionBase is not { } original)
        {
            return;
        }

        this.Document = original;
        this.Selection = this._compositionSelection;
        this.SelectedBlock = this._compositionBlock;
        this._wholeDocument = this._compositionWholeDocument;
        this._typingFormat = this._compositionFormat;
        if (commit)
        {
            this._compositionBase = null;
            this._compositionFormat = null;
            this._compositionBlock = null;
        }

        if (text.Length == 0)
        {
            this.Changed?.Invoke(this, EventArgs.Empty);
            return;
        }

        this.Replace(text, typing: commit, record: commit);
    }

    internal void CancelComposition()
    {
        this.Execute(draft => draft.CancelCompositionCore());
    }

    private void CancelCompositionCore()
    {
        if (this.IsComposing)
        {
            this.Compose(string.Empty, true);
        }
    }

    internal bool Replace(string value, bool markdown = false, bool typing = false, bool record = true, bool literalPaste = false)
    {
        return this.ExecuteEdit(
            draft => draft.ReplaceCore(value, markdown, typing, record, literalPaste), typing && !markdown && record ? value : null);
    }

    private void ReplaceCore(string value, bool markdown, bool typing, bool record, bool literalPaste)
    {
        if (!markdown
            && (typing || this.IsComposing)
            && this.CurrentTypingFormat is { } pending
            && value.Length > 0
            && value.AsSpan().IndexOfAny('\r', '\n') < 0
            && this.TypeWithFormat(pending, value, record))
        {
            return;
        }

        this._typingFormat = null;
        this.ReplaceSelection(value, markdown, typing, record, 0, literalPaste: literalPaste);
    }

    internal string BrowserMarkup(MarkdownHtmlPaste fragment, MarkdownConfiguration? configuration, Guid? ownerId = null)
    {
        var selection = this.Selection;
        var doc = this.Document;
        var part = doc.PartAt(selection.Start);
        var split = fragment.ContainsLink ? this.EnclosingLink(part) : null;
        var markdown = fragment.ToMarkdown(
            this.AuthoringFeatures, configuration, this.RetainedInlineStyle(part, split), this.CodeFenceStyle,
            selection.Start > part.Start ? doc.Text[selection.Start - 1] : ' ', selection.End < part.End ? doc.Text[selection.End] : ' ',
            ownerId);
        markdown = this.FilterFormatting(markdown);
        if (markdown.Length == 0)
        {
            return "";
        }

        if (part.Cell is null && !part.IsHtml)
        {
            if (selection.Start > part.Start && fragment.HasBlockEdge(first: true))
            {
                markdown = "\n\n" + markdown;
            }

            if (selection.End < doc.PartAt(selection.End).End && fragment.HasBlockEdge(first: false))
            {
                markdown += "\n\n";
            }
        }

        return markdown.ReplaceLineEndings(doc.Newline);
    }

    private string FilterFormatting(string value)
    {
        return MarkdownFormatting.StripDisallowed(
            value, this.FormattingPolicy, this.Document.Snapshot.ReadFeatures, this.Document.Snapshot.EmojiProvider,
            this.Document.Snapshot.Registry);
    }

    internal bool Paste(string value, bool markdown, bool plainText = false, Func<string, bool>? shouldLink = null)
    {
        return this.ExecuteEdit(draft => draft.PasteCore(value, markdown, plainText, shouldLink), markdown ? null : value);
    }

    private void PasteCore(string value, bool markdown, bool plainText, Func<string, bool>? shouldLink)
    {
        var doc = this.Document;
        var block = doc.PartAt(this.Selection.Start);
        if (this.InCodeBlock(block))
        {
            this.Replace(value);
            return;
        }

        if (markdown)
        {
            value = this.FilterFormatting(value);
            if (value.Length == 0)
            {
                return;
            }
        }

        if (!markdown && value.Length > 0)
        {
            var code = this.InlineState().Active.HasFlag(MarkdownStyle.Code);
            if (code)
            {
                value = value.ReplaceLineEndings(" ");
            }

            if (this.CurrentTypingFormat is { } pending
                && !value.AsSpan().ContainsAny('\r', '\n')
                && (pending.Mask.HasFlag(MarkdownStyle.Code) || !value.Contains('$') && this.HasMathOpening(block, out _))
                && this.TypeWithFormat(pending, value, true, joinTyping: false))
            {
                return;
            }

            if (code)
            {
                this.Replace(value);
                return;
            }
        }

        if (plainText)
        {
            this.Replace(value, literalPaste: true);
            return;
        }

        if (!this.Selection.Empty && this.TryPasteLink(block, value, shouldLink))
        {
            return;
        }

        var empty = this.Selection.Empty && block is { Length: 0, IsHtml: false, Table: null, Definition: null };
        var emptyItem = !this._wholeDocument && empty && block is { Kind: CanvasParagraphKind.List, Marker.Length: > 0, Item: not null };
        var body = this._wholeDocument || empty && block is { Kind: CanvasParagraphKind.Paragraph, Item: null };
        if (this.FormattingPolicy.Allows(MarkdownBlockFormatOptions.BulletedLists)
            && this.CanAuthor(MarkdownFeatures.TaskLists)
            && (emptyItem || body && !markdown)
            && MarkdownTaskListParser.TryReadChecklist(value, doc.Snapshot.ReadFeatures, out var marker))
        {
            var line = value.TrimEnd('\r', '\n');
            if (emptyItem && marker >= 0 && line.AsSpan().IndexOfAny('\r', '\n') < 0)
            {
                var from = block.TaskOffset >= 0 ? block.TaskOffset - 1 : block.Insertion;
                var padding = from > 0 && doc.Source[from - 1] is not (' ' or '\t') ? " " : "";
                this.Splice(from, block.Insertion, padding + line[marker..]);
                return;
            }

            markdown = markdown || body;
        }

        if (!markdown
            && this.CanAuthor(MarkdownFeatures.Footnotes)
            && value.Contains("[^", StringComparison.Ordinal)
            && value.Contains("]:", StringComparison.Ordinal)
            && (body
                || block is { Kind: CanvasParagraphKind.Paragraph, Table: null, IsHtml: false, Item: null } && this.CanInsertFootnote())
            && MarkdownSyntax.Parse(value, doc.Snapshot.ReadFeatures, doc.Snapshot.EmojiProvider)
                ?.OfType<Markdig.Extensions.Footnotes.FootnoteGroup>().Any()
            == true)
        {
            markdown = true;
        }

        this.Replace(value, markdown, literalPaste: !markdown);
    }

    private int ReplaceSelection(
        string value,
        bool markdown,
        bool typing,
        bool record,
        int trackedSource,
        bool? asCode = null,
        int? insertionSource = null,
        bool literalPaste = false,
        string? pipeCellHtml = null,
        bool browserMarkup = false)
    {
        var doc = this.Document;
        var before = this.Selection;
        if (!this._wholeDocument
            && this.SelectedBlock is { } selected
            && (selected.Preview is not null || selected.Parent is null && selected.Syntax is ListBlock or QuoteBlock or CodeBlock))
        {
            return this.ReplaceSelectedBlock(selected, value, markdown, typing, record, trackedSource, literalPaste);
        }

        var part = doc.PartAt(before.Start);
        var local = before.Start - part.Start;
        if (!this._wholeDocument
            && part.Table?.Syntax is not null
            && part.Prefix == "<li>"
            && !this.CanAuthor(MarkdownPipeCellBlocks.Features))
        {
            return trackedSource;
        }

        if (!this._wholeDocument
            && part.Block?.Syntax is Markdig.Extensions.Yaml.YamlFrontMatterBlock
            && !this.CanAuthor(MarkdownFeatures.FrontMatter))
        {
            return trackedSource;
        }

        if (!this._wholeDocument && part.TableRoot?.IsFrontMatter == true)
        {
            return this.ReplaceMetadataSelection(part, value, markdown, typing, record, trackedSource);
        }

        if (!this._wholeDocument
            && !before.Empty
            && this.WholeBlocks() is { } span
            && span.First.IsList
            && span.First == span.Last
            && span.First.First < span.First.Last)
        {
            return this.ReplaceSelectedBlock(span.First, value, markdown, typing, record, trackedSource, literalPaste);
        }

        if (this.InCodeBlock(part))
        {
            return this.ReplaceCodeBlock(part, value, record, typing, trackedSource);
        }

        var typed = !markdown && asCode != true && (typing || this.IsComposing);
        var mathInput = (!markdown || browserMarkup) && asCode != true
            && doc.Snapshot.Registry?.MathRenderer is not null
            && (this._wholeDocument || !part.UsesHtmlInlines && part.Kind is not (CanvasParagraphKind.Code or CanvasParagraphKind.Source));
        if (mathInput && typed && before.Empty && value.StartsWith('$'))
        {
            // Deleting the final dollar of a quoted formula exposes a temporary code span.
            var quoted = part.Markup.FirstOrDefault(g => g.IsCodeSpan && g.End == local && g.From > part.From
                && doc.Source[g.From - 1] == '$');
            if (quoted.IsCodeSpan)
            {
                insertionSource = quoted.To;
            }
        }

        if (!markdown && !this._wholeDocument && insertionSource is null
            && this.TryReplaceCode(part, value, asCode, typing, record, ref trackedSource))
        {
            return trackedSource;
        }

        var at = insertionSource ?? part.SourceAt(local);
        if (before.Empty && value.Length > 0 && char.IsWhiteSpace(value[0]) && !part.UsesHtmlInlines)
        {
            foreach (var group in part.Markup.Where(g => g.End == local))
            {
                at = Math.Max(at, group.To);
            }
        }

        var startsBullet = typed
                           && this.FormattingPolicy.Allows(MarkdownBlockFormatOptions.BulletedLists)
                           && before.Empty
                           && part is { Kind: CanvasParagraphKind.Paragraph, Length: 0, Table: null, IsHtml: false }
                           && value.Length > 0
                           && IsBulletMarker(value[0])
                           && (value.Length == 1 || value[1] != value[0]);
        var cellHtml = pipeCellHtml
                       ?? (markdown
                           && !this._wholeDocument
                           && part.Table is { Syntax: null }
                           && !part.IsSummary
                           && (part.Kind == CanvasParagraphKind.Paragraph
                               || part.IsHtml && part.Kind is CanvasParagraphKind.List or CanvasParagraphKind.DefinitionDescription)
                           ? MarkdownSyntax.HtmlFragment(
                               value, doc.Snapshot.ReadFeatures, doc.Snapshot.EmojiProvider, markdownCell: !part.IsHtml,
                               math: doc.Snapshot.Registry?.MathRenderer is not null)
                           : null);
        var editEnd = at + (before.End - before.Start);
        var formula = !markdown && !this._wholeDocument && part.HasMath
            ? part.Runs.FirstOrDefault(r => r.Math is not null && at > r.From && editEnd < r.To)
            : null;
        var equation = formula is not null;
        string inserted;
        if (startsBullet)
        {
            var space = value.Length > 1 && !char.IsWhiteSpace(value[1]) ? " " : string.Empty;
            inserted = value[0] + space + this.Encode(value[1..], false, part, doc.Newline);
        }
        else
        {
            var writeCode = asCode == true && !this.InlineState().Active.HasFlag(MarkdownStyle.Code);
            inserted = writeCode
                ? WriteCode(value, part)
                : this.Encode(value, markdown || equation, part, doc.Newline, cellHtml, literalPaste,
                    part.Text.AsSpan(0, local).Trim().IsEmpty, formula is null ? default : doc.Source.AsSpan(formula.From, at - formula.From));
            if (before.Empty && this.NeedsListMarkerSpace(part, at, value, typed))
            {
                inserted = " " + inserted;
            }
        }

        if (typed && !equation
            && !part.UsesHtmlInlines
            && !this.FormattingPolicy.TextFormats.HasFlag(MarkdownTextFormat.Superscript)
            && doc.Snapshot.ReadFeatures.HasFlag(MarkdownFeatures.ToolkitExtensions))
        {
            inserted = inserted.Replace("^", @"\^");
        }

        var ranges = new List<(int From, int To)>();
        var singlePart = doc.PartAt(before.End) == part;
        if ((part.Definition is not null || part.Footnote is not null) && !part.IsHtml && part.Length == 0 && inserted.Length > 0)
        {
            var empty = CanvasDefinitionField.EmptyLength(doc.Source.AsSpan(at));
            if (empty > 0)
            {
                ranges.Add((at, at + empty));
            }
        }

        if (this._wholeDocument && !before.Empty && before.Start == 0 && before.End == doc.Text.Length)
        {
            ranges.Add((doc.BodyStart, doc.Source.Length));
            at = doc.BodyStart;
            inserted = markdown
                ? value
                : (literalPaste ? MarkdownLiteral.EscapeBlockStarts(this.EscapeProse(value, true), true) : MarkdownLiteral.Escape(value))
                .ReplaceLineEndings(doc.Newline + doc.Newline);
        }
        else if (!before.Empty)
        {
            var final = doc.PartAt(before.End);
            if (part.Block is { Parent: null } leftBlock
                && final.Block is { Parent: null } rightBlock
                && rightBlock.Index > leftBlock.Index + 1
                && CanJoinParagraphText(part, final))
            {
                // Remove fully covered structural blocks between two prose endpoints.
                ranges.Add((part.To, final.From));
            }

            CanvasParagraph? previous = null;
            foreach (var p in doc.Parts)
            {
                if (p.End < before.Start || p.Start > before.End)
                {
                    continue;
                }

                var left = Math.Clamp(before.Start - p.Start, 0, p.Text.Length);
                var right = Math.Clamp(before.End - p.Start, 0, p.Text.Length);
                foreach (var run in p.Runs)
                {
                    var lo = Math.Max(left, run.Start);
                    var hi = Math.Min(right, run.Start + run.Text.Length);
                    if (lo < hi)
                    {
                        ranges.Add((CanvasParagraph.SourceAt(run, lo - run.Start), CanvasParagraph.SourceAt(run, hi - run.Start)));
                    }
                }

                foreach (var group in p.Markup)
                {
                    if (left <= group.Start
                        && group.End <= right
                        && !(singlePart && !markdown && value.Length > 0 && left == group.Start && right == group.End))
                    {
                        ranges.Add((group.From, group.To));
                    }
                }

                if (previous is not null && before.End >= p.Start && CanJoinParagraphText(previous, p))
                {
                    ranges.Add((previous.To, p.SourceAt(0)));
                }

                if (previous is not null && this.HtmlListJoin(previous, p) is { } join)
                {
                    ranges.Add(join);
                }

                if (previous is not null && this.CellParagraphJoin(previous, p) is { } withinCell)
                {
                    ranges.Add(withinCell);
                }

                if (previous is not null && this.DefinitionJoin(previous, p) is { } between)
                {
                    ranges.Add(between);
                }

                previous = p;
            }

            if (singlePart
                && value.Length == 0
                && !part.IsHtml
                && part.Definition is { } field
                && before.Start == part.Start
                && before.End == part.End
                && (field.Term || doc.Parts.First(p => p.Definition == field) != part))
            {
                inserted = this.EmptyDefinition;
            }
        }

        if (mathInput && typed && !equation && value.Contains('$'))
        {
            inserted = EscapeTypedDollars(inserted, part.Text.AsSpan(0, local));
        }

        var merged = new List<(int From, int To)>();
        foreach (var range in ranges.OrderBy(r => r.From).ThenByDescending(r => r.To))
        {
            if (range.From >= range.To)
            {
                continue;
            }

            if (merged.Count > 0 && range.From <= merged[^1].To)
            {
                merged[^1] = (merged[^1].From, Math.Max(merged[^1].To, range.To));
            }
            else
            {
                merged.Add(range);
            }
        }

        var offset = at;
        foreach (var range in merged)
        {
            offset -= Math.Clamp(at - range.From, 0, range.To - range.From);
        }

        var source = new StringBuilder(doc.Source);
        for (var i = merged.Count - 1; i >= 0; i--)
        {
            source.Remove(merged[i].From, merged[i].To - merged[i].From);
        }

        var caretSource = offset + inserted.Length;
        if (value.Length == 0 && inserted == this.EmptyDefinition)
        {
            caretSource = offset;
        }

        if (part.Table?.Syntax is not null
            && !part.IsHtml
            && before.Empty
            && local == part.Length
            && inserted.EndsWith(' ')
            && part.Prefix.Length == 0
            && (part.To >= doc.Source.Length || doc.Source[part.To] is not (' ' or '\t')))
        {
            inserted += " ";
        }

        if (inserted.Length > 0 && (part.Prefix.Length > 0 || part.Suffix.Length > 0) && before.Empty)
        {
            caretSource += part.Prefix.Length;
            inserted = part.Prefix + inserted + part.Suffix;
        }

        if (cellHtml is not null && this.PasteCellBlocks(part, cellHtml, source, offset) is { } blocks)
        {
            offset = blocks.From;
            source.Remove(offset, blocks.To - offset);
            inserted = blocks.Value;
            caretSource = offset + blocks.Caret;
        }

        source.Insert(offset, inserted);
        if (singlePart && !markdown && !part.UsesHtmlInlines && !this._wholeDocument)
        {
            foreach (var group in part.Markup.OrderBy(g => g.To - g.From))
            {
                if (group.OpenEnd <= group.From
                    || group.CloseStart < group.OpenEnd
                    || group.To <= group.CloseStart
                    || doc.Source[group.From] is not ('*' or '_' or '~')
                    || local > group.End
                    || before.End - part.Start < group.Start
                    || merged.Any(r => r.From < group.OpenEnd && r.To > group.From || r.From < group.To && r.To > group.CloseStart))
                {
                    continue;
                }

                var left = Map(group.From);
                var right = Map(group.CloseStart);
                var width = group.OpenEnd - group.From;
                if (left + width > right || right + width > source.Length)
                {
                    continue;
                }

                var body = source.ToString(left + width, right - left - width);
                var trim = body.AsSpan().Trim(" \t");
                var lead = body.Length - body.AsSpan().TrimStart(" \t").Length;
                var trail = body.Length - lead - trim.Length;
                var delimiters = doc.Source[group.From..group.OpenEnd];
                if (delimiters[0] == '_'
                    && !trim.IsEmpty
                    && (lead == 0 && left > 0 && IsWord(source[left - 1]) && IsWord(trim[0])
                        || trail == 0 && right + width < source.Length && IsWord(trim[^1]) && IsWord(source[right + width])))
                {
                    delimiters = new string('*', width);
                }
                else if (trim.Length == body.Length)
                {
                    continue;
                }

                var replacement = trim.IsEmpty
                    ? body
                    : body[..lead] + delimiters + trim.ToString() + delimiters + body[(body.Length - trail)..];
                source.Remove(left, body.Length + width * 2).Insert(left, replacement);
                if (trim.IsEmpty)
                {
                    caretSource -= Math.Clamp(caretSource - left, 0, width) + Math.Clamp(caretSource - right, 0, width);
                }
                else if (caretSource > right - trail && caretSource <= right)
                {
                    caretSource += width;
                }
                else if (caretSource >= left + width && caretSource < left + width + lead)
                {
                    caretSource -= width;
                }
            }
        }

        static bool IsWord(char c)
        {
            return !char.IsWhiteSpace(c) && !char.IsPunctuation(c) && !char.IsSymbol(c);
        }

        int Map(int position)
        {
            return position - merged.Sum(r => Math.Clamp(position - r.From, 0, r.To - r.From)) + (position >= at ? inserted.Length : 0);
        }

        var next = source.ToString();
        if (next == doc.Source)
        {
            if (!before.Empty)
            {
                this.Select(before.Start, before.Start);
            }

            return trackedSource;
        }

        var mapped = Map(trackedSource);
        if (!markdown && this.CanAuthor(MarkdownFeatures.Footnotes) && value.Contains(']') && this.AllowsFootnote(part, at))
        {
            next = AcceptFootnoteReferences(next, offset, ref caretSource);
        }

        if (singlePart && !this._wholeDocument && part.TaskOffset >= 0)
        {
            var label = MarkdownTaskListParser.LabelStart(next, part.TaskOffset + 2);
            var typedEscape = typing && offset <= label + 2 && caretSource > label + 2 && (this._typing || offset <= label);
            if (offset <= label || typedEscape)
            {
                var written = MarkdownTaskListParser.WriteLabel(next, label, typedEscape);
                var delta = written.Length - next.Length;
                if (caretSource > label)
                {
                    caretSource += delta;
                }

                if (mapped > label)
                {
                    mapped += delta;
                }

                next = written;
            }
        }

        var updated
            = typing
              && asCode != true
              && !part.IsHtml
              && part.Table is null
              && part.Kind is not (CanvasParagraphKind.Code or CanvasParagraphKind.Source)
              && value.Contains(' ')
                ? this.TryTypedListMarker(next, offset + (before.Empty ? part.Prefix.Length : 0), ref caretSource)
                : null;
        var mathEnd = formula?.Math is { } math && editEnd == formula.To - math.DelimiterLength
            && caretSource > 0 && next[caretSource - 1] == '\\' ? caretSource : -1;
        updated ??= this.Project(next, mathEnd: mathEnd);
        if (typed && this.FormattingPolicy.BlockFormats != MarkdownBlockFormatOptions.All)
        {
            updated = this.ProtectTypedBlock(part, updated, ref caretSource, ref mapped);
        }

        // An edit can complete an entity whose opening ampersand was typed earlier.
        var entityStart = Math.Clamp(offset - 34, 0, next.Length);
        var entityEnd = Math.Clamp(caretSource, entityStart, next.Length);
        if (!markdown
            && !part.IsHtml
            && updated.Source == next
            && part.Kind is not (CanvasParagraphKind.Code or CanvasParagraphKind.Source)
            && next.AsSpan(entityStart, entityEnd - entityStart).Contains('&')
            && updated.Snapshot.SyntaxTree is { } tree)
        {
            var entities = tree.Descendants<Markdig.Syntax.Inlines.HtmlEntityInline>().Where(e =>
                    e.Span.Start < caretSource
                    && e.Span.End >= offset
                    && !(literalPaste && (next.AsSpan(e.Span.Start).StartsWith("&#32;") || next.AsSpan(e.Span.Start).StartsWith("&#9;"))))
                .ToArray();
            if (entities.Length > 0)
            {
                var literal = new StringBuilder(next);
                foreach (var entity in entities.OrderByDescending(e => e.Span.Start))
                {
                    literal.Insert(entity.Span.Start, '\\');
                    if (caretSource > entity.Span.Start)
                    {
                        caretSource++;
                    }

                    if (mapped > entity.Span.Start)
                    {
                        mapped++;
                    }
                }

                updated = this.Project(literal.ToString());
            }
        }

        if (!markdown
            && doc.Snapshot.ReadFeatures.HasFlag(MarkdownFeatures.EmojiShortcodes)
            && !this.CanAuthor(MarkdownFeatures.EmojiShortcodes))
        {
            // Quote only aliases formed by this edit. Existing aliases keep their spelling.
            var endOfEdit = caretSource;
            var escaped = new StringBuilder();
            var copied = 0;
            var originalTarget = mapped;
            var aliases = updated.Parts.Where(p => p.To >= offset && p.From < endOfEdit).SelectMany(p =>
                p.Runs.Where(r => r.Emoji is not null && r.From < endOfEdit && r.To > offset).Select(r => (Start: r.From, Html: p.IsHtml)));
            foreach (var (start, html) in aliases.DistinctBy(a => a.Start).OrderBy(a => a.Start))
            {
                escaped.Append(updated.Source, copied, start - copied).Append(html ? "&#58;" : "\\:");
                copied = start + 1;
                var extra = html ? 4 : 1;
                caretSource += extra;
                if (originalTarget > start)
                {
                    mapped += extra;
                }
            }

            if (escaped.Length != 0)
            {
                updated = this.Project(escaped.Append(updated.Source.AsSpan(copied)).ToString());
            }
        }

        (int Start, int Length)? separator = null;
        if (!this._wholeDocument
            && part.Kind == CanvasParagraphKind.List
            && part.Item?.Parent?.Parent is ListItemBlock
            && before.Start == part.Start
            && before.End == part.End
            && (part.Length == 0 || value.Length == 0))
        {
            updated = this.KeepEmptyListNesting(part, updated, ref caretSource, out separator);
        }

        ImmutableList<int>? escapes = null;
        ImmutableList<EquationEscape>? closingEscapes = null;
        var followsMath = before.Empty && part.HasMath && inserted.Length > 0;
        var directEdit = (mathInput || followsMath) && updated.Source == next && caretSource == offset + inserted.Length
            && next.AsSpan(offset).StartsWith(inserted, StringComparison.Ordinal);
        if (directEdit && followsMath)
        {
            updated = this.RestoreClosingEscapes(part, updated, ref offset, ref caretSource, out escapes);
        }

        if (directEdit && mathInput)
        {
            escapes ??= this.MoveEscapes(at, inserted.Length, merged);
            if (browserMarkup)
            {
                escapes = TrackBrowserEscapes(escapes, updated, offset, caretSource);
            }
            else if (!equation)
            {
                escapes = TrackEscapes(escapes, inserted, offset);
            }

            if (escapes.Count > 0 && (value.Contains('$') || part.Text.Contains('$')))
            {
                updated = this.CompleteEquations(updated, offset, ref caretSource, ref escapes, out closingEscapes);
            }
        }

        var caret = updated.PositionAtSource(caretSource);
        var after = new CanvasSelection(caret, caret);
        var joinTyping = typing && !(startsBullet && value.Length == 1) && !value.Any(char.IsWhiteSpace);
        if (record)
        {
            this.Record(doc.Source, updated.Source, before, after, joinTyping, separator, keepSelectAll: false,
                proseEscapes: escapes, closingEscapes: closingEscapes, mathEnd: mathEnd);
        }

        this.Document = updated;
        this._wholeDocument = false;
        this.Selection = after;
        this.Changed?.Invoke(this, EventArgs.Empty);
        return separator is { } gap && mapped >= gap.Start ? mapped + gap.Length : mapped;
    }

    internal bool CanDropSelection(int position, bool copy)
    {
        var selection = this.Selection;
        if (!this.Document.Editing || selection.Empty || position >= selection.Start && position <= selection.End)
        {
            return false;
        }

        var from = this.Document.PartAt(selection.Start);
        if (!copy && !this._wholeDocument && !this.FrontMatterAllowsEdit(from, selection))
        {
            return false;
        }

        var target = this.Document.PartAt(position);
        if (target.Kind == CanvasParagraphKind.Rule || !this.FrontMatterAllowsEdit(target, new(position, position)))
        {
            return false;
        }

        if (selection.End - selection.Start != 1
            || target.TableRoot?.IsFrontMatter != true && target.Kind is not (CanvasParagraphKind.Code or CanvasParagraphKind.Source))
        {
            return true;
        }

        return !from.Runs.Any(r => r.Start == selection.Start - from.Start && r.Image is not null);
    }

    internal bool MoveSelection(int position, bool trailing, bool copy)
    {
        return this.Execute(draft => draft.MoveSelectionCore(position, trailing, copy));
    }

    private bool MoveSelectionCore(int position, bool trailing, bool copy)
    {
        var doc = this.Document;
        var before = this.Selection;
        if (!this.CanDropSelection(position, copy) || this.CopyTextSelection() is not { } fragment)
        {
            return false;
        }

        if (!copy && fragment.ImageAddress is not null)
        {
            return this.MoveImage(position, trailing);
        }

        var target = doc.PartAt(position);
        var destination = target.SourceAt(position - target.Start, trailing);
        var intoSpan = target.Markup.Any(g => g.IsCodeSpan && g.OpenEnd <= destination && destination <= g.CloseStart);
        var staged = this.Stage(doc, before, this._wholeDocument);
        if (!copy)
        {
            destination = staged.ReplaceSelection("", false, false, false, destination);
            if (staged.Document.Source == doc.Source)
            {
                return false;
            }
        }

        var start = staged.Document.PositionAtSource(destination);
        staged.Select(start, start);
        var afterRemoval = staged.Document.Source;
        var code = target.Table?.IsFrontMatter == true || target.Kind is CanvasParagraphKind.Code or CanvasParagraphKind.Source;
        if (intoSpan)
        {
            staged.ReplaceSelection(fragment.Text.ReplaceLineEndings(" "), false, false, false, 0, asCode: true);
        }
        else
        {
            staged.Replace(code ? fragment.Text : fragment.Markdown, markdown: !code, record: false);
        }

        if (staged.Document.Source == afterRemoval || staged.Document.Source == doc.Source)
        {
            return false;
        }

        var after = new CanvasSelection(intoSpan ? start : staged.Document.PositionAtSource(destination), staged.Selection.Active);
        this.CommitEdit(staged.Document, after);
        return true;
    }

    private string EscapeProse(string value, bool literalPaste) =>
        MarkdownLiteral.Escape(value, escapeDollars: literalPaste && this.Document.Snapshot.Registry?.MathRenderer is not null);

    private string Encode(
        string value,
        bool markup,
        CanvasParagraph part,
        string newline,
        string? cellHtml = null,
        bool literalPaste = false,
        bool atLineStart = false,
        ReadOnlySpan<char> equationPrefix = default)
    {
        if (part.Table?.Syntax is not null)
        {
            var content = markup ? value : this.EscapeProse(value, literalPaste);
            return MarkdownTable.EscapePipes(content.ReplaceLineEndings(this.InlineBreak), equationPrefix);
        }

        if (part.IsHtml)
        {
            var html = markup
                ? cellHtml ?? MarkdownSyntax.HtmlFragment(
                    value, this.Document.Snapshot.ReadFeatures, this.Document.Snapshot.EmojiProvider,
                    math: this.Document.Snapshot.Registry?.MathRenderer is not null)
                : MarkdownInlineHtml.EncodeText(value);
            if (markup
                && html.StartsWith("<p>", StringComparison.Ordinal)
                && html.EndsWith("</p>", StringComparison.Ordinal)
                && html.IndexOf("</p>", StringComparison.Ordinal) == html.Length - 4)
            {
                html = html[3..^4];
            }

            return part.Kind == CanvasParagraphKind.Code ? html.ReplaceLineEndings(newline) : html.ReplaceLineEndings("<br />");
        }

        if (part.Kind is CanvasParagraphKind.Code or CanvasParagraphKind.Source)
        {
            var prefix = part.Block?.Syntax switch
            {
                CodeBlock code => this.Document.ContinuationPrefix(code, part.Fence is null ? part.Insertion : part.From),
                ExtensionLeaf leaf => this.Document.ContinuationPrefix(leaf, leaf.Span.Start),
                _ => "",
            };
            return value.ReplaceLineEndings(newline + prefix);
        }

        var text = markup ? value : this.EscapeProse(value, literalPaste);
        if (!markup
            && part.Definition is { } field
            && part.Kind is CanvasParagraphKind.DefinitionTerm or CanvasParagraphKind.DefinitionDescription)
        {
            if (field.Term)
            {
                return text.ReplaceLineEndings(this.InlineBreak);
            }

            return text.ReplaceLineEndings(DefinitionParagraphBreak(field, newline));
        }

        if (literalPaste)
        {
            text = MarkdownLiteral.EscapeBlockStarts(text, atLineStart);
        }

        if (!text.AsSpan().ContainsAny('\r', '\n'))
        {
            return text;
        }

        var continuation = this.ProseContinuation(part);
        if (markup)
        {
            return continuation.Length == 0 ? text : text.ReplaceLineEndings(newline + continuation);
        }

        return text.ReplaceLineEndings(newline + continuation.TrimEnd() + newline + continuation);
    }

    private string ProseContinuation(CanvasParagraph part)
    {
        if (part.Footnote is not null)
        {
            return "    ";
        }

        var doc = this.Document;
        var quote = part.Quote?.Syntax is QuoteBlock q ? doc.ContinuationPrefix(q, q.Span.Start + 1) + " " : "";
        if (part.Item is not { } item)
        {
            return quote;
        }

        var width = MarkdownBlockFormat.ContentWidth(item, doc.Source);
        var list = doc.ContinuationPrefix(item, item.Span.Start) + new string(' ', width);
        return list.Length >= quote.Length ? list : quote;
    }

    internal void Delete(bool forward, bool word = false)
    {
        this.Execute(draft => draft.DeleteCore(forward, word));
    }

    private void DeleteCore(bool forward, bool word)
    {
        if (this.SelectedBlock?.Preview is not null)
        {
            this.Replace(string.Empty);
            return;
        }

        if (this.DeleteBlankParagraph(forward))
        {
            return;
        }

        if (this.Selection.Empty)
        {
            var at = this.Selection.Active;
            var part = this.Document.PartAt(at);
            if (this.ExitEmptyBlock(part))
            {
                return;
            }

            if (!forward
                && at == part.Start
                && part.HtmlItem is { Index: 0 } item
                && item.Parent?.Parent?.HtmlTag?.Name == "li"
                && part == this.Document.Parts[item.First]
                && this.IndentList(part, true))
            {
                return;
            }

            var next = this.Step(at, forward, word);
            if (at == next)
            {
                return;
            }

            var a = this.Document.PartAt(at);
            var b = this.Document.PartAt(next);
            if (a != b
                && ((a.TableRoot is not null || b.TableRoot is not null)
                    && (forward ? this.CellParagraphJoin(a, b) : this.CellParagraphJoin(b, a)) is null
                    || a.Disclosure != b.Disclosure
                    || a.ExtensionScope != b.ExtensionScope
                    || a.IsSummary
                    || b.IsSummary))
            {
                this.Select(next, next);
                return;
            }

            var original = this.Document;
            this.Select(at, next);
            this.Replace(string.Empty);
            if (this.Document != original && this._undo.Count > 0)
            {
                this._undo = this._undo.SetItem(this._undo.Count - 1, this._undo[^1] with { Before = new(at, at) });
            }

            return;
        }

        this.Replace(string.Empty);
    }

    private (int From, int To)? CellParagraphJoin(CanvasParagraph left, CanvasParagraph right)
    {
        if (left.Table?.Syntax is not null && !this.CanAuthor(MarkdownPipeCellBlocks.Features))
        {
            return null;
        }

        var from = left.HtmlParagraph?.To ?? left.To;
        var to = right.HtmlParagraph?.From ?? right.From;
        if (left.Cell is null || left.Cell != right.Cell || from > to || !this.Document.Source.AsSpan(from, to - from).Trim().IsEmpty)
        {
            return null;
        }

        if (left.HtmlParagraph is { } a && right.HtmlParagraph is { } b)
        {
            return (a.CloseStart, b.OpenEnd);
        }

        return !left.IsHtml
               && !right.IsHtml
               && left.Kind == CanvasParagraphKind.Paragraph
               && right.Kind == CanvasParagraphKind.Paragraph
               && left.Disclosure == right.Disclosure
            ? (left.To, right.From)
            : null;
    }

    internal void ToggleTask(CanvasParagraph part)
    {
        this.Execute(draft => draft.ToggleTaskCore(part));
    }

    private void ToggleTaskCore(CanvasParagraph part)
    {
        var at = part.TaskOffset;
        var source = this.Document.Source;
        if (at < 0 || at >= source.Length)
        {
            return;
        }

        var updated = source[..at] + (source[at] == ' ' ? "x" : " ") + source[(at + 1)..];
        this.Record(source, updated, this.Selection, this.Selection, false, keepSelectAll: false);
        this.Set(updated, this.Selection);
    }

    internal MarkdownClipboard? Copy()
    {
        return this.Execute(draft => draft.CopyCore());
    }

    private MarkdownClipboard? CopyCore()
    {
        if (this.SelectedBlock is { Preview: { } preview } block)
        {
            var plain = this.Document.Text[block.Selection.Start..block.Selection.End];
            return new(plain.ReplaceLineEndings("\r\n"), preview.Block.GetSourceText());
        }

        return MarkdownTableClipboard.Selection(
                   this.Document, this.Selection, rectangle: MarkdownTableClipboard.CellRange(this.Document, this.Selection) is not null,
                   wholeDocument: this._wholeDocument)
               ?? this.CopyTextSelection();
    }

    private (CanvasBlock First, CanvasBlock Last)? WholeBlocks()
    {
        var range = this.Selection;
        if (range.Empty)
        {
            return null;
        }

        static CanvasBlock? Root(CanvasBlock? block)
        {
            while (block?.Parent is { } parent)
            {
                block = parent;
            }

            return block;
        }

        var first = Root(this.Document.PartAt(range.Start).Block);
        var last = Root(this.Document.PartAt(range.End).Block);
        return first is not null
               && last is not null
               && range.Start == first.Selection.Start
               && range.End == last.Selection.End
               && first.From >= this.Document.BodyStart
               && first.To <= last.To
            ? (first, last)
            : null;
    }

    private MarkdownClipboard? CopyTextSelection()
    {
        var sel = this.Selection;
        if (sel.Empty)
        {
            return null;
        }

        var doc = this.Document;
        var plain = new StringBuilder();
        var markup = new StringBuilder();
        CanvasParagraph? previous = null;
        foreach (var p in doc.Parts)
        {
            if (p.End < sel.Start || p.Start > sel.End)
            {
                continue;
            }

            var left = Math.Clamp(sel.Start - p.Start, 0, p.Text.Length);
            var right = Math.Clamp(sel.End - p.Start, 0, p.Text.Length);
            if (previous is not null)
            {
                var separator = doc.Text[p.Start - 1];
                plain.Append(separator);
                markup.Append(separator == '\t' ? "\t" : doc.Newline + doc.Newline);
            }

            previous = p;
            var emitted = left;
            foreach (var r in p.Runs)
            {
                var a = Math.Max(left, r.Start);
                var b = Math.Min(right, r.Start + r.Text.Length);
                if (a >= b)
                {
                    continue;
                }

                var text = r.Text.Substring(a - r.Start, b - a);
                if (r.Image is { } image)
                {
                    if (sel.End - sel.Start == 1)
                    {
                        return new(string.Empty, doc.Source[r.From..r.To], ImageAddress: image.Url, Picture: image);
                    }

                    plain.Append(image.Label);
                }
                else
                {
                    plain.Append(text);
                }

                if (a < emitted)
                {
                    continue;
                }

                var group = p.Markup.Where(g => g.Start == a && g.End <= right).OrderByDescending(g => g.To - g.From).FirstOrDefault();
                emitted = group.End > a ? group.End : b;
                var raw = group.End > a ? doc.Source[group.From..group.To] :
                    r.Math is not null ? text :
                    r.Image is null ? MarkdownLiteral.Escape(text) : doc.Source[r.From..r.To];
                if (group.IsCodeSpan && p.Table is not null || group.End <= a && r.Style.HasFlag(MarkdownStyle.Code))
                {
                    var span = group.IsCodeSpan ? group : p.Markup.FirstOrDefault(g => g.IsCodeSpan && g.Start <= a && a < g.End);
                    if (span.IsCodeSpan)
                    {
                        emitted = Math.Min(right, span.End);
                        raw = WriteCode(p.Text[a..emitted]);
                    }
                }

                if ((r.Style & (MarkdownInlineHtml.Scripts | MarkdownStyle.Underline)) != 0)
                {
                    foreach (var outer in p.Markup
                                 .Where(g => g.Start <= a
                                             && g.End >= emitted
                                             && g.OpenEnd > g.From
                                             && g.CloseStart < g.To
                                             && (group.End <= a || g.From < group.From && g.To > group.To)).OrderByDescending(g => g.From))
                    {
                        var style = MarkdownInlineHtml.Style(
                            MarkdownInlineHtml.Name(doc.Source.AsSpan(outer.From, outer.OpenEnd - outer.From)));
                        if ((style & (MarkdownInlineHtml.Scripts | MarkdownStyle.Underline)) != 0)
                        {
                            raw = doc.Source[outer.From..outer.OpenEnd] + raw + doc.Source[outer.CloseStart..outer.To];
                        }
                    }
                }

                markup.Append(raw);
            }
        }

        var source = this._wholeDocument && sel.Start == 0 && sel.End == doc.Text.Length ? doc.Source[doc.BodyStart..] : markup.ToString();
        if (!this._wholeDocument
            && this.WholeBlocks() is { } blocks
            && (blocks.First != blocks.Last || blocks.First.IsList || blocks.First.Syntax is QuoteBlock or CodeBlock or HeadingBlock))
        {
            source = doc.Source[blocks.First.From..blocks.Last.To];
        }

        if (!this._wholeDocument
            && doc.Parts[0].TableRoot is { IsFrontMatter: true } header
            && sel.Start == 0
            && sel.End == header.LastPart.End)
        {
            source = doc.Source[header.SourceStart..header.SourceEnd];
        }

        return new(plain.ToString().ReplaceLineEndings("\r\n"), source);
    }

    internal bool Undo(bool redo)
    {
        return this.ExecuteEdit(draft => draft.UndoCore(redo));
    }

    private void UndoCore(bool redo)
    {
        this.CancelComposition();
        this._typingFormat = null;
        Edit edit;
        if (redo)
        {
            if (this._redo.IsEmpty)
            {
                return;
            }

            this._redo = this._redo.Pop(out edit);
            this._undo = this._undo.Add(edit);
        }
        else
        {
            if (this._undo.Count == 0)
            {
                return;
            }

            edit = this._undo[^1];
            this._undo = this._undo.RemoveAt(this._undo.Count - 1);
            this._redo = this._redo.Push(edit);
        }

        this._typing = false;
        var text = this.Document.Source;
        var restored = string.Concat(
            text.AsSpan(0, edit.At), redo ? edit.Added : edit.Removed,
            text.AsSpan(edit.At + (redo ? edit.Removed.Length : edit.Added.Length)));
        this.Set(
            restored, redo ? edit.After : edit.Before, edit.ReadFeatures, edit.EmojiProvider, originalVisibility: edit.ShowFrontMatter,
            selectionState: redo ? edit.AfterDetails : edit.BeforeDetails,
            restoreState: this.Document.DetailsState == (redo ? edit.BeforeDetails : edit.AfterDetails),
            selectAll: redo ? edit.AfterSelectAll : edit.BeforeSelectAll, originalRegistry: edit.Registry,
            blockStart: redo ? edit.AfterBlock : edit.BeforeBlock);
    }

    private void Set(
        string source,
        CanvasSelection selection,
        MarkdownFeatures? originalMode = null,
        IMarkdownEmojiProvider? originalProvider = null,
        MarkdownDetailsState? selectionState = null,
        bool originalVisibility = true,
        bool restoreState = false,
        bool selectAll = false,
        MarkdownExtensionRegistry? originalRegistry = null,
        int? blockStart = null)
    {
        var current = this.Document.Snapshot;
        this.Document = this.Project(source, restoreState ? selectionState : null,
            mathEnd: this._undo.Count == 0 ? -1 : this._undo[^1].MathEnd);
        if (originalMode is { } mode
            && (originalRegistry != current.Registry
                || originalVisibility != this.Document.ShowFrontMatter
                || mode != current.ReadFeatures
                || !ReferenceEquals(originalProvider, current.EmojiProvider)
                || selectionState != this.Document.DetailsState
                && (selectionState?.HasOverrides == true || this.Document.DetailsState.HasOverrides)))
        {
            var snapshot
                = mode == current.ReadFeatures
                  && ReferenceEquals(originalProvider, current.EmojiProvider)
                  && originalRegistry == current.Registry
                    ? this.Document.Snapshot
                    : MarkdownDocumentSnapshot.Parse(source, mode, originalProvider, originalRegistry);
            selection = Remap(
                new(snapshot, this.Document.Editing, detailsState: selectionState, showFrontMatter: originalVisibility), this.Document,
                selection);
        }

        this.Selection = new(this.Document.Snap(selection.Anchor), this.Document.Snap(selection.Active));
        if (blockStart is { } start
            && originalRegistry == current.Registry
            && this.Document.PreviewOwnerAt(start) is { } owner
            && owner.Selection == this.Selection)
        {
            this.SelectedBlock = owner;
        }

        this._wholeDocument = selectAll && this.Selection.Covers(this.Document);
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Record(
        string before,
        string after,
        CanvasSelection oldSelection,
        CanvasSelection newSelection,
        bool typing,
        (int Start, int Length)? listSeparator = null,
        MarkdownDetailsState? afterDetails = null,
        (int From, int To)? indentedItems = null,
        bool keepSelectAll = true,
        int? afterBlock = null,
        ImmutableList<int>? proseEscapes = null,
        ImmutableList<EquationEscape>? closingEscapes = null,
        int mathEnd = -1)
    {
        var left = before.AsSpan().CommonPrefixLength(after);
        var limit = Math.Min(before.Length, after.Length) - left;
        var suffix = 0;
        while (suffix < limit && before[^(suffix + 1)] == after[^(suffix + 1)])
        {
            suffix++;
        }

        if (proseEscapes is null && this.Document.Snapshot.Registry?.MathRenderer is not null)
        {
            proseEscapes = this.MoveEscapes(left, after.Length - suffix - left, [(left, before.Length - suffix)]);
        }

        var whole = this.WholeDocumentSelected && oldSelection == this.Selection;
        var edit = new Edit(
            left, before[left..(before.Length - suffix)], after[left..(after.Length - suffix)], oldSelection, newSelection, whole,
            whole && keepSelectAll, this.Document.Snapshot.ReadFeatures, this.Document.Snapshot.EmojiProvider,
            this.Document.Snapshot.Registry, this.Document.ShowFrontMatter, this.Document.DetailsState,
            afterDetails ?? this.Document.DetailsState.ForEdit(before, after), listSeparator, indentedItems,
            this.SelectedBlock?.Preview?.Block.SourceStart, afterBlock, proseEscapes, closingEscapes, mathEnd);
        if (typing
            && this._typing
            && this._undo.Count > 0
            && this._undo[^1] is { Removed.Length: 0 } last
            && edit.Removed.Length == 0
            && last.At + last.Added.Length == edit.At
            && last.After == oldSelection)
        {
            this._undo = this._undo.SetItem(
                this._undo.Count - 1,
                last with
                {
                    Added = last.Added + edit.Added,
                    After = newSelection,
                    AfterSelectAll = edit.AfterSelectAll,
                    AfterDetails = edit.AfterDetails,
                    ProseEscapes = edit.ProseEscapes,
                    ClosingEscapes = edit.ClosingEscapes,
                    MathEnd = edit.MathEnd
                });
        }
        else
        {
            this._undo = this._undo.Add(edit);
            if (this._undo.Count > 200)
            {
                this._undo = this._undo.RemoveAt(0);
            }
        }

        this._typing = typing;
        this._redo = this._redo.Clear();
    }

    private sealed record Edit(
        int At,
        string Removed,
        string Added,
        CanvasSelection Before,
        CanvasSelection After,
        bool BeforeSelectAll,
        bool AfterSelectAll,
        MarkdownFeatures ReadFeatures,
        IMarkdownEmojiProvider? EmojiProvider,
        MarkdownExtensionRegistry? Registry,
        bool ShowFrontMatter,
        MarkdownDetailsState BeforeDetails,
        MarkdownDetailsState AfterDetails,
        (int Start, int Length)? ListSeparator = null,
        (int From, int To)? IndentedItems = null,
        int? BeforeBlock = null,
        int? AfterBlock = null,
        ImmutableList<int>? ProseEscapes = null,
        ImmutableList<EquationEscape>? ClosingEscapes = null,
        int MathEnd = -1);
}
