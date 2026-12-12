---
name: toolkit-component-review
description: Review or audit a JPSoftworks Desktop Toolkit component, diff or proposed API for quality, accessibility, localization, package compatibility and migration risks. Use for review or version-impact decisions.
---

# Review a Desktop Toolkit component

Keep review-only requests read-only. Work from the library repository root.

1. Identify the requested diff or design and the affected packages with
   `./eng/Get-Components.ps1`. Include dependents when a shared import, companion or
   bundle changes. Separate regressions from pre-existing issues.
2. For upgrade questions, establish the last released package or tag and any stable
   baseline. Apply the [compatibility matrix](../../../eng/COMPATIBILITY.md) to the
   actual consumer impact. Report an unknown baseline explicitly. Distinguish a
   proposed policy recommendation from a violation of a published contract.
3. For public API changes, [compare the same task](../../../eng/COMPONENT-STANDARDS.md#platform-api-consistency)
   with the closest Windows App SDK or WinUI API and a Toolkit peer. Name the
   precedents in the review or state when none applies. Explain significant
   differences and their effect on callers, including familiar names with
   unexpected behavior. Account for shipped contracts when recommending changes.
4. Trace an existing and a new consumer through the affected
   [component scenarios](../../../eng/COMPONENT-STANDARDS.md). Check for public
   `UserControl` exposure and Native AOT risks. For UI, compare styling against
   stock and sibling controls. Follow input to state, automation and localized
   feedback, then repeat after template replacement or reload.
5. Cross-check [examples and public docs](../../../eng/COMPONENT-DOCS.md) against
   the consuming package. Use the applicable [checklist](../../../eng/COMPONENT-CHECKLIST.md)
   and run `./eng/Test-ComponentSources.ps1 -Slug $slug` with the catalog slug.
   Choose focused checks from the project's registrations.
   Call out which conclusions need live UI, a packed consumer or an older binary.

For code review, lead with actionable findings in severity order. Give a file and
line, triggering scenario, observed or inferred impact, and a fix or regression test.
Separate missing evidence from demonstrated failures. If clean, say so and list
material unverified cases. For a version decision give the baseline, minimum
recommended release level, reasoning and migration path.
