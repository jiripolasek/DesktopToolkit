// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Net;
using System.Text;
using HtmlAgilityPack;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed class MarkdownHtmlPaste(HtmlNode root, Uri? sourceUri)
{
    private static readonly (MarkdownStyle Style, string Open, string Close)[] Marks =
    [
        (MarkdownStyle.Bold, "**", "**"), (MarkdownStyle.Italic, "*", "*"), (MarkdownStyle.Strike, "~~", "~~"),
        (MarkdownStyle.Underline, "<ins>", "</ins>"), (MarkdownStyle.Superscript, "<sup>", "</sup>"),
        (MarkdownStyle.Subscript, "<sub>", "</sub>"),
    ];

    internal bool ContainsLink => root.Descendants("a").Any(a => a.Attributes.Contains("href"));

    internal HtmlNode? Table { get; } = TableFragment(root);

    internal bool IsPicture => SingleElement(root, "img") is not null;

    internal bool ContainsImageOrTable => root.Descendants().Any(n => n.Name is "img" or "table");

    internal bool IsText(bool allowCode) => root.Descendants().All(n => n.NodeType != HtmlNodeType.Element
        || n.Name is "html" or "body" or "p" or "div" or "br"
        || allowCode && n.Name is ("pre" or "code")
        || n.Name == "span" && CssStyle(Attribute(n, "style")) == MarkdownStyle.Plain);

    internal string Text => VisibleText(root);

    internal bool IsAddress(string text)
    {
        return SingleElement(root, "a") is { } link
               && string.Equals(Attribute(link, "href"), text.Trim(), StringComparison.Ordinal)
               && VisibleText(link).Trim() == text.Trim();
    }

    internal static bool Hidden(HtmlNode node)
    {
        return node.NodeType == HtmlNodeType.Comment
               || node.Name is "head" or "meta" or "link" or "base" or "title" or "script" or "style" or "template" or "iframe" or "object"
                   or "embed" or "svg" or "noscript"
               || node.Attributes.Contains("hidden");
    }

    private static IEnumerable<HtmlNode> Content(HtmlNode node)
    {
        return node.ChildNodes.Where(n => !Hidden(n) && (n.NodeType != HtmlNodeType.Text || !string.IsNullOrWhiteSpace(n.InnerText)));
    }

    private static HtmlNode? TableFragment(HtmlNode node)
    {
        while (true)
        {
            var children = Content(node).Where(n => n.Name is not ("col" or "colgroup")).ToArray();
            if (children.Length == 0)
            {
                return null;
            }

            if (children.All(n => n.Name is "tr" or "thead" or "tbody" or "tfoot") || children.All(n => n.Name is "td" or "th"))
            {
                return node;
            }

            if (children.Length != 1)
            {
                return null;
            }

            node = children[0];
            if (node.Name == "table")
            {
                return node;
            }

            if (node.Name is not ("html" or "body" or "div" or "span"))
            {
                return null;
            }
        }
    }

    private static HtmlNode? SingleElement(HtmlNode parent, string name)
    {
        while (true)
        {
            var nodes = Content(parent).Take(2).ToArray();
            if (nodes.Length != 1)
            {
                return null;
            }

            parent = nodes[0];
            if (parent.Name == name)
            {
                return parent;
            }

            if (parent.Name is not ("html" or "body" or "div" or "span" or "p" or "a" or "figure"))
            {
                return null;
            }
        }
    }

    internal static string VisibleText(HtmlNode node)
    {
        var result = new StringBuilder();
        Append(node);
        return result.ToString().TrimEnd('\n');

        void Append(HtmlNode child)
        {
            if (Hidden(child))
            {
                return;
            }

            if (child is HtmlTextNode text)
            {
                result.Append(WebUtility.HtmlDecode(text.Text));
                return;
            }

            if (child.Name == "br")
            {
                result.Append('\n');
                return;
            }

            if (child.Name == "img")
            {
                result.Append(Attribute(child, "alt"));
                return;
            }

            foreach (var nested in child.ChildNodes)
            {
                Append(nested);
            }

            if (child.Name is "p" or "div" or "tr" or "li")
            {
                result.Append('\n');
            }
        }
    }

    internal bool HasBlockEdge(bool first)
    {
        var node = root;
        while (node.Name is "#document" or "html" or "body" or "div" or "section" or "article")
        {
            var children = Content(node);
            var child = first ? children.FirstOrDefault() : children.LastOrDefault();
            if (child is null)
            {
                return false;
            }

            node = child;
        }

        return node.Name is "h1" or "h2" or "h3" or "h4" or "h5" or "h6" or "blockquote" or "pre" or "table" or "ol" or "ul";
    }

    internal string ToMarkdown(
        MarkdownFeatures features,
        MarkdownConfiguration? configuration,
        MarkdownStyle inherited,
        MarkdownCodeFenceStyle fenceStyle,
        char before = ' ',
        char after = ' ',
        Guid? ownerId = null)
    {
        var canHtml = features.HasFlag(MarkdownFeatures.Html);
        var escapeDollars = configuration?.MathRenderer is not null;
        return Render(root, inherited).Trim('\n');

        string Children(HtmlNode parent, MarkdownStyle ambient)
        {
            var runs = new List<(string Value, MarkdownStyle Style)>();
            foreach (var child in parent.ChildNodes)
            {
                Visit(child, MarkdownStyle.Plain);
            }

            return Format(0, runs.Count, 0);

            string Styled(string value, int from, int to, int index)
            {
                var mark = Marks[index];
                var body = value.AsSpan().Trim(' ');
                if (body.IsEmpty || mark.Open[0] == '<')
                {
                    return Wrap(value, mark.Open, mark.Close);
                }

                var left = from > 0 ? runs[from - 1].Value[^1] : before;
                var right = to < runs.Count ? runs[to].Value[0] : after;

                static bool Punctuation(char c)
                {
                    return char.IsPunctuation(c) || char.IsSymbol(c);
                }

                // A delimiter next to a word cannot flank punctuation on its other side.
                if (value[0] != ' ' && Punctuation(body[0]) && !Punctuation(left) && !char.IsWhiteSpace(left)
                    || value[^1] != ' ' && Punctuation(body[^1]) && !Punctuation(right) && !char.IsWhiteSpace(right))
                {
                    if (!canHtml)
                    {
                        return value;
                    }

                    var tag = mark.Style == MarkdownStyle.Bold ? "strong" : mark.Style == MarkdownStyle.Italic ? "em" : "del";
                    return Wrap(value, "<" + tag + ">", "</" + tag + ">");
                }

                return Wrap(value, mark.Open, mark.Close);
            }

            void Visit(HtmlNode child, MarkdownStyle style)
            {
                if (Hidden(child))
                {
                    return;
                }

                if (child.Name is "span" or "b" or "strong" or "em" or "i" or "s" or "strike" or "del" or "u" or "ins" or "sup" or "sub")
                {
                    var mark = child.Name == "span" ? CssStyle(Attribute(child, "style")) : MarkdownInlineHtml.Style(child.Name);
                    if (!canHtml)
                    {
                        mark &= ~(MarkdownStyle.Underline | MarkdownInlineHtml.Scripts);
                    }

                    if (!features.HasFlag(MarkdownFeatures.Strikethrough))
                    {
                        mark &= ~MarkdownStyle.Strike;
                    }

                    foreach (var nested in child.ChildNodes)
                    {
                        Visit(nested, MarkdownInlineHtml.Combine(style, mark));
                    }

                    return;
                }

                var value = Render(child, ambient | style);
                if (value.Length > 0)
                {
                    runs.Add((value, style & ~ambient));
                }
            }

            string Format(int from, int to, int depth)
            {
                if (to == from + 1)
                {
                    var (value, style) = runs[from];
                    for (var i = Marks.Length - 1; i >= depth; i--)
                    {
                        if ((style & Marks[i].Style) != 0)
                        {
                            value = Styled(value, from, to, i);
                        }
                    }

                    return value;
                }

                var output = new StringBuilder();
                if (depth == Marks.Length)
                {
                    for (var i = from; i < to; i++)
                    {
                        Append(output, runs[i].Value);
                    }

                    return output.ToString();
                }

                var mark = Marks[depth];
                while (from < to)
                {
                    var active = (runs[from].Style & mark.Style) != 0;
                    var end = from + 1;
                    while (end < to && ((runs[end].Style & mark.Style) != 0) == active)
                    {
                        end++;
                    }

                    var value = Format(from, end, depth + 1);
                    Append(output, active ? Styled(value, from, end, depth) : value);
                    from = end;
                }

                return output.ToString();
            }
        }

        string Render(HtmlNode node, MarkdownStyle ambient)
        {
            if (Hidden(node))
            {
                return "";
            }

            if (node is HtmlTextNode text)
            {
                var literal = CollapseSpace(WebUtility.HtmlDecode(text.Text));
                return MarkdownLiteral.EscapeBlockStarts(MarkdownLiteral.Escape(literal, escapeDollars), true);
            }

            if (node.Name == "br")
            {
                return canHtml ? "<br />" : "\\\n";
            }

            if (node.Name == "code")
            {
                return MarkdownLiteral.CodeSpan(VisibleText(node).ReplaceLineEndings(" "));
            }

            if (node.Name == "pre")
            {
                var code = VisibleText(node).ReplaceLineEndings("\n");
                var fence = MarkdownBlockFormat.CreateCodeFence(code.Split('\n'), fenceStyle);
                return Block(fence + "\n" + code + "\n" + fence);
            }

            if (node.Name == "img")
            {
                return Link(node, MarkdownLiteral.Escape(Attribute(node, "alt"), escapeDollars), true);
            }

            if (node.Name is "ol" or "ul")
            {
                var ordinal = node.GetAttributeValue("start", 1);
                var items = new List<string>();
                foreach (var item in node.Elements("li"))
                {
                    var marker = node.Name == "ul" ? "- " : (ordinal++).ToString(System.Globalization.CultureInfo.InvariantCulture) + ". ";
                    items.Add(marker + Children(item, ambient).Trim().Replace("\n", "\n" + new string(' ', marker.Length)));
                }

                return Block(string.Join("\n", items));
            }

            if (node.Name == "table")
            {
                if (MarkdownPasteGrid.FromTable(node) is not { } grid)
                {
                    return Block(MarkdownLiteral.Escape(VisibleText(node), escapeDollars));
                }

                if (!features.HasFlag(MarkdownFeatures.PipeTables))
                {
                    var values = string.Join("\n", grid.Rows.Select(r => string.Join("\t", r)));
                    return Block(MarkdownLiteral.Escape(values, escapeDollars));
                }

                return Block(grid.ToPipeTable("\n", escapeDollars));
            }

            var inner = Children(node, ambient);
            return node.Name switch
            {
                "a" => Link(node, inner, false),
                "kbd" when canHtml => Wrap(inner, "<kbd>", "</kbd>"),
                "kbd" => MarkdownLiteral.CodeSpan(VisibleText(node)),
                "h1" or "h2" or "h3" or "h4" or "h5" or "h6" => Block(new string('#', node.Name[1] - '0') + " " + inner.Trim()),
                "blockquote" => Block("> " + inner.Trim().Replace("\n", "\n> ")),
                "p" or "div" or "section" or "article" => Block(inner),
                _ => inner,
            };
        }

        string Link(HtmlNode node, string label, bool image)
        {
            var address = Attribute(node, image ? "src" : "href").Trim();
            if (address.Length == 0 || address.Any(char.IsControl))
            {
                return label;
            }

            if (sourceUri is not null && Uri.TryCreate(sourceUri, address, out var absolute))
            {
                address = absolute.AbsoluteUri;
            }

            var resolved = MarkdownMedia.Resolve(address, sourceUri, image, configuration, ownerId);
            if (resolved?.Scheme is "http" or "https" || !image && resolved?.Scheme == "mailto")
            {
                address = resolved.AbsoluteUri;
            }
            else if (!(sourceUri is null && !image && address.StartsWith('#') && configuration?.ResolveResource is null))
            {
                return label;
            }

            return (image ? "![" : "[")
                   + label
                   + MarkdownElementEdit.LinkClosing(address, Attribute(node, "title").ReplaceLineEndings(" "));
        }
    }

    private static MarkdownStyle CssStyle(string style)
    {
        var value = MarkdownStyle.Plain;
        foreach (var item in style.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = item.IndexOf(':');
            if (separator < 0)
            {
                continue;
            }

            var property = item[..separator].Trim().ToLowerInvariant();
            var setting = item[(separator + 1)..].Trim().ToLowerInvariant();
            if (property == "font-weight" && (setting is "bold" or "bolder" || int.TryParse(setting, out var weight) && weight >= 600))
            {
                value |= MarkdownStyle.Bold;
            }

            if (property == "font-style" && setting is "italic" or "oblique")
            {
                value |= MarkdownStyle.Italic;
            }

            if (property is "text-decoration" or "text-decoration-line")
            {
                if (setting.Contains("line-through"))
                {
                    value |= MarkdownStyle.Strike;
                }

                if (setting.Contains("underline"))
                {
                    value |= MarkdownStyle.Underline;
                }
            }
        }

        return value;
    }

    private static void Append(StringBuilder output, string text)
    {
        if (text.Length == 0)
        {
            return;
        }

        if (text.StartsWith('\n') && output.Length > 0 && output[^1] == ' ')
        {
            output.Length--;
        }

        if (output.Length > 0 && output[^1] == '\n')
        {
            text = text.TrimStart(' ');
            var count = output.Length >= 2 && output[^2] == '\n' ? 2 : 1;
            while (count-- > 0 && text.StartsWith('\n'))
            {
                text = text[1..];
            }
        }
        else if (output.Length > 0 && output[^1] == ' ' && text.StartsWith(' '))
        {
            text = text[1..];
        }

        output.Append(text);
    }

    private static string Attribute(HtmlNode node, string name)
    {
        return WebUtility.HtmlDecode(node.GetAttributeValue(name, ""));
    }

    private static string Block(string value)
    {
        return "\n\n" + value.Trim(' ', '\n') + "\n\n";
    }

    private static string Wrap(string value, string open, string close)
    {
        var body = value.AsSpan().Trim(' ');
        if (body.IsEmpty)
        {
            return value;
        }

        var start = value.Length - value.AsSpan().TrimStart(' ').Length;
        return value[..start] + open + body.ToString() + close + value[(start + body.Length)..];
    }

    private static string CollapseSpace(string value)
    {
        var result = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            if (c is ' ' or '\t' or '\r' or '\n' or '\f')
            {
                if (result.Length == 0 || result[^1] != ' ')
                {
                    result.Append(' ');
                }
            }
            else
            {
                result.Append(c);
            }
        }

        return result.ToString();
    }
}
