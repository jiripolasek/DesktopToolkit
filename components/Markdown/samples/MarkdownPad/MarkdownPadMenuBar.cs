// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.Generic;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownPad;

// Native AOT cannot cast WinRT menu vectors to ICollection<T> in the generated XAML loader.
[ContentProperty(Name = nameof(Menus))]
public sealed partial class MarkdownPadMenuBar : MenuBar
{
    public List<MarkdownPadMenu> Menus { get; } = [];

    internal void Populate()
    {
        foreach (var menu in this.Menus)
        {
            foreach (var item in menu.Entries)
            {
                menu.Items.Add(item);
            }

            this.Items.Add(menu);
        }
    }
}

[ContentProperty(Name = nameof(Entries))]
public sealed partial class MarkdownPadMenu : MenuBarItem
{
    public List<MenuFlyoutItemBase> Entries { get; } = [];
}
