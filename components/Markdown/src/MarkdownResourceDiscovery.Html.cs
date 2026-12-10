// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using System.Net;
using HtmlAgilityPack;
using Markdig.Syntax;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownResourceDiscovery
{
    private void Html(MarkdownBlock owner, int start, int length, bool active, bool inPicture)
    {
        var fragment = this.Text.Substring(start, length);
        var parsed = MarkdownContentLimits.ParseHtml(fragment) ?? throw new InvalidDataException();
        foreach (var node in parsed.DocumentNode.Descendants())
        {
            if (node is HtmlTextNode && node.ParentNode?.Name == "details")
            {
                this.DisclosureText(owner, start + node.OuterStartIndex, node.OriginalOuterLength, active);
            }

            if (node.Name is not ("img" or "a" or "source"))
            {
                continue;
            }

            if (node.Name == "source" && !inPicture && node.ParentNode?.Name != "picture")
            {
                continue;
            }

            var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var attribute in node.Attributes)
            {
                if (!attributes.TryAdd(attribute.Name, WebUtility.HtmlDecode(attribute.Value) ?? "")
                    && attribute.Name is "href" or "src" or "srcset")
                {
                    throw new InvalidDataException();
                }
            }

            var values = new ReadOnlyDictionary<string, string>(attributes);
            var kind = node.Name == "a" ? MarkdownResourceKind.Link : MarkdownResourceKind.Image;
            foreach (var attribute in node.Attributes)
            {
                var set = attribute.Name == "srcset" && node.Name != "a";
                if (!set && !(node.Name == "img" && attribute.Name == "src" || node.Name == "a" && attribute.Name == "href"))
                {
                    continue;
                }

                var raw = attribute.Value;
                if (string.IsNullOrWhiteSpace(raw))
                {
                    continue;
                }

                var offset = attribute.ValueStartIndex;
                if (!fragment.AsSpan(offset).StartsWith(raw, StringComparison.Ordinal))
                {
                    throw new InvalidDataException();
                }

                var quote = fragment[offset - 1];
                var decoded = values[attribute.Name];
                if (set)
                {
                    foreach (var candidate in Candidates(raw, decoded))
                    {
                        AddValue(candidate.Start, candidate.Length, candidate.Address);
                    }
                }
                else
                {
                    AddValue(0, raw.Length, decoded);
                }

                void AddValue(int index, int count, string address)
                {
                    var from = start + offset + index;
                    var token = this.Add(
                        from, count, address, set ? MarkdownResourceSyntax.SourceSet : MarkdownResourceSyntax.HtmlAttribute,
                        value => EncodeHtml(value, quote, set));
                    token.Uses.Add(new(owner, from, count, kind, address, active, values));
                }
            }
        }
    }

    // The editor parses prose immediately following a summary inside the raw HTML block.
    private void DisclosureText(MarkdownBlock owner, int start, int length, bool active)
    {
        var text = this.Text.AsSpan(start, length);
        var body = text.TrimStart();
        if (body.IsEmpty || !body.ContainsAny('[', '@', ':'))
        {
            return;
        }

        start += length - body.Length;
        var source = body.ToString() + document.ReferenceDefinitions;
        var tree = MarkdownSyntax.Parse(source, document.ReadFeatures, document.EmojiProvider) ?? throw new InvalidDataException();
        foreach (var block in tree)
        {
            if (block.Span.Start < body.Length && block is LeafBlock { Inline: { } root })
            {
                this.Inlines(owner, root, active, start);
            }
        }
    }

    private static string? EncodeHtml(string value, char quote, bool set)
    {
        if (set && (value.StartsWith(',') || value.EndsWith(',')))
        {
            return null;
        }

        var encoded = value.Replace("&", "&amp;").Replace("|", "&#124;");
        if (quote != '"')
        {
            encoded = encoded.Replace("'", "&#39;");
        }

        if (quote != '\'')
        {
            encoded = encoded.Replace("\"", "&quot;");
        }

        return quote is '"' or '\'' ? encoded : encoded.Replace("=", "&#61;").Replace("\u0060", "&#96;");
    }

    private static IEnumerable<(int Start, int Length, string Address)> Candidates(string raw, string decoded)
    {
        var offsets = raw == decoded ? null : EntityOffsets(raw, decoded);

        int Offset(int i)
        {
            return offsets?[i] ?? i;
        }

        var cursor = 0;
        while (cursor < decoded.Length)
        {
            while (cursor < decoded.Length && char.IsWhiteSpace(decoded[cursor]))
            {
                cursor++;
            }

            if (cursor == decoded.Length)
            {
                break;
            }

            var start = cursor;
            while (cursor < decoded.Length && !char.IsWhiteSpace(decoded[cursor]))
            {
                cursor++;
            }

            var end = cursor;
            if (decoded[end - 1] == ',')
            {
                end--;
            }
            else
            {
                var comma = decoded.IndexOf(',', cursor);
                var descriptor = decoded[cursor..(comma < 0 ? decoded.Length : comma)].Trim();
                if (descriptor.Length > 0 && !MarkdownPictureSources.ValidDescriptor(descriptor))
                {
                    throw new InvalidDataException();
                }

                cursor = comma < 0 ? decoded.Length : comma + 1;
            }

            if (end <= start || decoded[start] == ',' || decoded[end - 1] == ',')
            {
                throw new InvalidDataException();
            }

            yield return (Offset(start), Offset(end) - Offset(start), decoded[start..end]);
        }
    }

    private static int[] EntityOffsets(string raw, string decoded)
    {
        var map = new int[decoded.Length + 1];
        int i = 0, j = 0;
        while (i < raw.Length)
        {
            var length = 1;
            var count = 1;
            if (raw[i] == '&')
            {
                var semicolon = raw.IndexOf(';', i, Math.Min(32, raw.Length - i));
                if (semicolon > i)
                {
                    var entity = raw[i..(semicolon + 1)];
                    var value = WebUtility.HtmlDecode(entity);
                    if (value != entity && !entity.AsSpan(1).Contains('&'))
                    {
                        length = entity.Length;
                        count = value.Length;
                    }
                }
            }

            for (var k = 0; k < count; k++)
            {
                map[j++] = i;
            }

            i += length;
        }

        if (j != decoded.Length)
        {
            throw new InvalidDataException();
        }

        map[j] = raw.Length;
        return map;
    }
}
