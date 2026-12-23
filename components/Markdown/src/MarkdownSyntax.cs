// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.Concurrent;
using Markdig;
using Markdig.Extensions.AutoIdentifiers;
using Markdig.Extensions.Emoji;
using Markdig.Extensions.Footnotes;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Parsers.Inlines;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed class MarkdownReadContext(
    IMarkdownEmojiProvider? provider, IReadOnlyDictionary<string, MarkdownInlineToken>? tokens, int mathEnd = -1)
    : MarkdownParserContext
{
    internal IMarkdownEmojiProvider? Provider { get; } = provider;

    internal IReadOnlyDictionary<string, MarkdownInlineToken>? Tokens { get; } = tokens;

    internal int MathEnd { get; } = mathEnd;

    internal HashSet<int>? Incomplete { get; set; }

    internal static MarkdownReadContext? For(
        IMarkdownEmojiProvider? provider, IReadOnlyDictionary<string, MarkdownInlineToken>? tokens, int mathEnd = -1)
    {
        return provider is null && tokens is not { Count: > 0 } && mathEnd < 0 ? null : new(provider, tokens, mathEnd);
    }
}

internal static class MarkdownSyntax
{
    private static readonly ConcurrentDictionary<(MarkdownFeatures Features, bool Clipboard, bool Tokens, bool Math), MarkdownPipeline> Pipelines
        = new();

    internal static MarkdownStyle EmphasisStyle(EmphasisInline emphasis)
    {
        return emphasis.DelimiterChar == '^' ? MarkdownStyle.Superscript :
            emphasis.DelimiterChar == '~' ? MarkdownStyle.Strike : emphasis.DelimiterCount switch
            {
                1 => MarkdownStyle.Italic,
                2 => MarkdownStyle.Bold,
                _ => MarkdownStyle.Bold | MarkdownStyle.Italic
            };
    }

    private static MarkdownPipeline PipelineFor(MarkdownFeatures features, bool clipboard = false, bool tokens = false, bool math = false)
    {
        return Pipelines.GetOrAdd((features, clipboard, tokens, math),
            static key => Build(key.Features, key.Clipboard, tokens: key.Tokens, math: key.Math));
    }

    internal static MarkdownPipeline Build(
        MarkdownFeatures features,
        bool clipboard,
        MarkdownBlockExtension[]? grammar = null,
        bool tokens = false,
        bool math = false)
    {
        var builder = new MarkdownPipelineBuilder().UsePreciseSourceLocation().UseAutoIdentifiers(AutoIdentifierOptions.GitHub);
        if (!clipboard && features.HasFlag(MarkdownFeatures.FrontMatter))
        {
            builder.UseYamlFrontMatter();
        }

        if (features.HasFlag(MarkdownFeatures.PipeTables))
        {
            builder.UsePipeTables(new() { UseGfmRules = true });
        }

        if (features.HasFlag(MarkdownFeatures.Alerts))
        {
            builder.UseAlertBlocks();
        }

        if (features.HasFlag(MarkdownFeatures.AutomaticLinks))
        {
            builder.UseAutoLinks();
        }

        if (features.HasFlag(MarkdownFeatures.Strikethrough))
        {
            builder.Extensions.Add(new MarkdownStrikethroughExtension());
        }

        if (math)
        {
            builder.InlineParsers.Insert(0, new MarkdownMathParser());
        }

        if (tokens)
        {
            builder.InlineParsers.InsertBefore<EmphasisInlineParser>(new MarkdownTokenParser());
        }

        if (features.HasFlag(MarkdownFeatures.EmojiShortcodes))
        {
            builder.InlineParsers.InsertBefore<EmphasisInlineParser>(new MarkdownEmojiParser());
        }

        if (features.HasFlag(MarkdownFeatures.Footnotes))
        {
            builder.UseFootnotes();
            builder.InlineParsers.InsertBefore<LinkInlineParser>(new AdjacentFootnoteParser());
        }

        if (features.HasFlag(MarkdownFeatures.TaskLists))
        {
            builder.InlineParsers.InsertBefore<LinkInlineParser>(new MarkdownTaskListParser());
            builder.UseTaskLists();
        }

        if (features.HasFlag(MarkdownFeatures.DefinitionLists))
        {
            MarkdownDefinitionListParser.Enable(builder);
        }

        if (features.HasFlag(MarkdownFeatures.ToolkitExtensions))
        {
            MarkdownToolkitSyntax.Enable(builder);
        }

        if (clipboard || !features.HasFlag(MarkdownFeatures.Html))
        {
            builder.DisableHtml();
        }

        if (clipboard && features.HasFlag(MarkdownFeatures.Html))
        {
            builder.InlineParsers.Insert(0, new ClipboardFormattingParser());
        }

        if (grammar is { Length: > 0 })
        {
            var rules = features.HasFlag(MarkdownFeatures.Html)
                ? grammar
                : grammar.Where(e => e.Syntax.Type != MarkdownBlockSyntax.Form.Element).ToArray();
            if (rules.Length != 0)
            {
                builder.BlockParsers.Insert(0, new MarkdownExtensionParser(rules));
            }
        }

        return builder.Build();
    }

