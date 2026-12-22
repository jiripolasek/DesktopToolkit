// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>A named syntax style with default foregrounds for both system themes.</summary>
/// <param name="ResourceKey">Brush key that a host may override in the Markdown theme.</param>
/// <param name="Light">Default foreground in light mode.</param>
/// <param name="Dark">Default foreground in dark mode.</param>
/// <param name="Bold">Whether to use bold text.</param>
/// <param name="Italic">Whether to use italic text.</param>
/// <param name="Underline">Whether to underline this token.</param>
public sealed record MarkdownCodeStyle(
    string ResourceKey,
    Color Light,
    Color Dark,
    bool Bold = false,
    bool Italic = false,
    bool Underline = false);

/// <summary>A syntax style covering a range of UTF-16 code units in the displayed code body.</summary>
/// <param name="Start">Zero-based offset in the code body, excluding the fence and its indentation.</param>
/// <param name="Length">Positive number of UTF-16 code units to style. A range must not split a surrogate pair or CRLF.</param>
/// <param name="Style">Foreground and emphasis to apply to this range.</param>
public readonly record struct MarkdownCodeSpan(int Start, int Length, MarkdownCodeStyle Style);

/// <summary>A language identifier and its display name in the editor's code language picker.</summary>
/// <param name="Id">Canonical identifier to write in the opening fence.</param>
/// <param name="DisplayName">Label shown in the language picker.</param>
/// <param name="Aliases">Additional case-insensitive spellings recognized in existing fences, or null for none.</param>
public sealed record MarkdownCodeLanguage(string Id, string DisplayName, IReadOnlyList<string>? Aliases = null)
{
    internal static bool IsValidId(string language)
    {
        return language.All(c => char.IsLetterOrDigit(c) || c is '+' or '#' or '-' or '_' or '.');
    }

    internal static bool IsPlainText(string? language)
    {
        return string.IsNullOrWhiteSpace(language)
               || string.Equals(language, "text", StringComparison.OrdinalIgnoreCase)
               || string.Equals(language, "plaintext", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Returns whether the identifier matches this language or one of its aliases.</summary>
    /// <param name="language">Language name or alias from the opening fence.</param>
    /// <returns>True if the identifier or an alias matches, ignoring case.</returns>
    public bool Matches(string? language)
    {
        return string.Equals(this.Id, language, StringComparison.OrdinalIgnoreCase)
               || this.Aliases?.Contains(language ?? "", StringComparer.OrdinalIgnoreCase) == true;
    }
}

/// <summary>Classifies code for the editor and viewer. The host owns the provider.</summary>
public interface IMarkdownCodeHighlighter
{
    /// <summary>Gets the languages suggested in the editor. Users can also enter a custom identifier.</summary>
    IReadOnlyList<MarkdownCodeLanguage> Languages => Array.Empty<MarkdownCodeLanguage>();

    /// <summary>Returns ordered, disjoint ranges for this code body. Return an empty list for an unknown language.</summary>
    /// <param name="language">Language identifier from the opening fence.</param>
    /// <param name="text">Displayed code body without the surrounding Markdown markers.</param>
    /// <returns>Ordered, non-overlapping spans in UTF-16 offsets relative to the body. Return an empty list for plain code.</returns>
    /// <remarks>Classification is synchronous. The controls skip bodies over 65,536 UTF-16 code units and use at most 4,096 spans.</remarks>
    IReadOnlyList<MarkdownCodeSpan> Highlight(string language, string text);
}

public sealed partial class MarkdownConfiguration
{
    private readonly Queue<(string Language, string Text, MarkdownCodeSpan[] Spans)> _codeHighlights = new();
    private IMarkdownCodeHighlighter? _codeHighlighter;

    /// <summary>Gets or sets the provider that colors code blocks. Null displays plain code.</summary>
    public IMarkdownCodeHighlighter? CodeHighlighter
    {
        get => this._codeHighlighter;
        set
        {
            if (ReferenceEquals(value, this._codeHighlighter))
            {
                return;
            }

            this._codeHighlighter = value;
            this._codeHighlights.Clear();
            this.Changed(nameof(this.CodeHighlighter));
        }
    }

    internal MarkdownCodeLanguage[] GetCodeLanguages(MarkdownRecoveryLog? recovery = null)
    {
        try
        {
            var languages = this._codeHighlighter?.Languages
                .Where(c => c is not null
                            && !string.IsNullOrWhiteSpace(c.DisplayName)
                            && !MarkdownCodeLanguage.IsPlainText(c.Id)
                            && MarkdownCodeLanguage.IsValidId(c.Id)).DistinctBy(c => c.Id, StringComparer.OrdinalIgnoreCase)
                .ToArray() ?? [];
            return this.MathRenderer is not null && !languages.Any(language => language.Matches("math"))
                ? [.. languages, new MarkdownCodeLanguage("math", "LaTeX")]
                : languages;
        }
        catch (Exception ex) when (MarkdownRecoveryLog.CanRecover(ex))
        {
            recovery?.Report(MarkdownFailureStage.Host, "CodeLanguages", MarkdownRecovery.Skipped, ex);
            return [];
        }
    }

    internal MarkdownCodeSpan[] HighlightCode(string? language, string text, MarkdownRecoveryLog? recovery = null, int? start = null)
    {
        // Bound synchronous classification and the number of native text runs per snippet.
        if (this._codeHighlighter is null || language is null || MarkdownCodeLanguage.IsPlainText(language) || text.Length is 0 or > 65536)
        {
            return [];
        }

        foreach (var entry in this._codeHighlights)
        {
            if (entry.Language == language && entry.Text == text)
            {
                return entry.Spans;
            }
        }

        MarkdownCodeSpan[] spans = [];
        try
        {
            var result = this._codeHighlighter.Highlight(language, text);
            if (result is { Count: > 0 })
            {
                // Limit native text runs without letting the last token erase the whole block.
                var copy = new MarkdownCodeSpan[Math.Min(result.Count, 4096)];
                for (var i = 0; i < copy.Length; i++)
                {
                    copy[i] = result[i];
                }

                var end = 0;
                foreach (var span in copy)
                {
                    if (string.IsNullOrEmpty(span.Style?.ResourceKey)
                        || span.Start < end
                        || span.Length <= 0
                        || span.Start > text.Length - span.Length
                        || SplitsCharacter(span.Start)
                        || SplitsCharacter(span.Start + span.Length))
                    {
                        return [];
                    }

                    end = span.Start + span.Length;
                }

                spans = copy;
            }
        }
        catch (Exception ex) when (MarkdownRecoveryLog.CanRecover(ex))
        {
            recovery?.Report(MarkdownFailureStage.Host, "HighlightCode", MarkdownRecovery.PlainCode, ex, start);
            return [];
        }

        if (this._codeHighlights.Count == 8)
        {
            this._codeHighlights.Dequeue();
        }

        this._codeHighlights.Enqueue((language, text, spans));
        return spans;

        bool SplitsCharacter(int at)
        {
            return at > 0 && at < text.Length && (char.IsSurrogatePair(text[at - 1], text[at]) || text[at - 1] == '\r' && text[at] == '\n');
        }
    }
}
