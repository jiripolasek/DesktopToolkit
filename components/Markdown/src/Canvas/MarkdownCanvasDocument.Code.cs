// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Syntax;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasDocument
{
    private void AddCodeBlock(CodeBlock code, int from, int to, int depth)
    {
        var fence = code as FencedCodeBlock;
        var body = new CanvasParagraph(from, to)
        {
            Kind = CanvasParagraphKind.Code, Depth = depth, Fence = fence, CodeLines = [],
        };
        var prefix = code.Lines.Count > 0 ? MarkdownCodeLine.Prefix(this.Source, code) : "";
        var lastEnd = from;
        for (var i = 0; i < code.Lines.Count; i++)
        {
            var line = MarkdownCodeLine.Read(this.Source, code.Lines.Lines[i], body.Length + (i == 0 ? 0 : 1), out var text, prefix);
            AppendLine(line, text);
        }

        if (fence is not null && code.Lines.Count == 0)
        {
            var eol = this.LineEnd(from);
            var next = eol + MarkdownCodeLine.BreakLength(this.Source.AsSpan(eol));
            body.Insertion = next;
            if (fence.ClosingFencedCharCount > 0)
            {
                while (body.Insertion < to && this.Source[body.Insertion] is ' ' or '\t' or '>')
                {
                    body.Insertion++;
                }
            }

            body.CodeLines.Add(new(0, next, next, next));
        }
        else if (this.Editing
                 && fence is { ClosingFencedCharCount: 0 }
                 && lastEnd < this.Source.Length
                 && lastEnd + MarkdownCodeLine.BreakLength(this.Source.AsSpan(lastEnd)) == this.Source.Length)
        {
            // At EOF the parser omits the empty line where the user can keep typing.
            body.Add("\n", lastEnd, this.Source.Length, MarkdownStyle.Code);
            body.CodeLines.Add(new(body.Length, this.Source.Length, this.Source.Length, this.Source.Length));
        }
        else if (this.Editing && fence is null && body.CodeLines.Count > 0)
        {
            // Markdig trims trailing empty lines even when they carry the full code indentation.
            while (lastEnd < to)
            {
                var length = MarkdownCodeLine.BreakLength(this.Source.AsSpan(lastEnd));
                if (length == 0)
                {
                    break;
                }

                var start = lastEnd + length;
                var end = this.LineEnd(start);
                if (end > to
                    || !MarkdownCodeLine.TryReadBlank(this.Source, start, end, body.Length + 1, prefix, out var line, out var text))
                {
                    break;
                }

                AppendLine(line, text);
            }
        }

        this.Parts.Add(body);

        void AppendLine(MarkdownCodeLine line, string text)
        {
            var content = line.Content;
            if (body.CodeLines.Count == 0)
            {
                body.Insertion = content;
            }
            else
            {
                body.Add("\n", lastEnd, content, MarkdownStyle.Code);
            }

            body.CodeLines.Add(line);
            if (line.TabSpaces > 0)
            {
                body.Add(text[..line.TabSpaces], content, content + 1, MarkdownStyle.Code);
                content++;
            }

            body.Add(text[line.TabSpaces..], content, line.End, MarkdownStyle.Code);
            lastEnd = line.End;
        }
    }
}
