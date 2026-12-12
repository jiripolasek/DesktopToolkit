// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class MarkdownLinkActionsExample : Page
{
    public MarkdownLinkActionsExample()
    {
        this.InitializeComponent();
        this.Viewer.Configuration = new MarkdownConfiguration
        {
            ShowLinkUnderlinesAtRest = this.UnderlineVisibility.IsOn,
            LinkStylePatterns = (MarkdownLinkStylePattern[])
            [
                new("regedit2:*", new() { Underline = MarkdownLinkUnderline.Dashed, HoverUnderline = MarkdownLinkUnderline.Solid }),
            ],
            LinkIcons = new Dictionary<string, MarkdownLinkIcon>
            {
                ["regedit2:"] = new("\uE713"),
                ["https:"] = new("\uE8A7")
                {
                    Placement = MarkdownLinkIconPlacement.AfterLabel,
                    FontScale = 0.6,
                    ForegroundResourceKey = "SecondaryLinkIconForeground",
                },
                ["https://www.nuget.org/packages/"] = MarkdownLinkIcon.FromImage(
                    "https://raw.githubusercontent.com/CommunityToolkit/WindowsCommunityToolkit/main/build/nuget.png")
                    with { Placement = MarkdownLinkIconPlacement.AfterLabel },
                ["https://www.w3.org/Graphics/SVG/"] = MarkdownLinkIcon.FromImage(
                    "https://upload.wikimedia.org/wikipedia/commons/0/02/SVG_logo.svg")
                    with { Placement = MarkdownLinkIconPlacement.AfterLabel },
            },
            OpenImageAsync = MarkdownToolkitExample.OpenSampleImage,
            HandleLink = this.PreviewRegistryKey,
            AddLinkContextMenuItems = this.AddRegistryActions,
        };
        this.Viewer.Text = """
            Preferences are stored under [Contoso settings](regedit2://HKCU/Software/Contoso/My%20App?view=64).

            The [Desktop Toolkit documentation](https://desktoptoolkit.jiripolasek.com/) covers Markdown viewer setup.

            The [NuGet package](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.Markdown) uses a bitmap icon.
            The [SVG format](https://www.w3.org/Graphics/SVG/) uses an SVG icon.
            """;
    }

    private void OnUnderlineVisibilityChanged(object sender, RoutedEventArgs args)
    {
        if (this.Viewer?.Configuration is { } configuration)
        {
            configuration.ShowLinkUnderlinesAtRest = ((ToggleSwitch)sender).IsOn;
        }
    }

    private bool PreviewRegistryKey(MarkdownResourceRequest request)
    {
        if (GetRegistryPath(request.ResolvedUri) is not { } path)
        {
            return false;
        }

        this.ShowStatus($"Registry key\n{path}");
        return true;
    }

    private void AddRegistryActions(MarkdownResourceRequest request, string _, IList<MenuFlyoutItemBase> items)
    {
        if (GetRegistryPath(request.ResolvedUri) is not { } path)
        {
            return;
        }

        var copyPath = new MenuFlyoutItem { Text = "Copy registry path", Icon = new SymbolIcon(Symbol.Copy) };
        copyPath.Click += (_, _) => this.CopyRegistryPath(path);
        items.Add(copyPath);
    }

    private void CopyRegistryPath(string path)
    {
        var data = new DataPackage();
        data.SetText(path);
        try
        {
            Clipboard.SetContent(data);
            this.ShowStatus($"Copied registry path\n{path}");
        }
        catch (COMException)
        {
            this.ShowStatus("Could not copy the registry path.");
        }
    }

    private void ShowStatus(string text)
    {
        this.Status.Text = text;
        this.Status.Visibility = Visibility.Visible;
    }

    private static string? GetRegistryPath(Uri? destination)
    {
        return destination is { Scheme: "regedit2", Host: "hkcu" } key
            ? "HKEY_CURRENT_USER" + Uri.UnescapeDataString(key.AbsolutePath).Replace('/', '\\')
            : null;
    }
}
