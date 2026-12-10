// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Extensions.Yaml;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;

namespace JPSoftworks.DesktopToolkit.Controls;

internal abstract record MarkdownYamlValue(int From, int To);

internal sealed record MarkdownYamlScalar(int Start, int End, string Text, ScalarStyle Style) : MarkdownYamlValue(Start, End);

internal sealed record MarkdownYamlMap(int Start, int End, bool Flow, List<(MarkdownYamlScalar Key, MarkdownYamlValue Value)> Fields)
    : MarkdownYamlValue(Start, End);

internal sealed record MarkdownYamlSequence(int Start, int End, bool Flow, List<MarkdownYamlValue> Items) : MarkdownYamlValue(Start, End);

internal static class MarkdownFrontMatter
{
    internal static MarkdownYamlMap? Mapping(YamlFrontMatterBlock block)
    {
        return block.GetData(typeof(MarkdownFrontMatter)) as MarkdownYamlMap;
    }

    internal static (int Start, int End) Body(YamlFrontMatterBlock block, string source)
    {
        var start = block.Span.Start;
        var end = block.Span.End + 1;
        while (end > start && source[end - 1] is '\r' or '\n')
        {
            end--;
        }

        var closing = end;
        while (closing > start && source[closing - 1] is not ('\r' or '\n'))
        {
            closing--;
        }

        if (closing == start || source.AsSpan(closing, end - closing).TrimEnd() is not ("---" or "..."))
        {
            return (start, start);
        }

        while (start < closing && source[start] is not ('\r' or '\n'))
        {
            start++;
        }

        if (start < closing && source[start++] == '\r' && start < closing && source[start] == '\n')
        {
            start++;
        }

        return (start, closing);
    }

    internal static bool Attach(YamlFrontMatterBlock block, string document)
    {
        var (start, end) = Body(block, document);
        if (end <= start)
        {
            return false;
        }

        var source = document[start..end];
        var count = 0;
        var mapping = false;
        try
        {
            var parser = new Parser(new StringReader(source));
            parser.Consume<StreamStart>();
            if (!parser.TryConsume<DocumentStart>(out _) || !parser.Accept<MappingStart>(out _))
            {
                return false;
            }

            mapping = true;
            if (source.Length > 256 * 1024)
            {
                return true;
            }

            if (Read(parser, 0) is not MarkdownYamlMap fields || !parser.TryConsume<DocumentEnd>(out _) || !parser.Accept<StreamEnd>(out _))
            {
                return true;
            }

            block.SetData(typeof(MarkdownFrontMatter), fields);
            return true;
        }
        catch (YamlException)
        {
            return mapping || LooksLikeMapping(source);
        }

        MarkdownYamlValue? Read(IParser parser, int depth)
        {
            if (depth > 16 || ++count > 2048)
            {
                return null;
            }

            if (parser.TryConsume<Scalar>(out var scalar))
            {
                var from = start + (int)scalar.Start.Index;
                var to = start + (int)scalar.End.Index;
                // A scalar event can start before its tag or anchor. Edit only the scalar token.
                if ((!scalar.Anchor.IsEmpty || !scalar.Tag.IsEmpty) && to > from)
                {
                    var scanner = new Scanner(new StringReader(document[from..to]));
                    while (scanner.MoveNext())
                    {
                        if (scanner.Current is not YamlDotNet.Core.Tokens.Scalar token)
                        {
                            continue;
                        }

                        from += (int)token.Start.Index;
                        break;
                    }

                    if (document[from] is '&' or '!')
                    {
                        from = to;
                    }
                }

                if (from == to && scalar.Value.Length == 0)
                {
                    var after = to;
                    while (after < end && document[after] is ' ' or '\t')
                    {
                        after++;
                    }

                    // Leave a separator before an inline comment when the empty value is filled.
                    from = to = after > to && after < end && document[after] == '#' ? after - 1 : after;
                }

                return new MarkdownYamlScalar(from, to, scalar.Value, scalar.Style);
            }

            if (parser.TryConsume<AnchorAlias>(out var alias))
            {
                var from = start + (int)alias.Start.Index;
                var to = start + (int)alias.End.Index;
                return new MarkdownYamlScalar(from, to, document[from..to], ScalarStyle.Any);
            }

            if (parser.TryConsume<SequenceStart>(out var sequence))
            {
                var items = new List<MarkdownYamlValue>();
                while (!parser.Accept<SequenceEnd>(out _))
                {
                    if (items.Count >= MarkdownContentLimits.TableColumns || Read(parser, depth + 1) is not { } item)
                    {
                        return null;
                    }

                    items.Add(item);
                }

                var close = parser.Consume<SequenceEnd>();
                return new MarkdownYamlSequence(
                    start + (int)sequence.Start.Index, start + (int)close.End.Index + (sequence.Style == SequenceStyle.Flow ? 1 : 0),
                    sequence.Style == SequenceStyle.Flow, items);
            }

            if (!parser.TryConsume<MappingStart>(out var map))
            {
                return null;
            }

            var pairs = new List<(MarkdownYamlScalar, MarkdownYamlValue)>();
            while (!parser.Accept<MappingEnd>(out _))
            {
                if (depth > 0 && pairs.Count >= MarkdownContentLimits.TableColumns
                    || Read(parser, depth + 1) is not MarkdownYamlScalar key
                    || Read(parser, depth + 1) is not { } value)
                {
                    return null;
                }

                pairs.Add((key, value));
            }

            var last = parser.Consume<MappingEnd>();
            return new MarkdownYamlMap(
                start + (int)map.Start.Index, start + (int)last.End.Index + (map.Style == MappingStyle.Flow ? 1 : 0),
                map.Style == MappingStyle.Flow, pairs);
        }
    }

    internal static bool IsValidMapping(string source)
    {
        try
        {
            var parser = new Parser(new StringReader(source));
            parser.Consume<StreamStart>();
            if (!parser.TryConsume<DocumentStart>(out _) || !parser.Accept<MappingStart>(out _))
            {
                return false;
            }

            while (parser.MoveNext() && parser.Current is not DocumentEnd)
            {
            }

            return parser.TryConsume<DocumentEnd>(out _) && parser.Accept<StreamEnd>(out _);
        }
        catch (YamlException)
        {
            return false;
        }
    }

    private static bool LooksLikeMapping(ReadOnlySpan<char> source)
    {
        foreach (var line in source.EnumerateLines())
        {
            var colon = line.IndexOf(':');
            if (colon > 0
                && line[0] != '#'
                && !char.IsWhiteSpace(line[0])
                && (colon + 1 == line.Length || char.IsWhiteSpace(line[colon + 1])))
            {
                return true;
            }
        }

        return false;
    }
}
