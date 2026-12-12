---
name: toolkit-component
description: Design, port or change a JPSoftworks Desktop Toolkit component or public feature in this repository. Use for WinUI controls, styles, companion libraries and their developer-facing contracts.
---

# Build a Desktop Toolkit component

Work from the library repository root. Pick the package, control or feature
[checklist](../../../eng/COMPONENT-CHECKLIST.md). Apply the
[shipping requirements](../../../eng/COMPONENT-STANDARDS.md#required-for-shipped-components)
and the relevant sections of that standard. Support Native AOT, keep
`UserControl` out of the public API and match WinUI and sibling styles.
Keep proposals at design level when requested.

1. Start with a consumer call or XAML snippet. Identify what the app owns, the expected
   default and a failure or cancellation case. [Compare the public API](../../../eng/COMPONENT-STANDARDS.md#platform-api-consistency)
   with the closest Windows App SDK or WinUI equivalent and related Toolkit APIs.
   Reuse matching names and behavior. Explain deliberate differences to callers.
2. Locate the package with `./eng/Get-Components.ps1`. For a new package follow
   [registration and packaging](../../../eng/ADDING-A-COMPONENT.md). For an existing
   one inspect its manifest, project imports, guide and tests before choosing a pattern.
3. Check [compatibility](../../../eng/COMPATIBILITY.md) before changing any shipped
   contract, including defaults, XAML and resources. Keep version preparation separate
   unless requested. Distinguish the proposed version policy from current guarantees.
4. Implement one complete scenario through the public surface. For UI, connect text,
   automation, input and state updates to the same behavior. Test the default and the
   changed path, including the original reproduction for a bug.
5. Update the affected [sample and documentation sources](../../../eng/COMPONENT-DOCS.md).
   Run `./eng/Test-ComponentSources.ps1 -Slug $slug` with the catalog slug and
   select [verification](../../../eng/COMPONENT-STANDARDS.md#verification) for the change. Then
   report the consumer-visible result, upgrade impact and remaining verification gaps.
