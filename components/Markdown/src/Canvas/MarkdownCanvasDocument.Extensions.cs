// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Syntax;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed class CanvasBlockPreview(MarkdownBlock block, CanvasBlock group)
{
    private CanvasParagraph? _caption;

    internal MarkdownBlock Block { get; } = block;

    internal CanvasBlock Owner { get; } = group;

    internal bool IsHostReplacement { get; set; }

    internal bool IsCodePreview { get; set; }

    internal bool ReplacesContent =>
        this.IsHostReplacement || !this.Block.IsContainer || this.Owner.Syntax is ExtensionContainer { Count: 0 };

    // Reserve space before realizing an element so a run of leaves cannot all fit in one window.
    internal float Height { get; set; } = 32;

    internal bool Fallback { get; set; }

    internal CanvasParagraph? FallbackCaption
    {
        get
        {
            if (!this.Fallback || this.Block is not { Kind: MarkdownBlockKind.Custom, IsContainer: true })
            {
                return null;
            }

            if (this._caption is not null)
            {
                return this._caption;
            }

            var text = this.Block.OpeningLine();
            var from = this.Block.SourceStart;
            this._caption = new(from, from + text.Length);
            this._caption.Add(text, from, from + text.Length, MarkdownStyle.Plain);
            this._caption.Seal();
            return this._caption;
        }
    }
}

internal sealed partial class MarkdownCanvasDocument
{
    private bool _viewerBlocksEnabled;

    internal void ConfigureViewerBlocks(bool enabled)
    {
        if (this._viewerBlocksEnabled == enabled)
        {
            return;
        }

        this._viewerBlocksEnabled = enabled;
        var seen = new HashSet<Block>();
        var pending = new Stack<CanvasBlock>(this.Blocks.AsEnumerable().Reverse());
        var hasPreviews = false;
        while (pending.TryPop(out var group))
        {
            for (var i = group.Children.Count - 1; i >= 0; i--)
            {
                pending.Push(group.Children[i]);
            }

            if (group.Last < group.First || !seen.Add(group.Syntax))
            {
                continue;
            }

            var part = this.Parts[group.First];
            if (group.Preview is { } preview)
            {
                if (!enabled && preview.Block.Extension is null)
                {
                    part.Previews!.Remove(preview);
                    group.Preview = null;
                }
                else
                {
                    preview.IsHostReplacement = false;
                    hasPreviews = true;
                }
            }
            else if (enabled)
            {
                var added = new CanvasBlockPreview(this.Snapshot.Describe(group.Syntax), group) { Height = 0, Fallback = true };
                group.Preview = added;
                var previews = part.Previews ??= [];
                // An outer block replacement takes precedence over its descendants.
                var index = previews.FindIndex(p =>
                    p.Owner.First >= group.First && p.Owner.Last <= group.Last && !IsAncestor(p.Owner, group));
                previews.Insert(index < 0 ? previews.Count : index, added);
                hasPreviews = true;
            }
        }

        this.HasBlockPreviews = hasPreviews;

        static bool IsAncestor(CanvasBlock candidate, CanvasBlock child)
        {
            for (var p = child.Parent; p is not null; p = p.Parent)
            {
                if (p == candidate)
                {
                    return true;
                }
            }

            return false;
        }
    }

    internal CanvasBlock? PreviewOwnerAt(int sourceStart)
    {
        foreach (var part in this.Parts)
        {
            if (part.Previews is not { } previews)
            {
                continue;
            }

            foreach (var preview in previews)
            {
                if (preview.Block.SourceStart == sourceStart)
                {
                    return preview.Owner;
                }
            }
        }

        return null;
    }

    internal void EstimatePreviewHeights(MarkdownCanvasDocument previous)
    {
        // Carry estimates across edits, never elements or factory results from a different revision.
        for (var i = 0; i < Math.Min(this.Parts.Count, previous.Parts.Count); i++)
        {
            if (this.Parts[i].Previews is not { } current || previous.Parts[i].Previews is not { } prior)
            {
                continue;
            }

            for (var j = 0; j < Math.Min(current.Count, prior.Count); j++)
            {
                if (current[j].Block.Extension == prior[j].Block.Extension && prior[j].Height > 0)
                {
                    current[j].Height = prior[j].Height;
                }
            }
        }
    }

