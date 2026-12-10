// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.PropertyEditing;

/// <summary>One model's previous and final value. Component edits refer to their owning property.</summary>
public sealed record PropertyEditChange(PropertyEntry Entry, object? OldValue, object? NewValue)
{
    internal PropertyUndoState? State { get; init; }

    internal bool HasChange => !Equals(this.OldValue, this.NewValue) || this.State is { } state && !Equals(state.Before, state.After);
}

// Optional model state, such as a local override behind an inherited effective value.
internal sealed record PropertyUndoState(Func<object?> Capture, Action<object?> Restore, object? Before)
{
    internal object? After { get; set; } = Before;

    internal PropertyUndoState ForReplay(bool undo)
    {
        return new(this.Capture, this.Restore, undo ? this.After : this.Before) { After = undo ? this.Before : this.After };
    }
}

/// <summary>A completed gesture that a host can put on its own undo stack.</summary>
public sealed class PropertyEditEventArgs : EventArgs
{
    /// <summary>Gets the entry through which the edit was committed.</summary>
    public PropertyEntry Entry { get; }

    /// <summary>Gets the individual model changes in this undoable edit.</summary>
    public IReadOnlyList<PropertyEditChange> Changes { get; }

    internal PropertyEditEventArgs(PropertyEntry entry, IEnumerable<PropertyEditChange> changes)
    {
        this.Entry = entry;
        this.Changes = Array.AsReadOnly(changes.ToArray());
    }

    /// <summary>Restores all previous values if the targets still match this edit.</summary>
    public bool TryUndo()
    {
        return this.Replay(true);
    }

    /// <summary>Reapplies all final values if the targets still match the undone edit.</summary>
    public bool TryRedo()
    {
        return this.Replay(false);
    }

    private bool Replay(bool undo)
    {
        var writes = new List<PropertyEntry.PendingWrite>();
        foreach (var change in this.Changes)
        {
            change.Entry.Refresh();
            var expected = undo ? change.NewValue : change.OldValue;
            if (!Equals(expected, change.Entry.Value))
            {
                return false;
            }

            var state = change.State?.ForReplay(undo);
            if (state is not null)
            {
                try
                {
                    if (!Equals(state.Capture(), state.Before))
                    {
                        return false;
                    }
                }
                catch (Exception exception) when (exception is not OutOfMemoryException)
                {
                    return false;
                }
            }

            writes.Add(new(change.Entry, expected, undo ? change.OldValue : change.NewValue, State: state));
        }

        var result = PropertyEntry.ApplyWrites(writes, out _, PropertyEntry.WriteMode.Replay);
        this.Entry.RefreshHierarchy();
        return result;
    }
}
