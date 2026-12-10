// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.PropertyEditing;

/// <summary>Declares a stable category key and its presentation for a generated sheet.</summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class PropertyCategoryAttribute(string id, string displayName) : Attribute
{
    /// <summary>Gets the stable category identifier.</summary>
    public string Id { get; } = id;

    /// <summary>Gets the category caption.</summary>
    public string DisplayName { get; } = displayName;

    /// <summary>Gets or sets the category sort order.</summary>
    public int Order { get; set; }

    /// <summary>Gets or sets whether the category starts expanded.</summary>
    public bool IsExpanded { get; set; } = true;

    /// <summary>Provides the public static string property named by DisplayName.</summary>
    public Type? ResourceType { get; set; }
}
