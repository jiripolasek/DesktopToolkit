// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using Markdig;
using Markdig.Extensions.Footnotes;
using Markdig.Helpers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownResourceDiscovery(MarkdownDocumentSnapshot document)
{
    private static readonly IReadOnlyDictionary<string, string> EmptyAttributes
        = new ReadOnlyDictionary<string, string>(new Dictionary<string, string>());

    private readonly List<Entry> _tokens = [];
    private readonly Dictionary<LinkReferenceDefinition, Entry> _definitions = [];
    private readonly HashSet<Footnote> _notes = [];
    private readonly HashSet<Footnote> _reachable = [];
    private readonly Queue<Footnote> _pending = [];

    private string Text => document.Text;

    internal static MarkdownResourceIndex Read(MarkdownDocumentSnapshot snapshot)
    {
        try
        {
            if (snapshot.SyntaxTree is not { } tree || snapshot.ParseError is not null)
            {
                return Incomplete();
            }

            var reader = new MarkdownResourceDiscovery(snapshot);
            foreach (var block in tree)
            {
                reader.Visit(block, true);
            }

            while (reader._pending.TryDequeue(out var note))
            {
                reader.Visit(note, true);
            }

            foreach (var unused in reader._notes.Except(reader._reachable).ToArray())
            {
                reader.Visit(unused, false);
            }

            return reader.Finish();
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            return Incomplete();
        }

        static MarkdownResourceIndex Incomplete()
        {
            return new([], [new("IncompleteScan")]);
        }
    }

    private MarkdownResourceIndex Finish()
    {
        var result = new List<MarkdownResourceDestination>(this._tokens.Count);
        var end = 0;
        foreach (var token in this._tokens.OrderBy(t => t.Start))
        {
            if (token.Start < end || !this.ValidRange(token.Start, token.Length))
            {
                throw new InvalidDataException();
            }

            end = token.Start + token.Length;
            token.Uses.Sort((x, y) => x.SourceStart.CompareTo(y.SourceStart));
            result.Add(
                new(
                    token.Start, this.Text.Substring(token.Start, token.Length), token.Address, token.Syntax, token.Uses.AsReadOnly(),
                    token.Encode));
        }

        return new(result, []);
    }

    private bool ValidRange(int start, int length)
    {
        return start >= 0 && length >= 0 && start <= this.Text.Length - length && this.Boundary(start) && this.Boundary(start + length);
    }

    private bool Boundary(int index)
    {
        return index == 0 || index == this.Text.Length || !char.IsSurrogatePair(this.Text[index - 1], this.Text[index]);
    }

    private void Visit(Block block, bool active)
    {
        switch (block)
        {
            case FootnoteGroup notes:
                foreach (var note in notes.OfType<Footnote>())
                {
                    this._notes.Add(note);
                }

                return;
            case FootnoteLinkReferenceDefinition reference:
                this._notes.Add(reference.Footnote);
                return;
            case LinkReferenceDefinition definition:
                this.Definition(definition);
                return;
        }

        var owner = document.Describe(block);
        if (owner.Extension is { } extension)
        {
            this.ScanExtension(owner, block, extension.Syntax, active);
        }

        if (block is HtmlBlock)
        {
            this.Html(owner, owner.SourceStart, owner.SourceLength, active, false);
        }
        else if (block is ContainerBlock container)
        {
            foreach (var child in container)
            {
                this.Visit(child, active);
            }
        }
        else if (block is LeafBlock { Inline: { } root })
        {
            this.Inlines(owner, root, active, 0);
        }
    }

    private void Inlines(MarkdownBlock owner, ContainerInline root, bool active, int offset)
    {
        var inPicture = false;
        foreach (var item in root.Descendants())
        {
            switch (item)
            {
                case FootnoteLink { IsBackLink: false } link when active:
                    var note = link.Footnote;
                    if (offset != 0
                        && document.SyntaxTree!.TryGetLinkReferenceDefinition("^" + note.Label, out var target)
                        && target is FootnoteLinkReferenceDefinition resolved)
                    {
                        note = resolved.Footnote;
                    }

                    if (this._reachable.Add(note))
                    {
                        this._pending.Enqueue(note);
                    }

                    break;
                case LinkInline link:
                    this.MarkdownLink(owner, link, active, offset);
                    break;
                case AutolinkInline auto:
                    var address = auto.IsEmail ? "mailto:" + auto.Url : auto.Url;
                    var token = this.Add(
                        offset + auto.Span.Start + 1, auto.Span.Length - 2, auto.Url, MarkdownResourceSyntax.AutoLink, null);
                    token.Uses.Add(
                        new(
                            owner, offset + auto.Span.Start, auto.Span.Length, MarkdownResourceKind.Link, address, active,
                            EmptyAttributes));
                    break;
                case HtmlInline html:
                    if (html.Tag.StartsWith("</picture", StringComparison.OrdinalIgnoreCase))
                    {
                        inPicture = false;
                    }
                    else if (MarkdownInlineHtml.Name(html.Tag) == "picture")
                    {
                        inPicture = true;
                    }

                    if (offset == 0)
                    {
                        this.Html(owner, html.Span.Start, html.Span.Length, active, inPicture);
                    }

                    break;
            }
        }
    }

    private Entry Add(int start, int length, string address, MarkdownResourceSyntax syntax, Func<string, string?>? encode)
    {
        var entry = new Entry(start, length, address, syntax, encode);
        this._tokens.Add(entry);
        return entry;
    }

    private Entry Definition(LinkReferenceDefinition definition)
    {
        if (!this._definitions.TryGetValue(definition, out var entry))
        {
            entry = this.MarkdownToken(definition.UrlSpan, definition.Span, true);
            this._definitions.Add(definition, entry);
        }

        return entry;
    }

    private void MarkdownLink(MarkdownBlock owner, LinkInline link, bool active, int offset)
    {
        var span = new SourceSpan(offset + link.Span.Start, offset + link.Span.End);
        var original = link.Reference;
        if (offset != 0 && original?.Label is { } label && !document.SyntaxTree!.TryGetLinkReferenceDefinition(label, out original))
        {
            throw new InvalidDataException();
        }

        var address = link.Url ?? "";
        var entry = original is { } definition
            ? this.Definition(definition)
            :
            link.IsAutoLink
                ?
                this.Add(span.Start, span.Length, this.Text.Substring(span.Start, span.Length), MarkdownResourceSyntax.AutoLink, null)
                : this.MarkdownToken(new(offset + link.UrlSpan.Start, offset + link.UrlSpan.End), span, false);
        IReadOnlyDictionary<string, string> attributes = EmptyAttributes;
        if (link.TryGetAttributes()?.Properties is { Count: > 0 } properties)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in properties)
            {
                values.TryAdd(pair.Key, pair.Value ?? "");
            }

            attributes = new ReadOnlyDictionary<string, string>(values);
        }

        entry.Uses.Add(
            new(
                owner, span.Start, span.Length, link.IsImage ? MarkdownResourceKind.Image : MarkdownResourceKind.Link, address, active,
                attributes));
    }

    private Entry MarkdownToken(SourceSpan url, SourceSpan owner, bool definition)
    {
        if (url.IsEmpty)
        {
            var part = this.Text.AsSpan(owner.Start, owner.Length);
            var open = part.LastIndexOf("](");
            if (open < 0)
            {
                throw new InvalidDataException();
            }

            return this.Add(owner.Start + open + 2, 0, "", MarkdownResourceSyntax.Markdown, null);
        }

        if (url.Start < owner.Start || url.End > owner.End)
        {
            throw new InvalidDataException();
        }

        var angle = this.Text[url.Start] == '<' && this.Text[url.End] == '>';
        var start = url.Start + (angle ? 1 : 0);
        var length = url.Length - (angle ? 2 : 0);
        var address = HtmlHelper.Unescape(this.Text.Substring(start, length), true);
        return this.Add(
            start, length, address,
            definition ? MarkdownResourceSyntax.Definition : angle ? MarkdownResourceSyntax.AngleBracket : MarkdownResourceSyntax.Markdown,
            angle ? EncodeAngle : EncodeMarkdown);
    }

    private static string EncodeAngle(string value)
    {
        return value.Replace("&", "&amp;").Replace("|", "&#124;");
    }

    private static string EncodeMarkdown(string value)
    {
        return EncodeAngle(value).Replace("(", "\\(").Replace(")", "\\)");
    }

    private void ScanExtension(MarkdownBlock owner, Block block, MarkdownBlockSyntax syntax, bool active)
    {
        if (syntax.ScanResources is not { } scanner)
        {
            if (block is ExtensionLeaf || block is ExtensionContainer { Payload.Length: > 0 })
            {
                throw new InvalidDataException();
            }

            return;
        }

        var start = owner.SourceStart;
        var end = start + owner.SourceLength;
        if (block is IExtensionSyntax custom && syntax.Type != MarkdownBlockSyntax.Form.Element)
        {
            if (syntax.Type == MarkdownBlockSyntax.Form.Leaf)
            {
                start += owner.OpeningLine().Length;
                if (start < end)
                {
                    start += MarkdownCodeLine.BreakLength(this.Text.AsSpan(start));
                }

                end = custom.ClosingStart;
            }
            else
            {
                end = start + owner.OpeningLine().Length;
                start += syntax.Marker.Length;
            }
        }

        var slice = new MarkdownResourceSlice(this.Text[start..end], start);
        var count = 0;
        foreach (var item in scanner(slice))
        {
            if (++count > slice.Text.Length
                || item.Length <= 0
                || item.Start < 0
                || item.Start > slice.Text.Length - item.Length
                || string.IsNullOrEmpty(item.Address)
                || !Enum.IsDefined(item.Kind))
            {
                throw new InvalidDataException();
            }

            var from = start + item.Start;
            if (block is ContainerBlock container
                && container.Any(child => child.Span.Start < from + item.Length && child.Span.End >= from))
            {
                throw new InvalidDataException();
            }

            var entry = this.Add(from, item.Length, item.Address, MarkdownResourceSyntax.Custom, item.Encode);
            entry.Uses.Add(new(owner, from, item.Length, item.Kind, item.Address, active, EmptyAttributes));
        }
    }

    private sealed record Entry(int Start, int Length, string Address, MarkdownResourceSyntax Syntax, Func<string, string?>? Encode)
    {
        internal List<MarkdownResourceReference> Uses { get; } = [];
    }
}
