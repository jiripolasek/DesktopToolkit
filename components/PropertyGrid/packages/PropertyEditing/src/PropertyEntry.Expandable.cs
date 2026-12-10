// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;

namespace JPSoftworks.DesktopToolkit.PropertyEditing;

public sealed partial class PropertyEntry
{
    /// <summary>Describes a reference object with a summary and independently editable child properties.</summary>
    public static PropertyEntry Expandable<T>(
        string id,
        string displayName,
        Func<T> get,
        IEnumerable<PropertyEntry> children,
        Func<T, string>? format = null)
        where T : class
    {
        return AttachChildren(Create(id, displayName, get, format: format), children);
    }

    /// <summary>Edits a whole parent value as text and exposes its child properties.</summary>
    public static PropertyEntry Expandable<T>(
        string id,
        string displayName,
        Func<T> get,
        Action<T>? set,
        IEnumerable<PropertyEntry> children,
        Func<T, string> format,
        PropertyParser<T> parse,
        Func<T, string?>? validate = null,
        bool allowsNull = false)
    {
        var parent = Create(id, displayName, get, set, validate: validate).WithTextConversion(format, parse, allowsNull);
        return AttachChildren(parent, children);
    }

    /// <summary>Uses an explicit converter for the parent editor while retaining the supplied child properties.</summary>
    public static PropertyEntry Expandable<T>(
        string id,
        string displayName,
        Func<T> get,
        Action<T>? set,
        IEnumerable<PropertyEntry> children,
        TypeConverter converter,
        bool allowsNull = false,
        ITypeDescriptorContext? context = null)
    {
        var parent = Converted(id, displayName, get, set, converter, allowsNull, context);
        return AttachChildren(parent, children);
    }

    private static PropertyEntry AttachChildren(PropertyEntry parent, IEnumerable<PropertyEntry> children)
    {
        ArgumentNullException.ThrowIfNull(children);
        var entries = children.ToArray();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var child in entries)
        {
            if (child is null || child.Parent is not null || !ids.Add(child._id))
            {
                throw new ArgumentException("Each child must be unattached and have a unique ID within its parent.", nameof(children));
            }
        }

        parent.Children = Array.AsReadOnly(entries);
        foreach (var child in entries)
        {
            child.Parent = parent;
        }

        return parent;
    }

    internal IEnumerable<PropertyEntry> SelfAndDescendants()
    {
        yield return this;
        foreach (var child in this.Children)
        {
            foreach (var entry in child.SelfAndDescendants())
            {
                yield return entry;
            }
        }
    }
}
