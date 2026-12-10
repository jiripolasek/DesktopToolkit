// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Parsers.Inlines;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace JPSoftworks.DesktopToolkit.Controls;

internal static class MarkdownToolkitSyntax
{
    internal static void Enable(MarkdownPipelineBuilder builder)
    {
        builder.InlineParsers.InsertBefore<LinkInlineParser>(new SizedImageParser());
        builder.InlineParsers.Insert(0, new SuperscriptParser(builder.MaximumNestingDepth));
    }

    private sealed class SizedImageParser : InlineParser
    {
        internal SizedImageParser()
        {
            this.OpeningCharacters = [']'];
        }

        public override bool Match(InlineProcessor processor, ref StringSlice slice)
        {
            if (slice.PeekChar() != '('
                || processor.Inline?.FirstParentOfType<LinkDelimiterInline>() is not { IsActive: true, IsImage: true } open)
            {
                return false;
            }

            var next = slice;
            next.Start += 2;
            next.TrimStart();
            var start = next.Start;
            if (!LinkHelper.TryParseUrl(ref next, out var url, out _) || next.CurrentChar is not (' ' or '\t'))
            {
                return false;
            }

            var end = next.Start - 1;
            while (next.CurrentChar is ' ' or '\t')
            {
                next.SkipChar();
            }

            if (next.CurrentChar != '=')
            {
                return false;
            }

            next.SkipChar();
            var width = Digits(ref next);
            var height = "";
            if (next.CurrentChar == 'x')
            {
                next.SkipChar();
                height = Digits(ref next);
                if (height.Length == 0)
                {
                    return false;
                }
            }

            if (width.Length == 0 && height.Length == 0 || next.CurrentChar != ')')
            {
                return false;
            }

            var link = new LinkInline
            {
                IsImage = true,
                Url = HtmlHelper.Unescape(url, false),
                LabelSpan = open.LabelSpan,
                UrlSpan = processor.GetSourcePositionFromLocalSpan(new(start, end)),
                Span = new(open.Span.Start, processor.GetSourcePosition(next.Start)),
                Line = open.Line,
                Column = open.Column,
            };
            if (width.Length > 0)
            {
                link.GetAttributes().AddProperty("width", width);
            }

            if (height.Length > 0)
            {
                link.GetAttributes().AddProperty("height", height);
            }

            open.ReplaceBy(link);
            processor.Inline = link;
            processor.PostProcessInlines(0, link, null, false);
            link.IsClosed = true;
            next.SkipChar();
            slice = next;
            return true;
        }

        private static string Digits(ref StringSlice text)
        {
            var start = text.Start;
            while (char.IsAsciiDigit(text.CurrentChar))
            {
                text.SkipChar();
            }

            return text.Text[start..text.Start];
        }
    }

    private sealed class SuperscriptParser : InlineParser
    {
        private readonly int _maximumDepth;
        private readonly System.Runtime.CompilerServices.ConditionalWeakTable<string, Dictionary<int, int>> _groups = new();

        internal SuperscriptParser(int maximumDepth)
        {
            this.OpeningCharacters = ['^'];
            this._maximumDepth = maximumDepth;
        }

        public override bool Match(InlineProcessor processor, ref StringSlice slice)
        {
            if (slice.Start == 0 || char.IsWhiteSpace(slice.PeekCharExtra(-1)))
            {
                return false;
            }

            var text = slice.Text;
            var grouped = slice.PeekChar() == '(';
            var body = slice.Start + (grouped ? 2 : 1);
            var end = body;
            if (grouped)
            {
                if (!this._groups.GetValue(text, this.IndexGroups).TryGetValue(slice.Start, out end) || end > slice.End)
                {
                    return false;
                }
            }
            else
            {
                var carets = 0;
                while (end <= slice.End && !char.IsWhiteSpace(text[end]) && text[end] is not ('<' or '>' or ']' or ')'))
                {
                    if (text[end++] == '^' && ++carets >= this._maximumDepth)
                    {
                        return false;
                    }
                }
            }

            if (end == body)
            {
                return false;
            }

            var last = grouped ? end : end - 1;
            var root = new EmphasisInline
            {
                DelimiterChar = '^',
                DelimiterCount = 1,
                IsClosed = true,
                Span = new(processor.GetSourcePosition(slice.Start, out var line, out var column), processor.GetSourcePosition(last)),
                Line = line,
                Column = column
            };
            var group = root;
            for (var at = body; at < end;)
            {
                var next = text.IndexOf('^', at, end - at);
                if (next <= at || next == end - 1)
                {
                    next = end;
                }

                group.AppendChild(
                    new LiteralInline(new StringSlice(text, at, next - 1))
                    {
                        Span = new(processor.GetSourcePosition(at), processor.GetSourcePosition(next - 1)), IsClosed = true,
                    });
                if (next == end)
                {
                    break;
                }

                var nested = new EmphasisInline
                {
                    DelimiterChar = '^',
                    DelimiterCount = 1,
                    IsClosed = true,
                    Span = new(processor.GetSourcePosition(next), processor.GetSourcePosition(end - 1))
                };
                group.AppendChild(nested);
                group = nested;
                at = next + 1;
            }

            processor.Inline = root;
            slice.Start = last + 1;
            return true;
        }

        private Dictionary<int, int> IndexGroups(string text)
        {
            var groups = new Dictionary<int, int>();
            var openings = new Stack<(int At, int Carets)>();
            var carets = 0;
            for (var i = 0; i < text.Length; i++)
            {
                switch (text[i])
                {
                    case '^': carets++; break;
                    case '(': openings.Push((i, carets)); break;
                    case ')':
                        if (openings.TryPop(out var open)
                            && open.At > 0
                            && text[open.At - 1] == '^'
                            && carets - open.Carets < this._maximumDepth)
                        {
                            groups.Add(open.At - 1, i);
                        }

                        break;
                    case '\r' or '\n': openings.Clear(); break;
                }
            }

            return groups;
        }
    }
}
