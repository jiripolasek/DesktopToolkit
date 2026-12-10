// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig;
using Markdig.Extensions.DefinitionLists;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Syntax;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed class MarkdownDefinitionListParser : DefinitionListParser, IMarkdownExtension
{
    void IMarkdownExtension.Setup(MarkdownPipelineBuilder pipeline)
    {
        pipeline.BlockParsers.Replace<DefinitionListParser>(this);
    }

    void IMarkdownExtension.Setup(MarkdownPipeline pipeline, IMarkdownRenderer renderer) { }

    internal static MarkdownPipelineBuilder Enable(MarkdownPipelineBuilder builder)
    {
        builder.UseDefinitionLists().Extensions.Add(new MarkdownDefinitionListParser());
        return builder;
    }

    public override BlockState TryOpen(BlockProcessor processor)
    {
        return this.ParseMarker(processor, null);
    }

    public override BlockState TryContinue(BlockProcessor processor, Block block)
    {
        return this.ParseMarker(processor, block);
    }

    private BlockState ParseMarker(BlockProcessor processor, Block? block)
    {
        var start = processor.Start;
        var column = processor.Column;
        var extra = 0;
        if (processor.CurrentChar is ':' or '~' && !processor.IsCodeIndent)
        {
            var next = start + 1;
            var line = processor.Line;
            while (next <= line.End && line.Text[next] == ' ')
            {
                next++;
            }

            // Markdig 1.6 expects a four-column marker. Keep the original UTF-16 offsets for shorter markers.
            if (next > start + 1 && (next > line.End || line.Text[next] != '\t'))
            {
                extra = Math.Max(0, 4 - processor.Indent - (next - start));
            }
        }

        processor.Column += extra;
        var result = block is null ? base.TryOpen(processor) : base.TryContinue(processor, block);
        if (extra > 0)
        {
            processor.Column = processor.Start > start ? processor.Column - extra : column;
        }

        return result;
    }
}
