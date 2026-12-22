// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text;
using Markdig.Helpers;
using Markdig.Parsers.Inlines;

namespace JPSoftworks.DesktopToolkit.Controls;

internal static class MarkdownLiteral
{
    internal static string CodeSpan(string text, bool inTable = false)
    {
        if (text.Length == 0)
        {
            return "";
        }

        var longest = 0;
        var ticks = 0;
        foreach (var c in text)
        {
            ticks = c == (char)96 ? ticks + 1 : 0;
            longest = Math.Max(longest, ticks);
        }

        var fence = new string((char)96, longest + 1);
        var pad = text[0] == (char)96
                  || text[^1] == (char)96
                  || text[0] == ' ' && text[^1] == ' ' && text.AsSpan().IndexOfAnyExcept(' ') >= 0;
        if (inTable)
        {
            text = text.Replace("|", "\\|", StringComparison.Ordinal);
        }

        return pad ? fence + " " + text + " " + fence : fence + text + fence;
    }

    internal static string EscapeBlockStarts(string text, bool first)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        for (var i = first ? 0 : 1; i < lines.Length; i++)
        {
            var raw = lines[i];
            var line = raw.AsSpan().TrimStart(" \t");
            var indent = raw.Length - line.Length;
            if (indent >= 4 || raw.AsSpan(0, indent).Contains('\t'))
            {
                lines[i] = (raw[0] == '\t' ? "&#9;" : "&#32;") + raw[1..];
                continue;
            }

            if (line.IsEmpty)
            {
                continue;
            }

            var marker = BlockMarker(line);
            if (marker >= 0)
            {
                lines[i] = raw.Insert(indent + marker, "\\");
            }
        }

        return string.Join("\n", lines);
    }

    internal static int BlockMarker(ReadOnlySpan<char> line)
    {
        if (line.IsEmpty)
        {
            return -1;
        }

        var marker = 0;
        while (marker < line.Length && char.IsAsciiDigit(line[marker]))
        {
            marker++;
        }

        if (marker is > 0 and <= 9
            && marker < line.Length
            && line[marker] is '.' or ')'
            && (marker + 1 == line.Length || char.IsWhiteSpace(line[marker + 1])))
        {
            return marker;
        }

        var unordered = line[0] is '-' or '+' && (line.Length == 1 || char.IsWhiteSpace(line[1]));
        var title = line.TrimStart('#');
        var heading = line[0] == '#' && line.Length - title.Length <= 6 && (title.IsEmpty || char.IsWhiteSpace(title[0]));
        var rule = line[0] is '-' or '=' && line.TrimEnd().IndexOfAnyExcept(line[0], ' ', '\t') < 0;
        return unordered || heading || rule ? 0 : -1;
    }

    internal static bool NeedsEscape(char c) => c is '\\' or '*' or '_' or '[' or ']' or '<' or '>' or '~' or (char)96;

    internal static string Escape(string text, bool escapeDollars = false)
    {
        var output = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            var entity = new StringSlice(text, i, text.Length - 1);
            if (c == '&' && HtmlEntityParser.TryParse(ref entity, out _, out _)
                || NeedsEscape(c) || escapeDollars && c == '$')
            {
                output.Append('\\');
            }

            output.Append(c);
        }

        return output.ToString();
    }
}
