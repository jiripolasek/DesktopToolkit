# In-App Notifications

Layer notifications over a WinUI 3 window or a bounded part of a page. Use timed notices for routine feedback and
persistent alerts for messages that users may need to act on. Each session has an expandable stack and in-memory history.

Use WinUI `InfoBar` for one message in the page layout. Use `NotificationHost` when several messages share
an overlay and the app needs to update or dismiss individual entries. The host stays inside its XAML root.
For a separate desktop window, see [Toast Windows](../../Toasts/src/README.md).

## Requirements

- Windows 10 version 2004 (build 19041) or later
- A WinUI 3 app targeting .NET 8, .NET 10, or .NET 11
- Windows App SDK WinUI 1.8.260224000 or later

## Installation

Notifications requires preview.6 or later. If your feed offers the package, run this command in your
app project directory.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls.Notifications --prerelease
```

If the package is unavailable, build Notifications and Core together. Notifications needs localization
access that Core preview.5 lacks. Give both packages a shared, unique local version so NuGet can
distinguish them from previously restored packages.

```powershell
# From the toolkit repository root
$catalog = ./eng/Get-Components.ps1
$notifications = $catalog | Where-Object slug -eq 'notifications'
$core = $catalog | Where-Object slug -eq 'core'
$version = "$($notifications.version).local.$(Get-Date -Format yyyyMMddHHmmss)"
foreach ($component in $core, $notifications) {
    dotnet pack $component.project -c Release -p:Platform=x64 "-p:Version=$version" -o artifacts/packages
    if ($LASTEXITCODE) { throw "Packing $($component.slug) failed." }
}
```

Add the checkout's `artifacts/packages` directory to your NuGet sources alongside nuget.org. Then switch to
your WinUI app project in the same PowerShell session. If the app references Core directly, update it to
the same local version.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls.Notifications --version $version
```

Import `JPSoftworks.DesktopToolkit.Controls` for the WinUI controls and `JPSoftworks.DesktopToolkit.Notifications`
for the session and models.

## Native AOT publishing

Notifications includes compiled XAML and WinRT metadata for each supported target framework. Bind `Session` with
`x:Bind` or assign it in code. Keep the Windows App SDK resource packaging targets enabled in the consuming app.

The unpackaged, self-contained publish checks use `PublishAot=true`, `EnableMsixTooling=true`, and
`ProjectPriFileName=resources.pri`. The output contains the app's resource index alongside the executable and the
notification templates under `JPSoftworks.DesktopToolkit.Controls.Notifications/Themes/`. Publish and distribute
the complete directory. [Windows App SDK project properties](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/project-properties)

## Add a notification host

Place the host last in a bounded `Grid` cell over the area where notifications should appear. Its size follows the
cell and its default position is `BottomRight`. The control automatically uses its library theme.

```xml
<Grid
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls">
    <ContentPresenter x:Name="Workspace" />
    <controls:NotificationHost x:Name="Notifications" />
</Grid>
```

Create one session per window or independent notification region. Attach one host per session on the UI thread.
Set `Session` in code or bind it with `Session="{x:Bind ViewModel.Notifications, Mode=OneWay}"`. The binding source
should expose a `NotificationSession` property and raise property change notifications if it replaces the session.

Update `IsWindowActive` on window activation or bind it to a Boolean property on your view model.
The host pauses expiry while inactive. Unloading stops presentation and reloading resumes it.
Set `Session` to null to detach and clear the overlay. The app owns the session and disposes it when
its window closes.

```csharp
using JPSoftworks.DesktopToolkit.Notifications;
using Microsoft.UI.Xaml;
using System;
using Windows.UI.ViewManagement;

// In the window's constructor, after InitializeComponent():
var session = new NotificationSession(TimeSpan.FromSeconds(new UISettings().MessageDuration));
this.Notifications.Session = session;
this.Activated += (_, args) =>
    this.Notifications.IsWindowActive = args.WindowActivationState != WindowActivationState.Deactivated;
this.Closed += (_, _) =>
{
    this.Notifications.Session = null;
    session.Dispose();
};

session.Show(new Notification
{
    Title = "Draft saved",
    Severity = NotificationSeverity.Success,
});
```

