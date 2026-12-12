---
name: toolkit-component-docs
description: Create or refresh JPSoftworks Desktop Toolkit Gallery examples, package READMEs, GitHub Pages guides, API documentation or component screenshots. Use for the public experience of a Toolkit component.
---

# Prepare Desktop Toolkit samples and docs

Use the [sample and documentation guide](../../../eng/COMPONENT-DOCS.md).
Work from the library checkout for the package, and use the docs checkout only
for site-owned inputs or a site preview.

1. Resolve the package ID, slug, stage, version and project from
   `./eng/Get-Components.ps1`. Check the package's public API, dictionary URIs
   and supported targets. Verify publication before claiming availability.
2. Pick the smallest example that shows the requested result. Trace its setup
   from a new consumer's perspective. Keep the example and guide in agreement
   about host responsibilities and any [migration](../../../eng/COMPATIBILITY.md).
   Check [styling and Native AOT](../../../eng/COMPONENT-STANDARDS.md) in
   consumer examples. Keep host-only helpers out of the documented API.
3. Update only the affected sources in the guide's ownership table. For Gallery
   changes verify discovery, interaction and the displayed source. For screenshots
   capture the built UI with sample data and describe what the image demonstrates.
4. Run `./eng/Test-ComponentSources.ps1 -Slug $slug` with the catalog slug for guide changes.
   Check links and assets on the relevant surface. Distinguish source checks,
   running the sample, rendering a local site and inspecting a deployed page.
   Report gaps and any follow-up needed on the other branch. Publication is a
   separate action.
