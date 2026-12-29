// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using System.Globalization;

namespace JPSoftworks.DesktopToolkit.PropertyEditing;

/// <summary>Describes a property, its editor, and the accessors used to read and write it.</summary>
public sealed partial class PropertyEntry
{
    private bool HasValueWriter => this._targets?.All(target => target.HasValueWriter)
                                   ?? this._componentOwner?.HasValueWriter ?? this._set is not null;

    /// <summary>Creates an editor using an explicitly supplied converter and the current culture.</summary>
    /// <param name="id">The property ID.</param>
    /// <param name="displayName">The property label.</param>
    /// <param name="get">Reads the current value.</param>
    /// <param name="set">Writes a value, or null for a read-only property.</param>
    /// <param name="converter">The converter for the property's value type.</param>
    /// <param name="allowsNull">Allows clearing reference values. Nullable value types always allow clearing.</param>
    /// <param name="context">Optional context for converters that use host services or instance metadata.</param>
    public static PropertyEntry Converted<T>(
        string id,
        string displayName,
        Func<T> get,
        Action<T>? set,
        TypeConverter converter,
        bool allowsNull = false,
        ITypeDescriptorContext? context = null)
    {
        return Create(id, displayName, get, set).WithConverter<T>(converter, allowsNull, context);
    }

    /// <summary>Applies an explicit converter to the value editor, preserving the entry's accessors, validation, and children.</summary>
    public PropertyEntry WithConverter<T>(TypeConverter converter, bool allowsNull = false, ITypeDescriptorContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(converter);
        allowsNull = this.CheckConversionType<T>(allowsNull);
        if (this._targets is not null)
        {
            foreach (var target in this._targets)
            {
                target.WithConverter<T>(converter, allowsNull, context);
            }
        }

        string Format(T value)
        {
            if (value is null)
            {
                return string.Empty;
            }

            try
            {
                if (converter.CanConvertTo(context, typeof(string))
                    && converter.ConvertTo(context, CultureInfo.CurrentCulture, value, typeof(string)) is string text)
                {
                    return text;
                }
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
            }

            return Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty;
        }

        bool Parse(string text, out T result)
        {
            result = default!;
            try
            {
                var converted = converter.ConvertFrom(context, CultureInfo.CurrentCulture, text);
                if (converted is null)
                {
                    return allowsNull;
                }

                if (converted is not T typed)
                {
                    return false;
                }

                result = typed;
                return true;
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                return false;
            }
        }

        List<PropertyChoice>? choices = null;
        var canEditText = false;
        if (this.HasValueWriter)
        {
            try
            {
                if (converter.GetStandardValuesSupported(context) && converter.GetStandardValuesExclusive(context))
                {
                    choices = [];
                    if (allowsNull)
                    {
                        choices.Add(new PropertyChoice(null, "Not set") { ResourceKey = "NotSet" });
                    }

                    if (converter.GetStandardValues(context) is { } values)
                    {
                        foreach (var value in values)
                        {
                            if (value is T item)
                            {
                                choices.Add(new PropertyChoice(item, Format(item)));
                            }
                        }
                    }
                }
                else
                {
                    canEditText = converter.CanConvertFrom(context, typeof(string)) && converter.CanConvertTo(context, typeof(string));
                }
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                choices = null;
            }
        }

        return this.SetValueConversion<T>(Format, canEditText ? Parse : null, allowsNull, choices);
    }

    /// <summary>Edits the entry as text using typed callbacks, preserving its validation and child editors.</summary>
    public PropertyEntry WithTextConversion<T>(Func<T, string> format, PropertyParser<T> parse, bool allowsNull = false)
    {
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(parse);
        allowsNull = this.CheckConversionType<T>(allowsNull);
        if (this._targets is not null)
        {
            foreach (var target in this._targets)
            {
                target.WithTextConversion(format, parse, allowsNull);
            }
        }

        return this.SetValueConversion(format, parse, allowsNull);
    }

    private PropertyEntry SetValueConversion<T>(
        Func<T, string> format,
        PropertyParser<T>? parse,
        bool allowsNull,
        List<PropertyChoice>? choices = null)
    {
        this.AllowsNull = allowsNull;
        this.Choices = choices is null ? [] : choices.AsReadOnly();
        this._format = value => value is null ? string.Empty : format((T)value);
        this._parse = parse is null
            ? null
            : text =>
            {
                if (allowsNull && text.Length == 0)
                {
                    return (true, null);
                }

                return parse(text, out var value) ? (true, value) : (false, null);
            };
        this._editorValidation = value => value is null && !allowsNull ? new EditError("A value is required.", "ValueRequired") : null;
        if (this.Choices.Count > 0)
        {
            this.EditorKind = PropertyEditorKind.Choice;
            this._editorValidation = value => this.Choices.Any(choice => Equals(choice.Value, value))
                ? null
                : EditError.InvalidChoice;
            this._format = value =>
                this.Choices.FirstOrDefault(choice => Equals(choice.Value, value))?.DisplayName ?? value?.ToString() ?? string.Empty;
        }
        else
        {
            this.EditorKind = parse is not null && this.HasValueWriter ? PropertyEditorKind.Text : PropertyEditorKind.ReadOnly;
        }

        this.OnPropertyChanged(nameof(this.EditorKind));
        this.NotifyValueChanged();
        return this;
    }

    private bool CheckConversionType<T>(bool allowsNull)
    {
        if (typeof(T) != this.ValueType)
        {
            throw new ArgumentException($"The conversion type must match {this.ValueType}.");
        }

        if (allowsNull && default(T) is not null)
        {
            throw new ArgumentException("The value type cannot be null.", nameof(allowsNull));
        }

        return allowsNull || Nullable.GetUnderlyingType(typeof(T)) is not null;
    }
}
