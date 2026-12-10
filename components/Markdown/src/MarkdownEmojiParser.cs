// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Extensions.Emoji;
using Markdig.Helpers;
using Markdig.Parsers;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed class MarkdownEmojiParser : InlineParser
{
    private static readonly IDictionary<string, string> BuiltIn = EmojiMapping.GetDefaultEmojiShortcodeToUnicode();

    internal MarkdownEmojiParser()
    {
        this.OpeningCharacters = [':'];
    }

    public override bool Match(InlineProcessor processor, ref StringSlice slice)
    {
        var emoji = Read(
            slice.Text, slice.Start, slice.End + 1, slice.PeekCharExtra(-1), (processor.Context as MarkdownReadContext)?.Provider);
        if (emoji is null)
        {
            return false;
        }

        var end = slice.Start + emoji.Match!.Length;
        emoji.Span = new(processor.GetSourcePosition(slice.Start, out var line, out var column), processor.GetSourcePosition(end - 1));
        emoji.Line = line;
        emoji.Column = column;
        processor.Inline = emoji;
        slice.Start = end;
        return true;
    }

    internal static EmojiInline? Read(string source, int start, int limit, char previous, IMarkdownEmojiProvider? provider)
    {
        if (char.IsLetterOrDigit(previous))
        {
            return null;
        }

        var end = start + 1;
        while (end < limit && (char.IsAsciiLetterOrDigit(source[end]) || source[end] is '_' or '+' or '-'))
        {
            end++;
        }

        if (end == start + 1 || end == limit || source[end] != ':')
        {
            return null;
        }

        var shortcode = source[start..(end + 1)];
        MarkdownEmoji? resolved;
        try
        {
            resolved = provider?.Resolve(shortcode);
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            resolved = null;
        }

        if (resolved?.ImageUri is { } artwork)
        {
            var label = string.IsNullOrWhiteSpace(resolved.Description) ? shortcode : resolved.Description;
            return new MarkdownArtworkInline(shortcode, new(artwork.OriginalString, label) { EmojiShortcode = shortcode })
            {
                Match = shortcode
            };
        }

        var text = resolved?.Unicode;
        if (text is null && !BuiltIn.TryGetValue(shortcode, out text))
        {
            return null;
        }

        return new EmojiInline(text) { Match = shortcode };
    }
}

internal sealed class MarkdownArtworkInline(string shortcode, MarkdownImageSource artwork) : EmojiInline(shortcode)
{
    internal MarkdownImageSource Artwork { get; } = artwork;
}
