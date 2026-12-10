// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.PropertyEditing;

/// <summary>Creates a fresh, caller-owned sheet using typed accessors.</summary>
public interface IPropertySheetSource
{
    /// <summary>Creates a new sheet for this object. The caller owns the sheet.</summary>
    PropertySheet CreatePropertySheet();
}

/// <summary>Generates an AOT-compatible property sheet for a partial model.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class GeneratePropertySheetAttribute(params string[] propertyNames) : Attribute
{
    /// <summary>Gets the ordered property names requested for generation.</summary>
    public IReadOnlyList<string> PropertyNames { get; } = propertyNames;
}
