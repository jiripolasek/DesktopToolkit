// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Net;
using System.Text;
using HtmlAgilityPack;
using Markdig.Helpers;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed class MarkdownDocumentNavigation
{
    internal IReadOnlyList<MarkdownHeading> Outline { get; }

    internal Dictionary<string, int> Targets { get; } = new(StringComparer.Ordinal);

    internal MarkdownDocumentNavigation(MarkdownDocumentSnapshot document)
    {
        var headings = new List<MarkdownHeading>();
        var anchors = new List<(int Offset, string Id)>();
        if (document.SyntaxTree is { } tree)
        {
            foreach (var block in tree.Descendants<Block>())
            {
                if (block is HeadingBlock heading)
                {
                    var title = heading.Inline is { } inline ? MarkdownHeading.PlainText(inline) : string.Empty;
                    headings.Add(new(document, heading, heading.Level, title, heading.Span.Start, heading.Span.Length));
                }

                if (block is HtmlBlock { Type: not HtmlBlockType.Comment } html)
                {
                    var raw = document.Text.Substring(html.Span.Start, html.Span.Length);
                    if (MarkdownContentLimits.ParseHtml(raw) is { } parsed)
                    {
                        Visit(parsed.DocumentNode, html);
                    }
                }
                else if (block is LeafBlock { Inline: { } content })
                {
                    var literalTag = string.Empty;
                    foreach (var tag in content.Descendants<HtmlInline>())
                    {
                        var name = MarkdownInlineHtml.Name(tag.Tag);
                        if (tag.Tag.StartsWith("</", StringComparison.Ordinal))
                        {
                            if (name == literalTag)
                            {
                                literalTag = string.Empty;
                            }

                            continue;
                        }

                        if (literalTag.Length != 0 || tag.Tag.StartsWith("<!", StringComparison.Ordinal))
                        {
                            continue;
                        }

                        if (IsLiteral(name))
                        {
                            literalTag = name;
                            continue;
                        }

                        if (tag.Tag.Contains('=') && MarkdownContentLimits.ParseHtml(tag.Tag)?.DocumentNode.FirstChild is { } node)
                        {
                            AddAttributes(node, tag.Span.Start);
                        }
                    }
                }
            }
        }

        var roots = new List<MarkdownHeading>();
        var parents = new Stack<MarkdownHeading>();
        var assigned = new HashSet<string>(StringComparer.Ordinal);
        var suffixes = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var heading in headings.OrderBy(h => h.SourceStart))
        {
            var slug = LinkHelper.UrilizeAsGfm(heading.Title);
            var id = slug;
            if (!assigned.Add(id))
            {
                var suffix = suffixes.GetValueOrDefault(slug);
                do
                {
                    id = slug + "-" + (++suffix).ToString(System.Globalization.CultureInfo.InvariantCulture);
                } while (!assigned.Add(id));

                suffixes[slug] = suffix;
            }

            heading.Id = id;
            anchors.Add((heading.SourceStart, id));
            while (parents.TryPeek(out var prior) && prior.Level >= heading.Level)
            {
                parents.Pop();
            }

            if (parents.TryPeek(out var parent))
            {
                parent.AddChild(heading);
            }
            else
            {
                roots.Add(heading);
            }

            parents.Push(heading);
        }

        this.Outline = roots.AsReadOnly();
        foreach (var (offset, id) in anchors.OrderBy(a => a.Offset))
        {
            this.Targets.TryAdd(id, offset);
        }

        void AddAttributes(HtmlNode node, int offset)
        {
            if (node.GetAttributeValue("id", "") is { Length: > 0 } id)
            {
                anchors.Add((offset, WebUtility.HtmlDecode(id)));
            }

            if (node.Name == "a" && node.GetAttributeValue("name", "") is { Length: > 0 } name)
            {
                anchors.Add((offset, WebUtility.HtmlDecode(name)));
            }
        }

        void Visit(HtmlNode node, HtmlBlock owner)
        {
            if (node.NodeType == HtmlNodeType.Element)
            {
                if (IsLiteral(node.Name))
                {
                    return;
                }

                var start = owner.Span.Start + node.OuterStartIndex;
                AddAttributes(node, start);
                if (node.Name is ['h', >= '1' and <= '6'])
                {
                    var title = new StringBuilder();
                    AppendTitle(node, title);
                    var normalized = string.Join(" ", title.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
                    headings.Add(new(document, owner, node.Name[1] - '0', normalized, start, node.OriginalOuterLength));
                }
            }

            foreach (var child in node.ChildNodes)
            {
                Visit(child, owner);
            }
        }
    }

    private static bool IsLiteral(string name)
    {
        return name is "pre" or "code" or "script" or "style" or "textarea" or "iframe" or "title" or "xmp" or "plaintext" or "noembed"
            or "noframes";
    }

    private static void AppendTitle(HtmlNode node, StringBuilder title)
    {
        if (node.NodeType == HtmlNodeType.Text)
        {
            title.Append(WebUtility.HtmlDecode(node.InnerText));
        }
        else if (node.Name == "br")
        {
            title.Append(' ');
        }
        else if (node.Name == "img")
        {
            title.Append(WebUtility.HtmlDecode(node.GetAttributeValue("alt", "")));
        }
        else
        {
            foreach (var child in node.ChildNodes)
            {
                AppendTitle(child, title);
            }
        }
    }
}
