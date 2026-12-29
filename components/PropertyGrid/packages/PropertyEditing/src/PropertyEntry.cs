// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace JPSoftworks.DesktopToolkit.PropertyEditing;

/// <summary>Identifies the built-in editor for a property entry.</summary>
public enum PropertyEditorKind
{
    /// <summary>Formatted text input.</summary>
    Text,

    /// <summary>Double-precision numeric input.</summary>
    Number,

    /// <summary>A two-state Boolean editor.</summary>
    Boolean,

    /// <summary>A picker for a list of values.</summary>
    Choice,

    /// <summary>A nullable calendar date editor.</summary>
    Date,

    /// <summary>A formatted value without an input control.</summary>
    ReadOnly,

    /// <summary>Typed numeric input that preserves precision.</summary>
    Numeric,

    /// <summary>A picker that combines enumeration flags.</summary>
    Flags,
}

/// <summary>Attempts to convert editor text into a typed value.</summary>
public delegate bool PropertyParser<T>(string text, out T value);

/// <summary>Pairs a value with the label shown in a choice editor.</summary>
public sealed record PropertyChoice(object? Value, string DisplayName)
{
    internal string? ResourceKey { get; init; }

    /// <inheritdoc />
    public bool Equals(PropertyChoice? other)
    {
        return other is not null && Equals(this.Value, other.Value) && this.DisplayName == other.DisplayName;
    }

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return HashCode.Combine(this.Value, this.DisplayName);
    }
}

/// <summary>Describes the previous and current values of a committed edit.</summary>
public sealed class PropertyValueChangedEventArgs(PropertyEntry entry, object? oldValue, object? newValue) : EventArgs
{
    /// <summary>Gets the entry whose value changed.</summary>
    public PropertyEntry Entry { get; } = entry;

    /// <summary>Gets the value before the edit.</summary>
    public object? OldValue { get; } = oldValue;

    /// <summary>Gets the value after the edit.</summary>
    public object? NewValue { get; } = newValue;

    /// <summary>True when the targets had different values before the edit.</summary>
    public bool OldValueWasMixed { get; internal init; }

    /// <summary>True when the targets still have different values after the edit.</summary>
    public bool NewValueIsMixed { get; internal init; }
}

public sealed partial class PropertyEntry : INotifyPropertyChanged, INotifyDataErrorInfo
{
    /// <summary>Reports a successful model write after normalization. External refreshes do not raise this event.</summary>
    public event EventHandler<PropertyValueChangedEventArgs>? ValueCommitted;

    private readonly Func<object?> _get;
    private readonly Action<object?>? _set;
    private readonly Func<object?, bool> _accepts;
    private readonly Func<object?, EditError?> _validate;
    private readonly string _id;
    private Func<object?, string> _format;
    private Func<string, (bool Success, object? Value)>? _parse;
    private Func<object?, EditError?>? _editorValidation;
    private object? _value;
    private string _displayName;
    private string _description = string.Empty;
    private object? _helpContent;
    private string? _editorKey;
    private object? _editorData;
    private bool _readOnly;
    private bool _isEnabled = true;
    private bool _isVisible = true;
    private bool _writing;
    private bool _isExpanded;
    private PropertyEntry? _componentOwner;
    private Func<object?, bool>? _writeComponent;

    /// <summary>The stable property path, including the IDs of its ancestors.</summary>
    public string Id => this.Parent is null ? this._id : $"{this.Parent.Id}.{this._id}";

    /// <summary>The enclosing property, or null for a top-level entry.</summary>
    public PropertyEntry? Parent { get; private set; }

    /// <summary>Gets the declared type of the property.</summary>
    public Type ValueType { get; private init; } = typeof(object);

    /// <summary>True when the inspected models have different values for this property.</summary>
    public bool HasMixedValue => ReferenceEquals(this._value, Mixed);

    /// <summary>Gets whether this entry describes multiple selected objects.</summary>
    public bool IsMultipleSelection => this._targets is not null;