You should see a **Draft saved** card at the bottom right. The default lifetime is five seconds. The optional
minimum above extends it to respect the Windows message duration preference. The host counts only time in view.
Hover, keyboard focus, expanded stack review, and open notification history pause expiry.

## Persistent alerts and actions

Set `Duration = null` for a persistent alert. The severity supplies a semantic icon and accessibility label. Use a
`Key` to replace an active notification for the same condition. A custom `DismissLabel` changes the dismiss text.

```csharp
session.Show(new Notification
{
    Key = "sync",
    Title = "Sync paused",
    Message = "Retry to upload local changes.",
    Severity = NotificationSeverity.Warning,
    Duration = null,
    DismissLabel = "Later",
    Actions = new[]
    {
        new NotificationAction("Retry", RetrySyncAsync) { IsDefault = true },
        new NotificationAction("Details", ShowDetailsAsync) { DismissOnSuccess = false },
    },
});
```

Both handlers take a `CancellationToken` and return a `Task`. In the Gallery, **Retry** closes the alert on
success. **Details** opens an app-owned dialog and leaves the alert available. Set `DismissOnSuccess = false`
for a repeatable action. It preserves any progress reporter and resumes the remaining visible lifetime on
success. An action started in history with this setting also leaves the flyout open.

Only one action can run per entry. A failed action pauses expiry, removes progress, retires the reporter,
and shows localized retry feedback if the original revision is still active. The host raises
`ActionFailed` with the ID, action, and exception while the original session is attached. This includes
callbacks that fail after replacement or dismissal. For retry UI, read `ActionFailed` on the current
active snapshot. A replacement can have the same ID as the failed entry.

A successful retry clears the feedback and restores the original severity and lifetime. Opening **Details**
after a failed **Retry** leaves the failure visible. Publish fresh progress if the operation resumes.
Dismissal leaves running work alone. Only session disposal cancels the action token.

Use Tab and Shift+Tab to reach actions and dismissal. Enter invokes the focused button. The card itself
is a tab stop only when its template presents an enabled, visible default action. Press Enter on the card
to invoke that action.

When you dismiss a focused card and more than two notifications remain, focus moves to the stack
toggle. Otherwise, focus returns directly to the control you came from if it can still take focus.
The host also returns focus when the focused toggle disappears or the session detaches.

The card's accessible name combines the localized severity and the app's title.
Neutral messages use the generic label "Notification". Set
`AutomationProperties.Name` in a card style to supply a different accessible name.
The host announces new cards and failed attempts through UI Automation. Expanding the stack skips
unchanged messages from the initial backlog and cards already announced. If a hidden progress entry
becomes an error, the host announces the error when the card appears. While the host or a parent is
collapsed, updates stay silent. Restoring visibility announces the latest change to each presented card.

## Reporting progress

Use `INotificationProgressService` for a view model that reports progress. It extends `INotificationService`
and the built-in session implements both. `ShowProgress` returns a `NotificationProgressHandle`.
Pass its `Progress` property to a worker that accepts `IProgress<NotificationProgress>`.
Progress starts indeterminate unless the notification supplies an initial value.

```csharp
INotificationProgressService publisher = session;
var export = publisher.ShowProgress(new Notification
{
    Key = "export",
    Title = "Exporting files",
    DismissLabel = "Hide progress",
});

var progress = export.Progress;
progress.Report(new NotificationProgress(0.6));

export.Update(new Notification
{
    Key = "export",
    Title = "Export complete",
    Severity = NotificationSeverity.Success,
});
```

Report a fraction between 0 and 1 from any thread. If a later stage has no known total, call
`progress.Report(NotificationProgress.Indeterminate)`. Progress pauses expiry, even at 100%.
Publish a result with no progress when work finishes.
A full `Update`, a replacement using the same key, or closing the entry retires the reporter. Later reports
cannot overwrite the result or a new export. Give simultaneous operations distinct keys.

Use the handle's `Update` for a result that should stay hidden if the user dismissed progress. Use
`session.Show` with the same key to show a result even after dismissal. Both replace the entire notification.
An existing handle can still update a keyed replacement while the entry remains active. Use the reporter for
callbacks that might arrive late.