    internal static string HtmlFragment(
        string source,
        MarkdownFeatures features = MarkdownFeatures.GitHub,
        IMarkdownEmojiProvider? emojiProvider = null,
        bool markdownCell = false,
        bool math = false)
    {
        var tree = Parse(source, features, emojiProvider, math: math);
        if (tree is null)
        {
            return System.Net.WebUtility.HtmlEncode(source);
        }

        if (source.Contains(':') && features.HasFlag(MarkdownFeatures.EmojiShortcodes))
        {
            // This HTML becomes document source. Retain both active and escaped shortcodes.
            foreach (var leaf in tree.Descendants<LeafInline>().ToArray())
            {
                if (leaf is EmojiInline { Match: { } alias } emoji)
                {
                    emoji.Content = new StringSlice(alias);
                }
                else if (leaf is LiteralInline literal
                         && literal.Content.CurrentChar == ':'
                         && source.AsSpan(literal.Span.Start).StartsWith(@"\:", StringComparison.Ordinal))
                {
                    literal.InsertBefore(new HtmlInline("&#58;"));
                    literal.Content.SkipChar();
                }
                else if (leaf is HtmlEntityInline entity && entity.Transcoded.AsSpan().SequenceEqual(":"))
                {
                    entity.ReplaceBy(new HtmlInline("&#58;"));
                }
            }
        }

        if (markdownCell)
        {
            // The generated paragraph text is parsed as Markdown again inside the cell.
            foreach (var literal in tree.Descendants<LiteralInline>().Where(l => l is not (EmojiInline or MarkdownMathInline)).ToArray())
            {
                var encoded = new System.Text.StringBuilder();
                foreach (var c in literal.Content.AsSpan())
                {
                    if (char.IsAscii(c) && (char.IsPunctuation(c) || char.IsSymbol(c)))
                    {
                        encoded.Append("&#").Append((int)c).Append(';');
                    }
                    else
                    {
                        encoded.Append(c);
                    }
                }

                literal.ReplaceBy(new HtmlInline(encoded.ToString()));
            }
        }

        return Markdown.ToHtml(tree, PipelineFor(features)).TrimEnd();
    }

