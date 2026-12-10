// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    /// <summary>Occurs when the committed selection or its document revision changes.</summary>
    public event EventHandler? SelectionChanged;

    private CanvasSelectionState _reportedSelection;
    private MarkdownSelection? _selection;

    /// <summary>Gets the directed selection in the last committed document, including a collapsed caret.</summary>
    public MarkdownSelection Selection => this._selection ??= this.Session.CommittedSelection.Capture();

    /// <summary>Sets both ends on the same document revision without editing it or moving keyboard focus.</summary>
    /// <param name="selection">Captured selection or directed range in the current revision.</param>
    /// <returns>True if the editor accepted the selection and revealed its active end.</returns>
    /// <remarks>Stale snapshots, hidden metadata and uncommitted keyboard input prevent setting the selection.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="selection"/> is null.</exception>
    public bool TrySetSelection(MarkdownSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection);
        if (this._input.Text.Length != 0 || !this.Session.TrySetSelection(selection))
        {
            return false;
        }

        this.Reveal(this.Session.Selection.Active);
        return true;
    }

    private void NotifySelectionChanged()
    {
        var current = this.Session.CommittedSelection;
        var previous = this._reportedSelection;
        if (previous == current)
        {
            return;
        }

        this._reportedSelection = current;
        if (this.PropertyChanged is null && this.SelectionChanged is null)
        {
            return;
        }

        if (current.Document != previous.Document
            && current.Document.Snapshot == previous.Document.Snapshot
            && this.Selection.SameSelection(previous.Capture()))
        {
            return;
        }

        this.Recovery.Observe(this.PropertyChanged, h => h(this, new(nameof(this.Selection))), nameof(this.PropertyChanged));
        if (this._reportedSelection != current)
        {
            return;
        }

        this.Recovery.Observe(this.SelectionChanged, h => h(this, EventArgs.Empty), nameof(this.SelectionChanged));
    }
}