The app owns cancellation. In a Cancel action, update the card to show that cancellation is pending before
requesting it. Publish the final result when the worker stops. Hiding progress closes the card and removes
its actions. The Gallery's **Cancellable export** sample keeps the latest progress in the app. **Show progress**
calls `ShowProgress` again with that value and sends subsequent reports to the new reporter. The same export
continues, and the sidebar's **Cancel export** button stays available even while the card is hidden.

## Stacking and history

Three or more active messages collapse into an expandable stack. The host prioritizes warnings and errors,
then newer entries within each priority group. When the leading card is persistent, showing progress, or
running an action, the host also shows the highest-priority timed notice nearest the anchor. Select the count
button to review the full stack. You can scroll through it while progress updates arrive. Only time spent in
view counts toward expiry. Interacting with a card keeps it in place.

`IsExpanded` requests expansion. A stack with fewer than three entries always collapses and resumes
expiry. A request set in code or with one-way `x:Bind` survives that collapse and session changes.
An expansion initiated by the user resets when the stack shrinks or the session changes.

Use `{Binding IsExpanded, Mode=TwoWay}` to reflect both user toggles and automatic resets in the
view model. With a one-way `Binding`, a user toggle stays local until the source changes, the binding
is replaced or cleared, or the stack resets.

Call `Notifications.ShowHistory(anchor)` from a command in the same XAML root to review active and closed
messages. History uses each notification's dismissal label and shows its last reported progress.
`session.DismissAll()` moves all active messages into history. `session.ClearHistory()` removes only closed
messages and resets `OmittedCount`. The open flyout offers both commands.

Each session retains up to 50 active and 50 closed messages in memory. At capacity, it evicts the oldest
timed message eligible for expiry first, then the oldest remaining entry. Closed history releases action callbacks.

## Entry lifetime

| What happens | Effect on the entry |
| --- | --- |
| The stack collapses or the host detaches | The entry remains active. Time outside the visible overlay does not count toward expiry. |
| The app calls `Update` or publishes the same key | The ID and position stay the same. A new revision resets the lifetime. An earlier action can finish without closing or changing the new revision. |
| The user or app dismisses an entry, including through `DismissAll` | History records `CloseReason` as `Dismissed`. The handle cannot reopen the entry. |
| Visible time runs out, an action closes the entry, or the session needs space | History records `Expired`, `ActionSucceeded`, or `Evicted`, respectively. |
| The owner disposes the session | Active entries and history are cleared. The session releases its observers after a final notification. |

Use `GetSnapshot()` when a badge or review pane needs consistent counts and entries. It captures the session
once, with the oldest entries first in each list. Reading the snapshot never advances expiry.

```csharp
var snapshot = session.GetSnapshot();
int activeCount = snapshot.Active.Count;
int closedCount = snapshot.History.Count + snapshot.OmittedCount;
```

Subscribe to `Changed` before the first read. Queue a refresh on the UI dispatcher and read a fresh snapshot
there. Notifications can arrive concurrently. Unsubscribe when the view detaches and release old snapshots
because active content contains callbacks. Invoke a displayed action through
`session.InvokeActionAsync(item.Id, action)` so the session checks that it is still offered.
Leave expiry to the attached host. Only a custom renderer replacing the host should call `Advance`.

## Publish from a view model

Pass the window's session as an `INotificationService` to classes that only need to publish messages.
The session is safe to call from background threads. Its `Changed` event runs on the thread making the change.
The WinUI host marshals its updates to the UI thread.

```csharp
public sealed class EditorViewModel(INotificationService notifications)
{
    public void ReportSaved() => notifications.Show(new Notification
    {
        Title = "Draft saved",
        Severity = NotificationSeverity.Success,
    });
}
```

Tests can use a real session and inspect `GetActive()`, or implement `INotificationService` and return a subclass
of `NotificationHandle`. Pass the entry ID to the protected constructor and override `Update` and `Dismiss`.
Implement `INotificationProgressService` only if you support progress. Construct a `NotificationProgressHandle`
from your entry handle and a reporter that you retire when that publication ends.
To present messages through a `NotificationHost`, forward them to its attached `NotificationSession`.

## Style the host, cards, and history

Set `Position` to anchor the overlay to a top or bottom corner or the center of either edge.
Assign the `IconFactory` callback in code to map icon keys to WinUI `IconSource` instances.
Return a fresh source for each request. Set or bind `ShadowReceiver` to an element in the same visual tree.

