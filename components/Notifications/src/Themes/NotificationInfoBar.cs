// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Themes;

/// <summary>Provides native InfoBar presentation while the notification host owns announcements.</summary>
/// <remarks>
/// Used by the default native card template. Its automation peer avoids duplicate native announcements
/// for entries outside the stack's presented viewport.
/// </remarks>
public sealed partial class NotificationInfoBar : InfoBar
{
    private Button? _closeButton;
    private NotificationCardTemplateSettings? _settings;

    /// <inheritdoc/>
    [WinRT.DynamicWindowsRuntimeCast(typeof(Button))]
    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        this._closeButton = this.GetTemplateChild("CloseButton") as Button;
        this.RefreshCloseButton();
    }

    internal Button? GetCloseButton()
    {
        this.ApplyTemplate();
        return this._closeButton;
    }

    internal void UpdateCloseButton(NotificationCardTemplateSettings settings)
    {
        this._settings = settings;
        this.RefreshCloseButton();
    }

    private void RefreshCloseButton()
    {
        if (this._closeButton is { } button && this._settings is { } settings)
        {
            AutomationProperties.SetName(button, settings.DismissNotificationText);
            ToolTipService.SetToolTip(button, settings.DismissLabel);
        }
    }

    // A native InfoBar peer would also announce entries outside the expanded stack's viewport.
    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new NotificationInfoBarAutomationPeer(this);
    }

    private sealed partial class NotificationInfoBarAutomationPeer : FrameworkElementAutomationPeer
    {
        internal NotificationInfoBarAutomationPeer(NotificationInfoBar owner)
            : base(owner)
        {
        }

        protected override string GetClassNameCore()
        {
            return nameof(InfoBar);
        }

        protected override AutomationControlType GetAutomationControlTypeCore()
        {
            return AutomationControlType.StatusBar;
        }
    }
}
