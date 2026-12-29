// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.PropertyEditing;

public sealed partial class PropertyEntry
{
    private object? _defaultValue;
    private bool _hasDefaultValue;
    private bool _resetSuppressed;
    private Action? _reset;
    private Func<bool>? _shouldSerialize;

    /// <summary>Whether every target has a declared constant default, including null.</summary>
    public bool HasDefaultValue => this._targets?.All(target => target.HasDefaultValue) ?? this._hasDefaultValue;

    /// <summary>Whether a reset action or constant default is available on every target.</summary>
    public bool SupportsReset => !this._resetSuppressed
                                 && (this._targets?.All(target => target.SupportsReset)
                                     ?? (this._reset is not null || this._hasDefaultValue));

    /// <summary>Whether the selection is editable and at least one target needs resetting.</summary>
    public bool CanReset
    {
        get
        {
            if (!this.IsEnabled || this.IsReadOnly || !this.SupportsReset)
            {
                return false;
            }

            try
            {
                return this.ShouldSerialize();
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                return false;
            }
        }
    }

    /// <summary>Uses a constant default for reset and compares the current value to it for serialization.</summary>
    public PropertyEntry WithDefaultValue(object? value)
    {
        if (!this._accepts(value))
        {
            throw new ArgumentException("The default value must have the property's value type.", nameof(value));
        }

        this._defaultValue = value;
        this._hasDefaultValue = true;
        this._resetSuppressed = false;
        this._reset = null;
        this._shouldSerialize = null;
        return this.ResetMetadataChanged();
    }

    /// <summary>Replaces the default with a model reset action and an optional serialization predicate.</summary>
    public PropertyEntry WithReset(Action reset, Func<bool>? shouldSerialize = null)
    {
        ArgumentNullException.ThrowIfNull(reset);
        this._reset = reset;
        this._shouldSerialize = shouldSerialize;
        this._defaultValue = null;
        this._hasDefaultValue = false;
        this._resetSuppressed = false;
        return this.ResetMetadataChanged();
    }

    /// <summary>Overrides the serialization predicate. Null restores the standard default-value comparison.</summary>
    public PropertyEntry WithShouldSerialize(Func<bool>? shouldSerialize)
    {
        this._shouldSerialize = shouldSerialize;
        this.OnPropertyChanged(nameof(this.CanReset));
        return this;
    }

    /// <summary>Suppresses reset while preserving the property's serialization behavior.</summary>
    public PropertyEntry WithoutReset()
    {
        this._resetSuppressed = true;
        return this.ResetMetadataChanged();
    }

    /// <summary>Returns whether any target should serialize its value. A writable value without metadata returns true.</summary>
    public bool ShouldSerialize()
    {
        if (this._targets is null)
        {
            return this._shouldSerialize?.Invoke() ?? (this._hasDefaultValue ? !Equals(this._value, this._defaultValue) : !this.IsReadOnly);
        }

        var any = false;
        foreach (var target in this._targets)
        {
            any |= target.ShouldSerialize();
        }

        return any;
    }

    private PropertyEntry ResetMetadataChanged()
    {
        this.OnPropertyChanged(nameof(this.HasDefaultValue));
        this.OnPropertyChanged(nameof(this.SupportsReset));
        this.OnPropertyChanged(nameof(this.CanReset));
        return this;
    }

    /// <summary>Resets eligible targets and records the actual values as one undoable edit.</summary>
    public bool Reset()
    {
        if (!this.SupportsReset || this.IsReadOnly || !this.IsEnabled)
        {
            return false;
        }

        var writes = new List<PendingWrite>();
        try
        {
            foreach (var target in this._targets ?? [this])
            {
                var owner = target.Root;
                owner.Refresh();
                if (!target.ShouldSerialize())
                {
                    continue;
                }

                if (target._reset is not null)
                {
                    writes.Add(owner.PlanWrite(null, target));
                }
                else
                {
                    if (target.CheckValue(target._defaultValue) is { } error)
                    {
                        return this.Reject(error);
                    }

                    writes.Add(target.PlanValueWrite(target._defaultValue));
                }
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return this.Reject(EditError.FromMessage(exception.Message));
        }

        return writes.Count > 0 && this.CommitWrites(writes, WriteMode.Batch);
    }

    private bool InvokeReset()
    {
        var owner = this.Root;
        if (!this.SupportsReset || this.IsReadOnly || !this.IsEnabled || this._reset is not { } reset)
        {
            return owner.Reject(new EditError("This property cannot be reset.", "CannotReset"));
        }

        if (!owner.WriteModel(null, reset))
        {
            return false;
        }

        var error = this.ValidateValue(this.Value);
        if (error is null && owner != this)
        {
            error = owner.ValidateValue(owner.Value);
        }

        return error is null || owner.Reject(error);
    }
}