The host uses the Fluent 2 appearance by default. To give all hosts on a page a different look, add **one**
preset dictionary to the page's merged dictionaries. Put it in app resources to apply it throughout the app.
Explicit styles take precedence. Remove the preset and clear any explicit style to restore the default.

```xml
<Page.Resources>
    <ResourceDictionary>
        <ResourceDictionary.MergedDictionaries>
            <ResourceDictionary Source="ms-appx:///JPSoftworks.DesktopToolkit.Controls.Notifications/Themes/Presets/Compact.xaml" />
        </ResourceDictionary.MergedDictionaries>
    </ResourceDictionary>
</Page.Resources>
```

| Dictionary | Named host style | Appearance |
| --- | --- | --- |
| `Fluent2.xaml` | `Fluent2NotificationHostStyle` | Full message, progress, and link actions |
| `AccentRail.xaml` | `AccentRailNotificationHostStyle` | Rounded corners and a severity rail for non-neutral messages |
| `Compact.xaml` | `CompactNotificationHostStyle` | Smaller padding and gaps |
| `Native.xaml` | `NativeNotificationHostStyle` | WinUI InfoBar with its own severity background |
| `Minimal.xaml` | `MinimalNotificationHostStyle` | Single-line title, actions, progress ring or thin bar, and localized failure feedback |
| `Acrylic.xaml` | `AcrylicNotificationHostStyle` | Acrylic stack and cards with button actions |

To mix styles on one page, merge `NotificationControls.xaml` once. It exposes all the named styles and templates.
Apply a host style directly or use `BasedOn` to combine settings. For example, this card adds a severity rail and
buttons to the compact layout.

```xml
<Page.Resources>
    <ResourceDictionary>
        <ResourceDictionary.MergedDictionaries>
            <ResourceDictionary Source="ms-appx:///JPSoftworks.DesktopToolkit.Controls.Notifications/Themes/NotificationControls.xaml" />
        </ResourceDictionary.MergedDictionaries>
        <Style x:Key="WorkspaceCardStyle"
               TargetType="controls:NotificationCard"
               BasedOn="{StaticResource CompactNotificationCardStyle}">
            <Setter Property="SeverityIndicatorStyle" Value="{StaticResource NotificationAccentRailStyle}" />
            <Setter Property="ActionTemplate" Value="{StaticResource NotificationActionButtonTemplate}" />
            <Setter Property="DefaultActionTemplate" Value="{StaticResource NotificationDefaultActionButtonTemplate}" />
        </Style>
    </ResourceDictionary>
</Page.Resources>

<controls:NotificationHost Style="{StaticResource CompactNotificationHostStyle}"
                           CardStyle="{StaticResource WorkspaceCardStyle}" />
```

Each named host style has a matching card style, such as `CompactNotificationCardStyle`.
Use `DefaultNotificationHostStyle` and `DefaultNotificationCardStyle` as starting points for your own styles.
Set the host's `Background` for the stack backplates and the card's `Background` for its surface.
For per-message styling, set `CardStyleSelector` to a WinUI `StyleSelector`. Its `SelectStyleCore` receives
the current `Notification` and the generated `NotificationCard`, including on updates. Return a shared card style
or null to use `CardStyle`. When both are null, the card uses implicit style lookup.

`ActionTemplate` and `DefaultActionTemplate` receive the action label as their data context. Use a
`Button` or `HyperlinkButton` root with `Content="{Binding}"` to style the entire action, or return a visual
such as `<TextBlock Text="{Binding}" TextWrapping="Wrap" />` to place it inside a button.
The card handles invocation and disables actions while one is running. Set `DefaultActionTemplate` to
`{x:Null}` to reuse `ActionTemplate` for default actions. In the bundled templates, setting `DismissLabel` on a
notification replaces the close icon with a text action. Actions and dismissal can stack when space is tight.
The Gallery uses a horizontal `ActionPanelStyle` for two short labels. Keep the default vertical layout
when translated actions may need to wrap.

The built-in links follow the card's `FontSize`. To opt in from a custom action template, name its root
button `PART_InheritCardFontSize`. A local font size or binding takes precedence.

