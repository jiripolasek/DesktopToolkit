// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Automation.Text;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasTextRange(MarkdownCanvasAutomationPeer owner, int start, int end) : ITextRangeProvider
{
    private int _start = start;
    private int _end = end;

    private MarkdownCanvasAutomationPeer Owner => owner;

    public ITextRangeProvider Clone()
    {
        return owner.OnUI(() => owner.Range(this._start, this._end));
    }

    public bool Compare(ITextRangeProvider range)
    {
        return owner.OnUI(() => range is MarkdownCanvasTextRange r && r.Owner == owner && r._start == this._start && r._end == this._end);
    }

    public int CompareEndpoints(TextPatternRangeEndpoint endpoint, ITextRangeProvider targetRange, TextPatternRangeEndpoint targetEndpoint)
    {
        return owner.OnUI(() => this.At(endpoint).CompareTo(this.Same(targetRange).At(targetEndpoint)));
    }

    public string GetText(int maxLength)
    {
        return owner.OnUI(() => owner.Document.Text.Substring(
            this._start, maxLength < 0 ? this._end - this._start : Math.Min(maxLength, this._end - this._start)));
    }

    public ITextRangeProvider FindText(string text, bool backward, bool ignoreCase)
    {
        return owner.OnUI<ITextRangeProvider>(() =>
        {
            if (string.IsNullOrEmpty(text))
            {
                return null!;
            }

            var value = this.GetText(-1);
            var comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            var index = backward ? value.LastIndexOf(text, comparison) : value.IndexOf(text, comparison);
            return index < 0 ? null! : owner.Range(this._start + index, this._start + index + text.Length);
        });
    }

    public object GetAttributeValue(int attributeId)
    {
        return owner.OnUI<object>(() =>
        {
            if (attributeId == (int)AutomationTextAttributesEnum.UnderlineStyleAttribute)
            {
                return this.GetUnderlineAttribute();
            }

            var p = owner.Document.PartAt(this._start);
            var run = p.Runs.FirstOrDefault(r => r.Start + r.Text.Length > this._start - p.Start);
            return attributeId switch
            {
                40015 => owner.Editor.IsReadOnly,
                40014 => run?.Style.HasFlag(MarkdownStyle.Italic) == true,
                40016 => run?.Style.HasFlag(MarkdownStyle.Subscript) == true,
                40017 => run?.Style.HasFlag(MarkdownStyle.Superscript) == true,
                40007 => run?.Style.HasFlag(MarkdownStyle.Bold) == true || p.Heading > 0 ? 700 : 400,
                _ => null!,
            };
        });
    }

    public ITextRangeProvider FindAttribute(int attributeId, object value, bool backward)
    {
        if (attributeId == (int)AutomationTextAttributesEnum.UnderlineStyleAttribute && value is int style)
        {
            return owner.OnUI<ITextRangeProvider>(() => this.FindUnderline((AutomationTextDecorationLineStyle)style, backward));
        }

        return owner.OnUI(() => Equals(this.GetAttributeValue(attributeId), value) ? this.Clone() : null!);
    }

    public void GetBoundingRectangles(out double[] returnValue)
    {
        returnValue = owner.OnUI(() => owner.VisibleRects(this._start, this._end)
            .SelectMany(r => new[] { r.X, r.Y, r.Width, r.Height }).ToArray());
    }

    public IRawElementProviderSimple GetEnclosingElement()
    {
        return owner.OnUI(() =>
        {
            var node = owner.Nodes.Where(n => n.Start <= this._start && n.End >= this._end).OrderBy(n => n.End - n.Start)
                .ThenByDescending(n => n.ParentNode is not null).FirstOrDefault();
            return owner.Provider((AutomationPeer?)node ?? owner);
        });
    }

    public IRawElementProviderSimple[] GetChildren()
    {
        return owner.OnUI(() =>
            owner.Nodes.Where(n =>
                    this._start <= n.Start
                    && n.End <= this._end
                    && (n.ParentNode is null || n.ParentNode.Start < this._start || n.ParentNode.End > this._end)).Select(owner.Provider)
                .ToArray());
    }

    public void Select()
    {
        owner.OnUI(() =>
        {
            owner.Editor.Input.Focus(FocusState.Programmatic);
            owner.Editor.Session.Select(this._start, this._end);
        });
    }

    public void AddToSelection()
    {
        this.Select();
    }

    public void RemoveFromSelection()
    {
        owner.OnUI(() => owner.Editor.Session.Select(this._end, this._end));
    }

    public void ScrollIntoView(bool alignToTop)
    {
        owner.OnUI(() => owner.Editor.Reveal(alignToTop ? this._start : this._end, alignToTop));
    }

    public void ExpandToEnclosingUnit(TextUnit unit)
    {
        owner.OnUI(() => (this._start, this._end) = this.UnitAt(this._start, unit));
    }

    public int Move(TextUnit unit, int count)
    {
        return owner.OnUI(() =>
        {
            if (count == 0)
            {
                return 0;
            }

            var empty = this._start == this._end;
            var at = empty ? this._start : this.UnitAt(this._start, unit).Start;
            var move = this.Advance(at, unit, count);
            if (empty || move.Position == owner.Document.Text.Length)
            {
                this._start = this._end = move.Position;
            }
            else
            {
                (this._start, this._end) = this.UnitAt(move.Position, unit);
            }

            return move.Moved;
        });
    }

    public void MoveEndpointByRange(
        TextPatternRangeEndpoint endpoint,
        ITextRangeProvider targetRange,
        TextPatternRangeEndpoint targetEndpoint)
    {
        owner.OnUI(() => this.SetEndpoint(endpoint, this.Same(targetRange).At(targetEndpoint)));
    }

    public int MoveEndpointByUnit(TextPatternRangeEndpoint endpoint, TextUnit unit, int count)
    {
        return owner.OnUI(() =>
        {
            var move = this.Advance(this.At(endpoint), unit, count);
            this.SetEndpoint(endpoint, move.Position);
            return move.Moved;
        });
    }

    private object GetUnderlineAttribute()
    {
        if (this._start == this._end)
        {
            var part = owner.Document.PartAt(this._start);
            var index = this._start - part.Start;
            return (int)this.UnderlineStyle(part, part.RunsIn(index, index + 1).FirstOrDefault());
        }

        AutomationTextDecorationLineStyle? style = null;
        foreach (var span in this.Underlines())
        {
            if (style.HasValue && style != span.Style)
            {
                // WinUI maps its unset value to the mixed text attribute.
                return DependencyProperty.UnsetValue;
            }

            style = span.Style;
        }

        return (int)(style ?? AutomationTextDecorationLineStyle.None);
    }

    private IEnumerable<(int Start, int End, AutomationTextDecorationLineStyle Style)> Underlines()
    {
        var document = owner.Document;
        var at = this._start;
        for (var index = document.PartIndexAt(at); index < document.Parts.Count && at < this._end; index++)
        {
            var part = document.Parts[index];
            if (at < part.Start)
            {
                var separatorEnd = Math.Min(this._end, part.Start);
                yield return (at, separatorEnd, AutomationTextDecorationLineStyle.None);
                at = separatorEnd;
            }

            foreach (var run in part.RunsIn(at - part.Start, this._end - part.Start))
            {
                var end = Math.Min(this._end, part.Start + run.Start + run.Text.Length);
                yield return (at, end, this.UnderlineStyle(part, run));
                at = end;
            }
        }

        if (at < this._end)
        {
            yield return (at, this._end, AutomationTextDecorationLineStyle.None);
        }
    }

    private AutomationTextDecorationLineStyle UnderlineStyle(CanvasParagraph part, CanvasTextRun? run)
    {
        if (run is null
            || run.Image is not null
            || run.Token is not null
            || run.EmojiArtwork is { } artwork && !owner.Editor.IsImageUnavailable(artwork))
        {
            return AutomationTextDecorationLineStyle.None;
        }

        if (run.Style.HasFlag(MarkdownStyle.Underline))
        {
            return AutomationTextDecorationLineStyle.Single;
        }

        if (!run.Style.HasFlag(MarkdownStyle.LinkLabel))
        {
            return AutomationTextDecorationLineStyle.None;
        }

        var link = part.LinksIn(run.Start, run.Start + 1).FirstOrDefault();
        if (link.Address is not { } address)
        {
            return AutomationTextDecorationLineStyle.Single;
        }

        var configuration = owner.Editor.Configuration;
        var style = MarkdownCanvasLayout.LinkStyleFor(address, configuration);
        var (rest, hover) = MarkdownCanvasLayout.LinkUnderlines(style, configuration?.ShowLinkUnderlinesAtRest != false);
        var underline = owner.Editor.HoveredLink == new MarkdownCanvasLayout.LinkHover(part, link) ? hover : rest;
        return underline switch
        {
            MarkdownLinkUnderline.None => AutomationTextDecorationLineStyle.None,
            MarkdownLinkUnderline.Dashed => AutomationTextDecorationLineStyle.Dash,
            MarkdownLinkUnderline.Dotted => AutomationTextDecorationLineStyle.Dot,
            _ => AutomationTextDecorationLineStyle.Single,
        };
    }

    private ITextRangeProvider FindUnderline(AutomationTextDecorationLineStyle style, bool backward)
    {
        if (this._start == this._end)
        {
            return Equals(this.GetUnderlineAttribute(), (int)style) ? owner.Range(this._start, this._end) : null!;
        }

        (int Start, int End)? match = null;
        foreach (var span in this.Underlines())
        {
            if (span.Style == style)
            {
                match = match is { } previous && previous.End == span.Start ? (previous.Start, span.End) : (span.Start, span.End);
            }
            else if (!backward && match.HasValue)
            {
                break;
            }
        }

        return match is { } found ? owner.Range(found.Start, found.End) : null!;
    }

    internal void Rebase(int left, int oldEnd, int newEnd)
    {
        int Map(int offset, bool after)
        {
            return offset < left || offset == left && !after ? offset : offset >= oldEnd ? offset + newEnd - oldEnd : after ? newEnd : left;
        }

        var empty = this._start == this._end;
        this._start = Map(this._start, empty);
        this._end = Math.Max(this._start, Map(this._end, true));
    }

    private MarkdownCanvasTextRange Same(ITextRangeProvider range)
    {
        return range is MarkdownCanvasTextRange r && r.Owner == owner ? r : throw new ArgumentException(nameof(range));
    }

    private int At(TextPatternRangeEndpoint endpoint)
    {
        return endpoint == TextPatternRangeEndpoint.Start ? this._start : this._end;
    }

    private (int Start, int End) UnitAt(int at, TextUnit unit)
    {
        var doc = owner.Document;
        if (doc.Text.Length == 0)
        {
            return (0, 0);
        }

        at = Math.Clamp(at, 0, doc.Text.Length - 1);
        var p = doc.PartAt(at);
        if (unit == TextUnit.Character)
        {
            var a = doc.Snap(at);
            return (a, owner.Editor.Session.Step(a, true));
        }

        if (unit == TextUnit.Word)
        {
            var next = owner.Editor.Session.Step(at, true, true);
            return (owner.Editor.Session.Step(next, false, true), next);
        }

        if (unit == TextUnit.Line && owner.Editor.Layout is { } layout)
        {
            var box = layout.Boxes.FirstOrDefault(x => x.Part == p);
            if (box is { IsReplacement: false })
            {
                var first = p.Start;
                foreach (var line in box.Layout.GetLineMetrics())
                {
                    var last = first + line.CharacterCount;
                    if (at < last || last == p.End)
                    {
                        return (first, last == p.End ? Math.Min(doc.Text.Length, last + 1) : last);
                    }

                    first = last;
                }
            }
        }

        if (unit is TextUnit.Paragraph or TextUnit.Line)
        {
            return (p.Start, Math.Min(doc.Text.Length, p.End + 1));
        }

        if (unit == TextUnit.Format)
        {
            var r = p.Runs.FirstOrDefault(r => p.Start + r.Start + r.Text.Length > at);
            return r is null ? (at, Math.Min(at + 1, doc.Text.Length)) : (p.Start + r.Start, p.Start + r.Start + r.Text.Length);
        }

        return (0, doc.Text.Length);
    }

    private (int Position, int Moved) Advance(int pos, TextUnit unit, int count)
    {
        var step = Math.Sign(count);
        var moved = 0;
        while (moved != count)
        {
            if (step < 0 && pos == 0 || step > 0 && pos == owner.Document.Text.Length)
            {
                break;
            }

            var range = this.UnitAt(step < 0 ? pos - 1 : pos, unit);
            var next = step < 0 ? range.Start : range.End;
            if (pos == next)
            {
                break;
            }

            pos = next;
            moved += step;
        }

        return (pos, moved);
    }

    private void SetEndpoint(TextPatternRangeEndpoint endpoint, int position)
    {
        if (endpoint == TextPatternRangeEndpoint.Start)
        {
            this._start = position;
            this._end = Math.Max(this._end, position);
        }
        else
        {
            this._end = position;
            this._start = Math.Min(this._start, position);
        }
    }
}
