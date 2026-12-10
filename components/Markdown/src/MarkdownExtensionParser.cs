// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Syntax;
using static JPSoftworks.DesktopToolkit.Controls.MarkdownBlockSyntax;

namespace JPSoftworks.DesktopToolkit.Controls;

internal interface IExtensionSyntax
{
    MarkdownBlockExtension Extension { get; }

    string Payload { get; }

    int ClosingStart { get; set; }
}

internal sealed class ExtensionLeaf(BlockParser parser, MarkdownBlockExtension extension, string payload)
    : LeafBlock(parser), IExtensionSyntax
{
    public MarkdownBlockExtension Extension => extension;

    public string Payload => payload;

    public int ClosingStart { get; set; } = -1;
}

internal sealed partial class ExtensionContainer(BlockParser parser, MarkdownBlockExtension extension, string payload)
    : ContainerBlock(parser), IExtensionSyntax
{
    public MarkdownBlockExtension Extension => extension;

    public string Payload => payload;

    public int ClosingStart { get; set; } = -1;
}

internal sealed class MarkdownExtensionParser : BlockParser
{
    private readonly MarkdownBlockExtension[] _rules;

    internal MarkdownExtensionParser(MarkdownBlockExtension[] rules)
    {
        this._rules = rules;
        this.OpeningCharacters = rules.Select(e => e.Syntax.Marker[0]).Distinct().ToArray();
    }

    public override BlockState TryOpen(BlockProcessor processor)
    {
        if (processor.IsCodeIndent
            || processor.Context is not MarkdownReadContext context
            || context.Incomplete?.Contains(processor.Start) == true)
        {
            return BlockState.None;
        }

        var line = processor.Line;
        var text = line.AsSpan();
        foreach (var entry in this._rules)
        {
            var rule = entry.Syntax;
            if (!text.StartsWith(rule.Marker, rule.Type == Form.Element ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            {
                continue;
            }

            var tail = text[rule.Marker.Length..];
            if (rule.Type == Form.Element)
            {
                if (!tail.IsEmpty && !char.IsWhiteSpace(tail[0]) && tail[0] != '/')
                {
                    continue;
                }

                var html = line;
                if (!text.TrimEnd().EndsWith("/>") || !HtmlHelper.TryParseHtmlTag(ref html, out _) || !html.AsSpan().Trim().IsEmpty)
                {
                    continue;
                }

                tail = text;
            }
            else if (rule.Type == Form.Container)
            {
                if (!tail.IsEmpty && !char.IsWhiteSpace(tail[0]))
                {
                    continue;
                }

                tail = tail.Trim();
            }
            else if (rule.Type == Form.Leaf && !tail.Trim().IsEmpty)
            {
                continue;
            }

            Block block = rule.Type == Form.Container
                ? new ExtensionContainer(this, entry, tail.ToString())
                : new ExtensionLeaf(this, entry, tail.ToString()) { ProcessInlines = false };
            block.Column = processor.Column;
            block.Span = new(processor.Start, line.End);
            processor.NewBlocks.Push(block);
            return rule.Close is null ? BlockState.BreakDiscard : BlockState.ContinueDiscard;
        }

        return BlockState.None;
    }

    public override BlockState TryContinue(BlockProcessor processor, Block block)
    {
        var custom = (IExtensionSyntax)block;
        var closing = custom.Extension.Syntax.Close!;
        if (!processor.IsCodeIndent && processor.Line.AsSpan().TrimEnd().SequenceEqual(closing) && !InsideChild(processor, block, closing))
        {
            custom.ClosingStart = processor.Start;
            block.UpdateSpanEnd(processor.Line.End);
            return BlockState.BreakDiscard;
        }

        processor.GoToColumn(processor.ColumnBeforeIndent);
        return BlockState.Continue;
    }

    private static bool InsideChild(BlockProcessor processor, Block block, string closing)
    {
        // The outer parser runs first. Let a nested pair or opaque fence consume its own line.
        while (block is ContainerBlock { LastChild: { } child } && processor.IsOpen(child))
        {
            if (child is FencedCodeBlock or ExtensionLeaf || child is IExtensionSyntax nested && nested.Extension.Syntax.Close == closing)
            {
                return true;
            }

            block = child;
        }

        return false;
    }

    public override bool Close(BlockProcessor processor, Block block)
    {
        if (block is IExtensionSyntax { Extension.Syntax.Close: not null, ClosingStart: < 0 }
            && processor.Context is MarkdownReadContext context)
        {
            (context.Incomplete ??= []).Add(block.Span.Start);
        }

        return true;
    }
}
