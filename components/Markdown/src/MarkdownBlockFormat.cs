// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Extensions.Tables;
using Markdig.Helpers;
using Markdig.Syntax;
using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Controls;

internal static class MarkdownBlockFormat
{
    internal static int ContentWidth(ListItemBlock item, string source)
    {
        if (item.ColumnWidth > 0)
        {
            return item.ColumnWidth;
        }

        // An empty marker has no content column. Count its digits, delimiter and padding.
        var end = item.Span.Start;
        while (end < source.Length && char.IsAsciiDigit(source[end]))
        {
            end++;
        }

        return end - item.Span.Start + 2;
    }

    internal static bool CanAlign(string name)
    {
        return name is "div" or "p" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6";
    }

    internal static TextAlignment? ToTextAlignment(TableColumnAlign? alignment)
    {
        return alignment switch
        {
            TableColumnAlign.Left => TextAlignment.Left,
            TableColumnAlign.Center => TextAlignment.Center,
            TableColumnAlign.Right => TextAlignment.Right,
            _ => null,
        };
    }

    internal static bool HasBlockAlignment(ReadOnlySpan<char> source)
    {
        if (!source.Contains("align", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var html = MarkdownContentLimits.ParseHtml(source.ToString());
        return html is not null
               && html.DocumentNode.Descendants().Any(n =>
                   CanAlign(n.Name) && n.GetAttributeValue("align", "").Trim().ToLowerInvariant() is "left" or "center" or "right");
    }

    internal static MarkdownAlertKind? AlertKind(string name)
    {
        return name.ToUpperInvariant() switch
        {
            "NOTE" => MarkdownAlertKind.Note,
            "TIP" => MarkdownAlertKind.Tip,
            "IMPORTANT" => MarkdownAlertKind.Important,
            "WARNING" => MarkdownAlertKind.Warning,
            "CAUTION" => MarkdownAlertKind.Caution,
            _ => null,
        };
    }

    internal static bool TryDiv(string raw, out string opening, out string text)
    {
        opening = string.Empty;
        text = string.Empty;
        var slice = new StringSlice(raw);
        if (!HtmlHelper.TryParseHtmlTag(ref slice, out var tag) || !IsDivTag(tag, false) || tag.EndsWith("/>", StringComparison.Ordinal))
        {
            return false;
        }

        var start = slice.Start;
        var close = raw.IndexOf('<', start);
        if (close < 0)
        {
            return false;
        }

        slice.Start = close;
        if (!HtmlHelper.TryParseHtmlTag(ref slice, out var closing) || !IsDivTag(closing, true) || !slice.IsEmpty)
        {
            return false;
        }

        opening = tag;
        text = System.Net.WebUtility.HtmlDecode(raw[start..close]);
        return true;
    }

    internal static bool IsDivTag(string tag, bool closing)
    {
        var name = closing ? "</div" : "<div";
        return tag.StartsWith(name, StringComparison.OrdinalIgnoreCase)
               && tag.Length > name.Length
               && (tag[name.Length] == '>' || char.IsWhiteSpace(tag[name.Length]));
    }

    internal static string? DivAlignment(string opening)
    {
        var rest = opening.AsSpan(4, opening.Length - 5).Trim();
        while (!rest.IsEmpty)
        {
            var i = 0;
            while (i < rest.Length && !char.IsWhiteSpace(rest[i]) && rest[i] != '=')
            {
                i++;
            }

            if (i == 0)
            {
                return null;
            }

            var name = rest[..i];
            rest = rest[i..].TrimStart();
            if (rest.IsEmpty || rest[0] != '=')
            {
                continue;
            }

            rest = rest[1..].TrimStart();
            if (rest.IsEmpty)
            {
                return null;
            }

            var quote = rest[0] is '\'' or '"' ? rest[0] : '\0';
            if (quote != '\0')
            {
                rest = rest[1..];
            }

            i = 0;
            while (i < rest.Length && (quote == '\0' ? !char.IsWhiteSpace(rest[i]) : rest[i] != quote))
            {
                i++;
            }

            if (name.Equals("align", StringComparison.OrdinalIgnoreCase))
            {
                return rest[..i].ToString().ToLowerInvariant();
            }

            rest = rest[(quote != '\0' && i < rest.Length ? i + 1 : i)..].TrimStart();
        }

        return null;
    }

    internal static string ContinuationPrefix(string source, Block syntax, int line, int until)
    {
        if (line == until)
        {
            return "";
        }

        var prefix = source.AsSpan(line, until - line).ToArray();
        for (Block? current = syntax; current is not null; current = current.Parent)
        {
            if (current is not ListItemBlock item || item.Span.Start < line || item.Span.Start >= until)
            {
                continue;
            }

            var i = item.Span.Start - line;
            while (i < prefix.Length && (char.IsAsciiDigit(prefix[i]) || prefix[i] is '.' or ')' or '-' or '+' or '*'))
            {
                prefix[i++] = ' ';
            }
        }

        return new string(prefix);
    }

    internal static string CreateCodeFence(string[] lines, MarkdownCodeFenceStyle style)
    {
        var marker = style == MarkdownCodeFenceStyle.Backtick ? '`' : '~';
        return new string(marker, RequiredFenceLength(lines, marker, 3));
    }

    internal static int RequiredFenceLength(string[] lines, char ch, int length)
    {
        foreach (var line in lines)
        {
            var trimmed = line.AsSpan().TrimStart(' ');
            if (line.Length - trimmed.Length > 3)
            {
                continue;
            }

            trimmed = trimmed.TrimEnd();
            if (trimmed.Length >= length && !trimmed.ContainsAnyExcept(ch))
            {
                length = trimmed.Length + 1;
            }
        }

        return length;
    }
}
