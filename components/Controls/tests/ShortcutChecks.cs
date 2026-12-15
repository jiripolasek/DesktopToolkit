// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.System;

namespace PackageConsumer;

public partial class App
{
    [WinRT.DynamicWindowsRuntimeCast(typeof(Button))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Panel))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private async Task VerifyShortcutsAsync()
    {
        var shortcut = new KeyboardShortcut(VirtualKey.K, VirtualKeyModifiers.Control);
        var editor = new ShortcutEditor { Shortcut = shortcut };
        var presenter = new ShortcutPresenter { Shortcut = shortcut };
        this._window.Content = new StackPanel { Children = { editor, presenter } };
        var button = (Button)await WaitFor(editor, "PART_EditButton");
        var preview = (ShortcutPresenter)await WaitFor(editor, "AssignedPreview");
        var keys = (Panel)await WaitFor(presenter, "PART_Keys");
        var subtle = (Style)this.Resources["SubtleButtonStyle"];
        var accent = (Style)this.Resources["AccentButtonStyle"];
        if (button.Style != subtle || preview.Shortcut != shortcut || keys.Children.Count != 2
            || !Equals(((KeyVisual)keys.Children[1]).Content, VirtualKey.K))
            throw new InvalidOperationException("The default edit button style or shortcut preview did not load.");

        editor.EditButtonStyle = accent;
        editor.Shortcut = new KeyboardShortcut(VirtualKey.P, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift);
        if (button.Style != accent || preview.Shortcut != editor.Shortcut
            || Find(preview, "PART_Keys") is not Panel { Children.Count: 3 })
            throw new InvalidOperationException("The edit button or assigned shortcut did not update.");

        editor.ClearValue(ShortcutEditor.EditButtonStyleProperty);
        if (button.Style != subtle)
            throw new InvalidOperationException("Clearing the edit button style did not restore SubtleButtonStyle.");
        Console.WriteLine("PASS Shortcut template bindings");
    }
}
