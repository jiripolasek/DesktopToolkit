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
    /// <param name="options">The surrounding text size and math style.</param>
    /// <returns>A fresh result owned and disposed by the control, or null.</returns>
    MarkdownMathGeometry? CreateGeometry(CanvasDevice device, string expression, MarkdownMathRenderOptions options);

    /// <summary>Creates a fresh preview for a math fence or multiline dollar block, or null to keep the source.</summary>
    /// <param name="context">The block, its literal content, and the target surface.</param>
    /// <returns>A new unattached element, or null. A fence can implement <see cref="IMarkdownCodePreview"/> for live updates.</returns>
    FrameworkElement? CreatePreview(MarkdownBlockContext context);
}

/// <summary>Specifies how to typeset one Markdown equation.</summary>
public sealed class MarkdownMathRenderOptions
{
    /// <summary>Gets the surrounding font size in DIPs.</summary>
    public float FontSize { get; init; } = 14;

    /// <summary>Gets whether to use display math spacing and operator sizes.</summary>
    public bool IsDisplayStyle { get; init; }
}

/// <summary>A typeset equation with its natural dimensions and baseline.</summary>
public sealed partial class MarkdownMathGeometry : IDisposable
{
    /// <summary>Gets the owned Win2D outline relative to its top left.</summary>
    public CanvasGeometry Outline { get; }

    /// <summary>Gets the natural dimensions in DIPs.</summary>
    public Size IntrinsicSize { get; }

    /// <summary>Gets the distance in DIPs from the top to the text baseline.</summary>
    public float Baseline { get; }

    /// <summary>Creates a result and takes ownership of the supplied outline.</summary>
    public MarkdownMathGeometry(CanvasGeometry outline, Size intrinsicSize, float baseline)
    {
        ArgumentNullException.ThrowIfNull(outline);
        if (!(intrinsicSize.Width is > 0 and <= float.MaxValue && intrinsicSize.Height is > 0 and <= float.MaxValue))
        {
            throw new ArgumentOutOfRangeException(nameof(intrinsicSize));
        }

        if (!(baseline >= 0 && baseline <= intrinsicSize.Height))
        {
            throw new ArgumentOutOfRangeException(nameof(baseline));
        }

        this.Outline = outline;
        this.IntrinsicSize = intrinsicSize;
        this.Baseline = baseline;
    }

    /// <summary>Releases the Win2D outline.</summary>
    public void Dispose()
    {
        this.Outline.Dispose();
    }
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

internal sealed class MarkdownMathInline(string source, string expression, bool display, int delimiterLength) : LiteralInline(source)
{
    internal string Expression => expression;

    internal bool Display => display;

    internal int DelimiterLength => delimiterLength;
}

internal sealed class MarkdownMathParser : InlineParser
{
    internal MarkdownMathParser()
    {
        this.OpeningCharacters = ['$'];
    }

    // Avoid pairing a price with the next dollar in prose, including while typing.
    internal static bool LooksLikePrice(ReadOnlySpan<char> body)
    {
        if (body.IsEmpty || !char.IsDigit(body[0]))
        {
            return false;
        }

        var tail = body.TrimStart("0123456789.,");
        return !tail.IsEmpty
               && char.IsWhiteSpace(tail[0])
               && tail.TrimStart() is [var first, ..]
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
            // A partial command at the end of an edited equation must not escape its existing delimiter.
            if (text[i] == '\\'
                && i + 1 < text.Length
                && text[i + 1] is not ('\n' or '\r')
                && !(processor.Context is MarkdownReadContext { MathEnd: >= 0 } context
                     && processor.GetSourcePosition(slice.Start + i + 1) == context.MathEnd))
            {
                i++;
                continue;
            }

            if (!quoted && text[i] == '`'
                || quoted && text[i] == '$'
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
            if (body.IsEmpty
                || next == '$'
                || char.IsLetterOrDigit(next)
                || (!display && !quoted && char.IsWhiteSpace(text[i - 1]))
                || (!remaining.IsEmpty && remaining[0] is not ('\r' or '\n')))
            {
                return false;
            }

            var inline = new MarkdownMathInline(text[..end].ToString(), body.ToString(), display, length)
            {
                Span = new(
                    processor.GetSourcePosition(slice.Start, out var line, out var column),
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
