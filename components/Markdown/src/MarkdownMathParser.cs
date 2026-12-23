// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Syntax.Inlines;

namespace JPSoftworks.DesktopToolkit.Controls;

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
