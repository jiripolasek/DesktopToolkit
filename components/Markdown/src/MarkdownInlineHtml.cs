// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

internal static class MarkdownInlineHtml
{
    internal const MarkdownStyle Scripts = MarkdownStyle.Superscript | MarkdownStyle.Subscript;
    internal const float ScriptScale = .75f;

    internal static string EncodeText(string text)
    {
        return text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
    }

    internal static float ScaleAt(int depth)
    {
        return MathF.Pow(ScriptScale, Math.Min(depth, 8));
    }

    internal static float BaselineShift(MarkdownStyle script, int depth)
    {
        return (script == MarkdownStyle.Superscript ? -.4f : .2f) * (1 - ScaleAt(depth)) / (1 - ScriptScale);
    }

    internal static MarkdownStyle Style(string tag)
    {
        return tag switch
        {
            "sup" => MarkdownStyle.Superscript,
            "sub" => MarkdownStyle.Subscript,
            "ins" or "u" => MarkdownStyle.Underline,
            "b" or "strong" or "summary" => MarkdownStyle.Bold,
            "i" or "em" => MarkdownStyle.Italic,
            "s" or "del" or "strike" => MarkdownStyle.Strike,
            "kbd" or "code" or "pre" => MarkdownStyle.Code,
            "a" => MarkdownStyle.LinkLabel,
            _ => MarkdownStyle.Plain,
        };
    }

    internal static MarkdownStyle OpeningStyle(string opening)
    {
        return opening switch
        {
            "*" or "_" => MarkdownStyle.Italic,
            "**" or "__" => MarkdownStyle.Bold,
            "***" or "___" => MarkdownStyle.Bold | MarkdownStyle.Italic,
            "~~" or "~" => MarkdownStyle.Strike,
            "^" or "^(" => MarkdownStyle.Superscript,
            _ => Name(opening) switch { "summary" => MarkdownStyle.Plain, var name => Style(name) },
        };
    }

    internal static MarkdownStyle Combine(MarkdownStyle parent, MarkdownStyle child)
    {
        return ((child & Scripts) != 0 ? parent & ~Scripts : parent) | child;
    }

    internal static string Name(ReadOnlySpan<char> tag)
    {
        if (tag.Length < 3 || tag[0] != '<')
        {
            return "";
        }

        var start = tag[1] == '/' ? 2 : 1;
        var end = start;
        while (end < tag.Length && char.IsAsciiLetterOrDigit(tag[end]))
        {
            end++;
        }

        if (end == start || end >= tag.Length || !(tag[end] is '>' or '/' || char.IsWhiteSpace(tag[end])))
        {
            return "";
        }

        return tag[start..end].ToString().ToLowerInvariant();
    }
}