    /// <summary>Whether the built-in editor offers null as a value.</summary>
    public bool AllowsNull { get; private set; }

    /// <summary>Gets the built-in editor for this entry.</summary>
    public PropertyEditorKind EditorKind { get; private set; }

    /// <summary>Gets the nested property or component entries.</summary>
    public IReadOnlyList<PropertyEntry> Children { get; private set; } = [];

    /// <summary>Gets or sets whether child properties are expanded.</summary>
    public bool IsExpanded { get => this._isExpanded; set => this.SetProperty(ref this._isExpanded, value); }

    /// <summary>Gets or sets the label shown beside the editor.</summary>
    public string DisplayName { get => this._displayName; set => this.SetProperty(ref this._displayName, value); }

    /// <summary>Gets or sets the description shown for the selected entry.</summary>
    public string Description { get => this._description; set => this.SetProperty(ref this._description, value ?? string.Empty); }

    /// <summary>Optional help text or a model for the grid's help template.</summary>
    public object? HelpContent { get => this._helpContent; set => this.SetProperty(ref this._helpContent, value); }

    /// <summary>Gets or sets the key of the custom editor registered by the host.</summary>
    public string? EditorKey { get => this._editorKey; set => this.SetProperty(ref this._editorKey, value); }

    /// <summary>Gets or sets host-supplied data available to a custom editor.</summary>
    public object? EditorData { get => this._editorData; set => this.SetProperty(ref this._editorData, value); }

    /// <summary>Gets the values and labels offered by a choice editor.</summary>
    public IReadOnlyList<PropertyChoice> Choices { get; private set; } = [];

    /// <summary>Gets the lower bound for a number editor.</summary>
    public double Minimum { get; private set; } = double.NegativeInfinity;

    /// <summary>Gets the upper bound for a number editor.</summary>
    public double Maximum { get; private set; } = double.PositiveInfinity;

    /// <summary>Gets the increment used by a number editor.</summary>
    public double SmallChange { get; private set; } = 1;

    /// <summary>Gets the current validation message or an empty string.</summary>
    public string ErrorText { get; private set; } = string.Empty;

    /// <summary>Gets the formatted value or the multiple-values placeholder.</summary>
    public string DisplayValue => this.HasMixedValue ? "Multiple values" : this._format(this._value);

    private bool InheritsReadOnly => this._readOnly || this.Parent?.InheritsReadOnly == true;

    /// <summary>Gets or sets whether the entry prevents changes to its value.</summary>
    public bool IsReadOnly
    {
        get => this.InheritsReadOnly
               || (this._targets is not null
                   ? this._targets.Any(target => target.IsReadOnly)
                   : (this._componentOwner?.IsReadOnly ?? this._set is null));
        set
        {
            if (this.SetProperty(ref this._readOnly, value))
            {
                this.NotifyEditabilityChanged(nameof(this.IsReadOnly));
            }
        }
    }

    /// <summary>Gets or sets whether the entry is enabled for editing.</summary>
    public bool IsEnabled
    {
        get => this._isEnabled && this.Parent?.IsEnabled != false && (this._targets?.All(target => target.IsEnabled) ?? true);
        set
        {
            if (this.SetProperty(ref this._isEnabled, value))
            {
                this.NotifyEditabilityChanged(nameof(this.IsEnabled));
            }
        }
    }

    /// <summary>Gets or sets whether the inspector includes this entry.</summary>
    public bool IsVisible { get => this._isVisible; set => this.SetProperty(ref this._isVisible, value); }

    /// <summary>Gets or assigns the model value. Use HasMixedValue to distinguish a mixed selection from null.</summary>
    public object? Value { get => this.HasMixedValue ? null : this._value; set => this.TrySetValue(value); }

    /// <summary>Gets the formatted text or commits a value through the text parser.</summary>
    public string TextValue { get => this.DisplayValue; set => this.TrySetText(value); }

    /// <summary>Gets or sets the value used by a double-precision editor.</summary>
    public double NumberValue { get => this._value is double number ? number : double.NaN; set => this.TrySetValue(value); }

