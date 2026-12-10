// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Options for literal searches of formatted Markdown text.</summary>
[Flags]
public enum MarkdownSearchOptions
{
    /// <summary>Matches text without regard to case.</summary>
    None = 0,

    /// <summary>Requires the same letter case.</summary>
    MatchCase = 1,

    /// <summary>Requires a Unicode word boundary at each end.</summary>
    WholeWord = 2,
}

/// <summary>A match in one paragraph or table cell of a specific Markdown revision.</summary>
public sealed class MarkdownSearchMatch
{
    /// <summary>Gets the snapshot searched.</summary>
    public MarkdownDocumentSnapshot Document => this.Projection.Snapshot;

    /// <summary>Gets the inclusive UTF-16 source offset of the match.</summary>
    public int SourceStart { get; }

    /// <summary>Gets the length in UTF-16 source code units, including any intervening markup.</summary>
    public int SourceLength { get; }

    /// <summary>Gets the matched display text with its original case.</summary>
    public string Text => this.Part.Text.Substring(this.Offset, this.Length);

    internal MarkdownCanvasDocument Projection { get; }

    internal CanvasParagraph Part { get; }

    internal int Offset { get; }

    internal int Length { get; }

    internal MarkdownSearchMatch(MarkdownCanvasDocument projection, CanvasParagraph part, int start, int length)
    {
        this.Projection = projection;
        this.Part = part;
        this.Offset = start;
        this.Length = length;
        this.SourceStart = part.SourceAt(start);
        this.SourceLength = part.SourceAt(start + length, previous: true) - this.SourceStart;
    }

    internal CanvasSelection? Resolve(MarkdownCanvasDocument doc)
    {
        if (doc.Snapshot != this.Document || !doc.ShowFrontMatter && this.SourceStart < doc.BodyStart)
        {
            return null;
        }

        var part = doc == this.Projection ? this.Part : doc.PartAt(doc.PositionAtSource(this.SourceStart));
        if (part.From != this.Part.From || part.Text != this.Part.Text)
        {
            part = doc.Parts.Find(p => p.From == this.Part.From && p.Text == this.Part.Text);
            if (part is null)
            {
                return null;
            }
        }

        var start = part.Start + this.Offset;
        return new(start, start + this.Length);
    }
}

internal sealed class MarkdownSearch
{
    private MarkdownCanvasDocument? _projection;
    private string? _query;
    private MarkdownSearchOptions _options;
    private IReadOnlyList<MarkdownSearchMatch> _matches = [];

    internal void Clear()
    {
        this._projection = null;
        this._query = null;
        this._matches = [];
    }

    internal IReadOnlyList<MarkdownSearchMatch> Find(
        MarkdownDocumentSnapshot snapshot,
        bool showMetadata,
        string query,
        MarkdownSearchOptions options,
        MarkdownCanvasDocument? existing = null)
    {
        ArgumentNullException.ThrowIfNull(query);
        if ((options & ~(MarkdownSearchOptions.MatchCase | MarkdownSearchOptions.WholeWord)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options));
        }

        if (query.Length == 0 || query.AsSpan().ContainsAny('\r', '\n', '\uFFFC'))
        {
            return [];
        }

        if (this._projection?.Snapshot != snapshot || this._projection.ShowFrontMatter != showMetadata)
        {
            this._projection
                = existing is not null
                  && existing.Snapshot == snapshot
                  && existing.ShowFrontMatter == showMetadata
                  && existing.Disclosures.All(d => d.Expanded)
                    ? existing
                    : new(snapshot, existing?.Editing ?? false, detailsState: new(expandAll: true), showFrontMatter: showMetadata);
            this._query = null;
        }

        if (this._query == query && this._options == options)
        {
            return this._matches;
        }

        var doc = this._projection;
        var comparison = options.HasFlag(MarkdownSearchOptions.MatchCase) ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var whole = options.HasFlag(MarkdownSearchOptions.WholeWord);
        var matches = new List<MarkdownSearchMatch>();
        foreach (var part in doc.Parts)
        {
            for (var at = 0; at <= part.Text.Length - query.Length;)
            {
                var start = part.Text.IndexOf(query, at, comparison);
                if (start < 0)
                {
                    break;
                }

                var end = start + query.Length;
                if (doc.Snap(part.Start + start) != part.Start + start
                    || doc.Snap(part.Start + end) != part.Start + end
                    || whole && (WordBefore(part.Text, start) || WordAfter(part.Text, end))
                    || part.HasSearchObjects
                    && part.Runs.Any(r =>
                        (r.FootnoteLink is not null || r.Image is not null || r.EmojiArtwork is not null)
                        && r.Start < end
                        && r.Start + r.Text.Length > start))
                {
                    at = start + 1;
                    continue;
                }

                matches.Add(new(doc, part, start, query.Length));
                at = end;
            }
        }

        this._query = query;
        this._options = options;
        return this._matches = matches.AsReadOnly();
    }

    private static bool WordBefore(string text, int at)
    {
        return Rune.DecodeLastFromUtf16(text.AsSpan(0, at), out var rune, out _) == System.Buffers.OperationStatus.Done && Word(rune);
    }

    private static bool WordAfter(string text, int at)
    {
        return at < text.Length && Rune.TryGetRuneAt(text, at, out var rune) && Word(rune);
    }

    private static bool Word(Rune rune)
    {
        return Rune.IsLetterOrDigit(rune)
               || Rune.GetUnicodeCategory(rune) is System.Globalization.UnicodeCategory.ConnectorPunctuation
                   or System.Globalization.UnicodeCategory.NonSpacingMark or System.Globalization.UnicodeCategory.SpacingCombiningMark;
    }

    internal static MarkdownSearchMatch? Step(
        IReadOnlyList<MarkdownSearchMatch> matches,
        MarkdownSearchMatch? after,
        int origin,
        bool previous,
        bool wrap)
    {
        if (matches.Count == 0 || after is not null && after.Document != matches[0].Document)
        {
            return null;
        }

        if (after is not null)
        {
            for (var i = 0; i < matches.Count; i++)
            {
                if (matches[i].SourceStart != after.SourceStart || matches[i].SourceLength != after.SourceLength)
                {
                    continue;
                }

                var next = i + (previous ? -1 : 1);
                return next >= 0 && next < matches.Count ? matches[next] : wrap ? matches[previous ? matches.Count - 1 : 0] : null;
            }

            origin = previous ? after.SourceStart : after.SourceStart + after.SourceLength;
        }

        var result = previous
            ? matches.LastOrDefault(m => m.SourceStart + m.SourceLength <= origin)
            : matches.FirstOrDefault(m => m.SourceStart >= origin);
        return result ?? (wrap ? matches[previous ? matches.Count - 1 : 0] : null);
    }
}
