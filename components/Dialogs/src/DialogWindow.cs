// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Retains only the hidden window and its chrome between modal presentations.</summary>
internal sealed class DialogWindow
{
    internal const double CaptionHeight = 32;

    [ThreadStatic]
    private static Dictionary<ulong, DialogWindow>? _idle;

    private readonly AppWindow _owner;
    private readonly ulong _ownerId;
    private readonly nint _ownerHandle;
    private readonly nint _handle;
    private readonly OverlappedPresenter _presenter = OverlappedPresenter.CreateForDialog();
    private WindowSettings _defaults;

    internal Grid Host { get; } = new()
    {
        TabFocusNavigation = KeyboardNavigationMode.Cycle,
        RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition() },
    };

    internal TitleBar? Caption { get; } = AppWindowTitleBar.IsCustomizationSupported() ? new TitleBar { Height = CaptionHeight } : null;

    internal Window Window { get; } = new();

    internal AppWindow AppWindow { get; }

    private DialogWindow(AppWindow owner)
    {
        this._owner = owner;
        this._ownerId = owner.Id.Value;
        this._ownerHandle = Win32Interop.GetWindowFromWindowId(owner.Id);
        this.AppWindow = this.Window.AppWindow;
        this._handle = Win32Interop.GetWindowFromWindowId(this.AppWindow.Id);
    }

    internal static DialogWindow Acquire(AppWindow owner, bool isModal)
    {
        if (isModal && _idle?.GetValueOrDefault(owner.Id.Value) is { } idle)
        {
            var reusable = idle.CanReuse();
            idle.Detach();
            if (reusable)
            {
                return idle;
            }

            idle.Window.Close();
        }

        return new DialogWindow(owner);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    internal void Prepare()
    {
        if (this.Window.Content is not null)
        {
            return;
        }

        this._presenter.IsResizable = true;
        this.AppWindow.SetPresenter(this._presenter);
        this._defaults = this.ReadSettings();
        if (this.Caption is { } caption)
        {
            this.Host.Resources.MergedDictionaries.Add(DialogStyles.CreateSurfaceResources());
            caption.Style = (Style)this.Host.Resources["DialogWindowTitleBarStyle"];
            AutomationProperties.SetAutomationId(caption, "DialogTitleBar");
            Canvas.SetZIndex(caption, 1);
        }
    }

    internal void Attach(Border body)
    {
        this.Host.Children.Add(body);
        if (this.Window.Content is not null)
        {
            return;
        }

        this.Window.Content = this.Host;
        if (this.Caption is { } caption)
        {
            this.Host.Children.Insert(0, caption);
            this.Window.ExtendsContentIntoTitleBar = true;
            this.Window.SetTitleBar(caption);
            this.AppWindow.TitleBar.ButtonBackgroundColor = Colors.Transparent;
            this.AppWindow.TitleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        }
    }

    // A caller can customize the existing presenter without replacing it.
    private WindowSettings ReadSettings() => new(
        this.AppWindow.IsShownInSwitchers,
        this._presenter.HasBorder,
        this._presenter.HasTitleBar,
        this._presenter.IsAlwaysOnTop,
        this._presenter.IsMaximizable,
        this._presenter.IsMinimizable,
        this._presenter.IsModal,
        this._presenter.IsResizable,
        this._presenter.PreferredMinimumWidth,
        this._presenter.PreferredMinimumHeight,
        this._presenter.PreferredMaximumWidth,
        this._presenter.PreferredMaximumHeight);

    private bool CanReuse()
    {
        return DialogWindowNative.IsAlive(this._ownerHandle) && DialogWindowNative.IsEnabled(this._handle)
            && !this.AppWindow.IsVisible && !DialogWindowNative.HasOwnedWindows(this._handle)
            && this.AppWindow.Presenter == this._presenter && this._presenter.State == OverlappedPresenterState.Restored
            && this.ReadSettings() == this._defaults
            && this.Window.Content == this.Host && this.Host.DataContext is null && this.Host.XamlRoot is { } root
            && this.Host.Children.Count == (this.Caption is null ? 0 : 1)
            && (this.Caption is null || this.Host.Children[0] == this.Caption)
            && VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Count == 0;
    }

    internal bool TryPark()
    {
        this.Window.Title = string.Empty;
        if (this.Caption is { } caption)
        {
            caption.Title = string.Empty;
            caption.IconSource = null;
            caption.RightHeader = null;
            caption.ClearValue(FrameworkElement.FlowDirectionProperty);
            this.AppWindow.TitleBar.PreferredTheme = TitleBarTheme.UseDefaultAppMode;
        }

        this._presenter.PreferredMaximumWidth = null;
        this._presenter.PreferredMaximumHeight = null;
        if (!this.CanReuse() || !(_idle ??= []).TryAdd(this._ownerId, this))
        {
            return false;
        }

        try
        {
            this._owner.Destroying += this.OnOwnerDestroying;
            this.AppWindow.Destroying += this.OnWindowDestroying;
            return true;
        }
        catch
        {
            this.Detach();
            throw;
        }
    }

    private void Detach()
    {
        if (_idle?.GetValueOrDefault(this._ownerId) != this)
        {
            return;
        }

        _idle.Remove(this._ownerId);
        this._owner.Destroying -= this.OnOwnerDestroying;
        this.AppWindow.Destroying -= this.OnWindowDestroying;
        DialogWindowNative.UnwatchOwner(this._ownerHandle, this._handle);
    }

    private void OnWindowDestroying(AppWindow sender, object args) => this.Detach();

    private void OnOwnerDestroying(AppWindow sender, object args)
    {
        this.Detach();
        // The native watch has detached the HWND. Finish closing the WinUI window on its dispatcher.
        if (!this.Window.DispatcherQueue.TryEnqueue(CloseWindow))
        {
            CloseWindow();
        }

        void CloseWindow()
        {
            if (DialogWindowNative.IsAlive(this._handle))
            {
                this.Window.Close();
            }
        }
    }

    private readonly record struct WindowSettings(
        bool IsShownInSwitchers,
        bool HasBorder,
        bool HasTitleBar,
        bool IsAlwaysOnTop,
        bool IsMaximizable,
        bool IsMinimizable,
        bool IsModal,
        bool IsResizable,
        int? MinimumWidth,
        int? MinimumHeight,
        int? MaximumWidth,
        int? MaximumHeight);
}
