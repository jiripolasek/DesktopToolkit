// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using WinRT;
using static JPSoftworks.DesktopToolkit.Controls.Testing.ControlTestTrace;

namespace JPSoftworks.DesktopToolkit.Controls.Dialogs.ControlTests;

public partial class App
{
    private static readonly VirtualKey[] ModifierKeys =
    [
        VirtualKey.Shift, VirtualKey.LeftShift, VirtualKey.RightShift,
        VirtualKey.Control, VirtualKey.LeftControl, VirtualKey.RightControl,
        VirtualKey.Menu, VirtualKey.LeftMenu, VirtualKey.RightMenu,
        VirtualKey.LeftWindows, VirtualKey.RightWindows
    ];

    private static async Task KeyboardModifiersAreIsolated(Grid root)
    {
        Begin();
        var first = new TextBox();
        var second = new TextBox();
        var dialog = new Dialog("Review", new StackPanel { Children = { first, second } }, "Save");
        var opened = NextOpen(dialog);
        var result = dialog.ShowAsync(root);
        await WaitForOpenAsync(opened, result);
        try
        {
            await UntilAsync(() => first.FocusState != FocusState.Unfocused);
            var saved = ReadKeyboardState();
            try
            {
                var held = (byte[])saved.Clone();
                held[(int)VirtualKey.Control] |= 0x80;
                Check(SetKeyboardState(held) != 0, "Could not simulate Ctrl on the test thread.");
                await PressAndWaitAsync(dialog, VirtualKey.Tab, second);
                Check(first.Text.Length == 0, "The posted Tab inherited Ctrl and inserted a tab.");
                Check((ReadKeyboardState()[(int)VirtualKey.Control] & 0x80) != 0, "The test did not restore Ctrl.");
            }
            finally
            {
                RestoreModifiers(saved);
            }
        }
        finally
        {
            dialog.Hide();
            await result.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    [DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    private static async Task ShortDialogKeyboard(Grid root, bool windowed)
    {
        Begin();
        var field = new TextBox();
        foreach (var content in new object?[] { "Short", null, field })
        {
            var dialog = new Dialog("Review", content, "Save");
            var opened = NextOpen(dialog);
            var result = windowed ? dialog.ShowWindowAsync(root) : dialog.ShowAsync(root);
            await WaitForOpenAsync(opened, result);
            try
            {
                var outer = (ScrollViewer)FindVisual(dialog, element => element.Name == "PART_LayoutViewport")!;
                var close = GetButton(dialog, "CloseButton");
                await UntilAsync(() => outer.ActualHeight > 0 && close.IsLoaded && outer.ScrollableHeight == 0);
                Check(!outer.IsTabStop, "The outer viewer took a tab stop even though the dialog fit.");
                Check(close.Focus(FocusState.Keyboard), "Could not focus the last button.");
                UIElement first = ReferenceEquals(content, field) ? field : GetButton(dialog, "PrimaryButton");
                await PressAndWaitAsync(dialog, VirtualKey.Tab, first);
            }
            finally
            {
                dialog.Hide();
                await result.WaitAsync(TimeSpan.FromSeconds(10));
            }
        }
    }

    [DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    private static async Task ScrollableBodyKeyboard(Grid root, bool windowed)
    {
        Begin();
        var text = string.Join("\n", Enumerable.Range(1, 100).Select(i => $"Line {i}"));
        var dialog = new Dialog("Review", text, "Save") { DialogWidth = 430, DialogHeight = 350 };
        var opened = NextOpen(dialog);
        var result = windowed ? dialog.ShowWindowAsync(root) : dialog.ShowAsync(root);
        await WaitForOpenAsync(opened, result);
        try
        {
            var body = (ScrollViewer)FindVisual(dialog, element => element.Name == "ContentScrollViewer")!;
            var primary = GetButton(dialog, "PrimaryButton");
            var close = GetButton(dialog, "CloseButton");
            await UntilAsync(() => body.ScrollableHeight > 0 && primary.FocusState != FocusState.Unfocused);
            await PressAndWaitAsync(dialog, VirtualKey.Tab, close);
            await PressAndWaitAsync(dialog, VirtualKey.Tab, body);
            await PressUntilAsync(dialog, VirtualKey.PageDown, () => body.VerticalOffset > 0);
            await PressAndWaitAsync(dialog, VirtualKey.F6, primary);
            await PressAndWaitAsync(dialog, VirtualKey.F6, body);
            await PressAndWaitAsync(dialog, VirtualKey.Tab, primary);
            dialog.Content = "Short";
            await UntilAsync(() => body.ScrollableHeight == 0 && !body.IsTabStop);
            dialog.Content = new TextBlock { Text = text };
            await UntilAsync(() => body.ScrollableHeight > 0 && body.IsTabStop);
            await PressAndWaitAsync(dialog, VirtualKey.F6, body);
        }
        finally
        {
            dialog.Hide();
            await result.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    [DynamicWindowsRuntimeCast(typeof(Button))]
    [DynamicWindowsRuntimeCast(typeof(TitleBar))]
    private static async Task DialogSectionKeyboard(Grid root, bool windowed)
    {
        Begin();
        var first = new TextBox();
        var second = new TextBox();
        var command = new TestHelpCommand();
        var dialog = new Dialog("Review", new StackPanel { Children = { first, second } }, "Save") { HelpButtonCommand = command };
        var opened = NextOpen(dialog);
        var result = windowed ? dialog.ShowWindowAsync(root) : dialog.ShowAsync(root);
        await WaitForOpenAsync(opened, result);
        try
        {
            var help = (Button)FindVisual(windowed ? dialog.XamlRoot.Content : dialog, element =>
                AutomationProperties.GetAutomationId(element) == "DialogHeaderHelpButton" && element.Visibility == Visibility.Visible)!;
            var primary = GetButton(dialog, "PrimaryButton");
            var close = GetButton(dialog, "CloseButton");
            await UntilAsync(() => first.FocusState != FocusState.Unfocused);
            await PressAndWaitAsync(dialog, VirtualKey.Tab, second);
            await PressAndWaitAsync(dialog, VirtualKey.Tab, primary);
            await PressAndWaitAsync(dialog, VirtualKey.Tab, close);
            await PressUntilAsync(dialog, VirtualKey.Tab, () => close.FocusState == FocusState.Unfocused);
            if (FocusManager.GetFocusedElement(dialog.XamlRoot) is TitleBar)
            {
                await PressAndWaitAsync(dialog, VirtualKey.Tab, help);
            }

            Check(help.FocusState == FocusState.Keyboard, "Tab skipped the dialog's Help button.");
            await PressUntilAsync(dialog, VirtualKey.Space, () => command.Requests.Count == 1);
            await PressAndWaitAsync(dialog, VirtualKey.F6, first);
            await PressAndWaitAsync(dialog, VirtualKey.F6, primary);
            await PressAndWaitAsync(dialog, VirtualKey.F6, help);
            await PressAndWaitAsync(dialog, VirtualKey.F6, primary, shift: true);
            await PressAndWaitAsync(dialog, VirtualKey.F6, first, shift: true);
            await PressAndWaitAsync(dialog, VirtualKey.F6, help, shift: true);
            await PressAndWaitAsync(dialog, VirtualKey.F6, first);
            var editorHandled = false;
            first.KeyDown += OnEditorKeyDown;
            await PressUntilAsync(dialog, VirtualKey.F6, () => editorHandled);
            Check(first.FocusState == FocusState.Keyboard, "The dialog moved focus after the editor handled F6.");
            first.KeyDown -= OnEditorKeyDown;
            command.SetEnabled(false);
            dialog.IsPrimaryButtonEnabled = false;
            await PressAndWaitAsync(dialog, VirtualKey.F6, close);
            await PressAndWaitAsync(dialog, VirtualKey.F6, first);

            void OnEditorKeyDown(object sender, KeyRoutedEventArgs args)
            {
                if (args.Key == VirtualKey.F6)
                {
                    editorHandled = true;
                    args.Handled = true;
                }
            }
        }
        finally
        {
            dialog.Hide();
            await result.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    private static async Task ReopenedDialogHandlesInput(Grid root)
    {
        Begin();
        var field = new TextBox();
        var command = new TestHelpCommand();
        var parameter = new object();
        var dialog = new Dialog("Rename", field, "Save")
        {
            ShowDismissButton = true,
            HelpButtonCommand = command,
            HelpButtonCommandParameter = parameter
        };
        for (var index = 0; index < 2; index++)
        {
            var opened = NextOpen(dialog);
            var result = dialog.ShowAsync(root);
            await WaitForOpenAsync(opened, result);
            try
            {
                var help = GetButton(dialog, "PART_HeaderHelpButton");
                Check(help.Command == command && help.CommandParameter == parameter, "The dialog lost its Help action.");
                await UntilAsync(() => field.FocusState != FocusState.Unfocused);
                await PressAndWaitAsync(dialog, VirtualKey.F6, GetButton(dialog, "PrimaryButton"));
                InvokeButton(dialog, "PART_DismissButton");
                Check(await result.WaitAsync(TimeSpan.FromSeconds(5)) == ContentDialogResult.None,
                    "The dismiss button did not cancel the dialog.");
                await UntilAsync(() => help.Command is null && help.CommandParameter is null);
            }
            finally
            {
                if (!result.IsCompleted)
                {
                    dialog.Hide();
                    await result.WaitAsync(TimeSpan.FromSeconds(5));
                }
            }
        }
    }

    private static async Task ModelessTitleKeyboard(Grid root)
    {
        Begin();
        var title = new Button { Content = "Details" };
        var dialog = new Dialog { Title = title, Content = "No matches" };
        var opened = NextOpen(dialog);
        var result = dialog.ShowWindowAsync(root, DialogWindowMode.Modeless);
        await WaitForOpenAsync(opened, result);
        try
        {
            var close = GetButton(dialog, "CloseButton");
            Check(close.Focus(FocusState.Keyboard), "Could not focus the modeless dialog's close button.");
            await PressAndWaitAsync(dialog, VirtualKey.F6, title);
            await PressAndWaitAsync(dialog, VirtualKey.F6, close);
            await PressAndWaitAsync(dialog, VirtualKey.F6, title, shift: true);
        }
        finally
        {
            dialog.Hide();
            await result.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    private static async Task PressAndWaitAsync(Dialog dialog, VirtualKey key, UIElement target, bool shift = false)
    {
        Record("key", $"{(shift ? "Shift+" : string.Empty)}{key} -> {target.GetType().Name}");

        // FocusState can change before the viewer is ready for the next key.
        var focused = false;
        target.GotFocus += OnGotFocus;
        try
        {
            await PressUntilAsync(dialog, key, () => focused && target.FocusState == FocusState.Keyboard, shift);
        }
        finally
        {
            target.GotFocus -= OnGotFocus;
        }

        void OnGotFocus(object sender, RoutedEventArgs args) => focused = true;
    }

    private static Task PressUntilAsync(Dialog dialog, VirtualKey key, Func<bool> condition, bool shift = false,
        [CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        return PressKeyAsync(dialog, key, () => UntilAsync(condition, expression), shift);
    }

    private static Task PressEscapeAsync(Dialog dialog, Task completion)
    {
        return PressKeyAsync(dialog, VirtualKey.Escape, () => completion.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    private static async Task PressKeyAsync(Dialog dialog, VirtualKey key, Func<Task> wait, bool shift = false)
    {
        var handle = Win32Interop.GetWindowFromWindowId(dialog.XamlRoot.ContentIslandEnvironment.AppWindowId);
        DialogWindowNative.Activate(handle);
        var focus = GetFocus();

        var root = dialog.IsWindowed ? dialog.XamlRoot.Content : dialog;
        KeyEventHandler preview = OnPreview;
        byte[]? saved = null;
        root.AddHandler(UIElement.PreviewKeyDownEvent, preview, true);
        try
        {
            // WinUI reads modifiers while processing the posted message, so keep them set through the wait.
            saved = SetModifiers(key, shift);
            if (key == VirtualKey.Escape)
            {
                Check(PostMessage(focus == 0 ? handle : focus, 0x0100, (nuint)key, 0x00010001) != 0,
                    "Escape could not be posted to the dialog.");
            }
            else
            {
                Check(focus != 0 && DialogWindowNative.IsActive(handle), "The test dialog has no keyboard focus.");
                Check(PostMessage(focus, 0x0100, (nuint)key, 1) != 0
                    && PostMessage(focus, 0x0101, (nuint)key, unchecked((nint)0xc0000001)) != 0, $"Could not send {key}.");
            }

            await wait();
        }
        finally
        {
            if (saved != null)
            {
                RestoreModifiers(saved);
            }

            root.RemoveHandler(UIElement.PreviewKeyDownEvent, preview);
        }

        void OnPreview(object sender, KeyRoutedEventArgs args)
        {
            if (args.Key == key && Enabled)
            {
                var state = new byte[256];
                Record("received", GetKeyboardState(state) != 0 ? $"{key} modifiers=[{Modifiers(state)}]" : $"{key} modifiers unavailable");
            }
        }
    }

    private static string Modifiers(byte[] state) => string.Join(", ", ModifierKeys.Where(k => (state[(int)k] & 0x80) != 0));

    private static byte[]? SetModifiers(VirtualKey key, bool shift)
    {
        var saved = ReadKeyboardState();
        var requested = (byte[])saved.Clone();
        foreach (var modifier in ModifierKeys)
        {
            requested[(int)modifier] &= 0x7f;
        }

        if (shift)
        {
            requested[(int)VirtualKey.Shift] |= 0x80;
        }

        Record("post", $"{key} inherited=[{Modifiers(saved)}] requested=[{Modifiers(requested)}]");
        if (requested.AsSpan().SequenceEqual(saved))
        {
            return null;
        }

        Check(SetKeyboardState(requested) != 0, "Could not set the test thread's keyboard modifiers.");
        return saved;
    }

    private static void RestoreModifiers(byte[] saved)
    {
        // Preserve unrelated key changes made while waiting for the UI.
        var current = ReadKeyboardState();
        foreach (var modifier in ModifierKeys)
        {
            current[(int)modifier] = saved[(int)modifier];
        }

        Check(SetKeyboardState(current) != 0, "Could not restore the test thread's keyboard modifiers.");
    }

    private static byte[] ReadKeyboardState()
    {
        var state = new byte[256];
        Check(GetKeyboardState(state) != 0, "Could not read the test thread's keyboard state.");
        return state;
    }

    [LibraryImport("user32.dll")]
    private static partial int GetKeyboardState([Out, MarshalAs(UnmanagedType.LPArray, SizeConst = 256)] byte[] state);

    [LibraryImport("user32.dll")]
    private static partial int SetKeyboardState([In, MarshalAs(UnmanagedType.LPArray, SizeConst = 256)] byte[] state);
}
