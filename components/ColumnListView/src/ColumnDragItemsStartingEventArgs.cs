// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Windows.ApplicationModel.DataTransfer;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Provides the rows and data package for a <see cref="ColumnListView.DragItemsStarting" /> event.</summary>
public sealed class ColumnDragItemsStartingEventArgs : EventArgs
{
    internal ColumnDragItemsStartingEventArgs(IReadOnlyList<object> items, DataPackage data, DataPackageOperation allowedOperations)
    {
        this.Items = items;
        this.Data = data;
        this.AllowedOperations = allowedOperations;
    }

    /// <summary>Gets a snapshot of the items being dragged.</summary>
    public IReadOnlyList<object> Items { get; }

    /// <summary>Gets the data package to populate for the drop target.</summary>
    public DataPackage Data { get; }

    /// <summary>Gets or sets the operations the drop target can perform.</summary>
    public DataPackageOperation AllowedOperations { get; set; }

    /// <summary>Gets or sets whether to cancel the drag.</summary>
    public bool Cancel { get; set; }
}
