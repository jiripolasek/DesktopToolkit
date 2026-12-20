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
    private const string PersonAddress = "person:maya";
    private const string LogoAddress = "https://upload.wikimedia.org/wikipedia/commons/0/02/SVG_logo.svg";

    public MarkdownLinkActionsExample()
    {
        this.InitializeComponent();
        var person = new MarkdownInlineTokenStyle
        {
            Icon = new MarkdownLinkIcon("\uE77B") { FontScale = .9 },
            BackgroundResourceKey = "PersonBackground",
            HoverBackgroundResourceKey = "PersonHoverBackground",
            Foreground = Microsoft.UI.Colors.White,
            CornerRadius = 12,
            Padding = new Thickness(8, 2, 8, 2),
            BorderThickness = 0,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        };
        this.Viewer.Configuration = new MarkdownConfiguration
        {
            ShowLinkUnderlinesAtRest = this.UnderlineVisibility.IsOn,
            InlineTokens = new Dictionary<string, MarkdownInlineToken>
            {
                ["registry:contoso"] = new("Contoso settings") { Glyph = "\uE713", Target = "regedit2://HKCU/Software/Contoso" },
                ["status:ready"] = new("Ready") { Glyph = "\uE73E", ToolTip = "The registry check passed" },
            },
            LinkTokenPatterns = (MarkdownLinkTokenPattern[])
            [
                MarkdownLinkTokenPattern.FromCallback(
                    "person:*",
                    (request, label) => request.Address == PersonAddress
                        ? new MarkdownInlineToken(label)
                        {
                            Style = person,
                            ToolTip = "View Maya Chen's profile",
                            AutomationDescription = "Product designer at Contoso. Opens a profile preview.",
                        }
                        : null),
                new(
                    "asset:*",
                    new MarkdownInlineTokenStyle
                    {
                        Icon = MarkdownLinkIcon.FromImage(LogoAddress) with { FontScale = 1 }, ToolTip = "Show image details",
                    }),
            ],
            LinkStylePatterns = (MarkdownLinkStylePattern[])
            [
                new(
                    "regedit2:*",
                    new()
                    {
                        Underline = MarkdownLinkUnderline.Dashed,
                        HoverUnderline = MarkdownLinkUnderline.Solid,
                        ForegroundResourceKey = "RegistryForeground",
                        HoverForegroundResourceKey = "RegistryForeground",
                        HoverBackgroundResourceKey = "RegistryHoverBackground",
                        ToolTip = "Preview the registry path",
                    }),
            ],
            LinkIcons = new Dictionary<string, MarkdownLinkIcon>
            {
                ["regedit2:"] = new("\uE713"),
                ["https:"]
                    = new("\uE8A7")
                    {
                        Placement = MarkdownLinkIconPlacement.AfterLabel,
                        FontScale = 0.6,
                        ForegroundResourceKey = "SecondaryLinkIconForeground",
                    },
                ["https://www.nuget.org/packages/"]
                    = MarkdownLinkIcon.FromImage(
                            "https://raw.githubusercontent.com/CommunityToolkit/WindowsCommunityToolkit/main/build/nuget.png") with
                        {
                            Placement = MarkdownLinkIconPlacement.AfterLabel
                        },
                ["https://www.w3.org/Graphics/SVG/"]
                    = MarkdownLinkIcon.FromImage(LogoAddress) with { Placement = MarkdownLinkIconPlacement.AfterLabel },
            },
            OpenImageAsync = MarkdownToolkitExample.OpenSampleImage,
            HandleLink = this.PreviewLink,
            AddLinkContextMenuItems = this.AddRegistryActions,
            AddTokenContextMenuItems = this.AddTokenActions,
        };
        this.Viewer.Configuration.TokenInvoked += this.OnTokenInvoked;
        this.Viewer.Text = """
                           Preferences are stored under [Contoso settings](regedit2://HKCU/Software/Contoso/My%20App?view=64).

                           The [Desktop Toolkit documentation](https://desktoptoolkit.jiripolasek.com/) covers Markdown viewer setup.

                           The [NuGet package](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.Markdown) uses a bitmap icon.
                           The [SVG format](https://www.w3.org/Graphics/SVG/) uses an SVG icon.

                           Last check for {{registry:contoso}} returned {{status:ready}}.

                           Review assigned to [Maya Chen](person:maya) for [Logo.svg](asset:logo).
                           """;
    }

    private void OnUnderlineVisibilityChanged(object sender, RoutedEventArgs args)
    {
        if (this.Viewer?.Configuration is { } configuration)
        {
            configuration.ShowLinkUnderlinesAtRest = ((ToggleSwitch)sender).IsOn;
        }
    }

    private void OnTokenInvoked(object? sender, MarkdownTokenInvokedEventArgs args)
    {
        if (args.Context.Id == PersonAddress)
        {
            this.ShowProfile();
            args.Handled = true;
        }
        else if (args.Context.Id == "asset:logo")
        {
            this.ShowStatus("Logo.svg\nScalable vector graphic from the sample documents");
            args.Handled = true;
        }
    }

    private void AddTokenActions(MarkdownTokenContext context, IList<MenuFlyoutItemBase> items)
    {
        if (context.Id == PersonAddress)
        {
            var profile = new MenuFlyoutItem { Text = "View profile", Icon = new SymbolIcon(Symbol.Contact) };
            profile.Click += (_, _) => this.ShowProfile();
            items.Add(profile);
        }
    }

    private void ShowProfile()
    {
        this.ShowStatus("Maya Chen\nProduct designer at Contoso");
    }

    private bool PreviewLink(MarkdownResourceRequest request)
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
