// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class BreadcrumbAsyncExample : Page
{
    private readonly BreadcrumbItem _cloud = new("Cloud");
    private readonly BreadcrumbItem _projects = new("Projects");
    private readonly BreadcrumbItem _archive = new("Archive");
    private readonly BreadcrumbItem _offline = new("Offline");

    public BreadcrumbAsyncExample()
    {
        this.InitializeComponent();
        this.Trail.ItemsSource = new[] { this._cloud, this._projects };
        this.Trail.Strings = new()
        {
            LoadingLocations = "Loading folders...",
            NoLocations = "This folder is empty.",
            LocationsUnavailableFormat = "Cannot load folders. {0}",
        };
        this.Trail.ChildrenProvider = this.LoadFoldersAsync;
    }

    private async Task<IReadOnlyList<BreadcrumbItem>> LoadFoldersAsync(BreadcrumbItem? parent, CancellationToken token)
    {
        this.Status.Text = string.Empty;
        try
        {
            await Task.Delay(1200, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            this.Status.Text = $"Canceled loading {parent?.Label}.";
            throw;
        }

        if (parent == this._cloud)
        {
            return new[] { this._projects, this._archive, this._offline };
        }

        if (parent == this._offline)
        {
            throw new InvalidOperationException("The server is offline.");
        }

        if (parent == this._archive)
        {
            return Array.Empty<BreadcrumbItem>();
        }

        return new BreadcrumbItem[] { new("Website") { HasChildren = false }, new("Desktop") { HasChildren = false } };
    }

    private void Trail_ItemInvoked(object? sender, BreadcrumbItemInvokedEventArgs args)
    {
        if (this.Trail.ItemsSource is { } path && args.TrailIndex is int index)
        {
            var ancestors = path.Take(index + 1);
            this.Trail.ItemsSource = args.Source == BreadcrumbInvocationSource.Children
                ? ancestors.Append(args.Item).ToArray()
                : ancestors.ToArray();
        }
    }
}
