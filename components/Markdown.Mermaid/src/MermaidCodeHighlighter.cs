// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Colors Mermaid source independently of diagram rendering, including unfinished edits.</summary>
/// <param name="fallback">Optional highlighter for other languages, such as Lexilla.</param>
public sealed class MermaidCodeHighlighter(IMarkdownCodeHighlighter? fallback = null) : IMarkdownCodeHighlighter
{
    private const int MaximumSpans = 4096;
    private static readonly MarkdownCodeLanguage Mermaid = new("mermaid", "Mermaid");
    private static readonly MarkdownCodeStyle Keyword = Style("Keyword", 0x0000FF, 0x569CD6);
    private static readonly MarkdownCodeStyle Direction = Style("EntityNameType", 0x267F99, 0x4EC9B0);
    private static readonly MarkdownCodeStyle Identifier = Style("Variable", 0x001080, 0x9CDCFE);
    private static readonly MarkdownCodeStyle Label = Style("String", 0xA31515, 0xCE9178);
    private static readonly MarkdownCodeStyle Arrow = Style("KeywordOperator", 0xAF00DB, 0xC586C0);
    private static readonly MarkdownCodeStyle Comment = Style("Comment", 0x008000, 0x6A9955);
    private static readonly MarkdownCodeStyle Number = Style("ConstantNumeric", 0x098658, 0xB5CEA8);

    /// <inheritdoc />
    public IReadOnlyList<MarkdownCodeLanguage> Languages =>
        (fallback?.Languages ?? []).Where(language => !Mermaid.Matches(language.Id)).Prepend(Mermaid).ToArray();

    /// <inheritdoc />
    public IReadOnlyList<MarkdownCodeSpan> Highlight(string language, string text)
    {
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(text);
        if (!Mermaid.Matches(language))
        {
            return fallback?.Highlight(language, text) ?? [];
        }

        var spans = new List<MarkdownCodeSpan>();
        var diagram = Diagram.Unknown;
        var offset = 0;
        foreach (var line in text.AsSpan().EnumerateLines())
        {
            HighlightLine(line, offset, spans, ref diagram);
            if (spans.Count >= MaximumSpans)
            {
                break;
            }

            offset += line.Length;
            offset += text.AsSpan(offset).StartsWith("\r\n") ? 2 : 1;
        }

        return spans;
    }

    private static MarkdownCodeStyle Style(string name, uint light, uint dark)
    {
        return new("Code" + name + "Foreground", Rgb(light), Rgb(dark));

        static Color Rgb(uint value)
        {
            return Color.FromArgb(255, (byte)(value >> 16), (byte)(value >> 8), (byte)value);
        }
    }

    // An unfinished quote or shape must not change the colors of the following line.
    private static void HighlightLine(ReadOnlySpan<char> line, int offset, List<MarkdownCodeSpan> spans, ref Diagram diagram)
    {
        var first = true;
        var edgeLabel = false;
        for (var i = 0; i < line.Length && spans.Count < MaximumSpans;)
        {
            var start = i;
            var c = line[i++];
            if (char.IsWhiteSpace(c))
            {
                continue;
            }

            if (c == '%' && i < line.Length && line[i] == '%')
            {
                spans.Add(new(offset + start, line.Length - start, Comment));
                break;
            }

            MarkdownCodeStyle style;
            if (c is '"' or '`')
            {
                i = QuotedEnd(line, i, c);
                style = Label;
            }
            else if (diagram == Diagram.Flow && c is '[' or '(' or '{' or '|' or '>')
            {
                var close = c switch { '(' => ')', '{' => '}', '|' => '|', _ => ']' };
                start = i;
                while (i < line.Length && line[i] != close)
                {
                    i = line[i] is '"' or '`' ? QuotedEnd(line, i + 1, line[i]) : i + 1;
                }

                if (i > start)
                {
                    spans.Add(new(offset + start, i - start, Label));
                }

                i++;
                continue;
            }
            else if (c is '-' or '=' or '<' or '~' || c == '.' && i < line.Length && line[i] == '.')
            {
                while (i < line.Length && line[i] is '-' or '=' or '<' or '>' or '.' or '~' or ')')
                {
                    i++;
                }

                if (i < line.Length && line[i - 1] == '-' && line[i] is 'x' or 'o')
                {
                    i++;
                }

                edgeLabel = diagram == Diagram.Flow && line[start..i] is "--" or "==" or "-.";
                style = Arrow;
            }
            else if (c == ':' && diagram == Diagram.Sequence)
            {
                AddMessage(line[i..], offset + i, spans);
                break;
            }
            else if (char.IsLetterOrDigit(c) || c == '_')
            {
                while (i < line.Length
                       && (char.IsLetterOrDigit(line[i])
                           || line[i] == '_'
                           || line[i] == '-' && i + 1 < line.Length && char.IsLetterOrDigit(line[i + 1])))
                {
                    i++;
                }

                var word = line[start..i];
                if (first && diagram == Diagram.Unknown)
                {
                    diagram = DiagramType(word);
                    if (diagram != Diagram.Unknown)
                    {
                        spans.Add(new(offset + start, word.Length, Keyword));
                        first = false;
                        continue;
                    }
                }

                if (first && word is "accTitle" or "accDescr" or "title")
                {
                    spans.Add(new(offset + start, word.Length, Keyword));
                    var value = i < line.Length && line[i] == ':' ? i + 1 : i;
                    AddMessage(line[value..], offset + value, spans);
                    break;
                }

                style = edgeLabel ? Label : WordStyle(word);
            }
            else
            {
                continue;
            }

            spans.Add(new(offset + start, i - start, style));
            first = false;
        }
    }

