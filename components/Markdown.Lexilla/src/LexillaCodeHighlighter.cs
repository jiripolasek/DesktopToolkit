// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Highlights Markdown code blocks with standalone Lexilla and WinUIEdit-compatible styles.</summary>
public sealed partial class LexillaCodeHighlighter : IMarkdownCodeHighlighter
{
    private static readonly (MarkdownCodeLanguage Language, Func<byte, MarkdownCodeStyle> Style)[] Profiles =
    [
        (new("csharp", "C#", (string[])["cs", "c#"]), id => LexillaStyles.CFamily(id)),
        (new("cpp", "C++", (string[])["c++", "cxx"]), id => LexillaStyles.CFamily(id, false)),
        (new("html", "HTML", (string[])["htm"]), id => LexillaStyles.Markup(id, true)),
        (new("javascript", "JavaScript", (string[])["js"]), id => LexillaStyles.CFamily(id)),
        (new("json", "JSON", (string[])["jsonc"]), LexillaStyles.Json),
        (new("xml", "XML", (string[])["xaml"]), id => LexillaStyles.Markup(id, false)),
        (new("yaml", "YAML", (string[])["yml"]), LexillaStyles.Yaml),
    ];

    private static readonly IReadOnlyList<MarkdownCodeLanguage> SupportedLanguages
        = Array.AsReadOnly(Profiles.Select(profile => profile.Language).ToArray());

    /// <inheritdoc />
    public IReadOnlyList<MarkdownCodeLanguage> Languages => SupportedLanguages;

    /// <inheritdoc />
    public IReadOnlyList<MarkdownCodeSpan> Highlight(string language, string text)
    {
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length == 0)
        {
            return [];
        }

        foreach (var profile in Profiles)
        {
            if (profile.Language.Matches(language))
            {
                return Highlight(profile.Language.Id, text, profile.Style);
            }
        }

        return [];
    }

    [LibraryImport("JPSoftworks.Markdown.Lexilla.dll", StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private static partial int LexillaHighlight(string language, ReadOnlySpan<byte> text, int length, Span<byte> styles);

    private static IReadOnlyList<MarkdownCodeSpan> Highlight(string id, string text, Func<byte, MarkdownCodeStyle> getStyle)
    {
        var length = Encoding.UTF8.GetByteCount(text);
        var utf8 = new byte[length + 1];
        Encoding.UTF8.GetBytes(text, utf8);
        var styles = new byte[length];
        if (LexillaHighlight(id, utf8, length, styles) == 0)
        {
            return [];
        }

        var spans = new List<MarkdownCodeSpan>();
        var from = 0;
        var charStart = 0;
        var style = getStyle(styles[0]);
        for (var at = 1; at <= length; at++)
        {
            if (at < length && (utf8[at] & 0xC0) == 0x80)
            {
                continue;
            }

            var next = at < length ? getStyle(styles[at]) : null;
            if (ReferenceEquals(style, next))
            {
                continue;
            }

            var count = Encoding.UTF8.GetCharCount(utf8, from, at - from);
            spans.Add(new(charStart, count, style));
            from = at;
            charStart += count;
            if (next is not null)
            {
                style = next;
            }
        }

        return spans;
    }
}
