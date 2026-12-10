// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using HtmlAgilityPack;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed record CanvasHtmlTag(string Name, int From, int OpenEnd, int CloseStart, int To)
{
    internal static CanvasHtmlTag Read(HtmlNode node, int offset, int limit, string source)
    {
        var from = Math.Clamp(offset + node.OuterStartIndex, offset, limit);
        var openEnd = offset + node.InnerStartIndex;
        if (openEnd <= from || openEnd > limit)
        {
            var quote = '\0';
            openEnd = from;
            while (openEnd < limit)
            {
                var c = source[openEnd++];
                if (quote != '\0')
                {
                    if (c == quote)
                    {
                        quote = '\0';
                    }
                }
                else if (c is '\'' or '"')
                {
                    quote = c;
                }
                else if (c == '>')
                {
                    break;
                }
            }
        }

        if (node.EndNode is { OuterStartIndex: >= 0, OriginalOuterLength: > 0 } end && end != node)
        {
            var close = Math.Clamp(offset + end.OuterStartIndex, openEnd, limit);
            return new(node.Name, from, openEnd, close, Math.Clamp(close + end.OriginalOuterLength, close, limit));
        }

        var implicitEnd = node.NextSibling is { } next ? Math.Clamp(offset + next.OuterStartIndex, openEnd, limit) : limit;
        return new(node.Name, from, openEnd, implicitEnd, implicitEnd);
    }
}

internal static class MarkdownHtmlList
{
    private static readonly string[] RomanOnes = ["", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX"];
    private static readonly string[] RomanTens = ["", "X", "XX", "XXX", "XL", "L", "LX", "LXX", "LXXX", "XC"];
    private static readonly string[] RomanHundreds = ["", "C", "CC", "CCC", "CD", "D", "DC", "DCC", "DCCC", "CM"];

    internal static string Marker(long ordinal, string type)
    {
        var digits = ordinal.ToString(CultureInfo.InvariantCulture);
        if (type is "a" or "A" && ordinal > 0)
        {
            digits = "";
            while (ordinal > 0)
            {
                ordinal--;
                digits = (char)((type == "a" ? 'a' : 'A') + ordinal % 26) + digits;
                ordinal /= 26;
            }
        }
        else if (type is "i" or "I" && ordinal is > 0 and <= 3999)
        {
            digits = new string('M', (int)ordinal / 1000)
                     + RomanHundreds[ordinal / 100 % 10]
                     + RomanTens[ordinal / 10 % 10]
                     + RomanOnes[ordinal % 10];
            if (type == "i")
            {
                digits = digits.ToLowerInvariant();
            }
        }

        return digits + ".";
    }

    internal static string ContinuationOpening(string opening, string name, long? ordinal, bool split)
    {
        var closing = "</" + name + ">";
        var element = HtmlNode.CreateNode(opening + closing);
        var changed = false;
        if (split && element.Attributes["id"] is { } id)
        {
            id.Remove();
            changed = true;
        }

        if (ordinal is { } value)
        {
            element.SetAttributeValue("start", value.ToString(CultureInfo.InvariantCulture));
            changed = true;
        }

        return changed ? element.OuterHtml[..^closing.Length] : opening;
    }
}
