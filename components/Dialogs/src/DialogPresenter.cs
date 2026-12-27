// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.Graphics;
using VirtualKey = Windows.System.VirtualKey;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Shows dialogs in an existing WinUI root or in an owned window.</summary>
/// <remarks>Call on the owner's UI thread. Each root supports one modal presentation and multiple modeless windows.</remarks>
internal sealed partial class DialogPresenter
{
    private static readonly ConditionalWeakTable<ContentDialog, ModelessPresentation> ActiveModelessWindows = new();
    private readonly FrameworkElement _owner;
    private readonly Func<nint, bool, int> _setCloaked;

    /// <summary>Initializes a presenter for a XAML element in the owner window.</summary>
    internal DialogPresenter(FrameworkElement owner)
        : this(owner, DialogWindowNative.SetCloaked)
    {
    }

    internal DialogPresenter(FrameworkElement owner, Func<nint, bool, int> setCloaked)
    {
        ArgumentNullException.ThrowIfNull(owner);
        this._owner = owner;
        this._setCloaked = setCloaked;
    }

    /// <summary>Shows a native content dialog against the owner's XAML root.</summary>
    internal Task<ContentDialogResult> ShowAsync(ContentDialog dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        return this.PresentAsync(dialog, root => this.ShowContentDialogAsync(dialog, root));
    }

    /// <summary>Shows a native content dialog in a modal window and dims the owner.</summary>
    internal Task<ContentDialogResult> ShowWindowAsync(ContentDialog dialog) => this.ShowWindowAsync(dialog, DialogWindowMode.Modal);