    private void AddExtensionContainer(ExtensionContainer container, CanvasBlock group, CanvasParagraphKind kind, int depth, string marker)
    {
        var opening = this.LineEnd(container.Span.Start);
        var previous = opening;
        foreach (var child in container)
        {
            if (this.Editing)
            {
                AddGaps(previous, this.LineStart(child.Span.Start), false);
            }

            this.Visit(child, kind, depth, marker, group);
            previous = this.BlockLineEnd(child, child.Span.Start, child.Span.End + 1);
            if (kind == CanvasParagraphKind.List)
            {
                marker = "";
            }
        }

        var close = container.ClosingStart;
        if (this.Editing && previous > opening)
        {
            AddGaps(previous, this.LineStart(close), true);
        }

        if (this.Parts.Count == group.First)
        {
            this.Parts.Add(this.EmptyExtensionBody(container, close, kind, depth, marker));
        }

        void AddGaps(int end, int limit, bool final)
        {
            // A paragraph break is two line endings, including the surrounding quote or list prefix.
            var prefix = this.ContinuationPrefix(container, container.Span.Start);
            while (end < limit)
            {
                var first = end + MarkdownCodeLine.BreakLength(this.Source.AsSpan(end));
                if (first >= limit)
                {
                    break;
                }

                var middle = this.LineEnd(first);
                var last = middle + MarkdownCodeLine.BreakLength(this.Source.AsSpan(middle));
                if (last >= limit)
                {
                    break;
                }

                var at = this.LineEnd(last);
                if (!this.Source.AsSpan(first, middle - first).Trim(" >\t").IsEmpty
                    || !this.Source.AsSpan(last, at - last).Trim(" >\t").IsEmpty
                    || !final && at + MarkdownCodeLine.BreakLength(this.Source.AsSpan(at)) >= limit)
                {
                    break;
                }

                var existing = this.Source.AsSpan(last, at - last);
                this.Parts.Add(
                    new(at, at)
                    {
                        Depth = depth,
                        Kind = kind,
                        BlankParagraphRange = new(end, at),
                        Prefix = prefix.AsSpan().StartsWith(existing) ? prefix[existing.Length..] : "",
                    });
                end = at;
            }
        }
    }

    private CanvasParagraph EmptyExtensionBody(Block block, int close, CanvasParagraphKind kind, int depth, string marker)
    {
        var first = this.LineEnd(block.Span.Start);
        var emptyLine = first < this.PreviousLineEnd(this.LineStart(close));
        var insertion = emptyLine ? this.PreviousLineEnd(this.LineStart(close)) : close;
        var suffix = emptyLine ? "" : this.Newline + this.ContinuationPrefix(block, block.Span.Start);
        return new(insertion, insertion) { Kind = kind, Depth = depth, Marker = marker, Suffix = suffix };
    }

    private void AddExtensionLeaf(ExtensionLeaf leaf, int from, int to, int depth)
    {
        if (leaf.Extension.Syntax.Close is null)
        {
            this.AddRaw(from, to);
            this.Parts[^1].Depth = depth;
            return;
        }

        if (leaf.Lines.Count == 0)
        {
            this.Parts.Add(this.EmptyExtensionBody(leaf, leaf.ClosingStart, CanvasParagraphKind.Source, depth, ""));
            return;
        }

        var body = new CanvasParagraph(from, to) { Kind = CanvasParagraphKind.Source, Depth = depth };
        var end = from;
        for (var i = 0; i < leaf.Lines.Count; i++)
        {
            var line = MarkdownCodeLine.Read(this.Source, leaf.Lines.Lines[i], body.Length, out var text);
            if (i == 0)
            {
                body.Insertion = line.Content;
            }
            else
            {
                body.Add("\n", end, line.Content, MarkdownStyle.LiteralSource);
            }

            body.Add(text, line.Content, line.End, MarkdownStyle.LiteralSource);
            end = line.End;
        }

        this.Parts.Add(body);
    }
}
