// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasSession
{
    internal ImageTarget? ImageImportTarget(int? dropPosition, bool trailing)
    {
        var doc = this.Document;
        var range = dropPosition is { } position ? new CanvasSelection(position, position) : this.Selection;
        if (dropPosition is null && this._wholeDocument && !range.Empty)
        {
            return new(range, doc.BodyStart, true);
        }

        var part = doc.PartAt(range.Start);
        if (!AcceptsFormatting(part) || part.TableRoot?.IsFrontMatter == true || part.IsHtml && !this.CanAuthor(MarkdownFeatures.Html))
        {
            return null;
        }

        var local = range.Start - part.Start;
        var at = part.SourceAt(local, range.Empty && trailing);
        if (part.Runs.Any(r => r.Style.HasFlag(MarkdownStyle.Code) && r.From <= at && at <= r.To))
        {
            return null;
        }

        foreach (var group in part.Markup.Where(g => g.Address is not null && g.OpenEnd < 0))
        {
            // A bare or angle-bracket autolink has no separately editable label.
            if (group.Start < local && local < group.End)
            {
                return null;
            }

            if (local == group.Start)
            {
                at = Math.Min(at, group.From);
            }

            if (local == group.End)
            {
                at = Math.Max(at, group.To);
            }
        }

        return new(range, at, false);
    }

    internal bool InsertImportedImage(ImageTarget target, MarkdownImageSource image)
    {
        return this.Execute(draft => draft.InsertImportedImageCore(target, image));
    }

    private bool InsertImportedImageCore(ImageTarget target, MarkdownImageSource image)
    {
        var doc = this.Document;
        var range = target.Range;
        var part = doc.PartAt(range.Start);
        var html = this.CanAuthor(MarkdownFeatures.Html)
                   && (part.IsHtml && !target.WholeDocument || image.Width.Length > 0 || image.Height.Length > 0);
        var markup = MarkdownElementEdit.ImportedImage(image, html);
        if (!part.IsHtml && !target.WholeDocument)
        {
            var preceding = doc.Source.AsSpan(0, target.Source);
            if (((preceding.Length - preceding.TrimEnd('\\').Length) & 1) != 0)
            {
                markup = "\\" + markup;
            }
        }

        var staged = this.Stage(doc, range, target.WholeDocument);
        staged.ReplaceSelection(markup, true, false, false, 0, insertionSource: target.Source);
        var next = staged.Document;
        if (next.Source == doc.Source
            || !next.Text.AsSpan().StartsWith(doc.Text.AsSpan(0, range.Start), StringComparison.Ordinal)
            || !next.Text.AsSpan().EndsWith(doc.Text.AsSpan(range.End), StringComparison.Ordinal))
        {
            return false;
        }

        var caret = range.Start + 1;
        var remaining = next.Text.Length - caret - (doc.Text.Length - range.End);
        if (remaining < 0 || next.Text.AsSpan(caret, remaining).IndexOfAnyExcept('\n', '\t') >= 0)
        {
            return false;
        }

        var updated = next.PartAt(range.Start);
        var actual = updated.Runs.FirstOrDefault(r => updated.Start + r.Start == range.Start)?.Image;
        if (actual is null || actual.Url != image.Url || actual.Label != image.Label || actual.Title != image.Title)
        {
            return false;
        }

        var after = new CanvasSelection(caret, caret);
        this.CommitEdit(next, after);
        return true;
    }

    internal readonly record struct ImageTarget(CanvasSelection Range, int Source, bool WholeDocument);
}
