# Samples and public documentation

Give the developer a short route from discovering the component to seeing
it work in their own app. Use the same example, names and defaults in the
guide, Gallery and screenshots. Update the surfaces affected by the change.

## Where to edit

| Reader or surface | Source | Include |
| --- | --- | --- |
| Repository visitor | [Root README](../README.md) | One-line use case, package ID, badge and guide link in the right bundle group. Link each new English catalog. Verify published versions before recommending an install. |
| Component contributor | `components/<Name>/README.md` | Link to the package guide, development host, sample and focused test commands. |
| NuGet visitor | `src/PACKAGE.md` | What it does, essentials for first use, required setup, absolute link to the full guide and license. Inspect the packed copy. |
| App developer on GitHub or Pages | `src/README.md` | Complete setup, a working first example, customization, constraints and migration notes. This is the generated site guide's input. |
| IntelliSense and API reference | XML documentation in the library | Defaults, parameter meanings, return values, events, exceptions, threading and ownership where relevant. Check rendered links and overloads. |
| Gallery user | Component `samples/`, [Gallery catalog](../gallery/app/GalleryCatalog.cs) and host | A live task, what to try, visible result, real XAML and C# source and links to the correct package. |
| Site visitor | Separate `docs` branch | Site navigation, hand-written quick starts, screenshots for those pages and the localization index. Check these independently of generated pages. |
| Upgrading developer | PR notes and [changelog](../CHANGELOG.md) at release | Feature, affected package, changed behavior, required action and a guide link. Call out [breaks and obsoletions](COMPATIBILITY.md). |

Paths under `src/` are relative to the package, including a companion's
`packages/<Name>/` directory. Use `component.props` for the title, slug,
description, version and stage. Check the actual bundle project before claiming
inclusion. One package may contain multiple controls with separate Gallery IDs.

## First use

1. State the task in the first sentence. Give the package ID, supported app
   targets, XAML or C# namespace and optional dependencies. Distinguish an
   available NuGet from a local preview.
2. Show prerequisites in execution order, including any app-level dictionary
   merge, initialization, input data and cleanup. Provide enough code to copy
   into the stated host. Tell the reader what they should see.
3. Show one realistic customization. Explain how to reset it, what happens on
   empty or invalid input and who owns state. Cover keyboard behavior, accessible
   labeling, localization and supported theme overrides for a control.
4. Follow the install instructions in a clean app. Verify the resolved version
   and run the example without Gallery, project references or friend-only
   helpers. If a later example needs a newer API, state its minimum version
   beside it and test that version. Label unreleased examples explicitly.
5. During preview, use `dotnet add package <package-id> --prerelease` for
   published packages. NuGet selects the latest compatible version when the
   reader runs the command. For a local build, derive the tag and version
   from `Get-Components.ps1` by slug. Keep an explicit version variable when
   the consumer must use the exact local build.

For example, the [Hex Editor guide](../components/HexEditor/src/README.md)
shows the resource merge and explains stream lifetime. Its
[NuGet readme](../components/HexEditor/src/PACKAGE.md) keeps the required
merge close to installation.

## Gallery

- Start with a useful default and deterministic sample data. Pick a task such
  as editing a byte and switching to read-only mode. Give the user a way to
  return to the initial state. Avoid machine-specific paths and credentials.
- Extend the closest example for a small feature. For a new one, follow
  [Gallery registration](ADDING-A-COMPONENT.md#show-the-control-in-the-gallery)
  and reuse [Gallery UI](../gallery/ui/README.md). Embed the actual files as
  `ExampleSource.%(Filename)%(Extension)`. Keep settings, diagnostics and
  host plumbing separate from the consumer snippet.
- Search by the display name and API name. Open the example, try it with
  pointer and keyboard, switch settings and open the source tabs. Navigate
  away and back. Check the source matches what ran and that repeated visits
  leave a usable instance. Verify the standalone host separately when present.

## Screenshots

Capture the running control for visible changes. Use neutral sample content,
readable scaling and a crop that shows the action and its result. Hide personal
data, local paths and unrelated windows. Keep the same size, theme and input
for before/after comparisons. Include a second theme when it explains a
theme-specific change.

Keep review-only captures out of the package. For durable images, follow the
component's existing asset directory, use descriptive filenames and write alt
text that conveys the result. For example, "The selected filename stays aligned
with adjacent rows while its extension remains outside the edit selection."
Open the image at its displayed width. Replace stale captures when the depicted
interaction changes and keep essential instructions in text.

## GitHub Pages

The [Pages workflow](../.github/workflows/pages.yml) combines two checkouts.
In the `docs` checkout, inspect `scripts/sync-components.mjs` before editing.
It generates `src/content/docs/components/<slug>.md` from the catalog and the
library's `src/README.md`, removing its first heading. Edit the inputs. A
repository-relative image or link can break when the guide moves to the site.
Use durable links that resolve from both locations.

Check for an optional `src/content/quick-starts/<slug>.md` and matching
`src/assets/quick-starts/` image in `docs`. Review
`src/content/docs/localization.md` for a new catalog. Record any follow-up
that belongs on that branch. A change to a package guide does not by itself
update the hand-written pages.

Follow the [site prerequisites](RELEASING.md#documentation-site). Set
`COMPONENTS_ROOT` to the absolute path of the library checkout under review,
including when using a feature worktree. In the docs checkout run `npm ci`
for setup, `npm run build:api` for API changes and `npm run build` for the
site. Use `npm run dev` to inspect the component page, search, source links,
code blocks, images and API entries. Record which build and pages you verified.
Check deployment separately if publication is in scope.
