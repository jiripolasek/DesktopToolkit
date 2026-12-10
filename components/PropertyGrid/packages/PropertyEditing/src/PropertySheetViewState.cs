// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.PropertyEditing;

/// <summary>Stores a property sheet's expansion, selection, filter text, and scroll position using stable IDs for categories and properties.</summary>
public sealed class PropertySheetViewState
{
    /// <summary>Gets saved expansion states keyed by category identifier.</summary>
    public Dictionary<string, bool> Categories { get; init; } = new(StringComparer.Ordinal);

    /// <summary>Gets saved expansion states keyed by category and property path.</summary>
    public Dictionary<string, bool> Properties { get; init; } = new(StringComparer.Ordinal);

    /// <summary>Gets or sets the identifier of the selected property's category.</summary>
    public string? SelectedCategoryId { get; set; }

    /// <summary>Gets or sets the path of the selected property.</summary>
    public string? SelectedPropertyId { get; set; }

    /// <summary>Gets or sets the saved filter text.</summary>
    public string FilterText { get; set; } = string.Empty;

    /// <summary>Gets or sets the saved vertical scroll offset.</summary>
    public double VerticalOffset { get; set; }

    /// <summary>Captures category and property expansion from the supplied sheet.</summary>
    public void CaptureExpansion(PropertySheet sheet)
    {
        this.Categories.Clear();
        this.Properties.Clear();
        foreach (var group in sheet.Groups)
        {
            this.Categories[group.Id] = group.IsExpanded;
            foreach (var entry in group.AllEntries)
            {
                if (entry.Children.Count != 0)
                {
                    this.Properties[Path(group.Id, entry.Id)] = entry.IsExpanded;
                }
            }
        }
    }

    /// <summary>Applies saved expansion to matching categories and properties.</summary>
    public void RestoreExpansion(PropertySheet sheet)
    {
        foreach (var group in sheet.Groups)
        {
            if (this.Categories.TryGetValue(group.Id, out var expanded))
            {
                group.IsExpanded = expanded;
            }

            foreach (var entry in group.AllEntries)
            {
                if (entry.Children.Count != 0 && this.Properties.TryGetValue(Path(group.Id, entry.Id), out expanded))
                {
                    entry.IsExpanded = expanded;
                }
            }
        }
    }

    private static string Path(string category, string property)
    {
        return category.Length + ":" + category + property;
    }
}
