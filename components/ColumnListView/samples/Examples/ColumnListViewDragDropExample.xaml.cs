// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class ColumnListViewDragDropExample : Page
{
    private const string ProjectNames = "ColumnListView.ReviewProjects";
    private readonly ObservableCollection<object> _selection = [];

    public ColumnListViewDragDropExample()
    {
        this.InitializeComponent();
        this.Projects.FindColumn("team")!.CellText = item => (item as ReviewProject)?.Team;
        this.Projects.ItemAutomationName = item => (item as ReviewProject)?.Name;
        this.Projects.SelectedItems = this._selection;
        this._selection.CollectionChanged += (_, _) => this.UseSelection.IsEnabled = this._selection.Count > 0;
        this.Projects.ItemsSource = new ReviewProject[]
        {
            new("Atlas", "Design"),
            new("Beacon", "Engineering"),
            new("Compass", "Operations"),
            new("Drift", "Design"),
            new("Ember", "Engineering"),
        };
        this.SetGroup(null);
    }

    public FrameworkElement TakeSampleControls()
    {
        this.SampleLayout.Children.Remove(this.SampleActions);
        return this.SampleActions;
    }

    private static string Names(IEnumerable<object> items) =>
        string.Join(", ", items.OfType<ReviewProject>().Select(project => project.Name));

    private void ProjectDragStarting(UIElement sender, DragStartingEventArgs args)
    {
        if (sender is not FrameworkElement { DataContext: ReviewProject project }
            || this.Projects.PrepareItemDrag(project) is not { Count: > 0 } items)
        {
            args.Cancel = true;
            return;
        }

        args.AllowedOperations = DataPackageOperation.Copy;
        args.Data.Properties[ProjectNames] = Names(items);
    }

    private void ReviewDragOver(object sender, DragEventArgs args)
    {
        if (args.DataView.Properties.ContainsKey(ProjectNames))
        {
            args.AcceptedOperation = DataPackageOperation.Copy;
            args.DragUIOverride.Caption = "Set review group";
        }
    }

    private void ReviewDrop(object sender, DragEventArgs args)
    {
        if (args.DataView.Properties.TryGetValue(ProjectNames, out var value) && value is string names)
        {
            args.AcceptedOperation = DataPackageOperation.Copy;
            this.SetGroup(names);
        }
    }

    private void UseSelectionClick(object sender, RoutedEventArgs args) => this.SetGroup(Names(this._selection));

    private void ClearGroupClick(object sender, RoutedEventArgs args) => this.SetGroup(null);

    private void SetGroup(string? names)
    {
        this.GroupMembers.Text = names ?? "Drop projects here";
        this.ClearGroup.IsEnabled = names is not null;
    }
}

public sealed record ReviewProject(string Name, string Team);
