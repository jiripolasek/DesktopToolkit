// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class BreadcrumbCustomFlyoutExample : Page
{
    private readonly BreadcrumbItem[] _workspaces =
    [
        new("Workspace") { Description = @"C:\Projects\Workspace" },
        new("Archive") { Description = @"D:\Projects\Archive" },
        new("Playground") { Description = @"C:\Samples\Playground" },
    ];

    private readonly HashSet<BreadcrumbItem> _pinned = [];

    public BreadcrumbCustomFlyoutExample()
    {
        this.InitializeComponent();
        this.Trail.ItemsSource = new[] { this._workspaces[0] };
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    private void Trail_MenuOpening(object? sender, BreadcrumbMenuOpeningEventArgs args)
    {
        if (args.Source != BreadcrumbInvocationSource.Root)
        {
            return;
        }

        var panel = new StackPanel { Spacing = 8, Width = 280 };
        panel.Children.Add(new TextBlock { Text = "Recent workspaces" });
        foreach (var workspace in this._workspaces.OrderByDescending(this._pinned.Contains))
        {
            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var open = new Button
            {
                Content = workspace,
                ContentTemplate = (DataTemplate)this.Resources["WorkspaceTemplate"],
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            AutomationProperties.SetName(open, workspace.Label);
            AutomationProperties.SetHelpText(open, workspace.Description);
            open.Click += (_, _) => args.TryInvokeItem(workspace);
            row.Children.Add(open);

            var pin = new ToggleButton
            {
                Content = new FontIcon { Glyph = "\uE718", FontSize = 14 },
                IsChecked = this._pinned.Contains(workspace),
            };
            AutomationProperties.SetName(pin, $"Pin {workspace.Label}");
            ToolTipService.SetToolTip(pin, "Show first when the picker opens");
            pin.Checked += (_, _) => this._pinned.Add(workspace);
            pin.Unchecked += (_, _) => this._pinned.Remove(workspace);
            Grid.SetColumn(pin, 1);
            row.Children.Add(pin);
            panel.Children.Add(row);
        }

        args.Flyout = new Flyout { Content = panel };
        AutomationProperties.SetName(args.Flyout, "Recent workspaces");
    }

    private void Trail_ItemInvoked(object? sender, BreadcrumbItemInvokedEventArgs args)
    {
        this.Trail.ItemsSource = new[] { args.Item };
    }
}