    /// <summary>Gets or sets the value used by a Boolean editor.</summary>
    public bool BooleanValue { get => this._value is true; set => this.TrySetValue(value); }

    /// <summary>Gets or sets the value used by a nullable date editor.</summary>
    public DateTimeOffset? DateValue { get => this._value as DateTimeOffset?; set => this.TrySetValue(value); }

    private PropertyEntry(
        string id,
        string displayName,
        PropertyEditorKind kind,
        Func<object?> get,
        Action<object?>? set,
        Func<object?, bool> accepts,
        Func<object?, EditError?> validate,
        Func<object?, string> format,
        Func<string, (bool, object?)>? parse)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        this._id = id;
        this._displayName = displayName;
        this.EditorKind = kind;
        this._get = get;
        this._set = set;
        this._accepts = accepts;
        this._validate = validate;
        this._format = format;
        this._parse = parse;
        this._value = get();
    }

    /// <inheritdoc />
    public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;

    /// <inheritdoc />
    public bool HasErrors => this.ErrorText.Length > 0;

    /// <inheritdoc />
    public IEnumerable GetErrors(string? propertyName)
    {
        return this._errors;
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Creates a typed entry from accessors and optional validation, formatting, and parsing callbacks.</summary>
    public static PropertyEntry Create<T>(
        string id,
        string displayName,
        Func<T> get,
        Action<T>? set = null,
        PropertyEditorKind kind = PropertyEditorKind.ReadOnly,
        Func<T, string?>? validate = null,
        Func<T, string>? format = null,
        PropertyParser<T>? parse = null)
    {
        return CreateCore(
            id, displayName, get, set, kind, value => EditError.FromMessage(validate?.Invoke(value)), format, parse);
    }

    private static PropertyEntry CreateCore<T>(
        string id,
        string displayName,
        Func<T> get,
        Action<T>? set,
        PropertyEditorKind kind,
        Func<T, EditError?> validate,
        Func<T, string>? format = null,
        PropertyParser<T>? parse = null)
    {
        ArgumentNullException.ThrowIfNull(get);
        return new PropertyEntry(
            id, displayName, kind, () => get(), set is null ? null : value => set((T)value!),
            value => value is T || value is null && default(T) is null, value => validate((T)value!),
            value => format is not null ? format((T)value!) : Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty,
            parse is null ? null : text => parse(text, out var value) ? (true, value) : (false, null)) { ValueType = typeof(T) };
    }

    /// <summary>Creates an entry for editing a string.</summary>
    public static PropertyEntry Text(
        string id,
        string displayName,
        Func<string> get,
        Action<string>? set = null,
        Func<string, string?>? validate = null)
    {
        return Create(
            id, displayName, get, set, PropertyEditorKind.Text, validate, parse: (string text, out string value) =>
            {
                value = text;
                return true;
            });
    }

    /// <summary>Creates an entry for editing a Boolean value.</summary>
    public static PropertyEntry Toggle(string id, string displayName, Func<bool> get, Action<bool>? set = null)
    {
        return Create(id, displayName, get, set, PropertyEditorKind.Boolean);
    }

    /// <summary>Creates a double-precision entry with optional bounds, increment, and validation.</summary>
    public static PropertyEntry Number(
        string id,
        string displayName,
        Func<double> get,
        Action<double>? set = null,
        double minimum = double.NegativeInfinity,
        double maximum = double.PositiveInfinity,
        double step = 1,
        Func<double, string?>? validate = null)
    {
        if (double.IsNaN(minimum) || double.IsNaN(maximum) || minimum > maximum)
        {
            throw new ArgumentOutOfRangeException(nameof(minimum));
        }

        if (!double.IsFinite(step) || step <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(step));
        }

        var entry = CreateCore(
            id, displayName, get, set, PropertyEditorKind.Number,
            value => !double.IsFinite(value) || value < minimum || value > maximum
                ? new EditError($"Enter a number from {minimum} to {maximum}.", "NumberRange", minimum, maximum)
                : EditError.FromMessage(validate?.Invoke(value)));
        entry.Minimum = minimum;
        entry.Maximum = maximum;
        entry.SmallChange = step;
        return entry;
    }

    /// <summary>Creates an entry offering the supplied values and labels.</summary>
    public static PropertyEntry Choice<T>(
        string id,
        string displayName,
        Func<T> get,
        Action<T>? set,
        IEnumerable<(T Value, string DisplayName)> choices)
    {
        var options = choices.Select(choice => new PropertyChoice(choice.Value, choice.DisplayName)).ToArray();
        return CreateChoice(id, displayName, get, set, options);
    }

    private static PropertyEntry CreateChoice<T>(string id, string displayName, Func<T> get, Action<T>? set, PropertyChoice[] options)
    {
        var entry = CreateCore(
            id, displayName, get, set, PropertyEditorKind.Choice,
            value => options.Any(option => Equals(option.Value, value)) ? null : EditError.InvalidChoice,
            value => options.FirstOrDefault(option => Equals(option.Value, value))?.DisplayName ?? value?.ToString() ?? string.Empty);
        entry.Choices = options;
        return entry;
    }

    /// <summary>Creates an entry for editing a nullable date.</summary>
    public static PropertyEntry Date(string id, string displayName, Func<DateTimeOffset?> get, Action<DateTimeOffset?>? set = null)
    {
        return Create(
            id, displayName, get, set, PropertyEditorKind.Date,
            format: value => value?.ToString("d", CultureInfo.CurrentCulture) ?? string.Empty);
    }

    /// <summary>Creates a text entry using the value type's parser and current culture.</summary>
    public static PropertyEntry Parsed<T>(string id, string displayName, Func<T> get, Action<T>? set = null)
        where T : struct, IParsable<T>
    {
        return Create(
            id, displayName, get, set, PropertyEditorKind.Text,
            parse: (string text, out T value) => T.TryParse(text, CultureInfo.CurrentCulture, out value));
    }

    /// <summary>Creates a choice entry from the values of an enumeration.</summary>
    public static PropertyEntry EnumChoice<T>(string id, string displayName, Func<T> get, Action<T>? set = null)
        where T : struct, Enum
    {
        return Choice(id, displayName, get, set, Enum.GetValues<T>().Select(value => (value, value.ToString())));
    }

    /// <summary>Creates an enum picker with an explicit null choice.</summary>
    public static PropertyEntry NullableEnumChoice<T>(string id, string displayName, Func<T?> get, Action<T?>? set = null)
        where T : struct, Enum
    {
        var choices = Enum.GetValues<T>().Select(value => new PropertyChoice(value, value.ToString()));
        return NullableChoice(id, displayName, get, set, choices);
    }

    /// <summary>Discards the input error and refreshes the editor from the model.</summary>
    public void CancelEdit()
    {
        if (this._editError is not null && this._componentOwner?._editError == this._editError)
        {
            this._componentOwner.SetError(null);
        }

        this.Refresh();
        this.SetError(null);
        this.NotifyValueChanged();
    }

    /// <summary>Parses and commits text, returning false when parsing or validation fails.</summary>
    public bool TrySetText(string text)
    {
        if (this._parse is null)
        {
            return this.Reject(new EditError("This property requires a custom editor.", "CustomEditorRequired"));
        }

        if (this._targets is not null)
        {
            return this.WriteTargetValues(target => target._parse?.Invoke(text) ?? (false, null));
        }

        var result = this._parse(text);
        return result.Success ? this.TrySetValue(result.Value) : this.Reject(EditError.InvalidValue);
    }

    /// <summary>Validates and writes the typed value. Returns false and sets ErrorText when rejected.</summary>
    public bool TrySetValue(object? value)
    {
        var error = this.CheckValue(value);
        if (error is not null)
        {
            return this.Reject(error);
        }

        if (this._targets is not null)
        {
            return this.WriteTargets(_ => value);
        }

        this.RefreshHierarchy();
        if (Equals(this._value, value))
        {
            this.SetError(null);
            return true;
        }

        if (this._writeComponent is not null)
        {
            if (!this._writeComponent(value))
            {
                return this.Reject(this._componentOwner!._editError);
            }

            this.SetError(null);
            if (!Equals(this._value, value))
            {
                this.NotifyValueChanged();
            }

            return true;
        }

        if (this._captureUndo is not null)
        {
            PendingWrite write;
            try
            {
                write = this.PlanWrite(value);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                return this.Reject(EditError.FromMessage(exception.Message));
            }

            return this.CommitWrites([write], WriteMode.Batch);
        }

        var previous = this._value;
        if (!this.WriteModel(value))
        {
            return false;
        }

        if (!Equals(previous, this._value))
        {
            this.ValueCommitted?.Invoke(this, new PropertyValueChangedEventArgs(this, previous, this._value));
            this.RecordEdit([new PropertyEditChange(this, previous, this._value)]);
        }

        return true;
    }

    private bool WriteModel(object? value, Action? apply = null)
    {
        try
        {
            this._writing = true;
            if (apply is null)
            {
                this._set!(value);
            }
            else
            {
                apply();
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            this._writing = false;
            this.RefreshHierarchy();
            return this.Reject(EditError.FromMessage(exception.Message));
        }
        finally
        {
            this._writing = false;
        }

        this.SetError(null);
        this.RefreshHierarchy();
        return true;
    }

    internal void RefreshHierarchy()
    {
        if (this.Parent is null)
        {
            this.Refresh();
        }
        else
        {
            this.Parent.RefreshHierarchy();
        }
    }

    /// <summary>Rereads the current value and refreshes child entries.</summary>
    public void Refresh()
    {
        if (this._writing)
        {
            return;
        }

        var current = this._get();
        if (Equals(this._value, current))
        {
            foreach (var child in this.Children)
            {
                child.Refresh();
            }

            if (this.Children.Count != 0 && !this.HasMixedValue)
            {
                this.OnPropertyChanged(nameof(this.DisplayValue));
                this.OnPropertyChanged(nameof(this.TextValue));
            }

            if (this.HasMixedValue && this.EditorKind == PropertyEditorKind.Flags)
            {
                this.OnPropertyChanged(nameof(this.Value));
            }

            if (this._targets is not null || this._shouldSerialize is not null)
            {
                this.OnPropertyChanged(nameof(this.CanReset));
            }

            return;
        }

        var wasMixed = this.HasMixedValue;
        this._value = current;
        this.SetError(null);
        if (wasMixed != this.HasMixedValue)
        {
            this.OnPropertyChanged(nameof(this.HasMixedValue));
        }

        foreach (var child in this.Children)
        {
            child.Refresh();
        }

        this.NotifyValueChanged();
    }

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        this.OnPropertyChanged(name);
        return true;
    }

    private void OnPropertyChanged(string? name)
    {
        this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    private void NotifyEditabilityChanged(string name)
    {
        this.OnPropertyChanged(nameof(this.CanReset));
        foreach (var child in this.Children)
        {
            child.OnPropertyChanged(name);
            child.NotifyEditabilityChanged(name);
        }
    }

    private void NotifyValueChanged()
    {
        foreach (var name in new[]
                 {
                     nameof(this.Value), nameof(this.TextValue), nameof(this.NumberValue), nameof(this.BooleanValue),
                     nameof(this.DateValue), nameof(this.DisplayValue), nameof(this.CanReset)
                 })
        {
            this.OnPropertyChanged(name);
        }
    }

    private EditError? CheckValue(object? value)
    {
        return this.IsReadOnly || !this.IsEnabled ? EditError.CannotEdit : this.ValidateValue(value);
    }

    private EditError? ValidateValue(object? value)
    {
        return this._accepts(value)
            ? this._editorValidation?.Invoke(value) ?? this._validate(value)
            : new EditError("The value has an incompatible type.", "IncompatibleType");
    }

    private bool Reject(EditError? error)
    {
        this.SetError(error);
        return false;
    }
}
