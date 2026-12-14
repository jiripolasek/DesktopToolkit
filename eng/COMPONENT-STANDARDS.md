# Desktop Toolkit component standard

Start with the [checklist](COMPONENT-CHECKLIST.md) for a package, control or
feature. Apply these standards to new work. Preserve shipped behavior when an
older component differs. Explain intentional differences where consumers will
encounter them. A portable model, style or bundle only needs the relevant parts.

## Required for shipped components

- **Follow Windows App SDK and WinUI API conventions.** Reuse familiar names
  and behavior when the concepts match. [Compare the public API](#platform-api-consistency)
  and explain intentional differences.
- **Support Native AOT and trimming.** This includes the default path, optional
  features and documented customization. [Verify the packed consumer](#native-aot).
- **Keep `UserControl` out of the public API.** No public type may derive from
  it directly or indirectly. Do not expose it through public or protected
  signatures, generic arguments, dependency property types or required template
  parts. Use a templated `Control` or an appropriate native control base.
  Internal composition and host-only pages can use `UserControl`.
- **Match WinUI and sibling controls.** Use the [styling checks](#styling)
  for defaults, interaction states and customization.

Check both the declarations and the built API. Existing public
[`ShortcutEditor`](../components/KeyVisual/src/Controls/ShortcutEditor.xaml.cs)
and [`ShortcutPresenter`](../components/KeyVisual/src/Controls/ShortcutPresenter.xaml.cs)
illustrate a migration gap. Changing a public base type needs a
[compatibility plan](COMPATIBILITY.md), even if the XAML tag stays the same.

## Choose the public surface

Write the shortest useful consumer example first. Describe what a host must
supply, what the component owns and what happens when the user cancels or
the data changes.

| Consumer need | Preferred approach | Example |
| --- | --- | --- |
| Change appearance while retaining native behavior | Named style, theme resources or a template for the existing control | [Styles](../components/Styles/src/README.md) |
| Replace the visuals of a reusable interaction | Templated `Control`, default style in `Themes/Generic.xaml`, documented parts and states | [Date picker](../components/DateTime/src/CalendarDateRangePicker.cs) |
| Supply host-specific content or rendering | Content, template or a narrow provider interface. Keep helpers internal | [InfoLabel](../components/InfoLabel/src/InfoLabel.cs) |
| Share data or logic across hosts | Separate the model from per-view state and UI thread work. Add a portable companion only for a distinct consumer | [Property Editing](../components/PropertyGrid/packages/PropertyEditing/src/README.md) |
| Compose examples and settings | Use pages or user controls in the host. Keep sample infrastructure out of the shipped API | [Gallery UI](../gallery/ui/README.md) |

Use the [registration guide](ADDING-A-COMPONENT.md) for new packages. Check
the actual library target frameworks and package pins separately from the
Gallery. Keep optional heavy dependencies out of the base package when a
provider or add-on is sufficient.

## Platform API consistency

For a new or changed public API, name the closest Windows App SDK or WinUI
equivalent and a related Toolkit API when one exists. Compare how an app
performs the same task in XAML and C#. Follow the platform's conventions
where the semantics match. If there is no platform equivalent, say so and
follow the closest applicable Toolkit or .NET convention.

| Area | Compare with the platform |
| --- | --- |
| Properties and methods | Names, types, parameter order, defaults, null and empty values, and how to reset a value. |
| Binding and state | Dependency properties, binding modes and updates from XAML, code and user input. |
| Events and commands | Event names and arguments, notification order, cancellation, command parameters and enabled state. |
| Items and content | Collection ownership, selection identity, indices, content properties and item templates. |
| Customization | Template parts, visual states and how host styles and resources reach the control. |

For example, [`SearchableDropDown`](../components/SearchableFlyouts/src/Controls/SearchableDropDown.xaml.cs)
and [WinUI `ComboBox`](https://learn.microsoft.com/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.combobox)
both expose `ItemsSource`, `ItemTemplate`, `SelectedItem`, `SelectedIndex`
and `SelectionChanged`. Test what filtering means for `SearchableDropDown`.
Start with Red, Green and Blue in that order and no selection. Filter to
Blue and select the only visible row. `SelectedIndex` should be 2, the
original source index. Both `SelectedItem` and the event's `AddedItems`
should identify the original Blue item.

Explain significant differences in the PR and document the effect on callers
in the component guide. Use a distinct name when familiar terminology would
promise different behavior. Check [compatibility](COMPATIBILITY.md)
before renaming or changing a shipped member for consistency.

## API and naming

- Follow the owning package's namespace. General controls share
  `JPSoftworks.DesktopToolkit.Controls` even when the package ID has another
  segment. Verify the XAML namespace in a small app.
- Use PascalCase for public types and members, camelCase for parameters. Use
  nouns for types and properties, verbs for methods, `Async` for awaitable work
  and `Try...` for a normal failure returned as a Boolean. Keep parameter names
  stable for named arguments.
- Name Boolean state positively (`IsReadOnly`, `CanUndo`) and options by their
  effect (`ShowColumnHeaders`). Prefer an enum for mutually exclusive modes.
  Give its default a defined meaning and preserve shipped numeric values.
- Use a dependency property for a styleable or bindable control input. Pair
  `Selection` with `SelectionProperty`, register with `nameof(Selection)` and
  match the owner, type and default. Put change handling on the property
  callback so bindings and styles work too. Keep mutable defaults per instance.
- Distinguish a request to the host (`SortRequested`), a pending operation
  (`SelectionApplying`) and a committed change (`SelectionChanged`). Use
  `EventHandler` or `EventHandler<TEventArgs>` for ordinary .NET events.
  Specify whether changes from code raise the event, how to reject an operation,
  what handlers can observe and whether reentrant changes are allowed.
- Document units, ranges, sentinels, null and empty semantics, exceptions,
  ownership, thread affinity and cancellation as applicable. Keep public XML
  docs useful in IntelliSense, including dependency property identifiers and
  event arguments. Check [compatibility](COMPATIBILITY.md) before renaming.

For example, the date picker exposes a draft while its flyout is open.
`SelectionApplying` lets the host reject a validated draft with an error.
`SelectionChanged` describes a committed change. Test invalid input, rejection,
cancel, successful apply and an update through binding as separate paths.

## Styling

1. Put the control beside its closest stock WinUI equivalent and a related
   Toolkit control in the same host. Compare height, baseline, typography,
   padding, spacing, corners, icon size and focus cues. Inherit native defaults
   and text styles where possible. Explain deliberate differences such as
   monospaced byte data.
2. Keep default setters in the control style and use template bindings for
   supported host properties. Prefer existing WinUI brushes and metrics. Use
   `{ThemeResource}` for values that change with the active theme. Scope styles
   for child controls so a library merge leaves unrelated host controls alone.
3. Give documented keys a component prefix and a role, such as
   `HexEditorHeaderForegroundBrush`. Keep equivalent keys in the supported
   theme dictionaries and use system colors in contrast themes.
   Use `Brush`, `Color`, `Style` and `Template` suffixes for those resource types.
   Put a control style variant first, as in `CompactNotificationHostStyle`.
   Keep the exact platform spelling for scoped WinUI overrides.
   [Hex Editor resources](../components/HexEditor/src/Themes/HexEditorResources.xaml)
4. Reuse native visual states. Check normal, pointer-over, pressed, focused,
   disabled, selected, invalid and read-only states where applicable. Check
   combinations such as selected and focused. Avoid duplicate hover fills on
   nested controls and layout shifts when a state changes.
5. Place the control in a light subtree of a dark app, then reverse the
   themes. Compare with a sibling using the same theme resource. Include
   overlays created in code. Avoid caching theme brushes from application
   resources at construction. Apply and clear an instance style and a
   documented resource override. Verify their scope outside the Gallery.
   [ColumnListView styling](../components/ColumnListView/src/README.md#style-the-control)

## Control behavior and lifetime

- Keep the host's data context, bindings, explicit styles and ownership intact.
  Make clear which resources load automatically and which need an app merge.
- Declare part names and types, visual states and required versus optional
  parts. Use `PART_PascalCase` for toolkit parts accessed from code. Match
  `TemplatePart`, the lookup and the template. Use the least specific type
  that supplies the behavior, such as `ButtonBase` for click handling or
  `Panel` for a children collection. Preserve native WinUI part names.
  Run `./eng/Test-ComponentStyling.ps1` after changing a template or resource.
  On template replacement detach old handlers, resolve new parts and
  reapply current state. Test a missing optional part and a second template.
  [Hex Editor template](../components/HexEditor/src/Controls/HexEditor.Template.cs)
- Stop owned timers and observers when no longer needed. Ignore stale async
  completions after rebinding, dispatch UI changes to the owning thread and
  restore subscriptions once on reload. Preserve caller-owned streams and models.
- Use [ElementLifetime](../shared/WinUI.Lifetime/ElementLifetime.cs) for WinUI
  subscriptions. `Observe` pairs setup and cleanup per XAML root. Use its
  refresh callback for work that depends on the current parent. For idempotent
  cleanup use `OnDetached`, or check `IsConnected` in removable handlers.
  Test a move between parents without yielding, then removal and reattachment.
- Check constrained and unconstrained layout. Decide who scrolls and document
  any required viewport. Try a narrow pane such as 320 DIPs where supported.
  For an overlay, verify the bounds of the input and actions against the
  visible host. A close button can fit while the start of the field is clipped.
- For large inputs test realized work while scrolling, item replacement and
  state cleanup when a container is reused.

## Localization

Keep all library-supplied visible and spoken text together, including errors,
placeholders, tooltips, shortcut help and automation announcements. The app
owns its data, labels and explicit overrides.

1. Use [the shared localization import](README.md#localize-library-text) and
   one neutral `src/Strings/en-US/JPSoftworks.DesktopToolkit.<Feature>.resw`
   per localized assembly. The [loader](../shared/WinUI.Localization/WinUIResourceStrings.cs)
   uses the English keys to resolve every source. Keep catalog names, keys and
   format arguments stable. Add the Core friend grant for a new assembly and
   check the [Core dependency](COMPATIBILITY.md#verify-the-upgrade).
2. Use `WinUIResourceStrings.Get` for labels and `Format` or `FormatDefault`
   for complete messages. Give translators the meaning of each numbered
   argument in a RESW comment and document public formats in XML. Format
   values with the current culture. Allow reordering and use wording that
   works for zero, one and many. See the [date formats](../components/DateTime/src/Strings/en-US/JPSoftworks.DesktopToolkit.DateTime.resw).
3. Keep the [lookup order](../README.md#localize-the-controls) from explicit
   override through custom loader, app, library and embedded English. Blank
   entries and invalid formats fall through. An explicit empty placeholder
   hides its hint. Use the existing override helpers for those distinctions.
4. For cached or displayed text, register `WinUIResourceStrings.ObserveChanges`
   once per owner. Refresh visible parts, open popups and accessible names on
   invalidation. Keep host names and bindings intact. Use
   `SetDefaultAutomationName` for library defaults on template parts.
5. Test with an app override and a partial loader, then change the language
   or loader data and call `ToolkitLocalization.InvalidateStringResources()`.
   Compare a reopened surface with a fresh instance. Check placeholders,
   tooltips, automation names and item status. Preserve user input, selection
   and host overrides. Test a missing key, a bad format and long text.
   Restore process-wide test settings in `finally`.
   [KeyVisual tests](../components/KeyVisual/tests/App.xaml.cs)

## Accessibility

Start with a native semantic control for each action. Preserve native keyboard
and automation behavior when styling it. For custom interaction or drawing,
define the equivalent keyboard path and UI Automation (UIA) contract.

| Check | Expected observation |
| --- | --- |
| Name and purpose | An external label or explicit name wins. An icon-only action has a localized name. The current value stays distinct from the label. Decorative children do not repeat it. |
| Role and actions | The peer exposes the actual action, such as Invoke, Toggle, ExpandCollapse or Selection. A UIA action follows the same validation, disabled and read-only rules as user input. |
| Focus | Tab reaches and leaves the control, navigation matches the native equivalent and dismissal returns focus predictably. A focus indicator remains visible during interaction. |
| Feedback | Value, selection, state and errors stay in sync. Announce meaningful changes once. Recycled rows expose the new item's name and state. Stable automation IDs used by tests stay independent of translated text. |
| Display | Focus, selection, validation and disabled states remain distinguishable without color alone. Text scaling, long labels and RTL preserve access to actions. |

Use [the live checklist](COMPONENT-CHECKLIST.md#live-ui-checks). Compare the
[flyout manual scenarios](../components/SearchableFlyouts/docs/accessibility-and-release.md#manual-flyout-scenarios)
for an example of what to listen for. Record UIA assertions, actual Narrator
speech and visual inspection separately.

## Native AOT

Use the [library defaults](NuGet.Library.props) and applicable
[WinUI analysis](WinUI.Package.props). Keep trimming, Native AOT and CsWinRT
diagnostics enabled. Prefer typed APIs, compiled XAML, generated metadata
and explicit factories. Check dynamic bindings, casts across WinRT boundaries,
reflection, serialization and runtime template creation. Resolve warnings at
the source. Avoid broad rooting or warning suppressions.

For a new component, register a package consumer via `ComponentPackageCheck`
or extend a consumer that actually exercises it. For a feature, run the
changed path in the published app. A bundle smoke test can miss an individual
control. [Property Grid package check](../components/PropertyGrid/scripts/Test-Package.ps1)

1. Restore the candidate NuGet in isolation. Verify the resolved package
   identity and version. When rebuilding the same version, compare the
   restored package hash with the candidate. Publish a Release consumer with
   `PublishAot=true` and warnings as errors for a supported runtime identifier.
   Inspect the publish output and check the package's compiled XAML and resources.
2. Launch that output on matching hardware. Exercise creation, binding, input,
   localization, styling and the changed path as applicable. Include the
   documented customization most likely to depend on generated metadata.
3. Use the same input and expected outcome in JIT, trimmed JIT and Native AOT.
   Record the package, framework, SDK, architecture, publish result and runtime
   result. A cross-publish leaves execution open. When a temporary consumer finds
   a bug, add the smallest reproducing case to the component tests with the
   fix. Keep a package test when the failure depends on packaging or trimming.

## Verification

Run [the checklist commands](COMPONENT-CHECKLIST.md#commands) for affected
packages. Select checks by what changed.

| Change | Useful evidence |
| --- | --- |
| Model, state or events | A deterministic regression test covering the prior contract, new outcome and failure path |
| XAML, input, layout or lifetime | A running host with keyboard, automation, theme, retemplate and reload scenarios. Include a small and a large dataset when relevant |
| Public API, package or shared dependency | [Upgrade checks](COMPATIBILITY.md#verify-the-upgrade), cross-target build and a consumer of the packed artifact |
| Gallery or public guidance | [Sample and docs verification](COMPONENT-DOCS.md) on the affected surface |

Keep compiler and XML documentation warnings enabled. Check the effective
binding mode and change notifications on updates.
Follow the [release checks](RELEASING.md#accessibility-and-platform-verification)
for minimum Windows and ARM64 coverage.