    internal static string ClipboardHtml(
        string source,
        Uri? location,
        MarkdownFeatures features = MarkdownFeatures.GitHub,
        IMarkdownEmojiProvider? emojiProvider = null,
        MarkdownConfiguration? configuration = null,
        Guid? ownerId = null)
    {
        try
        {
            var tokens = configuration?.InlineTokens;
            var hasTokens = tokens is { Count: > 0 };
            var math = configuration?.MathRenderer is not null;
            var pipeline = PipelineFor(features, clipboard: true, tokens: hasTokens, math: math);
            MarkdownDocument? tree = null;
            if (math && source.Contains("$$", StringComparison.Ordinal)
                && configuration?.Registry?.Grammar.FirstOrDefault(
                    e => e.Id == "math-display" && e.Syntax.Marker == "$$" && e.Syntax.Close == "$$") is { } display)
            {
                var blocks = Build(features, clipboard: true, [display], hasTokens, math: true);
                tree = ParseWithGrammar(source, blocks, new(emojiProvider, tokens));
                if (tree is not null)
                {
                    // Parsed lines exclude the surrounding quote or list markers.
                    foreach (var leaf in tree.Descendants<ExtensionLeaf>().ToArray())
                    {
                        var code = new CodeBlock(leaf.Parser!) { Span = leaf.Span, Lines = new StringLineGroup(leaf.Lines.Count + 2) };
                        code.Lines.Add(new StringSlice("$$"));
                        for (var i = 0; i < leaf.Lines.Count; i++)
                        {
                            code.Lines.Add(leaf.Lines.Lines[i].Slice);
                        }

                        code.Lines.Add(new StringSlice("$$"));
                        var parent = leaf.Parent!;
                        parent[parent.IndexOf(leaf)] = code;
                    }
                }
            }

            tree ??= Markdown.Parse(source, pipeline, MarkdownReadContext.For(emojiProvider, tokens));
            MarkdownGithubAutolinks.Apply(tree, source, features);
            foreach (var auto in tree.Descendants<AutolinkInline>().ToArray())
            {
                var link = new LinkInline { Url = auto.IsEmail ? "mailto:" + auto.Url : auto.Url };
                link.AppendChild(new LiteralInline(auto.Url));
                auto.ReplaceBy(link);
            }

            foreach (var link in tree.Descendants<LinkInline>().ToArray())
            {
                var target = link.GetDynamicUrl?.Invoke() ?? link.Url;
                link.GetDynamicUrl = null;
                if (ClipboardAddress(target, location, link.IsImage, configuration, ownerId) is { } address)
                {
                    link.Url = address;
                }
                else
                {
                    while (link.FirstChild is { } child)
                    {
                        child.Remove();
                        link.InsertBefore(child);
                    }

                    link.Remove();
                }
            }

            return Markdown.ToHtml(tree, pipeline);
        }
        catch (ArgumentException)
        {
            return "<pre>" + System.Net.WebUtility.HtmlEncode(source) + "</pre>";
        }
    }

    internal static string? ClipboardAddress(
        string? target,
        Uri? location,
        bool image,
        MarkdownConfiguration? configuration,
        Guid? ownerId = null)
    {
        if (configuration?.ResourceTransfer?.Contains(target) == true)
        {
            return null;
        }

        if (MarkdownMedia.Resolve(target, location, image, configuration, ownerId) is { } address)
        {
            return address.AbsoluteUri;
        }

        return location is null
               && configuration?.ResolveResource is null
               && target is not null
               && !target.Any(char.IsControl)
               && !Uri.TryCreate(target, UriKind.Absolute, out _)
               && Uri.TryCreate(target, UriKind.Relative, out _)
            ? target
            : null;
    }

    private static MarkdownDocument? ParseWithGrammar(string source, MarkdownPipeline pipeline, MarkdownReadContext context)
    {
        // Reparse unfinished pairs as ordinary Markdown. Bound retries for hostile input.
        for (var pass = 0; pass < 3; pass++)
        {
            var skipped = context.Incomplete?.Count ?? 0;
            var parsed = Markdown.Parse(source, pipeline, context);
            if ((context.Incomplete?.Count ?? 0) == skipped)
            {
                return parsed;
            }
        }

        return null;
    }

