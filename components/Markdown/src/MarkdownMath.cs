// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Syntax.Inlines;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.UI.Xaml;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Typesets LaTeX for the Markdown editor and viewer on the UI thread.</summary>
/// <remarks>
/// The host owns the renderer. A document retains the renderer that was configured when it was parsed.
/// Return null for unsupported expressions so the controls can display the original source.
/// </remarks>
public interface IMarkdownMathRenderer
{
    /// <summary>Creates a fresh outline relative to its top left, or null to display the original source.</summary>
    /// <param name="device">Borrowed Win2D device. The renderer must leave it open.</param>
    /// <param name="expression">LaTeX without Markdown delimiters.</param>
    /// <param name="fontSize">Surrounding text size in DIPs.</param>
    /// <param name="displayStyle">True for a double-dollar equation on its own line.</param>
    /// <param name="size">Natural dimensions in DIPs.</param>
    /// <param name="baseline">Distance in DIPs from the top to the text baseline.</param>
    /// <returns>An outline owned and disposed by the control, or null.</returns>
    CanvasGeometry? CreateGeometry(CanvasDevice device, string expression, float fontSize, bool displayStyle,
        out Size size, out float baseline);

    /// <summary>Creates a fresh preview for a math fence or multiline dollar block, or null to keep the source.</summary>
    /// <param name="context">The block, its literal content, and the target surface.</param>
    /// <returns>A new unattached element, or null. A fence can implement <see cref="IMarkdownCodePreview"/> for live updates.</returns>
    FrameworkElement? CreatePreview(MarkdownBlockContext context);
}

public sealed partial class MarkdownConfiguration
{
    /// <summary>Gets or initializes the renderer that enables dollar expressions and math blocks. Null disables math.</summary>
    /// <remarks>
    /// Supply the renderer before loading text. It enables inline dollar expressions, display equations
    /// and math code fences. Explicit block registrations take precedence.
    /// </remarks>
    public IMarkdownMathRenderer? MathRenderer
    {
        get => this.Registry?.MathRenderer;
        init => this.Registry = MarkdownExtensionRegistry.Create(this.BlockExtensions, this.InlineTokens, this.LinkTokenPatterns, value);
    }
}

internal sealed class MarkdownMathInline(string source, string expression, bool display) : LiteralInline(source)
{
    internal string Expression => expression;
    internal bool Display => display;
}

internal sealed class MarkdownMathParser : InlineParser
{
    internal MarkdownMathParser() => this.OpeningCharacters = ['$'];

    // Avoid pairing a price with the next dollar in prose, including while typing.
    internal static bool LooksLikePrice(ReadOnlySpan<char> body)
    {
        if (body.IsEmpty || !char.IsDigit(body[0]))
        {
            return false;
        }

        var tail = body.TrimStart("0123456789.,");
        return !tail.IsEmpty && char.IsWhiteSpace(tail[0]) && tail.TrimStart() is [var first, ..]
            && (char.IsLetter(first) || first == '(' || tail.TrimStart().StartsWith(@"\$"));
    }

    public override bool Match(InlineProcessor processor, ref StringSlice slice)
    {
        var previous = slice.PeekCharExtra(-1);
        if (previous == '$' || char.IsLetterOrDigit(previous))
        {
            return false;
        }

        var text = slice.AsSpan();
        var display = text.StartsWith("$$");
        var quoted = text.StartsWith("$`");
        var length = display || quoted ? 2 : 1;
        if (text.Length <= length || text[length] == '$' || (!display && char.IsWhiteSpace(text[length])))
        {
            return false;
        }

        if (display && processor.Inline is not (null or LineBreakInline) && previous is not ('\0' or '\n' or '\r'))
        {
            return false;
        }

        if (!quoted && !display && LooksLikePrice(text[1..]))
        {
            return false;
        }

        var closing = display ? "$$" : quoted ? "`$" : "$";
        for (var i = length; i < text.Length && text[i] is not ('\r' or '\n'); i++)
        {
            if (text[i] == '\\' && i + 1 < text.Length && text[i + 1] is not ('\n' or '\r'))
            {
                i++;
                continue;
            }

            if (!quoted && text[i] == '`' || quoted && text[i] == '$'
                || text[i] == '<' && MarkdownInlineHtml.Name(text[i..]) is "code" or "kbd")
            {
                return false;
            }

            if (!text[i..].StartsWith(closing, StringComparison.Ordinal))
            {
                continue;
            }

            var end = i + length;
            var next = slice.PeekCharExtra(end);
            var body = text[length..i].Trim();
            var remaining = display ? text[end..].TrimStart(" \t") : default;
            if (body.IsEmpty || next == '$' || char.IsLetterOrDigit(next)
                || (!display && char.IsWhiteSpace(text[i - 1]))
                || (!remaining.IsEmpty && remaining[0] is not ('\r' or '\n')))
            {
                return false;
            }

            var inline = new MarkdownMathInline(text[..end].ToString(), body.ToString(), display)
            {
                Span = new(processor.GetSourcePosition(slice.Start, out var line, out var column),
                    processor.GetSourcePosition(slice.Start + end - 1)),
                Line = line,
                Column = column
            };
            processor.Inline = inline;
            slice.Start += end;
            return true;
        }

        return false;
    }
}
