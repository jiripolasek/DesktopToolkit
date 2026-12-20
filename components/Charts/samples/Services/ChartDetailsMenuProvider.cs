// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using JPSoftworks.DesktopToolkit.Controls.Demo.Controls;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.ApplicationModel.DataTransfer;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Services;

internal sealed class ChartDetailsMenuProvider(Func<HierarchyChartNode, Action?>? getOpenFolder = null) : IChartContextMenuProvider
{
    public static ChartDetailsMenuProvider Instance { get; } = new();

    public FlyoutBase CreateFlyout(ChartContextMenuRequest request)
    {
        var menu = new MenuFlyout();
        if (request.Points is [{ Kind: ChartDataPointKind.HierarchyNode, Context.Item: HierarchyChartNode node }])
        {
            if ((node.Children.Count > 0 || node.IsDeferred) && getOpenFolder?.Invoke(node) is { } openFolder)
            {
                var open = new MenuFlyoutItem { Text = ChartStrings.Get("OpenFolder") };
                open.Click += (_, _) => openFolder();
                menu.Items.Add(open);
            }

            AddCopyItem(ChartStrings.Get("CopyFolder"), node.Label);
        }

        AddCopyItem(ChartStrings.Get("CopyDetails"), request.Description);
        return menu;

        void AddCopyItem(string label, string text)
        {
            var item = new MenuFlyoutItem { Text = label };
            item.Click += (_, _) =>
            {
                var data = new DataPackage();
                data.SetText(text);
                Clipboard.SetContent(data);
            };
            menu.Items.Add(item);
        }
    }
}