    public static MarkdownDocument? Parse(
        string source,
        MarkdownFeatures features = MarkdownFeatures.GitHub,
        IMarkdownEmojiProvider? emojiProvider = null,
        MarkdownExtensionRegistry? registry = null,
        Action<Exception>? failed = null,
        bool math = false,
        int mathEnd = -1)
    {
        MarkdownDocument Read(MarkdownFeatures dialect)
        {
            if (registry is { Grammar.Length: > 0 }
                && ParseWithGrammar(source, registry.Pipeline(dialect), new(emojiProvider, registry.Tokens, mathEnd)) is { } parsed)
            {
                return parsed;
            }

            var tokens = registry?.Tokens;
            var fallback = PipelineFor(dialect, tokens: tokens is { Count: > 0 }, math: math || registry?.MathRenderer is not null);
            return Markdown.Parse(source, fallback, MarkdownReadContext.For(emojiProvider, tokens, mathEnd));
        }

        try
        {
            var tree = Read(features);
            if (tree.FirstOrDefault() is Markdig.Extensions.Yaml.YamlFrontMatterBlock metadata
                && !MarkdownFrontMatter.Attach(metadata, source))
            {
                tree = Read(features & ~MarkdownFeatures.FrontMatter);
            }

            if (features.HasFlag(MarkdownFeatures.Html)
                && (features.HasFlag(MarkdownFeatures.EmojiShortcodes) && source.Contains(':')
                    || registry?.Tokens.Count > 0 && source.Contains("{{", StringComparison.Ordinal)
                    || registry?.MathRenderer is not null && source.Contains('$'))
                && (source.Contains("<code", StringComparison.OrdinalIgnoreCase)
                    || source.Contains("<kbd", StringComparison.OrdinalIgnoreCase)))
            {
                PreserveHtmlCodeAliases(tree, source);
            }

            if (tree.OfType<LinkReferenceDefinitionGroup>().FirstOrDefault() is { } group)
            {
                foreach (var definition in group.OfType<FootnoteLinkReferenceDefinition>())
                {
                    // Markdig gives the label and body separate spans for the same definition.
                    var note = definition.Footnote;
                    note.Span.Start = definition.Span.Start;
                    definition.Span = note.Span;
                }

                var definitions = group.OfType<LinkReferenceDefinition>().Where(d => d is not FootnoteLinkReferenceDefinition)
                    .OrderBy(d => d.Span.Start).ToArray();
                var indices = definitions.Select((d, i) => (d.Span.Start, Index: i)).ToDictionary(p => p.Start, p => p.Index);
                foreach (var leaf in tree.Descendants<LeafBlock>())
                {
                    if (leaf.Inline?.FirstChild is not { } first
                        || !indices.TryGetValue(leaf.Span.Start, out var index)
                        || first.Span.Start <= leaf.Span.Start)
                    {
                        continue;
                    }

                    var start = first.Span.Start;
                    while (start > leaf.Span.Start && source[start - 1] is not ('\r' or '\n'))
                    {
                        start--;
                    }

                    if (start == leaf.Span.Start)
                    {
                        continue;
                    }

                    // Markdig can include preceding definitions in a paragraph or setext heading's span.
                    for (; index < definitions.Length && definitions[index].Span.Start < start; index++)
                    {
                        var definition = definitions[index];
                        if (definition.Span.End < start)
                        {
                            continue;
                        }

                        var end = start - 1;
                        while (end > definition.Span.Start && source[end] is '\r' or '\n')
                        {
                            end--;
                        }

                        definition.Span.End = end;
                    }

                    leaf.Span.Start = start;
                }
            }

            foreach (var fence in tree.Descendants<FencedCodeBlock>())
            {
                // Markdig leaves an unclosed fence's span at the opening delimiter.
                if (fence.ClosingFencedCharCount != 0)
                {
                    continue;
                }

                var lineEnd = source.AsSpan(fence.Span.Start).IndexOfAny('\r', '\n');
                var end = lineEnd < 0 ? source.Length - 1 : fence.Span.Start + lineEnd - 1;
                if (fence.Lines.Count > 0)
                {
                    end = Math.Max(end, fence.Lines.Lines[fence.Lines.Count - 1].Slice.End);
                }

                fence.Span.End = end;
            }

            MarkdownGithubAutolinks.Apply(tree, source, features);
            return tree;
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            failed?.Invoke(error);
            return null;
        }
    }

