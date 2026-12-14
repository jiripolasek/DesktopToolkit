// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace PackageConsumer;

public partial class App
{
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Button))]
    private async Task VerifyNavigationAsync()
    {
        var veto = true;
        var menu = new Flyout { Content = new Button { Content = "Other location" } };
        menu.Closing += (_, args) => args.Cancel = veto;
        var bar = new BreadcrumbsBar { IsRootMenuVisible = true, ItemsSource = new[] { new BreadcrumbItem("Home") } };
        bar.MenuOpening += (_, args) => args.Flyout = menu;
        var box = new Omnibox { Text = "Home", IsDisplayModeEnabled = true, DisplayContent = bar };
        this._window.Content = box;
        this._window.Activate();
        await WaitUntilAsync(() => Find(bar, "BreadcrumbRoots") is Button { ActualWidth: > 0 });
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(Find(bar, "BreadcrumbRoots")!);
        var menuPattern = (IExpandCollapseProvider)peer.GetPattern(PatternInterface.ExpandCollapse);
        menuPattern.Expand();
        await WaitUntilAsync(() => menu.IsOpen && menuPattern.ExpandCollapseState == ExpandCollapseState.Expanded);
        box.BeginEdit(new OmniboxScope("@other", "Other"));
        if (box.IsEditing || box.QueryText != "Home" || box.ActiveScope is not null || !menu.IsOpen)
            throw new InvalidOperationException("Vetoed dismissal changed the mode, draft or active scope.");
        veto = false;
        menuPattern.Collapse();
        await WaitUntilAsync(() => !menu.IsOpen && menuPattern.ExpandCollapseState == ExpandCollapseState.Collapsed);
        if (box.IsEditing)
            throw new InvalidOperationException("A later dismissal resumed a vetoed edit.");
        menuPattern.Expand();
        await WaitUntilAsync(() => menu.IsOpen && menuPattern.ExpandCollapseState == ExpandCollapseState.Expanded);
        box.BeginEdit();
        await WaitUntilAsync(() => !menu.IsOpen && box.IsEditing &&
            FocusManager.GetFocusedElement(box.XamlRoot) is TextBox { Text: "Home" });
        Console.WriteLine("PASS Breadcrumb menu veto and editor focus");
    }

    private static async Task WaitUntilAsync(Func<bool> ready)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!ready())
        {
            if (DateTime.UtcNow >= deadline)
                throw new TimeoutException("The navigation control did not reach the expected menu or focus state.");
            await Task.Delay(20);
        }
    }
}
