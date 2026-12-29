// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.CompilerServices;

namespace JPSoftworks.DesktopToolkit.PropertyEditing;

public sealed partial class PropertyEntry
{
    private Func<object, ulong>? _flagBits;
    private Func<ulong, object>? _flagValue;

    /// <summary>Creates an editor that can set or clear individual enum flags.</summary>
    public static PropertyEntry Flags<T>(
        string id,
        string displayName,
        Func<T> get,
        Action<T>? set = null,
        Func<T, string?>? validate = null)
        where T : struct, Enum
    {
        return ConfigureFlags<T>(Create(id, displayName, get, set, PropertyEditorKind.Flags, validate), false);
    }

    /// <summary>Creates a flags editor that also accepts a null value.</summary>
    public static PropertyEntry NullableFlags<T>(
        string id,
        string displayName,
        Func<T?> get,
        Action<T?>? set = null,
        Func<T?, string?>? validate = null)
        where T : struct, Enum
    {
        return ConfigureFlags<T>(Create(id, displayName, get, set, PropertyEditorKind.Flags, validate), true);
    }

    private static PropertyEntry ConfigureFlags<T>(PropertyEntry entry, bool allowsNull)
        where T : struct, Enum
    {
        entry.AllowsNull = allowsNull;
        entry._flagBits = static value => ReadFlagBits((T)value);
        entry._flagValue = static bits => MakeFlagValue<T>(bits);
        var values = Enum.GetValues<T>();
        var names = Enum.GetNames<T>();
        var choices = new List<PropertyChoice>();
        if (values.Length == 0 || ReadFlagBits(values[0]) != 0)
        {
            choices.Add(new(default(T), "None") { ResourceKey = "None" });
        }

        for (var i = 0; i < values.Length; i++)
        {
            if (i == 0 || !values[i].Equals(values[i - 1]))
            {
                choices.Add(new(values[i], names[i]));
            }
        }

        entry.Choices = choices.AsReadOnly();
        return entry;
    }

    /// <summary>Returns null if a flag is partially set or its state varies across the selection.</summary>
    public bool? GetFlagState(object flag)
    {
        if (this._flagBits is null || flag is null || !this._accepts(flag))
        {
            throw new ArgumentException("Supply a flag of this property's enum type.", nameof(flag));
        }

        var mask = this._flagBits(flag);

        bool? State(object? value)
        {
            if (value is null)
            {
                return false;
            }

            var bits = this._flagBits(value);
            if (mask == 0)
            {
                return bits == 0;
            }

            var included = bits & mask;
            if (included == 0)
            {
                return false;
            }

            return included == mask ? true : null;
        }

        if (this._targets is null)
        {
            return State(this.Value);
        }

        var first = State(this._targets[0].Value);
        return this._targets.All(target => State(target.Value) == first) ? first : null;
    }

    /// <summary>Edits a mask on each model independently. Selecting zero clears all bits.</summary>
    public bool TrySetFlag(object flag, bool isSet)
    {
        if (this._flagBits is null || this._flagValue is null || flag is null || !this._accepts(flag))
        {
            return this.Reject(new EditError("Choose a flag of this property's enum type.", "InvalidFlag"));
        }

        if (this.IsReadOnly || !this.IsEnabled)
        {
            return this.Reject(EditError.CannotEdit);
        }

        var mask = this._flagBits(flag);

        object? Apply(PropertyEntry target)
        {
            var value = target.Value;
            if (mask == 0)
            {
                return isSet ? flag : value;
            }

            if (value is null && !isSet)
            {
                return null;
            }

            var bits = value is null ? 0 : this._flagBits(value);
            return this._flagValue(isSet ? bits | mask : bits & ~mask);
        }

        if (this._targets is not null)
        {
            return this.WriteTargets(Apply);
        }

        this.Refresh();
        return this.TrySetValue(Apply(this));
    }

    // Read and write the exact underlying width, including negative and unsigned high-bit flags.
    private static ulong ReadFlagBits<T>(T value)
        where T : struct, Enum
    {
        return Unsafe.SizeOf<T>() switch
        {
            1 => Unsafe.BitCast<T, byte>(value),
            2 => Unsafe.BitCast<T, ushort>(value),
            4 => Unsafe.BitCast<T, uint>(value),
            _ => Unsafe.BitCast<T, ulong>(value)
        };
    }

    private static T MakeFlagValue<T>(ulong bits)
        where T : struct, Enum
    {
        return Unsafe.SizeOf<T>() switch
        {
            1 => Unsafe.BitCast<byte, T>((byte)bits),
            2 => Unsafe.BitCast<ushort, T>((ushort)bits),
            4 => Unsafe.BitCast<uint, T>((uint)bits),
            _ => Unsafe.BitCast<ulong, T>(bits)
        };
    }
}
