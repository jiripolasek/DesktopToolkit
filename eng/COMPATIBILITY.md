# Component compatibility and versioning

The Toolkit [releases all packages and the Gallery together](RELEASING.md).
Check the package's `component.props`, release notes and published artifacts.
A catalog version on a development branch does not prove publication.

The matrix below is a **proposed review policy**. It sets a target for new work.
It does not retroactively guarantee compatibility for existing previews or set
support lifetimes. Before promising a stable contract, publish the adopted
guarantees and any exceptions in consumer-facing documentation.

## What counts as a contract

Start with the last shipped package a consumer could install. During a preview
cycle compare against the preceding preview **and** the last stable release on
the target line, if one exists. Review the following surfaces together.

| Surface | Examples of breaks to check |
| --- | --- |
| Source | Named parameter changes, ambiguous overloads, changed nullability, new required members or interface obligations |
| Binary | Removed constructors, changed base classes, changed parameter or return types, replacing a method with one taking an extra optional parameter, changed assembly identity |
| XAML and resources | Renamed namespace, dependency property or attached accessor, new required template part, changed dictionary URI, missing style key, renamed RESW key or repurposed format slot |
| Behavior and accessibility | Changed defaults, event ordering, selection identity, serialization, keyboard shortcuts, focus after dismissal or loss of a UIA pattern |
| Installation and runtime | Removed target, raised minimum Windows or SDK requirement, lost platform assets, new mandatory dependency, trimming or Native AOT regression |

Private helpers, undocumented visual tree structure and exact pixels can change.
Check the observable result. A new template that silently ignores a supported
brush override affects the contract even when the API files are identical.

## Proposed version matrix

Choose the highest impact across the release set. A label such as `preview`
on a component describes its maturity. It does not waive an existing stable
contract on a shared dependency.

| Upgrade | Consumer expectation | Author action |
| --- | --- | --- |
| Prerelease to prerelease, e.g. `0.1.0-preview.5` to `0.1.0-preview.6` | Preview additions may change or disappear. No blanket source or binary guarantee for them. | Prefer continuity. Identify each break, explain why, show the replacement and say whether to rebuild. Preserve earlier stable contracts for the intended release level. |
| `0.x` without a prerelease suffix | Patches preserve compatibility. A new minor can change the development contract. | Reserve patches for compatible fixes. Announce breaks in a new minor and provide migration steps. |
| Prerelease to stable | The stable release establishes the baseline for its new APIs. Existing stable consumers keep the guarantees for the target version. | Resolve preview-only changes, review defaults and supported targets, and document the final delta from the last preview. |
| Stable patch, e.g. `1.2.0` to `1.2.1` | Existing source and binaries work with the same documented behavior and platform support. | Limit changes to compatible fixes. Test the previously documented behavior. Call out observable bug fixes. Defer new features and warnings. |
| Stable minor, e.g. `1.2` to `1.3` | Preserve source, binary and behavioral compatibility. Existing apps keep their defaults. Recompilation may produce obsoletion warnings. | Add opt-in features. Check existing calls before adding overloads. Flag new warnings for consumers treating warnings as errors. |
| Stable major, e.g. `1.x` to `2.0` | Source, binary, XAML, behavior and platform changes may require migration. | Justify each break, list affected versions and targets, provide before/after usage and retest the migrated consumer. Retain unaffected behavior. |

For example, adding a new optional appearance property with an unchanged default
fits a stable minor. Making it mandatory for an existing template, changing a
zero sentinel's meaning or dropping a supported target needs a major. If a
change called a fix contradicts documented behavior, assess the break first.

## Introduce a feature

1. Write a consumer example and identify the first version expected to include
   the feature. Preserve the old call and default path. Let consumers opt in
   to any new behavior that would affect existing apps.
2. Check both old and new usage in source and XAML. Test the new path, the
   untouched path and any fallback when an older custom template is used.
3. Keep the [guide and sample](COMPONENT-DOCS.md) aligned. Identify any minimum
   dependency and tell consumers when the example requires an unreleased build.
   Supply release-note text in the PR. The release PR assembles the changelog.

## Obsolete and remove

1. Ship the replacement first or alongside the old entry point. Explain how
   the two interact if both are set. Keep the old signature, dependency
   property identity, binding behavior and supported resource names working.
2. For a stable API, introduce a warning such as
   `[Obsolete("Use MatchingCommandCountFormat for all counts.")]` in a minor.
   Include equivalent XML docs, a migration example and the earliest intended
   removal major. Avoid turning the warning into an error in the same major.
3. Keep both paths tested. For a stable removal, allow at least one released
   minor with the warning and wait for a major release. If no migration
   exists, describe the lost capability and alternatives explicitly.
4. Remove obsolete examples and obsolete implementation together at removal.
   Keep the migration note. For preview-only removals, document the change in
   the preview notes even if no warning period is practical.

For example, [SearchableFlyoutStrings](../components/SearchableFlyouts/src/Controls/SearchableFlyoutStrings.cs)
still honors explicit `MatchingCommandFormat` and `MatchingCommandsFormat`
values. Migrate both to `MatchingCommandCountFormat = "Matches: {0:N0}"`. A
nonblank new override takes precedence. Test zero, one and several matches with
legacy-only, new-only and mixed settings.

## Verify the upgrade

- Inspect the project's imports. Where [API tracking](TrackPublicApi.props)
  is enabled, record additions in `PublicAPI.Unshipped.txt`. Review removals
  explicitly and preserve shipped history during development. At release,
  reconcile the approved changes into `PublicAPI.Shipped.txt`. Core also tracks
  `InternalAPI.*`. Without analyzer coverage, compare the released and candidate
  surfaces directly. A file named `Shipped` can lag published packages.
- For [Core](../components/Core/README.md), retain grants for older consumers.
  Add new assembly names to the [friend compatibility test](../components/Core/tests/Program.cs)
  when they first ship. Verify the packed dependency requires a Core version
  that contains the grant and the internal members used by the control.
- Build and pack with the [repository checks](COMPONENT-CHECKLIST.md#commands).
  Cross-target validation within one package cannot establish compatibility
  with an older release. Compare the package manifests, assemblies, resource
  assets and build targets for each affected framework.
- Run the old consumer against the released package to establish its behavior.
  Rebuild its unchanged C# and XAML against the candidate for source coverage.
  For binary coverage, run a host with an unchanged dependent library compiled
  against the old package and the candidate runtime assets. Verify what was
  loaded. Rebuild trimmed and Native AOT apps with the candidate separately.
- Exercise an existing app resource override, template and relevant interaction
  alongside the new path. For a break verify the migration using a clean
  consumer. Record baseline and candidate versions, results and any gaps.

Use [release preparation](RELEASING.md#prepare-a-release) for coordinated
version edits. A compatibility review by itself does not change versions,
publish packages or tag a release.
