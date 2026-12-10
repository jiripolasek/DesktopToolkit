// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Parsers.Inlines;
using Markdig.Renderers;
using Markdig.Renderers.Html.Inlines;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed class MarkdownStrikethroughExtension : IMarkdownExtension
{
    public void Setup(MarkdownPipelineBuilder pipeline)
    {
        pipeline.InlineParsers.Replace<EmphasisInlineParser>(new Parser());
        pipeline.DocumentProcessed += ResolveDelimiters;
    }

    public void Setup(MarkdownPipeline pipeline, IMarkdownRenderer renderer)
    {
        if (renderer is not HtmlRenderer html || html.ObjectRenderers.FindExact<EmphasisInlineRenderer>() is not { } emphasis)
        {
            return;
        }

        var previous = emphasis.GetTag;
        emphasis.GetTag = inline => inline.DelimiterChar == '~' ? "del" : previous(inline);
    }

    private static void ResolveDelimiters(MarkdownDocument document)
    {
        if (document.GetData(typeof(Parser)) is not Dictionary<int, LiteralInline> delimiters)
        {
            return;
        }

        document.RemoveData(typeof(Parser));
        foreach (var strike in document.Descendants<EmphasisInline>().Where(e => e.DelimiterChar == '~').ToArray())
        {
            var open = delimiters[strike.Span.Start];
            var close = delimiters[strike.Span.End];
            if (open.Content.Length == close.Content.Length)
            {
                strike.DelimiterCount = open.Content.Length;
                continue;
            }

            strike.InsertBefore(open);
            strike.InsertAfter(close);
            strike.MoveChildrenAfter(strike);
            strike.Remove();
        }
    }

    private sealed class Parser : EmphasisInlineParser
    {
        internal Parser()
        {
            this.EmphasisDescriptors.Add(new('~', 1, 2, true));
        }

        public override bool Match(InlineProcessor processor, ref StringSlice slice)
        {
            if (slice.CurrentChar != '~')
            {
                return base.Match(processor, ref slice);
            }

            var start = slice.Start;
            if (slice.PeekChar() == '~' && slice.PeekChar(2) == '~')
            {
                while (slice.CurrentChar == '~')
                {
                    slice.SkipChar();
                }

                processor.Inline = new LiteralInline(new StringSlice(slice.Text, start, slice.Start - 1))
                {
                    Span = new(
                        processor.GetSourcePosition(start, out var line, out var column), processor.GetSourcePosition(slice.Start - 1)),
                    Line = line,
                    Column = column,
                };
                return true;
            }

            if (!base.Match(processor, ref slice))
            {
                return false;
            }

            if (processor.Inline is EmphasisDelimiterInline delimiter)
            {
                if (processor.Document.GetData(typeof(Parser)) is not Dictionary<int, LiteralInline> delimiters)
                {
                    delimiters = [];
                    processor.Document.SetData(typeof(Parser), delimiters);
                }

                // GFM consumes the nearest pair atomically, even when its two widths disagree.
                delimiters[delimiter.Span.Start] = delimiters[delimiter.Span.End] = delimiter.AsLiteralInline();
                delimiter.DelimiterCount = 1;
            }

            return true;
        }
    }
}
