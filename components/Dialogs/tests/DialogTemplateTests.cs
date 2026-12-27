// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinRT;
using static JPSoftworks.DesktopToolkit.Controls.Testing.ControlTestTrace;

namespace JPSoftworks.DesktopToolkit.Controls.Dialogs.ControlTests;

public partial class App
{
    [DynamicWindowsRuntimeCast(typeof(Grid))]
    private static async Task InAppDialogStaysCentered(Grid root)
    {
        Begin();
        var host = new Grid { Margin = new Thickness(120, 60, 16, 16) };
        var inline = new Dialog("Create report preset", new TextBox(), "Create") { SelectAllOnOpen = true };
        host.Children.Add(inline);
        root.Children.Add(host);
        try
        {
            await UntilAsync(() => inline.IsLoaded);
            await CheckPosition(inline);
            inline.DialogWidth = 484;
            await CheckPosition(inline);
            await CheckPosition(new Dialog("Rename report", new TextBox(), "Rename") { DialogWidth = 400 });
            await CheckPosition(new Dialog("Find", new TextBox(), "Find") { MaxDialogWidth = 484, MaxDialogHeight = 350 });
        }
        finally
        {
            root.Children.Remove(host);
        }

        async Task CheckPosition(Dialog dialog)
        {
            var margin = dialog.ReadLocalValue(FrameworkElement.MarginProperty);
            var opened = NextOpen(dialog);
            var result = dialog.ShowAsync(host);
            await WaitForOpenAsync(opened, result);
            try
            {
                var child = VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot)
                    .Select(popup => popup.Child).Single(element => element == dialog || element is Grid { Name: "LayoutRoot" });
                var surface = FindVisual(child, element => element.Name == "BackgroundElement")!;
                var frames = 0;
                double drift = 0;
                CompositionTarget.Rendering += RecordPosition;
                try
                {
                    await UntilAsync(() => frames >= 2);
                    if (!double.IsNaN(dialog.DialogWidth))
                    {
                        var width = Math.Min(dialog.DialogWidth, root.ActualWidth - 32);
                        Check(Math.Abs(surface.ActualWidth - width) <= 1, "The popup did not apply the opening width.");
                    }

                    dialog.ShowError("Enter a name for the preset.");
                    frames = 0;
                    await UntilAsync(() => frames >= 2);
                    dialog.ShowError(null);
                    frames = 0;
                    await UntilAsync(() => frames >= 2);
                    Check(drift <= 1, $"The in-app dialog or its animation center moved {drift} DIPs off center.");
                }
                finally
                {
                    CompositionTarget.Rendering -= RecordPosition;
                }

                void RecordPosition(object? sender, object args)
                {
                    // The popup child is the animation pivot, even when the surface itself is centered.
                    drift = Math.Max(drift, Math.Max(Distance(child), Distance(surface)));
                    frames++;
                }
            }
            finally
            {
                dialog.Hide();
                await result.WaitAsync(TimeSpan.FromSeconds(10));
            }

            Check(Equals(margin, dialog.ReadLocalValue(FrameworkElement.MarginProperty)), "The popup left a margin on the dialog.");
        }

