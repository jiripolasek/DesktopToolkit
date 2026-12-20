// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class BreadcrumbsExample : Page
{
    private const string IconOnly = "IconOnly";

    private readonly BreadcrumbItem[] _iconPath =
    [
        new("Workspace") { IconSource = CreateIcon("\uE80F") },
        new("Docs") { IconSource = CreateIcon("\uE8A5") },
        new("Navigation") { IconSource = CreateIcon("\uE8B7") },
        new("Examples") { IconSource = CreateIcon("\uE8C8") },
    ];

    private readonly BreadcrumbItem[] _textPath;
    private readonly BreadcrumbItem[] _mixedPath;

    public BreadcrumbsExample()
    {
        this._textPath = this._iconPath.Select(item => item with { IconSource = null }).ToArray();
        this._mixedPath =
        [
            this._iconPath[0] with { Value = IconOnly },
            this._textPath[1],
            .. this._iconPath.Skip(2),
        ];
        this.InitializeComponent();
        this.ShowPath(this._iconPath.Length);
    }

    private void Trail_ItemInvoked(object? sender, BreadcrumbItemInvokedEventArgs args)
    {
        if (args.TrailIndex is { } index)
        {
            this.ShowPath(index + 1);
        }

        this.Result.Text = $"Current location: {args.Item.Label}";
    }

    private void Reset_Click(object sender, RoutedEventArgs args)
    {
        this.ShowPath(this._iconPath.Length);
        this.Result.Text = string.Empty;
    }

    private void ShowPath(int length)
    {
        var items = this._iconPath[..length];
        this.IconTrail.ItemsSource = items;
        this.TextTrail.ItemsSource = this._textPath[..length];
        this.IconAndTextTrail.ItemsSource = items;
        this.MixedTrail.ItemsSource = this._mixedPath[..length];
    }

    public static Visibility GetIconVisibility(IconSource? icon)
    {
        return icon is null ? Visibility.Collapsed : Visibility.Visible;
    }

    public static Visibility GetLabelVisibility(object? presentation)
    {
        return presentation is IconOnly ? Visibility.Collapsed : Visibility.Visible;
    }

    private static FontIconSource CreateIcon(string glyph)
    {
        return new() { Glyph = glyph, FontSize = 16 };
    }
}
