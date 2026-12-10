// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;

namespace JPSoftworks.DesktopToolkit.PropertyEditing;

public sealed partial class PropertyEntry
{
    /// <summary>Edits Vector3 components through one validated write to the parent value.</summary>
    public static PropertyEntry Vector(
        string id,
        string displayName,
        Func<Vector3> get,
        Action<Vector3>? set = null,
        Func<Vector3, string?>? validate = null)
    {
        var entry = Create(id, displayName, get, set, validate: validate);
        entry.Children = Array.AsReadOnly(
            new[]
            {
                entry.Component("X", value => value.X, (value, x) => value with { X = x }),
                entry.Component("Y", value => value.Y, (value, y) => value with { Y = y }),
                entry.Component("Z", value => value.Z, (value, z) => value with { Z = z }),
            });
        return entry;
    }

    private PropertyEntry Component(string name, Func<Vector3, float> read, Func<Vector3, float, Vector3> replace)
    {
        var child = Number(name, name, () => read((Vector3)this.Value!), minimum: float.MinValue, maximum: float.MaxValue);
        child.Parent = this;
        child._componentOwner = this;
        child._replaceComponent = component => replace((Vector3)this.Value!, (float)(double)component!);
        child._writeComponent = component => this.TrySetValue(child._replaceComponent(component));
        return child;
    }
}
