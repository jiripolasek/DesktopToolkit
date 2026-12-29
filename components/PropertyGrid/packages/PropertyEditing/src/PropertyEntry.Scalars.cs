// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using System.Numerics;

namespace JPSoftworks.DesktopToolkit.PropertyEditing;

public sealed partial class PropertyEntry
{
    private INumericSettings? _numericSettings;

    /// <summary>Creates a choice of true, false, or an explicit null.</summary>
    public static PropertyEntry NullableToggle(string id, string displayName, Func<bool?> get, Action<bool?>? set = null)
    {
        return NullableChoice(
            id, displayName, get, set,
            [new PropertyChoice(true, "True") { ResourceKey = "True" }, new PropertyChoice(false, "False") { ResourceKey = "False" }]);
    }

    private static PropertyEntry NullableChoice<T>(
        string id,
        string displayName,
        Func<T?> get,
        Action<T?>? set,
        IEnumerable<PropertyChoice> choices)
        where T : struct
    {
        var options = choices.Prepend(new PropertyChoice(null, "Not set") { ResourceKey = "NotSet" }).ToArray();
        var entry = CreateChoice(id, displayName, get, set, options);
        entry.AllowsNull = true;
        return entry;
    }

    /// <summary>Edits and steps a number in its original CLR type.</summary>
    public static PropertyEntry Numeric<T>(
        string id,
        string displayName,
        Func<T> get,
        Action<T>? set = null,
        T? minimum = null,
        T? maximum = null,
        T? step = null)
        where T : struct, INumber<T>
    {
        var settings = new NumericSettings<T>(minimum, maximum, step);
        var entry = CreateCore(
            id, displayName, get, set, PropertyEditorKind.Numeric, value => settings.Validate(value),
            parse: (string text, out T value) => T.TryParse(text, CultureInfo.CurrentCulture, out value));
        entry._numericSettings = settings;
        return entry;
    }

    /// <summary>Edits a nullable number in its original CLR type. An empty edit clears the value.</summary>
    public static PropertyEntry NullableNumeric<T>(
        string id,
        string displayName,
        Func<T?> get,
        Action<T?>? set = null,
        T? minimum = null,
        T? maximum = null,
        T? step = null)
        where T : struct, INumber<T>
    {
        var settings = new NumericSettings<T>(minimum, maximum, step);
        var entry = CreateCore(id, displayName, get, set, PropertyEditorKind.Numeric, settings.Validate, parse: Parse);
        entry.AllowsNull = true;
        entry._numericSettings = settings;
        return entry;

        static bool Parse(string text, out T? value)
        {
            value = null;
            if (string.IsNullOrWhiteSpace(text))
            {
                return true;
            }

            if (!T.TryParse(text, CultureInfo.CurrentCulture, out var number))
            {
                return false;
            }

            value = number;
            return true;
        }
    }

    /// <summary>Steps each selected value independently. The first step from null selects the in-range value nearest zero.</summary>
    public bool TryStepNumber(bool increase)
    {
        if (this.IsReadOnly || !this.IsEnabled)
        {
            return this.Reject(EditError.CannotEdit);
        }

        if (this._numericSettings is null)
        {
            return this.Reject(new EditError("This property does not support numeric steps.", "StepUnsupported"));
        }

        try
        {
            if (this._targets is not null)
            {
                return this.WriteTargets(target => target._numericSettings!.Next(target.Value, increase));
            }

            this.Refresh();
            return this.TrySetValue(this._numericSettings.Next(this.Value, increase));
        }
        catch (OverflowException)
        {
            return this.Reject(new EditError("This step exceeds the range of the numeric type.", "StepOutOfRange"));
        }
    }

    private static bool TryCombineNumericSettings(PropertyEntry[] targets, out INumericSettings? settings)
    {
        settings = targets[0]._numericSettings;
        if (settings is null)
        {
            return targets[0].EditorKind != PropertyEditorKind.Numeric || targets.All(target => target._numericSettings is null);
        }

        settings = settings.Intersect(targets);
        return settings is not null;
    }

    private interface INumericSettings
    {
        INumericSettings? Intersect(PropertyEntry[] targets);

        object Next(object? current, bool increase);
    }

    private sealed class NumericSettings<T> : INumericSettings
        where T : struct, INumber<T>
    {
        private readonly T? _minimum;
        private readonly T? _maximum;
        private readonly T _step;

        public NumericSettings(T? minimum, T? maximum, T? step)
        {
            if (minimum is T min && (!T.IsFinite(min) || maximum is T upper && min > upper))
            {
                throw new ArgumentOutOfRangeException(nameof(minimum));
            }

            if (maximum is T max && !T.IsFinite(max))
            {
                throw new ArgumentOutOfRangeException(nameof(maximum));
            }

            this._minimum = minimum;
            this._maximum = maximum;
            this._step = step ?? T.One;
            if (!T.IsFinite(this._step) || this._step <= T.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(step));
            }
        }

        public INumericSettings? Intersect(PropertyEntry[] targets)
        {
            var minimum = this._minimum;
            var maximum = this._maximum;
            foreach (var target in targets)
            {
                if (target._numericSettings is not NumericSettings<T> range)
                {
                    return null;
                }

                if (range._minimum is T lower && (!minimum.HasValue || lower > minimum.Value))
                {
                    minimum = lower;
                }

                if (range._maximum is T upper && (!maximum.HasValue || upper < maximum.Value))
                {
                    maximum = upper;
                }
            }

            if (minimum is T min && maximum is T max && min > max)
            {
                return null;
            }

            return new NumericSettings<T>(minimum, maximum, this._step);
        }

        public object Next(object? current, bool increase)
        {
            if (current is T number)
            {
                return increase ? checked(number + this._step) : checked(number - this._step);
            }

            if (this._minimum is T min && min > T.Zero)
            {
                return min;
            }

            if (this._maximum is T max && max < T.Zero)
            {
                return max;
            }

            return T.Zero;
        }

        public EditError? Validate(T? value)
        {
            if (value is not T number)
            {
                return null;
            }

            if (!T.IsFinite(number))
            {
                return new EditError("Enter a finite number.", "FiniteNumberRequired");
            }

            if (this._minimum is T min && number < min)
            {
                return new EditError($"Enter a number greater than or equal to {min}.", "NumberMinimum", min);
            }

            if (this._maximum is T max && number > max)
            {
                return new EditError($"Enter a number less than or equal to {max}.", "NumberMaximum", max);
            }

            return null;
        }
    }
}
