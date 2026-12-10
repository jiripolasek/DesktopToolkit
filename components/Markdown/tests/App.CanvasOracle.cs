// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Net;
using HtmlAgilityPack;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private static bool CompareCanvasHtml(MarkdownCanvasDocument doc, string html, bool commonMarkAutolinks)
    {
        var fragment = new HtmlDocument();
        fragment.LoadHtml(html);
        if (fragment.DocumentNode.Descendants().Any(n =>
                n.NodeType == HtmlNodeType.Element
                && n.Name is not ("p" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6" or "strong" or "b" or "i" or "em" or "s" or "del"
                    or "code" or "br" or "a" or "img" or "pre" or "ol" or "ul" or "li" or "input" or "blockquote" or "hr" or "table"
                    or "thead" or "tbody" or "tr" or "td" or "th")))
        {
            return false;
        }

        var expected = new List<ExpectedBlock>();
        Children(fragment.DocumentNode);
        var actual = doc.Parts.Where(p => p != doc.Parts[^1] || p.Text.Length > 0 || p.From < p.To).ToList();
        Check(
            actual.Count == expected.Count,
            $"Expected {expected.Count} blocks, got {actual.Count}: [{string.Join(" / ", actual.Select(p => p.Text))}].");
        for (var i = 0; i < expected.Count; i++)
        {
            var p = actual[i];
            var target = expected[i];
            var mask = MarkdownStyle.Bold | MarkdownStyle.Italic | MarkdownStyle.Code | MarkdownStyle.LinkLabel | MarkdownStyle.Strike;
            var chars = p.Runs.SelectMany(r => r.Text.Select(c => (c, r.Style & mask))).ToList();
            // The base autolink examples omit the GFM extension for bare URLs.
            if (commonMarkAutolinks && !target.Text.Any(t => t.Style.HasFlag(MarkdownStyle.LinkLabel)))
            {
                chars = chars.Select(t => (t.c, t.Item2 & ~MarkdownStyle.LinkLabel)).ToList();
            }

            Check(
                chars.SequenceEqual(target.Text),
                $"Expected '{new string(target.Text.Select(t => t.Value).ToArray())}', got '{p.Text}' or different inline styles.");
            Check(
                p.Heading == target.Heading
                && (target.Tag == "pre") == (p.Kind == CanvasParagraphKind.Code)
                && (target.Tag == "hr") == (p.Kind == CanvasParagraphKind.Rule)
                && (target.Tag is "th" or "td") == (p.Table is not null)
                && (target.Tag == "th") == p.HeaderCell, $"Expected {target.Tag}, got {p.Kind}.");
        }

        return true;

        void Children(HtmlNode parent)
        {
            var pending = new List<HtmlNode>();

            void Flush()
            {
                if (pending.Any(n => n.NodeType == HtmlNodeType.Element || !string.IsNullOrWhiteSpace(n.InnerText)))
                {
                    Add("p", pending, trim: true);
                }

                pending.Clear();
            }

            foreach (var node in parent.ChildNodes)
            {
                switch (node.Name)
                {
                    case "li" when !node.ChildNodes.Any(n => n.NodeType == HtmlNodeType.Element || !string.IsNullOrWhiteSpace(n.InnerText)):
                        Flush();
                        Add("p", [], false);
                        break;
                    case "blockquote":
                    case "ol":
                    case "ul":
                    case "li":
                    case "table":
                    case "tr":
                    case "thead":
                    case "tbody":
                        Flush();
                        Children(node);
                        break;
                    case "hr":
                    case "p":
                    case "pre":
                    case "h1":
                    case "h2":
                    case "h3":
                    case "h4":
                    case "h5":
                    case "h6":
                    case "td":
                    case "th":
                        Flush();
                        Add(node.Name, node.ChildNodes, false);
                        break;
                    default: pending.Add(node); break;
                }
            }

            Flush();
        }

        void Add(string tag, IEnumerable<HtmlNode> nodes, bool trim)
        {
            var text = new List<(char Value, MarkdownStyle Style)>();
            var pre = tag == "pre";
            var skipLine = false;
            var task = false;
            foreach (var node in nodes)
            {
                Append(node, pre ? MarkdownStyle.Code : MarkdownStyle.Plain);
            }

            if (tag == "hr")
            {
                text.Add(('\uFFFC', MarkdownStyle.Plain));
            }

            if (pre && text.Count > 0 && text[^1].Value == '\n')
            {
                text.RemoveAt(text.Count - 1);
            }

            if (trim)
            {
                while (text.Count != 0 && text[0].Value == '\n')
                {
                    text.RemoveAt(0);
                }

                while (text.Count != 0 && text[^1].Value == '\n')
                {
                    text.RemoveAt(text.Count - 1);
                }
            }

            if (!pre)
            {
                for (var i = 0; i < text.Count; i++)
                {
                    if (text[i].Value == '\n')
                    {
                        text[i] = (' ', text[i].Style);
                    }
                }

                for (var i = 0; i < text.Count; i++)
                {
                    if (text[i].Value == '\v')
                    {
                        text[i] = ('\n', text[i].Style);
                    }
                }
            }

            expected.Add(new(tag, tag.Length == 2 && tag[0] == 'h' && char.IsDigit(tag[1]) ? tag[1] - '0' : 0, text));

            void Append(HtmlNode node, MarkdownStyle style)
            {
                if (node.NodeType == HtmlNodeType.Comment)
                {
                    return;
                }

                if (node.NodeType == HtmlNodeType.Text)
                {
                    var value = WebUtility.HtmlDecode(node.InnerText).ReplaceLineEndings("\n");
                    if (skipLine && value.StartsWith('\n'))
                    {
                        value = value[1..];
                    }

                    if (task)
                    {
                        value = value.TrimStart(' ');
                    }

                    skipLine = false;
                    task = false;
                    text.AddRange(value.Select(c => (c, style)));
                }
                else if (node.Name == "input")
                {
                    task = true;
                }
                else if (node.Name == "br")
                {
                    text.Add(('\v', style));
                    skipLine = true;
                }
                else if (node.Name == "img")
                {
                    text.Add(('\uFFFC', style));
                }
                else
                {
                    var extra = node.Name switch
                    {
                        "strong" or "b" => MarkdownStyle.Bold,
                        "em" or "i" => MarkdownStyle.Italic,
                        "code" => MarkdownStyle.Code,
                        "del" or "s" => MarkdownStyle.Strike,
                        "a" => MarkdownStyle.LinkLabel,
                        _ => MarkdownStyle.Plain,
                    };
                    foreach (var child in node.ChildNodes)
                    {
                        Append(child, style | extra);
                    }
                }
            }
        }
    }

    private sealed record ExpectedBlock(string Tag, int Heading, List<(char Value, MarkdownStyle Style)> Text);
}