        double Distance(UIElement element)
        {
            var size = element.RenderSize;
            var center = element.TransformToVisual(root).TransformPoint(new Windows.Foundation.Point(size.Width / 2, size.Height / 2));
            return Math.Max(Math.Abs(center.X - root.ActualWidth / 2), Math.Abs(center.Y - root.ActualHeight / 2));
        }
    }

    // Run pre-Opened dismissal in isolation because older WinUI versions can retain the popup.
    private static async Task ImmediateReopen(Grid root, bool closeOnLoaded)
    {
        Begin();
        ContentDialog dialog = new Dialog("Find", new TextBox(), "Find") { XamlRoot = root.XamlRoot, DialogWidth = 400 };
        var opens = 0;
        var closes = 0;
        dialog.Loaded += (_, _) =>
        {
            if (closeOnLoaded)
            {
                Console.WriteLine($"Loaded before Opened: {closes == opens}");
                dialog.Hide();
            }
        };
        dialog.Opened += (_, _) =>
        {
            opens++;
            if (!closeOnLoaded)
            {
                dialog.Hide();
            }
        };
        dialog.Closed += (_, _) => closes++;
        for (var i = 1; i <= 5; i++)
        {
            var result = await dialog.ShowAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10));
            Check(result == ContentDialogResult.None && closes == i, "Immediate dismissal did not close the right popup.");
            Check(!dialog.IsLoaded && dialog.Parent is null && VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Count == 0,
                $"Popup retained after {i} closes. Loaded={dialog.IsLoaded}, parent={dialog.Parent?.GetType().Name}.");
        }
    }

    private static async Task DialogFocusOrder(Grid root, bool windowed)
    {
        Begin();
        foreach (var target in new[] { "First", "Second", "SecondaryButton", "PrimaryButton", "CloseButton" })
        {
            var first = new TextBox { Header = "First" };
            var second = new TextBox { Header = "Second", Text = "Selected" };
            var dialog = new Dialog
            {
                Title = "Edit",
                Content = target is "First" or "Second"
                    ? new StackPanel { Children = { new Button { IsEnabled = false }, first, second } } : new Border(),
                InitialFocusElement = target == "Second" ? second : null,
                SelectAllOnOpen = target == "Second",
                PrimaryButtonText = "Save",
                SecondaryButtonText = "More",
                IsPrimaryButtonEnabled = target != "CloseButton",
                IsSecondaryButtonEnabled = target is not ("PrimaryButton" or "CloseButton"),
                DefaultButton = target == "CloseButton" ? ContentDialogButton.None : ContentDialogButton.Secondary,
                ShowDismissButton = true,
                HelpButtonCommand = new TestHelpCommand()
            };
            var ready = NextOpen(dialog);
            if (target == "Second")
            {
                Watch(second);
            }

            var result = windowed ? dialog.ShowWindowAsync(root) : dialog.ShowAsync(root);
            await WaitForOpenAsync(ready, result);
            try
            {
                Control expected = target switch
                {
                    "First" => first,
                    "Second" => second,
                    _ => GetButton(dialog, target)
                };
                Record("expected focus", target);
                await UntilAsync(() => expected.FocusState != FocusState.Unfocused);
                if (target == "Second")
                {
                    await WaitForInitialSelectionAsync(second, second.Text);
                }
            }
            finally
            {
                dialog.Hide();
                await result.WaitAsync(TimeSpan.FromSeconds(10));
            }
        }
    }

    [DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [DynamicWindowsRuntimeCast(typeof(ContentPresenter))]
    [DynamicWindowsRuntimeCast(typeof(TitleBar))]
    [DynamicWindowsRuntimeCast(typeof(Button))]
    [DynamicWindowsRuntimeCast(typeof(TextBlock))]
    private async Task ContentAndHeadingTemplates(Grid root, bool windowed)
    {
        Begin();
        var help = new TestHelpCommand();
        var icon = new SymbolIconSource { Symbol = Symbol.Document };
        var dialog = new Dialog("Edit", "File", "Save")
        {
            Subject = "sample",
            Subtitle = "Draft",
            ErrorMessage = "Try again.",
            WindowTitle = "File properties",
            WindowIconSource = icon,
            HelpButtonCommand = help,
            HelpButtonCommandParameter = "file"
        };
        ContentDialog native = dialog;
        var opened = NextOpen(native);
        var result = windowed ? native.ShowWindowAsync(root) : native.ShowAsync(root);
        await WaitForOpenAsync(opened, result);
        try
        {
            var template = (FrameworkElement)VisualTreeHelper.GetChild(dialog, 0);
            var heading = (TextBlock)template.FindName("PART_Heading");
            var subtitle = (TextBlock)template.FindName("PART_Subtitle");
            var error = (TextBlock)template.FindName("PART_ErrorText");
            var message = (TextBlock)template.FindName("PART_Message");
            var presenter = (ContentPresenter)template.FindName("Content");
            var helpButton = GetButton(dialog, "PART_HeaderHelpButton");
            if (windowed && AppWindowTitleBar.IsCustomizationSupported())
            {
                var caption = (TitleBar)FindVisual(dialog.XamlRoot.Content, element => element is TitleBar)!;
                Check(helpButton.Visibility == Visibility.Collapsed && caption.IconSource == icon,
                    "The caption duplicated Help or lost its own icon.");
                helpButton = (Button)caption.RightHeader;
            }

            Check(helpButton.Visibility == Visibility.Visible, "Help is not available.");
            help.SetEnabled(false);
            await UntilAsync(() => !helpButton.IsEnabled);
            help.SetEnabled(true);
            await UntilAsync(() => helpButton.IsEnabled);
            InvokeButton(helpButton);
            await UntilAsync(() => help.Requests.Count > 0);
            Check(help.Requests is ["file"] && !result.IsCompleted, "Help did not run exactly once.");
            Check(heading.Text == "sample: Edit" && subtitle.Text == "Draft", "The plain heading did not include both fields.");
            Check(message is { Text: "File", IsTextSelectionEnabled: true, TextWrapping: TextWrapping.Wrap },
                "The plain message cannot be selected or wrapped.");
            if (windowed)
            {
                var appWindow = AppWindow.GetFromWindowId(dialog.XamlRoot.ContentIslandEnvironment.AppWindowId);
                Check(appWindow.Title == "File properties", "The window ignored the explicit caption.");
                dialog.WindowTitle = null;
                Check(appWindow.Title == heading.Text, "Clearing the caption lost the formatted title.");
            }

            var dataTemplate = (DataTemplate)this.Resources["TestStringTemplate"];
            native.ContentTemplate = dataTemplate;
            native.Content = "Templated file";
            await UntilAsync(() => FindVisual(presenter, element => element is TextBlock { Text: "Templated file" }) is not null);
            Check(message.Visibility == Visibility.Collapsed, "The raw string appeared alongside its data template.");
            CheckError();
            native.ContentTemplate = null;
            var input = new TextBox { Text = "Draft" };
            native.Content = input;
            await UntilAsync(() => input.IsLoaded);
            Check(ReferenceEquals(native.Content, input) && ReferenceEquals(presenter.Content, input), "A wrapper replaced Content.");
            CheckError();

            native.TitleTemplate = dataTemplate;
            var custom = (FrameworkElement)template.FindName("PART_CustomTitle");
            await UntilAsync(() => FindVisual(custom, element => element is TextBlock { Text: "Edit" }) is not null);
            CheckCustomHeading();
            native.TitleTemplate = null;
            var title = new TextBlock { Text = "My heading" };
            native.Title = title;
            await UntilAsync(() => title.IsLoaded);
            CheckCustomHeading();
            native.Title = "Update";
            Check(heading.Text == "sample: Update" && subtitle.Visibility == Visibility.Visible, "The plain heading did not return.");
            CheckError();

            void CheckCustomHeading() => Check(custom.Visibility == Visibility.Visible && heading.Visibility == Visibility.Collapsed
                && subtitle.Visibility == Visibility.Collapsed, "The custom heading competed with the subject or subtitle.");

            void CheckError() => Check(error is { Text: "Try again.", Visibility: Visibility.Visible, ActualHeight: > 0 }
                && AutomationProperties.GetLiveSetting(error) == Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite,
                "Replacing Content or Title removed the inline validation announcement.");
        }
        finally
        {
            dialog.Hide();
            await result.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    private static async Task DeferredValidationAndRetry(Grid root, bool windowed)
    {
        Begin();
        var field = new TextBox { Text = "Available" };
        var dialog = new Dialog("Rename", field, "Save");
        var validation = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var attempts = 0;
        var lastEdit = field.Text;
        field.TextChanged += (_, _) =>
        {
            lastEdit = field.Text;
            dialog.ShowError(null);
        };
        dialog.PrimaryButtonClick += async (_, args) =>
        {
            var deferral = args.GetDeferral();
            try
            {
                attempts++;
                var draft = field.Text;
                dialog.IsPrimaryButtonEnabled = false;
                await validation.Task;
                if (field.Text != draft)
                {
                    args.Cancel = true;
                    return;
                }

                if (!args.Cancel && draft == "Draft")
                {
                    args.Cancel = true;
                    dialog.ShowError("Already exists.");
                }
            }
            finally
            {
                dialog.IsPrimaryButtonEnabled = true;
                deferral.Complete();
            }
        };
        dialog.PrimaryButtonClick += (_, args) =>
        {
            if (field.Text == "Reserved")
            {
                args.Cancel = true;
                dialog.ShowError("Reserved name.");
            }
        };
        var opened = NextOpen(dialog);
        var result = windowed ? dialog.ShowWindowAsync(root) : dialog.ShowAsync(root);
        await WaitForOpenAsync(opened, result);
        try
        {
            InvokeButton(dialog, "PrimaryButton");
            await UntilAsync(() => !GetButton(dialog, "PrimaryButton").IsEnabled);
            Check(!result.IsCompleted && attempts == 1, "The deferred click did not block submission.");
            await EditAsync("Reserved");
            validation.SetResult();
            await UntilAsync(() => GetButton(dialog, "PrimaryButton").IsEnabled);
            Check(!result.IsCompleted && dialog.ErrorMessage is null, "A stale validation result changed the new draft.");

            validation = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            InvokeButton(dialog, "PrimaryButton");
            await UntilAsync(() => dialog.ErrorMessage == "Reserved name." && !GetButton(dialog, "PrimaryButton").IsEnabled);
            validation.SetResult();
            await UntilAsync(() => GetButton(dialog, "PrimaryButton").IsEnabled);
            Check(!result.IsCompleted, "A successful lookup overrode another handler's cancellation.");
            Check(dialog.ErrorMessage == "Reserved name.", "A successful lookup cleared another handler's error.");

            await EditAsync("Draft");
            InvokeButton(dialog, "PrimaryButton");
            await UntilAsync(() => dialog.ErrorMessage == "Already exists." && GetButton(dialog, "PrimaryButton").IsEnabled);
            Check(field.Text == "Draft" && !result.IsCompleted, "Rejecting the click lost the draft.");
            await EditAsync("Original");
            InvokeButton(dialog, "PrimaryButton");
            Check(await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.Primary
                && attempts == 4 && dialog.ErrorMessage is null, "A successful retry lost the Primary result.");
        }
        finally
        {
            validation.TrySetResult();
            if (!result.IsCompleted)
            {
                dialog.Hide();
                await result.WaitAsync(TimeSpan.FromSeconds(10));
            }
        }

        Task EditAsync(string text)
        {
            field.Text = text;
            return UntilAsync(() => lastEdit == text);
        }
    }

    private static async Task DismissPendingSearch(Grid root)
    {
        Begin();
        var dialog = new Dialog("Find", new TextBox(), "Find");
        var search = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var lifetime = new CancellationTokenSource();
        var searching = false;
        var finished = false;
        dialog.PrimaryButtonClick += async (_, args) =>
        {
            args.Cancel = true;
            searching = true;
            await search.Task;
            if (!lifetime.IsCancellationRequested)
            {
                dialog.ShowError("No results.");
            }

            finished = true;
        };
        dialog.Closed += (_, _) => lifetime.Cancel();
        var opened = NextOpen(dialog);
        var result = dialog.ShowWindowAsync(root, DialogWindowMode.Modeless);
        await WaitForOpenAsync(opened, result);
        InvokeButton(dialog, "PrimaryButton");
        await UntilAsync(() => searching);
        dialog.Hide();
        Check(await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.None
            && lifetime.IsCancellationRequested, "Dismissing Find did not end its pending work.");
        search.SetResult();
        await UntilAsync(() => finished);
        Check(dialog.ErrorMessage is null, "A late search changed the closed dialog.");
    }

    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    private static async Task EditorViewports(Grid root, bool windowed)
    {
        Begin();
        var last = new TextBlock { Text = "ASCII", HorizontalAlignment = HorizontalAlignment.Right };
        var editor = new Grid { Width = 900, Children = { last } };
        var dialog = new Dialog("Binary value", editor, "Save") { DialogWidth = 420, DialogHeight = 350 };
        ScrollViewer.SetHorizontalScrollMode(dialog, ScrollMode.Enabled);
        ScrollViewer.SetHorizontalScrollBarVisibility(dialog, ScrollBarVisibility.Auto);
        var opened = NextOpen(dialog);
        var result = windowed ? dialog.ShowWindowAsync(root) : dialog.ShowAsync(root);
        await WaitForOpenAsync(opened, result);
        try
        {
            var viewport = (ScrollViewer)FindVisual(dialog, element => element.Name == "ContentScrollViewer")!;
            await UntilAsync(() => viewport.ScrollableWidth > 450 && viewport.IsTabStop);
            viewport.ChangeView(viewport.ScrollableWidth, null, null, true);
            await UntilAsync(() => viewport.HorizontalOffset >= viewport.ScrollableWidth - 1);
            var right = last.TransformToVisual(viewport).TransformPoint(default).X + last.ActualWidth;
            Check(right > 0 && right <= viewport.ActualWidth, "The last column was unreachable.");
        }
        finally
        {
            dialog.Hide();
            await result.WaitAsync(TimeSpan.FromSeconds(10));
        }

        foreach (var height in new[] { 380, 180 })
        {
            var list = new ListView { ItemsSource = Enumerable.Range(1, 150).Select(i => $"Value {i}").ToArray() };
            dialog = new Dialog("Choose a value", list, "Select") { DialogWidth = 420, DialogHeight = height };
            ScrollViewer.SetVerticalScrollMode(dialog, ScrollMode.Disabled);
            ScrollViewer.SetVerticalScrollBarVisibility(dialog, ScrollBarVisibility.Disabled);
            opened = NextOpen(dialog);
            result = windowed ? dialog.ShowWindowAsync(root) : dialog.ShowAsync(root);
            await WaitForOpenAsync(opened, result);
            try
            {
                var body = (ScrollViewer)FindVisual(dialog, element => element.Name == "ContentScrollViewer")!;
                var outer = (ScrollViewer)FindVisual(dialog, element => element.Name == "PART_LayoutViewport")!;
                var inner = (ScrollViewer)FindVisual(list, element => element is ScrollViewer)!;
                await UntilAsync(() => inner.ScrollableHeight > 0 && list.ActualHeight > 0 && list.ActualHeight <= outer.ActualHeight);
                Check(body.VerticalScrollMode == ScrollMode.Disabled, "The body intercepted the list's own scroll range.");
                inner.ChangeView(null, 200, null, true);
                await UntilAsync(() => inner.VerticalOffset > 100);
                if (height == 180)
                {
                    await UntilAsync(() => outer.ScrollableHeight > 0);
                    outer.ChangeView(null, outer.ScrollableHeight, null, true);
                    await UntilAsync(() => outer.VerticalOffset >= outer.ScrollableHeight - 1);
                }
                else
                {
                    Check(outer.ScrollableHeight == 0, "The list pushed the heading or footer out of view.");
                }

                var action = GetButton(dialog, "PrimaryButton");
                var bottom = action.TransformToVisual(outer).TransformPoint(default).Y + action.ActualHeight;
                Check(bottom > 0 && bottom <= outer.ActualHeight, "The list made the footer unreachable.");
            }
            finally
            {
                dialog.Hide();
                await result.WaitAsync(TimeSpan.FromSeconds(10));
            }
        }
    }
}
