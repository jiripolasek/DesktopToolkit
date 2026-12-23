// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    private readonly Dictionary<int, MarkdownDisclosureButton> _disclosureButtons = [];

    private int CaretBlockSource => this.Session.Document.PartAt(this.Session.Selection.Active).Block?.From ?? -1;

    internal IEnumerable<MarkdownDisclosureButton> DisclosureButtons => this._disclosureButtons.Values;

    /// <summary>Inserts a collapsible section and selects its title for editing.</summary>
    /// <returns>True if a section was inserted.</returns>
    public bool InsertCollapsibleSection()
    {
        if (this.IsReadOnly || !this.Session.CanAuthor(MarkdownFeatures.Html))
        {
            return false;
        }

        this.FlushInput();
        if (!this.Session.InsertDisclosure())
        {
            return false;
        }

        this.FocusDocument();
        return true;
    }

    /// <summary>Adds or removes the open attribute of the collapsible section around the caret.</summary>
    /// <param name="open">True to mark the section as initially expanded, or false to remove the open attribute.</param>
    /// <returns><see langword="true"/> when the source changed.</returns>
    public bool SetCollapsibleSectionOpenByDefault(bool open)
    {
        if (this.IsReadOnly)
        {
            return false;
        }

        this.FlushInput();
        return this.Session.DisclosureAround(this.CaretBlockSource) is { } group && this.Session.SetDisclosureDefault(group, open);
    }

    private void PositionDisclosureButtons()
    {
        var present = new HashSet<int>();
        foreach (var group in this.Session.Document.Disclosures)
        {
            var start = group.HtmlTag!.From;
            present.Add(start);
            if (!this._disclosureButtons.TryGetValue(start, out var button))
            {
                button = new(
                    group, (owner, expanded) =>
                    {
                        this.FlushInput();
                        this.Session.SetDisclosure(owner, expanded);
                    });
                this._extent.Children.Add(button);
                this._disclosureButtons.Add(start, button);
            }
            else
            {
                button.Update(group);
            }

            var bounds = this._layout!.Bounds(group.Summary!);
            button.Width = MarkdownCanvasLayout.DisclosureIndent;
            button.Height = Math.Max(24, this._bodyFontSize * 1.4);
            Canvas.SetLeft(button, bounds.Left);
            Canvas.SetTop(button, bounds.Top + (Math.Min(bounds.Height, this._bodyFontSize * 1.4) - button.Height) / 2);
        }

        foreach (var stale in this._disclosureButtons.Keys.Where(k => !present.Contains(k)).ToArray())
        {
            this._extent.Children.Remove(this._disclosureButtons[stale]);
            this._disclosureButtons.Remove(stale);
        }
    }
}
