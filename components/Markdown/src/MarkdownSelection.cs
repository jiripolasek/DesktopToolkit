// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>A directed selection in one committed Markdown document.</summary>
public sealed class MarkdownSelection
{
    private readonly Endpoint? _anchor;
    private readonly Endpoint? _active;

    internal MarkdownBlock? Block { get; }

    /// <summary>Gets the exact source revision to which both endpoints belong.</summary>
    public MarkdownDocumentSnapshot Document { get; }

    /// <summary>Gets the UTF-16 source offset of the fixed end of the selection.</summary>
    public int AnchorSourceOffset { get; }

    /// <summary>Gets the UTF-16 source offset of the moving end, where the caret is drawn.</summary>
    public int ActiveSourceOffset { get; }

    /// <summary>Gets the lower UTF-16 source offset, regardless of selection direction.</summary>
    public int SourceStart => Math.Min(this.AnchorSourceOffset, this.ActiveSourceOffset);

    /// <summary>Gets the distance between the source endpoints in UTF-16 code units.</summary>
    public int SourceLength => Math.Abs(this.ActiveSourceOffset - this.AnchorSourceOffset);

    /// <summary>Gets whether the active end precedes the anchor, in display order for a captured selection.</summary>
    public bool IsBackward => (this._active?.Position ?? this.ActiveSourceOffset) < (this._anchor?.Position ?? this.AnchorSourceOffset);

    /// <summary>Gets whether the selection is a single caret.</summary>
    public bool IsCollapsed => (this._active?.Position ?? this.ActiveSourceOffset) == (this._anchor?.Position ?? this.AnchorSourceOffset);

    /// <summary>Gets whether the editor's Select All command included the entire editable source.</summary>
    public bool IsEntireDocument { get; }

    /// <summary>Creates a selection using UTF-16 offsets in the supplied Markdown source.</summary>
    /// <param name="document">Revision that owns both endpoints.</param>
    /// <param name="anchorSourceOffset">Zero-based source offset of the fixed end.</param>
    /// <param name="activeSourceOffset">Zero-based source offset of the caret. A value before the anchor selects backward.</param>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An endpoint is negative or exceeds the source length.</exception>
    public MarkdownSelection(MarkdownDocumentSnapshot document, int anchorSourceOffset, int activeSourceOffset)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentOutOfRangeException.ThrowIfNegative(anchorSourceOffset);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(anchorSourceOffset, document.Text.Length);
        ArgumentOutOfRangeException.ThrowIfNegative(activeSourceOffset);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(activeSourceOffset, document.Text.Length);
        this.Document = document;
        this.AnchorSourceOffset = anchorSourceOffset;
        this.ActiveSourceOffset = activeSourceOffset;
    }

    internal MarkdownSelection(MarkdownCanvasDocument document, CanvasSelection range, bool entireDocument, MarkdownBlock? block = null)
    {
        this.Document = document.Snapshot;
        if (block is not null)
        {
            this.Block = block;
            this.AnchorSourceOffset = block.SourceStart;
            this.ActiveSourceOffset = block.SourceStart + block.SourceLength;
            return;
        }

        (this._anchor, this.AnchorSourceOffset) = Capture(range.Anchor);
        (this._active, this.ActiveSourceOffset) = range.Empty ? (this._anchor, this.AnchorSourceOffset) : Capture(range.Active);
        this.IsEntireDocument = entireDocument;

        (Endpoint, int) Capture(int position)
        {
            var index = document.PartIndexAt(position);
            var part = document.Parts[index];
            var local = position - part.Start;
            return (new(position, part.From, index - FirstAtSource(document, index), local, part.IsSummary), part.SourceAt(local));
        }
    }

    internal bool SameSelection(MarkdownSelection other)
    {
        return this.Document == other.Document
               && this.IsEntireDocument == other.IsEntireDocument
               && this.AnchorSourceOffset == other.AnchorSourceOffset
               && this.ActiveSourceOffset == other.ActiveSourceOffset
               && this.IsBackward == other.IsBackward
               && (this.Block is not null
                   ? this.Block == other.Block
                   : this._anchor?.SameLocation(other._anchor) == true && this._active?.SameLocation(other._active) == true);
    }

    private static int FirstAtSource(MarkdownCanvasDocument document, int index)
    {
        var from = document.Parts[index].From;
        while (index > 0 && document.Parts[index - 1].From == from)
        {
            index--;
        }

        return index;
    }

    internal MarkdownCanvasDocument RevealEndpoints(MarkdownCanvasDocument document)
    {
        if (document.Disclosures.Count == 0)
        {
            return document;
        }

        var next = document.RevealDisclosures(this.AnchorSourceOffset, this._anchor is { IsSummary: true } anchor ? anchor.PartFrom : null);
        return this.IsCollapsed
            ? next
            : next.RevealDisclosures(this.ActiveSourceOffset, this._active is { IsSummary: true } active ? active.PartFrom : null);
    }

    internal CanvasSelection Resolve(MarkdownCanvasDocument document)
    {
        if (this.IsEntireDocument)
        {
            return this.IsBackward ? new(document.Text.Length, 0) : new(0, document.Text.Length);
        }

        var anchor = Map(this._anchor, this.AnchorSourceOffset);
        return new(anchor, this.IsCollapsed ? anchor : Map(this._active, this.ActiveSourceOffset));

        int Map(Endpoint? captured, int source)
        {
            if (captured is { } hint)
            {
                var index = document.PartIndexAt(hint.Position);
                var first = document.Parts[index].From == hint.PartFrom
                    ? FirstAtSource(document, index)
                    : document.Parts.FindIndex(p => p.From == hint.PartFrom);
                // Omitted cells in a short table row can share the same source span.
                if (first >= 0 && first + hint.Ordinal < document.Parts.Count)
                {
                    var part = document.Parts[first + hint.Ordinal];
                    if (part.From == hint.PartFrom
                        && part.IsSummary == hint.IsSummary
                        && hint.LocalOffset <= part.Length
                        && part.SourceAt(hint.LocalOffset) == source)
                    {
                        return document.Snap(part.Start + hint.LocalOffset);
                    }
                }
            }

            return document.Snap(document.PositionAtSource(source));
        }
    }

    private readonly record struct Endpoint(int Position, int PartFrom, int Ordinal, int LocalOffset, bool IsSummary)
    {
        internal bool SameLocation(Endpoint? other)
        {
            return other is { } point
                   && this.PartFrom == point.PartFrom
                   && this.Ordinal == point.Ordinal
                   && this.LocalOffset == point.LocalOffset
                   && this.IsSummary == point.IsSummary;
        }
    }
}