    private static int QuotedEnd(ReadOnlySpan<char> line, int i, char quote)
    {
        while (i < line.Length)
        {
            var c = line[i++];
            if (c == quote)
            {
                break;
            }

            if (c == '\\' && i < line.Length)
            {
                i++;
            }
        }

        return i;
    }

    private static void AddMessage(ReadOnlySpan<char> text, int offset, List<MarkdownCodeSpan> spans)
    {
        var message = text.TrimStart();
        if (!message.IsEmpty && spans.Count < MaximumSpans)
        {
            spans.Add(new(offset + text.Length - message.Length, message.Length, Label));
        }
    }

    private static MarkdownCodeStyle WordStyle(ReadOnlySpan<char> word)
    {
        return word switch
        {
            "LR" or "RL" or "TB" or "TD" or "BT" => Direction,
            "direction" or "subgraph" or "end" or "style" or "classDef" or "class" or "linkStyle" or "click" or "as" or "participant"
                or "actor" or "autonumber" or "activate" or "deactivate" or "alt" or "else" or "opt" or "par" or "and" or "loop" or "break"
                or "critical" or "option" or "rect" or "note" or "Note" or "over" or "left" or "right" or "of" or "create" or "destroy"
                or "box" or "state" or "namespace" or "section" or "dateFormat" or "axisFormat" or "excludes" or "todayMarker" or "commit"
                or "branch" or "checkout" or "merge" or "switch" or "cherry-pick" or "showData" or "x-axis" or "y-axis" or "bar"
                or "line" => Keyword,
            _ => word.IndexOfAnyExceptInRange('0', '9') < 0 ? Number : Identifier,
        };
    }

    private static Diagram DiagramType(ReadOnlySpan<char> word)
    {
        return word switch
        {
            "graph" or "flowchart" or "flowchart-elk" => Diagram.Flow,
            "sequenceDiagram" => Diagram.Sequence,
            "classDiagram" or "classDiagram-v2" or "stateDiagram" or "stateDiagram-v2" or "erDiagram" or "journey" or "pie" or "gantt"
                or "gitGraph" or "timeline" or "mindmap" or "requirement" or "requirementDiagram" or "quadrantChart" or "xychart"
                or "xychart-beta" or "sankey" or "sankey-beta" or "kanban" or "treemap" or "architecture" or "architecture-beta" or "packet"
                or "packet-beta" or "block" or "block-beta" or "info" or "C4Context" or "C4Container" or "C4Component" or "C4Dynamic"
                or "C4Deployment" or "treeView-beta" or "agentflow-beta" or "swimlane-beta" or "radar-beta" or "eventmodeling" or "ishikawa"
                or "ishikawa-beta" or "railroad-beta" or "railroad-ebnf-beta" or "railroad-abnf-beta" or "railroad-peg-beta" or "venn-beta"
                or "wardley-beta" or "cynefin-beta" or "usecase-beta" => Diagram.Other,
            _ => Diagram.Unknown,
        };
    }

    private enum Diagram { Unknown, Flow, Sequence, Other }
}
