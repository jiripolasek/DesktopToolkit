// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;

namespace PackageConsumer;

public partial class App
{
    [WinRT.DynamicWindowsRuntimeCast(typeof(Button))]
    private static async Task VerifyDialogsAsync(FrameworkElement owner)
    {
        var dialog = new Dialog("Preview", "Review the changes.") { XamlRoot = owner.XamlRoot };
        dialog.Opened += (_, _) => dialog.Hide();
        if (await dialog.ShowAsync() != ContentDialogResult.None || dialog.CloseButtonText != "Cancel")
            throw new InvalidOperationException("The bundled dialog did not load its default resources.");

        var confirmation = new Dialog
        {
            XamlRoot = owner.XamlRoot,
            Title = "Apply changes?",
            Severity = DialogSeverity.Informational,
            PrimaryButtonText = "Apply",
            DefaultButton = ContentDialogButton.Primary,
            StretchButtons = true
        };
        var result = confirmation.ShowAsync().AsTask();
        var button = (Button)await WaitFor(confirmation, "PrimaryButton", element => element is Button { Content: "Apply", IsEnabled: true });
        if (result.IsCompleted)
            throw new InvalidOperationException("The bundled confirmation closed before its primary action.");
        ((IInvokeProvider)new ButtonAutomationPeer(button)).Invoke();
        if (await result.WaitAsync(TimeSpan.FromSeconds(10)) != ContentDialogResult.Primary)
            throw new InvalidOperationException("The bundled dialog lost its action.");

        Console.WriteLine("PASS Bundled Dialog resources and actions.");
    }
}
