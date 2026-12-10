// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Text;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownPad;

internal enum TextEncodingKind { Utf8, Utf8Bom, Utf16LittleEndian, Utf16BigEndian, Latin1 }

internal enum LineEnding { CrLf, Lf, Cr, Mixed }

/// <summary>The byte-level shape of a text file, kept so saving does not rewrite unrelated bytes.</summary>
internal readonly record struct TextFileFormat(TextEncodingKind Encoding, LineEnding LineEnding)
{
    internal static TextFileFormat Default => new(TextEncodingKind.Utf8, LineEnding.CrLf);

    internal string EncodingLabel => this.Encoding switch
    {
        TextEncodingKind.Utf8Bom => "UTF-8 with BOM",
        TextEncodingKind.Utf16LittleEndian => "UTF-16 LE",
        TextEncodingKind.Utf16BigEndian => "UTF-16 BE",
        TextEncodingKind.Latin1 => "Western (Latin-1)",
        _ => "UTF-8",
    };

    internal string LineEndingLabel => LabelFor(this.LineEnding);

    internal static string LabelFor(LineEnding ending)
    {
        return ending switch
        {
            LineEnding.Lf => "Unix (LF)",
            LineEnding.Cr => "Macintosh (CR)",
            LineEnding.Mixed => "Mixed",
            _ => "Windows (CRLF)",
        };
    }

    internal static (string Text, TextFileFormat Format) Decode(byte[] bytes)
    {
        TextEncodingKind kind;
        string text;
        if (bytes.AsSpan().StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }))
        {
            kind = TextEncodingKind.Utf8Bom;
            text = System.Text.Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        }
        else if (bytes.AsSpan().StartsWith(new byte[] { 0xFF, 0xFE }))
        {
            kind = TextEncodingKind.Utf16LittleEndian;
            text = System.Text.Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        }
        else if (bytes.AsSpan().StartsWith(new byte[] { 0xFE, 0xFF }))
        {
            kind = TextEncodingKind.Utf16BigEndian;
            text = System.Text.Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
        }
        else
        {
            try
            {
                text = new UTF8Encoding(false, true).GetString(bytes);
                kind = TextEncodingKind.Utf8;
            }
            catch (DecoderFallbackException)
            {
                text = System.Text.Encoding.Latin1.GetString(bytes);
                kind = TextEncodingKind.Latin1;
            }
        }

        return (text, new(kind, DetectLineEnding(text)));
    }

    internal static LineEnding DetectLineEnding(string text)
    {
        int crlf = 0, lf = 0, cr = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\r')
            {
                if (i + 1 < text.Length && text[i + 1] == '\n')
                {
                    crlf++;
                    i++;
                }
                else
                {
                    cr++;
                }
            }
            else if (text[i] == '\n')
            {
                lf++;
            }
        }

        var kinds = (crlf > 0 ? 1 : 0) + (lf > 0 ? 1 : 0) + (cr > 0 ? 1 : 0);
        return kinds > 1 ? LineEnding.Mixed : lf > 0 ? LineEnding.Lf : cr > 0 ? LineEnding.Cr : LineEnding.CrLf;
    }

    /// <summary>Normalizes line breaks (unless mixed) and encodes the text with the original preamble.</summary>
    internal byte[] Encode(string text)
    {
        if (this.LineEnding != LineEnding.Mixed)
        {
            text = text.ReplaceLineEndings(this.LineEnding switch { LineEnding.Lf => "\n", LineEnding.Cr => "\r", _ => "\r\n" });
        }

        var (encoding, preamble) = this.Encoding switch
        {
            TextEncodingKind.Utf8Bom => (System.Text.Encoding.UTF8, true),
            TextEncodingKind.Utf16LittleEndian => (System.Text.Encoding.Unicode, true),
            TextEncodingKind.Utf16BigEndian => (System.Text.Encoding.BigEndianUnicode, true),
            TextEncodingKind.Latin1 => (System.Text.Encoding.Latin1, false),
            _ => (System.Text.Encoding.UTF8, false),
        };
        var body = encoding.GetBytes(text);
        return preamble ? [.. encoding.GetPreamble(), .. body] : body;
    }
}
