// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.PropertyEditing;

public sealed partial class PropertyEntry
{
    /// <summary>Raised once for a discrete edit or an explicitly grouped gesture.</summary>
    public event EventHandler<PropertyEditEventArgs>? EditCompleted;

    private static readonly object Mixed = new();
    private PropertyEntry[]? _targets;
    private Func<object?, object?>? _replaceComponent;
    private int _editDepth;
    private Dictionary<PropertyEntry, PropertyEditChange>? _gesture;
    private Func<object?>? _captureUndo;
    private Action<object?>? _restoreUndo;

    private PropertyEntry Root => this._componentOwner?.Root ?? this;

    /// <summary>Captures and restores the owning property's model state for undo, including state hidden by its getter.</summary>
    public PropertyEntry WithUndoState<TState>(Func<TState> capture, Action<TState> restore)
    {
        ArgumentNullException.ThrowIfNull(capture);
        ArgumentNullException.ThrowIfNull(restore);
        this.Root._captureUndo = () => capture();
        this.Root._restoreUndo = state => restore((TState)state!);
        return this;
    }

    /// <summary>Groups live commits into one completed edit. Dispose the scope when the gesture ends.</summary>
    public IDisposable BeginEdit()
    {
        var root = this.Root;
        root._editDepth++;
        return new EditScope(root);
    }

    private void RecordEdit(IReadOnlyList<PropertyEditChange> changes)
    {
        if (changes.Count == 0)
        {
            return;
        }

        if (this._editDepth == 0)
        {
            if (this.EditCompleted is not null)
            {
                this.EditCompleted(this, new PropertyEditEventArgs(this, changes));
            }

            return;
        }

        this._gesture ??= [];
        foreach (var change in changes)
        {
            if (this._gesture.TryGetValue(change.Entry, out var first))
            {
                var state = first.State is { } initial && change.State is { } final ? initial with { After = final.After } : null;
                this._gesture[change.Entry] = first with { NewValue = change.NewValue, State = state };
            }
            else
            {
                this._gesture.Add(change.Entry, change);
            }
        }
    }

    internal static PropertyEntry? Combine(PropertyEntry[] targets)
    {
        var first = targets[0];
        if (targets.Any(entry => entry.ValueType != first.ValueType || entry.EditorKind != first.EditorKind))
        {
            return null;
        }

        if (!TryCombineNumericSettings(targets, out var numericSettings))
        {
            return null;
        }

        var minimum = targets.Max(entry => entry.Minimum);
        var maximum = targets.Min(entry => entry.Maximum);
        if (minimum > maximum)
        {
            return null;
        }

        object? Read()
        {
            var value = first.Value;
            return targets.All(entry => !entry.HasMixedValue && Equals(entry.Value, value)) ? value : Mixed;
        }

        var combined
            = new PropertyEntry(
                first._id, first.DisplayName, first.EditorKind, Read, null, first._accepts, _ => null, first._format, first._parse)
            {
                _targets = targets,
                ValueType = first.ValueType,
                AllowsNull = targets.All(entry => entry.AllowsNull),
                _numericSettings = numericSettings,
                _flagBits = first._flagBits,
                _flagValue = first._flagValue,
                Minimum = minimum,
                Maximum = maximum,
                SmallChange = first.SmallChange,
                Choices
                    = first.Choices.Where(option => targets.All(entry => entry.Choices.Any(item => Equals(item.Value, option.Value))))
                        .ToArray(),
                Description = first.Description,
                HelpContent = first.HelpContent,
                EditorKey = targets.All(entry => entry.EditorKey == first.EditorKey && entry.EditorData is null) ? first.EditorKey : null,
                IsExpanded = first.IsExpanded
            };
        var children = new List<PropertyEntry>();
        foreach (var child in first.Children)
        {
            var matches = targets.Select(entry => entry.Children.FirstOrDefault(item => item._id == child._id && item.IsVisible)).ToArray();
            if (matches.Any(item => item is null) || Combine(matches!) is not { } merged)
            {
                continue;
            }

            merged.Parent = combined;
            if (child._componentOwner is not null)
            {
                merged._componentOwner = combined;
            }

            children.Add(merged);
        }

        combined.Children = children.AsReadOnly();
        return combined;
    }

    private bool WriteTargets(Func<PropertyEntry, object?> getValue)
    {
        return this.WriteTargetValues(target => (true, getValue(target)));
    }

    private bool WriteTargetValues(Func<PropertyEntry, (bool Success, object? Value)> getValue)
    {
        if (this.IsReadOnly || !this.IsEnabled)
        {
            return this.Reject(EditError.CannotEdit);
        }

        var writes = new List<PendingWrite>();
        foreach (var target in this._targets!)
        {
            target.Root.Refresh();
            var (parsed, value) = getValue(target);
            if (!parsed)
            {
                return this.Reject(EditError.InvalidValue);
            }

            if (target.CheckValue(value) is { } error)
            {
                return this.Reject(error);
            }

            try
            {
                writes.Add(target.PlanValueWrite(value));
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                return this.Reject(EditError.FromMessage(exception.Message));
            }
        }

        return this.CommitWrites(writes);
    }

