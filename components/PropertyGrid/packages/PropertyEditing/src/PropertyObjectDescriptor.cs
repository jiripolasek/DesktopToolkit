// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.PropertyEditing;

/// <summary>Describes selected objects independently of their model classes.</summary>
public abstract class PropertyObjectDescriptor
{
    private protected PropertyObjectDescriptor() { }

    internal abstract Func<PropertySheet>? GetFactory(object instance);

    /// <summary>Creates a descriptor from a typed factory. Return a fresh sheet for each call.</summary>
    public static PropertyObjectDescriptor Create<T>(Func<T, PropertySheet> createSheet)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(createSheet);
        return new DelegateDescriptor<T>(createSheet);
    }

    private sealed class DelegateDescriptor<T>(Func<T, PropertySheet> createSheet) : PropertyObjectDescriptor<T>
        where T : class
    {
        protected override PropertySheet CreatePropertySheet(T instance)
        {
            return createSheet(instance);
        }
    }
}

/// <summary>Defines a reusable external descriptor for instances assignable to <typeparamref name="T"/>.</summary>
public abstract class PropertyObjectDescriptor<T> : PropertyObjectDescriptor
    where T : class
{
    /// <summary>Creates a fresh sheet whose accessors read and write the supplied instance.</summary>
    protected abstract PropertySheet CreatePropertySheet(T instance);

    internal sealed override Func<PropertySheet>? GetFactory(object instance)
    {
        return instance is T model
            ? () => this.CreatePropertySheet(model)
                    ?? throw new InvalidOperationException("An object descriptor must return a property sheet.")
            : null;
    }
}
