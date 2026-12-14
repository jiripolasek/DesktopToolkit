# JPSoftworks Desktop Toolkit - In-App Notifications

Place a `NotificationHost` over a WinUI 3 content region and attach a
`NotificationSession`. Show transient notifications or persistent alerts with
severity, asynchronous actions, progress, and recent-message history.

- `JPSoftworks.DesktopToolkit.Notifications` contains the notification model, service, and session.
- `JPSoftworks.DesktopToolkit.Controls` contains the host and card controls.

In a WinUI 3 app targeting .NET 8, 10, or 11, put this host last in a bounded `Grid` over the content.

```xml
<controls:NotificationHost xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls"
                           x:Name="Notifications" />
```

After `InitializeComponent()` in the window, attach a session and show a timed success message.

```csharp
using JPSoftworks.DesktopToolkit.Notifications;

// In the window's constructor
var session = new NotificationSession();
Notifications.Session = session;
Closed += (_, _) =>
{
    Notifications.Session = null;
    session.Dispose();
};
session.Show(new Notification { Title = "Draft saved", Severity = NotificationSeverity.Success });
```

For progress, call `var export = session.ShowProgress(new Notification { Title = "Exporting" });`
and pass `export.Progress` to the worker. Use `export.Update(...)` to show the result.

Use the default Fluent 2 style or merge a preset such as
`ms-appx:///JPSoftworks.DesktopToolkit.Controls.Notifications/Themes/Presets/Compact.xaml`
in page or app resources. The package also includes Accent Rail, Native InfoBar, Minimal, and Acrylic.

[Setup and examples](https://desktoptoolkit.jiripolasek.com/components/notifications/)

Licensed under the [Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0).
