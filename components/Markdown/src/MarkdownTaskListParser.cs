// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Extensions.TaskLists;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Syntax;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed class MarkdownTaskListParser : TaskListInlineParser
{
    internal static int LabelStart(string source, int afterMarker)
    {
        while (afterMarker < source.Length && source[afterMarker] is ' ' or '\t')
        {
            afterMarker++;
        }

        return afterMarker;
    }

    internal static string WriteLabel(string source, int afterMarker, bool typedEscape = false)
    {
        var start = LabelStart(source, afterMarker);
        if (start < source.Length && source[start] == '(')
        {
            return source.Insert(start, "\\");
        }

        // A backslash typed as visible text has already been doubled by the inline writer.
        return typedEscape && source.AsSpan(start).StartsWith(@"\\(") ? source.Remove(start, 1) : source;
    }

    internal static bool TryReadChecklist(string source, MarkdownFeatures features, out int singleMarker)
    {
        singleMarker = -1;
        if (!source.Contains("[ ]", StringComparison.Ordinal) && !source.Contains("[x]", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var tree = MarkdownSyntax.Parse(source, features);
        if (tree is not { Count: > 0 }
            || !tree.All(block => block is ListBlock)
            || !tree.Descendants<ListItemBlock>().All(item => item.FirstOrDefault() is ParagraphBlock { Inline.FirstChild: TaskList }))
        {
            return false;
        }

        if (tree.Count == 1
            && tree[0] is ListBlock { Count: 1 } list
            && list[0] is ListItemBlock { Count: 1 } item
            && item[0] is ParagraphBlock { Inline.FirstChild: TaskList task })
        {
            singleMarker = task.Span.Start;
        }

        return true;
    }

    public override bool Match(InlineProcessor processor, ref StringSlice slice)
    {
        if (processor.Block is not ParagraphBlock { Parent: ListItemBlock item } paragraph
            || item[0] != paragraph
            || processor.GetSourcePosition(slice.Start) != paragraph.Span.Start
            || slice.PeekChar(3) is not ('\0' or ' ' or '\t' or '\r' or '\n'))
        {
            return false;
        }

        return base.Match(processor, ref slice);
    }
}