    private static void PreserveHtmlCodeAliases(MarkdownDocument tree, string source)
    {
        foreach (var leaf in tree.Descendants<LeafBlock>())
        {
            if (leaf.Inline is not { } inlines)
            {
                continue;
            }

            var depth = 0;
            var literal = new List<LiteralInline>();
            foreach (var inline in inlines.Descendants<LeafInline>())
            {
                if (inline is HtmlInline html && MarkdownInlineHtml.Name(html.Tag) is "code" or "kbd")
                {
                    if (html.Tag.StartsWith("</", StringComparison.Ordinal))
                    {
                        depth = Math.Max(0, depth - 1);
                    }
                    else if (!html.Tag.EndsWith("/>", StringComparison.Ordinal))
                    {
                        depth++;
                    }
                }
                else if (depth > 0 && inline is EmojiInline or MarkdownTokenInline or MarkdownMathInline)
                {
                    literal.Add((LiteralInline)inline);
                }
            }

            foreach (var alias in literal)
            {
                alias.ReplaceBy(
                    new LiteralInline(new StringSlice(source, alias.Span.Start, alias.Span.End))
                    {
                        Span = alias.Span, Line = alias.Line, Column = alias.Column
                    });
            }
        }
    }

    internal static float HeadingScale(int level, object? resource)
    {
        if (resource is double scale && scale is > 0 and <= float.MaxValue)
        {
            return (float)scale;
        }

        return level switch { 1 => 2, 2 => 1.5f, 3 => 1.25f, 5 => .875f, 6 => .85f, _ => 1 };
    }

    internal static string Newline(string source)
    {
        var first = source.AsSpan().IndexOfAny('\r', '\n');
        if (first < 0 || source[first] == '\n')
        {
            return "\n";
        }

        return first + 1 < source.Length && source[first + 1] == '\n' ? "\r\n" : "\r";
    }

    // A pair of citations must not be consumed as the two labels of one reference link.
    private sealed class AdjacentFootnoteParser : InlineParser
    {
        internal AdjacentFootnoteParser()
        {
            this.OpeningCharacters = ['['];
        }

        public override bool Match(InlineProcessor processor, ref StringSlice slice)
        {
            if (slice.PeekChar() != '^')
            {
                return false;
            }

            var next = slice;
            if (!LinkHelper.TryParseLabel(ref next, false, out var label, out _) || next.CurrentChar != '[' || next.PeekChar() != '^')
            {
                return false;
            }

            var start = processor.GetSourcePosition(slice.Start, out var line, out var column);
            var inline
                = processor.Document.TryGetLinkReferenceDefinition(label, out var definition)
                  && definition is FootnoteLinkReferenceDefinition { CreateLinkInline: { } create }
                    ? create(processor, definition, null)
                    : new LiteralInline(new StringSlice(slice.Text, slice.Start, next.Start - 1));
            inline.Span = new(start, processor.GetSourcePosition(next.Start - 1));
            inline.Line = line;
            inline.Column = column;
            inline.IsClosed = true;
            processor.Inline = inline;
            slice = next;
            return true;
        }
    }

    private sealed class ClipboardFormattingParser : InlineParser
    {
        internal ClipboardFormattingParser()
        {
            this.OpeningCharacters = ['<'];
        }

        public override bool Match(InlineProcessor processor, ref StringSlice slice)
        {
            var probe = slice;
            if (!HtmlHelper.TryParseHtmlTag(ref probe, out var raw))
            {
                return false;
            }

            var name = MarkdownInlineHtml.Name(raw);
            if (name is not ("sup" or "sub" or "ins" or "u" or "kbd" or "code" or "em" or "strong" or "i" or "b" or "del" or "s" or "br"))
            {
                return false;
            }

            var start = processor.GetSourcePosition(slice.Start, out var line, out var column);
            var tag = raw.StartsWith("</", StringComparison.Ordinal) ? "</" + name + ">" : "<" + name + ">";
            processor.Inline = new HtmlInline(tag)
            {
                Span = new(start, processor.GetSourcePosition(probe.Start - 1)), Line = line, Column = column
            };
            slice = probe;
            return true;
        }
    }
}