When adapting the card template, keep `PART_HeaderTitle`, `PART_HeaderIndicator`, and `PART_HeaderClose`
to align the indicator and close button with the first line. The card adjusts the padding of the optional
`PART_HeaderInset` border around wrapped headings. Set your own text padding on the title itself.

Set `Padding`, `CornerRadius`, and `CardSpacing` in styles, or override theme resources such as
`NotificationBackgroundBrush`, `NotificationAcrylicBackgroundBrush`, `NotificationHeaderMinHeight`, `NotificationBorderBrush`,
`NotificationMaxCardWidth`, `NotificationHistoryMaxWidth`, and `NotificationHistoryMaxHeight`.
The bundled brushes follow Light, Dark, and High Contrast. Provide all three theme dictionaries for custom colors.

In a card control template, use
`{Binding TemplateSettings.Title, RelativeSource={RelativeSource TemplatedParent}}` for live content.
The [card templates](Themes/NotificationCard.xaml) use visual states for the icon, progress, details,
commands and dismissal. The host exposes the total active count through `TemplateSettings.ActiveCount`.

`HistoryFlyoutPresenterStyle` styles the history surface. `HistoryTemplate` receives the host as its data
context. Each `HistoryItemTemplate` receives a `NotificationHistoryEntry`. It follows the same entry through
updates and closure. Bind to `Title`, `Message`, `IconKey`, `Severity` or the nullable `CloseReason` to customize
a row. Use `DisplayTitle` and `DisplayMessage` for localized status and progress. This read-only row omits
the built-in actions and dismissal button.

```xml
<controls:NotificationHost.HistoryItemTemplate>
    <DataTemplate>
        <StackPanel>
            <TextBlock Text="{Binding DisplayTitle}" />
            <TextBlock Text="{Binding DisplayMessage}" TextWrapping="Wrap" />
        </StackPanel>
    </DataTemplate>
</controls:NotificationHost.HistoryItemTemplate>
```

| Template | Parts |
| --- | --- |
| Host | `PART_HostStack`, `PART_StackDeck`, and `PART_Footer` as grids, `PART_CardsPanel` as a stack panel, `PART_CardsViewport` as a scroll viewer, and `PART_StackToggle` as a toggle button |
| Card | Optional parts for action content, dismissal, custom icons, the card surface, and the native InfoBar |
| History | `PART_HistoryList` as a list view. Optional parts include `PART_HistoryDismissAll` and `PART_HistoryClear` as buttons and `PART_HistoryEmpty` and `PART_HistoryOmitted` as text blocks |
| History row | All parts are optional. Use `PART_HistoryTitle` and `PART_HistoryMessage` for host-managed text, `PART_HistoryDismiss` for dismissal and `PART_HistoryActions` for a panel of actions. Generated buttons follow any custom children in that panel. Leave the button content unset for automatic dismissal labels. |

The control declarations and [default host template](Themes/NotificationHost.xaml) list the remaining optional parts and visual states for
stack backplates, clipping, and scroll edge effects.

## Localize notifications

Copy the keys you want to translate from the
[English resource catalog](Strings/en-US/JPSoftworks.DesktopToolkit.Notifications.resw) into your app's
`Strings/<locale>/JPSoftworks.DesktopToolkit.Notifications.resw`. The shared loader uses app resources, toolkit
resources, and embedded English fallback. The [toolkit localization guide](../../../README.md#localize-the-controls)
covers custom loaders and changing languages at runtime.

Call `ToolkitLocalization.InvalidateStringResources()` after changing the app language. Existing cards, stack
labels, and open history refresh. For a per-host override, assign a typed `NotificationStrings` object.
`DismissNotification` sets the accessible name of the close button in all presets, including Native.

```csharp
this.Notifications.Strings = new NotificationStrings
{
    Dismiss = "Close",
    HistoryEmpty = "You're all caught up.",
};
```

A host override applies to its cards as well. Missing overrides and invalid message formats fall through to the
shared localization resources. Titles, messages, action labels, and per-notification dismissal labels come from
the app. Publish those values in the app's display language.

Open **In-App Notifications** in the Desktop Toolkit Gallery for examples with source code covering alerts and history, styles and placement, and a cancellable export.
