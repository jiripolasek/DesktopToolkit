// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed class MarkdownDetailsState(bool expandAll = false)
{
    private readonly Dictionary<int, (int End, bool Expanded)> _overrides = [];

    internal bool HasOverrides => this._overrides.Count != 0;

    internal bool IsExpanded(CanvasHtmlTag tag, bool initial)
    {
        return expandAll || (this._overrides.TryGetValue(tag.From, out var value) ? value.Expanded : initial);
    }

    internal MarkdownDetailsState WithExpanded(CanvasHtmlTag tag, bool initial, bool expanded)
    {
        var result = new MarkdownDetailsState();
        foreach (var entry in this._overrides)
        {
            result._overrides.Add(entry.Key, entry.Value);
        }

        if (expanded == initial)
        {
            result._overrides.Remove(tag.From);
        }
        else
        {
            result._overrides[tag.From] = (tag.OpenEnd, expanded);
        }

        return result;
    }

    internal void CopyRangeTo(MarkdownDetailsState target, int start, int end, int destination)
    {
        var delta = destination - start;
        foreach (var (at, value) in this._overrides)
        {
            if (at >= start && value.End <= end)
            {
                target._overrides.Add(at + delta, (value.End + delta, value.Expanded));
            }
        }
    }

    internal MarkdownDetailsState ForEdit(string before, string after)
    {
        if (this._overrides.Count == 0 || before == after)
        {
            return this;
        }

        var prefix = before.AsSpan().CommonPrefixLength(after);
        var suffix = 0;
        var limit = Math.Min(before.Length, after.Length) - prefix;
        while (suffix < limit && before[^(suffix + 1)] == after[^(suffix + 1)])
        {
            suffix++;
        }

        var result = new MarkdownDetailsState();
        this.CopyRangeTo(result, 0, prefix, 0);
        this.CopyRangeTo(result, before.Length - suffix, before.Length, after.Length - suffix);
        return result;
    }
}
