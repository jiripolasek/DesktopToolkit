// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text;

namespace JPSoftworks.DesktopToolkit.Controls;

internal enum TablePart { Table, Row, Column }

internal static class MarkdownTable
{
    internal const string LineBreak = "<br />";

    internal static bool IsBreakTag(string tag)
    {
        return tag.Length >= 4
               && tag.StartsWith("<br", StringComparison.OrdinalIgnoreCase)
               && (tag[3] is '>' or '/' || char.IsWhiteSpace(tag[3]));
    }

    /// <summary>Creates a pipe table; rows include the header row.</summary>
    internal static string CreateSource(string newline, int columns = 2, int rows = 2)
    {
        var headers = Enumerable.Range(1, columns).Select(i => EscapePipes(WinUIResourceStrings.FormatDefault("ColumnFormat", i)));
        var lines = new List<string>
        {
            "| " + string.Join(" | ", headers) + " |", "|" + string.Concat(Enumerable.Repeat(" --- |", columns))
        };
        lines.AddRange(Enumerable.Repeat("|" + string.Concat(Enumerable.Repeat("  |", columns)), rows - 1));
        return string.Join(newline, lines);
    }

    // A pipe table consumes the escape before a bar. Terminate the command before any following letter.
    internal const string DoubleBar = @"\Vert{}";

    internal static string EscapePipes(string value, ReadOnlySpan<char> equationPrefix = default)
    {
        var output = new StringBuilder();
        var slashes = equationPrefix.Length - equationPrefix.TrimEnd('\\').Length;
        foreach (var c in value.ReplaceLineEndings(LineBreak).Replace("\v", LineBreak))
        {
            if (c == '|')
            {
                if (slashes % 2 == 0)
                {
                    output.Append('\\');
                }
                else if (!equationPrefix.IsEmpty)
                {
                    output.Append(DoubleBar.AsSpan(1));
                    slashes = 0;
                    continue;
                }
            }

            output.Append(c);
            slashes = c == '\\' ? slashes + 1 : 0;
        }

        return output.ToString();
    }
}