    private PendingWrite PlanValueWrite(object? value)
    {
        return this.Root.PlanWrite(this._replaceComponent is null ? value : this._replaceComponent(value));
    }

    private PendingWrite PlanWrite(object? value, PropertyEntry? reset = null)
    {
        return new(
            this, this.Value, value, reset,
            this._captureUndo is null ? null : new(this._captureUndo, this._restoreUndo!, this._captureUndo()));
    }

    private bool CommitWrites(IReadOnlyList<PendingWrite> writes, WriteMode mode = WriteMode.Edit)
    {
        var root = this.Root;
        root.Refresh();
        var before = root.Value;
        var wasMixed = root.HasMixedValue;
        root._writing = root._targets is not null;
        bool success;
        EditError? message;
        try
        {
            success = ApplyWrites(writes, out message, mode);
        }
        finally
        {
            root._writing = false;
            root.RefreshHierarchy();
        }

        if (!success)
        {
            return this.Reject(message);
        }

        this.SetError(null);
        var actual = writes.Select(write => new PropertyEditChange(write.Entry, write.OldValue, write.Entry.Value) { State = write.State })
            .Where(change => change.HasChange).ToArray();
        if (actual.Length > 0)
        {
            root.ValueCommitted?.Invoke(
                root,
                new PropertyValueChangedEventArgs(root, before, root.Value)
                {
                    OldValueWasMixed = wasMixed, NewValueIsMixed = root.HasMixedValue
                });
            root.RecordEdit(actual);
        }

        return true;
    }

    internal static bool ApplyWrites(IReadOnlyList<PendingWrite> writes, out EditError? message, WriteMode mode)
    {
        try
        {
            foreach (var write in writes)
            {
                if (write.ResetTarget is not null || write.Entry.CheckValue(write.NewValue) is not { } error)
                {
                    continue;
                }

                message = error;
                return false;
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            message = EditError.FromMessage(exception.Message);
            return false;
        }

        for (var i = 0; i < writes.Count; i++)
        {
            var write = writes[i];
            try
            {
                if (ApplyWrite(write, mode))
                {
                    continue;
                }

                message = write.Entry._editError;
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                message = EditError.FromMessage(exception.Message);
            }

            for (var j = i; j >= 0; j--)
            {
                var prior = writes[j];
                try
                {
                    if (!RestoreWrite(prior, mode))
                    {
                        message = EditError.RestoreFailed(message, prior.Entry.DisplayName, prior.Entry._editError);
                    }
                }
                catch (Exception exception) when (exception is not OutOfMemoryException)
                {
                    message = EditError.RestoreFailed(message, prior.Entry.DisplayName, EditError.FromMessage(exception.Message));
                }
            }

            return false;
        }

        message = null;
        return true;
    }

    private static bool ApplyWrite(PendingWrite write, WriteMode mode)
    {
        var entry = write.Entry;
        if (entry.IsReadOnly || !entry.IsEnabled)
        {
            return entry.Reject(EditError.CannotEdit);
        }

        if (mode == WriteMode.Replay && write.State is { } replay)
        {
            if (!entry.WriteModel(null, () => replay.Restore(replay.After)))
            {
                return false;
            }

            return Equals(replay.Capture(), replay.After)
                || entry.Reject(new EditError("The model did not restore its undo state.", "UndoStateNotRestored"));
        }

        bool applied;
        if (write.ResetTarget is { } reset)
        {
            applied = reset.InvokeReset();
        }
        else if (mode == WriteMode.Batch)
        {
            applied = Equals(entry.Value, write.NewValue) || entry.WriteModel(write.NewValue);
        }
        else
        {
            applied = entry.TrySetValue(write.NewValue);
        }

        if (applied && write.State is { } state)
        {
            state.After = state.Capture();
        }

        return applied;
    }

    private static bool RestoreWrite(PendingWrite write, WriteMode mode)
    {
        var entry = write.Entry;
        if (write.State is { } state)
        {
            return entry.WriteModel(null, () => state.Restore(state.Before)) && Equals(state.Capture(), state.Before);
        }

        if (Equals(entry.Value, write.OldValue))
        {
            return true;
        }

        var restored = mode == WriteMode.Batch ? entry.WriteModel(write.OldValue) : entry.TrySetValue(write.OldValue);
        return restored && Equals(entry.Value, write.OldValue);
    }

    internal enum WriteMode { Edit, Batch, Replay }

    internal readonly record struct PendingWrite(
        PropertyEntry Entry,
        object? OldValue,
        object? NewValue,
        PropertyEntry? ResetTarget = null,
        PropertyUndoState? State = null);

    private sealed class EditScope(PropertyEntry entry) : IDisposable
    {
        private PropertyEntry? _entry = entry;

        public void Dispose()
        {
            var root = this._entry;
            this._entry = null;
            if (root is null || --root._editDepth != 0 || root._gesture is not { } gesture)
            {
                return;
            }

            root._gesture = null;
            root.RecordEdit(gesture.Values.Where(item => item.HasChange).ToArray());
        }
    }
}
