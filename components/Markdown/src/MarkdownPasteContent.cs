// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text;
using HtmlAgilityPack;
using Windows.ApplicationModel.DataTransfer;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed record MarkdownPasteContent(string? Markdown, string? Text, MarkdownHtmlPaste? Html, bool SpreadsheetFormat = false)
{
    internal bool IsTabular =>
        this.SpreadsheetFormat || this.Html?.Table is not null || this.Html is null && this.Text?.Contains('\t') == true;

    internal string? PlainText =>
        this.Text
        ?? (this.Html?.Table is { } table && MarkdownPasteGrid.FromTable(table) is { } grid
            ? string.Join("\n", grid.Rows.Select(row => string.Join('\t', row)))
            : this.Html?.Text);

    internal MarkdownPasteGrid? Grid()
    {
        var table = this.Html?.Table;
        var html = table is null ? null : MarkdownPasteGrid.FromTable(table);
        if (table is not null && html is null)
        {
            return null;
        }

        if (this.Text is null)
        {
            return html;
        }

        var text = MarkdownPasteGrid.FromText(this.Text);
        if (html is not null && (text is null || text.Columns != html.Columns || text.Rows.Count != html.Rows.Count))
        {
            return html;
        }

        return text;
    }

    private static MarkdownHtmlPaste? ReadHtml(string format)
    {
        if (format.Length > MarkdownContentLimits.ClipboardCharacters)
        {
            return null;
        }

        Uri? source = null;
        var startHtml = -1;
        var endHtml = -1;
        var startFragment = -1;
        var endFragment = -1;
        using var header = new StringReader(format);
        while (header.ReadLine() is { Length: > 0 } line && !line.Contains('<'))
        {
            var colon = line.IndexOf(':');
            if (colon < 0)
            {
                break;
            }

            var value = line.AsSpan(colon + 1).Trim();
            var key = line[..colon];
            if (key.Equals("SourceURL", StringComparison.OrdinalIgnoreCase)
                && Uri.TryCreate(value.ToString(), UriKind.Absolute, out var uri)
                && uri.Scheme is "https" or "http")
            {
                source = uri;
            }

            if (!int.TryParse(value, out var offset))
            {
                continue;
            }

            switch (key)
            {
                case "StartHTML": startHtml = offset; break;
                case "EndHTML": endHtml = offset; break;
                case "StartFragment": startFragment = offset; break;
                case "EndFragment": endFragment = offset; break;
            }
        }

        string fragment;
        var bytes = Encoding.UTF8.GetBytes(format);
        if (startFragment >= 0 && startFragment < endFragment && endFragment <= bytes.Length)
        {
            // Excel can include a second pair of fragment markers before the actual selection.
            fragment = Encoding.UTF8.GetString(bytes, startFragment, endFragment - startFragment);
            if (startHtml >= 0 && startHtml < startFragment && endFragment <= endHtml)
            {
                var length = Math.Min(endHtml, bytes.Length) - startHtml;
                var context = Encoding.UTF8.GetString(bytes, startHtml, length);
                var left = Encoding.UTF8.GetCharCount(bytes, startHtml, startFragment - startHtml);
                var right = left + fragment.Length;
                if (MarkdownContentLimits.ParseHtml(context)?.DocumentNode is { } document)
                {
                    var result = new StringBuilder();
                    foreach (var node in InlineAncestors(document, left, atEnd: false))
                    {
                        result.Append(context.AsSpan(node.OuterStartIndex, node.InnerStartIndex - node.OuterStartIndex));
                    }

                    result.Append(fragment);
                    foreach (var node in InlineAncestors(document, right, atEnd: true).Reverse())
                    {
                        result.Append("</").Append(node.Name).Append('>');
                    }

                    fragment = result.ToString();
                }
            }
        }
        else
        {
            fragment = HtmlFormatHelper.GetStaticFragment(format);
        }

        if (string.IsNullOrEmpty(fragment))
        {
            return null;
        }

        return MarkdownContentLimits.ParseHtml(fragment)?.DocumentNode is { } root ? new(root, source) : null;
    }

    // CF_HTML byte offsets may select just a few letters inside an enclosing link or styled span.
    private static IEnumerable<HtmlNode> InlineAncestors(HtmlNode parent, int offset, bool atEnd)
    {
        while (true)
        {
            var node = parent.ChildNodes.FirstOrDefault(n =>
                n.NodeType == HtmlNodeType.Element
                && n.InnerLength > 0
                && (atEnd
                    ? n.InnerStartIndex < offset && offset <= n.InnerStartIndex + n.InnerLength
                    : n.InnerStartIndex <= offset && offset < n.InnerStartIndex + n.InnerLength));
            if (node is null)
            {
                yield break;
            }

            if (node.Name is "a" or "span" or "b" or "strong" or "em" or "i" or "s" or "strike" or "del" or "u" or "ins" or "sup" or "sub"
                    or "code" or "kbd"
                || MarkdownHtmlPaste.Hidden(node))
            {
                yield return node;
            }

            parent = node;
        }
    }

    internal static async Task<MarkdownPasteContent> ReadAsync(DataPackageView data, bool rich, bool preferTable = false)
    {
        string? markdown = null;
        if (rich && (data.Contains(MarkdownClipboard.ImageSourceFormat) || data.Contains(MarkdownClipboard.MarkdownFormat)))
        {
            try
            {
                markdown = await MarkdownClipboard.ReadMarkdownAsync(data);
                if (markdown is not null
                    && (!preferTable || data.Contains(MarkdownClipboard.ImageSourceFormat) || !data.Contains(StandardDataFormats.Html)))
                {
                    return new(markdown, null, null);
                }
            }
            catch (Exception error) when (MarkdownClipboard.Unavailable(error))
            {
            }
        }

        string? text = null;
        if (data.Contains(StandardDataFormats.Text))
        {
            try
            {
                text = await data.GetTextAsync();
            }
            catch (Exception error) when (MarkdownClipboard.Unavailable(error))
            {
            }
        }

        if (text is null && data.Contains(StandardDataFormats.WebLink))
        {
            try
            {
                text = (await data.GetWebLinkAsync()).AbsoluteUri;
            }
            catch (Exception error) when (MarkdownClipboard.Unavailable(error))
            {
            }
        }

        MarkdownHtmlPaste? html = null;
        if ((rich || text is null) && data.Contains(StandardDataFormats.Html))
        {
            try
            {
                html = ReadHtml(await data.GetHtmlFormatAsync());
            }
            catch (Exception error) when (MarkdownClipboard.Unavailable(error) || error is ArgumentException or FormatException)
            {
            }
        }

        var spreadsheet = rich && data.AvailableFormats.Any(name => name is "Biff12" or "Biff8" or "Biff5" or "XML Spreadsheet");
        return new(preferTable && html?.Table is not null ? null : markdown, text, html, spreadsheet);
    }
}
