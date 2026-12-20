// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.Graphics;
using WinRT.Interop;
using VirtualKey = Windows.System.VirtualKey;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Shows dialogs in an existing WinUI root or in an owned window.</summary>
/// <remarks>Call on the owner's UI thread. Each root supports one modal presentation and multiple modeless windows.</remarks>
public sealed class DialogPresenter
{
    private const double CaptionHeight = 32;

    private static readonly ConditionalWeakTable<XamlRoot, ModalPresentation> ActiveModalDialogs = new();
    private static readonly ConcurrentDictionary<nint, byte> ActiveModalWindows = new();
    private readonly FrameworkElement _owner;
    private readonly Func<nint, bool, int> _setCloaked;

    /// <summary>Initializes a presenter for a XAML element in the owner window.</summary>
    public DialogPresenter(FrameworkElement owner)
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
    public Task<ContentDialogResult> ShowAsync(ContentDialog dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        return this.PresentAsync(root => this.ShowContentDialogAsync(dialog, root));
    }

    /// <summary>Shows the layout inside a content dialog with the default maximum width of 548 DIPs.</summary>
    public Task<ContentDialogResult> ShowAsync(DialogLayout layout)
    {
        return this.ShowAsync(layout, 548);
    }

    /// <summary>Shows the layout inside a content dialog, limiting the whole dialog's width in DIPs.</summary>
    public Task<ContentDialogResult> ShowAsync(DialogLayout layout, double maxWidth)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ValidateDimension(maxWidth, nameof(maxWidth));
        return this.PresentLayoutAsync(layout, windowed: false, root => this.ShowLayoutAsync(layout, root, maxWidth));
    }

    /// <summary>Shows the standardized layout in an owned modal window. The requested size is in DIPs.</summary>
    /// <remarks>The owner HWND must belong to the caller's UI thread. With <see cref="DialogLayout.AutoSizeWindowHeight"/>, the height is a maximum.</remarks>
    /// <exception cref="InvalidOperationException">The owner has no desktop window or the dialog cannot be revealed.</exception>
    public Task<ContentDialogResult> ShowWindowAsync(DialogLayout layout, Size initialSize)
    {
        return this.ShowWindowAsync(layout, initialSize, DialogWindowMode.Modal);
    }

    /// <summary>Shows the layout in an owned window and returns its result when the window closes.</summary>
    /// <param name="layout">A detached layout to present.</param>
    /// <param name="initialSize">The requested window size in DIPs. With <see cref="DialogLayout.AutoSizeWindowHeight"/>, the height is a maximum.</param>
    /// <param name="mode">Whether the dialog blocks input to its owner.</param>
    /// <remarks>Each open window needs its own layout. The window closes when its owner closes in either mode.</remarks>
    /// <exception cref="InvalidOperationException">The owner has no desktop window or the dialog cannot be revealed.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is not finite and positive, or the window mode is invalid.</exception>
    public Task<ContentDialogResult> ShowWindowAsync(DialogLayout layout, Size initialSize, DialogWindowMode mode)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ValidateDimension(initialSize.Width, nameof(initialSize));
        ValidateDimension(initialSize.Height, nameof(initialSize));
        var isModal = mode switch
        {
            DialogWindowMode.Modal => true,
            DialogWindowMode.Modeless => false,
            _ => throw new ArgumentOutOfRangeException(nameof(mode)),
        };
        return this.PresentLayoutAsync(
            layout, windowed: true, root => this.ShowWindowCoreAsync(layout, root, initialSize, isModal), isModal);
    }

    private static void ValidateDimension(double value, string parameter)
    {
        if (!double.IsFinite(value) || value <= 0)
        {
            throw new ArgumentOutOfRangeException(parameter, "Dialog dimensions must be finite and positive.");
        }
    }

    private async Task<ContentDialogResult> PresentAsync(Func<XamlRoot, Task<ContentDialogResult>> show, bool isModal = true)
    {
        if (!this._owner.DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("Show the dialog from the owner's UI thread.");
        }

        var root = this._owner.XamlRoot ?? throw new InvalidOperationException("The dialog owner must be attached to a XAML root.");
        if (!isModal)
        {
            return await show(root);
        }

        var waited = false;
        if (ActiveModalDialogs.TryGetValue(root, out var modal))
        {
            if (!modal.IsClosing)
            {
                throw new InvalidOperationException("A dialog is already open for this XAML root.");
            }

            if (modal.Next is not null)
            {
                return ContentDialogResult.None;
            }

            // The owner can accept input before the old window and layout have detached.
            modal.Next = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await modal.Next.Task;
            modal.Next = null;
            modal.IsClosing = false;
            waited = true;
        }
        else
        {
            modal = new ModalPresentation();
            ActiveModalDialogs.Add(root, modal);
        }

        try
        {
            if (waited && (!this._owner.IsLoaded || this._owner.XamlRoot != root))
            {
                return ContentDialogResult.None;
            }

            return await show(root);
        }
        finally
        {
            if (modal.Next is { } next)
            {
                next.SetResult();
            }
            else
            {
                ActiveModalDialogs.Remove(root);
            }
        }
    }

    private static void BeginModalClose(XamlRoot root)
    {
        if (ActiveModalDialogs.TryGetValue(root, out var modal))
        {
            modal.IsClosing = true;
        }
    }

    private async Task<ContentDialogResult> ShowContentDialogAsync(
        ContentDialog dialog,
        XamlRoot root,
        Action? ownerDestroying = null,
        TypedEventHandler<ContentDialog, ContentDialogClosedEventArgs>? onClosed = null)
    {
        dialog.XamlRoot = root;
        var stopFollowingTheme = this.FollowOwnerTheme(dialog);
        Binding? flow = null;
        onClosed ??= (_, _) => BeginModalClose(root);
        dialog.Closed += onClosed;
        try
        {
            if (dialog.FlowDirection == FlowDirection.LeftToRight)
            {
                flow = this.BindOwnerProperty(dialog, FrameworkElement.FlowDirectionProperty, nameof(FrameworkElement.FlowDirection));
            }

            return root.ContentIslandEnvironment is { } environment && AppWindow.GetFromWindowId(environment.AppWindowId) is { } owner
                ? await ShowUntilOwnerDestroyedAsync(dialog, owner, ownerDestroying)
                : await dialog.ShowAsync();
        }
        finally
        {
            dialog.Closed -= onClosed;
            stopFollowingTheme?.Invoke();
            ClearOwnerBinding(dialog, FrameworkElement.FlowDirectionProperty, flow);
        }
    }

    private static async Task<ContentDialogResult> ShowUntilOwnerDestroyedAsync(
        ContentDialog dialog,
        AppWindow owner,
        Action? ownerDestroying)
    {
        using var lifetime = new CancellationTokenSource();
        var token = lifetime.Token;

        void OnOwnerDestroying(AppWindow sender, object args)
        {
            sender.Destroying -= OnOwnerDestroying;
            ownerDestroying?.Invoke();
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

    private Task<ContentDialogResult> PresentLayoutAsync(
        DialogLayout layout,
        bool windowed,
        Func<XamlRoot, Task<ContentDialogResult>> show,
        bool isModal = true)
    {
        return this.PresentAsync(
            async root =>
            {
                if (layout.IsLoaded || layout.Parent is not null)
                {
                    throw new InvalidOperationException("The dialog layout must be detached before it can be presented.");
                }

                if (!layout.CanDismiss
                    && string.IsNullOrEmpty(layout.PrimaryButtonText)
                    && string.IsNullOrEmpty(layout.SecondaryButtonText)
                    && layout.CloseButtonText == string.Empty)
                {
                    throw new InvalidOperationException("A dialog with dismissal disabled must include a footer action.");
                }

                layout.BeginPresentation(windowed, headerHelpInCaption: windowed && AppWindowTitleBar.IsCustomizationSupported());
                try
                {
                    return await show(root);
                }
                finally
                {
                    layout.EndPresentation();
                }
            }, isModal);
    }

    private async Task<ContentDialogResult> ShowLayoutAsync(DialogLayout layout, XamlRoot root, double maxWidth)
    {
        var host = new Border { Child = layout };
        var preferredWidth = layout.PreferredWidth is > 0 and < double.PositiveInfinity ? layout.PreferredWidth : (double?)null;
        var dialog = new ContentDialog { Content = host };
        dialog.Resources["ContentDialogPadding"] = new Thickness(0);
        dialog.Resources["ContentDialogSeparatorThickness"] = new Thickness(0);
        dialog.Resources["ContentDialogMinHeight"] = 0d;
        dialog.Resources["ContentDialogMinWidth"] = 0d;
        dialog.Resources["ContentDialogMaxWidth"] = maxWidth;

        var completed = false;
        var opened = false;
        var openingNotificationQueued = false;
        ContentDialogClosingEventArgs? pendingClose = null;
        ContentDialogClosingEventArgs? rejectedRetry = null;
        (ContentDialogClosingEventArgs Args, ContentDialogClosingDeferral Deferral)? activeRetry = null;
        var closeVetoMonitor = dialog.DispatcherQueue.CreateTimer();
        closeVetoMonitor.Interval = TimeSpan.FromMilliseconds(50);
        (ContentDialogResult Result, ExceptionDispatchInfo? Error, bool Revalidate)? closeRequest = null;
        (ContentDialogClosingEventArgs Args, ContentDialogResult Result, ExceptionDispatchInfo? Error)? closeOutcome = null;

        void UpdateSize(XamlRoot sender, XamlRootChangedEventArgs? args)
        {
            host.MaxHeight = Math.Max(0, sender.Size.Height - 32);
            var width = Math.Min(maxWidth, Math.Max(0, sender.Size.Width - 32));
            host.MaxWidth = Math.Min(preferredWidth ?? width, width);
            host.MinWidth = Math.Min(preferredWidth ?? 320, width);
        }

        void UpdateName()
        {
            AutomationProperties.SetName(dialog, layout.AccessibleTitle);
        }

        void RequestClose(ContentDialogResult answer, ExceptionDispatchInfo? error = null, bool revalidate = false)
        {
            if (completed)
            {
                return;
            }

            if (activeRetry is { } retry && answer != ContentDialogResult.Primary)
            {
                closeOutcome = (retry.Args, answer, error);
                activeRetry = null;
                layout.CancelPendingValidation();
                retry.Deferral.Complete();
                UpdatePrimaryRetry();
                return;
            }

            if (closeRequest is not null)
            {
                return;
            }

            closeRequest = (answer, error, revalidate);
            try
            {
                dialog.Hide();
            }
            finally
            {
                closeRequest = null;
            }

            UpdatePrimaryRetry();
        }

        void RetryPrimary()
        {
            RequestClose(ContentDialogResult.Primary, revalidate: true);
        }

        void UpdatePrimaryRetry()
        {
            if (completed || activeRetry is not null)
            {
                return;
            }

            if (pendingClose is null || pendingClose.Cancel)
            {
                closeVetoMonitor.Stop();
                layout.SetClosing(false, RetryPrimary);
            }
            else if (!closeVetoMonitor.IsRunning)
            {
                // WinUI has no event for a deferred close veto.
                closeVetoMonitor.Start();
            }
        }

        void CheckForCloseVeto(DispatcherQueueTimer sender, object args)
        {
            UpdatePrimaryRetry();
        }

        async Task ValidateRetryAsync(ContentDialogClosingEventArgs args, ContentDialogClosingDeferral deferral)
        {
            try
            {
                await Task.Yield();
                if (activeRetry?.Deferral != deferral)
                {
                    return;
                }

                var accepted = await layout.ValidatePrimaryActionAsync();
                if (activeRetry?.Deferral != deferral)
                {
                    return;
                }

                if (accepted)
                {
                    closeOutcome = (args, ContentDialogResult.Primary, null);
                }
                else
                {
                    rejectedRetry = args;
                    args.Cancel = true;
                }
            }
            catch (Exception error)
            {
                if (activeRetry?.Deferral == deferral)
                {
                    closeOutcome = (args, ContentDialogResult.None, ExceptionDispatchInfo.Capture(error));
                }
            }
            finally
            {
                if (activeRetry?.Deferral == deferral)
                {
                    activeRetry = null;
                    deferral.Complete();
                    UpdatePrimaryRetry();
                }
            }
        }

        void Complete(ContentDialogResult answer)
        {
            RequestClose(answer);
        }

        void Fail(Exception error)
        {
            RequestClose(ContentDialogResult.None, ExceptionDispatchInfo.Capture(error));
        }

        void QueueOpened()
        {
            if (!opened || !layout.IsLoaded || openingNotificationQueued)
            {
                return;
            }

            openingNotificationQueued = dialog.DispatcherQueue.TryEnqueue(
                DispatcherQueuePriority.Low, () =>
                {
                    if (completed)
                    {
                        return;
                    }

                    if (!layout.IsLoaded)
                    {
                        openingNotificationQueued = false;
                        return;
                    }

                    try
                    {
                        layout.NotifyOpened();
                    }
                    catch (Exception error)
                    {
                        Fail(error);
                    }
                });
        }

        void OnLayoutLoaded(object sender, RoutedEventArgs args)
        {
            QueueOpened();
        }

        void OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args)
        {
            opened = true;
            QueueOpened();
        }

        void StopPresentation()
        {
            if (completed)
            {
                return;
            }

            completed = true;
            closeVetoMonitor.Stop();
            var retry = activeRetry;
            activeRetry = null;
            layout.CancelPendingValidation();
            retry?.Deferral.Complete();
        }

        void OnOwnerDestroying()
        {
            closeOutcome = null;
            rejectedRetry = null;
            StopPresentation();
        }

        void OnClosed(ContentDialog sender, ContentDialogClosedEventArgs args)
        {
            if (rejectedRetry?.Cancel != false)
            {
                BeginModalClose(root);
            }

            StopPresentation();
        }

        void OnClosing(ContentDialog sender, ContentDialogClosingEventArgs args)
        {
            if (completed)
            {
                return;
            }

            if (closeRequest is null && !layout.CanDismiss)
            {
                args.Cancel = true;
                return;
            }

            pendingClose = args;
            rejectedRetry = null;
            closeOutcome = null;
            layout.SetClosing(true);
            if (closeRequest is { } request)
            {
                // Hide raises Closing only when no native close is in progress.
                if (request.Revalidate)
                {
                    var deferral = args.GetDeferral();
                    activeRetry = (args, deferral);
                    _ = ValidateRetryAsync(args, deferral);
                    return;
                }

                closeOutcome = (args, request.Result, request.Error);
                layout.CancelPendingValidation();
            }

            UpdatePrimaryRetry();
        }

        UpdateSize(root, null);
        UpdateName();
        root.Changed += UpdateSize;
        layout.PresentationChanged += UpdateName;
        layout.Completed += Complete;
        layout.PresentationFailed += Fail;
        layout.Loaded += OnLayoutLoaded;
        closeVetoMonitor.Tick += CheckForCloseVeto;
        dialog.Opened += OnOpened;
        dialog.Closing += OnClosing;
        try
        {
            while (true)
            {
                completed = false;
                await this.ShowContentDialogAsync(dialog, root, OnOwnerDestroying, OnClosed);
                if (rejectedRetry?.Cancel != false || !this._owner.IsLoaded || this._owner.XamlRoot != root)
                {
                    break;
                }

                // A later native deferral overrode the validator's veto.
                pendingClose = null;
                rejectedRetry = null;
                layout.SetClosing(false, RetryPrimary);
            }

            if (closeOutcome is { } outcome && !outcome.Args.Cancel)
            {
                outcome.Error?.Throw();
                return outcome.Result;
            }

            return ContentDialogResult.None;
        }
        finally
        {
            dialog.Opened -= OnOpened;
            dialog.Closing -= OnClosing;
            closeVetoMonitor.Tick -= CheckForCloseVeto;
            StopPresentation();
            root.Changed -= UpdateSize;
            layout.PresentationChanged -= UpdateName;
            layout.Completed -= Complete;
            layout.PresentationFailed -= Fail;
            layout.Loaded -= OnLayoutLoaded;
            dialog.Content = null;
            host.Child = null;
        }
    }

    internal static AppWindow GetWindowOwner(WindowId? ownerId)
    {
        return ownerId is { } id && AppWindow.GetFromWindowId(id) is { } owner
            ? owner
            : throw new InvalidOperationException("The dialog owner must be hosted in a desktop window.");
    }

    private async Task<ContentDialogResult> ShowWindowCoreAsync(DialogLayout layout, XamlRoot root, Size initialSize, bool isModal)
    {
        var owner = GetWindowOwner(root.ContentIslandEnvironment?.AppWindowId);
        var ownerHandle = Win32Interop.GetWindowFromWindowId(owner.Id);
        if (ownerHandle == 0)
        {
            throw new InvalidOperationException("The dialog owner must have a valid desktop window handle.");
        }

        if (isModal && !ActiveModalWindows.TryAdd(ownerHandle, 0))
        {
            throw new InvalidOperationException("A modal dialog is already open for this owner window.");
        }

        try
        {
            return await this.ShowOwnedWindowAsync(layout, owner, ownerHandle, root, initialSize, isModal);
        }
        finally
        {
            if (isModal)
            {
                ActiveModalWindows.TryRemove(ownerHandle, out _);
            }
        }
    }

    private async Task<ContentDialogResult> ShowOwnedWindowAsync(
        DialogLayout layout,
        AppWindow owner,
        nint ownerHandle,
        XamlRoot root,
        Size initialSize,
        bool isModal)
    {
        var useCustomTitleBar = AppWindowTitleBar.IsCustomizationSupported();
        var host = new Grid
        {
            TabFocusNavigation = KeyboardNavigationMode.Cycle,
            RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition() },
        };
        var bodyHost = new Border();
        Grid.SetRow(bodyHost, 1);
        var caption = useCustomTitleBar ? new TitleBar { Height = CaptionHeight } : null;
        Button? captionHelp = null;
        XamlRoot? captionRoot = null;
        InputNonClientPointerSource? captionInput = null;
        var window = new Window();
        DialogWindowHeight? autoHeight = null;
        DialogSmokeOverlay? smokeOverlay = null;
        Action? stopFollowingTheme = null;
        var dismissShortcut = new KeyboardAccelerator { Key = VirtualKey.Escape };
        host.KeyboardAccelerators.Add(dismissShortcut);
        var dispatcher = window.DispatcherQueue;
        DispatcherQueueTimer? revealTimeout = null;
        var completion = new TaskCompletionSource<ContentDialogResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var result = ContentDialogResult.None;
        var closing = false;
        var closed = false;
        var ownerClosing = false;
        var observingOwner = false;
        var watchingOwner = false;
        var restoreOwnerInput = false;
        ExceptionDispatchInfo? presentationError = null;
        nint handle = 0;
        var canDismiss = true;

        void Complete(ContentDialogResult answer)
        {
            if (!closing && !closed)
            {
                closing = true;
                result = answer;
                layout.CancelPendingValidation();
                ReturnToOwner();
                if (!closed && !ownerClosing)
                {
                    window.Close();
                }
            }
        }

        void Fail(Exception error)
        {
            if (!closing && !closed)
            {
                presentationError = ExceptionDispatchInfo.Capture(error);
                Complete(ContentDialogResult.None);
            }
        }

        void RestoreOwnerInput()
        {
            smokeOverlay?.Hide();
            if (restoreOwnerInput && !ownerClosing)
            {
                restoreOwnerInput = false;
                BeginModalClose(root);
                DialogWindowNative.SetEnabled(ownerHandle, true);
            }
        }

        void OnWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
        {
            if (!closing && !layout.CanDismiss)
            {
                args.Cancel = true;
            }
        }

        void OnWindowClosed(object sender, WindowEventArgs args)
        {
            closing = true;
            ReturnToOwner();
            // Start the Windows transition while the last XAML frame is still intact.
            window.AppWindow.Hide();
        }

        void ReturnToOwner()
        {
            var returnActivation = !ownerClosing && DialogWindowNative.IsActive(handle);
            RestoreOwnerInput();
            if (returnActivation && !ownerClosing && DialogWindowNative.IsEnabled(ownerHandle))
            {
                DialogWindowNative.Activate(ownerHandle);
            }
        }

        void OnEscapeInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        {
            args.Handled = true;
            if (layout.CanDismiss)
            {
                Complete(ContentDialogResult.None);
            }
        }

        void UpdateSmokeOverlay()
        {
            if (isModal && layout.IsLoaded && layout.ShowSmokeOverlay && layout.SmokeOverlayBrush is { } brush)
            {
                smokeOverlay ??= new DialogSmokeOverlay(root);
                smokeOverlay.Show(brush);
            }
            else
            {
                smokeOverlay?.Hide();
            }
        }

        void UpdateAutoHeight()
        {
            if (layout.AutoSizeWindowHeight && layout.IsLoaded)
            {
                autoHeight ??= new DialogWindowHeight(
                    window.AppWindow, host.RowDefinitions[1], bodyHost, initialSize.Height, caption?.Height ?? 0);
            }
            else
            {
                autoHeight?.Dispose();
                autoHeight = null;
            }
        }

        void UpdateWindow()
        {
            if (closing || closed)
            {
                return;
            }

            UpdateSmokeOverlay();
            UpdateAutoHeight();
            window.Title = layout.WindowTitle ?? layout.FormattedTitle;
            if (caption is not null)
            {
                caption.Title = window.Title;
                caption.IconSource = layout.WindowIconSource;
                caption.Background = layout.HeaderBackground;
                if (layout.HelpButtonCommand is { } command)
                {
                    // Keep the caption controls aligned to the physical Windows buttons.
                    caption.FlowDirection = FlowDirection.LeftToRight;
                    if (captionHelp is null)
                    {
                        captionHelp = DialogHeader.CreateHelpButton();
                        captionHelp.Loaded += OnCaptionHelpLoaded;
                        captionHelp.LayoutUpdated += OnCaptionHelpLayoutUpdated;
                    }

                    DialogHeader.UpdateHelp(captionHelp, command, layout.HelpButtonCommandParameter, layout.HelpButtonText);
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
                    }

                    caption.ClearValue(FrameworkElement.FlowDirectionProperty);
                }
            }

            if (canDismiss != layout.CanDismiss)
            {
                canDismiss = layout.CanDismiss;
                DialogWindowNative.SetCloseEnabled(handle, canDismiss);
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
            if (closing
                || closed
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
            captionInput ??= InputNonClientPointerSource.GetForWindowId(window.AppWindow.Id);
            var current = captionInput.GetRegionRects(NonClientRegionKind.Passthrough);
            if (current.Length != 1 || !current[0].Equals(region))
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
            if (!closing && !closed && captionHelp is { IsLoaded: true } && captionRoot is not null)
            {
                ApplyCaptionMetrics(captionHelp, window.AppWindow.TitleBar, captionRoot.RasterizationScale);
            }
        }

        void UpdateTitleBarTheme(FrameworkElement sender, object args)
        {
            window.AppWindow.TitleBar.PreferredTheme = host.ActualTheme switch
            {
                ElementTheme.Light => TitleBarTheme.Light,
                ElementTheme.Dark => TitleBarTheme.Dark,
                _ => TitleBarTheme.UseDefaultAppMode
            };
        }

        void OnOwnerDestroying(AppWindow sender, object args)
        {
            ownerClosing = true;
            closing = true;
            smokeOverlay?.Hide();
            if (!closed && DialogWindowNative.IsAlive(handle) && dispatcher.TryEnqueue(CloseAfterOwner))
            {
                return;
            }

            completion.TrySetResult(result);
        }

        void CloseAfterOwner()
        {
            if (closed || !DialogWindowNative.IsAlive(handle))
            {
                completion.TrySetResult(result);
                return;
            }

            try
            {
                window.Close();
            }
            catch (Exception error)
            {
                completion.TrySetException(error);
            }
        }

        void OnWindowDestroying(AppWindow sender, object args)
        {
            closing = true;
            closed = true;
            autoHeight?.Dispose();
            RestoreOwnerInput();
            completion.TrySetResult(result);
        }

        void OnLayoutLoaded(object sender, RoutedEventArgs args)
        {
            layout.Loaded -= OnLayoutLoaded;
            if (closing || closed)
            {
                return;
            }

            UpdateSmokeOverlay();
            FitWindowWidth(window.AppWindow, owner, layout, initialSize);
            UpdateAutoHeight();
            if (revealTimeout is not null)
            {
                // Rendered is shared by the UI thread, so wait until this layout has loaded.
                CompositionTarget.Rendered += RevealWindow;
                return;
            }

            QueueOpened();
        }

        void StopWaitingForFrame()
        {
            if (revealTimeout is not null)
            {
                CompositionTarget.Rendered -= RevealWindow;
                revealTimeout.Stop();
                revealTimeout.Tick -= RevealWindow;
                revealTimeout = null;
            }
        }

        void RevealWindow(object? sender, object args)
        {
            if (revealTimeout is null || closing || closed)
            {
                return;
            }

            // Wait for the resized frame without delaying the fallback timer.
            if (!ReferenceEquals(sender, revealTimeout) && autoHeight?.FitContent() == true)
            {
                return;
            }

            StopWaitingForFrame();
            var hr = this._setCloaked(handle, false);
            if (hr < 0)
            {
                Fail(
                    new InvalidOperationException(
                        $"The dialog window could not be shown (HRESULT 0x{hr:X8}).", Marshal.GetExceptionForHR(hr, -1)));
                return;
            }

            if (layout.IsLoaded)
            {
                QueueOpened();
            }
        }

        void QueueOpened()
        {
            layout.DispatcherQueue.TryEnqueue(
                DispatcherQueuePriority.Low, () =>
                {
                    if (closing || closed || !layout.IsLoaded)
                    {
                        return;
                    }

                    try
                    {
                        layout.NotifyOpened();
                    }
                    catch (Exception error)
                    {
                        Fail(error);
                    }
                });
        }

        layout.Completed += Complete;
        layout.PresentationFailed += Fail;
        layout.PresentationChanged += UpdateWindow;
        layout.Loaded += OnLayoutLoaded;
        window.Closed += OnWindowClosed;
        dismissShortcut.Invoked += OnEscapeInvoked;
        try
        {
            handle = WindowNative.GetWindowHandle(window);
            DialogWindowNative.WatchOwner(ownerHandle, handle);
            watchingOwner = true;
            DialogWindowNative.SetOwner(handle, ownerHandle);
            owner.Destroying += OnOwnerDestroying;
            observingOwner = true;

            var appWindow = window.AppWindow;
            appWindow.SetPresenter(OverlappedPresenter.CreateForDialog());
            appWindow.Closing += OnWindowClosing;
            appWindow.Destroying += OnWindowDestroying;
            if (this._setCloaked(handle, true) >= 0)
            {
                // Never leave an invisible modal blocking the owner if rendering is suspended.
                revealTimeout = dispatcher.CreateTimer();
                revealTimeout.Interval = TimeSpan.FromSeconds(1);
                revealTimeout.IsRepeating = false;
                revealTimeout.Tick += RevealWindow;
            }

            stopFollowingTheme = this.FollowOwnerTheme(host);
            this.BindOwnerProperty(host, FrameworkElement.FlowDirectionProperty, nameof(FrameworkElement.FlowDirection));
            host.SetBinding(Panel.BackgroundProperty, new Binding { Source = layout, Path = new PropertyPath(nameof(Control.Background)) });
            bodyHost.Child = layout;
            host.Children.Add(bodyHost);
            window.Content = host;
            if (caption is not null)
            {
                AutomationProperties.SetAutomationId(caption, "DialogTitleBar");
                host.Children.Insert(0, caption);
                window.ExtendsContentIntoTitleBar = true;
                window.SetTitleBar(caption);
                var titleBar = appWindow.TitleBar;
                host.ActualThemeChanged += UpdateTitleBarTheme;
                UpdateTitleBarTheme(host, EventArgs.Empty);
                titleBar.ButtonBackgroundColor = Colors.Transparent;
                titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
            }

            UpdateWindow();
            PositionWindow(appWindow, owner, root.RasterizationScale, initialSize);
            if (isModal && DialogWindowNative.IsEnabled(ownerHandle))
            {
                restoreOwnerInput = true;
                DialogWindowNative.SetEnabled(ownerHandle, false);
            }

            if (!ownerClosing && !closed)
            {
                revealTimeout?.Start();
                window.Activate();
            }

            var answer = await completion.Task;
            presentationError?.Throw();
            return answer;
        }
        finally
        {
            StopWaitingForFrame();
            autoHeight?.Dispose();
            layout.Completed -= Complete;
            layout.PresentationFailed -= Fail;
            layout.PresentationChanged -= UpdateWindow;
            layout.Loaded -= OnLayoutLoaded;
            window.Closed -= OnWindowClosed;
            dismissShortcut.Invoked -= OnEscapeInvoked;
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

            closing = true;
            try
            {
                RestoreOwnerInput();
                if (!closed && !ownerClosing)
                {
                    window.Close();
                }
            }
            finally
            {
                if (observingOwner && !ownerClosing)
                {
                    owner.Destroying -= OnOwnerDestroying;
                }

                if (watchingOwner)
                {
                    DialogWindowNative.UnwatchOwner(ownerHandle, handle);
                }

                host.ClearValue(Panel.BackgroundProperty);
                bodyHost.Child = null;
            }
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ContentPresenter))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Grid))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    private static void ApplyCaptionMetrics(Button help, AppWindowTitleBar titleBar, double scale)
    {
        if (VisualTreeHelper.GetParent(help) is ContentPresenter { Name: "PART_RightHeaderPresenter" } presenter
            && VisualTreeHelper.GetParent(presenter) is Grid { Name: "PART_LayoutRoot" } grid
            && Grid.GetColumn(presenter) == grid.ColumnDefinitions.Count - 3)
        {
            // The stock title bar adds a drag column and uses physical pixels for XAML insets.
            var rightInset = titleBar.RightInset / scale;
            grid.MaxHeight = CaptionHeight;
            grid.ColumnDefinitions[0].Width = new GridLength(titleBar.LeftInset / scale);
            grid.ColumnDefinitions[^2].Width = new GridLength(0);
            grid.ColumnDefinitions[^1].Width = new GridLength(rightInset);
            help.Width = Math.Max(CaptionHeight, rightInset);

            // Include the unused star-sized content column so the title trims before Help.
            if (grid.FindName("PART_TitleText") is TextBlock title && Grid.GetColumn(title) < Grid.GetColumn(presenter))
            {
                Grid.SetColumnSpan(title, Grid.GetColumn(presenter) - Grid.GetColumn(title));
            }
        }
    }

    private static void FitWindowWidth(AppWindow window, AppWindow owner, DialogLayout layout, Size initialSize)
    {
        var width = layout.PreferredWidth;
        if (width is not (> 0 and < double.PositiveInfinity))
        {
            if (!layout.AutoSizeWindowWidth)
            {
                return;
            }

            layout.Measure(new Size(initialSize.Width, double.PositiveInfinity));
            width = Math.Max(320, layout.DesiredSize.Width);
        }

        // The layout occupies the client area, while MoveAndResize includes the window frame.
        var scale = layout.XamlRoot.RasterizationScale;
        var frame = window.Size.Width - window.ClientSize.Width;
        PositionWindow(window, owner, scale, new Size(Math.Min(width, initialSize.Width) + frame / scale, initialSize.Height));
    }

    private static void PositionWindow(AppWindow window, AppWindow owner, double scale, Size initialSize)
    {
        var display = DisplayArea.GetFromWindowId(owner.Id, DisplayAreaFallback.Nearest);
        var ownerPosition = owner.Position;
        var ownerSize = owner.Size;
        var ownerBounds = new RectInt32(ownerPosition.X, ownerPosition.Y, ownerSize.Width, ownerSize.Height);
        window.MoveAndResize(GetWindowBounds(ownerBounds, display.OuterBounds, display.WorkArea, scale, initialSize));
    }

    internal static RectInt32 GetWindowBounds(RectInt32 owner, RectInt32 display, RectInt32 work, double scale, Size initialSize)
    {
        var left = display.X + work.X;
        var top = display.Y + work.Y;
        var width = (int)Math.Clamp(Math.Ceiling(initialSize.Width * scale), 1, work.Width);
        var height = (int)Math.Clamp(Math.Ceiling(initialSize.Height * scale), 1, work.Height);
        return new RectInt32(
            Math.Clamp(owner.X + (owner.Width - width) / 2, left, left + work.Width - width),
            Math.Clamp(owner.Y + (owner.Height - height) / 2, top, top + work.Height - height), width, height);
    }

    private sealed class ModalPresentation
    {
        public bool IsClosing { get; set; }

        public TaskCompletionSource? Next { get; set; }
    }
}