    /// <summary>Shows a native content dialog in an owned window and returns its result when the window closes.</summary>
    /// <param name="dialog">A dialog with no parent and no XamlRoot, or a modeless dialog already open for this owner.</param>
    /// <param name="mode">Whether the dialog blocks input to its owner. Modal windows also dim the owner.</param>
    /// <remarks>Showing the same modeless dialog again activates its window and returns the original task.</remarks>
    /// <exception cref="InvalidOperationException">The dialog is attached elsewhere or the owner cannot host the window.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The window mode is invalid.</exception>
    internal Task<ContentDialogResult> ShowWindowAsync(ContentDialog dialog, DialogWindowMode mode)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        var isModal = IsModal(mode);
        return this.PresentAsync(dialog, root =>
        {
            if (dialog.Parent is not null || dialog.XamlRoot is not null || dialog.IsLoaded)
            {
                throw new InvalidOperationException("Create a new dialog without a parent and leave XamlRoot unset for ShowWindowAsync.");
            }

            return this.ShowWindowCoreAsync(dialog, root, isModal);
        }, isModal);
    }

    private static bool IsModal(DialogWindowMode mode) => mode switch
    {
        DialogWindowMode.Modal => true,
        DialogWindowMode.Modeless => false,
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };

    private Task<ContentDialogResult> PresentAsync(
        ContentDialog content, Func<XamlRoot, Task<ContentDialogResult>> show, bool isModal = true)
    {
        if (!this._owner.DispatcherQueue.HasThreadAccess || !content.DispatcherQueue.HasThreadAccess)
        {
            return Rejected("Show the dialog from the owner's UI thread.");
        }

        if (!this._owner.IsLoaded || this._owner.XamlRoot is not { } root)
        {
            return Rejected("The dialog owner must be loaded in a XAML root.");
        }

        if (ActiveModelessWindows.TryGetValue(content, out var current))
        {
            if (isModal || current.Owner != root)
            {
                return Rejected("The dialog is already open in a modeless window.");
            }

            current.Host?.Activate();
            return current.Completion.Task;
        }

        if (isModal)
        {
            return this.PresentModalAsync(root, show);
        }

        // Register before setup can reenter through a XAML or window event.
        var presentation = new ModelessPresentation(root);
        ActiveModelessWindows.Add(content, presentation);
        _ = RunModelessAsync(content, presentation, show);
        return presentation.Completion.Task;

        static Task<ContentDialogResult> Rejected(string message) =>
            Task.FromException<ContentDialogResult>(new InvalidOperationException(message));
    }

    private static async Task RunModelessAsync(
        ContentDialog content, ModelessPresentation presentation, Func<XamlRoot, Task<ContentDialogResult>> show)
    {
        try
        {
            presentation.Completion.SetResult(await show(presentation.Owner));
        }
        catch (OperationCanceledException error)
        {
            presentation.Completion.SetCanceled(error.CancellationToken);
        }
        catch (Exception error)
        {
            presentation.Completion.SetException(error);
        }
        finally
        {
            ActiveModelessWindows.Remove(content);
        }
    }

    private async Task<ContentDialogResult> PresentModalAsync(XamlRoot root, Func<XamlRoot, Task<ContentDialogResult>> show)
    {
        using var modal = await ModalPresentation.EnterAsync(root);
        if (!this._owner.IsLoaded || this._owner.XamlRoot != root)
        {
            return ContentDialogResult.None;
        }

        return await show(root);
    }

    private async Task<ContentDialogResult> ShowContentDialogAsync(ContentDialog dialog, XamlRoot root)
    {
        dialog.XamlRoot = root;
        var stopFollowingTheme = this.FollowOwnerTheme(dialog);
        Binding? flow = null;
        // WinUI can unload during setup. Only watch the popup child after a close request.
        void OnClosing(ContentDialog sender, ContentDialogClosingEventArgs args)
        {
            sender.Unloaded -= OnUnloaded;
            sender.Unloaded += OnUnloaded;
        }

        // WinUI raises Closed from its own Unloaded handler, registered after Closing.
        void OnUnloaded(object sender, RoutedEventArgs args) => ModalPresentation.BeginClose(root);
        void OnClosed(ContentDialog sender, ContentDialogClosedEventArgs args) => ModalPresentation.BeginClose(root);

        dialog.Closing += OnClosing;
        dialog.Closed += OnClosed;
        try
        {
            if (dialog.FlowDirection == FlowDirection.LeftToRight)
            {
                flow = this.BindOwnerProperty(dialog, FrameworkElement.FlowDirectionProperty, nameof(FrameworkElement.FlowDirection));
            }

            return root.ContentIslandEnvironment is { } environment && AppWindow.GetFromWindowId(environment.AppWindowId) is { } owner
                ? await ShowUntilOwnerDestroyedAsync(dialog, owner)
                : await dialog.ShowAsync();
        }
        finally
        {
            dialog.Closing -= OnClosing;
            dialog.Unloaded -= OnUnloaded;
            dialog.Closed -= OnClosed;
            stopFollowingTheme?.Invoke();
            ClearOwnerBinding(dialog, FrameworkElement.FlowDirectionProperty, flow);
        }
    }

    private static async Task<ContentDialogResult> ShowUntilOwnerDestroyedAsync(ContentDialog dialog, AppWindow owner)
    {
        using var lifetime = new CancellationTokenSource();
        var token = lifetime.Token;

        void OnOwnerDestroying(AppWindow sender, object args)
        {
            sender.Destroying -= OnOwnerDestroying;
            lifetime.Cancel();
        }

        owner.Destroying += OnOwnerDestroying;
        try
        {
            // Cancel WinUI's operation and stop waiting even if a close deferral is outstanding.
            return await dialog.ShowAsync().AsTask(token).WaitAsync(token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return ContentDialogResult.None;
        }
        finally
        {
            if (!token.IsCancellationRequested)
            {
                owner.Destroying -= OnOwnerDestroying;
            }
        }
    }

    private Action? FollowOwnerTheme(FrameworkElement target)
    {
        var property = FrameworkElement.RequestedThemeProperty;
        if (target.RequestedTheme != ElementTheme.Default || target.ReadLocalValue(property) != DependencyProperty.UnsetValue)
        {
            return null;
        }

        // ActualTheme raises an event but does not notify a one-way binding.
        var theme = new Binding { Source = this._owner.ActualTheme };
        target.SetBinding(property, theme);
        this._owner.ActualThemeChanged += OnThemeChanged;
        return () =>
        {
            this._owner.ActualThemeChanged -= OnThemeChanged;
            ClearOwnerBinding(target, property, theme);
        };

        void OnThemeChanged(FrameworkElement sender, object args)
        {
            if (target.GetBindingExpression(property)?.ParentBinding == theme)
            {
                theme = new Binding { Source = sender.ActualTheme };
                target.SetBinding(property, theme);
            }
        }
    }

    private Binding? BindOwnerProperty(FrameworkElement target, DependencyProperty property, string path)
    {
        if (target.ReadLocalValue(property) != DependencyProperty.UnsetValue)
        {
            return null;
        }

        var binding = new Binding { Source = this._owner, Path = new PropertyPath(path), Mode = BindingMode.OneWay };
        target.SetBinding(property, binding);
        return binding;
    }

    private static void ClearOwnerBinding(FrameworkElement target, DependencyProperty property, Binding? binding)
    {
        if (binding is not null && target.GetBindingExpression(property)?.ParentBinding == binding)
        {
            target.ClearValue(property);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Border))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private async Task<ContentDialogResult> ShowWindowCoreAsync(ContentDialog dialog, XamlRoot root, bool isModal)
    {
        var owner = OwnedWindowHost.GetWindowOwner(root.ContentIslandEnvironment?.AppWindowId);
        var toolkit = dialog as Dialog;
        var windowSizing = new DialogWindowSizing();
        using var lifetime = new CancellationTokenSource();
        Task<ContentDialogResult>? nativeResult = null;
        long? titleToken = null;
        var states = new WindowDialogStates();
        var bodyHost = new Border();
        Grid.SetRow(bodyHost, 1);
        var shell = DialogWindow.Acquire(owner, isModal);
        var window = shell.Window;
        var appWindow = shell.AppWindow;
        var host = shell.Host;
        var caption = shell.Caption;
        var captionHeight = caption?.Height ?? 0;
        Button? captionHelp = null;
        XamlRoot? captionRoot = null;
        InputNonClientPointerSource? captionInput = null;
        Action? restoreCaptionMetrics = null;
        var detached = false;
        var observing = false;
        var owned = new OwnedWindowHost(window, owner, isModal, this._setCloaked)
        {
            ReleasingOwner = () => ModalPresentation.BeginClose(root),
            DismissOnOwnerClosing = DismissOnOwnerClosing
        };
        DialogWindowHeight? autoHeight = null;
        Action? stopFollowingTheme = null;
        var result = ContentDialogResult.None;
        nint activeAtClose = 0;

        void Complete(ContentDialogResult answer)
        {
            if (!owned.IsClosing)
            {
                result = answer;
                owned.Close(tryPark: isModal ? TryPark : null);
            }
        }

        void Fail(Exception error)
        {
            if (!owned.IsClosing)
            {
                owned.Close(error);
            }
        }

        Task DismissOnOwnerClosing()
        {
            if (nativeResult is { IsCompleted: false })
            {
                dialog.Hide();
                return nativeResult;
            }

            return Task.CompletedTask;
        }

        void OnWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
        {
            if (owned.IsClosing)
            {
                return;
            }

            if (nativeResult is not null)
            {
                // Let native Closing handlers and their deferrals decide when to close the window.
                args.Cancel = true;
                dialog.Hide();
            }
        }

        void StopObservingWindow()
        {
            if (observing)
            {
                observing = false;
                appWindow.Closing -= OnWindowClosing;
                appWindow.Destroying -= OnWindowDestroying;
            }
        }

        void OnWindowDestroying(AppWindow sender, object args)
        {
            StopObservingWindow();
            autoHeight?.Dispose();
        }

        void OnDialogClosing(ContentDialog sender, ContentDialogClosingEventArgs args)
        {
            states.Closing = args;
            // In-place dismissal can activate a background dialog while WinUI restores focus.
            activeAtClose = DialogWindowNative.GetActiveWindow();
        }

        void OnHostKeyDown(object sender, KeyRoutedEventArgs args)
        {
            // Let the focused control and ContentDialog handle Escape first.
            if (args.Key == VirtualKey.Escape && !owned.IsClosing && nativeResult is { IsCompleted: false })
            {
                args.Handled = true;
                dialog.Hide();
            }
        }

        void UpdateSmokeOverlay()
        {
            owned.UpdateSmokeOverlay(root, dialog.IsLoaded && toolkit?.ShowSmokeOverlay != false, toolkit?.SmokeOverlayBrush);
        }

        void UpdateWindow()
        {
            if (owned.IsClosing)
            {
                return;
            }

            UpdateSmokeOverlay();
            var title = toolkit?.ReadableTitle ?? (dialog.Title as TextBlock)?.Text ?? dialog.Title as string;
            window.Title = !string.IsNullOrWhiteSpace(toolkit?.WindowTitle) ? toolkit.WindowTitle
                : string.IsNullOrWhiteSpace(title) ? owner.Title : title;
            if (caption is not null)
            {
                caption.Title = window.Title;
                caption.IconSource = toolkit?.WindowIconSource;

                if (toolkit?.HelpButtonCommand is { } command)
                {
                    // Keep the caption controls aligned to the physical Windows buttons.
                    caption.FlowDirection = FlowDirection.LeftToRight;
                    if (captionHelp is null)
                    {
                        captionHelp = DialogHeader.CreateHelpButton();
                        captionHelp.Loaded += OnCaptionHelpLoaded;
                        captionHelp.LayoutUpdated += OnCaptionHelpLayoutUpdated;
                    }

                    DialogHeader.UpdateHelp(captionHelp, command, toolkit.HelpButtonCommandParameter, toolkit.HelpButtonText);
                    caption.RightHeader = captionHelp;
                    UpdateCaptionMetrics();
                }
                else
                {
                    if (captionHelp is not null && caption.RightHeader is not null)
                    {
                        DialogHeader.ClearHelp(captionHelp);
                        caption.RightHeader = null;
                        captionInput?.ClearRegionRects(NonClientRegionKind.Passthrough);
                        restoreCaptionMetrics?.Invoke();
                        restoreCaptionMetrics = null;
                    }

                    caption.ClearValue(FrameworkElement.FlowDirectionProperty);
                }
            }
        }

        void OnCaptionHelpLoaded(object sender, RoutedEventArgs args)
        {
            if (captionRoot is null && captionHelp?.XamlRoot is { } root)
            {
                captionRoot = root;
                root.Changed += OnCaptionRootChanged;
            }

            UpdateCaptionMetrics();
        }

        void OnCaptionHelpLayoutUpdated(object? sender, object args)
        {
            if (owned.IsClosing
                || captionHelp is not { IsLoaded: true, ActualWidth: > 0, ActualHeight: > 0 }
                || caption?.RightHeader is null
                || captionRoot is null)
            {
                return;
            }

            var scale = captionRoot.RasterizationScale;
            var bounds = captionHelp.TransformToVisual(null).TransformBounds(
                new Rect(0, 0, captionHelp.ActualWidth, captionHelp.ActualHeight));
            var x = (int)Math.Round(bounds.Left * scale);
            var y = (int)Math.Round(bounds.Top * scale);
            var region = new RectInt32(x, y, (int)Math.Round(bounds.Right * scale) - x, (int)Math.Round(bounds.Bottom * scale) - y);
            captionInput ??= InputNonClientPointerSource.GetForWindowId(appWindow.Id);
            var current = captionInput.GetRegionRects(NonClientRegionKind.Passthrough);
            if (current is not { Length: 1 } || !current[0].Equals(region))
            {
                captionInput.SetRegionRects(NonClientRegionKind.Passthrough, [region]);
            }
        }

        void OnCaptionRootChanged(XamlRoot sender, XamlRootChangedEventArgs args)
        {
            UpdateCaptionMetrics();
        }

        void UpdateCaptionMetrics()
        {
            if (!owned.IsClosing && captionHelp is { IsLoaded: true } && caption?.RightHeader is not null && captionRoot is not null)
            {
                ApplyCaptionMetrics(captionHelp, appWindow.TitleBar, captionRoot.RasterizationScale, ref restoreCaptionMetrics);
            }
        }

        void UpdateTitleBarTheme(FrameworkElement sender, object args)
        {
            appWindow.TitleBar.PreferredTheme = host.ActualTheme switch
            {
                ElementTheme.Light => TitleBarTheme.Light,
                ElementTheme.Dark => TitleBarTheme.Dark,
                _ => TitleBarTheme.UseDefaultAppMode
            };
        }

        async void OnHostLoaded(object sender, RoutedEventArgs args)
        {
            bodyHost.Loaded -= OnHostLoaded;
            if (owned.IsClosing)
            {
                return;
            }

            try
            {
                var token = lifetime.Token;
                nativeResult = dialog.ShowAsync(ContentDialogPlacement.InPlace).AsTask(token);
                Complete(await nativeResult.WaitAsync(token));
            }
            catch (Exception error)
            {
                Fail(error);
            }
        }

        void OnDialogOpened(ContentDialog sender, ContentDialogOpenedEventArgs args)
        {
            var sizing = new DialogSizing(dialog);
            var template = VisualTreeHelper.GetChildrenCount(sender) > 0 ? VisualTreeHelper.GetChild(sender, 0) as FrameworkElement : null;
            if (template is not null)
            {
                if (template.FindName("BackgroundElement") is Border surface)
                {
                    windowSizing.StretchSurface(surface);
                }

                states.Attach(template, () =>
                {
                    // Pending focus can reactivate the hidden window before Closed fires.
                    toolkit?.CancelInitialFocus();
                    owned.Hide(activeAtClose);
                });
            }

            if (owned.IsClosing)
            {
                return;
            }

            UpdateSmokeOverlay();
            if (toolkit is not null)
            {
                windowSizing.IgnoreInheritedSizes(toolkit);
            }

            FitWindow(appWindow, owner, dialog, sizing, sizing.InitialHeight + captionHeight);
            if (dialog is not Dialog && template is not null)
            {
                windowSizing.FitNativeDialog(dialog, template, bodyHost, sizing);
            }

            windowSizing.LimitResize(bodyHost.XamlRoot, appWindow, captionHeight, sizing);
            if (sizing.AutoHeight)
            {
                autoHeight = new DialogWindowHeight(
                    appWindow, owner, host.RowDefinitions[1], bodyHost, sizing.MinHeight, sizing.MaxHeight, captionHeight);
            }

            owned.RevealAfterRender(() => autoHeight?.FitContent() == true);
        }

        void ConfigureWindow()
        {
            shell.Prepare();
            observing = true;
            appWindow.Closing += OnWindowClosing;
            appWindow.Destroying += OnWindowDestroying;

            AttachDialog();
            stopFollowingTheme = this.FollowOwnerTheme(host);
            this.BindOwnerProperty(host, FrameworkElement.FlowDirectionProperty, nameof(FrameworkElement.FlowDirection));
            host.SetBinding(Panel.BackgroundProperty, new Binding { Source = dialog, Path = new PropertyPath(nameof(Control.Background)) });

            // Position before attaching XAML so the custom title bar lays out at the estimated width.
            var estimate = new DialogSizing(dialog);
            PositionWindow(appWindow, owner, root.RasterizationScale, new Size(estimate.MaxWidth, estimate.InitialHeight + captionHeight));

            bodyHost.Child = dialog;
            shell.Attach(bodyHost);
            if (caption is not null)
            {
                host.ActualThemeChanged += UpdateTitleBarTheme;
                UpdateTitleBarTheme(host, EventArgs.Empty);
            }

            UpdateWindow();
        }

        void AttachDialog()
        {
            // The desktop window supplies the outer border and rounded corners.
            bodyHost.Resources["ContentDialogBorderWidth"] = new Thickness(0);
            bodyHost.Resources["OverlayCornerRadius"] = new CornerRadius(0);
            if (toolkit is not null)
            {
                toolkit.IsWindowed = true;
                toolkit.WindowCaption = caption;
                if (caption is not null)
                {
                    caption.KeyDown += toolkit.OnSectionKeyDown;
                }

                toolkit.WindowChanged += UpdateWindow;
            }
            else
            {
                titleToken = dialog.RegisterPropertyChangedCallback(ContentDialog.TitleProperty, (_, _) => UpdateWindow());
            }

            host.KeyDown += OnHostKeyDown;
            dialog.Opened += OnDialogOpened;
            dialog.Closing += OnDialogClosing;
            bodyHost.Loaded += OnHostLoaded;
        }

        if (!isModal && ActiveModelessWindows.TryGetValue(dialog, out var modeless))
        {
            modeless.Host = owned;
        }

        try
        {
            await owned.ShowAsync(ConfigureWindow);
            return result;
        }
        finally
        {
            DetachDialog();
        }

        bool TryPark()
        {
            DetachDialog();
            captionInput?.ClearRegionRects(NonClientRegionKind.Passthrough);
            restoreCaptionMetrics?.Invoke();
            return shell.TryPark();
        }

        void DetachDialog()
        {
            if (detached)
            {
                return;
            }

            detached = true;
            StopObservingWindow();
            autoHeight?.Dispose();
            if (toolkit is not null)
            {
                toolkit.CancelInitialFocus();
                toolkit.WindowChanged -= UpdateWindow;
                if (caption is not null)
                {
                    caption.KeyDown -= toolkit.OnSectionKeyDown;
                }

                toolkit.IsWindowed = false;
                toolkit.WindowCaption = null;
            }
            else if (titleToken is { } token)
            {
                dialog.UnregisterPropertyChangedCallback(ContentDialog.TitleProperty, token);
            }

            host.KeyDown -= OnHostKeyDown;
            dialog.Opened -= OnDialogOpened;
            dialog.Closing -= OnDialogClosing;
            bodyHost.Loaded -= OnHostLoaded;
            states.Detach();

            lifetime.Cancel();

            host.ActualThemeChanged -= UpdateTitleBarTheme;
            stopFollowingTheme?.Invoke();
            if (captionHelp is not null)
            {
                captionHelp.Loaded -= OnCaptionHelpLoaded;
                captionHelp.LayoutUpdated -= OnCaptionHelpLayoutUpdated;
                DialogHeader.ClearHelp(captionHelp);
            }

            if (captionRoot is not null)
            {
                captionRoot.Changed -= OnCaptionRootChanged;
            }

            host.ClearValue(Panel.BackgroundProperty);
            host.ClearValue(FrameworkElement.FlowDirectionProperty);
            bodyHost.Child = null;
            host.Children.Remove(bodyHost);
            windowSizing.Dispose();
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ContentPresenter))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Grid))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    private static void ApplyCaptionMetrics(Button help, AppWindowTitleBar titleBar, double scale, ref Action? restore)
    {
        if (VisualTreeHelper.GetParent(help) is ContentPresenter { Name: "PART_RightHeaderPresenter" } presenter
            && VisualTreeHelper.GetParent(presenter) is Grid { Name: "PART_LayoutRoot" } grid
            && Grid.GetColumn(presenter) == grid.ColumnDefinitions.Count - 3)
        {
            var title = grid.FindName("PART_TitleText") as TextBlock;
            if (restore is null)
            {
                var height = grid.MaxHeight;
                var left = grid.ColumnDefinitions[0].Width;
                var drag = grid.ColumnDefinitions[^2].Width;
                var right = grid.ColumnDefinitions[^1].Width;
                var span = title is null ? 1 : Grid.GetColumnSpan(title);
                restore = () =>
                {
                    grid.MaxHeight = height;
                    grid.ColumnDefinitions[0].Width = left;
                    grid.ColumnDefinitions[^2].Width = drag;
                    grid.ColumnDefinitions[^1].Width = right;
                    if (title is not null)
                    {
                        Grid.SetColumnSpan(title, span);
                    }
                };
            }

            // The stock title bar adds a drag column and uses physical pixels for XAML insets.
            var rightInset = titleBar.RightInset / scale;
            grid.MaxHeight = DialogWindow.CaptionHeight;
            grid.ColumnDefinitions[0].Width = new GridLength(titleBar.LeftInset / scale);
            grid.ColumnDefinitions[^2].Width = new GridLength(0);
            grid.ColumnDefinitions[^1].Width = new GridLength(rightInset);
            help.Width = Math.Max(DialogWindow.CaptionHeight, rightInset);

            // Include the unused star-sized content column so the title trims before Help.
            if (title is not null && Grid.GetColumn(title) < Grid.GetColumn(presenter))
            {
                Grid.SetColumnSpan(title, Grid.GetColumn(presenter) - Grid.GetColumn(title));
            }
        }
    }

    private static void FitWindow(AppWindow window, AppWindow owner, ContentDialog content, DialogSizing sizing, double height)
    {
        // Check the actual client width after styles, bindings and monitor scale have resolved.
        var scale = content.XamlRoot.RasterizationScale;
        if (sizing.AutoHeight && sizing.MinWidth == sizing.MaxWidth && window.ClientSize.Width == Math.Ceiling(sizing.MaxWidth * scale))
        {
            // DialogWindowHeight will finish the fit before reveal.
            return;
        }

        content.Measure(new Size(sizing.MaxWidth, double.PositiveInfinity));
        var width = Math.Clamp(content.DesiredSize.Width, sizing.MinWidth, sizing.MaxWidth);
        var frameHeight = window.Size.Height - window.ClientSize.Height;
        PositionWindow(window, owner, scale, new Size(width, height), frameHeight);
    }

    private static void PositionWindow(AppWindow window, AppWindow owner, double scale, Size initialSize, int frameHeight = 0)
    {
        var frame = new SizeInt32(window.Size.Width - window.ClientSize.Width, frameHeight);
        var display = DisplayArea.GetFromWindowId(owner.Id, DisplayAreaFallback.Nearest);
        var ownerPosition = owner.Position;
        var ownerSize = owner.Size;
        var ownerBounds = new RectInt32(ownerPosition.X, ownerPosition.Y, ownerSize.Width, ownerSize.Height);
        window.MoveAndResize(GetWindowBounds(ownerBounds, display.OuterBounds, display.WorkArea, scale, initialSize, frame));
    }

    internal static RectInt32 GetWindowBounds(
        RectInt32 owner, RectInt32 display, RectInt32 work, double scale, Size initialSize, SizeInt32 frame = default)
    {
        var left = display.X + work.X;
        var top = display.Y + work.Y;
        var width = (int)Math.Clamp(Math.Ceiling(initialSize.Width * scale) + frame.Width, 1, work.Width);
        var height = (int)Math.Clamp(Math.Ceiling(initialSize.Height * scale) + frame.Height, 1, work.Height);
        return new RectInt32(
            Math.Clamp(owner.X + (owner.Width - width) / 2, left, left + work.Width - width),
            Math.Clamp(owner.Y + (owner.Height - height) / 2, top, top + work.Height - height), width, height);
    }

    // InPlace also requests DialogHidden on focus and layout changes during Closing.
    private sealed partial class WindowDialogStates : VisualStateManager
    {
        private FrameworkElement? _root;
        private Action? _hide;
        private VisualStateManager? _previous;

        internal ContentDialogClosingEventArgs? Closing { get; set; }

        internal void Attach(FrameworkElement template, Action hide)
        {
            this.Detach();
            if (GetVisualStateGroups(template).Any(group => group.Name == "DialogShowingStates"))
            {
                this._root = template;
                this._hide = hide;
                this._previous = GetCustomVisualStateManager(template);
                SetCustomVisualStateManager(template, this);
            }
        }

        internal void Detach()
        {
            if (this._root is { } template)
            {
                this._hide = null;
                if (GetCustomVisualStateManager(template) == this)
                {
                    SetCustomVisualStateManager(template, this._previous);
                }

                this._root = null;
                this._previous = null;
            }
        }

        protected override bool GoToStateCore(
            Control control, FrameworkElement templateRoot, string stateName, VisualStateGroup group, VisualState state, bool useTransitions)
        {
            if (stateName == "DialogHidden")
            {
                // Earlier Closing handlers can change focus before our handler receives the args.
                if (this.Closing is not { } args || args.Cancel || IsPending(args))
                {
                    return true;
                }

                this.Closing = null;
                // With animations off, CurrentStateChanging can arrive after the surface collapses.
                this._hide?.Invoke();
            }

            return base.GoToStateCore(control, templateRoot, stateName, group, state, useTransitions);
        }

        private static bool IsPending(ContentDialogClosingEventArgs args)
        {
            // WinUI accepts another deferral only until it commits this close.
            try
            {
                args.GetDeferral().Complete();
                return true;
            }
            catch (COMException error) when (error.HResult == unchecked((int)0x80004005))
            {
                return false;
            }
        }
    }

    private sealed class ModelessPresentation(XamlRoot owner)
    {
        public XamlRoot Owner { get; } = owner;

        public TaskCompletionSource<ContentDialogResult> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public OwnedWindowHost? Host { get; set; }
    }
}
