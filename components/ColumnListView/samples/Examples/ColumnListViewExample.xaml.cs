// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class ColumnListViewExample : Page
{
    private readonly ColumnListSampleItem[] _projects;

    public ColumnListViewExample()
    {
        this.InitializeComponent();
        string[] teams = ["Design", "Engineering", "Operations"];
        string[] statuses = ["Ready", "In progress", "Under review", "Planned"];
        this._projects = Enumerable.Range(1, 150)
            .Select(number => new ColumnListSampleItem(
                $"Project {number:000}", teams[number % teams.Length], statuses[number % statuses.Length], number * 37 % 180))
            .ToArray();

        this.Projects.FindColumn("name")!.CellText = item => (item as ColumnListSampleItem)?.Name;
        this.Projects.FindColumn("tasks")!.CellText = item => (item as ColumnListSampleItem)?.TaskCount.ToString(CultureInfo.CurrentCulture);
        this.Projects.FindColumn("status")!.CellText = item => (item as ColumnListSampleItem)?.Status;
        this.Projects.ItemAutomationName = item => (item as ColumnListSampleItem)?.Name;
        this.Projects.SelectedItems = new ObservableCollection<object>();
        this.Projects.ItemsSource = this._projects;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private void RowDensityChanged(object sender, RoutedEventArgs args)
    {
        var roomy = this.RoomierRows.IsChecked == true;
        this.Projects.ItemContainerStyle = roomy ? (Style)this.Resources["RoomyRowStyle"] : null;
        this.Projects.InlineEditorStyle = roomy ? (Style)this.Resources["RoomyEditorStyle"] : null;
    }

    private void ProjectSortRequested(object? sender, string columnId)
    {
        var descending = this.Projects.SortColumnId == columnId && !this.Projects.SortDescending;
        IOrderedEnumerable<ColumnListSampleItem> sorted;
        if (columnId == "tasks")
        {
            sorted = descending
                ? this._projects.OrderByDescending(item => item.TaskCount)
                : this._projects.OrderBy(item => item.TaskCount);
        }
        else
        {
            Func<ColumnListSampleItem, string> key = columnId switch
            {
                "team" => item => item.Team,
                "status" => item => item.Status,
                _ => item => item.Name,
            };
            sorted = descending
                ? this._projects.OrderByDescending(key, StringComparer.CurrentCultureIgnoreCase)
                : this._projects.OrderBy(key, StringComparer.CurrentCultureIgnoreCase);
        }

        this.Projects.ItemsSource = sorted.ToArray();
        this.Projects.SortColumnId = columnId;
        this.Projects.SortDescending = descending;
    }

    private void ProjectEditCommitting(object? sender, ColumnEditCommittingEventArgs args)
    {
        if (string.IsNullOrWhiteSpace(args.NewText))
        {
            args.Cancel = true;
            args.Error = "Enter a project name.";
            return;
        }

        ((ColumnListSampleItem)args.Item).Name = args.NewText.Trim();
    }
}

public sealed class ColumnListSampleItem(string name, string team, string status, int taskCount)
{
    public string Name { get; set; } = name;

    public string Team { get; } = team;

    public string Status { get; } = status;

    public int TaskCount { get; } = taskCount;
}
