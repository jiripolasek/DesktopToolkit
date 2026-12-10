// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using System.Text;
using Markdig.Syntax;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasSession
{
    internal bool MoveBlock(CanvasBlock block, int destination)
    {
        return this.ApplyBlockMove(this.PrepareBlockMove(block, destination));
    }

    internal bool ApplyBlockMove(BlockMove? move)
    {
        return this.Execute(draft => draft.ApplyBlockMoveCore(move));
    }

    private bool ApplyBlockMoveCore(BlockMove? move)
    {
        if (move is null || move.Block.Document != this.Document || move.Before != this.Selection || !this.Document.Editing)
        {
            return false;
        }

        this.Record(
            this.Document.Source, move.Next.Source, move.Before, move.After, false, afterDetails: move.Next.DetailsState,
            afterBlock: move.Selected?.Preview?.Block.SourceStart);
        this.Document = move.Next;
        this.Selection = move.After;
        this.SelectedBlock = move.Selected;
        this.Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    internal BlockMove? PrepareBlockMove(CanvasBlock block, int destination)
    {
        return this.Execute(draft => draft.PrepareBlockMoveCore(block, destination));
    }

    private BlockMove? PrepareBlockMoveCore(CanvasBlock block, int destination)
    {
        var doc = this.Document;
        var siblings = block.Siblings;
        if (!doc.Editing
            || block.IsPipeCellContent
            || block.Document != doc
            || destination < 0
            || destination >= siblings.Count
            || destination == block.Index)
        {
            return null;
        }

        if (block.Syntax is Markdig.Extensions.Yaml.YamlFrontMatterBlock
            || destination == 0 && siblings[0].Syntax is Markdig.Extensions.Yaml.YamlFrontMatterBlock)
        {
            return null;
        }

        var order = siblings.ToList();
        order.RemoveAt(block.Index);
        order.Insert(destination, block);
        var low = Math.Min(block.Index, destination);
        var high = Math.Max(block.Index, destination);
        var boundaries = new List<(int Index, string Separator)>(3);
        for (var i = Math.Max(1, low); i <= Math.Min(high + 1, order.Count - 1); i++)
        {
            if (order[i - 1].Index + 1 == order[i].Index)
            {
                continue;
            }

            var start = siblings[i - 1].To;
            if (start > siblings[i].From)
            {
                return null;
            }

            var gap = doc.Source.AsSpan(start, siblings[i].From - start);
            var eol = gap.StartsWith("\r\n") ? "\r\n" : gap.StartsWith("\n") ? "\n" : gap.StartsWith("\r") ? "\r" : null;
            if (eol is null)
            {
                if (block.Parent is null && gap.IsEmpty)
                {
                    boundaries.Add((i, doc.Newline + doc.Newline));
                }

                continue;
            }

            var tail = gap[eol.Length..];
            var single = tail.IndexOfAnyExcept(' ', '\t', '>') < 0;
            if (order[i - 1].Syntax is ListBlock && order[i].Syntax is ListBlock && (single || gap.Trim().IsEmpty))
            {
                // A blank line alone cannot keep adjacent lists of the same kind separate.
                var line = doc.LineStart(siblings[i].From);
                var prefix = doc.Source.AsSpan(line, siblings[i].From - line);
                if (prefix.IndexOfAnyExcept(' ', '\t', '>') >= 0)
                {
                    continue;
                }

                var blank = eol + prefix.TrimEnd().ToString();
                var comment = eol + prefix.ToString() + "<!-- -->";
                boundaries.Add((i, blank + comment + (single ? blank : "")));
            }
            else if (single)
            {
                boundaries.Add((i, eol + tail.TrimEnd().ToString()));
            }
        }

        // Formerly adjacent blocks can need a blank line beside their new neighbors.
        foreach (var mask in Enumerable.Range(0, 1 << boundaries.Count).OrderBy(mask => BitOperations.PopCount((uint)mask)))
        {
            var candidate = Build(mask, out var movedDetails);
            if (candidate is null || candidate == doc.Source)
            {
                return null;
            }

            var move = this.ValidateBlockMove(block, this.Project(candidate, movedDetails), block.Parent, order);
            if (move is not null)
            {
                return move;
            }
        }

        return null;

        string? Build(int mask, out MarkdownDetailsState state)
        {
            state = doc.DetailsState.HasOverrides ? new() : doc.DetailsState;
            var first = Math.Max(0, low - 1);
            var last = Math.Min(siblings.Count - 1, high + 1);
            var result = new StringBuilder(doc.Source.Length + 8);
            var at = 0;
            for (var i = first; i <= last; i++)
            {
                var slot = siblings[i];
                if (slot.From < at || slot.To < slot.From)
                {
                    return null;
                }

                var gap = doc.Source.AsSpan(at, slot.From - at);
                var bit = boundaries.FindIndex(b => b.Index == i);
                if (bit >= 0 && (mask & (1 << bit)) != 0)
                {
                    result.Append(boundaries[bit].Separator);
                }

                doc.DetailsState.CopyRangeTo(state, at, slot.From, result.Length);
                result.Append(gap);
                var payload = order[i];
                doc.DetailsState.CopyRangeTo(state, payload.From, payload.To, result.Length);
                result.Append(doc.Source, payload.From, payload.To - payload.From);
                at = slot.To;
            }

            doc.DetailsState.CopyRangeTo(state, at, doc.Source.Length, result.Length);
            return result.Append(doc.Source, at, doc.Source.Length - at).ToString();
        }
    }

    private BlockMove? ValidateBlockMove(
        CanvasBlock block,
        MarkdownCanvasDocument next,
        CanvasBlock? parent,
        List<CanvasBlock> order,
        CanvasBlock? removed = null)
    {
        var doc = this.Document;
        var placements = new Dictionary<CanvasBlock, CanvasBlock>();
        var remaining = removed?.Siblings.Where(b => b != removed).ToList();
        if (!Matches(null, doc.Blocks, next.Blocks))
        {
            return null;
        }

        int Map(int position)
        {
            var part = doc.PartAt(position);
            if (part.Block is { } owner && placements.TryGetValue(owner, out var placed))
            {
                var offset = doc.Parts.IndexOf(part) - owner.First;
                var target = next.Parts[Math.Min(placed.Last, placed.First + offset)];
                return target.Start + Math.Clamp(position - part.Start, 0, target.Length);
            }

            var slot = doc.Parts.TakeWhile(p => p != part).Count(p => p.Block is null);
            return next.Parts.Where(p => p.Block is null).Skip(slot).FirstOrDefault()?.Start ?? next.PositionAtSource(part.Insertion);
        }

        var selected = this.SelectedBlock is { } prior ? placements.GetValueOrDefault(prior) : null;
        var selection = selected?.Selection ?? new CanvasSelection(Map(this.Selection.Anchor), Map(this.Selection.Active));
        return new(block, this.Selection, next, selection, selected);

        bool Matches(CanvasBlock? owner, List<CanvasBlock> original, List<CanvasBlock> parsed)
        {
            var expected = owner == parent ? order : removed is not null && owner == removed.Parent ? remaining! : original;
            if (expected.Count != parsed.Count)
            {
                return false;
            }

            for (var i = 0; i < expected.Count; i++)
            {
                var before = expected[i];
                var after = parsed[i];
                // An item moved into ordinary Markdown keeps its own list marker.
                if (before == block && before.Syntax is ListItemBlock && after.Syntax is ListBlock && after.Children.Count == 1)
                {
                    after = after.Children[0];
                }

                if (before.Syntax.GetType() != after.Syntax.GetType()
                    || before.Wrapper != after.Wrapper
                    || !Matches(before, before.Children, after.Children))
                {
                    return false;
                }

                if (before.Children.Count == 0 && after.Children.Count == 0)
                {
                    if (before.Last - before.First != after.Last - after.First)
                    {
                        return false;
                    }

                    for (var j = 0; j <= before.Last - before.First; j++)
                    {
                        var a = doc.Parts[before.First + j];
                        var b = next.Parts[after.First + j];
                        var prose = removed is not null && before.Syntax is ParagraphBlock && IsProse(a.Kind) && IsProse(b.Kind);
                        if (a.Text != b.Text
                            || !prose && a.Kind != b.Kind
                            || a.Heading != b.Heading
                            || a.FenceInfo != b.FenceInfo
                            || (a.TaskOffset >= 0) != (b.TaskOffset >= 0)
                            || (a.TaskOffset >= 0 || !prose && a.Kind == CanvasParagraphKind.Alert) && a.Marker != b.Marker)
                        {
                            return false;
                        }
                    }
                }

                placements.Add(before, after);
            }

            return true;
        }

        static bool IsProse(CanvasParagraphKind kind)
        {
            return kind is CanvasParagraphKind.Paragraph or CanvasParagraphKind.Quote or CanvasParagraphKind.Alert
                or CanvasParagraphKind.List or CanvasParagraphKind.Footnote;
        }
    }

    internal sealed record BlockMove(
        CanvasBlock Block,
        CanvasSelection Before,
        MarkdownCanvasDocument Next,
        CanvasSelection After,
        CanvasBlock? Selected);
}
