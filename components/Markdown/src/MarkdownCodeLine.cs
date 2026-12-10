// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text;
using Markdig.Helpers;
using Markdig.Syntax;

namespace JPSoftworks.DesktopToolkit.Controls;

// Start is a code-body position. The other offsets address the original Markdown line.
internal readonly record struct MarkdownCodeLine(int Start, int From, int Content, int End, int TabSpaces = 0)
{
    internal static MarkdownCodeLine Read(string source, StringLine line, int start, out string text, string? blankPrefix = null)
    {
        var slice = line.Slice;
        text = slice.ToString();
        if (blankPrefix is not null && !text.AsSpan().ContainsAnyExcept(' ', '\t'))
        {
            // In a list Markdig can consume the code's own indentation on a blank line.
            var length = source.AsSpan(line.Position).IndexOfAny('\r', '\n');
            var limit = length < 0 ? source.Length : line.Position + length;
            if (TryReadBlank(source, line.Position, limit, start, blankPrefix, out var blank, out var whitespace))
            {
                text = whitespace;
                return blank;
            }
        }

        if (ReferenceEquals(slice.Text, source))
        {
            return new(start, line.Position, slice.Start, slice.End + 1);
        }

        // Markdig can substitute leading spaces for a tab at a container boundary.
        var eol = source.AsSpan(line.Position).IndexOfAny('\r', '\n');
        var end = eol < 0 ? source.Length : line.Position + eol;
        var suffix = 0;
        while (suffix < text.Length && suffix < end - line.Position && text[^(suffix + 1)] == source[end - suffix - 1])
        {
            suffix++;
        }

        var spaces = text.Length - suffix;
        var content = end - suffix;
        if (spaces == 0)
        {
            return new(start, line.Position, content, end);
        }

        content--;
        var column = 0;
        foreach (var c in source.AsSpan(line.Position, content - line.Position))
        {
            column += c == '\t' ? 4 - column % 4 : 1;
        }

        if (column < line.Column)
        {
            return new(start, line.Position, content, end, spaces);
        }

        text = source[content..end];
        return new(start, line.Position, content, end);
    }

    internal static string Prefix(string source, CodeBlock code, bool continuation = true, bool asFence = false)
    {
        var end = code.Span.Start;
        var from = end;
        var padding = 0;
        if (code is FencedCodeBlock)
        {
            while (from > 0 && source[from - 1] is not ('\r' or '\n'))
            {
                from--;
            }
        }
        else
        {
            var first = code.Lines.Lines[0];
            from = end = first.Position;
            var target = first.Column - (asFence ? 4 : 0);
            var column = 0;
            while (column < target && end < source.Length && source[end] is not ('\r' or '\n'))
            {
                var next = Advance(column, source[end]);
                if (next > target)
                {
                    break;
                }

                column = next;
                end++;
            }

            padding = target - column;
        }

        var prefix = continuation ? MarkdownBlockFormat.ContinuationPrefix(source, code, from, end) : source[from..end];
        return padding == 0 ? prefix : prefix + new string(' ', padding);
    }

    internal static bool TryReadBlank(
        string source,
        int from,
        int end,
        int start,
        string prefix,
        out MarkdownCodeLine line,
        out string text)
    {
        line = default;
        text = "";
        var index = from;
        var column = 0;
        var target = 0;
        foreach (var ch in prefix)
        {
            if (ch is not (' ' or '\t'))
            {
                SkipIndent();
                if (column != target || index >= end || source[index] != ch)
                {
                    return false;
                }

                index++;
                column++;
            }

            target = Advance(target, ch);
        }

        SkipIndent();
        if (column < target || source.AsSpan(index, end - index).ContainsAnyExcept(' ', '\t'))
        {
            return false;
        }

        var spaces = column - target;
        var content = spaces == 0 ? index : index - 1;
        line = new(start, from, content, end, spaces);
        text = spaces == 0 ? source[index..end] : new string(' ', spaces) + source[index..end];
        return true;

        void SkipIndent()
        {
            while (column < target && index < end && source[index] is ' ' or '\t')
            {
                column = Advance(column, source[index++]);
            }
        }
    }

    private static int Advance(int column, char ch)
    {
        return column + (ch == '\t' ? 4 - column % 4 : 1);
    }

    internal static string Body(string source, LeafBlock code)
    {
        if (code.Lines.Count == 0)
        {
            return "";
        }

        var prefix = code is CodeBlock block ? Prefix(source, block) : null;
        var body = new StringBuilder();
        for (var i = 0; i < code.Lines.Count; i++)
        {
            var line = Read(source, code.Lines.Lines[i], body.Length, out var text, prefix);
            body.Append(text);
            if (i + 1 < code.Lines.Count)
            {
                body.Append(source.AsSpan(line.End, BreakLength(source.AsSpan(line.End))));
            }
        }

        return body.ToString();
    }

    internal static int BreakLength(ReadOnlySpan<char> text)
    {
        return text.StartsWith("\r\n") ? 2 : !text.IsEmpty && text[0] is '\r' or '\n' ? 1 : 0;
    }
}
