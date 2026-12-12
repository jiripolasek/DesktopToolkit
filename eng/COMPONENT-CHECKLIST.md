# Component checklist

Copy the relevant checkboxes into the issue or PR. Tick a box when you can
point to evidence. Omit irrelevant checks and leave unrun checks open with a
reason. A documentation fix needs only the checks it affects.

| Work | Lists to use |
| --- | --- |
| New component with its own package | [Package](#new-component-or-package), [control](#new-control) if applicable and [shared checks](#shared-checks) |
| New control in an existing package | [Control](#new-control) and [shared checks](#shared-checks) |
| Feature in an existing component | [Feature](#new-feature) and [shared checks](#shared-checks) |
| Any visible or interactive change | Add [live UI checks](#live-ui-checks) |

## New component or package

Follow the [package registration guide](ADDING-A-COMPONENT.md#register-the-package).

- [ ] Describe the consumer scenario, why it needs a separate package, and which
  dependencies, platforms and target frameworks the package adds.
- [ ] Check ID, unique slug, stage, lockstep version and test registrations in
  `component.props`. Verify project imports, solution folder and supported targets.
- [ ] Decide whether the package belongs in the Controls bundle. If included,
  add the reference, bundle docs and a bundle-only consumer case. Check dependency
  order and affected CI suites for a new companion or shared dependency.
- [ ] Establish the public API baseline for a library. For a localized library,
  check the Core grant, minimum dependency version and compatibility test.
- [ ] Add the package to the root index, issue forms where applicable, component
  README, NuGet readme and site guide. Check licenses and notices for new assets
  or dependencies.
- [ ] Pack and install into a clean app with only the documented package
  references. Check the resolved dependencies, assets, launch and first use.
  Register or extend a Native AOT package consumer.

## New control

Check the [shipping requirements](COMPONENT-STANDARDS.md#required-for-shipped-components).

- [ ] Show the smallest XAML usage. Decide between an existing style, template
  or new control. Check namespace, default style, theme keys, required parts,
  optional content and any app dictionary merge.
- [ ] Use a templated control or appropriate native base. Keep `UserControl`
  out of the inheritance chain and public contract.
- [ ] Set properties before load and through a binding. Retemplate, unload,
  reload and try two instances. Check state, subscriptions and host overrides.
- [ ] Define focus entry and exit, keyboard commands and the UI Automation
  name, role, value, state and supported actions.
- [ ] Register a searchable Gallery example with live source. Exercise the
  control in both the Gallery and the intended standalone or package host.
- [ ] Load the default template and documented overrides from the NuGet
  without Gallery-only resources.

## New feature

- [ ] Start with an existing consumer. Record what happens by default, how to
  opt in and what happens on cancel, failure or reset.
- [ ] Reuse the component's vocabulary and extension points. Check input, binding
  and programmatic paths, notification order and unchanged behavior when unused.
- [ ] Check that new signatures, type arguments and required parts keep
  `UserControl` out of the public API.
- [ ] Add a regression case for the old path and tests for the new path and
  its boundary conditions. Exercise a related feature in combination.
- [ ] Extend the nearest example and guide. Demonstrate the feature with a
  single setup the reader can reproduce.

## Shared checks

See [compatibility](COMPATIBILITY.md), [samples and docs](COMPONENT-DOCS.md),
[Native AOT](COMPONENT-STANDARDS.md#native-aot) and [commands](#commands).

- [ ] For public API changes, [compare the same task](COMPONENT-STANDARDS.md#platform-api-consistency)
  with the closest Windows App SDK or WinUI API and a Toolkit peer. Name the
  examples in the PR or note when none exists. Explain significant differences
  in names, defaults, binding, events and customization.
- [ ] Compare against the released contract. Record the version impact, API
  baseline edits, migration or obsoletion path and a consumer-facing release note.
- [ ] Check public XML docs, defaults, null and empty behavior, units, errors
  and ownership against the implementation.
- [ ] Run `./eng/Test-ComponentSources.ps1`. For new text, test fallback, a host
  override, a malformed format and language invalidation on a live instance.
- [ ] Build each supported target with warnings as errors. Run the affected
  tests, integration and package checks. Include dependents of shared changes.
- [ ] Try the guide's install and example together using the version it names.
  Check links, screenshots, package readme and Gallery source where users
  will see them.
- [ ] Run the same affected scenario from the packed NuGet in an isolated
  consumer under JIT, trimmed JIT and Native AOT. Check the user-visible
  result in each mode. Record build, publish and runtime results separately
  by SDK and architecture. List gaps and known limitations.

## Live UI checks

Follow the [styling](COMPONENT-STANDARDS.md#styling) and
[accessibility](COMPONENT-STANDARDS.md#accessibility) standards.

- [ ] Complete the same task with a pointer, then with only the keyboard. Check
  Tab and Shift+Tab, focus visibility, commit, cancel and focus after dismissal.
- [ ] Inspect the automation tree and invoke actions. Separately listen with
  Narrator for names, state changes, errors and duplicate announcements.
- [ ] Compare styling with native and sibling controls. Check spacing,
  typography, focus and interaction states. Switch a subtree to the opposite
  theme from the app, then apply and clear a host override.
- [ ] Open any affected flyout, dialog or overlay. Change language while open
  and again while closed. Reopen on the same control and verify visible text,
  automation names, status and host overrides after each change.
- [ ] Try a narrow host and the smallest supported width. Verify that input,
  the caret, focus indicators and dismissal actions remain reachable.
- [ ] Check empty, disabled, read-only and error states where supported. Try
  long text, RTL, light, dark, a Windows contrast theme and 100% and 200% text
  scale. Move popups between monitors of different DPI when relevant.
- [ ] Attach a screenshot or a before/after pair for a visible change.

## Commands

Run in PowerShell 7.4+ from the repository root. Replace `hex-editor` with the
catalog slug. The source check also runs across the catalog without `-Slug`.

```powershell
$slug = 'hex-editor'
./eng/Test-ComponentSources.ps1 -Slug $slug
$component = ./eng/Get-Components.ps1 | Where-Object slug -eq $slug
$component | Format-List
```

The build below compiles the solution, runs registered
tests for the selected package and applicable dependencies, packs and checks
metadata, and runs registered package checks. Integration needs a desktop.
Check the manifest for additional compatibility checks and read their scripts
for supported parameters.

```powershell
./eng/Build.ps1 -ReleaseTag $component.tag -TestPackage
if ($component.integrationCheck) {
    ./eng/Invoke-ComponentCheck.ps1 Integration -Components @($component)
}
```

A missing registration leaves that scenario untested. Use the component's
own host or a [standalone consumer](ADDING-A-COMPONENT.md#verify-the-component-and-package).

## Evidence for the PR

Keep the original failure and the retry result together. Record what changed
between runs. A passing retry alone leaves the cause open.

| Scenario | Package, host and configuration | Result or gap | Test, capture or repro |
| --- | --- | --- | --- |
| Platform API comparison and intentional differences | | | |
| Existing consumer and upgrade | | | |
| New behavior and boundary case | | | |
| Keyboard, automation and Narrator | | | |
| Localization, layout and themes | | | |
| Native AOT and trimming | | | |
| Gallery, package and documentation | | | |
