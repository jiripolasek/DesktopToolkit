// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.Frozen;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Syntax.Inlines;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Describes a host-defined inline reference or status.</summary>
public sealed class MarkdownInlineToken
{
    /// <summary>Gets the single-line label used for display, plain text and accessibility.</summary>
    public string Label { get; }

    /// <summary>Gets the appearance for this token. Null uses the configuration default.</summary>
    public MarkdownInlineTokenStyle? Style { get; init; }

    /// <summary>Gets a pointer hint that overrides the style hint.</summary>
    public string? ToolTip { get; init; }

    /// <summary>Gets an accessible description in addition to the visible label.</summary>
    public string? AutomationDescription { get; init; }

    /// <summary>Gets or initializes an optional decorative Segoe MDL2 Assets glyph.</summary>
    public string? Glyph { get; init; }

    /// <summary>Gets or initializes the badge fill. Selection and high contrast use system colors.</summary>
    public Color? Background { get; init; }

    /// <summary>Gets or initializes the label and glyph color. Selection and high contrast use system colors.</summary>
    public Color? Foreground { get; init; }

    /// <summary>Gets or initializes the destination passed through normal link handling on activation.</summary>
    /// <remarks>Null keeps a marker passive. A token shown for a Markdown link inherits its destination.</remarks>
    public string? Target { get; init; }

    /// <summary>Creates a token with a readable label.</summary>
    /// <param name="label">Plain text to display in place of the marker.</param>
    /// <exception cref="ArgumentException">The label is blank or contains a control character or line break.</exception>
    public MarkdownInlineToken(string label)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        if (!IsValidLabel(label))
        {
            throw new ArgumentException("A token label must fit on one line.", nameof(label));
        }

        this.Label = label;
    }

    internal static bool IsValidLabel(string label)
    {
        return !string.IsNullOrWhiteSpace(label) && !label.Any(c => char.IsControl(c) || c is '\u2028' or '\u2029');
    }
}

public sealed partial class MarkdownConfiguration
{
    /// <summary>Gets or sets the tokens recognized in double braces, keyed by case-sensitive ID.</summary>
    /// <remarks>
    /// The map is copied. Use ASCII letters, digits, dots, colons, underscores and hyphens in IDs.
    /// For example, the ID registry:contoso matches {{registry:contoso}}. An empty map disables tokens.
    /// </remarks>
    /// <exception cref="ArgumentException">An ID is invalid or a descriptor is null.</exception>
    public IReadOnlyDictionary<string, MarkdownInlineToken> InlineTokens
    {
        get => this.Registry?.Tokens ?? FrozenDictionary<string, MarkdownInlineToken>.Empty;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            var tokens = value.ToFrozenDictionary(StringComparer.Ordinal);
            if (SameTokens(tokens, this.InlineTokens))
            {
                return;
            }

            foreach (var (id, descriptor) in tokens)
            {
                if (descriptor is null || id.Length == 0 || !id.All(MarkdownTokenParser.IsIdCharacter))
                {
                    throw new ArgumentException("Each inline token needs a valid ID and a descriptor.", nameof(value));
                }
            }

            this.Registry = MarkdownExtensionRegistry.Create(this.BlockExtensions, tokens, this.LinkTokenPatterns, this.MathRenderer);
            this.Changed(nameof(this.InlineTokens));
        }
    }

    private static bool SameTokens(
        IReadOnlyDictionary<string, MarkdownInlineToken>? left,
        IReadOnlyDictionary<string, MarkdownInlineToken>? right)
    {
        left ??= FrozenDictionary<string, MarkdownInlineToken>.Empty;
        right ??= FrozenDictionary<string, MarkdownInlineToken>.Empty;
        return ReferenceEquals(left, right)
               || left.Count == right.Count && left.All(pair => right.TryGetValue(pair.Key, out var token) && token == pair.Value);
    }
}

internal sealed class MarkdownTokenInline(MarkdownInlineToken token) : LiteralInline(token.Label)
{
    internal MarkdownInlineToken Token => token;
}

internal sealed class MarkdownTokenParser : InlineParser
{
    internal MarkdownTokenParser()
    {
        this.OpeningCharacters = ['{'];
    }

    internal static bool IsIdCharacter(char c)
    {
        return char.IsAsciiLetterOrDigit(c) || c is '.' or ':' or '_' or '-';
    }

    internal static bool TryRead(
        string source,
        int start,
        int limit,
        IReadOnlyDictionary<string, MarkdownInlineToken> tokens,
        out int end,
        out MarkdownInlineToken? token)
    {
        token = null;
        end = start + 2;
        if (end >= limit || source[start + 1] != '{')
        {
            return false;
        }

        while (end < limit && IsIdCharacter(source[end]))
        {
            end++;
        }

        if (end == start + 2 || end + 1 >= limit || source[end] != '}' || source[end + 1] != '}')
        {
            return false;
        }

        token = tokens.GetValueOrDefault(source[(start + 2)..end]);
        end += 2;
        return true;
    }

    public override bool Match(InlineProcessor processor, ref StringSlice slice)
    {
        if (processor.Context is not MarkdownReadContext { Tokens: { } tokens }
            || !TryRead(slice.Text, slice.Start, slice.End + 1, tokens, out var end, out var token))
        {
            return false;
        }

        // Keep punctuation in unknown IDs literal, including underscores and emoji aliases.
        var inline = token is null ? new LiteralInline(new StringSlice(slice.Text, slice.Start, end - 1)) : new MarkdownTokenInline(token);
        inline.Span = new(processor.GetSourcePosition(slice.Start, out var line, out var column), processor.GetSourcePosition(end - 1));
        inline.Line = line;
        inline.Column = column;
        processor.Inline = inline;
        slice.Start = end;
        return true;
    }
}
