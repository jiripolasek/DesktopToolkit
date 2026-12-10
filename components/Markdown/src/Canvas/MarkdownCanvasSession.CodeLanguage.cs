// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using Markdig.Syntax;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasSession
{
    internal bool CanSetCodeLanguage(CanvasParagraph part)
    {
        return this.Document.Editing
               && this.FormattingPolicy.Allows(MarkdownBlockFormatOptions.CodeBlocks)
               && part.Kind == CanvasParagraphKind.Code
               && (part.IsHtml
                   ? part.HtmlCodeTags is not null
                     && this.CanAuthor(part.Table?.Syntax is not null ? MarkdownPipeCellBlocks.Features : MarkdownFeatures.Html)
                   : part.Block?.Syntax is CodeBlock);
    }

    internal bool SetCodeLanguage(CanvasParagraph part, string language)
    {
        return this.Execute(draft => draft.SetCodeLanguageCore(part, language));
    }

    private bool SetCodeLanguageCore(CanvasParagraph part, string language)
    {
        if (!this.CanSetCodeLanguage(part)
            || !MarkdownCodeLanguage.IsValidId(language)
            || string.Equals(part.FenceInfo ?? "", language, StringComparison.Ordinal))
        {
            return false;
        }

        var doc = this.Document;
        var index = doc.Parts.IndexOf(part);
        if (index < 0)
        {
            return false;
        }

        var source = doc.Source;
        var edits = new List<CodeEdit>();
        if (part.Fence is { } fence)
        {
            var end = doc.LineEnd(part.From);
            var from = part.From + fence.OpeningFencedCharCount;
            while (from < end && char.IsWhiteSpace(source[from]))
            {
                from++;
            }

            var to = from;
            while (to < end && !char.IsWhiteSpace(source[to]))
            {
                to++;
            }

            // An explicit plain language keeps trailing fence arguments from becoming the language.
            if (language.Length == 0 && !source.AsSpan(to, end - to).Trim().IsEmpty)
            {
                language = "text";
            }

            edits.Add(new(from, to, language));
        }
        else if (part.HtmlCodeTags is { } tags)
        {
            if (tags.Code is { } wrapper)
            {
                ChangeClass(wrapper);
            }

            ChangeClass(tags.Pre);
            if (edits.Count == 0 && language.Length > 0)
            {
                ChangeClass(tags.Code ?? tags.Pre, add: true);
            }
        }
        else if (part.CodeLines is { Count: > 0 } && part.Block?.Syntax is CodeBlock indented)
        {
            edits.Add(this.FenceIndentedCode(part, indented, [], language));
        }
        else
        {
            return false;
        }

        var updated = new StringBuilder(source);
        foreach (var edit in edits.OrderByDescending(e => e.From))
        {
            updated.Remove(edit.From, edit.To - edit.From).Insert(edit.From, edit.Text);
        }

        var value = updated.ToString();
        if (value == source)
        {
            return false;
        }

        var next = this.Project(value);
        if (next.Text != doc.Text
            || next.Parts.Count != doc.Parts.Count
            || !string.Equals(next.Parts[index].FenceInfo ?? "", language, StringComparison.Ordinal))
        {
            return false;
        }

        this.CommitEdit(next, this.Selection);
        return true;

        void ChangeClass(CanvasHtmlTag tag, bool add = false)
        {
            if (!add && language.Length > 0 && edits.Count > 0)
            {
                return;
            }

            var opening = source[tag.From..tag.OpenEnd];
            var node = HtmlNode.CreateNode(opening);
            var attribute = node.Attributes["class"];
            if (attribute is null)
            {
                if (add)
                {
                    var at = tag.OpenEnd - (opening.EndsWith("/>", StringComparison.Ordinal) ? 2 : 1);
                    edits.Add(new(at, at, " class=\"language-" + language + "\""));
                }

                return;
            }

            if (attribute.QuoteType == AttributeValueQuote.WithoutValue)
            {
                if (add)
                {
                    var at = tag.From + attribute.StreamPosition + attribute.Name.Length;
                    edits.Add(new(at, at, "=\"language-" + language + "\""));
                }

                return;
            }

            var start = tag.From + attribute.ValueStartIndex;
            var raw = source.Substring(start, attribute.ValueLength);
            // Preserve unrelated class tokens and the author's choice of quotes.
            var (classes, changed) = ChangeLanguageTokens(raw, language);
            if (add)
            {
                classes = raw.Length == 0 ? "language-" + language : raw + " language-" + language;
            }

            if (!add && !changed)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(WebUtility.HtmlDecode(classes)))
            {
                var left = tag.From + attribute.StreamPosition;
                while (left > tag.From && char.IsWhiteSpace(source[left - 1]))
                {
                    left--;
                }

                var right = start
                            + raw.Length
                            + (attribute.QuoteType is AttributeValueQuote.SingleQuote or AttributeValueQuote.DoubleQuote ? 1 : 0);
                edits.Add(new(left, right, ""));
                return;
            }

            if (attribute.QuoteType == AttributeValueQuote.None && classes.Any(char.IsWhiteSpace))
            {
                classes = "\"" + classes + "\"";
            }

            edits.Add(new(start, start + raw.Length, classes));
        }
    }

    private static (string Value, bool Changed) ChangeLanguageTokens(string raw, string language)
    {
        var result = new StringBuilder(raw.Length);
        var from = 0;
        var changed = false;
        foreach (Match separator in Regex.Matches(raw, @"\s+|&(?:#[xX][\da-fA-F]+|#\d+|[a-zA-Z]+);"))
        {
            if (separator.Value[0] == '&' && !string.IsNullOrWhiteSpace(WebUtility.HtmlDecode(separator.Value)))
            {
                continue;
            }

            AppendToken(separator.Index);
            result.Append(separator.Value);
            from = separator.Index + separator.Length;
        }

        AppendToken(raw.Length);
        return (result.ToString(), changed);

        void AppendToken(int to)
        {
            var token = raw[from..to];
            var decoded = WebUtility.HtmlDecode(token);
            if (decoded.Length > 9
                && decoded.StartsWith("language-", StringComparison.OrdinalIgnoreCase)
                && (!changed || language.Length == 0))
            {
                if (language.Length > 0)
                {
                    result.Append("language-").Append(language);
                }

                changed = true;
            }
            else
            {
                result.Append(token);
            }
        }
    }
}
